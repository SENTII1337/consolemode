//! Other programs' windows: finding them, checking they are still the same one, moving them to the game
//! screen, bringing them forward and asking them to close. Nothing is ever ended by force.

use cm_core::display::Rect;
use cm_core::games::{WindowIdentity, game_behind, resume_target};
use cm_core::launcher::{WatchedProcess, file_stem};
use cm_core::windows_list::{WindowFacts, process_display_name, should_list};
use windows::Win32::Foundation::{HWND, LPARAM, RECT, WPARAM};
use windows::Win32::Graphics::Dwm::{DWMWA_CLOAKED, DwmGetWindowAttribute};
use windows::Win32::Graphics::Gdi::{GetMonitorInfoW, MONITOR_DEFAULTTONEAREST, MONITORINFO, MonitorFromRect, MonitorFromWindow};
use windows::Win32::System::Threading::{AttachThreadInput, GetCurrentProcessId, GetCurrentThreadId};
use windows::Win32::UI::WindowsAndMessaging::*;
use windows::core::BOOL;

use crate::processes::{self, Process};
use crate::text::from_wide;

/// Smaller windows are splash screens and helpers, not a launcher or a game.
pub const MAIN_WINDOW_AREA: i64 = 200_000;

/// A visible top-level window.
#[derive(Clone, Debug)]
pub struct Window {
    pub handle: isize,
    pub title: String,
    pub class: String,
    pub process: u32,
    pub rect: Rect,
}

impl Window {
    pub fn area(&self) -> i64 {
        i64::from(self.rect.width) * i64::from(self.rect.height)
    }
}

fn raw(handle: isize) -> HWND {
    HWND(handle as *mut _)
}

fn read_text(window: HWND, class: bool) -> String {
    let mut text = [0u16; 512];
    // SAFETY: both calls write at most the buffer's length.
    unsafe { if class { GetClassNameW(window, &mut text) } else { GetWindowTextW(window, &mut text) } };
    from_wide(&text)
}

fn to_rect(r: RECT) -> Rect {
    Rect { x: r.left, y: r.top, width: (r.right - r.left).max(0) as u32, height: (r.bottom - r.top).max(0) as u32 }
}

pub fn rect_of(handle: isize) -> Option<Rect> {
    let mut rect = RECT::default();
    // SAFETY: a valid out pointer; a window that is gone only fails.
    unsafe { GetWindowRect(raw(handle), &mut rect) }.ok()?;
    Some(to_rect(rect))
}

/// Process that owns a window; 0 when it is gone.
pub fn process_of(handle: isize) -> u32 {
    let mut id = 0;
    // SAFETY: a valid out pointer.
    unsafe { GetWindowThreadProcessId(raw(handle), Some(&mut id)) };
    id
}

fn handles() -> Vec<isize> {
    unsafe extern "system" fn each(window: HWND, out: LPARAM) -> BOOL {
        // SAFETY: `out` is the vector below, alive during the enumeration.
        unsafe { (*(out.0 as *mut Vec<isize>)).push(window.0 as isize) };
        true.into()
    }
    let mut out: Vec<isize> = Vec::new();
    // SAFETY: as above.
    let _ = unsafe { EnumWindows(Some(each), LPARAM(&raw mut out as isize)) };
    out
}

pub fn visible() -> Vec<Window> {
    handles()
        .into_iter()
        .filter_map(|handle| {
            // SAFETY: no preconditions.
            if !unsafe { IsWindowVisible(raw(handle)) }.as_bool() {
                return None;
            }
            let rect = rect_of(handle).filter(|r| r.width > 0 && r.height > 0)?;
            Some(Window {
                handle,
                title: read_text(raw(handle), false),
                class: read_text(raw(handle), true),
                process: process_of(handle),
                rect,
            })
        })
        .collect()
}

/// Visible windows of these processes, the largest first.
pub fn of_processes(ids: &[u32]) -> Vec<Window> {
    if ids.is_empty() {
        return Vec::new();
    }
    let mut found: Vec<Window> = visible().into_iter().filter(|w| ids.contains(&w.process)).collect();
    found.sort_by_key(|w| std::cmp::Reverse(w.area()));
    found
}

fn monitor_rect(handle: isize) -> Option<Rect> {
    let mut info = MONITORINFO { cbSize: size_of::<MONITORINFO>() as u32, ..Default::default() };
    // SAFETY: the struct announces its size.
    unsafe { GetMonitorInfoW(MonitorFromWindow(raw(handle), MONITOR_DEFAULTTONEAREST), &mut info) }
        .as_bool()
        .then(|| to_rect(info.rcMonitor))
}

/// The window covers its whole screen.
pub fn is_fullscreen(handle: isize) -> bool {
    let (Some(w), Some(m)) = (rect_of(handle), monitor_rect(handle)) else { return false };
    w.x <= m.x && w.y <= m.y && w.x + w.width as i32 >= m.x + m.width as i32 && w.y + w.height as i32 >= m.y + m.height as i32
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Sight {
    /// On screen and as large as a main window.
    Showing,
    /// Hidden or minimized, but still there.
    PutAway,
    /// Closed, replaced, or too small to tell.
    Gone,
}

/// How a window known to belong to `process` is now.
pub fn look_at(handle: isize, process: u32) -> Sight {
    if handle == 0 || process == 0 || process_of(handle) != process {
        return Sight::Gone;
    }
    // SAFETY: no preconditions.
    if unsafe { !IsWindowVisible(raw(handle)).as_bool() || IsIconic(raw(handle)).as_bool() } {
        return Sight::PutAway;
    }
    if rect_of(handle).is_some_and(|r| i64::from(r.width) * i64::from(r.height) > MAIN_WINDOW_AREA) { Sight::Showing } else { Sight::Gone }
}

/// Whether the middle of the window lies on this area.
pub fn is_on(handle: isize, area: Rect) -> bool {
    rect_of(handle).is_some_and(|r| {
        let (x, y) = (r.x + r.width as i32 / 2, r.y + r.height as i32 / 2);
        x >= area.x && x < area.x + area.width as i32 && y >= area.y && y < area.y + area.height as i32
    })
}

/// Moves a window onto a screen and makes it as large as that screen. A maximized one is restored first:
/// Windows would otherwise keep it on its old screen.
pub fn fill(handle: isize, area: Rect) -> bool {
    // SAFETY: no preconditions; a window that is gone or belongs to an elevated program only fails.
    unsafe {
        let window = raw(handle);
        if IsZoomed(window).as_bool() || IsIconic(window).as_bool() {
            let _ = ShowWindowAsync(window, SW_RESTORE);
        }
        SetWindowPos(
            window,
            None,
            area.x,
            area.y,
            area.width as i32,
            area.height as i32,
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS,
        )
        .is_ok()
    }
}

/// Moves a window to a screen and maximizes it there, as its user would.
pub fn maximize_on(handle: isize, area: Rect) -> bool {
    // SAFETY: as above.
    unsafe {
        let window = raw(handle);
        if IsZoomed(window).as_bool() && is_on(handle, area) {
            return true;
        }
        let _ = ShowWindowAsync(window, SW_RESTORE);
        let inset = |size: u32| (size / 8) as i32;
        let moved = SetWindowPos(
            window,
            None,
            area.x + inset(area.width),
            area.y + inset(area.height),
            area.width as i32 - 2 * inset(area.width),
            area.height as i32 - 2 * inset(area.height),
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS,
        )
        .is_ok();
        let _ = ShowWindowAsync(window, SW_SHOWMAXIMIZED);
        moved
    }
}

/// Asks a window to close, like its own X button.
pub fn request_close(handle: isize) -> bool {
    // SAFETY: no preconditions.
    unsafe { PostMessageW(Some(raw(handle)), WM_CLOSE, WPARAM(0), LPARAM(0)) }.is_ok()
}

pub fn foreground() -> isize {
    // SAFETY: no preconditions.
    unsafe { GetForegroundWindow() }.0 as isize
}

/// Brings a window forward even when another program has the focus, by borrowing that program's input
/// queue for the call. Never while this account isn't the one at the PC.
pub fn activate(handle: isize) -> bool {
    if handle == 0 || !crate::session::is_interactive() {
        return false;
    }
    let window = raw(handle);
    // SAFETY: the input queues are attached only for the calls in between, and always detached again.
    unsafe {
        if !IsWindow(Some(window)).as_bool() {
            return false;
        }
        if IsIconic(window).as_bool() {
            let _ = ShowWindow(window, SW_RESTORE);
        }
        let front = GetForegroundWindow();
        if front == window {
            return true;
        }
        let (ours, theirs) = (GetCurrentThreadId(), GetWindowThreadProcessId(front, None));
        let attached = theirs != 0 && theirs != ours && AttachThreadInput(ours, theirs, true).as_bool();
        let _ = BringWindowToTop(window);
        let ok = SetForegroundWindow(window).as_bool();
        if attached {
            let _ = AttachThreadInput(ours, theirs, false);
        }
        ok
    }
}

// ── going back to a game ───────────────────────────────────────────────────────────────────────

/// A window with its program, so neither a new window nor a new program with the same number is taken for it.
fn identity_of(handle: isize) -> Option<WindowIdentity> {
    let process = Process::open(process_of(handle))?;
    // the window could have been replaced while its process was read
    (process_of(handle) == process.id()).then(|| WindowIdentity {
        handle,
        process_id: process.id(),
        started: process.created(),
        process: file_stem(&process.image()),
    })
}

/// What the user is in right now, to go back to after our own window: a window Alt + Tab would offer, or the
/// game behind its launcher.
pub fn in_front() -> Option<WindowIdentity> {
    let front = identity_of(foreground())?;
    let mut windows = vec![front.clone()];
    match game_behind(&front.process) {
        Some(game) => windows.extend(of_processes(&processes::ids(&[game])).iter().filter_map(|w| identity_of(w.handle))),
        None => drop(read(front.handle)?),
    }
    // SAFETY: no preconditions.
    resume_target(&windows, front.handle, unsafe { GetCurrentProcessId() })
}

/// Brings that window forward, or the one its program has now: a game may make a new one meanwhile.
pub fn return_to(saved: &WindowIdentity) -> bool {
    if identity_of(saved.handle).is_some_and(|now| now.same_window(saved)) {
        return activate(saved.handle);
    }
    let same = |w: &Window| identity_of(w.handle).is_some_and(|now| now.same_process(saved));
    of_processes(&[saved.process_id]).iter().find(|w| same(w)).is_some_and(|w| activate(w.handle))
}

// ── the window switcher ────────────────────────────────────────────────────────────────────────

/// A window Alt + Tab would offer.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Switchable {
    pub identity: WindowIdentity,
    pub title: String,
    pub class: String,
    /// "Steamwebhelper", for the line under the title.
    pub program: String,
    pub image: String,
}

pub fn read(handle: isize) -> Option<Switchable> {
    let window = raw(handle);
    // SAFETY: no preconditions; the attribute is a 32-bit flag.
    let facts = unsafe {
        if handle == 0 || !IsWindowVisible(window).as_bool() {
            return None;
        }
        let style = GetWindowLongW(window, GWL_EXSTYLE) as u32;
        let mut cloaked = 0u32;
        let _ = DwmGetWindowAttribute(window, DWMWA_CLOAKED, (&raw mut cloaked).cast(), size_of::<u32>() as u32);
        WindowFacts {
            title: read_text(window, false),
            class: read_text(window, true),
            visible: true,
            cloaked: cloaked != 0,
            has_owner: GetWindow(window, GW_OWNER).is_ok_and(|o| !o.is_invalid()),
            tool_window: style & WS_EX_TOOLWINDOW.0 != 0,
            app_window: style & WS_EX_APPWINDOW.0 != 0,
            own_process: process_of(handle) == GetCurrentProcessId(),
        }
    };
    if !should_list(&facts) {
        return None;
    }
    let process = Process::open(process_of(handle))?;
    // as in `identity_of`
    if process_of(handle) != process.id() {
        return None;
    }
    let name = file_stem(&process.image());
    Some(Switchable {
        identity: WindowIdentity { handle, process_id: process.id(), started: process.created(), process: name.clone() },
        title: facts.title,
        class: facts.class,
        program: process_display_name(&name),
        image: process.image(),
    })
}

pub fn switchable() -> Vec<Switchable> {
    handles().into_iter().filter_map(read).collect()
}

impl Switchable {
    /// The very same window, not a new one that got its number.
    fn still_there(&self) -> Option<Switchable> {
        read(self.identity.handle).filter(|now| now.identity.same_window(&self.identity) && now.class == self.class)
    }

    pub fn activate(&self) -> bool {
        self.still_there().is_some() && activate(self.identity.handle)
    }

    /// Its title has to be the same too: a window that shows something else now isn't what the user chose.
    pub fn request_close(&self) -> bool {
        self.still_there().is_some_and(|now| now.title == self.title) && request_close(self.identity.handle)
    }
}

// ── our own windows ────────────────────────────────────────────────────────────────────────────

/// Keeps one of our windows above everything, or lets it go back to normal.
pub fn set_topmost(handle: isize, on: bool) {
    // SAFETY: one of this process's windows.
    unsafe {
        let _ = SetWindowPos(
            raw(handle),
            Some(if on { HWND_TOPMOST } else { HWND_NOTOPMOST }),
            0,
            0,
            0,
            0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE,
        );
    }
}

/// Takes the frame off one of our windows, so what it draws reaches the edges of the area it is given.
/// Windows adds a caption to every window made without a style, and with it a border on three sides.
pub fn remove_frame(handle: isize) {
    // SAFETY: as above.
    unsafe {
        let visible = GetWindowLongPtrW(raw(handle), GWL_STYLE) as u32 & WS_VISIBLE.0;
        SetWindowLongPtrW(raw(handle), GWL_STYLE, (WS_POPUP.0 | visible) as isize);
        let _ = SetWindowPos(raw(handle), None, 0, 0, 0, 0, SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}

/// Puts one of our windows on an area of the desktop, in real pixels.
pub fn set_bounds(handle: isize, area: Rect) {
    // SAFETY: as above.
    unsafe {
        let _ = SetWindowPos(raw(handle), None, area.x, area.y, area.width as i32, area.height as i32, SWP_NOZORDER | SWP_NOACTIVATE);
    }
}

/// Where one of our windows lies when it isn't minimized.
#[derive(Clone, Copy, Debug)]
pub struct Placement {
    how: WINDOWPLACEMENT,
    rect: Option<Rect>,
}

pub fn placement(handle: isize) -> Option<Placement> {
    let mut how = WINDOWPLACEMENT { length: size_of::<WINDOWPLACEMENT>() as u32, ..Default::default() };
    // SAFETY: the struct announces its size.
    unsafe { GetWindowPlacement(raw(handle), &mut how) }.ok()?;
    if how.showCmd != SW_SHOWMINIMIZED.0 as u32 {
        return Some(Placement { how, rect: rect_of(handle) });
    }
    let to = if how.flags.contains(WPF_RESTORETOMAXIMIZED) { SW_SHOWMAXIMIZED } else { SW_SHOWNORMAL };
    how.showCmd = to.0 as u32;
    Some(Placement { how, rect: None })
}

/// Puts one of our windows back where it was. Windows moves windows when their screen goes away, and not
/// always back when it returns.
pub fn put_back(handle: isize, was: &Placement) {
    let maximized = was.how.showCmd == SW_SHOWMAXIMIZED.0 as u32;
    // SAFETY: one of this process's windows, and structs that announce their size.
    unsafe {
        let same_screen = || {
            was.rect.is_some_and(|r| {
                let r = RECT { left: r.x, top: r.y, right: r.x + r.width as i32, bottom: r.y + r.height as i32 };
                MonitorFromRect(&r, MONITOR_DEFAULTTONEAREST) == MonitorFromWindow(raw(handle), MONITOR_DEFAULTTONEAREST)
            })
        };
        if if maximized { IsZoomed(raw(handle)).as_bool() && same_screen() } else { was.rect.is_some() && was.rect == rect_of(handle) } {
            return;
        }
        let mut how = was.how;
        // Maximized right away, it would stay on the screen it is on now.
        if maximized {
            how.showCmd = SW_SHOWNOACTIVATE.0 as u32;
        }
        let _ = SetWindowPlacement(raw(handle), &how);
        if maximized {
            let _ = ShowWindow(raw(handle), SW_SHOWMAXIMIZED);
        }
    }
}

pub fn show(handle: isize, visible: bool) {
    // SAFETY: as above.
    unsafe {
        let _ = ShowWindow(raw(handle), if visible { SW_SHOW } else { SW_HIDE });
    }
}

pub fn is_minimized(handle: isize) -> bool {
    // SAFETY: no preconditions; a window that is gone isn't minimized.
    unsafe { IsIconic(raw(handle)) }.as_bool()
}

/// Shows one of our windows over a game without taking anything from it: neither the focus nor a click.
pub fn show_as_notice(handle: isize) {
    // SAFETY: as above.
    unsafe {
        let style = GetWindowLongPtrW(raw(handle), GWL_EXSTYLE);
        SetWindowLongPtrW(raw(handle), GWL_EXSTYLE, style | (WS_EX_NOACTIVATE.0 | WS_EX_TRANSPARENT.0) as isize);
        let _ = ShowWindow(raw(handle), SW_SHOWNOACTIVATE);
    }
}
