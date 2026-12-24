//! Motion: short, and only to show what changed. Nothing waits for an animation to end, and everything
//! here stands still when the user or Windows asks for less motion.

use std::time::Duration;

use gpui::{Animation, SpringConfig};

pub const PRESS: Duration = Duration::from_millis(100);
pub const FOCUS: Duration = Duration::from_millis(150);
pub const DIALOG: Duration = Duration::from_millis(220);
pub const PAGE: Duration = Duration::from_millis(240);
pub const SCROLL: Duration = Duration::from_millis(180);

/// Fast at first, then settling: the reaction to a press is immediate.
pub fn ease_out(t: f32) -> f32 {
    1. - (1. - t.clamp(0., 1.)).powi(3)
}

pub fn enter(duration: Duration) -> Animation {
    Animation::new(duration).with_easing(ease_out)
}

/// For switches and sliders. It settles in about 180 ms without overshooting, and turning a switch back
/// halfway continues from where the knob is.
pub const SPRING: SpringConfig = SpringConfig::new(1400., 75., 1.);
