//! Getting the console screen ready, one verified step at a time: turn it on, make it the main one,
//! give it its mode. Windows answers these requests late and renumbers screens while it works, so
//! every step reads the desktop again and checks it is still talking to the same device.

use std::time::Duration;

use crate::display::{LayoutEntry, Mode, Rect, Screen, contains, same};
use crate::log;

/// The start was cancelled (the user went back, or another account took the screen).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Cancelled;

/// Waits, unless the operation is cancelled meanwhile.
pub type Wait<'a> = &'a dyn Fn(Duration) -> Result<(), Cancelled>;

/// A wait that nothing cancels: restoring the desktop always runs to its end.
pub fn plain_wait(time: Duration) -> Result<(), Cancelled> {
    std::thread::sleep(time);
    Ok(())
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ModeChange {
    /// Ask the driver whether it would accept the mode; nothing changes.
    Test,
    /// Until the next restart or display change.
    Temporary,
    /// Also saved as this screen's mode.
    Persistent,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Hdr {
    Unknown,
    Unsupported,
    Off,
    On,
}

/// Everything the rules need from Windows' display stack. Names are current GDI names. Codes are
/// Windows' own: 0 is success.
pub trait Displays {
    fn screens(&self) -> Vec<Screen>;
    /// Where the screen really is on the desktop right now.
    fn bounds(&self, name: &str) -> Option<Rect>;
    fn enable(&self, names: &[String]) -> i32;
    /// Turns screens off in one change. Must refuse to turn the last one off.
    fn disable(&self, names: &[String]) -> i32;
    /// Turns one screen off on its own; used when the change above didn't take.
    fn detach(&self, name: &str) -> i32;
    fn extend_all(&self) -> i32;
    fn set_primary(&self, name: &str) -> i32;
    fn set_positions(&self, positions: &[(String, (i32, i32))]) -> i32;
    /// `device_path` is required for a mode with an exact rate.
    fn change_mode(&self, name: &str, mode: &Mode, change: ModeChange, device_path: Option<&str>) -> i32;
    /// Applies modes and positions of several screens together.
    fn load_layout(&self, entries: &[(String, LayoutEntry)]) -> i32;
    /// DDC/CI standby. False when the screen doesn't answer.
    fn set_power(&self, name: &str, on: bool) -> bool;
    fn hdr(&self, name: &str, device_path: &str) -> Hdr;
    fn set_hdr(&self, name: &str, device_path: &str, on: bool) -> i32;
}

/// The one screen an id or name stands for. None when it matches none, several, or a mirrored output:
/// changing that one would change another screen too.
pub fn unique<'a>(screens: &'a [Screen], id: &str) -> Option<&'a Screen> {
    unique_by(screens, |s| s.matches(id))
}

pub fn unique_by(screens: &[Screen], matches: impl Fn(&Screen) -> bool) -> Option<&Screen> {
    let mut found = screens.iter().filter(|s| matches(s));
    let screen = found.next()?;
    if found.next().is_some() || screen.name.trim().is_empty() {
        return None;
    }
    (screens.iter().filter(|s| same(&s.name, &screen.name)).count() == 1).then_some(screen)
}

/// The screen's place on the desktop, only when Windows' two answers about it agree.
pub fn verified_bounds(screen: &Screen, bounds: impl Fn(&str) -> Option<Rect>) -> Option<Rect> {
    let layout = screen.layout.as_ref().filter(|l| screen.active && l.is_active())?;
    let rect = bounds(&screen.name)?;
    (rect.width == layout.width && rect.height == layout.height && Some((rect.x, rect.y)) == layout.position).then_some(rect)
}

/// The console screen, confirmed on, main and with a real place on the desktop.
#[derive(Clone, Debug)]
pub struct ReadyScreen {
    pub screens: Vec<Screen>,
    pub screen: Screen,
    pub bounds: Rect,
}

/// Turns the screen on and waits until Windows shows a mode for it. A TV can take several seconds to
/// answer; extending the whole desktop is a last resort and only when it is the only screen off.
pub fn ensure_active(d: &dyn Displays, id: &str, wait: Wait) -> Result<bool, Cancelled> {
    let (mut changes, mut next) = (0, 0);
    for poll in 0..=28 {
        if poll > 0 {
            wait(Duration::from_millis(400))?;
        }
        let screens = d.screens();
        let Some(target) = unique(&screens, id) else { continue };
        if target.active {
            if target.is_running() {
                return Ok(true);
            }
            continue;
        }
        if poll < next || poll == 28 || changes == 3 {
            continue;
        }
        if changes == 2 && screens.iter().filter(|s| !s.active).count() == 1 {
            log!("Telas: ativação direta não confirmada; estendendo para todas");
            d.extend_all();
        } else {
            d.enable(std::slice::from_ref(&target.name));
        }
        changes += 1;
        next = poll + 8;
    }
    Ok(false)
}

/// Waits until the screen is on, is the only main one and its place on the desktop is known. Asks
/// Windows to make it the main one when `make_primary`. `leaving`: screens that were just turned off.
pub fn wait_ready(
    d: &dyn Displays,
    id: &str,
    make_primary: bool,
    leaving: &[String],
    wait: Wait,
) -> Result<Option<ReadyScreen>, Cancelled> {
    let (mut changes, mut next) = (0, 0);
    for poll in 0..=20 {
        if poll > 0 {
            wait(Duration::from_millis(250))?;
        }
        let screens = d.screens();
        // Windows can answer with the previous desktop for a moment after a change
        if poll < 2 && screens.iter().any(|s| s.active && contains(leaving, &s.stable_id())) {
            continue;
        }
        let Some(target) = unique(&screens, id).filter(|s| s.is_running()).cloned() else { continue };
        if !target.primary {
            if make_primary && changes < 2 && poll >= next && poll < 20 {
                d.set_primary(&target.name);
                changes += 1;
                next = poll + 8;
            }
            continue;
        }
        if screens.iter().filter(|s| s.active && s.primary).count() != 1 {
            continue;
        }
        if let Some(bounds) = d.bounds(&target.name).filter(|b| b.width > 0 && b.height > 0) {
            return Ok(Some(ReadyScreen { screens, screen: target, bounds }));
        }
    }
    Ok(None)
}

/// Whether the screen already runs exactly this mode, so nothing needs to change.
pub fn already_applied(screen: &Screen, mode: &Mode) -> bool {
    screen.active && screen.mode().is_some_and(|now| mode.fits(&now, false))
}

/// Whether the driver's answer to this request counts as the mode asked for.
pub fn mode_reached(screen: &Screen, mode: &Mode) -> bool {
    mode.is_valid() && screen.active && screen.mode().is_some_and(|now| mode.fits(&now, true))
}

/// Gives a screen its mode and confirms it. The driver's test must pass on the same device that
/// receives the change; if another screen shows up under that name, nothing more is written.
pub fn apply_mode(
    d: &dyn Displays,
    id: &str,
    mode: &Mode,
    persist: bool,
    expected_path: Option<&str>,
    wait: Wait,
) -> Result<Option<Screen>, Cancelled> {
    if !mode.is_valid() || id.trim().is_empty() {
        return Ok(None);
    }
    let mut identity: Option<(String, String)> = None;
    let mut same_device = |s: &Screen| {
        let (id, path) =
            identity.get_or_insert_with(|| (s.stable_id(), expected_path.map_or_else(|| s.device_path.clone(), str::to_string)));
        same(id, &s.stable_id()) && same(path, &s.device_path)
    };
    let (mut attempts, mut next, mut accepted) = (0, 0, false);
    // the desktop may disappear for a moment while the driver negotiates
    for poll in 0..=12 {
        if poll > 0 {
            wait(Duration::from_millis(200))?;
        }
        let screens = d.screens();
        let Some(screen) = unique(&screens, id).filter(|s| s.is_running()) else { continue };
        if !same_device(screen) {
            return Ok(None);
        }
        if if accepted { mode_reached(screen, mode) } else { already_applied(screen, mode) } {
            return Ok(Some(screen.clone()));
        }
        if attempts == 3 || poll < next || poll == 12 {
            continue;
        }
        if d.change_mode(&screen.name, mode, ModeChange::Test, Some(&screen.device_path)) != 0 {
            log!("Telas: o driver recusou {} em {}", mode.key(), screen.name);
            return Ok(None);
        }
        let again = d.screens();
        let Some(target) = unique(&again, id).filter(|s| s.is_running() && same(&s.name, &screen.name)) else { continue };
        let change = if persist { ModeChange::Persistent } else { ModeChange::Temporary };
        if !same_device(target) || d.change_mode(&target.name, mode, change, Some(&target.device_path)) != 0 {
            return Ok(None);
        }
        accepted = true;
        attempts += 1;
        next = poll + 4;
    }
    Ok(None)
}

/// The screens the settings ask to hide, as they are now: on, not the console screen, not the main
/// one, and each still the same device.
pub fn hidden_screens<'a>(hide: &[String], ready: &'a ReadyScreen) -> Vec<&'a Screen> {
    let mut out: Vec<&Screen> = Vec::new();
    for id in hide {
        let Some(s) = unique(&ready.screens, id) else { continue };
        if !s.active || s.primary || same(&s.name, &ready.screen.name) || !same(&s.stable_id(), id) {
            continue;
        }
        if !out.iter().any(|o| same(&o.name, &s.name)) {
            out.push(s);
        }
    }
    out
}

/// Where the black curtains go. None when a place can't be confirmed or would cover the console screen.
pub fn curtain_bounds(d: &dyn Displays, hide: &[String], ready: &ReadyScreen) -> Option<Vec<Rect>> {
    let focus = verified_bounds(&ready.screen, |n| d.bounds(n))?;
    hidden_screens(hide, ready).into_iter().map(|s| verified_bounds(s, |n| d.bounds(n)).filter(|r| !r.intersects(&focus))).collect()
}
