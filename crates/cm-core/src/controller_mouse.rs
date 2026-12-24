//! The controller as a mouse : the left stick moves the
//! pointer, the right stick scrolls, A and B are the buttons.

/// Radial dead zone of the left stick (pointer); worn sticks rest a little off center.
pub const MOVE_DEAD_ZONE: f64 = 0.18;
/// The right stick (wheel) needs a clearer push, so aiming with the left one never scrolls by accident.
pub const SCROLL_DEAD_ZONE: f64 = 0.3;
/// Full tilt crosses about this many screen heights per second, so a 4K TV feels like a 1080p one.
pub const SCREENS_PER_SECOND: f64 = 1.1;
pub const MIN_NOTCHES_PER_SECOND: f64 = 3.;
pub const MAX_NOTCHES_PER_SECOND: f64 = 16.;

/// Radial dead zone, then a squared curve: small tilts aim precisely, full tilt travels.
/// Input and output in -1..1; the direction is kept.
pub fn curve(x: f64, y: f64, dead_zone: f64) -> (f64, f64) {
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
pub struct PointerMotion {
    rest_x: f64,
    rest_y: f64,
}

impl PointerMotion {
    pub fn new() -> Self {
        Self::default()
    }

    /// `x`, `y`: stick, -1..1, up positive (the screen's Y grows downward). `seconds`: time since the
    /// previous sample. `screen_height`: height of the screen in pixels.
    pub fn step(&mut self, x: f64, y: f64, seconds: f64, screen_height: i32) -> (i32, i32) {
        self.step_scaled(x, y, seconds, screen_height, 1.)
    }

    /// Like [`step`](Self::step), `speed` times as fast.
    pub fn step_scaled(&mut self, x: f64, y: f64, seconds: f64, screen_height: i32, speed: f64) -> (i32, i32) {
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

    pub fn reset(&mut self) {
        self.rest_x = 0.;
        self.rest_y = 0.;
    }
}

/// One right-stick axis to whole wheel notches (positive = up / right). Whole notches only, since some
/// programs ignore partial ones; the first notch goes out as soon as the stick leaves the dead zone.
#[derive(Default)]
pub struct WheelMotion {
    pending: f64,
    moving: bool,
}

impl WheelMotion {
    pub fn new() -> Self {
        Self::default()
    }

    pub fn step(&mut self, axis: f64, seconds: f64) -> i32 {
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

    pub fn reset(&mut self) {
        self.pending = 0.;
        self.moving = false;
    }
}

/// A pad button as a mouse button: down when pressed, up when released (so a click, a double
/// click and a drag all work as with a real mouse). A button already held when the mouse mode
/// starts (the A that closed the app) is ignored until it is let go.
pub struct MouseButton {
    waiting_release: bool,
    down: bool,
}

impl MouseButton {
    pub fn new() -> Self {
        Self { waiting_release: true, down: false }
    }

    /// One sample. `Some(true)`: press the button; `Some(false)`: release it.
    pub fn update(&mut self, held: bool) -> Option<bool> {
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
    pub fn reset(&mut self) -> bool {
        let was_down = self.down;
        self.down = false;
        self.waiting_release = true;
        was_down
    }
}

impl Default for MouseButton {
    fn default() -> Self {
        Self::new()
    }
}
