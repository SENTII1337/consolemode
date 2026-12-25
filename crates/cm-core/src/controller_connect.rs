//! When a controller connecting should bring Console Mode up. Times are on any monotonic clock (time since
//! the app started).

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
