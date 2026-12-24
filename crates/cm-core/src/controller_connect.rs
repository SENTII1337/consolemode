//! When a controller connecting should bring Console Mode up (ported from 1.7's
//! ControllerConnectPolicy and the button bits of ControllerMapping). Pure, so it is tested.
//! Times are on any monotonic clock (time since the app started).

use std::time::Duration;

/// Pads already connected report themselves right after startup.
pub const STARTUP_GRACE: Duration = Duration::from_secs(15);

/// Wireless pads reconnect on their own after a session ends.
pub const RESTORE_GRACE: Duration = Duration::from_secs(30);

/// `now`: the clock now; `started_at`: when the app started; `quiet_until`: the end of the quiet
/// time after a session (ZERO = none); `can_trigger`: the option is on, the app sits in the tray
/// and no session runs.
pub fn should_trigger(now: Duration, started_at: Duration, quiet_until: Duration, can_trigger: bool) -> bool {
    can_trigger && now.saturating_sub(started_at) >= STARTUP_GRACE && now >= quiet_until
}

/// A button of the pad as SDL names it: the same on Xbox and PlayStation.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PadButton {
    South,
    East,
    West,
    North,
    Back,
    Start,
    Guide,
    LeftShoulder,
    RightShoulder,
    DpadUp,
    DpadDown,
    DpadLeft,
    DpadRight,
}

impl PadButton {
    /// The XInput bit every shortcut works with (Cross = A, Circle = B, Square = X, Triangle = Y,
    /// Create/Share = Back, Options = Start, PS = Guide; the same table 1.7 applies to a Sony report).
    pub fn bit(self) -> u16 {
        use crate::shortcuts::*;
        match self {
            PadButton::South => A,
            PadButton::East => B,
            PadButton::West => X,
            PadButton::North => Y,
            PadButton::Back => BACK,
            PadButton::Start => START,
            PadButton::Guide => GUIDE,
            PadButton::LeftShoulder => LB,
            PadButton::RightShoulder => RB,
            PadButton::DpadUp => DPAD_UP,
            PadButton::DpadDown => DPAD_DOWN,
            PadButton::DpadLeft => DPAD_LEFT,
            PadButton::DpadRight => DPAD_RIGHT,
        }
    }
}
