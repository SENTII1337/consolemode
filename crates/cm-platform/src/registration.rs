//! What this account's Windows knows about the app: opening with Windows, `consolemode://` links and a
//! desktop shortcut. All of it is per user and needs no elevation.

use std::io;
use std::path::{Path, PathBuf};

use cm_core::control::{RECOVERY_ARGUMENT, SCHEME, START_ARGUMENT, TRAY_ARGUMENT};
use cm_core::log;
use windows::Win32::System::Com::{CLSCTX_INPROC_SERVER, CoCreateInstance, IPersistFile};
use windows::Win32::UI::Shell::{IShellLinkW, ShellLink};
use windows::core::{Interface, PCWSTR};
use winreg::RegKey;
use winreg::enums::HKEY_CURRENT_USER;

use crate::text::wide;
use crate::{com, folders, registry};

const RUN: &str = r"Software\Microsoft\Windows\CurrentVersion\Run";
const RUN_DECISIONS: &str = r"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
/// The value 1.7 and its installer use, so there is never a second entry.
const NAME: &str = "ConsoleMode";
/// Only there while a desktop still has to be put back.
const RECOVERY: &str = "ConsoleModeRecovery";

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum StartsWithWindows {
    No,
    Yes,
    /// Registered, but switched off in Windows' own list of startup apps. Only the user changes that.
    TurnedOffInWindows,
}

pub fn starts_with_windows() -> StartsWithWindows {
    if registry::user::<String>(RUN, NAME).is_none_or(|v| v.trim().is_empty()) {
        return StartsWithWindows::No;
    }
    let decision = RegKey::predef(HKEY_CURRENT_USER).open_subkey(RUN_DECISIONS).and_then(|k| k.get_raw_value(NAME)).ok();
    // the first byte is odd for an entry the user switched off
    if decision.is_some_and(|d| d.bytes.first().is_some_and(|b| b & 1 == 1)) {
        StartsWithWindows::TurnedOffInWindows
    } else {
        StartsWithWindows::Yes
    }
}

/// Registry commands quote the program; a path can't contain a quote itself.
fn quoted(program: &Path) -> String {
    format!("\"{}\"", program.display())
}

pub fn set_starts_with_windows(program: &Path, on: bool) -> io::Result<()> {
    if on {
        registry::set_user(RUN, NAME, &format!("{} {TRAY_ARGUMENT}", quoted(program)))?
    } else {
        registry::clear_user(RUN, NAME)?
    }
    log!("Iniciar com o Windows: {}", if on { "ligado" } else { "desligado" });
    Ok(())
}

/// After a power cut in a session, Windows starts with the screens of that session. The app then starts too,
/// whatever the user chose above, and puts them back. `RunOnce` won't do: Windows skips it for accounts
/// that aren't administrators.
pub fn recover_at_sign_in(program: &Path, on: bool) {
    let known = registry::user::<String>(RUN, RECOVERY);
    let command = on.then(|| format!("{} {RECOVERY_ARGUMENT}", quoted(program)));
    let written = match &command {
        _ if known == command => return,
        Some(command) => registry::set_user(RUN, RECOVERY, command),
        None => registry::clear_user(RUN, RECOVERY),
    };
    if let Err(e) = written {
        log!("Recuperação: início junto com a conta não registrado ({e})");
    }
}

/// The program behind an entry that exists, which may be another copy of the app.
pub fn startup_program() -> Option<PathBuf> {
    let command: String = registry::user(RUN, NAME)?;
    command.trim().strip_prefix('"')?.split('"').next().map(PathBuf::from)
}

/// Makes `consolemode://` links open this copy.
pub fn register_address(program: &Path) {
    let key = format!(r"Software\Classes\{SCHEME}");
    let command = format!("{} \"%1\"", quoted(program));
    let command_key = format!(r"{key}\shell\open\command");
    if registry::user::<String>(&command_key, "").is_some_and(|c| c.eq_ignore_ascii_case(&command)) {
        return;
    }
    let written = registry::set_user(&key, "", &"URL:Console Mode")
        .and_then(|()| registry::set_user(&key, "URL Protocol", &""))
        .and_then(|()| registry::set_user(&command_key, "", &command));
    match written {
        Ok(()) => log!("Protocolo: {SCHEME}:// registrado"),
        Err(e) => log!("Protocolo: {e}"),
    }
}

/// The language picked in the installer, for the very first start.
pub fn installer_language() -> Option<String> {
    registry::user::<String>(r"Software\ConsoleMode", "Language").filter(|l| !l.trim().is_empty())
}

/// A desktop shortcut that goes straight to console mode. Returns where it was put.
pub fn create_desktop_shortcut(program: &Path, name: &str, description: &str) -> Result<PathBuf, String> {
    let path = folders::desktop().ok_or("pasta da área de trabalho desconhecida")?.join(format!("{name}.lnk"));
    let folder = program.parent().unwrap_or(program);
    let [target, arguments, folder, description, file] =
        [&*program.to_string_lossy(), START_ARGUMENT, &folder.to_string_lossy(), description, &path.to_string_lossy()].map(wide);
    com::run(|| {
        // SAFETY: every text outlives the calls; the object is released at the end.
        unsafe {
            let link: IShellLinkW = CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER)?;
            link.SetPath(PCWSTR(target.as_ptr()))?;
            link.SetArguments(PCWSTR(arguments.as_ptr()))?;
            link.SetWorkingDirectory(PCWSTR(folder.as_ptr()))?;
            link.SetDescription(PCWSTR(description.as_ptr()))?;
            link.SetIconLocation(PCWSTR(target.as_ptr()), 0)?;
            link.cast::<IPersistFile>()?.Save(PCWSTR(file.as_ptr()), true)
        }
    })
    .map_err(|e| e.message())?;
    log!("Atalho criado na área de trabalho");
    Ok(path)
}
