//! Controllers. One thread owns SDL, reads every pad, and turns what it sees into messages: moves in
//! our windows, shortcuts, the Guide button's gestures. It also moves the pointer in launchers that
//! need a mouse, and steers Windows' Task View with a PlayStation pad.
//!
//! The thread reads only as often as something could use it (`Pace`): quickly while one of our windows is
//! in front or the pad is a mouse, ten times a second while it only waits for a shortcut, and not at all
//! while another account has the PC. Without a pad it sleeps until Windows says that something was
//! plugged in.

use std::{
    sync::{Arc, Condvar, Mutex, MutexGuard, PoisonError},
    thread::JoinHandle,
    time::{Duration, Instant},
};

use cm_core::{
    controller_battery::{self, BatteryReading, Power},
    controller_mouse::{MouseButton, PointerMotion, WheelMotion},
    launcher_pointer::{PointerOwner, PointerTarget},
    log,
    pads::{Action, GuideAction, GuideGesture, Holds, Navigator, Pace, Pad, PadKind, Purpose},
    shortcuts::{self, A, ALLOWED, B, BACK, Capture, DPAD_DOWN, DPAD_LEFT, DPAD_RIGHT, DPAD_UP, GUIDE, LB, RB, START, Slot, X, Y},
    task_view_keys::{TaskViewKey, TaskViewKeys, TaskViewPad},
};
use cm_platform::{hid, keys, launchers, pointer, windows_list};
use sdl3::{
    event::{Event, EventType},
    gamepad::{Axis, Button, ButtonLabel, Gamepad, GamepadType},
    joystick::{ConnectionState, PowerLevel},
};

/// A connected controller, as the settings and the status line show it.
#[derive(Clone, Debug, PartialEq)]
pub struct Controller {
    pub id: u32,
    pub kind: PadKind,
    pub name: String,
    pub wireless: Option<bool>,
    pub vendor: u16,
    pub product: u16,
}

#[derive(Clone, Debug)]
pub enum Input {
    /// A press in one of our windows, and the pad it came from.
    Action(Action, PadKind),
    /// The right stick, in steps of a page: positive is down.
    Scroll(f32),
    Shortcut(Slot, PadKind),
    Guide(GuideAction, PadKind),
    /// A long shortcut is more than half way, so what it opens can get ready.
    Coming,
    /// A pad was connected while the app was running.
    Connected,
    Controllers(Vec<Controller>),
    Batteries(Vec<BatteryReading>),
    /// The combination held right now while a shortcut is being recorded.
    Capturing(u16),
    Captured(u16),
    /// Everything the pads report, while the controller test is open.
    Test(Vec<Pad>),
}

/// What the rest of the app wants from the controllers right now.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Rules {
    /// This account is the one at the PC. Without that nothing is read.
    pub interactive: bool,
    /// One of our windows has the keyboard: the pads drive it.
    pub in_front: bool,
    /// Masks by [`Slot::index`], 0 for a shortcut that means nothing at the moment.
    pub holds: [u16; 4],
    /// All saved shortcuts: a button that belongs to one acts in our windows only when it is let go.
    pub chords: [u16; 4],
    /// Home answers to a tap instead of a hold.
    pub quick_home: bool,
    pub guide_gestures: bool,
    pub swap_confirm: bool,
    pub task_view_playstation: bool,
    pub recording: bool,
    pub testing: bool,
    /// The launcher in which the pad is a mouse.
    pub launcher: Option<PointerTarget>,
    /// The user turned the pad into a mouse for this session.
    pub mouse: bool,
    pub pointer_speed: u32,
}

/// What the thread was asked for since it last looked.
#[derive(Default)]
struct Wishes {
    rules: Arc<Rules>,
    stop: bool,
    open_task_view: bool,
    devices_changed: bool,
    /// The levels Windows keeps for Bluetooth pads, when they have been read.
    bluetooth: Option<Vec<BatteryReading>>,
}

#[derive(Default)]
struct Shared {
    wishes: Mutex<Wishes>,
    changed: Condvar,
}

impl Shared {
    fn wishes(&self) -> MutexGuard<'_, Wishes> {
        self.wishes.lock().unwrap_or_else(PoisonError::into_inner)
    }

    fn wish(&self, change: impl FnOnce(&mut Wishes)) {
        change(&mut self.wishes());
        self.changed.notify_all();
    }
}

/// The running thread. Dropping it lets go of every controller.
pub struct Controllers {
    shared: Arc<Shared>,
    thread: Option<JoinHandle<()>>,
}

impl Controllers {
    /// `send` runs on the controller thread and must return at once.
    pub fn start(send: impl Fn(Input) + Send + 'static) -> std::io::Result<Self> {
        let shared = Arc::new(Shared::default());
        let thread = std::thread::Builder::new().name("controllers".into()).spawn({
            let shared = shared.clone();
            move || {
                if let Err(problem) = run(&shared, &send) {
                    log!("Controle: SDL indisponível ({problem})");
                }
            }
        })?;
        Ok(Self { shared, thread: Some(thread) })
    }

    pub fn set_rules(&self, rules: Rules) {
        if *self.shared.wishes().rules != rules {
            self.shared.wish(|wishes| wishes.rules = Arc::new(rules));
        }
    }

    /// Windows' Task View, steered by the pad when it is a PlayStation one.
    pub fn open_task_view(&self) {
        self.shared.wish(|wishes| wishes.open_task_view = true);
    }

    /// Windows announced that devices came or went.
    pub fn devices_changed(&self) {
        self.shared.wish(|wishes| wishes.devices_changed = true);
    }
}

impl Drop for Controllers {
    fn drop(&mut self) {
        self.shared.wish(|wishes| wishes.stop = true);
        if let Some(thread) = self.thread.take() {
            let _ = thread.join();
        }
    }
}

/// Without a pad, what Windows announces is enough. This is only in case an announcement is lost.
const NOBODY: Duration = Duration::from_secs(10);
/// A pad that was just plugged in isn't ready at once, and SDL looks for it twice within this.
const ARRIVING: Duration = Duration::from_secs(3);
/// Windows announces one pad several times, for each of its parts.
const SETTLED: Duration = Duration::from_millis(300);
/// The battery while somebody may be looking at it, and otherwise only for the warning about a low one.
const BATTERY_SHOWN: Duration = Duration::from_secs(60);
const BATTERY_HIDDEN: Duration = Duration::from_secs(300);

/// SDL asks Windows for an exact clock for as long as it runs, and that costs the whole PC energy. Only
/// a pointer or a window that follows the stick needs one.
fn exact_clock(on: bool) {
    sdl3::hint::set("SDL_TIMER_RESOLUTION", if on { "1" } else { "0" });
}

fn run(shared: &Arc<Shared>, send: &dyn Fn(Input)) -> Result<(), String> {
    // Read pads while another window has the focus, and leave their lights, motion sensors and
    // reporting mode as they are.
    sdl3::hint::set("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
    sdl3::hint::set("SDL_JOYSTICK_ENHANCED_REPORTS", "auto");
    sdl3::hint::set("SDL_NO_SIGNAL_HANDLERS", "1");
    exact_clock(false);
    let sdl = sdl3::init().map_err(|e| e.to_string())?;
    let subsystem = sdl.gamepad().map_err(|e| e.to_string())?;
    let mut events = sdl.event_pump().map_err(|e| e.to_string())?;
    // The pads are looked at as a whole. An event for each move of a stick would only be thrown away.
    for unused in [
        EventType::JoyAxisMotion,
        EventType::JoyHatMotion,
        EventType::JoyButtonDown,
        EventType::JoyButtonUp,
        EventType::GamepadAxisMotion,
        EventType::GamepadButtonDown,
        EventType::GamepadButtonUp,
        EventType::GamepadTouchpadDown,
        EventType::GamepadTouchpadMotion,
        EventType::GamepadTouchpadUp,
    ] {
        sdl3::EventSubsystem::set_event_enabled(unused, false);
    }
    let home = hid::HomeButtons::default();
    let started = Instant::now();
    let mut state = State::new(started);
    let mut battery_read: Option<Instant> = None;
    let mut bluetooth = Vec::new();
    let mut reading_bluetooth = false;
    let mut arriving = Some(started);
    let mut look_for_home = Some(started);
    let mut pads = Vec::new();
    let mut rules = Arc::new(Rules::default());
    let mut exact = false;
    loop {
        let mut wishes = shared.wishes();
        if !Arc::ptr_eq(&rules, &wishes.rules) {
            rules = wishes.rules.clone();
            state.mouse.place = launchers::PointerPlace::default();
        }
        if wishes.stop {
            drop(wishes);
            state.mouse.stop();
            return Ok(());
        }
        if !rules.interactive {
            state.rest();
            if std::mem::take(&mut exact) {
                exact_clock(false);
            }
            drop(shared.changed.wait_while(wishes, |wishes| !wishes.rules.interactive && !wishes.stop));
            continue;
        }
        let task_view = std::mem::take(&mut wishes.open_task_view);
        let now = Instant::now();
        if std::mem::take(&mut wishes.devices_changed) {
            arriving = Some(now);
            look_for_home = Some(now + SETTLED);
        }
        let mut battery_changed = false;
        if let Some(read) = wishes.bluetooth.take() {
            (bluetooth, reading_bluetooth, battery_changed) = (read, false, true);
        }
        drop(wishes);
        let mut changed = false;
        for event in events.poll_iter() {
            match event {
                Event::GamepadAdded { which, .. } if !state.open.iter().any(|pad| pad.id().ok() == Some(which)) => {
                    let Ok(pad) = subsystem.open(which) else { continue };
                    log!("Controle conectado: {} ({:?})", name(&pad), kind(&pad));
                    state.open.push(pad);
                    changed = true;
                    // Pads that were there before the app report themselves in the first moments.
                    if started.elapsed() > Duration::from_secs(3) {
                        send(Input::Connected);
                    }
                }
                Event::GamepadRemoved { which, .. } => {
                    state.open.retain(|pad| pad.id().ok() != Some(which));
                    changed = true;
                }
                _ => {}
            }
        }
        if look_for_home.is_some_and(|due| now >= due) {
            look_for_home = None;
            home.refresh();
        }
        if changed {
            send(Input::Controllers(state.open.iter().map(describe).collect()));
            // A pad needs a moment before it knows its battery.
            battery_read = now.checked_sub(BATTERY_HIDDEN).map(|long_ago| long_ago + Duration::from_millis(1500));
        }
        let battery_every = if rules.in_front { BATTERY_SHOWN } else { BATTERY_HIDDEN };
        if !state.open.is_empty() && battery_read.is_none_or(|at| now.saturating_duration_since(at) >= battery_every) {
            (battery_read, battery_changed) = (Some(now), true);
            // Windows' own level for Bluetooth pads takes a while to read.
            if !reading_bluetooth && state.open.iter().any(|pad| !matches!(pad.connection_state(), Ok(ConnectionState::Wired))) {
                let shared = shared.clone();
                reading_bluetooth = std::thread::Builder::new()
                    .name("controller batteries".into())
                    .spawn(move || {
                        let read = hid::bluetooth_batteries();
                        shared.wish(|wishes| wishes.bluetooth = Some(read));
                    })
                    .is_ok();
            }
        }
        if battery_changed {
            send(Input::Batteries(controller_battery::combine(state.open.iter().filter_map(battery).collect(), bluetooth.clone())));
        }
        state.read(&home, &mut pads);
        if task_view && state.task_view.is_none() {
            state.open_task_view(&rules);
        }
        state.step(&rules, &pads, send);
        let mut pace = if pads.is_empty() { NOBODY } else { state.pace(&rules, &pads) };
        arriving = arriving.filter(|since| now.saturating_duration_since(*since) < ARRIVING);
        if arriving.is_some() || look_for_home.is_some() {
            pace = pace.min(Pace::HOLDS);
        }
        if (pace <= Pace::CLOSE) != exact {
            exact = !exact;
            exact_clock(exact);
        }
        let wishes = shared.wishes();
        let nothing_new = Arc::ptr_eq(&rules, &wishes.rules)
            && !wishes.stop
            && !wishes.open_task_view
            && !wishes.devices_changed
            && wishes.bluetooth.is_none();
        if nothing_new {
            drop(shared.changed.wait_timeout(wishes, pace));
        }
    }
}

struct State {
    started: Instant,
    open: Vec<Gamepad>,
    navigator: Navigator,
    navigating: Option<([u16; 4], bool)>,
    holds: Holds,
    guide: GuideGesture,
    capture: Option<(Capture, u16)>,
    task_view: Option<TaskView>,
    mouse: Mouse,
    scrolled: Duration,
    tested: Vec<Pad>,
    recording: bool,
    /// Since when Back is held in the controller test.
    leaving: Option<Duration>,
    /// Whether what a shortcut opens was told to get ready.
    coming: bool,
    pace: Pace,
}

struct TaskView {
    keys: TaskViewKeys,
    opened: Instant,
    before: isize,
    window: Option<isize>,
}

/// Task View has the focus within this. After that, another window in front means it closed.
const TASK_VIEW_SETTLES: Duration = Duration::from_millis(350);
const TASK_VIEW_LONGEST: Duration = Duration::from_secs(120);

impl State {
    fn new(started: Instant) -> Self {
        Self {
            started,
            open: Vec::new(),
            navigator: Navigator::new(&[], false),
            navigating: None,
            holds: Holds::default(),
            guide: GuideGesture::default(),
            capture: None,
            task_view: None,
            mouse: Mouse::default(),
            scrolled: Duration::ZERO,
            tested: Vec::new(),
            recording: false,
            leaving: None,
            coming: false,
            pace: Pace::default(),
        }
    }

    /// Another account has the PC, or the PC slept: nothing held before that counts afterwards.
    fn rest(&mut self) {
        self.holds.reset();
        self.guide.reset();
        self.mouse.stop();
        self.navigating = None;
        self.capture = None;
        self.task_view = None;
    }

    fn read(&self, home: &hid::HomeButtons, pads: &mut Vec<Pad>) {
        pads.clear();
        pads.extend(self.open.iter().map(sample));
        // Some controllers send their centre button only through a device of its own.
        let mut id = u32::MAX;
        home.each(|held| {
            pads.push(Pad { id, kind: PadKind::Generic, buttons: if held { GUIDE } else { 0 }, ..Pad::default() });
            id -= 1;
        });
    }

    fn step(&mut self, rules: &Rules, pads: &[Pad], send: &dyn Fn(Input)) {
        let now = self.started.elapsed();
        if rules.testing {
            let real: Vec<Pad> = pads.iter().filter(|pad| pad.buttons != 0 || pad.id < u32::MAX / 2).cloned().collect();
            if real != self.tested {
                self.tested = real.clone();
                send(Input::Test(real));
            }
        }
        if rules.testing && rules.in_front {
            return self.test(rules, pads, now, send);
        }
        self.leaving = None;
        if rules.recording {
            return self.record(pads, send);
        }
        if std::mem::take(&mut self.recording) {
            // The buttons of the new shortcut are often still down.
            self.navigator.wait_for_neutral();
            self.holds.reset();
            self.guide.reset();
        }
        self.capture = None;
        if self.task_view.is_some() {
            return self.steer_task_view(pads);
        }
        let mut masks = rules.holds;
        if rules.guide_gestures {
            // The gestures own the Guide button.
            for mask in &mut masks {
                *mask = if *mask == GUIDE { 0 } else { *mask };
            }
        }
        for slot in shortcuts::SLOTS {
            self.holds.configure(slot, masks[slot.index()], slot == Slot::Home && rules.quick_home);
        }
        // A gesture can end with nothing held any more.
        let kind = pads.iter().filter(|pad| pad.is_touched()).chain(pads).map(|pad| pad.kind).next().unwrap_or_default();
        for slot in self.holds.update(pads, now) {
            match slot {
                Slot::TaskView => self.open_task_view(rules),
                slot => send(Input::Shortcut(slot, kind)),
            }
        }
        if rules.guide_gestures {
            if let Some(action) = self.guide.update(pads, now) {
                send(Input::Guide(action, kind));
            }
        } else {
            self.guide.reset();
        }
        let coming = self.holds.is_coming(now) || self.guide.is_coming(now);
        if coming && !std::mem::replace(&mut self.coming, coming) {
            send(Input::Coming);
        }
        self.coming = coming;
        self.navigate(rules, pads, kind, now, send);
        self.mouse.update(rules, pads, now);
    }

    /// In the controller test every button only shows itself. Holding Back for a second closes it.
    fn test(&mut self, rules: &Rules, pads: &[Pad], now: Duration, send: &dyn Fn(Input)) {
        self.holds.reset();
        self.guide.reset();
        self.navigating = None;
        let back = if rules.swap_confirm { A } else { B };
        let Some(pad) = pads.iter().find(|pad| pad.buttons == back) else {
            self.leaving = None;
            return;
        };
        let since = *self.leaving.get_or_insert(now);
        if now.saturating_sub(since) >= Duration::from_secs(1) {
            self.leaving = Some(Duration::MAX);
            send(Input::Action(Action::Back, pad.kind));
        }
    }

    fn navigate(&mut self, rules: &Rules, pads: &[Pad], kind: PadKind, now: Duration, send: &dyn Fn(Input)) {
        if !rules.in_front {
            self.navigating = None;
            return;
        }
        let wanted = (rules.chords, rules.swap_confirm);
        if self.navigating != Some(wanted) {
            // A window of ours just came to the front: what is held now belongs to what was there before.
            self.navigator = Navigator::new(&rules.chords, rules.swap_confirm);
            self.navigator.pause();
            self.navigating = Some(wanted);
        }
        for action in self.navigator.update(pads, now) {
            send(Input::Action(action, kind));
        }
        let push = pads.iter().map(|pad| pad.right.1).fold(0f32, |a, b| if b.abs() > a.abs() { b } else { a });
        let seconds = now.saturating_sub(self.scrolled).as_secs_f32().min(0.05);
        self.scrolled = now;
        if push.abs() > 0.25 {
            send(Input::Scroll(-push * push.abs() * seconds * 1.6));
        }
    }

    fn record(&mut self, pads: &[Pad], send: &dyn Fn(Input)) {
        self.recording = true;
        self.mouse.stop();
        let (capture, shown) = self.capture.get_or_insert_with(|| (Capture::new(), 0));
        let held: Vec<(u32, u16)> = pads.iter().map(|pad| (pad.id, pad.buttons & ALLOWED)).collect();
        let done = capture.feed(&held);
        let current = capture.current_held();
        if current != *shown {
            *shown = current;
            send(Input::Capturing(current));
        }
        if let Some(mask) = done {
            self.capture = None;
            send(Input::Captured(mask));
        }
    }

    fn open_task_view(&mut self, rules: &Rules) {
        let before = windows_list::foreground();
        self.mouse.stop();
        keys::open_task_view();
        log!("Visão de tarefas: aberta pelo controle");
        // Windows moves Task View with an Xbox pad itself. Steering that one too would move twice.
        if rules.task_view_playstation && self.open.iter().any(|pad| kind(pad) == PadKind::PlayStation) {
            self.task_view = Some(TaskView { keys: TaskViewKeys::new(), opened: Instant::now(), before, window: None });
        }
    }

    fn steer_task_view(&mut self, pads: &[Pad]) {
        let Some(view) = &mut self.task_view else { return };
        let (open_for, front) = (view.opened.elapsed(), windows_list::foreground());
        if open_for < TASK_VIEW_SETTLES {
            return;
        }
        let stays = match view.window {
            None if front == 0 || front == view.before => false,
            None => {
                view.window = Some(front);
                true
            }
            Some(window) => window == front,
        };
        if !stays || open_for > TASK_VIEW_LONGEST {
            self.task_view = None;
            self.holds.reset();
            return;
        }
        let mut pad = TaskViewPad::default();
        for each in pads.iter().filter(|pad| pad.kind == PadKind::PlayStation) {
            pad.buttons |= each.buttons;
            let (x, y) = (each.left.0 as f64, each.left.1 as f64);
            if x.hypot(y) > pad.stick_x.hypot(pad.stick_y) {
                (pad.stick_x, pad.stick_y) = (x, y);
            }
        }
        for key in view.keys.step(pad, open_for) {
            keys::send(key);
            if matches!(key, TaskViewKey::Enter | TaskViewKey::Escape) {
                self.task_view = None;
                self.holds.reset();
                return;
            }
        }
    }

    fn pace(&mut self, rules: &Rules, pads: &[Pad]) -> Duration {
        let held = |slot: Slot| rules.holds[slot.index()] != 0;
        let purpose = if self.mouse.running {
            Purpose::Pointer
        } else if rules.in_front || rules.recording || rules.testing || self.task_view.is_some() {
            Purpose::Window
        } else if rules.guide_gestures || rules.mouse || rules.launcher.is_some() || (rules.quick_home && held(Slot::Home)) {
            Purpose::Taps
        } else if shortcuts::SLOTS.into_iter().any(held) {
            Purpose::Holds
        } else {
            Purpose::Arrivals
        };
        self.pace.next(purpose, &rules.holds, pads, self.started.elapsed())
    }
}

/// The pad as a mouse: the left stick moves, the right one scrolls, A and B are the buttons.
#[derive(Default)]
struct Mouse {
    running: bool,
    owner: PointerOwner,
    motion: PointerMotion,
    wheel: (WheelMotion, WheelMotion),
    left: MouseButton,
    right: MouseButton,
    last: Duration,
    height: Option<(i32, Duration)>,
    place: launchers::PointerPlace,
    /// Whether the launcher's window is in front, and when that was looked at.
    allowed: Option<(bool, Duration)>,
}

const LOOK_AGAIN: Duration = Duration::from_millis(100);

impl Mouse {
    /// Never leaves a mouse button down.
    fn stop(&mut self) {
        if self.left.reset() {
            pointer::press(pointer::Button::Left, false);
        }
        if self.right.reset() {
            pointer::press(pointer::Button::Right, false);
        }
        self.motion.reset();
        self.wheel.0.reset();
        self.wheel.1.reset();
        self.owner = PointerOwner::default();
        self.running = false;
        self.allowed = None;
    }

    fn update(&mut self, rules: &Rules, pads: &[Pad], now: Duration) {
        if rules.in_front || (!rules.mouse && rules.launcher.is_none()) {
            if self.running {
                self.stop();
            }
            return;
        }
        if self.allowed.is_none_or(|(_, at)| now.saturating_sub(at) >= LOOK_AGAIN) {
            // Chosen by the user: everywhere. Otherwise only while the launcher's own window is in front.
            let allowed = rules.mouse || rules.launcher.as_ref().is_some_and(|launcher| self.place.is_in(launcher));
            self.allowed = Some((allowed, now));
        }
        if !self.allowed.is_some_and(|(allowed, _)| allowed) {
            if self.running {
                let allowed = self.allowed;
                self.stop();
                self.allowed = allowed;
            }
            return;
        }
        if !self.running {
            self.running = true;
            self.last = now;
        }
        // A pause (sleep, a stall) must not throw the pointer across the screen.
        let seconds = now.saturating_sub(self.last).as_secs_f64().min(0.05);
        self.last = now;
        let Some(pad) = self.owner.select(pads) else { return };
        if self.height.is_none_or(|(_, at)| now.saturating_sub(at) > Duration::from_secs(1)) {
            self.height = Some((pointer::screen_height().unwrap_or(1080), now));
        }
        let (height, speed) = (self.height.map_or(1080, |(height, _)| height), rules.pointer_speed.clamp(25, 400) as f64 / 100.);
        let (dx, dy) = self.motion.step_scaled(pad.left.0 as f64, pad.left.1 as f64, seconds, height, speed);
        if (dx, dy) != (0, 0) {
            pointer::move_by(dx, dy);
        }
        let vertical = self.wheel.0.step(pad.right.1 as f64, seconds);
        if vertical != 0 {
            pointer::scroll(vertical * 120, false);
        }
        let sideways = self.wheel.1.step(pad.right.0 as f64, seconds);
        if sideways != 0 {
            pointer::scroll(sideways * 120, true);
        }
        let (confirm, back) = if rules.swap_confirm { (B, A) } else { (A, B) };
        if let Some(down) = self.left.update(pad.buttons & confirm != 0) {
            pointer::press(pointer::Button::Left, down);
        }
        if let Some(down) = self.right.update(pad.buttons & back != 0) {
            pointer::press(pointer::Button::Right, down);
        }
    }
}

fn kind(pad: &Gamepad) -> PadKind {
    use GamepadType::*;
    match pad.r#type() {
        PS3 | PS4 | PS5 => PadKind::PlayStation,
        Xbox360 | XboxOne => PadKind::Xbox,
        NintendoSwitchPro | NintendoSwitchJoyconLeft | NintendoSwitchJoyconRight | NintendoSwitchJoyconPair => PadKind::Nintendo,
        _ => PadKind::Generic,
    }
}

fn name(pad: &Gamepad) -> String {
    match pad.r#type() {
        GamepadType::PS5 => "DualSense".into(),
        GamepadType::PS4 => "DualShock 4".into(),
        _ => pad.name().filter(|name| !name.trim().is_empty()).unwrap_or_else(|| "Gamepad".into()),
    }
}

fn describe(pad: &Gamepad) -> Controller {
    Controller {
        id: pad.id().map_or(0, |id| id.raw()),
        kind: kind(pad),
        name: name(pad),
        wireless: match pad.connection_state() {
            Ok(ConnectionState::Wireless) => Some(true),
            Ok(ConnectionState::Wired) => Some(false),
            _ => None,
        },
        vendor: pad.vendor_id().unwrap_or(0),
        product: pad.product_id().unwrap_or(0),
    }
}

fn battery(pad: &Gamepad) -> Option<BatteryReading> {
    let info = pad.power_info();
    let state = match info.state {
        PowerLevel::OnBattery => Power::OnBattery,
        PowerLevel::NoBattery => Power::NoBattery,
        PowerLevel::Charging => Power::Charging,
        PowerLevel::Charged => Power::Charged,
        PowerLevel::Unknown | PowerLevel::Error => Power::Unknown,
    };
    let wired = !matches!(pad.connection_state(), Ok(ConnectionState::Wireless));
    let (percent, charging) = controller_battery::reading_for(state, info.percentage, wired, kind(pad) == PadKind::PlayStation)?;
    let Controller { id, name, vendor, product, .. } = describe(pad);
    Some(BatteryReading { id: id.to_string(), name, percent, charging, vendor, product, bluetooth: false })
}

/// One pad at this moment, in XInput's bits. The face buttons go by what is printed on them, so "A" on
/// a Nintendo pad is the A on the right.
fn sample(pad: &Gamepad) -> Pad {
    let mut buttons = 0;
    for (button, bit) in [
        (Button::DPadUp, DPAD_UP),
        (Button::DPadDown, DPAD_DOWN),
        (Button::DPadLeft, DPAD_LEFT),
        (Button::DPadRight, DPAD_RIGHT),
        (Button::LeftShoulder, LB),
        (Button::RightShoulder, RB),
        (Button::Back, BACK),
        (Button::Start, START),
        (Button::Guide, GUIDE),
    ] {
        if pad.button(button) {
            buttons |= bit;
        }
    }
    for (button, place) in [(Button::South, A), (Button::East, B), (Button::West, X), (Button::North, Y)] {
        if pad.button(button) {
            buttons |= match pad.button_label_for_gamepad_type(button) {
                ButtonLabel::A | ButtonLabel::Cross => A,
                ButtonLabel::B | ButtonLabel::Circle => B,
                ButtonLabel::X | ButtonLabel::Square => X,
                ButtonLabel::Y | ButtonLabel::Triangle => Y,
                _ => place,
            };
        }
    }
    let axis = |axis: Axis| pad.axis(axis) as f32 / 32767.;
    Pad {
        id: pad.id().map_or(0, |id| id.raw()),
        kind: kind(pad),
        buttons,
        left: (axis(Axis::LeftX), -axis(Axis::LeftY)),
        right: (axis(Axis::RightX), -axis(Axis::RightY)),
        triggers: (axis(Axis::TriggerLeft), axis(Axis::TriggerRight)),
    }
}
