//! Console Mode's design system: colour, type, spacing, motion, focus, and the components made from
//! them. Nothing in here knows about screens or sessions.
//!
//! Sizes are in rems. The app derives the rem from the window's size, so one layout serves a laptop,
//! a 4K television and an ultrawide alike. GPUI's own spacing helpers (`p_2`, `gap_4`) move in steps
//! of 4 px at the base size, and that is the spacing scale used everywhere.

pub mod focus;
pub mod icon;
pub mod kit;
pub mod motion;
pub mod pad;
pub mod text_field;
pub mod theme;

pub use focus::{Direction, Nav};
pub use icon::Icon;
pub use kit::Ui;
pub use theme::{Accent, Base, Theme, Type};
