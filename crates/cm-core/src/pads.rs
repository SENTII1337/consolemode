//! What the controllers are doing, turned into app actions: navigation with repeat, shortcut holds and
//! the Guide/PS button gestures. One pad drives a gesture from start to end, and a button that was
//! already down when a reader starts never counts until it is let go.

use std::time::Duration;

use crate::shortcuts::{self, A, ALLOWED, B, BACK, DPAD_DOWN, DPAD_LEFT, DPAD_RIGHT, DPAD_UP, GUIDE, LB, RB, SLOTS, START, Slot, X, Y};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum PadKind {
    Xbox,
    PlayStation,
    Nintendo,
    #[default]
    Generic,
}

/// One controller at one moment. Buttons use the XInput bits, by what is printed on them: on a
/// Nintendo pad A is the one on the right. Sticks are -1..1, up positive; triggers 0..1.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Pad {
    pub id: u32,
    pub kind: PadKind,
    pub buttons: u16,
    pub left: (f32, f32),
    pub right: (f32, f32),
    pub triggers: (f32, f32),
}

impl Pad {
    const DIRECTION: f32 = 0.5;

    /// The D-pad, or the left stick pushed past half way.
    fn directions(&self) -> u16 {
        let (x, y) = self.left;
        let stick = [
            (y > Self::DIRECTION, DPAD_UP),
            (y < -Self::DIRECTION, DPAD_DOWN),
            (x < -Self::DIRECTION, DPAD_LEFT),
            (x > Self::DIRECTION, DPAD_RIGHT),
        ];
        stick.iter().filter(|(on, _)| *on).fold(self.buttons & (DPAD_UP | DPAD_DOWN | DPAD_LEFT | DPAD_RIGHT), |all, (_, bit)| all | bit)
    }

    pub fn is_touched(&self) -> bool {
        self.buttons != 0 || self.directions() != 0 || self.triggers.0 > 0.12 || self.triggers.1 > 0.12
    }
}

/// What a button means in the interface.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Action {
    Confirm,
    Back,
    Up,
    Down,
    Left,
    Right,
    /// Start / Options.
    Menu,
    /// X / Square.
    Option,
    /// Y / Triangle.
    Alt,
    PreviousTab,
    NextTab,
}

const ACTIONS: [(Action, u16); 11] = [
    (Action::Confirm, A),
    (Action::Back, B),
    (Action::Up, DPAD_UP),
    (Action::Down, DPAD_DOWN),
    (Action::Left, DPAD_LEFT),
    (Action::Right, DPAD_RIGHT),
    (Action::Menu, START),
    (Action::Option, X),
    (Action::Alt, Y),
    (Action::PreviousTab, LB),
    (Action::NextTab, RB),
];
const FACES: u16 = A | B | X | Y;

/// Turns the pads into actions while a Console Mode window is in front.
pub struct Navigator {
    /// Shortcuts that include a face button: that button acts on release, unless it became the shortcut.
    chords: Vec<u16>,
    deferred: u16,
    swap_confirm: bool,
    known: Vec<u32>,
    primed: bool,
    wait_neutral: bool,
    previous: u16,
    pending: u16,
    /// Next repeat of a held direction.
    repeat: [Duration; 4],
}

impl Navigator {
    const REPEAT_DELAY: Duration = Duration::from_millis(400);
    const REPEAT_EVERY: Duration = Duration::from_millis(120);

    pub fn new(shortcuts: &[u16], swap_confirm: bool) -> Self {
        let chords: Vec<u16> = shortcuts.iter().copied().filter(|m| m & FACES != 0 && shortcuts::is_acceptable(*m)).collect();
        Self {
            deferred: chords.iter().fold(0, |all, m| all | m & FACES),
            chords,
            swap_confirm,
            known: Vec::new(),
            primed: false,
            wait_neutral: false,
            previous: 0,
            pending: 0,
            repeat: [Duration::ZERO; 4],
        }
    }

    /// Everything held now is ignored until released: a window just opened, or came to the front.
    pub fn pause(&mut self) {
        self.primed = false;
    }

    /// Like [`pause`](Self::pause), but also ignores presses until all buttons are up (after a dialog).
    pub fn wait_for_neutral(&mut self) {
        self.wait_neutral = true;
    }

    pub fn update(&mut self, pads: &[Pad], now: Duration) -> Vec<Action> {
        let ids: Vec<u32> = pads.iter().map(|p| p.id).collect();
        // a pad that just appeared may report anything at first
        if ids.iter().any(|id| !self.known.contains(id)) {
            self.primed = false;
        }
        self.known = ids;
        let mut held = pads.iter().fold(0, |all, p| all | (p.buttons & !(DPAD_UP | DPAD_DOWN | DPAD_LEFT | DPAD_RIGHT)) | p.directions());
        if self.wait_neutral {
            if held & (FACES | START) != 0 {
                return Vec::new();
            }
            self.wait_neutral = false;
            self.primed = false;
        }
        let used = pads.iter().flat_map(|p| self.chords.iter().filter(move |m| p.buttons & **m == **m)).fold(0, |all, m| all | m);
        // moving up or down in a list never slips sideways on a loose stick
        if held & (DPAD_UP | DPAD_DOWN) != 0 {
            held &= !(DPAD_LEFT | DPAD_RIGHT);
        }
        let pressed = held & !self.previous;
        let tapped = if self.primed { self.pending & !held & !used } else { 0 };
        self.pending = if self.primed { (self.pending & held | pressed) & self.deferred & !used } else { 0 };
        let mut fire = if self.primed { (pressed & !self.deferred) | tapped } else { 0 };
        for (i, bit) in [DPAD_UP, DPAD_DOWN, DPAD_LEFT, DPAD_RIGHT].into_iter().enumerate() {
            if pressed & bit != 0 {
                self.repeat[i] = now + Self::REPEAT_DELAY;
            } else if held & bit != 0 && now >= self.repeat[i] {
                if self.primed {
                    fire |= bit;
                }
                self.repeat[i] = now + Self::REPEAT_EVERY;
            }
        }
        self.previous = held;
        self.primed = true;
        ACTIONS
            .iter()
            .filter(|(_, bit)| fire & bit != 0)
            .map(|(action, _)| match action {
                Action::Confirm if self.swap_confirm => Action::Back,
                Action::Back if self.swap_confirm => Action::Confirm,
                other => *other,
            })
            .collect()
    }
}

// ── shortcuts ──────────────────────────────────────────────────────────────────────────────────

#[derive(Clone, Copy, Default)]
struct Hold {
    mask: u16,
    duration: Duration,
    device: Option<u32>,
    since: Duration,
    wait_release: bool,
}

#[derive(Clone, Copy)]
struct Sample {
    device: u32,
    buttons: u16,
    /// Buttons that have been down since before the reader started.
    unreleased: u16,
}

/// The four shortcuts. Each fires once per hold, on one pad, and only with exactly its buttons.
#[derive(Default)]
pub struct Holds {
    holds: [Hold; 4],
    samples: Vec<Sample>,
}

impl Holds {
    /// `mask` 0 turns the shortcut off. `at_once`: a tap is enough.
    pub fn configure(&mut self, slot: Slot, mask: u16, at_once: bool) {
        let mask = if shortcuts::is_acceptable(mask) { mask } else { 0 };
        let duration = if at_once { Duration::ZERO } else { slot.hold(mask) };
        let hold = &mut self.holds[slot.index()];
        if (hold.mask, hold.duration) != (mask, duration) {
            *hold = Hold { mask, duration, wait_release: true, ..Hold::default() };
        }
    }

    pub fn is_active(&self) -> bool {
        self.holds.iter().any(|h| h.mask != 0)
    }

    /// Forgets what is held: after sleep, or while another user's session is in front.
    pub fn reset(&mut self) {
        self.samples.clear();
        for hold in &mut self.holds {
            (hold.device, hold.wait_release) = (None, true);
        }
    }

    pub fn update(&mut self, pads: &[Pad], now: Duration) -> Vec<Slot> {
        self.samples.retain(|s| pads.iter().any(|p| p.id == s.device));
        for pad in pads {
            match self.samples.iter_mut().find(|s| s.device == pad.id) {
                Some(s) => (s.buttons, s.unreleased) = (pad.buttons, s.unreleased & pad.buttons),
                None => self.samples.push(Sample { device: pad.id, buttons: pad.buttons, unreleased: pad.buttons }),
            }
        }
        SLOTS.into_iter().filter(|slot| self.fired(*slot, now)).collect()
    }

    /// Whether a long hold is more than half way: what it opens can get ready.
    pub fn is_coming(&self, now: Duration) -> bool {
        self.holds
            .iter()
            .any(|h| h.device.is_some() && !h.wait_release && !h.duration.is_zero() && now.saturating_sub(h.since) >= h.duration / 2)
    }

    fn fired(&mut self, slot: Slot, now: Duration) -> bool {
        let hold = &mut self.holds[slot.index()];
        if hold.mask == 0 {
            return false;
        }
        if hold.wait_release && self.samples.iter().any(|s| Some(s.device) == hold.device && s.buttons & hold.mask != 0) {
            return false;
        }
        let mut matching =
            self.samples.iter().filter(|s| s.buttons & ALLOWED == hold.mask && s.unreleased & hold.mask != hold.mask).map(|s| s.device);
        let first = matching.next();
        let matched = if first == hold.device || matching.any(|d| Some(d) == hold.device) { hold.device } else { first };
        let Some(device) = matched else {
            (hold.device, hold.wait_release) = (None, false);
            return false;
        };
        if hold.wait_release {
            return false;
        }
        if hold.device != Some(device) {
            (hold.device, hold.since) = (Some(device), now);
        }
        if now.saturating_sub(hold.since) < hold.duration {
            return false;
        }
        hold.wait_release = true;
        true
    }
}

// ── Guide / PS button ──────────────────────────────────────────────────────────────────────────

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum GuideAction {
    /// One press: Steam (inside a game that is Steam's own overlay, so nothing is opened over it).
    Steam,
    /// Two presses: the Console Mode window.
    ShowConsoleMode,
    /// Held for five seconds: the session panel.
    Panel,
}

/// Tells one press, two presses and a long hold apart. Steam Input mirrors a pad as a second one, so
/// after a gesture every source has to be released again.
#[derive(Default)]
pub struct GuideGesture {
    armed: Vec<u32>,
    owner: Option<u32>,
    down: bool,
    waiting: bool,
    second: bool,
    held: bool,
    since: Duration,
    released: Duration,
    quiet_until: Duration,
}

impl GuideGesture {
    const DOUBLE_TAP: Duration = Duration::from_millis(350);
    const MAX_TAP: Duration = Duration::from_millis(700);
    const HOLD: Duration = Duration::from_secs(5);

    pub fn reset(&mut self) {
        *self = Self::default();
    }

    /// Whether the button is held past a press, on the way to the panel.
    pub fn is_coming(&self, now: Duration) -> bool {
        self.down && !self.held && now.saturating_sub(self.since) >= Self::HOLD / 2
    }

    pub fn update(&mut self, pads: &[Pad], now: Duration) -> Option<GuideAction> {
        self.armed.retain(|id| pads.iter().any(|p| p.id == *id));
        for pad in pads {
            if pad.buttons & ALLOWED == 0 {
                if !self.armed.contains(&pad.id) {
                    self.armed.push(pad.id);
                }
            } else if now < self.quiet_until || self.owner.is_some_and(|o| o != pad.id) {
                self.armed.retain(|id| *id != pad.id);
            }
        }
        let owner = match self.owner {
            Some(id) => pads.iter().find(|p| p.id == id),
            None if now < self.quiet_until => return None,
            None => {
                let pad = pads.iter().find(|p| p.buttons & ALLOWED == GUIDE && self.armed.contains(&p.id))?;
                self.owner = Some(pad.id);
                Some(pad)
            }
        };
        let buttons = owner.map(|p| p.buttons & ALLOWED);
        let down = match buttons {
            Some(0) => false,
            Some(GUIDE) => true,
            _ => {
                self.finish(now);
                return None;
            }
        };
        if self.waiting && !self.down && now.saturating_sub(self.released) > Self::DOUBLE_TAP {
            if down {
                (self.waiting, self.second, self.down, self.since) = (false, false, true, now);
            } else {
                self.finish(now);
            }
            return Some(GuideAction::Steam);
        }
        if down {
            if !self.down {
                (self.down, self.since, self.second, self.waiting) = (true, now, self.waiting, false);
            }
            if !self.held && now.saturating_sub(self.since) >= Self::HOLD {
                (self.held, self.waiting) = (true, false);
                return Some(GuideAction::Panel);
            }
        } else if self.down {
            self.down = false;
            if self.held || now.saturating_sub(self.since) >= Self::MAX_TAP {
                self.finish(now);
            } else if self.second {
                self.finish(now);
                return Some(GuideAction::ShowConsoleMode);
            } else {
                (self.waiting, self.released) = (true, now);
            }
        }
        None
    }

    fn finish(&mut self, now: Duration) {
        *self = Self { quiet_until: now + Self::DOUBLE_TAP, ..Self::default() };
    }
}

// ── how often ──────────────────────────────────────────────────────────────────────────────────

/// What the pads are being read for.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Purpose {
    /// A pad moves the pointer.
    Pointer,
    /// A window of ours is in front, or a shortcut is being recorded.
    Window,
    /// Short presses count: the Guide button's gestures, or a shortcut that answers to a tap.
    Taps,
    /// Only combinations that are held for a while.
    Holds,
    /// Nothing listens. A pad that comes or goes is still noticed.
    Arrivals,
}

/// How often the pads are looked at. Windows can't say that a button went down, so they have to be
/// asked. During a game that is the only work this program does all the time, and playing must not make
/// it more: there, only the buttons of a shortcut speed it up.
#[derive(Default)]
pub struct Pace {
    /// When something that matters was last held.
    busy: Option<Duration>,
}

impl Pace {
    /// As close as anything needs: a frame of a 120 Hz screen.
    pub const CLOSE: Duration = Duration::from_millis(8);
    pub const STEADY: Duration = Duration::from_millis(16);
    /// Shorter than a press of the Guide button can be.
    pub const TAPS: Duration = Duration::from_millis(40);
    pub const HOLDS: Duration = Duration::from_millis(100);
    pub const ARRIVALS: Duration = Duration::from_secs(1);
    /// Longer than the gap in a double press.
    const LINGER: Duration = Duration::from_millis(500);
    const LEFT_ALONE: Duration = Duration::from_secs(10);

    /// How long until the next look. `shortcuts`: the masks that mean something now.
    pub fn next(&mut self, purpose: Purpose, shortcuts: &[u16], pads: &[Pad], now: Duration) -> Duration {
        let held = match purpose {
            Purpose::Pointer | Purpose::Window => {
                let stick = |(x, y): (f32, f32)| x.abs().max(y.abs()) > 0.1;
                pads.iter().any(|p| p.is_touched() || stick(p.left) || stick(p.right))
            }
            Purpose::Taps => pads.iter().any(|p| p.buttons & GUIDE != 0 || starts(p.buttons, shortcuts)),
            Purpose::Holds => pads.iter().any(|p| starts(p.buttons, shortcuts)),
            Purpose::Arrivals => false,
        };
        if held {
            self.busy = Some(now);
        }
        let rest = self.busy.map_or(Duration::MAX, |at| now.saturating_sub(at));
        match purpose {
            Purpose::Pointer | Purpose::Window if rest < Self::LINGER => Self::CLOSE,
            Purpose::Window if rest >= Self::LEFT_ALONE => 2 * Self::STEADY,
            Purpose::Pointer | Purpose::Window => Self::STEADY,
            Purpose::Taps | Purpose::Holds if rest < Self::LINGER => Self::STEADY,
            Purpose::Taps => Self::TAPS,
            Purpose::Holds => Self::HOLDS,
            Purpose::Arrivals => Self::ARRIVALS,
        }
    }
}

/// Whether a shortcut may be on its way: all its buttons, or one of those that games rarely use.
fn starts(buttons: u16, shortcuts: &[u16]) -> bool {
    shortcuts.iter().any(|mask| {
        let part = buttons & mask;
        *mask != 0 && (part == *mask || part & (GUIDE | START | BACK) != 0)
    })
}

/// What is pressed, for the controller test.
pub fn describe(pad: &Pad, playstation: bool) -> String {
    let shortcut = shortcuts::format(pad.buttons & ALLOWED, playstation);
    let directions = pad.directions();
    let arrows: String = [(DPAD_UP, '↑'), (DPAD_DOWN, '↓'), (DPAD_LEFT, '←'), (DPAD_RIGHT, '→')]
        .iter()
        .filter(|(bit, _)| directions & bit != 0)
        .map(|(_, c)| *c)
        .collect();
    let shoulders = [(LB, if playstation { "L1" } else { "LB" }), (RB, if playstation { "R1" } else { "RB" })];
    let mut parts: Vec<String> = shoulders.iter().filter(|(bit, _)| pad.buttons & bit != 0).map(|(_, n)| n.to_string()).collect();
    if !shortcut.is_empty() {
        parts.insert(0, shortcut);
    }
    if !arrows.is_empty() {
        parts.push(arrows);
    }
    parts.join(" + ")
}

/// Whether Select/Create has been seen on a pad: some pads in some modes never send it.
pub fn sends_back_button(pad: &Pad) -> bool {
    pad.buttons & BACK != 0
}
