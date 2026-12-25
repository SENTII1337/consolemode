//! The mouse pointer: where it is, moving it, driving it from a controller, and hiding it while a
//! controller drives a full-screen program. When to do so is `cm_core::pointer`.

use std::path::{Path, PathBuf};
use std::sync::Mutex;

use cm_core::controller_mouse::{Button, MouseEvent};
use cm_core::log;
use windows::Win32::Foundation::POINT;
use windows::Win32::Graphics::Gdi::{GetMonitorInfoW, MONITOR_DEFAULTTONEAREST, MONITOR_DEFAULTTONULL, MONITORINFO, MonitorFromPoint};
use windows::Win32::UI::Input::KeyboardAndMouse::{
    INPUT, INPUT_0, INPUT_MOUSE, MOUSE_EVENT_FLAGS, MOUSEEVENTF_HWHEEL, MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP, MOUSEEVENTF_MOVE,
    MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP, MOUSEEVENTF_WHEEL, MOUSEINPUT, SendInput,
};
use windows::Win32::UI::WindowsAndMessaging::*;

pub fn position() -> Option<(i32, i32)> {
    let mut p = POINT::default();
    // SAFETY: a valid out pointer.
    unsafe { GetCursorPos(&mut p) }.ok()?;
    Some((p.x, p.y))
}

pub fn move_to(x: i32, y: i32) -> bool {
    // SAFETY: no preconditions.
    unsafe { SetCursorPos(x, y) }.is_ok()
}

/// Whether some screen that is on contains the point.
pub fn is_on_screen(x: i32, y: i32) -> bool {
    // SAFETY: no preconditions.
    !unsafe { MonitorFromPoint(POINT { x, y }, MONITOR_DEFAULTTONULL) }.is_invalid()
}

/// Height in pixels of the screen the pointer is on.
pub fn screen_height() -> Option<i32> {
    let (x, y) = position()?;
    let mut info = MONITORINFO { cbSize: size_of::<MONITORINFO>() as u32, ..Default::default() };
    // SAFETY: a valid structure with its size filled in.
    let read = unsafe { GetMonitorInfoW(MonitorFromPoint(POINT { x, y }, MONITOR_DEFAULTTONEAREST), &mut info) };
    read.as_bool().then_some(info.rcMonitor.bottom - info.rcMonitor.top)
}

fn send(flags: MOUSE_EVENT_FLAGS, dx: i32, dy: i32, data: i32) {
    let input = INPUT {
        r#type: INPUT_MOUSE,
        Anonymous: INPUT_0 { mi: MOUSEINPUT { dx, dy, mouseData: data as u32, dwFlags: flags, ..Default::default() } },
    };
    // SAFETY: one complete event.
    unsafe { SendInput(&[input], size_of::<INPUT>() as i32) };
}

/// What a controller that is a mouse asks for.
pub fn act(event: MouseEvent) {
    /// Windows' own unit for a notch of the wheel.
    const NOTCH: i32 = 120;
    match event {
        MouseEvent::Move(dx, dy) => send(MOUSEEVENTF_MOVE, dx, dy, 0),
        MouseEvent::Wheel { notches, sideways } => {
            send(if sideways { MOUSEEVENTF_HWHEEL } else { MOUSEEVENTF_WHEEL }, 0, 0, notches * NOTCH);
        }
        MouseEvent::Press(button, down) => send(
            match (button, down) {
                (Button::Left, true) => MOUSEEVENTF_LEFTDOWN,
                (Button::Left, false) => MOUSEEVENTF_LEFTUP,
                (Button::Right, true) => MOUSEEVENTF_RIGHTDOWN,
                (Button::Right, false) => MOUSEEVENTF_RIGHTUP,
            },
            0,
            0,
            0,
        ),
    }
}

// ── hiding ─────────────────────────────────────────────────────────────────────────────────────

/// Every shape Windows shows by itself; the last two are the pin and the person.
const CURSORS: [SYSTEM_CURSOR_ID; 16] = [
    OCR_NORMAL,
    OCR_IBEAM,
    OCR_WAIT,
    OCR_CROSS,
    OCR_UP,
    OCR_SIZENWSE,
    OCR_SIZENESW,
    OCR_SIZEWE,
    OCR_SIZENS,
    OCR_SIZEALL,
    OCR_NO,
    OCR_HAND,
    OCR_APPSTARTING,
    OCR_HELP,
    SYSTEM_CURSOR_ID(32671),
    SYSTEM_CURSOR_ID(32672),
];

/// Hides the pointer everywhere by swapping Windows' cursors for an empty one. A marker file says so,
/// and the next start brings them back if this one never got to.
pub struct PointerHider {
    marker: PathBuf,
    hidden: Mutex<bool>,
}

impl PointerHider {
    /// Also undoes what a crashed run left behind.
    pub fn new(folder: &Path) -> Self {
        let hider = Self { marker: folder.join("cursor-hidden"), hidden: Mutex::new(false) };
        if hider.marker.exists() {
            hider.show_all();
            log!("Cursor: restaurado após um encerramento inesperado");
        }
        hider
    }

    pub fn set_hidden(&self, hide: bool) {
        let mut hidden = self.hidden.lock().unwrap_or_else(|e| e.into_inner());
        if *hidden == hide {
            return;
        }
        *hidden = hide;
        if hide {
            self.hide_all();
        } else {
            self.show_all();
        }
    }

    fn hide_all(&self) {
        // without the marker a crash would leave the user without a pointer
        if let Err(e) = std::fs::write(&self.marker, "") {
            log!("Cursor: marcador: {e}");
            return;
        }
        // SAFETY: both planes are as large as the size asked for (rows are 16-bit aligned). Windows takes
        // over every copy it gets; the original is destroyed here.
        unsafe {
            let (w, h) = (GetSystemMetrics(SM_CXCURSOR).max(32), GetSystemMetrics(SM_CYCURSOR).max(32));
            let plane = ((w + 15) / 16 * 2 * h) as usize;
            let (keep, clear) = (vec![0xFFu8; plane], vec![0u8; plane]);
            let Ok(blank) = CreateCursor(None, 0, 0, w, h, keep.as_ptr().cast(), clear.as_ptr().cast()) else { return };
            for id in CURSORS {
                if let Ok(copy) = CopyIcon(blank.into()) {
                    let _ = SetSystemCursor(HCURSOR(copy.0), id);
                }
            }
            let _ = DestroyCursor(blank);
        }
    }

    fn show_all(&self) {
        // SAFETY: reloads the user's own cursor scheme.
        if let Err(e) = unsafe { SystemParametersInfoW(SPI_SETCURSORS, 0, None, SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0)) } {
            log!("Cursor: {e}");
            return;
        }
        if let Err(e) = cm_core::storage::remove(&self.marker) {
            log!("Cursor: marcador: {e}");
        }
    }
}

impl Drop for PointerHider {
    fn drop(&mut self) {
        self.set_hidden(false);
    }
}
