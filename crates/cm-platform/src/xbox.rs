//! Xbox mode, Windows' own full-screen experience. Not every PC has it, so every step asks first and
//! the plain Xbox app is the fallback.

use std::sync::OnceLock;

use windows::Win32::Foundation::{HMODULE, HWND};
use windows::Win32::System::Com::{CLSCTX_LOCAL_SERVER, CoCreateInstance};
use windows::Win32::System::LibraryLoader::{GetProcAddress, LOAD_LIBRARY_SEARCH_SYSTEM32, LoadLibraryExW};
use windows::Win32::UI::Input::KeyboardAndMouse::{VK_F11, VK_LWIN};
use windows::Win32::UI::Shell::{AO_NONE, ApplicationActivationManager, IApplicationActivationManager};
use windows::core::{BOOL, PCSTR, PCWSTR, s, w};

use crate::windows_list::{self, Window};
use crate::{com, keys, processes, registry};

const APP: PCWSTR = w!("Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App");
/// Where Windows keeps the picture of the Xbox app.
pub const ICON: &str = r"shell:AppsFolder\Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App";
const PACKAGES: &str = r"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
const PROCESSES: [&str; 4] = ["XboxPcApp", "XboxPcAppCE", "GamingApp", "XboxGameCallableUI"];

/// The Xbox app is installed for this user.
pub fn is_installed() -> bool {
    registry::user_subkeys(PACKAGES).iter().any(|p| p.starts_with("Microsoft.GamingApp_"))
}

/// Asks one of Windows' full-screen experience questions; None on versions without that API.
fn ask(question: PCSTR) -> Option<bool> {
    static LIBRARY: OnceLock<Option<usize>> = OnceLock::new();
    // SAFETY: only loaded from System32. Both functions take nothing and return a BOOL; the library
    // stays loaded, so the pointer stays valid.
    unsafe {
        let library = (*LIBRARY.get_or_init(|| {
            let library = LoadLibraryExW(w!("api-ms-win-gaming-experience-l1-1-0.dll"), None, LOAD_LIBRARY_SEARCH_SYSTEM32);
            library.ok().map(|library| library.0 as usize)
        }))?;
        let function = GetProcAddress(HMODULE(library as *mut _), question)?;
        let function: unsafe extern "system" fn() -> BOOL = std::mem::transmute(function);
        Some(function().as_bool())
    }
}

/// Whether the full-screen experience is on right now; None when Windows can't say.
pub fn is_active() -> Option<bool> {
    ask(s!("IsGamingFullScreenExperienceActive"))
}

/// Win + F11 opens the full-screen experience only where it is supported and the Xbox app is its home.
fn has_full_screen() -> bool {
    let home: Option<String> = registry::user(r"Software\Microsoft\Windows\CurrentVersion\GamingConfiguration", "GamingHomeApp");
    ask(s!("IsGamingFullScreenExperienceSupported")) != Some(false) && home.is_some_and(|h| h.contains("GamingApp"))
}

fn press_win_f11() {
    keys::press(&[VK_LWIN, VK_F11]);
}

/// Opens Xbox mode, or the Xbox app where that mode doesn't exist. True when it was the full-screen mode.
pub fn start() -> Result<bool, String> {
    if has_full_screen() {
        if is_active() != Some(true) {
            press_win_f11();
        }
        return Ok(true);
    }
    com::run(|| {
        // SAFETY: a documented COM class; the strings are constants.
        unsafe {
            let manager: IApplicationActivationManager = CoCreateInstance(&ApplicationActivationManager, None, CLSCTX_LOCAL_SERVER)?;
            manager.ActivateApplication(APP, PCWSTR::null(), AO_NONE)
        }
    })
    .map(|_| false)
    .map_err(|e| e.message())
}

/// Leaves the full-screen mode this session opened. Does nothing unless Windows confirms it is on.
pub fn leave() {
    if is_active() == Some(true) {
        press_win_f11();
    }
}

pub fn window() -> Option<Window> {
    let ours = windows_list::of_processes(&processes::ids(&PROCESSES)).into_iter().find(|w| w.area() > 250_000);
    ours.or_else(|| {
        windows_list::visible().into_iter().find(|w| w.class == "ApplicationFrameWindow" && w.area() > 250_000 && w.title.contains("Xbox"))
    })
}

/// The active window is Xbox's, for the hints that explain its own buttons.
pub fn is_in_front() -> bool {
    let front = HWND(windows_list::foreground() as *mut _);
    window().is_some_and(|w| w.handle == front.0 as isize)
}
