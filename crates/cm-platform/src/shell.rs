//! One small Win32 thread for what needs a window and a message loop outside the interface: the tray
//! icon, global keyboard shortcuts, black curtains, and Windows' notices about screens, devices, power
//! and the session. It sleeps until Windows or the app has something for it.

use std::collections::VecDeque;
use std::sync::{Arc, Mutex, mpsc};
use std::thread::JoinHandle;
use std::time::{Duration, Instant};

use cm_core::display::Rect;
use cm_core::log;
use windows::Win32::Foundation::{HWND, LPARAM, LRESULT, POINT, WPARAM};
use windows::Win32::Graphics::Gdi::{BLACK_BRUSH, GetStockObject, HBRUSH};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::System::RemoteDesktop::{NOTIFY_FOR_THIS_SESSION, WTSRegisterSessionNotification, WTSUnRegisterSessionNotification};
use windows::Win32::System::Shutdown::{ShutdownBlockReasonCreate, ShutdownBlockReasonDestroy};
use windows::Win32::System::Threading::GetCurrentThreadId;
use windows::Win32::UI::Accessibility::{HWINEVENTHOOK, SetWinEventHook, UnhookWinEvent};
use windows::Win32::UI::Input::KeyboardAndMouse::{
    HOT_KEY_MODIFIERS, MOD_ALT, MOD_CONTROL, MOD_NOREPEAT, MOD_SHIFT, RegisterHotKey, UnregisterHotKey, VK_ESCAPE,
};
use windows::Win32::UI::Shell::{
    NIF_ICON, NIF_INFO, NIF_MESSAGE, NIF_SHOWTIP, NIF_TIP, NIIF_NOSOUND, NIIF_USER, NIM_ADD, NIM_DELETE, NIM_MODIFY, NIM_SETVERSION,
    NIN_BALLOONUSERCLICK, NIN_SELECT, NINF_KEY, NOTIFYICON_VERSION_4, NOTIFYICONDATAW, Shell_NotifyIconW,
};
use windows::Win32::UI::WindowsAndMessaging::*;
use windows::core::{PCWSTR, w};

use crate::text::wide;
use crate::{registry, session, steam};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ShellEvent {
    /// The tray icon or its first menu item.
    Show,
    /// Enter console mode, or go back to the desktop.
    Toggle,
    Panel,
    Quit,
    /// Ctrl + Alt + Shift + R: bring the desktop back, whatever is on screen.
    Emergency,
    DisplaysChanged,
    DevicesChanged,
    Suspending,
    Resumed,
    /// This account got the PC (true) or gave it up: lock, another user, a remote session.
    Interactive(bool),
    /// Esc on a black screen.
    CurtainEscape,
    /// The user is signing out or Windows is closing.
    SigningOut,
    /// Another window came to the front, or Steam started or ended a game. Only while asked for.
    ProgramsChanged,
}

/// Which global keyboard shortcuts are registered.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct HotKeys {
    /// Only while a session or a recovery is open.
    pub emergency: bool,
    pub toggle: bool,
}

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct TrayMenu {
    pub tooltip: String,
    pub show: String,
    /// "Enter Console Mode" or "Back to the desktop".
    pub toggle: String,
    pub toggle_enabled: bool,
    /// None outside a session.
    pub panel: Option<String>,
    pub quit: String,
    /// What Windows shows when it is closing and has to wait for the desktop.
    pub closing: String,
}

/// What the app does with what happens here. Both run on the shell thread and must return at once.
pub struct Reactions {
    pub notify: Box<dyn Fn(ShellEvent) + Send>,
    /// Whether the screens are still those of a session. Windows, when it is closing, waits until they aren't.
    pub is_away: Box<dyn Fn() -> bool + Send>,
}

enum Order {
    Menu(TrayMenu),
    Notice(String, String),
    HotKeys(HotKeys),
    Curtains(Vec<Rect>, mpsc::Sender<bool>),
    CloseCurtains(mpsc::Sender<bool>),
    Follow(bool),
    Stop,
}

const TRAY_MESSAGE: u32 = WM_APP + 1;
const ORDERS: u32 = WM_APP + 2;
const PROGRAMS: u32 = WM_APP + 3;
const DESKTOP: u32 = WM_APP + 4;
/// The tray icon chosen with the keyboard.
const NIN_KEYSELECT: u32 = NIN_SELECT | NINF_KEY;
const RECHECK: usize = 1;
const EMERGENCY: i32 = 0x434d;
const TOGGLE: i32 = 0x434e;
const WINDOW_CLASS: PCWSTR = w!("ConsoleModeShell");
const CURTAIN_CLASS: PCWSTR = w!("ConsoleModeCurtain");
/// Windows, when it is closing, isn't kept waiting for the desktop longer than this.
const LAST_WAIT: Duration = Duration::from_secs(20);
/// Milliseconds between looks at who has the PC, in case Windows' own notice didn't come. Each pause is
/// twice as long as the one before.
const SOON: u32 = 1000;
const SELDOM: u32 = 16_000;

struct State {
    reactions: Reactions,
    orders: Arc<Mutex<VecDeque<Order>>>,
    tray: Option<NOTIFYICONDATAW>,
    menu: TrayMenu,
    keys: HotKeys,
    curtains: Vec<HWND>,
    interactive: bool,
    /// Windows announces a lock and a change of user to this window.
    told: bool,
    /// While this account doesn't have the PC: the notice of the desktop coming back, and the next look.
    away: Option<(EventHook, u32)>,
    follow: Option<Follow>,
    taskbar_created: u32,
}

/// One kind of event that Windows announces to this thread as a message. Nothing is put into another
/// program.
struct EventHook(HWINEVENTHOOK);

impl EventHook {
    fn new(event: u32) -> Self {
        // SAFETY: a hook without a library, for this thread, which takes messages. Removed on drop.
        Self(unsafe { SetWinEventHook(event, event, None, Some(announced), 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS) })
    }
}

impl Drop for EventHook {
    fn drop(&mut self) {
        // SAFETY: the hook of this thread, or none.
        let _ = unsafe { UnhookWinEvent(self.0) };
    }
}

/// What Windows is asked to announce during a session.
struct Follow {
    _front: EventHook,
    _steam: Option<registry::Watch>,
}

impl Follow {
    fn new(window: HWND) -> Self {
        let to = window.0 as isize;
        Self { _front: EventHook::new(EVENT_SYSTEM_FOREGROUND), _steam: registry::Watch::user(steam::KEY, move || programs_changed(to)) }
    }
}

fn programs_changed(window: isize) {
    // SAFETY: posting to a window that is gone only fails.
    let _ = unsafe { PostMessageW(Some(HWND(window as *mut _)), PROGRAMS, WPARAM(0), LPARAM(0)) };
}

unsafe extern "system" fn announced(_: HWINEVENTHOOK, event: u32, _: HWND, _: i32, _: i32, _: u32, _: u32) {
    let message = if event == EVENT_SYSTEM_DESKTOPSWITCH { DESKTOP } else { PROGRAMS };
    // SAFETY: a look at the windows of this process, by a class name of its own, and a message to one.
    unsafe {
        if let Some(window) = own_window() {
            let _ = PostMessageW(Some(window), message, WPARAM(0), LPARAM(0));
        }
    }
}

/// The window of the thread this runs on.
unsafe fn own_window() -> Option<HWND> {
    // SAFETY: no preconditions.
    unsafe {
        let mut after = None;
        while let Ok(window) = FindWindowExW(None, after, WINDOW_CLASS, None) {
            if GetWindowThreadProcessId(window, None) == GetCurrentThreadId() {
                return Some(window);
            }
            after = Some(window);
        }
        None
    }
}

/// The running thread. Dropping it removes the tray icon, the shortcuts and the curtains.
pub struct Shell {
    window: isize,
    orders: Arc<Mutex<VecDeque<Order>>>,
    thread: Option<JoinHandle<()>>,
}

impl Shell {
    /// `icon`: the app's .ico file.
    pub fn start(icon: &'static [u8], reactions: Reactions) -> Result<Self, String> {
        let orders: Arc<Mutex<VecDeque<Order>>> = Arc::default();
        let queue = orders.clone();
        let (ready, started) = mpsc::sync_channel(1);
        let thread = std::thread::Builder::new()
            .name("shell".into())
            .spawn(move || run(icon, reactions, queue, &ready))
            .map_err(|e| e.to_string())?;
        let window = started.recv().map_err(|e| e.to_string())??;
        Ok(Self { window, orders, thread: Some(thread) })
    }

    fn send(&self, order: Order) {
        self.orders.lock().unwrap_or_else(|e| e.into_inner()).push_back(order);
        // SAFETY: posting to a window that is gone only fails.
        let _ = unsafe { PostMessageW(Some(HWND(self.window as *mut _)), ORDERS, WPARAM(0), LPARAM(0)) };
    }

    pub fn set_menu(&self, menu: TrayMenu) {
        self.send(Order::Menu(menu));
    }

    /// A quiet Windows notification from the tray icon.
    pub fn notice(&self, title: &str, text: &str) {
        self.send(Order::Notice(title.into(), text.into()));
    }

    pub fn set_hot_keys(&self, keys: HotKeys) {
        self.send(Order::HotKeys(keys));
    }

    /// Covers these areas with black. False when Windows refused one of them; then none stays.
    pub fn show_curtains(&self, areas: &[Rect]) -> bool {
        self.ask(|done| Order::Curtains(areas.to_vec(), done))
    }

    pub fn close_curtains(&self) {
        self.ask(Order::CloseCurtains);
    }

    /// Announces [`ShellEvent::ProgramsChanged`] for something that was noticed elsewhere.
    pub fn programs_changed(&self) {
        programs_changed(self.window);
    }

    /// Whether to announce [`ShellEvent::ProgramsChanged`].
    pub fn follow_programs(&self, on: bool) {
        self.send(Order::Follow(on));
    }

    fn ask(&self, order: impl FnOnce(mpsc::Sender<bool>) -> Order) -> bool {
        let (done, answer) = mpsc::channel();
        self.send(order(done));
        answer.recv_timeout(Duration::from_secs(5)).unwrap_or(false)
    }
}

impl Drop for Shell {
    fn drop(&mut self) {
        self.send(Order::Stop);
        if let Some(thread) = self.thread.take() {
            let _ = thread.join();
        }
    }
}

/// The 32-pixel image of an .ico file, as an icon handle.
fn load_icon(ico: &[u8]) -> Option<HICON> {
    let count = u16::from_le_bytes(ico.get(4..6)?.try_into().ok()?) as usize;
    let entry = (0..count).map(|i| 6 + 16 * i).find(|at| ico.get(*at) == Some(&32)).unwrap_or(6);
    let number = |at: usize| ico.get(at..at + 4).and_then(|b| b.try_into().ok()).map(u32::from_le_bytes);
    let (size, offset) = (number(entry + 8)? as usize, number(entry + 12)? as usize);
    // SAFETY: the slice is the resource of one image, checked against the file's length.
    unsafe { CreateIconFromResourceEx(ico.get(offset..offset + size)?, true, 0x0003_0000, 32, 32, LR_DEFAULTCOLOR) }.ok()
}

fn run(icon: &[u8], reactions: Reactions, orders: Arc<Mutex<VecDeque<Order>>>, ready: &mpsc::SyncSender<Result<isize, String>>) {
    // SAFETY: class structs and names live through registration. The window's user data points to `state`,
    // which outlives the window: the loop below only ends after the window was destroyed.
    unsafe {
        let module = GetModuleHandleW(None).unwrap_or_default();
        RegisterClassW(&WNDCLASSW {
            lpfnWndProc: Some(window_proc),
            hInstance: module.into(),
            lpszClassName: WINDOW_CLASS,
            ..Default::default()
        });
        RegisterClassW(&WNDCLASSW {
            lpfnWndProc: Some(curtain_proc),
            hInstance: module.into(),
            lpszClassName: CURTAIN_CLASS,
            hbrBackground: HBRUSH(GetStockObject(BLACK_BRUSH).0),
            ..Default::default()
        });
        // a normal hidden window: message-only ones don't get broadcasts
        let window = match CreateWindowExW(
            WS_EX_TOOLWINDOW,
            WINDOW_CLASS,
            w!("Console Mode"),
            WS_POPUP,
            0,
            0,
            0,
            0,
            None,
            None,
            Some(module.into()),
            None,
        ) {
            Ok(window) => window,
            Err(e) => {
                let _ = ready.send(Err(e.to_string()));
                return;
            }
        };
        let icon = load_icon(icon);
        let mut state = Box::new(State {
            reactions,
            orders,
            tray: None,
            menu: TrayMenu::default(),
            keys: HotKeys::default(),
            curtains: Vec::new(),
            interactive: session::is_interactive(),
            told: false,
            away: None,
            follow: None,
            taskbar_created: RegisterWindowMessageW(w!("TaskbarCreated")),
        });
        state.tray = Some(NOTIFYICONDATAW {
            cbSize: size_of::<NOTIFYICONDATAW>() as u32,
            hWnd: window,
            uID: 1,
            uFlags: NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP,
            uCallbackMessage: TRAY_MESSAGE,
            hIcon: icon.unwrap_or_default(),
            ..Default::default()
        });
        SetWindowLongPtrW(window, GWLP_USERDATA, &raw mut *state as isize);
        state.told = WTSRegisterSessionNotification(window, NOTIFY_FOR_THIS_SESSION).is_ok();
        if !state.told {
            log!("Sessão: avisos de bloqueio indisponíveis");
        }
        state.refresh_session(window, true);
        let _ = ready.send(Ok(window.0 as isize));
        let mut message = MSG::default();
        while GetMessageW(&mut message, None, 0, 0).0 > 0 {
            let _ = TranslateMessage(&message);
            DispatchMessageW(&message);
        }
        if let Some(icon) = icon {
            let _ = DestroyIcon(icon);
        }
    }
}

impl State {
    fn emit(&self, event: ShellEvent) {
        (self.reactions.notify)(event);
    }

    /// Windows ends every program once it has answered this message. The desktop goes back first, and with
    /// it the curtains, so orders are still taken here.
    fn wait_for_the_desktop(&mut self, window: HWND) {
        let until = Instant::now() + LAST_WAIT;
        while (self.reactions.is_away)() && Instant::now() < until && self.take_orders(window) {
            std::thread::sleep(Duration::from_millis(10));
        }
        // SAFETY: this thread's own window.
        let _ = unsafe { ShutdownBlockReasonDestroy(window) };
    }

    /// Reads again whether this account has the PC. While it doesn't, Windows also announces a change of
    /// the desktop on screen: there is no notice of its own for the end of an elevation prompt. `soon`:
    /// something changed just now, and the answer may too.
    fn refresh_session(&mut self, window: HWND, soon: bool) {
        let now = session::is_interactive();
        if now && self.told {
            if self.away.take().is_some() {
                // SAFETY: a timer of this thread's own window.
                let _ = unsafe { KillTimer(Some(window), RECHECK) };
            }
        } else {
            let (hook, last) = self.away.take().unwrap_or_else(|| (EventHook::new(EVENT_SYSTEM_DESKTOPSWITCH), 0));
            let pause = if soon { SOON } else { (last * 2).clamp(SOON, SELDOM) };
            self.away = Some((hook, pause));
            // SAFETY: as above. The same timer again replaces the first.
            unsafe { SetTimer(Some(window), RECHECK, pause, None) };
        }
        if now != self.interactive {
            self.interactive = now;
            self.emit(ShellEvent::Interactive(now));
        }
    }

    fn add_tray(&mut self) {
        let Some(tray) = &mut self.tray else { return };
        // SAFETY: the struct announces its size; Windows copies it.
        unsafe {
            if Shell_NotifyIconW(NIM_ADD, tray).as_bool() {
                tray.Anonymous.uVersion = NOTIFYICON_VERSION_4;
                let _ = Shell_NotifyIconW(NIM_SETVERSION, tray);
            }
        }
    }

    /// False: the window should close.
    fn take_orders(&mut self, window: HWND) -> bool {
        loop {
            let Some(order) = self.orders.lock().unwrap_or_else(|e| e.into_inner()).pop_front() else { return true };
            match order {
                Order::Menu(menu) => {
                    let first = self.menu == TrayMenu::default();
                    if let Some(tray) = &mut self.tray {
                        copy(&mut tray.szTip, &menu.tooltip);
                    }
                    self.menu = menu;
                    if first {
                        self.add_tray();
                    } else if let Some(tray) = &self.tray {
                        // SAFETY: as in `add_tray`.
                        let _ = unsafe { Shell_NotifyIconW(NIM_MODIFY, tray) };
                    }
                }
                Order::Notice(title, text) => {
                    if let Some(tray) = self.tray {
                        let mut notice = tray;
                        notice.uFlags |= NIF_INFO;
                        notice.dwInfoFlags = NIIF_USER | NIIF_NOSOUND;
                        copy(&mut notice.szInfoTitle, &title);
                        copy(&mut notice.szInfo, &text);
                        // SAFETY: as in `add_tray`.
                        let _ = unsafe { Shell_NotifyIconW(NIM_MODIFY, &notice) };
                    }
                }
                Order::HotKeys(keys) => self.register_keys(window, keys),
                Order::Curtains(areas, done) => {
                    let ok = self.open_curtains(&areas);
                    let _ = done.send(ok);
                }
                Order::CloseCurtains(done) => {
                    self.close_curtains();
                    let _ = done.send(true);
                }
                Order::Follow(false) => self.follow = None,
                Order::Follow(true) if self.follow.is_some() => {}
                Order::Follow(true) => self.follow = Some(Follow::new(window)),
                Order::Stop => return false,
            }
        }
    }

    fn register_keys(&mut self, window: HWND, keys: HotKeys) {
        const MODIFIERS: HOT_KEY_MODIFIERS = HOT_KEY_MODIFIERS(MOD_CONTROL.0 | MOD_ALT.0 | MOD_SHIFT.0 | MOD_NOREPEAT.0);
        let set = |id: i32, key: char, on: bool, registered: &mut bool| {
            if on == *registered {
                return;
            }
            // SAFETY: shortcuts of this thread's own window.
            unsafe {
                if !on {
                    let _ = UnregisterHotKey(Some(window), id);
                    *registered = false;
                } else if RegisterHotKey(Some(window), id, MODIFIERS, key as u32).is_ok() {
                    *registered = true;
                } else {
                    log!("Sessão: atalho Ctrl+Alt+Shift+{key} já usado por outro programa");
                }
            }
        };
        set(EMERGENCY, 'R', keys.emergency, &mut self.keys.emergency);
        set(TOGGLE, 'C', keys.toggle, &mut self.keys.toggle);
    }

    fn open_curtains(&mut self, areas: &[Rect]) -> bool {
        self.close_curtains();
        for area in areas {
            // SAFETY: the class is registered. A curtain needs no data of its own: Esc goes to the owner thread's window.
            let window = unsafe {
                let module = GetModuleHandleW(None).unwrap_or_default();
                CreateWindowExW(
                    WS_EX_TOPMOST | WS_EX_TOOLWINDOW,
                    CURTAIN_CLASS,
                    w!(""),
                    WS_POPUP,
                    area.x,
                    area.y,
                    area.width as i32,
                    area.height as i32,
                    None,
                    None,
                    Some(module.into()),
                    None,
                )
            };
            match window {
                Ok(window) => {
                    // The game or the panel keeps the keyboard: curtains are also drawn again in the middle of a session.
                    // SAFETY: the window made above.
                    let _ = unsafe { ShowWindow(window, SW_SHOWNOACTIVATE) };
                    self.curtains.push(window);
                }
                Err(e) => {
                    log!("Cortina: {e}");
                    self.close_curtains();
                    return false;
                }
            }
        }
        true
    }

    fn close_curtains(&mut self) {
        for window in std::mem::take(&mut self.curtains) {
            // SAFETY: windows of this thread. One that Windows already closed is only an error.
            let _ = unsafe { DestroyWindow(window) };
        }
    }

    fn show_menu(&self, window: HWND, at: POINT) {
        const SHOW: usize = 1;
        const SWITCH: usize = 2;
        const PANEL: usize = 3;
        const QUIT: usize = 4;
        let menu = &self.menu;
        // SAFETY: the menu and its strings live until it is destroyed below. The foreground call and the
        // empty message are what lets a tray menu close when the user clicks elsewhere.
        let chosen = unsafe {
            let Ok(popup) = CreatePopupMenu() else { return };
            let add = |id: usize, text: &str, enabled: bool| {
                let text = wide(text);
                let _ = AppendMenuW(popup, if enabled { MF_STRING } else { MF_STRING | MF_GRAYED }, id, PCWSTR(text.as_ptr()));
            };
            add(SHOW, &menu.show, true);
            let _ = SetMenuDefaultItem(popup, SHOW as u32, 0);
            add(SWITCH, &menu.toggle, menu.toggle_enabled);
            if let Some(panel) = &menu.panel {
                add(PANEL, panel, true);
            }
            let _ = AppendMenuW(popup, MF_SEPARATOR, 0, PCWSTR::null());
            add(QUIT, &menu.quit, true);
            let _ = SetForegroundWindow(window);
            let chosen = TrackPopupMenuEx(popup, (TPM_RETURNCMD | TPM_RIGHTBUTTON).0, at.x, at.y, window, None).0;
            let _ = PostMessageW(Some(window), WM_NULL, WPARAM(0), LPARAM(0));
            let _ = DestroyMenu(popup);
            chosen as usize
        };
        match chosen {
            SHOW => self.emit(ShellEvent::Show),
            SWITCH => self.emit(ShellEvent::Toggle),
            PANEL => self.emit(ShellEvent::Panel),
            QUIT => self.emit(ShellEvent::Quit),
            _ => {}
        }
    }
}

/// Fills a fixed text field, leaving room for its final null.
fn copy(field: &mut [u16], text: &str) {
    field.fill(0);
    let last = field.len() - 1;
    for (to, from) in field[..last].iter_mut().zip(text.encode_utf16()) {
        *to = from;
    }
}

unsafe extern "system" fn window_proc(window: HWND, message: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    // SAFETY: user data is null or the State of `run`, which only this thread touches. Menus run a nested
    // message loop, so no reference is kept across `show_menu` other than the shared one it takes.
    unsafe {
        let state = GetWindowLongPtrW(window, GWLP_USERDATA) as *mut State;
        if state.is_null() {
            return DefWindowProcW(window, message, wparam, lparam);
        }
        match message {
            ORDERS => {
                if !(*state).take_orders(window) {
                    let _ = DestroyWindow(window);
                }
            }
            TRAY_MESSAGE => match (lparam.0 & 0xFFFF) as u32 {
                NIN_SELECT | NIN_KEYSELECT | NIN_BALLOONUSERCLICK => (*state).emit(ShellEvent::Show),
                WM_CONTEXTMENU => {
                    let at = POINT { x: (wparam.0 & 0xFFFF) as u16 as i16 as i32, y: (wparam.0 >> 16 & 0xFFFF) as u16 as i16 as i32 };
                    (*state).show_menu(window, at);
                }
                _ => {}
            },
            PROGRAMS => (*state).emit(ShellEvent::ProgramsChanged),
            WM_HOTKEY => match wparam.0 as i32 {
                // a shortcut pressed on the lock screen's side of the wall never acts here
                EMERGENCY if session::is_interactive() => (*state).emit(ShellEvent::Emergency),
                TOGGLE if session::is_interactive() => (*state).emit(ShellEvent::Toggle),
                _ => {}
            },
            DESKTOP => (*state).refresh_session(window, true),
            WM_TIMER if wparam.0 == RECHECK => (*state).refresh_session(window, false),
            WM_WTSSESSION_CHANGE => {
                if lparam.0 as u32 == session::session_id() {
                    session::note_session_change(wparam.0 as u32);
                }
                (*state).refresh_session(window, true);
            }
            WM_DISPLAYCHANGE => (*state).emit(ShellEvent::DisplaysChanged),
            // DBT_DEVNODES_CHANGED, arrival, removal
            WM_DEVICECHANGE if matches!(wparam.0, 0x7 | 0x8000 | 0x8004) => (*state).emit(ShellEvent::DevicesChanged),
            WM_POWERBROADCAST => {
                match wparam.0 as u32 {
                    PBT_APMSUSPEND => (*state).emit(ShellEvent::Suspending),
                    PBT_APMRESUMEAUTOMATIC => {
                        (*state).refresh_session(window, true);
                        (*state).emit(ShellEvent::Resumed);
                    }
                    _ => {}
                }
                return LRESULT(1);
            }
            WM_QUERYENDSESSION => {
                if ((*state).reactions.is_away)() {
                    let why = wide(&(*state).menu.closing);
                    let _ = ShutdownBlockReasonCreate(window, PCWSTR(why.as_ptr()));
                }
                return LRESULT(1);
            }
            // another program, or the user, called it off
            WM_ENDSESSION if wparam.0 == 0 => {
                let _ = ShutdownBlockReasonDestroy(window);
            }
            WM_ENDSESSION => {
                session::note_closing();
                (*state).emit(ShellEvent::SigningOut);
                (*state).wait_for_the_desktop(window);
            }
            WM_DESTROY => {
                (*state).follow = None;
                (*state).away = None;
                (*state).close_curtains();
                (*state).register_keys(window, HotKeys::default());
                let _ = WTSUnRegisterSessionNotification(window);
                if let Some(tray) = &(*state).tray {
                    let _ = Shell_NotifyIconW(NIM_DELETE, tray);
                }
                PostQuitMessage(0);
            }
            // Explorer restarted: the tray is empty
            created if created == (*state).taskbar_created && (*state).menu != TrayMenu::default() => (*state).add_tray(),
            _ => return DefWindowProcW(window, message, wparam, lparam),
        }
        LRESULT(0)
    }
}

unsafe extern "system" fn curtain_proc(window: HWND, message: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    // SAFETY: only documented calls on the window this message is for.
    unsafe {
        match message {
            WM_KEYDOWN if wparam.0 as u16 == VK_ESCAPE.0 => {
                log!("Cortina: Esc");
                if let Some(owner) = own_window() {
                    let state = GetWindowLongPtrW(owner, GWLP_USERDATA) as *mut State;
                    if !state.is_null() {
                        (*state).emit(ShellEvent::CurtainEscape);
                    }
                }
                LRESULT(0)
            }
            WM_SETCURSOR => {
                SetCursor(None);
                LRESULT(1)
            }
            _ => DefWindowProcW(window, message, wparam, lparam),
        }
    }
}
