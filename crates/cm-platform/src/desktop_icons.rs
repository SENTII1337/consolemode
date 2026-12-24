//! Reads and moves the desktop icons through the shell's own view of the desktop (IShellWindows →
//! the desktop's IShellBrowser → IFolderView): the documented route, instead of poking at
//! Explorer's list view from another process (ported from 1.7's DesktopIcons, issue #30).
//! Each call runs on its own STA thread: the shell objects live in Explorer and want one.
//! The rules for what to put back are in cm_core::desktop_icons.
//!
//! Every COM call below is a plain one on a live interface, made on the thread that got it.

use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Condvar, Mutex, mpsc};
use std::thread::JoinHandle;
use std::time::Duration;

use cm_core::desktop_icons::{DesktopIcon, moves};
use cm_core::log;
use windows::{
    Win32::{
        Foundation::POINT,
        System::{
            Com::{CLSCTX_ALL, CoCreateInstance, CoTaskMemFree, IServiceProvider},
            Variant::VARIANT,
        },
        UI::Shell::{
            Common::{ITEMIDLIST, STRRET},
            IFolderView, IFolderView2, IShellBrowser, IShellFolder, IShellWindows, SHGDN_FORPARSING, SID_STopLevelBrowser, SVGIO_ALLVIEW,
            SVSI_POSITIONITEM, SWC_DESKTOP, SWFO_NEEDDISPATCH, ShellWindows, StrRetToStrW,
        },
    },
    core::{Interface, PWSTR},
};

/// Icons are only a nicety, so an Explorer that hangs doesn't hold up a session for longer than this.
const LIMIT: Duration = Duration::from_secs(3);

/// Every icon and its position. Err (Portuguese, for the log) when they can't be read or Windows
/// arranges them itself (then there is nothing to put back).
pub fn read() -> Result<Vec<DesktopIcon>, String> {
    on_sta(|_| {
        let desktop = DesktopView::open()?;
        if desktop.auto_arrange() {
            return Err("organização automática ligada; posições não salvas".into());
        }
        let mut icons = Vec::new();
        for (name, pidl) in desktop.items() {
            // SAFETY: an item of this view, valid until it is dropped.
            if let Ok(p) = unsafe { desktop.view.GetItemPosition(pidl) } {
                icons.push(DesktopIcon { name, x: p.x, y: p.y });
            }
        }
        Ok(icons)
    })
}

/// Puts the given icons where they were. Returns how many moved.
pub fn move_icons(icons: &[DesktopIcon]) -> Result<usize, String> {
    if icons.is_empty() {
        return Ok(0);
    }
    let wanted: Vec<DesktopIcon> = icons.to_vec();
    on_sta(move |wanted_still| {
        let desktop = DesktopView::open()?;
        if desktop.auto_arrange() {
            return Err("organização automática ligada".into());
        }
        let mut moved = 0;
        for (name, pidl) in desktop.items() {
            if !wanted_still() {
                break;
            }
            let Some(icon) = wanted.iter().find(|i| i.name.eq_ignore_ascii_case(&name)) else { continue };
            let point = POINT { x: icon.x, y: icon.y };
            let list = [pidl];
            // SAFETY: one item of this view and its position, both alive during the call.
            if unsafe { desktop.view.SelectAndPositionItems(1, list.as_ptr(), Some(&point), SVSI_POSITIONITEM.0 as u32) }.is_ok() {
                moved += 1;
            }
        }
        Ok(moved)
    })
}

/// FWF_NOICONS: the switch behind the desktop's View → Show desktop icons.
const FWF_NOICONS: u32 = 0x1000;

/// Whether the desktop icons are showing now (changes nothing; 1.7 `DesktopIcons.IsShowing`).
pub fn showing() -> Result<bool, String> {
    on_sta(|_| Ok(DesktopView::open()?.flags()? & FWF_NOICONS == 0))
}

/// Hides or shows the desktop icons (1.7 `DesktopIcons.SetHidden`, issue #210). Ok(true) when it
/// changed them, Ok(false) when they already were that way.
pub fn set_hidden(hide: bool) -> Result<bool, String> {
    on_sta(move |wanted_still| {
        let desktop = DesktopView::open()?;
        if !wanted_still() {
            return Err(LATE.into());
        }
        if (desktop.flags()? & FWF_NOICONS != 0) == hide {
            return Ok(false);
        }
        let view: IFolderView2 = desktop.view.cast().map_err(|e| format!("IFolderView2: {e}"))?;
        // SAFETY: no preconditions.
        unsafe { view.SetCurrentFolderFlags(FWF_NOICONS, if hide { FWF_NOICONS } else { 0 }) }
            .map_err(|e| format!("SetCurrentFolderFlags: {e}"))?;
        Ok(true)
    })
}

// ── after a change of screens ──────────────────────────────────────────────────────────────────

/// Explorer may rearrange the icons for several seconds after a change of screens, so they are looked at
/// after each of these pauses.
const PAUSES: [Duration; 3] = [Duration::from_millis(1500), Duration::from_millis(2500), Duration::from_millis(4000)];

#[derive(Clone, Copy, Default, PartialEq, Eq)]
enum End {
    #[default]
    WhenDone,
    /// The program is closing: the first look has to do.
    Soon,
    Now,
}

#[derive(Default)]
struct Ending {
    how: Mutex<End>,
    changed: Condvar,
}

/// Icons on their way back to their places, on a thread of its own.
#[derive(Default)]
pub struct Returning {
    end: Arc<Ending>,
    thread: Option<JoinHandle<()>>,
}

impl Returning {
    pub fn start(icons: Vec<DesktopIcon>) -> Self {
        let end = Arc::<Ending>::default();
        let shared = end.clone();
        let thread = std::thread::Builder::new().name("icons".into()).spawn(move || put_back(&icons, &shared)).ok();
        Self { end, thread }
    }

    /// No icon moves any more when this returns: a new session is about to record where they are.
    pub fn stop(&mut self) {
        self.finish(End::Now);
    }

    fn finish(&mut self, how: End) {
        if let Some(thread) = self.thread.take() {
            *self.end.how.lock().unwrap_or_else(|e| e.into_inner()) = how;
            self.end.changed.notify_all();
            let _ = thread.join();
        }
    }
}

impl Drop for Returning {
    fn drop(&mut self) {
        self.finish(End::Soon);
    }
}

fn put_back(icons: &[DesktopIcon], end: &Ending) {
    let mut total = 0;
    for (look, pause) in PAUSES.into_iter().enumerate() {
        let go_on = |end: &mut End| *end == End::WhenDone || (*end == End::Soon && look == 0);
        let how = end.how.lock().unwrap_or_else(|e| e.into_inner());
        let (how, _) = end.changed.wait_timeout_while(how, pause, go_on).unwrap_or_else(|e| e.into_inner());
        match *how {
            End::Now => return,
            End::Soon if look > 0 => break,
            _ => {}
        }
        drop(how);
        let moved = read().and_then(|now| {
            let moves = moves(icons, &now);
            if moves.is_empty() { Ok(0) } else { move_icons(&moves) }
        });
        match moved {
            Ok(count) => total += count,
            Err(e) => {
                log!("Ícones da área de trabalho: {e}");
                break;
            }
        }
    }
    log!("Ícones da área de trabalho: {total} reposicionados");
}

const LATE: &str = "o Explorer não respondeu";

/// `work` hears whether someone still waits for it: an Explorer that answers late must not change the
/// desktop after the session has gone on.
fn on_sta<T: Send + 'static>(work: impl FnOnce(&dyn Fn() -> bool) -> Result<T, String> + Send + 'static) -> Result<T, String> {
    let (tx, rx) = mpsc::channel();
    let given_up = Arc::new(AtomicBool::new(false));
    let late = given_up.clone();
    std::thread::Builder::new()
        .name("desktop-icons".into())
        .spawn(move || {
            let com = crate::com::Apartment::single();
            let result = work(&|| !late.load(Ordering::Acquire));
            drop(com);
            let _ = tx.send(result);
        })
        .map_err(|e| e.to_string())?;
    rx.recv_timeout(LIMIT).unwrap_or_else(|_| {
        given_up.store(true, Ordering::Release);
        Err(LATE.into())
    })
}

/// The desktop's folder view and folder; frees every item id it hands out.
struct DesktopView {
    view: IFolderView,
    folder: IShellFolder,
    pidls: std::cell::RefCell<Vec<*mut ITEMIDLIST>>,
}

impl DesktopView {
    fn open() -> Result<DesktopView, String> {
        let e = |what: &str| {
            let what = what.to_string();
            move |err: windows::core::Error| format!("{what}: {err}")
        };
        // SAFETY: the variants outlive the call that reads them.
        unsafe {
            let windows_: IShellWindows = CoCreateInstance(&ShellWindows, None, CLSCTX_ALL).map_err(e("ShellWindows"))?;
            let location = VARIANT::from(0i32); // CSIDL_DESKTOP
            let root = VARIANT::default();
            let mut hwnd = 0i32;
            let dispatch = windows_
                .FindWindowSW(&location, &root, SWC_DESKTOP, &mut hwnd, SWFO_NEEDDISPATCH)
                .map_err(|_| "a área de trabalho do Explorer não foi encontrada".to_string())?;
            let provider: IServiceProvider = dispatch.cast().map_err(e("IServiceProvider"))?;
            let browser: IShellBrowser = provider.QueryService(&SID_STopLevelBrowser).map_err(e("IShellBrowser"))?;
            let shell_view = browser.QueryActiveShellView().map_err(e("QueryActiveShellView"))?;
            let view: IFolderView = shell_view.cast().map_err(e("IFolderView"))?;
            let folder: IShellFolder = view.GetFolder().map_err(e("GetFolder"))?;
            Ok(DesktopView { view, folder, pidls: Default::default() })
        }
    }

    fn flags(&self) -> Result<u32, String> {
        let view: IFolderView2 = self.view.cast().map_err(|e| format!("IFolderView2: {e}"))?;
        // SAFETY: no preconditions.
        unsafe { view.GetCurrentFolderFlags() }.map_err(|e| format!("GetCurrentFolderFlags: {e}"))
    }

    /// GetAutoArrange answers S_OK (0) when the icons are arranged automatically and S_FALSE (1)
    /// when not; the wrapper turns both into Ok, so the raw result is read.
    fn auto_arrange(&self) -> bool {
        // SAFETY: the interface's own method, called with itself.
        unsafe { (Interface::vtable(&self.view).GetAutoArrange)(Interface::as_raw(&self.view)).0 == 0 }
    }

    /// Each icon's parsing name with its item id (valid until drop).
    fn items(&self) -> Vec<(String, *const ITEMIDLIST)> {
        let mut out = Vec::new();
        // SAFETY: no preconditions.
        let Ok(count) = (unsafe { self.view.ItemCount(SVGIO_ALLVIEW) }) else { return out };
        for i in 0..count {
            // SAFETY: no preconditions; the item id is freed in `drop`.
            let Ok(pidl) = (unsafe { self.view.Item(i) }) else { continue };
            if pidl.is_null() {
                continue;
            }
            self.pidls.borrow_mut().push(pidl);
            if let Some(name) = self.parsing_name(pidl).filter(|n| !n.trim().is_empty()) {
                out.push((name, pidl as *const ITEMIDLIST));
            }
        }
        out
    }

    fn parsing_name(&self, pidl: *const ITEMIDLIST) -> Option<String> {
        // SAFETY: `strret` is what the folder filled for this item; the text it turns into is freed here.
        unsafe {
            let mut strret = STRRET::default();
            self.folder.GetDisplayNameOf(pidl, SHGDN_FORPARSING, &mut strret).ok()?;
            let mut text = PWSTR::null();
            StrRetToStrW(&mut strret, Some(pidl), &mut text).ok()?;
            let name = text.to_string().ok();
            CoTaskMemFree(Some(text.0 as *const _));
            name
        }
    }
}

impl Drop for DesktopView {
    fn drop(&mut self) {
        for pidl in self.pidls.borrow_mut().drain(..) {
            // SAFETY: allocated by the view for this struct, and given to nobody who outlives it.
            unsafe { CoTaskMemFree(Some(pidl as *const _)) };
        }
    }
}
