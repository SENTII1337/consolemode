//! Controller shortcuts (ported from 1.7's ControllerShortcuts and ControllerHoldWatcher): which
//! buttons a shortcut may use, what a combo is called, which two shortcuts collide, and when a
//! held combo fires. Buttons are XInput bits (every pad is translated to the same bits), 0 = not set.
//! Pure, so it is tested anywhere.

use std::time::Duration;

use crate::config::Config;

pub const GUIDE: u16 = 0x0400;
pub const START: u16 = 0x0010;
pub const BACK: u16 = 0x0020;
pub const A: u16 = 0x1000;
pub const B: u16 = 0x2000;
pub const X: u16 = 0x4000;
pub const Y: u16 = 0x8000;
pub const LB: u16 = 0x0100;
pub const RB: u16 = 0x0200;
pub const DPAD_UP: u16 = 0x0001;
pub const DPAD_DOWN: u16 = 0x0002;
pub const DPAD_LEFT: u16 = 0x0004;
pub const DPAD_RIGHT: u16 = 0x0008;

/// Buttons a shortcut can use: the ones every pad reports. The D-pad is left out (1.7: a Sony
/// pad's left stick also set those bits) and so are the shoulders.
pub const ALLOWED: u16 = GUIDE | START | BACK | A | B | X | Y;

/// How long the Home and Exit shortcuts are held (1.7 `ControllerHoldWatcher.LongHold`).
pub const LONG_HOLD: Duration = Duration::from_millis(900);
/// Task View fires sooner than the rest: it changes nothing.
pub const QUICK_HOLD: Duration = Duration::from_millis(250);
/// Select + Y is common in games, so the session panel asks for a clear hold.
pub const MENU_HOLD: Duration = Duration::from_secs(1);
/// The Guide button alone is a deliberate hold for Task View, like on a console.
pub const GUIDE_TASK_VIEW_HOLD: Duration = Duration::from_millis(600);

/// What a controller shortcut does.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Slot {
    /// Idle in the tray (or behind other windows): bring Console Mode to the front.
    Home,
    /// In a session: open the menu over the game.
    Menu,
    /// In a session: go back to the PC (restore the desk).
    Exit,
    /// Anytime: Windows' Task View (Win + Tab), driven with the controller while it is open.
    TaskView,
}

/// In the order masks are stored (`[home, menu, exit, task view]`).
pub const SLOTS: [Slot; 4] = [Slot::Home, Slot::Menu, Slot::Exit, Slot::TaskView];

impl Slot {
    pub fn index(self) -> usize {
        self as usize
    }

    /// How long the combo is held before the shortcut fires.
    pub fn hold(self, mask: u16) -> Duration {
        match self {
            Slot::Home | Slot::Exit => LONG_HOLD,
            Slot::Menu => MENU_HOLD,
            Slot::TaskView if mask == GUIDE => GUIDE_TASK_VIEW_HOLD,
            Slot::TaskView => QUICK_HOLD,
        }
    }
}

/// The combo offered for each shortcut.
pub fn suggested(slot: Slot) -> u16 {
    match slot {
        Slot::Home => GUIDE,
        Slot::Menu => BACK | Y,
        Slot::TaskView => BACK | X,
        Slot::Exit => START | BACK,
    }
}

/// The combos the settings rows cycle through, the suggested one first. Off (0) is the row's
/// own first choice, so it is not listed here.
pub fn presets(slot: Slot) -> Vec<u16> {
    let mut list = vec![suggested(slot)];
    for m in [GUIDE, BACK | Y, BACK | X, START | BACK, BACK | B, START | Y] {
        if !list.contains(&m) {
            list.push(m);
        }
    }
    list
}

/// Config value to a valid mask: unknown bits are dropped, junk becomes "not set".
pub fn sanitize(raw: i64) -> u16 {
    if !(0..=u16::MAX as i64).contains(&raw) { 0 } else { raw as u16 & ALLOWED }
}

pub fn button_count(mask: u16) -> u32 {
    mask.count_ones()
}

/// Whether any one device holds the full combo (the buttons of two pads are never combined).
pub fn is_held_on_any_device(mask: u16, device_states: impl IntoIterator<Item = u16>) -> bool {
    mask != 0 && device_states.into_iter().any(|buttons| buttons & mask == mask)
}

/// A combo of two or more buttons, or the Guide button alone. A single face button would fire
/// in the middle of any game.
pub fn is_acceptable(mask: u16) -> bool {
    mask != 0 && mask & !ALLOWED == 0 && (mask & GUIDE != 0 || button_count(mask) >= 2)
}

/// Two combos collide when one is the other or contains it: both would fire together.
pub fn overlaps(a: u16, b: u16) -> bool {
    if a == 0 || b == 0 {
        return false;
    }
    let both = a & b;
    both == a || both == b
}

/// The other shortcut that `mask` would collide with, if any. `current`: saved masks by [`Slot::index`].
pub fn find_conflict(slot: Slot, mask: u16, current: &[u16; 4]) -> Option<Slot> {
    SLOTS.into_iter().find(|other| *other != slot && overlaps(mask, current[other.index()]))
}

/// "Select + Y" on an Xbox pad, "Create + △" on a PlayStation one; "" when not set.
pub fn format(mask: u16, playstation: bool) -> String {
    const NAMES: [(u16, &str, &str); 7] = [
        (GUIDE, "Xbox", "PS"),
        (BACK, "Select", "Create"),
        (START, "Start", "Options"),
        (A, "A", "✕"),
        (B, "B", "○"),
        (X, "X", "□"),
        (Y, "Y", "△"),
    ];
    NAMES
        .iter()
        .filter(|(bit, ..)| mask & bit != 0)
        .map(|(_, xbox, sony)| if playstation { *sony } else { *xbox })
        .collect::<Vec<_>>()
        .join(" + ")
}

/// The four saved shortcuts, cleaned like 1.7's `LoadShortcuts`: unknown bits are dropped, a combo
/// that is not acceptable or that collides with an earlier slot becomes "not set". 0 = not set.
pub fn masks(c: &Config) -> [u16; 4] {
    let mut m = [0u16; 4];
    for slot in SLOTS {
        m[slot.index()] = sanitize(c.shortcut(slot) as i64);
    }
    for slot in SLOTS {
        let mask = m[slot.index()];
        if mask == 0 {
            continue;
        }
        if !is_acceptable(mask) || find_conflict(slot, mask, &m).is_some_and(|other| other.index() < slot.index()) {
            m[slot.index()] = 0;
        }
    }
    m
}

impl Config {
    /// The saved XInput bitmask of a shortcut, as it is in the file.
    pub fn shortcut(&self, slot: Slot) -> i32 {
        match slot {
            Slot::Home => self.home_shortcut,
            Slot::Menu => self.menu_shortcut,
            Slot::Exit => self.exit_shortcut,
            Slot::TaskView => self.task_view_shortcut,
        }
    }

    pub fn set_shortcut(&mut self, slot: Slot, mask: u16) {
        let v = mask as i32;
        match slot {
            Slot::Home => self.home_shortcut = v,
            Slot::Menu => self.menu_shortcut = v,
            Slot::Exit => self.exit_shortcut = v,
            Slot::TaskView => self.task_view_shortcut = v,
        }
    }
}

// ───────────── "Gravar combinação…": capturing a combo from the pad ─────────────

/// Why a captured combo was not saved.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum CaptureError {
    /// B alone, let go: the capture was cancelled (a lone B is never a shortcut).
    Cancelled,
    /// One face button alone (or nothing usable).
    NotAllowed,
    /// The combo is, or contains, or is contained in another shortcut's.
    InUse(Slot),
}

/// What a captured combo means for `slot` (1.7 `ShortcutPicker.Poll` and `TrySetShortcut`).
pub fn check_capture(slot: Slot, mask: u16, current: &[u16; 4]) -> Result<u16, CaptureError> {
    if mask == B {
        return Err(CaptureError::Cancelled);
    }
    if !is_acceptable(mask) {
        return Err(CaptureError::NotAllowed);
    }
    match find_conflict(slot, mask, current) {
        Some(other) => Err(CaptureError::InUse(other)),
        None => Ok(mask),
    }
}

/// Captures one pad's buttons until that pad lets go, then reports the combo (1.7 `ShortcutCapture`).
/// Each pad arms on its own after a poll with nothing held, so the A that started the capture (still
/// down) or another pad being held never counts, and two pads are never mixed into one combo.
#[derive(Default)]
pub struct Capture {
    released: std::collections::BTreeSet<u32>,
    device: Option<u32>,
    seen: u16,
    held: u16,
}

impl Capture {
    pub fn new() -> Self {
        Self::default()
    }

    /// The allowed buttons held right now on the pad being captured (for the live text).
    pub fn current_held(&self) -> u16 {
        self.held
    }

    /// One poll of every pad: (id, buttons). Returns the combo when the captured pad lets go or leaves.
    pub fn feed(&mut self, devices: &[(u32, u16)]) -> Option<u16> {
        self.held = 0;
        self.released.retain(|id| devices.iter().any(|(d, _)| d == id));
        if let Some(device) = self.device {
            let held = devices.iter().find(|(d, _)| *d == device).map(|(_, b)| b & ALLOWED);
            match held {
                Some(h) if h != 0 => {
                    self.held = h;
                    self.seen |= h;
                    return None;
                }
                still => {
                    self.device = None;
                    if still.is_some() {
                        self.released.insert(device);
                    }
                    let combo = std::mem::take(&mut self.seen);
                    return (combo != 0).then_some(combo);
                }
            }
        }
        let mut sorted: Vec<(u32, u16)> = devices.to_vec();
        sorted.sort_by_key(|(id, _)| *id);
        for (id, buttons) in sorted {
            let held = buttons & ALLOWED;
            if held == 0 {
                self.released.insert(id);
                continue;
            }
            if !self.released.contains(&id) {
                continue;
            }
            self.device = Some(id);
            self.held = held;
            self.seen = held;
            break;
        }
        None
    }
}
