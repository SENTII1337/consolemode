//! Where this account's data lives. Every Windows account has its own folder, the same one 1.7 uses:
//! `%LOCALAPPDATA%\ConsoleMode` for the installed app and `ConsoleMode_Data\users\<SID>` beside a portable
//! one, readable only by that account.

use std::io;
use std::os::windows::fs::MetadataExt;
use std::path::{Path, PathBuf};

use cm_core::log;
use cm_core::update::Package;
use windows::Win32::Foundation::{ERROR_SUCCESS, HANDLE, HLOCAL, LocalFree};
use windows::Win32::Security::Authorization::{ConvertSidToStringSidW, GetNamedSecurityInfoW, SE_FILE_OBJECT, SetNamedSecurityInfoW};
use windows::Win32::Security::{
    ACL, DACL_SECURITY_INFORMATION, GetSecurityDescriptorDacl, GetSecurityDescriptorOwner, OWNER_SECURITY_INFORMATION,
    PROTECTED_DACL_SECURITY_INFORMATION, PSECURITY_DESCRIPTOR, PSID,
};
use windows::Win32::Storage::FileSystem::{CreateDirectoryW, FILE_ATTRIBUTE_REPARSE_POINT, GetVolumeInformationW, GetVolumePathNameW};
use windows::Win32::System::Com::CoTaskMemFree;
use windows::Win32::UI::Shell::{FOLDERID_Desktop, FOLDERID_Documents, KNOWN_FOLDER_FLAG, SHGetKnownFolderPath};
use windows::core::{BOOL, GUID, PCWSTR, PWSTR};

use crate::session::{self, Descriptor};
use crate::text::wide;

/// Written by the installer beside the program.
const INSTALLED_MARKER: &str = "ConsoleMode.installed";
const DATA: &str = "ConsoleMode_Data";
const MIGRATED: &str = "profile-migrated";

/// What earlier portable versions kept in one shared folder.
const MOVED: [&str; 16] = [
    "config.json",
    "library-history.json",
    "backup_monitores.cfg",
    "backup_monitores_meta.json",
    "backup_audio.txt",
    "backup_rtss_fps.json",
    "session.json",
    "power-plan.json",
    "rdr2_video_backup.json",
    "monitor_modes_cache.json",
    "hdr_backup.json",
    "vrr_backup.json",
    "focus_mode_backup.json",
    "display-trial.json",
    "cursor-hidden",
    "adbkey.pem",
];

#[derive(Clone, Debug)]
pub struct Folders {
    pub package: Package,
    pub program: PathBuf,
    pub data: PathBuf,
}

impl Folders {
    /// Finds, and if needed creates, this account's folder. Older files are copied, never moved.
    pub fn prepare() -> io::Result<Self> {
        let program = std::env::current_exe()?;
        let beside = program.parent().map(Path::to_path_buf).unwrap_or_default();
        if beside.join(INSTALLED_MARKER).is_file() {
            let data = local_data()?.join("ConsoleMode");
            std::fs::create_dir_all(&data)?;
            return Ok(Self { package: Package::Installed, program, data });
        }
        let sid = session::user_sid().ok_or_else(|| io::Error::other("conta do Windows desconhecida"))?;
        let shared = beside.join(DATA);
        let own = shared.join("users").join(sid);
        let data = match protect(&own, sid) {
            Ok(()) => own,
            Err(e) => {
                // a stick with FAT or a read-only place can't keep other accounts out
                log!("Dados: pasta portátil não protegida ({e}); usando a pasta do Windows");
                let private = local_data()?.join("ConsoleModePortable").join(folder_id(&beside));
                std::fs::create_dir_all(&private)?;
                private
            }
        };
        import(&[&shared, &beside], &data, sid)?;
        Ok(Self { package: Package::Portable, program, data })
    }

    pub fn file(&self, name: &str) -> PathBuf {
        self.data.join(name)
    }
}

fn local_data() -> io::Result<PathBuf> {
    std::env::var_os("LOCALAPPDATA").map(PathBuf::from).filter(|p| p.is_absolute()).ok_or_else(|| io::Error::other("LOCALAPPDATA ausente"))
}

/// The same name 1.7 gives the folder of a portable copy, so both find the same data.
fn folder_id(folder: &Path) -> String {
    use sha2::{Digest, Sha256};
    let upper: String = folder
        .to_string_lossy()
        .chars()
        .map(|c| {
            let mut u = c.to_uppercase();
            match (u.next(), u.next()) {
                (Some(one), None) => one,
                _ => c,
            }
        })
        .collect();
    Sha256::digest(upper.as_bytes()).iter().map(|b| format!("{b:02X}")).collect()
}

fn known_folder(id: &GUID) -> Option<PathBuf> {
    // SAFETY: the returned text is ours; it is copied and freed.
    unsafe {
        let path = SHGetKnownFolderPath(id, KNOWN_FOLDER_FLAG(0), Some(HANDLE::default())).ok()?;
        let text = path.to_string().ok();
        CoTaskMemFree(Some(path.0.cast()));
        text.map(PathBuf::from)
    }
}

pub fn documents() -> Option<PathBuf> {
    known_folder(&FOLDERID_Documents)
}

pub fn desktop() -> Option<PathBuf> {
    known_folder(&FOLDERID_Desktop)
}

// ── a private folder ───────────────────────────────────────────────────────────────────────────

fn denied(what: &str) -> io::Error {
    io::Error::new(io::ErrorKind::PermissionDenied, what.to_string())
}

/// Makes the folder readable by this account, administrators and Windows only.
fn protect(folder: &Path, sid: &str) -> io::Result<()> {
    for part in [folder, folder.parent().unwrap_or(folder)] {
        // a link here could send the profile to a place someone else controls
        if std::fs::symlink_metadata(part).is_ok_and(|m| m.file_attributes() & FILE_ATTRIBUTE_REPARSE_POINT.0 != 0) {
            return Err(denied("a pasta é um atalho"));
        }
    }
    if let Some(parent) = folder.parent() {
        std::fs::create_dir_all(parent)?;
    }
    if !keeps_permissions(folder.parent().unwrap_or(folder)) {
        return Err(io::ErrorKind::Unsupported.into());
    }
    let descriptor =
        Descriptor::new(&format!("O:{sid}D:PAI(A;OICI;FA;;;{sid})(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")).ok_or_else(|| denied("permissões"))?;
    let path = wide(&folder.to_string_lossy());
    // SAFETY: the path and the descriptor outlive the call.
    match unsafe { CreateDirectoryW(PCWSTR(path.as_ptr()), Some(&descriptor.attributes())) } {
        Ok(()) => return Ok(()),
        Err(_) if folder.is_dir() => {}
        Err(e) => return Err(io::Error::other(e.message())),
    }
    let owner = owner(folder).unwrap_or_default();
    if owner != sid && owner != "S-1-5-32-544" {
        return Err(denied("a pasta é de outra conta"));
    }
    let (mut user, mut rules, mut present, mut defaulted) = (PSID::default(), std::ptr::null_mut::<ACL>(), BOOL(0), BOOL(0));
    // SAFETY: both pointers point into the descriptor, which outlives the last call.
    let code = unsafe {
        GetSecurityDescriptorOwner(descriptor.raw(), &mut user, &mut defaulted).map_err(io::Error::other)?;
        GetSecurityDescriptorDacl(descriptor.raw(), &mut present, &mut rules, &mut defaulted).map_err(io::Error::other)?;
        SetNamedSecurityInfoW(
            PCWSTR(path.as_ptr()),
            SE_FILE_OBJECT,
            OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION | PROTECTED_DACL_SECURITY_INFORMATION,
            Some(user),
            None,
            Some(rules),
            None,
        )
    };
    if code == ERROR_SUCCESS { Ok(()) } else { Err(io::Error::from_raw_os_error(code.0 as i32)) }
}

fn keeps_permissions(folder: &Path) -> bool {
    const FILE_PERSISTENT_ACLS: u32 = 8;
    let (path, mut root, mut flags) = (wide(&folder.to_string_lossy()), [0u16; 261], 0);
    // SAFETY: null-terminated text, and a buffer of the length given.
    unsafe {
        GetVolumePathNameW(PCWSTR(path.as_ptr()), &mut root).is_ok()
            && GetVolumeInformationW(PCWSTR(root.as_ptr()), None, None, None, Some(&mut flags), None).is_ok()
            && flags & FILE_PERSISTENT_ACLS != 0
    }
}

fn owner(path: &Path) -> Option<String> {
    let path = wide(&path.to_string_lossy());
    let (mut sid, mut descriptor, mut text) = (PSID::default(), PSECURITY_DESCRIPTOR::default(), PWSTR::null());
    // SAFETY: the SID points into the descriptor, which is freed after the SID became text.
    unsafe {
        if GetNamedSecurityInfoW(
            PCWSTR(path.as_ptr()),
            SE_FILE_OBJECT,
            OWNER_SECURITY_INFORMATION,
            Some(&mut sid),
            None,
            None,
            None,
            &mut descriptor,
        ) != ERROR_SUCCESS
        {
            return None;
        }
        let converted = ConvertSidToStringSidW(sid, &mut text).is_ok();
        let _ = LocalFree(Some(HLOCAL(descriptor.0)));
        if !converted {
            return None;
        }
        let sid = text.to_string().ok();
        let _ = LocalFree(Some(HLOCAL(text.0.cast())));
        sid
    }
}

/// Copies, once, the files an earlier version left where every account shared them. Only the ones this
/// account wrote itself: another person's settings and recovery data stay theirs.
fn import(sources: &[&Path], target: &Path, sid: &str) -> io::Result<()> {
    let marker = target.join(MIGRATED);
    if marker.exists() {
        return Ok(());
    }
    for name in MOVED {
        let destination = target.join(name);
        let Some(source) = sources.iter().map(|s| s.join(name)).find(|s| s.is_file()) else { continue };
        if destination.exists() || owner(&source).as_deref() != Some(sid) {
            continue;
        }
        cm_core::storage::write_new(&destination, &std::fs::read(&source)?, true)?;
    }
    std::fs::write(marker, "1")
}
