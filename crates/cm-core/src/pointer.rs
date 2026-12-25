//! "Park the pointer" (ported from 1.7's PointerParking, issue #172): a session that starts leaves
//! the mouse pointer in the middle of the TV, so it is moved to a corner of the game screen, out of
//! the way. Steam and others recenter it while their window opens, so it is done twice. Going back
//! to the PC puts it where it was before the session. Pure, so it is tested anywhere.

use std::time::Duration;

/// How far inside the corner the pointer sits (some TVs crop the very edge).
pub const MARGIN: i32 = 6;
/// How many times the pointer is parked per session.
pub const PARKS: u32 = 2;
/// Between two parks, so the second one lands after the launcher has settled.
pub const BETWEEN: Duration = Duration::from_secs(3);
/// Xbox mode shows no window to watch: it is parked this long after the launch instead.
pub const XBOX_DELAY: Duration = Duration::from_secs(4);

/// The bottom-right corner of a screen `(left, top, right, bottom)`, a few pixels inside it.
pub fn bottom_right(rect: (i32, i32, i32, i32)) -> (i32, i32) {
    let (w, h) = (rect.2.saturating_sub(rect.0), rect.3.saturating_sub(rect.1));
    (rect.0 + (w - 1 - MARGIN).max(0), rect.1 + (h - 1 - MARGIN).max(0))
}

/// `done`: times parked in this session; `ready`: the launcher is up (its window appeared, or the
/// Xbox delay passed); `since_last`: time since the last park.
pub fn is_due(enabled: bool, done: u32, ready: bool, since_last: Option<Duration>) -> bool {
    enabled && ready && done < PARKS && since_last.is_none_or(|d| d >= BETWEEN)
}

/// Going back to the PC: the pointer returns to where it was, but only when it was parked in this
/// session (otherwise the user may have moved it on purpose) and that spot is on a screen that is on.
pub fn should_return(before: Option<(i32, i32)>, parks: u32, on_screen: bool) -> bool {
    before.is_some() && parks > 0 && on_screen
}
