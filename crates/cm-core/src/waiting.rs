//! Waiting for the screens while they change. Windows has usually finished by the time a request returns,
//! and sometimes needs seconds, above all with a TV that is waking up. So nothing waits a fixed time: the
//! screens are read at once, again whenever Windows announces a change, and else less and less often.

use std::time::Duration;

/// The operation was called off: the user went back, or another account took the screens.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Cancelled;

/// Time, the way a change of the screens sees it.
pub trait Time {
    /// Since some moment that stays the same.
    fn now(&self) -> Duration;
    /// Waits until Windows announces a change of the screens, at most this long.
    fn wait(&self, at_most: Duration) -> Result<(), Cancelled>;
}

/// Right after a request, and once nothing has happened for a while.
const SHORTEST: Duration = Duration::from_millis(15);
const LONGEST: Duration = Duration::from_millis(250);

/// One look after another, until the time for them is over.
pub struct Looks<'a> {
    time: &'a dyn Time,
    until: Duration,
    pause: Duration,
}

impl<'a> Looks<'a> {
    pub fn new(time: &'a dyn Time, limit: Duration) -> Self {
        Self { time, until: time.now() + limit, pause: SHORTEST }
    }

    /// Windows was just asked for something. It gets at least this long to do it, and is watched closely.
    pub fn asked(&mut self, at_least: Duration) {
        self.until = self.until.max(self.time.now() + at_least);
        self.pause = SHORTEST;
    }

    /// Waits for the next look. False: the last one was the last.
    pub fn again(&mut self) -> Result<bool, Cancelled> {
        let left = self.until.saturating_sub(self.time.now());
        if left.is_zero() {
            return Ok(false);
        }
        self.time.wait(self.pause.min(left))?;
        self.pause = (self.pause * 2).min(LONGEST);
        Ok(true)
    }
}

/// One request to Windows, repeated until its result shows. What Windows agreed to gets time. What it
/// refused, mostly because another change is still under way, is asked for again soon, and then less and
/// less often.
pub struct Requests<'a> {
    time: &'a dyn Time,
    patience: Duration,
    next: Duration,
    refused: u32,
    pub made: u32,
}

impl<'a> Requests<'a> {
    pub fn new(time: &'a dyn Time, patience: Duration) -> Self {
        Self { time, patience, next: time.now(), refused: 0, made: 0 }
    }

    pub fn due(&self) -> bool {
        self.time.now() >= self.next
    }

    /// Notes Windows' answer, 0 for yes, and returns how long to wait for the result.
    pub fn answered(&mut self, code: i32) -> Duration {
        let wait = if code == 0 { self.patience } else { Duration::from_millis(400 << self.refused.min(4)) };
        self.refused += u32::from(code != 0);
        self.made += 1;
        self.next = self.time.now() + wait;
        wait
    }
}
