//! Controller battery (1.7 ControllerBattery.cs, issue #70): turns what SDL reports for a pad into
//! a percentage, picks what the header shows and decides when to warn. No OS calls; the reading
//! itself is in cm-app (SDL3's `SDL_GetGamepadPowerInfo`).
//!
//! 1.7 merged three Windows sources (Windows.Gaming.Input, XInput and the Sony HID report) because
//! it had no common API. SDL already reads all of them, so only its answer is mapped here, plus
//! the level Windows' Bluetooth stack keeps (1.7.1 #225, issue #224), for pads SDL reads wrong.

/// One pad's battery.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct BatteryReading {
    pub id: String,
    pub name: String,
    pub percent: u8,
    pub charging: bool,
    /// The pad's USB/Bluetooth ids when the source knows them (0 otherwise), so the Bluetooth
    /// reading can stand in for SDL's reading of the same pad.
    pub vendor: u16,
    pub product: u16,
    /// Read from Windows' Bluetooth stack (what Settings › Bluetooth shows), not from SDL.
    pub bluetooth: bool,
}

/// Sony's USB vendor id: SDL reads the PlayStation pads' own report, which beats any other source.
pub const SONY_VENDOR: u16 = 0x054C;

/// The level Windows keeps for a Bluetooth device, 0..100; None when it is out of range.
pub fn from_bluetooth(level: u8) -> Option<u8> {
    (level <= 100).then_some(level)
}

/// SDL's readings with Windows' Bluetooth ones (1.7.1 `ControllerBattery.Combine`, issue #224): a
/// Bluetooth reading replaces SDL's reading of the same pad (same vendor and product id), which some
/// pads fill with a fixed value (an Amazon Luna pad read 10 % for days while Settings said 90 %),
/// and stands alone for a pad SDL gives no level for. SDL still wins for PlayStation pads.
pub fn combine(sdl: Vec<BatteryReading>, bluetooth: Vec<BatteryReading>) -> Vec<BatteryReading> {
    let same = |a: &BatteryReading, b: &BatteryReading| a.vendor != 0 && a.vendor == b.vendor && a.product == b.product;
    let bluetooth: Vec<BatteryReading> =
        bluetooth.into_iter().filter(|b| !(b.vendor == SONY_VENDOR && sdl.iter().any(|s| same(s, b)))).collect();
    let mut out: Vec<BatteryReading> = sdl.into_iter().filter(|s| !bluetooth.iter().any(|b| same(b, s))).collect();
    out.extend(bluetooth);
    out
}

/// SDL's `SDL_PowerState`, without the SDL types (so this stays testable anywhere).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Power {
    Unknown,
    OnBattery,
    NoBattery,
    Charging,
    Charged,
}

/// A pad's `(percent, charging)` from SDL's power state and percentage (-1 when SDL doesn't know it).
/// None for a wired pad, an unknown state, or a level SDL can't tell (nothing to show).
pub fn from_power(state: Power, percent: i32) -> Option<(u8, bool)> {
    let level = (percent >= 0).then(|| percent.min(100) as u8);
    match state {
        Power::OnBattery => level.map(|p| (p, false)),
        Power::Charging => level.map(|p| (p, true)),
        // full on the cable: SDL may not give a number, but it is full
        Power::Charged => Some((100, true)),
        Power::NoBattery | Power::Unknown => None,
    }
}

/// What to show for a pad, given how it is connected (`wired`: on a cable, or not known to be wireless).
/// SDL reports an Xbox pad on a cable as full and charged, though it has no battery to show (1.7 showed
/// nothing for them); a PlayStation pad on a cable does charge, and its level is shown.
pub fn reading_for(state: Power, percent: i32, wired: bool, playstation: bool) -> Option<(u8, bool)> {
    if wired && !playstation {
        return None;
    }
    from_power(state, percent)
}

/// What the header shows when several pads report: the emptiest one.
pub fn lowest(readings: &[BatteryReading]) -> Option<&BatteryReading> {
    readings.iter().min_by_key(|r| (r.percent, r.charging))
}

/// "65%".
pub fn format(r: &BatteryReading) -> String {
    format!("{}%", r.percent)
}

/// For the diagnostics report (English on purpose): "battery 80%", "battery 65%, charging".
pub fn describe(r: &BatteryReading) -> String {
    format!("battery {}{}", format(r), if r.charging { ", charging" } else { "" })
}

/// The battery icon step for a level: 0 (empty) to 7 (full), the seven icons of the font.
pub fn icon_step(percent: u8) -> u8 {
    match percent {
        0..=7 => 0,
        8..=21 => 1,
        22..=35 => 2,
        36..=49 => 3,
        50..=64 => 4,
        65..=79 => 5,
        80..=94 => 6,
        _ => 7,
    }
}

/// When to warn about a low battery, for one pad: once at 15 % or less, once more at 5 % or less,
/// and again only after the pad charged (or reads well above the threshold, new batteries).
#[derive(Debug, Default)]
pub struct LowBatteryAlarm {
    /// 0, LOW or CRITICAL
    warned: u8,
}

impl LowBatteryAlarm {
    pub const LOW: u8 = 15;
    pub const CRITICAL: u8 = 5;
    const RESET_ABOVE: u8 = 25;

    pub fn new() -> Self {
        Self::default()
    }

    /// The threshold just crossed (15 or 5) when a warning is due.
    pub fn update(&mut self, percent: u8, charging: bool) -> Option<u8> {
        if charging || percent > Self::RESET_ABOVE {
            self.warned = 0;
            return None;
        }
        if percent <= Self::CRITICAL && self.warned != Self::CRITICAL {
            self.warned = Self::CRITICAL;
            return Some(Self::CRITICAL);
        }
        if percent <= Self::LOW && self.warned == 0 {
            self.warned = Self::LOW;
            return Some(Self::LOW);
        }
        None
    }
}
