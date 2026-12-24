//! Small registry reads and writes, always for the current user unless the name says otherwise.

use std::path::PathBuf;
use std::sync::Arc;

use windows::Win32::System::Registry::{self as registry, REG_NOTIFY_CHANGE_LAST_SET, REG_NOTIFY_THREAD_AGNOSTIC, RegNotifyChangeKeyValue};
use windows::Win32::System::Threading::CreateEventW;
use winreg::enums::{HKEY_CLASSES_ROOT, HKEY_CURRENT_USER, HKEY_LOCAL_MACHINE, KEY_NOTIFY, KEY_READ, KEY_WOW64_32KEY, KEY_WOW64_64KEY};
use winreg::types::{FromRegValue, ToRegValue};
use winreg::{HKEY, RegKey};

use crate::session::Owned;
use crate::waits::Notice;

pub fn user<T: FromRegValue>(key: &str, value: &str) -> Option<T> {
    RegKey::predef(HKEY_CURRENT_USER).open_subkey(key).ok()?.get_value(value).ok()
}

/// A machine-wide value, from the 64-bit or the 32-bit half of the registry.
pub fn machine<T: FromRegValue>(key: &str, value: &str) -> Option<T> {
    let read = |view: u32| RegKey::predef(HKEY_LOCAL_MACHINE).open_subkey_with_flags(key, KEY_READ | view).ok()?.get_value(value).ok();
    read(KEY_WOW64_64KEY).or_else(|| read(KEY_WOW64_32KEY))
}

/// Where an installer wrote its value: for this user, or for everyone.
pub fn installed(key: &str, value: &str) -> Option<String> {
    user(key, value).or_else(|| machine(key, value)).filter(|v: &String| !v.trim().is_empty())
}

pub fn set_user<T: ToRegValue>(key: &str, value: &str, data: &T) -> std::io::Result<()> {
    RegKey::predef(HKEY_CURRENT_USER).create_subkey(key)?.0.set_value(value, data)
}

/// Removes a value; one that isn't there is fine.
pub fn clear_user(key: &str, value: &str) -> std::io::Result<()> {
    match RegKey::predef(HKEY_CURRENT_USER).open_subkey_with_flags(key, winreg::enums::KEY_SET_VALUE).and_then(|k| k.delete_value(value)) {
        Err(e) if e.kind() != std::io::ErrorKind::NotFound => Err(e),
        _ => Ok(()),
    }
}

// ── hearing of a change ────────────────────────────────────────────────────────────────────────

/// Tells when a value of one key changes, until it is dropped.
pub struct Watch {
    // The order matters: the wait ends before the key and the event close.
    _notice: Notice,
    _watched: Arc<Watched>,
}

struct Watched {
    key: RegKey,
    changed: Owned,
}

// SAFETY: a registry key and an event, both of which Windows lets every thread use.
unsafe impl Send for Watched {}
// SAFETY: as above; nothing here changes after it was made.
unsafe impl Sync for Watched {}

impl Watched {
    /// One request brings one notice, so it is made again after each.
    fn ask(&self) -> bool {
        // SAFETY: the key and the event live as long as `self`. The request isn't tied to this thread.
        unsafe {
            RegNotifyChangeKeyValue(
                registry::HKEY(self.key.raw_handle().cast()),
                false,
                REG_NOTIFY_CHANGE_LAST_SET | REG_NOTIFY_THREAD_AGNOSTIC,
                Some(self.changed.0),
                true,
            )
        }
        .is_ok()
    }
}

impl Watch {
    /// `tell` runs on a thread of Windows and must return at once. None when the key isn't there.
    pub fn user(key: &str, tell: impl Fn() + Send + Sync + 'static) -> Option<Self> {
        let key = RegKey::predef(HKEY_CURRENT_USER).open_subkey_with_flags(key, KEY_NOTIFY).ok()?;
        // SAFETY: an event of our own, which resets itself.
        let changed = unsafe { CreateEventW(None, false, false, None) }.ok().map(Owned)?;
        let watched = Arc::new(Watched { key, changed });
        let (event, inner) = (watched.changed.0, watched.clone());
        // SAFETY: the event closes after the notice is gone (see the order of the fields).
        let notice = unsafe {
            Notice::new(event, false, move || {
                // First the request, so a change made while `tell` runs isn't missed.
                inner.ask();
                tell();
            })
        }?;
        watched.ask().then_some(Self { _notice: notice, _watched: watched })
    }
}

pub fn user_subkeys(key: &str) -> Vec<String> {
    subkeys(HKEY_CURRENT_USER, key)
}

fn subkeys(root: HKEY, key: &str) -> Vec<String> {
    RegKey::predef(root).open_subkey(key).map(|k| k.enum_keys().flatten().collect()).unwrap_or_default()
}

/// The program a command line in the registry starts: the quoted part, or everything up to `.exe`.
fn program_in(command: &str) -> Option<PathBuf> {
    let command = command.trim();
    let program = match command.strip_prefix('"') {
        Some(rest) => rest.split('"').next()?,
        None => &command[..command.to_ascii_lowercase().find(".exe")? + 4],
    };
    let path = PathBuf::from(program);
    (path.is_absolute() && path.is_file()).then_some(path)
}

/// The program registered for an address such as `steam:`.
pub fn protocol_program(scheme: &str) -> Option<PathBuf> {
    let command: String =
        RegKey::predef(HKEY_CLASSES_ROOT).open_subkey(format!(r"{scheme}\shell\open\command")).ok()?.get_value("").ok()?;
    program_in(&command)
}

/// A program from an uninstall entry's icon, which installers point at the program itself.
pub fn uninstall_program(entry: &str) -> Option<PathBuf> {
    program_in(&installed(&format!(r"Software\Microsoft\Windows\CurrentVersion\Uninstall\{entry}"), "DisplayIcon")?)
}

pub fn uninstall_folder(entry: &str) -> Option<PathBuf> {
    installed(&format!(r"Software\Microsoft\Windows\CurrentVersion\Uninstall\{entry}"), "InstallLocation")
        .map(|p| PathBuf::from(p.trim().trim_matches('"')))
}

/// The key of the uninstall entry Windows shows under this name, with or without a version after it.
pub fn uninstall_entry(name: &str) -> Option<String> {
    let entries = r"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    let mut keys = subkeys(HKEY_CURRENT_USER, entries);
    for view in [KEY_WOW64_64KEY, KEY_WOW64_32KEY] {
        if let Ok(key) = RegKey::predef(HKEY_LOCAL_MACHINE).open_subkey_with_flags(entries, KEY_READ | view) {
            keys.extend(key.enum_keys().flatten());
        }
    }
    let matches = |shown: &str| {
        shown.get(..name.len()).is_some_and(|n| n.eq_ignore_ascii_case(name))
            && (shown.len() == name.len() || shown[name.len()..].trim_start().starts_with(|c: char| c.is_ascii_digit()))
    };
    keys.into_iter().find(|key| installed(&format!(r"{entries}\{key}"), "DisplayName").is_some_and(|n| matches(n.trim())))
}
