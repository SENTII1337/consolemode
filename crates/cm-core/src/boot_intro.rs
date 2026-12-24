//! Rules for the app's opening: which style plays, for how long, and what the settings keep. The keys
//! are the ones 1.7 uses: `introAnimation`, `introSound`, `introStyle`.

use std::time::Duration;

/// Console Mode's own.
pub const CONSOLE: &str = "console";
/// In the mood of the Xbox 360's: ribbons spiralling into an orb that flashes, on a light background.
pub const X360: &str = "x360";
/// In the mood of the PS4's: waves of light and rising particles on a deep blue.
pub const PS4: &str = "ps4";

pub const STYLES: [&str; 3] = [CONSOLE, X360, PS4];
/// The surprises are drawn from these.
const INSPIRED: [&str; 2] = [X360, PS4];

/// The picker's last choice, "None (opens straight away)": no opening at all (saved as `introAnimation` off).
pub const NONE: &str = "none";

/// While no style was ever picked, now and then (this share of the openings) the app opens with one of
/// the console-inspired styles instead of its own, as a surprise. Picking any style, its own included, ends that.
pub const SURPRISE_SHARE: f64 = 0.125;

/// An unknown or missing style (a hand-edited config, a style removed later) is the app's own.
pub fn normalize(style: Option<&str>) -> &'static str {
    STYLES.iter().copied().find(|s| style.is_some_and(|x| x.eq_ignore_ascii_case(s))).unwrap_or(CONSOLE)
}

/// The style to show: the one picked in Sistema; with none picked, the app's own, or a console-inspired
/// one when the roll (0 to 1) falls in the surprise share, each as likely.
pub fn pick_for_opening(chosen: Option<&str>, roll: f64) -> &'static str {
    if chosen.is_some_and(|c| !c.trim().is_empty()) {
        return normalize(chosen);
    }
    if roll >= SURPRISE_SHARE {
        return CONSOLE;
    }
    INSPIRED[((roll / SURPRISE_SHARE * INSPIRED.len() as f64) as usize).min(INSPIRED.len() - 1)]
}

/// Shown at least this long, so a fast start doesn't cut it off.
pub fn minimum_shown(style: Option<&str>) -> Duration {
    Duration::from_millis(match normalize(style) {
        // the flash on the sound's last hit comes at 3.8 s
        X360 => 5200,
        PS4 => 3400,
        _ => 1600,
    })
}

/// Only when the window opens to be used: a start that keeps it hidden (--tray, --start) skips it.
pub fn should_show(enabled: bool, window_shown: bool) -> bool {
    enabled && window_shown
}

/// The sound has its own setting, and plays only with the opening itself.
pub fn should_play_sound(shown: bool, sound_enabled: bool) -> bool {
    shown && sound_enabled
}

/// The picker's value for a saved config: "none" when the opening is off, else the style in effect.
pub fn picker_value(animation: bool, style: Option<&str>) -> &'static str {
    if animation { normalize(style) } else { NONE }
}

/// What the config holds after the picker chose `value`: `(introAnimation, introStyle)`. "None" turns the
/// opening off and keeps the style that was there; any style turns it on and counts as a choice (no more surprises).
pub fn after_choice(value: &str, previous_style: Option<&str>) -> (bool, Option<String>) {
    if value == NONE { (false, Some(normalize(previous_style).to_string())) } else { (true, Some(normalize(Some(value)).to_string())) }
}
