//! The controller as a mouse: the left stick moves the pointer, the right stick scrolls, A and B are the
//! buttons.

use std::time::Duration;

use crate::pads::Pad;
use crate::shortcuts::{A, B};

/// Radial dead zone of the left stick (pointer); worn sticks rest a little off center.
const MOVE_DEAD_ZONE: f64 = 0.18;
/// The right stick (wheel) needs a clearer push, so aiming with the left one never scrolls by accident.
const SCROLL_DEAD_ZONE: f64 = 0.3;
/// Full tilt crosses about this many screen heights per second, so a 4K TV feels like a 1080p one.
const SCREENS_PER_SECOND: f64 = 1.1;
const MIN_NOTCHES_PER_SECOND: f64 = 3.;
const MAX_NOTCHES_PER_SECOND: f64 = 16.;

/// Radial dead zone, then a squared curve: small tilts aim precisely, full tilt travels.
/// Input and output in -1..1; the direction is kept.
fn curve(x: f64, y: f64, dead_zone: f64) -> (f64, f64) {
    let magnitude = (x * x + y * y).sqrt();
    if magnitude <= dead_zone {
        return (0., 0.);
    }
    let scaled = ((magnitude - dead_zone) / (1. - dead_zone)).min(1.);
    let factor = scaled * scaled / magnitude;
    (x * factor, y * factor)
}

/// Left stick to pointer pixels, carrying the fractions between samples so slow moves don't stall.
#[derive(Default)]
struct PointerMotion {
    rest_x: f64,
    rest_y: f64,
}

impl PointerMotion {
    /// `x`, `y`: stick, -1..1, up positive (the screen's Y grows downward). `seconds`: time since the
    /// previous sample. `screen_height`: height of the screen in pixels.
    fn step(&mut self, x: f64, y: f64, seconds: f64, screen_height: i32, speed: f64) -> (i32, i32) {
        let (vx, vy) = curve(x, y, MOVE_DEAD_ZONE);
        if vx == 0. && vy == 0. {
            self.reset();
            return (0, 0);
        }
        let pixels_per_second = screen_height.max(720) as f64 * SCREENS_PER_SECOND * speed;
        self.rest_x += vx * pixels_per_second * seconds;
        self.rest_y -= vy * pixels_per_second * seconds;
        let (dx, dy) = (self.rest_x.trunc(), self.rest_y.trunc());
        self.rest_x -= dx;
        self.rest_y -= dy;
        (dx as i32, dy as i32)
    }

    fn reset(&mut self) {
        self.rest_x = 0.;
        self.rest_y = 0.;
    }
}

/// One right-stick axis to whole wheel notches (positive = up / right). Whole notches only, since some
/// programs ignore partial ones; the first notch goes out as soon as the stick leaves the dead zone.
#[derive(Default)]
struct WheelMotion {
    pending: f64,
    moving: bool,
}

impl WheelMotion {
    fn step(&mut self, axis: f64, seconds: f64) -> i32 {
        let magnitude = axis.abs();
        if magnitude <= SCROLL_DEAD_ZONE {
            self.reset();
            return 0;
        }
        let scaled = ((magnitude - SCROLL_DEAD_ZONE) / (1. - SCROLL_DEAD_ZONE)).min(1.);
        let rate = MIN_NOTCHES_PER_SECOND + (MAX_NOTCHES_PER_SECOND - MIN_NOTCHES_PER_SECOND) * scaled * scaled;
        if !self.moving {
            self.moving = true;
            self.pending = 1.;
        } else {
            self.pending += rate * seconds;
        }
        let notches = self.pending.trunc();
        self.pending -= notches;
        notches as i32 * if axis > 0. { 1 } else { -1 }
    }

    fn reset(&mut self) {
        self.pending = 0.;
        self.moving = false;
    }
}

/// A pad button as a mouse button: down when pressed, up when released (so a click, a double
/// click and a drag all work as with a real mouse). A button already held when the mouse mode
/// starts (the A that closed the app) is ignored until it is let go.
struct MouseButton {
    waiting_release: bool,
    down: bool,
}

impl MouseButton {
    /// One sample. `Some(true)`: press the button; `Some(false)`: release it.
    fn update(&mut self, held: bool) -> Option<bool> {
        if self.waiting_release {
            if !held {
                self.waiting_release = false;
            }
            return None;
        }
        if held == self.down {
            return None;
        }
        self.down = held;
        Some(held)
    }

    /// Starts over, ignoring the button until it is let go. True when the mouse button is still
    /// down and the caller must release it.
    fn reset(&mut self) -> bool {
        let was_down = self.down;
        self.down = false;
        self.waiting_release = true;
        was_down
    }
}

impl Default for MouseButton {
    fn default() -> Self {
        Self { waiting_release: true, down: false }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Button {
    Left,
    Right,
}

/// What the mouse should do.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum MouseEvent {
    /// Pixels to the right and down.
    Move(i32, i32),
    /// Whole notches, positive up or to the right.
    Wheel {
        notches: i32,
        sideways: bool,
    },
    Press(Button, bool),
}

/// Which pad moves the pointer: the first one touched after it was at rest, until the mouse is over. Steam
/// mirrors pads, and the mirror must not click a second time.
#[derive(Default)]
struct Owner {
    rested: Vec<u32>,
    pad: Option<u32>,
}

impl Owner {
    /// The pad that drives, and whether it only just took over. `Err`: the one that drove is gone.
    fn select<'a>(&mut self, pads: &'a [Pad]) -> Result<Option<(&'a Pad, bool)>, ()> {
        if let Some(owner) = self.pad {
            let pad = pads.iter().find(|p| p.id == owner);
            if pad.is_none() {
                *self = Self::default();
            }
            return pad.map(|p| Some((p, false))).ok_or(());
        }
        for pad in pads {
            if !Self::is_moved(pad) {
                if !self.rested.contains(&pad.id) {
                    self.rested.push(pad.id);
                }
            } else if self.rested.contains(&pad.id) {
                self.pad = Some(pad.id);
                return Ok(Some((pad, true)));
            }
        }
        Ok(None)
    }

    fn is_moved(pad: &Pad) -> bool {
        pad.buttons != 0
            || pad.left.0.hypot(pad.left.1) as f64 > MOVE_DEAD_ZONE
            || pad.right.0.abs().max(pad.right.1.abs()) as f64 > SCROLL_DEAD_ZONE
    }
}

/// How the user likes the mouse, and where it is.
#[derive(Clone, Copy, Debug)]
pub struct Feel {
    /// Height in pixels of the screen the pointer is on.
    pub screen: i32,
    pub speed: f64,
    pub swap_confirm: bool,
}

/// One pad as a mouse.
#[derive(Default)]
pub struct PadMouse {
    owner: Owner,
    motion: PointerMotion,
    wheel: (WheelMotion, WheelMotion),
    left: MouseButton,
    right: MouseButton,
    last: Option<Duration>,
}

impl PadMouse {
    pub fn update(&mut self, pads: &[Pad], now: Duration, feel: &Feel, mut send: impl FnMut(MouseEvent)) {
        // a pause (sleep, a stall) must not throw the pointer across the screen
        let seconds = self.last.map_or(0., |last| now.saturating_sub(last).as_secs_f64().min(0.05));
        self.last = Some(now);
        let (pad, new) = match self.owner.select(pads) {
            Ok(Some(found)) => found,
            Ok(None) => return,
            // its battery ran out in the middle of a drag
            Err(()) => return self.stop(send),
        };
        let (confirm, back) = if feel.swap_confirm { (B, A) } else { (A, B) };
        if new {
            // it was at rest a moment ago, so this may well be a click
            self.left.update(false);
            self.right.update(false);
        }
        let (dx, dy) = self.motion.step(pad.left.0 as f64, pad.left.1 as f64, seconds, feel.screen, feel.speed);
        if (dx, dy) != (0, 0) {
            send(MouseEvent::Move(dx, dy));
        }
        for (wheel, axis, sideways) in [(&mut self.wheel.0, pad.right.1, false), (&mut self.wheel.1, pad.right.0, true)] {
            let notches = wheel.step(axis as f64, seconds);
            if notches != 0 {
                send(MouseEvent::Wheel { notches, sideways });
            }
        }
        for (button, mask, which) in [(&mut self.left, confirm, Button::Left), (&mut self.right, back, Button::Right)] {
            if let Some(down) = button.update(pad.buttons & mask != 0) {
                send(MouseEvent::Press(which, down));
            }
        }
    }

    /// Starts over, and never leaves a mouse button down.
    pub fn stop(&mut self, mut send: impl FnMut(MouseEvent)) {
        for (button, which) in [(&mut self.left, Button::Left), (&mut self.right, Button::Right)] {
            if button.reset() {
                send(MouseEvent::Press(which, false));
            }
        }
        *self = Self::default();
    }
}
