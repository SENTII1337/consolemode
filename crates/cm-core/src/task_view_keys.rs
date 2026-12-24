//! Turns the controller into the keys Windows' Task View understands (ported from 1.7's
//! TaskViewKeys): the D-pad and the left stick move (a held direction repeats, like a held arrow
//! key), A is Enter and B is Escape. Nothing counts until every button has been let go once:
//! the shortcut that opened Task View is usually still held. Pure, so it is tested.

use std::time::Duration;

use crate::shortcuts::{A, B, DPAD_DOWN, DPAD_LEFT, DPAD_RIGHT, DPAD_UP};

/// A key the controller stands for while Task View is open.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum TaskViewKey {
    Left,
    Right,
    Up,
    Down,
    /// A: opens the window in focus (and Task View closes).
    Enter,
    /// B: closes Task View, back to where you were.
    Escape,
}

/// What the controller does at one moment: XInput bits, and the left stick (-1..1, up positive).
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct TaskViewPad {
    pub buttons: u16,
    pub stick_x: f64,
    pub stick_y: f64,
}

/// How far the stick goes (0 to 1) before it counts as a direction.
pub const STICK_THRESHOLD: f64 = 0.55;
pub const REPEAT_DELAY: Duration = Duration::from_millis(420);
pub const REPEAT_INTERVAL: Duration = Duration::from_millis(140);

#[derive(Default)]
pub struct TaskViewKeys {
    armed: bool,
    direction: Option<TaskViewKey>,
    next_repeat: Duration,
    a_down: bool,
    b_down: bool,
}

impl TaskViewKeys {
    pub fn new() -> Self {
        Self::default()
    }

    /// The keys to send for this sample, taken at `now`.
    pub fn step(&mut self, pad: TaskViewPad, now: Duration) -> Vec<TaskViewKey> {
        let mut keys = Vec::new();
        let direction = direction(pad);
        let a = pad.buttons & A != 0;
        let b = pad.buttons & B != 0;

        if !self.armed {
            if pad.buttons == 0 && direction.is_none() {
                self.armed = true;
            }
            return keys;
        }

        if direction != self.direction {
            self.direction = direction;
            if let Some(pressed) = direction {
                keys.push(pressed);
                self.next_repeat = now + REPEAT_DELAY;
            }
        } else if let Some(held) = direction {
            if now >= self.next_repeat {
                keys.push(held);
                self.next_repeat = now + REPEAT_INTERVAL;
            }
        }

        // A and B act when pressed, once per press.
        if a && !self.a_down {
            keys.push(TaskViewKey::Enter);
        }
        if b && !self.b_down {
            keys.push(TaskViewKey::Escape);
        }
        self.a_down = a;
        self.b_down = b;
        keys
    }
}

/// The D-pad first; otherwise the stick, along its stronger axis once it is pushed far enough.
pub fn direction(pad: TaskViewPad) -> Option<TaskViewKey> {
    if pad.buttons & DPAD_LEFT != 0 {
        return Some(TaskViewKey::Left);
    }
    if pad.buttons & DPAD_RIGHT != 0 {
        return Some(TaskViewKey::Right);
    }
    if pad.buttons & DPAD_UP != 0 {
        return Some(TaskViewKey::Up);
    }
    if pad.buttons & DPAD_DOWN != 0 {
        return Some(TaskViewKey::Down);
    }
    let (x, y) = (pad.stick_x, pad.stick_y);
    if x.abs().max(y.abs()) < STICK_THRESHOLD {
        return None;
    }
    if x.abs() >= y.abs() {
        return Some(if x < 0. { TaskViewKey::Left } else { TaskViewKey::Right });
    }
    // Stick up is positive.
    Some(if y > 0. { TaskViewKey::Up } else { TaskViewKey::Down })
}
