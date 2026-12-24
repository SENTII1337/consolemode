//! The pretend game of a measured session: a black window over the whole screen that does nothing. Console
//! Mode leaves a program of the user's own running, so the tool that started all this ends it itself.

use cm_platform::session::Owned;
use windows::Win32::Foundation::{HINSTANCE, HWND, LPARAM, LRESULT, WAIT_OBJECT_0, WPARAM};
use windows::Win32::Graphics::Gdi::{BLACK_BRUSH, GetStockObject, HBRUSH};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::System::Threading::{CreateEventW, INFINITE, OpenEventW, ResetEvent, SYNCHRONIZATION_SYNCHRONIZE, SetEvent};
use windows::Win32::UI::WindowsAndMessaging::{
    CreateWindowExW, DefWindowProcW, DispatchMessageW, GetSystemMetrics, MSG, MsgWaitForMultipleObjects, PM_REMOVE, PeekMessageW,
    PostQuitMessage, QS_ALLINPUT, RegisterClassW, SM_CXSCREEN, SM_CYSCREEN, WINDOW_EX_STYLE, WM_DESTROY, WM_QUIT, WNDCLASSW, WS_POPUP,
    WS_VISIBLE,
};
use windows::core::{PCWSTR, w};

pub const ARGUMENT: &str = "--pretend-game";
/// Set while no pretend game may run. One that opens late sees it too, and ends at once.
const OVER: PCWSTR = w!(r"Local\ConsoleMode.PretendGameOver");

pub struct Games(Owned);

impl Games {
    pub fn none() -> Option<Self> {
        // SAFETY: a constant name. A manual event that is already set.
        unsafe { CreateEventW(None, true, true, OVER) }.ok().map(|event| Self(Owned(event)))
    }

    pub fn allow(&self) {
        // SAFETY: a live event.
        let _ = unsafe { ResetEvent(self.0.0) };
    }

    pub fn end(&self) {
        // SAFETY: a live event.
        let _ = unsafe { SetEvent(self.0.0) };
    }
}

extern "system" fn answer(window: HWND, message: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    // SAFETY: called by Windows on the thread of the window, with the values of this message.
    unsafe {
        if message == WM_DESTROY {
            PostQuitMessage(0);
            return LRESULT(0);
        }
        DefWindowProcW(window, message, wparam, lparam)
    }
}

pub fn game() {
    // SAFETY: the names are constants, `answer` has the signature Windows wants, and every message goes to
    // the window of this same thread.
    unsafe {
        let Ok(over) = OpenEventW(SYNCHRONIZATION_SYNCHRONIZE, false, OVER).map(Owned) else { return };
        let Ok(module) = GetModuleHandleW(None).map(HINSTANCE::from) else { return };
        let class = WNDCLASSW {
            lpfnWndProc: Some(answer),
            hInstance: module,
            hbrBackground: HBRUSH(GetStockObject(BLACK_BRUSH).0),
            lpszClassName: w!("ConsoleModePretendGame"),
            ..Default::default()
        };
        RegisterClassW(&class);
        let (width, height) = (GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN));
        let (title, style) = (w!("Pretend game"), WS_POPUP | WS_VISIBLE);
        let plain = WINDOW_EX_STYLE(0);
        if CreateWindowExW(plain, class.lpszClassName, title, style, 0, 0, width, height, None, None, Some(module), None).is_err() {
            return;
        }
        let mut message = MSG::default();
        while MsgWaitForMultipleObjects(Some(&[over.0]), false, INFINITE, QS_ALLINPUT) != WAIT_OBJECT_0 {
            while PeekMessageW(&mut message, None, 0, 0, PM_REMOVE).as_bool() {
                if message.message == WM_QUIT {
                    return;
                }
                DispatchMessageW(&message);
            }
        }
    }
}
