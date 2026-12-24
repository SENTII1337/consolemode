//! A PC that exists only in memory: screens, outputs, a launcher and the settings a session borrows. It
//! answers the way Windows does, also late, and it can refuse something, lose a screen or fall over.

use std::collections::{HashMap, HashSet};
use std::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use std::sync::{Arc, Mutex, MutexGuard};
use std::time::{Duration, Instant};

use cm_core::audio::{AudioPort, Endpoint, Inventory, Roles, friendly_id};
use cm_core::borrowed::{FrameLimiter, PowerPlan, PowerPlans, TextSetting};
use cm_core::config::Config;
use cm_core::desk::{Desk, Launched};
use cm_core::desktop_icons::DesktopIcon;
use cm_core::display::{LayoutEntry, Mode, Rect, Screen};
use cm_core::game_screen::{Displays, Hdr, ModeChange};
use cm_core::launcher::{ExitRule, LaunchError, LauncherId, Look};
use cm_core::launcher_pointer::PointerTarget;
use cm_core::rtss_overlay::{FpsOverlayLayout, HardwareSample};
use cm_core::samsung::WakeProof;
use cm_core::tv::{TurnedOn, TvControl, TvError};
use cm_core::waiting::{Cancelled, Time};

/// Starts the message of an internal error made on purpose.
pub const TRAP: &str = "on purpose";

pub const DESK: &str = "MONITOR\\DEL0001\\0001";
pub const SIDE: &str = "MONITOR\\GSM0002\\0002";
pub const TV: &str = "MONITOR\\SAM0003\\0003";
pub const SPEAKERS: &str = "endpoint-speakers";
pub const HEADSET: &str = "endpoint-headset";
pub const TV_SOUND: &str = "endpoint-tv";
/// The speakers of the desk's own screen: there only while it is on.
pub const DESK_SOUND: &str = "endpoint-desk";
pub const BALANCED: &str = "381b4222-f694-41f0-9685-ff5bb260df2e";
pub const FAST: &str = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

pub fn mode(width: u32, height: u32, frequency: u32) -> Mode {
    Mode { width, height, frequency, exact_rate: None }
}

/// Everything about a screen that a session may change.
#[derive(Clone, Debug, PartialEq)]
pub struct Monitor {
    pub name: String,
    pub id: &'static str,
    pub on: bool,
    pub primary: bool,
    pub mode: Mode,
    pub position: (i32, i32),
    pub hdr: Option<bool>,
}

#[derive(Clone, Debug, PartialEq)]
pub struct Desktop {
    pub monitors: Vec<Monitor>,
    pub roles: Roles,
    pub refresh: Option<String>,
    pub plan: String,
    pub notifications: String,
    pub icons_shown: bool,
    pub pointer: (i32, i32),
    pub curtains: Vec<Rect>,
}

pub struct State {
    pub desktop: Desktop,
    /// Screens that Windows lists, on or off.
    pub connected: HashSet<&'static str>,
    pub modes: Vec<Mode>,
    /// How long a screen needs to turn on after it was asked to.
    pub delay: Duration,
    turning_on: Vec<(&'static str, Duration)>,
    /// How long after its picture the sound of a screen comes.
    pub sound_delay: Duration,
    /// Since when a screen is on, for those that were off once.
    on_since: HashMap<&'static str, Duration>,
    /// Outputs that aren't there.
    pub gone: HashSet<&'static str>,
    /// The program a launcher stands for: running, and its window.
    pub running: bool,
    pub window: bool,
    pub launched: u32,
    /// Everything that was asked of the PC, in order.
    pub calls: Vec<String>,
    /// What happens during the call with this number.
    pub surprise: Option<(usize, Surprise)>,
    /// Calls that never work.
    pub refuse: Vec<&'static str>,
    /// The app would start with the account, to put the desktop back.
    pub recovers_at_sign_in: bool,
}

pub enum Surprise {
    Refusal,
    /// An internal error of the engine.
    Panic,
    Event(Box<dyn FnOnce() + Send>),
}

/// Real time, or time that passes only when someone waits.
enum Clock {
    Real(Instant),
    Pretend(Mutex<Duration>),
}

pub struct Pc {
    state: Mutex<State>,
    clock: Clock,
    pub at_the_pc: AtomicBool,
    claimed: AtomicU32,
}

impl Pc {
    fn new(clock: Clock) -> Arc<Self> {
        let monitor = |number: u32, id, on, mode, position| Monitor {
            name: format!(r"\\.\DISPLAY{number}"),
            id,
            on,
            primary: number == 1,
            mode,
            position,
            hdr: (id == TV).then_some(false),
        };
        let desktop = Desktop {
            monitors: vec![
                monitor(1, DESK, true, mode(2560, 1440, 144), (0, 0)),
                monitor(2, SIDE, true, mode(1920, 1080, 60), (2560, 200)),
                monitor(3, TV, false, mode(3840, 2160, 60), (0, 0)),
            ],
            roles: Roles::all(SPEAKERS),
            refresh: Some("SwapEffectUpgradeEnable=1;".into()),
            plan: BALANCED.into(),
            notifications: "Microsoft.QuietHoursProfile.Unrestricted".into(),
            icons_shown: true,
            pointer: (700, 500),
            curtains: Vec::new(),
        };
        Arc::new(Self {
            state: Mutex::new(State {
                desktop,
                connected: HashSet::from([DESK, SIDE, TV]),
                modes: vec![mode(3840, 2160, 60), mode(3840, 2160, 120), mode(1920, 1080, 60), mode(2560, 1440, 144)],
                delay: Duration::ZERO,
                turning_on: Vec::new(),
                sound_delay: Duration::ZERO,
                on_since: HashMap::new(),
                gone: HashSet::new(),
                running: false,
                window: true,
                launched: 0,
                calls: Vec::new(),
                surprise: None,
                refuse: Vec::new(),
                recovers_at_sign_in: false,
            }),
            clock,
            at_the_pc: AtomicBool::new(true),
            claimed: AtomicU32::new(0),
        })
    }

    /// With real time, for the engine and its thread.
    pub fn real() -> Arc<Self> {
        Self::new(Clock::Real(Instant::now()))
    }

    /// With time that passes only while someone waits for it.
    pub fn pretend() -> Arc<Self> {
        Self::new(Clock::Pretend(Mutex::default()))
    }

    pub fn state(&self) -> MutexGuard<'_, State> {
        self.state.lock().unwrap_or_else(|e| e.into_inner())
    }

    pub fn desktop(&self) -> Desktop {
        self.state().desktop.clone()
    }

    pub fn clock(&self) -> Duration {
        match &self.clock {
            Clock::Real(start) => start.elapsed(),
            Clock::Pretend(now) => *now.lock().unwrap(),
        }
    }

    /// Notes a call. True: it is refused.
    fn call(&self, what: &'static str, about: &str) -> bool {
        let mut state = self.state();
        let number = state.calls.len();
        state.calls.push(if about.is_empty() { what.to_string() } else { format!("{what} {about}") });
        let refused = state.refuse.contains(&what);
        let surprise = state.surprise.take_if(|(at, _)| *at == number);
        drop(state);
        match surprise {
            None => refused,
            Some((_, Surprise::Refusal)) => true,
            Some((_, Surprise::Panic)) => panic!("{TRAP}: {what}"),
            Some((_, Surprise::Event(event))) => {
                event();
                refused
            }
        }
    }

    pub fn count(&self, what: &str) -> usize {
        self.state().calls.iter().filter(|call| call.split(' ').next() == Some(what)).count()
    }
}

impl Time for Pc {
    fn now(&self) -> Duration {
        self.clock()
    }

    fn wait(&self, at_most: Duration) -> Result<(), Cancelled> {
        match &self.clock {
            Clock::Real(_) => std::thread::sleep(at_most),
            Clock::Pretend(now) => *now.lock().unwrap() += at_most,
        }
        Ok(())
    }
}

impl State {
    fn monitor(&mut self, name: &str) -> Option<&mut Monitor> {
        self.desktop.monitors.iter_mut().find(|m| m.name == name)
    }

    fn turn_on(&mut self, id: &'static str, now: Duration) {
        self.on_since.insert(id, now);
        let right = self.desktop.monitors.iter().filter(|m| m.on).map(|m| m.position.0 + m.mode.width as i32).max().unwrap_or(0);
        if let Some(monitor) = self.desktop.monitors.iter_mut().find(|m| m.id == id && !m.on) {
            (monitor.on, monitor.position) = (true, (right, 0));
        }
    }

    /// The primary screen is always at the origin.
    fn center(&mut self) {
        if !self.desktop.monitors.iter().any(|m| m.on && m.primary) {
            for monitor in &mut self.desktop.monitors {
                monitor.primary = false;
            }
            if let Some(first) = self.desktop.monitors.iter_mut().find(|m| m.on) {
                first.primary = true;
            }
        }
        let Some((x, y)) = self.desktop.monitors.iter().find(|m| m.primary).map(|m| m.position) else { return };
        for monitor in self.desktop.monitors.iter_mut().filter(|m| m.on) {
            monitor.position = (monitor.position.0 - x, monitor.position.1 - y);
        }
    }

    fn hears(&self, output: &str, now: Duration) -> bool {
        let screen = match output {
            TV_SOUND => TV,
            DESK_SOUND => DESK,
            other => return !self.gone.contains(other),
        };
        let since = self.on_since.get(screen).copied();
        self.desktop.monitors.iter().any(|m| m.id == screen && m.on) && since.is_none_or(|since| now >= since + self.sound_delay)
    }

    /// Windows takes another output when the chosen one is gone.
    fn roles(&mut self, now: Duration) -> Roles {
        let mut roles = self.desktop.roles.clone();
        for role in [&mut roles.console, &mut roles.multimedia, &mut roles.communications] {
            if !role.as_deref().is_some_and(|id| self.hears(id, now)) {
                *role = Some(SPEAKERS.into());
            }
        }
        self.desktop.roles = roles.clone();
        roles
    }

    fn unplug(&mut self, id: &'static str) {
        self.connected.remove(id);
        for monitor in self.desktop.monitors.iter_mut().filter(|m| m.id == id) {
            (monitor.on, monitor.primary) = (false, false);
        }
        self.center();
    }
}

impl Pc {
    pub fn unplug(&self, id: &'static str) {
        self.state().unplug(id);
    }

    pub fn plug(&self, id: &'static str, on: bool) {
        let now = self.clock();
        let mut state = self.state();
        state.connected.insert(id);
        if on {
            state.turn_on(id, now);
        }
    }

    fn turn_on(&self, names: &[String]) -> i32 {
        let now = self.clock();
        let mut state = self.state();
        let wanted: Vec<_> = state.desktop.monitors.iter().filter(|m| names.contains(&m.name) && !m.on).map(|m| m.id).collect();
        for id in wanted.into_iter().filter(|id| state.connected.contains(id)).collect::<Vec<_>>() {
            if state.delay.is_zero() {
                state.turn_on(id, now);
            } else if !state.turning_on.iter().any(|(waiting, _)| *waiting == id) {
                let at = now + state.delay;
                state.turning_on.push((id, at));
            }
        }
        0
    }

    fn turn_off(&self, names: &[String]) -> i32 {
        let mut state = self.state();
        if state.desktop.monitors.iter().filter(|m| m.on).all(|m| names.contains(&m.name)) {
            return 1;
        }
        for monitor in state.desktop.monitors.iter_mut().filter(|m| names.contains(&m.name)) {
            (monitor.on, monitor.primary, monitor.position) = (false, false, (0, 0));
        }
        state.center();
        0
    }
}

impl Displays for Pc {
    fn screens(&self) -> Vec<Screen> {
        let now = self.clock();
        let mut state = self.state();
        let ready: Vec<_> = state.turning_on.extract_if(.., |(_, at)| *at <= now).map(|(id, _)| id).collect();
        for id in ready {
            state.turn_on(id, now);
        }
        let monitors = state.desktop.monitors.iter().filter(|m| state.connected.contains(m.id));
        monitors
            .map(|m| Screen {
                name: m.name.clone(),
                device_path: format!(r"\\?\DISPLAY#{}", m.id),
                monitor_id: m.id.into(),
                friendly: if m.id == TV { "Samsung TV".into() } else { m.id.into() },
                active: m.on,
                primary: m.primary,
                layout: m.on.then(|| LayoutEntry {
                    name: m.name.clone(),
                    monitor_id: m.id.into(),
                    bits_per_pixel: 32,
                    width: m.mode.width,
                    height: m.mode.height,
                    frequency: m.mode.frequency,
                    orientation: Some(0),
                    position: Some(m.position),
                    ..Default::default()
                }),
                ..Default::default()
            })
            .collect()
    }

    fn bounds(&self, name: &str) -> Option<Rect> {
        let mut state = self.state();
        let monitor = state.monitor(name).filter(|m| m.on)?;
        Some(Rect { x: monitor.position.0, y: monitor.position.1, width: monitor.mode.width, height: monitor.mode.height })
    }

    fn enable(&self, names: &[String]) -> i32 {
        if self.call("enable", &names.join(",")) { 31 } else { self.turn_on(names) }
    }

    fn disable(&self, names: &[String]) -> i32 {
        if self.call("disable", &names.join(",")) { 31 } else { self.turn_off(names) }
    }

    fn detach(&self, name: &str) -> i32 {
        if self.call("detach", name) { 31 } else { self.turn_off(&[name.to_string()]) }
    }

    fn extend_all(&self) -> i32 {
        let names: Vec<String> = self.state().desktop.monitors.iter().map(|m| m.name.clone()).collect();
        if self.call("extend_all", "") { 31 } else { self.turn_on(&names) }
    }

    fn set_primary(&self, name: &str) -> i32 {
        if self.call("set_primary", name) {
            return 31;
        }
        let mut state = self.state();
        for monitor in &mut state.desktop.monitors {
            monitor.primary = monitor.on && monitor.name == name;
        }
        state.center();
        0
    }

    fn set_positions(&self, positions: &[(String, (i32, i32))]) -> i32 {
        if self.call("set_positions", "") {
            return 31;
        }
        let mut state = self.state();
        for (name, position) in positions {
            if let Some(monitor) = state.monitor(name) {
                monitor.position = *position;
            }
        }
        0
    }

    fn change_mode(&self, name: &str, mode: &Mode, change: ModeChange, _path: Option<&str>) -> i32 {
        let what = if change == ModeChange::Test { "test_mode" } else { "change_mode" };
        let refused = self.call(what, &mode.key());
        let mut state = self.state();
        if refused || !state.modes.contains(mode) {
            return -2;
        }
        if change != ModeChange::Test
            && let Some(monitor) = state.monitor(name)
        {
            monitor.mode = *mode;
        }
        0
    }

    fn load_layout(&self, entries: &[(String, LayoutEntry)]) -> i32 {
        if self.call("load_layout", "") {
            return 31;
        }
        let mut state = self.state();
        for (name, entry) in entries {
            if let Some(monitor) = state.monitor(name) {
                monitor.mode = entry.mode();
                monitor.position = entry.position.unwrap_or(monitor.position);
            }
        }
        0
    }

    fn set_power(&self, name: &str, on: bool) -> bool {
        !self.call(if on { "power_on" } else { "power_off" }, name)
    }

    fn hdr(&self, name: &str, _path: &str) -> Hdr {
        match self.state().monitor(name).and_then(|m| m.hdr) {
            Some(true) => Hdr::On,
            Some(false) => Hdr::Off,
            None => Hdr::Unsupported,
        }
    }

    fn set_hdr(&self, name: &str, _path: &str, on: bool) -> i32 {
        if self.call("set_hdr", &on.to_string()) {
            return 31;
        }
        if let Some(monitor) = self.state().monitor(name) {
            monitor.hdr = Some(on);
        }
        0
    }
}

impl AudioPort for Pc {
    fn inventory(&self) -> Option<Inventory> {
        let (now, mut state) = (self.clock(), self.state());
        let roles = state.roles(now);
        let all = [(SPEAKERS, "Speakers"), (HEADSET, "Headset"), (TV_SOUND, "Samsung TV"), (DESK_SOUND, "Dell")];
        let endpoint =
            |(id, name): (&str, &str)| Endpoint { id: id.into(), name: name.into(), adapter: "Audio".into(), active: state.hears(id, now) };
        Some(Inventory::new(roles, all.map(endpoint).into()))
    }

    fn roles(&self) -> Option<Roles> {
        Some(self.state().roles(self.clock()))
    }

    fn set_role(&self, role: usize, endpoint: &str) -> Result<(), String> {
        if self.call("set_role", endpoint) {
            return Err("refused".into());
        }
        let (now, mut state) = (self.clock(), self.state());
        if !state.hears(endpoint, now) {
            return Err("not found".into());
        }
        let roles = &mut state.desktop.roles;
        *[&mut roles.console, &mut roles.multimedia, &mut roles.communications][role] = Some(endpoint.into());
        Ok(())
    }

    fn enable(&self, _endpoint: &str) -> Result<(), String> {
        Ok(())
    }
}

/// A setting that is one text, somewhere in the desktop.
pub struct Setting {
    pc: Arc<Pc>,
    name: &'static str,
    at: fn(&mut Desktop) -> &mut Option<String>,
}

impl TextSetting for Setting {
    fn read(&self) -> Result<Option<String>, String> {
        Ok((self.at)(&mut self.pc.state().desktop).clone())
    }

    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        if self.pc.call(self.name, "") {
            return Err("refused".into());
        }
        let mut state = self.pc.state();
        let value = (self.at)(&mut state.desktop);
        if value.as_deref() != expected {
            return Err("changed meanwhile".into());
        }
        *value = next.map(str::to_string);
        Ok(())
    }
}

/// The same for a text that is always there.
pub struct Plain {
    pc: Arc<Pc>,
    name: &'static str,
    at: fn(&mut Desktop) -> &mut String,
}

impl TextSetting for Plain {
    fn read(&self) -> Result<Option<String>, String> {
        Ok(Some((self.at)(&mut self.pc.state().desktop).clone()))
    }

    fn replace(&self, _expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        if self.pc.call(self.name, "") {
            return Err("refused".into());
        }
        *(self.at)(&mut self.pc.state().desktop) = next.unwrap_or_default().into();
        Ok(())
    }
}

impl PowerPlans for Plain {
    fn plans(&self) -> Vec<PowerPlan> {
        [BALANCED, FAST].map(|id| PowerPlan { id: id.into(), name: id.into() }).into()
    }
}

/// The PC as one engine sees it. Several engines may see the same PC, one after the other.
pub struct Seat {
    pub pc: Arc<Pc>,
    /// Off: this engine is as good as dead, and touches nothing any more.
    pub alive: Arc<AtomicBool>,
    refresh: Setting,
    plans: Plain,
    notifications: Plain,
    holds: bool,
}

impl Seat {
    pub fn new(pc: Arc<Pc>, alive: Arc<AtomicBool>) -> Self {
        Self {
            refresh: Setting { pc: pc.clone(), name: "refresh", at: |d| &mut d.refresh },
            plans: Plain { pc: pc.clone(), name: "plan", at: |d| &mut d.plan },
            notifications: Plain { pc: pc.clone(), name: "notifications", at: |d| &mut d.notifications },
            pc,
            alive,
            holds: false,
        }
    }
}

impl Drop for Seat {
    fn drop(&mut self) {
        self.release();
    }
}

impl Desk for Seat {
    fn may_control(&self) -> bool {
        self.alive.load(Ordering::Acquire) && self.pc.at_the_pc.load(Ordering::Acquire)
    }

    fn claim(&mut self) -> bool {
        if !self.holds {
            self.holds = self.pc.claimed.compare_exchange(0, 1, Ordering::AcqRel, Ordering::Acquire).is_ok();
        }
        self.holds
    }

    fn release(&mut self) {
        if std::mem::take(&mut self.holds) {
            self.pc.claimed.store(0, Ordering::Release);
        }
    }

    fn recover_at_sign_in(&self, on: bool) {
        self.pc.state().recovers_at_sign_in = on;
    }

    fn clock(&self) -> Duration {
        self.pc.clock()
    }

    fn stamp(&self) -> String {
        "2026-12-24T20:00:00.000".into()
    }

    fn displays(&self) -> &dyn Displays {
        &*self.pc
    }

    fn modes(&self, _name: &str) -> Vec<Mode> {
        self.pc.state().modes.clone()
    }

    fn audio(&self) -> &dyn AudioPort {
        &*self.pc
    }

    fn variable_refresh(&self) -> &dyn TextSetting {
        &self.refresh
    }

    fn power_plans(&self) -> &dyn PowerPlans {
        &self.plans
    }

    fn notifications(&self) -> &dyn TextSetting {
        &self.notifications
    }

    fn limiter(&mut self, _config: &Config) -> Option<Arc<dyn FrameLimiter>> {
        None
    }

    fn show_counter(&mut self, _config: &Config, _style: &str, _layout: &FpsOverlayLayout) {}

    fn clear_counter(&mut self) {
        self.pc.call("clear_counter", "");
    }

    fn hardware(&self) -> Option<HardwareSample> {
        None
    }

    fn show_curtains(&self, areas: &[Rect]) -> bool {
        let refused = self.pc.call("show_curtains", "");
        if !refused {
            self.pc.state().desktop.curtains = areas.to_vec();
        }
        !refused
    }

    fn close_curtains(&self) {
        self.pc.call("close_curtains", "");
        self.pc.state().desktop.curtains.clear();
    }

    fn icons(&self) -> Option<Vec<DesktopIcon>> {
        Some(vec![DesktopIcon { name: "Bin".into(), x: 10, y: 20 }])
    }

    fn icons_showing(&self) -> Option<bool> {
        Some(self.pc.state().desktop.icons_shown)
    }

    fn show_icons(&self, show: bool) -> Result<(), String> {
        if self.pc.call("show_icons", &show.to_string()) {
            return Err("refused".into());
        }
        self.pc.state().desktop.icons_shown = show;
        Ok(())
    }

    fn move_icons_back(&mut self, _icons: Vec<DesktopIcon>) {
        self.pc.call("move_icons_back", "");
    }

    fn leave_icons(&mut self) {}

    fn pointer(&self) -> Option<(i32, i32)> {
        Some(self.pc.state().desktop.pointer)
    }

    fn move_pointer(&self, to: (i32, i32)) -> bool {
        self.pc.state().desktop.pointer = to;
        true
    }

    fn is_on_screen(&self, _at: (i32, i32)) -> bool {
        true
    }

    fn turn_on_tv(&self, _tv: &TvControl, _screen: &str, _called_off: Arc<AtomicBool>) -> Result<TurnedOn, TvError> {
        Err(TvError::Cancelled)
    }

    fn tv_to_desktop(&self, _tv: &TvControl) -> Result<(), TvError> {
        Ok(())
    }

    fn tv_to_standby(&self, _tv: &TvControl, _proof: &WakeProof) -> Result<bool, TvError> {
        Ok(true)
    }

    fn require(&self, _launcher: &LauncherId, _config: &Config) -> Result<(), LaunchError> {
        if self.pc.call("require", "") { Err(LaunchError::NotInstalled) } else { Ok(()) }
    }

    fn launch(&mut self, launcher: &LauncherId, _config: &Config) -> Result<Option<Box<dyn Launched>>, LaunchError> {
        if self.pc.call("launch", "") {
            return Err(LaunchError::Refused);
        }
        if *launcher == LauncherId::Menu {
            return Ok(None);
        }
        let mut state = self.pc.state();
        (state.running, state.launched) = (true, state.launched + 1);
        Ok(Some(Box::new(Game { pc: self.pc.clone() })))
    }

    fn bring_forward(&self, _window: isize) -> bool {
        self.pc.call("bring_forward", "");
        true
    }

    fn is_running(&self, _program: &str) -> bool {
        false
    }

    fn steam_is_running(&self) -> bool {
        false
    }

    fn close_big_picture(&self) {}

    fn close_steam_to_tray(&self) {}

    fn steam_game(&self) -> Option<u32> {
        Some(0)
    }

    fn confirms_game(&self, _app: u32) -> bool {
        false
    }

    fn game_name(&self, _app: u32) -> Option<String> {
        None
    }

    fn steam_pointer(&mut self) -> Option<PointerTarget> {
        None
    }

    fn browser_to_window(&self) {}
}

struct Game {
    pc: Arc<Pc>,
}

impl Launched for Game {
    fn rule(&self) -> ExitRule {
        ExitRule::Window
    }

    fn look(&mut self, _now: Duration) -> Look {
        self.pc.call("look", "");
        let state = self.pc.state();
        Look { running: state.running, window: (state.running && state.window).then_some(1), put_away: false }
    }

    fn place(&self, _window: isize, _area: Rect) -> bool {
        self.pc.call("place", "");
        true
    }

    fn needs_focus(&self) -> bool {
        true
    }

    fn game_program(&self) -> Option<String> {
        None
    }

    fn program_name(&self) -> Option<String> {
        None
    }

    fn pointer(&self) -> Option<PointerTarget> {
        None
    }

    fn leave(&self) {
        self.pc.call("leave", "");
        self.pc.state().running = false;
    }
}

/// Settings that use everything a session can change.
pub fn config() -> Config {
    let mut config = Config {
        focus_monitor: TV.into(),
        hide_monitors: vec![DESK.into(), SIDE.into()],
        hdr_enable: true,
        vrr_enable: true,
        session_power_plan: Some(FAST.into()),
        focus_mode_enabled: true,
        hide_desktop_icons: true,
        audio_device_id: friendly_id("Audio", "Samsung TV"),
        ..Config::default()
    };
    config.set_mode(TV, Some(mode(3840, 2160, 120)));
    config.set_launcher(&LauncherId::Custom("1".into()));
    config
}
