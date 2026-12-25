//! Screens as Windows reports them, the modes they run, and the identity they keep across reboots,
//! swapped cables and sleeping TVs. Pure rules: reading and changing screens is `cm_platform::displays`.

use serde::{Deserialize, Deserializer, Serialize};

/// Accepts any integer from a settings file; a negative one means "not set".
pub(crate) fn lenient_u32<'de, D: Deserializer<'de>>(d: D) -> Result<u32, D::Error> {
    Ok(i64::deserialize(d)?.clamp(0, u32::MAX as i64) as u32)
}

/// A refresh rate as the driver gives it: "59.94 Hz" is 60000/1001.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
pub struct Rate {
    pub numerator: u32,
    pub denominator: u32,
}

impl Rate {
    pub fn hertz(self) -> f64 {
        if self.denominator == 0 { 0. } else { self.numerator as f64 / self.denominator as f64 }
    }

    pub fn is_valid(self) -> bool {
        (1. ..=2000.).contains(&self.hertz())
    }

    /// Whether two valid rates are the same timing (the driver may scale the fraction).
    pub fn equivalent(self, other: Option<Rate>) -> bool {
        self.is_valid() && other.is_some_and(|o| o.is_valid() && (o.hertz() - self.hertz()).abs() < 0.005)
    }
}

/// A display mode saved or requested. 0 × 0 keeps the size and changes only the rate; rate 0 is "any".
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Mode {
    #[serde(deserialize_with = "lenient_u32")]
    pub width: u32,
    #[serde(deserialize_with = "lenient_u32")]
    pub height: u32,
    #[serde(deserialize_with = "lenient_u32")]
    pub frequency: u32,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub exact_rate: Option<Rate>,
}

impl Mode {
    pub fn is_valid(&self) -> bool {
        let rate_ok = self.exact_rate.is_none_or(|r| r.is_valid() && self.frequency > 0 && (self.frequency as f64 - r.hertz()).abs() < 1.);
        let sized = self.width > 0 && self.height > 0;
        rate_ok && (sized || (self.width == 0 && self.height == 0 && self.frequency > 0))
    }

    /// Stable text key: `3840x2160@120`, or with the exact timing `3840x2160@59~60000/1001`.
    pub fn key(&self) -> String {
        let rate = match self.exact_rate.filter(|r| r.is_valid()) {
            Some(r) => format!("{}~{}/{}", self.frequency, r.numerator, r.denominator),
            None => self.frequency.to_string(),
        };
        format!("{}x{}@{rate}", self.width, self.height)
    }

    /// The rate alone: "120", "59.94" (`decimal` is the language's separator).
    pub fn rate_text(&self, decimal: char) -> String {
        match self.exact_rate.filter(|r| r.is_valid()) {
            Some(r) => {
                let text = format!("{:.3}", r.hertz());
                text.trim_end_matches('0').trim_end_matches('.').replace('.', &decimal.to_string())
            }
            None => self.frequency.to_string(),
        }
    }

    /// "3840 × 2160 @ 120 Hz"; only the part that is set.
    pub fn label(&self, decimal: char) -> String {
        match (self.width > 0, self.frequency > 0) {
            (true, true) => format!("{} × {} @ {} Hz", self.width, self.height, self.rate_text(decimal)),
            (true, false) => format!("{} × {}", self.width, self.height),
            _ => format!("{} Hz", self.rate_text(decimal)),
        }
    }

    /// Whether `frequency` (and the timing Windows measured) is what this mode asks for. A driver may
    /// answer a video rate one below the one requested (60 becomes 59.94); that only counts once the
    /// driver has `accepted` the request, never as a reason to skip it.
    pub fn rate_matches(&self, frequency: u32, measured: Option<Rate>, accepted: bool) -> bool {
        match self.exact_rate {
            Some(exact) => exact.equivalent(measured),
            None => self.frequency == 0 || self.frequency == frequency || (accepted && self.frequency == frequency + 1),
        }
    }

    /// Whether a screen running `now` fits this request.
    pub fn fits(&self, now: &Mode, accepted: bool) -> bool {
        (self.width == 0 || self.width == now.width)
            && (self.height == 0 || self.height == now.height)
            && self.rate_matches(now.frequency, now.exact_rate, accepted)
    }
}

/// One screen in a saved or current desktop. Width 0 means the screen was off.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct LayoutEntry {
    /// GDI name (`\\.\DISPLAY1`). Windows hands these out again after changes, so it never identifies a screen.
    pub name: String,
    pub monitor_id: String,
    pub device_path: String,
    pub serial: String,
    pub bits_per_pixel: u32,
    pub width: u32,
    pub height: u32,
    pub frequency: u32,
    pub exact_rate: Option<Rate>,
    /// 0..=3 quarter turns; None when an older backup didn't record it.
    pub orientation: Option<u8>,
    pub position: Option<(i32, i32)>,
}

impl LayoutEntry {
    pub fn is_active(&self) -> bool {
        self.width > 0 && self.height > 0
    }

    pub fn mode(&self) -> Mode {
        Mode { width: self.width, height: self.height, frequency: self.frequency, exact_rate: self.exact_rate }
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
pub struct Rect {
    pub x: i32,
    pub y: i32,
    pub width: u32,
    pub height: u32,
}

impl Rect {
    pub fn right(&self) -> i64 {
        self.x as i64 + self.width as i64
    }
    pub fn bottom(&self) -> i64 {
        self.y as i64 + self.height as i64
    }
    pub fn intersects(&self, other: &Rect) -> bool {
        (self.x as i64) < other.right()
            && (other.x as i64) < self.right()
            && (self.y as i64) < other.bottom()
            && (other.y as i64) < self.bottom()
    }
    pub fn contains(&self, x: i32, y: i32) -> bool {
        x >= self.x && y >= self.y && (x as i64) < self.right() && (y as i64) < self.bottom()
    }
}

/// How a screen is plugged in, for the connection label and the first-launch suggestion.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Connection {
    #[default]
    Other,
    Internal,
    Hdmi,
    DisplayPort,
    Dvi,
    Vga,
    /// Miracast, USB or a remote/virtual display.
    Wireless,
    Virtual,
}

/// A screen Windows knows about: on, off, or only remembered from the settings.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Screen {
    pub name: String,
    pub device_path: String,
    /// `SAM1234`, from the EDID through the device path.
    pub hardware_id: String,
    /// `MONITOR\<hardware id>\<driver key>`; empty when the driver has no registry key.
    pub monitor_id: String,
    pub serial: String,
    pub friendly: String,
    /// "Display n" as the app numbers them: the ones that are on first.
    pub number: u32,
    pub active: bool,
    pub primary: bool,
    /// The mode and place on the desktop, only for a screen that is on.
    pub layout: Option<LayoutEntry>,
    /// The largest size it reports (its preferred one while it is off).
    pub max_size: (u32, u32),
    /// Physical size in centimeters, when the EDID has it.
    pub size_cm: Option<(u32, u32)>,
    /// TV input this PC is plugged into, only when the EDID proves it.
    pub hdmi_input: Option<u8>,
    pub connection: Connection,
    /// Only in the settings right now (a sleeping TV that dropped its HDMI signal).
    pub saved_only: bool,
}

impl Screen {
    /// A row for a saved screen Windows doesn't list at the moment. Never pass it to Windows.
    pub fn remembered(id: &str) -> Self {
        Self { monitor_id: id.to_string(), saved_only: true, ..Self::default() }
    }

    /// The id settings and recovery files use for this screen.
    pub fn stable_id(&self) -> String {
        if !self.monitor_id.trim().is_empty() {
            self.monitor_id.clone()
        } else if !self.hardware_id.trim().is_empty() {
            format!("{}#{}", self.hardware_id, self.serial)
        } else {
            self.name.clone()
        }
    }

    pub fn matches(&self, id_or_name: &str) -> bool {
        !id_or_name.trim().is_empty() && (same(&self.stable_id(), id_or_name) || same(&self.name, id_or_name))
    }

    /// On, with a mode Windows confirms.
    pub fn is_running(&self) -> bool {
        self.active && self.layout.as_ref().is_some_and(LayoutEntry::is_active)
    }

    pub fn mode(&self) -> Option<Mode> {
        self.layout.as_ref().filter(|l| l.is_active()).map(LayoutEntry::mode)
    }

    /// The screen's own name, else its brand and model id, else its GDI number.
    pub fn title(&self) -> String {
        if !self.friendly.trim().is_empty() {
            return self.friendly.trim().to_string();
        }
        if let Some(code) = self.hardware_id.get(..3) {
            return format!("{} ({})", vendor(code).unwrap_or(code), self.hardware_id);
        }
        if self.saved_only {
            // MONITOR\SAM71B5\{...}\0003 still says which model it was
            if let Some(hw) = self.monitor_id.split('\\').nth(1).filter(|h| h.len() >= 3 && h.is_char_boundary(3)) {
                return format!("{} ({hw})", vendor(&hw[..3]).unwrap_or(&hw[..3]));
            }
        }
        self.name.replace(r"\\.\", "")
    }

    /// Diagonal in inches, rounded.
    pub fn diagonal_inches(&self) -> Option<u32> {
        let (w, h) = self.size_cm.filter(|&(w, h)| w > 0 && h > 0)?;
        Some((((w * w + h * h) as f64).sqrt() / 2.54).round() as u32)
    }

    /// The key for this screen's cached mode list, when it can be told from every other one.
    pub fn mode_cache_key(&self) -> Option<String> {
        if self.saved_only {
            return None;
        }
        if !self.monitor_id.trim().is_empty() {
            return Some(self.monitor_id.clone());
        }
        if !self.device_path.trim().is_empty() {
            return Some(self.device_path.clone());
        }
        (!self.hardware_id.trim().is_empty() && !self.serial.trim().is_empty()).then(|| self.stable_id())
    }
}

/// Windows ids and device names compare without case.
pub fn same(a: &str, b: &str) -> bool {
    a.eq_ignore_ascii_case(b) || a.to_lowercase() == b.to_lowercase()
}

pub fn contains(list: &[String], id: &str) -> bool {
    list.iter().any(|x| same(x, id))
}

/// Whether an id is only a GDI number, which another screen may get tomorrow.
pub fn is_temporary_name(id: &str) -> bool {
    id.get(..11).is_some_and(|p| p.eq_ignore_ascii_case(r"\\.\DISPLAY"))
}

fn vendor(code: &str) -> Option<&'static str> {
    const VENDORS: [(&str, &str); 29] = [
        ("ACR", "Acer"),
        ("AOC", "AOC"),
        ("AUS", "ASUS"),
        ("BNQ", "BenQ"),
        ("DEL", "Dell"),
        ("ELG", "Elgato"),
        ("GSM", "LG"),
        ("GBT", "Gigabyte"),
        ("HIS", "Hisense"),
        ("HPN", "HP"),
        ("HSD", "HannStar"),
        ("HWP", "HP"),
        ("IVM", "iiyama"),
        ("LEN", "Lenovo"),
        ("LGD", "LG"),
        ("MEI", "Panasonic"),
        ("MSI", "MSI"),
        ("PHI", "Philips"),
        ("PHL", "Philips"),
        ("SAM", "Samsung"),
        ("SDC", "Samsung"),
        ("SHP", "Sharp"),
        ("SNY", "Sony"),
        ("TCL", "TCL"),
        ("TSB", "Toshiba"),
        ("VIZ", "Vizio"),
        ("VSC", "ViewSonic"),
        ("XMI", "Xiaomi"),
        ("BOE", "BOE"),
    ];
    VENDORS.iter().find(|(c, _)| c.eq_ignore_ascii_case(code)).map(|(_, n)| *n)
}

/// `\\?\DISPLAY#SAM71B5#5&...#{guid}` to (`SAM71B5`, `DISPLAY\SAM71B5\5&...`).
pub fn parse_device_path(path: &str) -> Option<(String, String)> {
    let path = path.strip_prefix(r"\\?\").unwrap_or(path);
    let mut parts = path.split('#');
    let (bus, hardware, instance) = (parts.next()?, parts.next()?, parts.next()?);
    if bus.is_empty() || hardware.is_empty() || instance.is_empty() {
        return None;
    }
    Some((hardware.to_string(), format!(r"{bus}\{hardware}\{instance}")))
}

pub fn monitor_id(hardware_id: &str, driver_key: Option<&str>) -> String {
    match driver_key.map(str::trim).filter(|k| !k.is_empty()) {
        Some(key) if !hardware_id.trim().is_empty() => format!(r"MONITOR\{hardware_id}\{key}"),
        _ => String::new(),
    }
}

/// What a screen's EDID says about it.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Edid {
    pub name: String,
    pub serial: String,
    pub preferred: (u32, u32),
    pub size_cm: Option<(u32, u32)>,
    pub hdmi_input: Option<u8>,
}

pub fn parse_edid(edid: &[u8]) -> Edid {
    let mut out = Edid::default();
    if edid.len() < 128 {
        return out;
    }
    let text = |offset: usize| -> String {
        edid[offset + 5..offset + 18]
            .iter()
            .take_while(|b| !matches!(b, 0x0A | 0x0D | 0))
            .map(|&b| b as char)
            .collect::<String>()
            .trim()
            .to_string()
    };
    for offset in (54..=108).step_by(18) {
        if edid[offset] != 0 || edid[offset + 1] != 0 {
            // a detailed timing; the first one is the preferred mode
            if out.preferred.0 == 0 {
                out.preferred = (
                    edid[offset + 2] as u32 | (edid[offset + 4] as u32 & 0xF0) << 4,
                    edid[offset + 5] as u32 | (edid[offset + 7] as u32 & 0xF0) << 4,
                );
            }
            continue;
        }
        match edid[offset + 3] {
            0xFC if out.name.is_empty() => out.name = text(offset),
            0xFF if out.serial.is_empty() => out.serial = text(offset),
            _ => {}
        }
    }
    out.size_cm = (edid[21] > 0 && edid[22] > 0).then(|| (edid[21] as u32, edid[22] as u32));
    out.hdmi_input = hdmi_input(edid);
    out
}

/// The TV input from the HDMI vendor block's physical address (OUI 00-0C-03, CTA extension). Only a
/// direct connection (a.0.0.0, inputs 1 to 4) counts: receivers, switches, bad checksums and
/// conflicting blocks must never become a guess.
pub fn hdmi_input(edid: &[u8]) -> Option<u8> {
    const HEADER: [u8; 8] = [0, 255, 255, 255, 255, 255, 255, 0];
    let checksum = |b: &[u8]| b.iter().fold(0u8, |s, x| s.wrapping_add(*x)) == 0;
    if edid.len() < 128 || edid[..8] != HEADER || !checksum(&edid[..128]) {
        return None;
    }
    let blocks = edid[126] as usize;
    if edid.len() < (blocks + 1) * 128 {
        return None;
    }
    let mut found = None;
    for block in 1..=blocks {
        let data = &edid[block * 128..(block + 1) * 128];
        if !checksum(data) {
            return None;
        }
        if data[0] != 2 || data[1] < 3 || data[2] == 0 {
            continue;
        }
        let end = data[2] as usize;
        if !(4..=127).contains(&end) {
            return None;
        }
        let mut offset = 4;
        while offset < end {
            let (tag, length) = (data[offset] >> 5, (data[offset] & 31) as usize);
            offset += 1;
            if offset + length > end {
                return None;
            }
            if tag == 3 && length >= 5 && data[offset..offset + 3] == [3, 12, 0] {
                let port = data[offset + 3] >> 4;
                if !(1..=4).contains(&port) || data[offset + 3] & 15 != 0 || data[offset + 4] != 0 {
                    return None;
                }
                if found.is_some_and(|f| f != port) {
                    return None;
                }
                found = Some(port);
            }
            offset += length;
        }
    }
    found
}

/// A connected screen and the graphics card outputs ("sources") Windows could show it with.
pub struct Wiring<T, S> {
    pub target: T,
    /// The source it is using now.
    pub active: Option<S>,
    /// The one it used last.
    pub preferred: Option<S>,
    pub candidates: Vec<S>,
}

/// Gives every connected target a source of its own: the one it is using, else the one it used last,
/// else the first free one. That keeps a screen's `\\.\DISPLAYn` stable while it is off.
pub fn assign_sources<T: Clone, S: Clone + PartialEq>(screens: &[&Wiring<T, S>]) -> Vec<(T, S)> {
    let mut out: Vec<(T, S)> = screens.iter().filter_map(|w| Some((w.target.clone(), w.active.clone()?))).collect();
    for wiring in screens.iter().filter(|w| w.active.is_none()) {
        let free = |s: &&S| !out.iter().any(|(_, used)| used == *s);
        let last = wiring.preferred.as_ref().filter(|p| wiring.candidates.contains(p)).filter(free);
        if let Some(source) = last.or_else(|| wiring.candidates.iter().find(free)).cloned() {
            out.push((wiring.target.clone(), source));
        }
    }
    out
}

// ── the saved desktop, `backup_monitores.cfg` ──────────────────────────────────────────────────

/// The desktop as Console Mode has always saved it, so either version can put the other's back.
pub fn format_layout(entries: &[LayoutEntry]) -> String {
    use std::fmt::Write;
    let mut s = String::new();
    for (i, e) in entries.iter().enumerate() {
        let _ = write!(s, "[Monitor{i}]\r\nName={}\r\nMonitorID={}\r\n", e.name, e.monitor_id);
        if !e.device_path.trim().is_empty() {
            let _ = write!(s, "DevicePath={}\r\n", e.device_path);
        }
        let _ = write!(
            s,
            "SerialNumber={}\r\nBitsPerPixel={}\r\nWidth={}\r\nHeight={}\r\nDisplayFlags=0\r\nDisplayFrequency={}\r\n",
            e.serial, e.bits_per_pixel, e.width, e.height, e.frequency
        );
        if let Some(r) = e.exact_rate.filter(|r| r.is_valid()) {
            let _ = write!(s, "RateNumerator={}\r\nRateDenominator={}\r\n", r.numerator, r.denominator);
        }
        let (x, y) = e.position.unwrap_or_default();
        let _ = write!(s, "DisplayOrientation={}\r\nPositionX={x}\r\nPositionY={y}\r\n", e.orientation.unwrap_or(0));
    }
    s
}

/// Reads a saved desktop. None when anything in it is ambiguous or incomplete, or no screen was on:
/// a damaged backup must never detach a screen.
pub fn parse_layout(text: &str) -> Option<Vec<LayoutEntry>> {
    let mut sections: Vec<(u32, Vec<(String, String)>)> = Vec::new();
    for line in text.lines().map(str::trim).filter(|l| !l.is_empty() && !l.starts_with([';', '#'])) {
        if line.starts_with('[') {
            let index = line.strip_suffix(']')?.get(8..).filter(|_| line.get(..8).is_some_and(|p| p.eq_ignore_ascii_case("[Monitor")))?;
            let index: u32 = index.parse().ok()?;
            if sections.iter().any(|(i, _)| *i == index) {
                return None;
            }
            sections.push((index, Vec::new()));
            continue;
        }
        let (key, value) = line.split_once('=')?;
        let (key, value) = (key.trim().to_lowercase(), value.trim().to_string());
        let fields = &mut sections.last_mut()?.1;
        if key.is_empty() || fields.iter().any(|(k, _)| *k == key) {
            return None;
        }
        fields.push((key, value));
    }
    let mut out: Vec<LayoutEntry> = Vec::new();
    for (_, fields) in &sections {
        let entry = layout_entry(fields)?;
        if out.iter().any(|e| same(&e.name, &entry.name)) {
            return None;
        }
        out.push(entry);
    }
    out.iter().any(LayoutEntry::is_active).then_some(out)
}

fn layout_entry(fields: &[(String, String)]) -> Option<LayoutEntry> {
    let text = |key: &str| fields.iter().find(|(k, _)| k == key).map(|(_, v)| v.as_str());
    // Some(None): not there; None: there but not a number
    let number = |key: &str| -> Option<Option<i64>> {
        match text(key) {
            None => Some(None),
            Some(v) => v.parse::<i32>().ok().map(|n| Some(n as i64)),
        }
    };
    let size = |key: &str| number(key)?.and_then(|n| u32::try_from(n).ok());
    let optional = |key: &str| -> Option<u32> { number(key)?.map_or(Some(0), |n| u32::try_from(n).ok()) };
    let name = text("name").filter(|n| !n.is_empty())?.to_string();
    let (width, height) = (size("width")?, size("height")?);
    if (width == 0) != (height == 0) {
        return None;
    }
    let frequency = if text("displayfrequency").is_some() { optional("displayfrequency")? } else { optional("frequency")? };
    let exact_rate = match (text("ratenumerator"), text("ratedenominator")) {
        (None, None) => None,
        (Some(n), Some(d)) => {
            let rate = Rate { numerator: n.parse().ok()?, denominator: d.parse().ok()? };
            if !rate.is_valid() || (frequency as f64 - rate.hertz()).abs() >= 1. || width == 0 {
                return None;
            }
            Some(rate)
        }
        _ => return None,
    };
    let position = match (number("positionx")?, number("positiony")?) {
        (Some(x), Some(y)) => Some((x as i32, y as i32)),
        (None, None) => None,
        _ => return None,
    };
    let orientation = match number("displayorientation")? {
        None => None,
        Some(o @ 0..=3) => Some(o as u8),
        Some(_) => return None,
    };
    Some(LayoutEntry {
        name,
        width,
        height,
        frequency,
        exact_rate,
        position,
        orientation,
        monitor_id: text("monitorid").unwrap_or_default().to_string(),
        device_path: text("devicepath").unwrap_or_default().to_string(),
        serial: text("serialnumber").unwrap_or_default().to_string(),
        bits_per_pixel: optional("bitsperpixel")?,
    })
}

// ── the mode picker ────────────────────────────────────────────────────────────────────────────

/// Where a mode in the picker comes from.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ModeSource {
    /// The driver offers it now.
    Offered,
    /// The driver offered it the last time the screen was on.
    Remembered,
    /// A guess from the screen's largest size, for a screen that is off.
    Estimated,
    /// Only in the settings.
    Saved,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct ModeOption {
    pub mode: Mode,
    pub source: ModeSource,
}

/// The driver's progressive timings (DXGI) refine the integer rates Windows lists (GDI). A size GDI
/// doesn't offer never appears, and every GDI rate keeps at least one choice.
pub fn merge_timings(gdi: &[Mode], precise: &[(u32, u32, Rate)]) -> Vec<Mode> {
    let mut sizes: Vec<(u32, u32)> = Vec::new();
    for m in gdi.iter().filter(|m| m.width > 0 && m.height > 0 && m.frequency > 0) {
        if !sizes.contains(&(m.width, m.height)) {
            sizes.push((m.width, m.height));
        }
    }
    let mut out = Vec::new();
    for (width, height) in sizes {
        let mut rates: Vec<u32> =
            gdi.iter().filter(|m| (m.width, m.height) == (width, height) && m.frequency > 0).map(|m| m.frequency).collect();
        rates.sort_unstable_by(|a, b| b.cmp(a));
        rates.dedup();
        let mut timings: Vec<Rate> = precise.iter().filter(|(w, h, r)| (*w, *h) == (width, height) && r.is_valid()).map(|t| t.2).collect();
        timings.sort_by(|a, b| b.hertz().total_cmp(&a.hertz()));
        let mut reported: Vec<Rate> = Vec::new();
        for rate in timings {
            if reported.iter().any(|r| r.equivalent(Some(rate))) {
                continue;
            }
            let hz = rate.hertz();
            let nominal = rates.iter().find(|&&r| r as f64 == hz.floor()).or_else(|| rates.iter().find(|&&r| (r as f64 - hz).abs() < 1.));
            let Some(&frequency) = nominal else { continue };
            reported.push(rate);
            out.push(Mode { width, height, frequency, exact_rate: Some(rate) });
        }
        for frequency in rates {
            let covered = reported.iter().any(|r| r.hertz() as u32 == frequency || (r.hertz() - frequency as f64).abs() < 0.5);
            if !covered {
                out.push(Mode { width, height, frequency, exact_rate: None });
            }
        }
    }
    sort_modes(&mut out);
    out
}

fn sort_modes(modes: &mut [Mode]) {
    let hz = |m: &Mode| m.exact_rate.map_or(m.frequency as f64, Rate::hertz);
    modes.sort_by(|a, b| (b.width, b.height).cmp(&(a.width, a.height)).then(hz(b).total_cmp(&hz(a))));
}

/// The driver's own mode for a request, or None when it doesn't offer it right now.
pub fn offered(live: &[Mode], requested: &Mode, current: (u32, u32)) -> Option<Mode> {
    if !requested.is_valid() {
        return None;
    }
    let width = if requested.width > 0 { requested.width } else { current.0 };
    let height = if requested.height > 0 { requested.height } else { current.1 };
    live.iter().find(|m| m.width == width && m.height == height && requested.rate_matches(m.frequency, m.exact_rate, false)).copied()
}

/// The picker for a screen: what the driver offers, or what is remembered and likely while it is off.
/// An explicit saved choice always stays in the list, so opening the picker never changes it.
pub fn mode_options(screen: &Screen, live: &[Mode], remembered: &[Mode], saved: Option<&Mode>) -> Vec<ModeOption> {
    let mut out: Vec<ModeOption> = if !live.is_empty() {
        live.iter().map(|&mode| ModeOption { mode, source: ModeSource::Offered }).collect()
    } else {
        let mut list: Vec<ModeOption> = remembered.iter().map(|&mode| ModeOption { mode, source: ModeSource::Remembered }).collect();
        if remembered.is_empty() || !screen.active {
            for mode in estimated_modes(screen.max_size) {
                if !list.iter().any(|o| o.mode == mode) {
                    list.push(ModeOption { mode, source: ModeSource::Estimated });
                }
            }
        }
        list.sort_by_key(|o| std::cmp::Reverse((o.mode.width, o.mode.height, o.mode.frequency)));
        list
    };
    if let Some(saved) = saved.filter(|m| m.is_valid())
        && !out.iter().any(|o| o.mode.key() == saved.key())
    {
        out.push(ModeOption { mode: *saved, source: ModeSource::Saved });
    }
    out
}

/// The mode for a size chosen on its own: with the refresh rate there is now, when the screen has it at that
/// size, or else the highest one it has. For a size that is only a guess it is one nearly every screen has.
pub fn mode_for_size(options: &[ModeOption], size: (u32, u32), now: Option<&Mode>) -> Option<ModeOption> {
    let is_known = |o: &ModeOption| matches!(o.source, ModeSource::Offered | ModeSource::Remembered);
    let same_size: Vec<&ModeOption> = options.iter().filter(|o| (o.mode.width, o.mode.height) == size).collect();
    let known = same_size.iter().any(|o| is_known(o));
    let usable = || same_size.iter().filter(|o| !known || is_known(o));
    usable()
        .find(|o| now.is_some_and(|n| (n.frequency, n.exact_rate) == (o.mode.frequency, o.mode.exact_rate)))
        .or_else(|| usable().find(|o| !known && o.mode.frequency == 60))
        .or_else(|| usable().max_by_key(|o| o.mode.frequency))
        .map(|o| **o)
}

fn estimated_modes(max: (u32, u32)) -> Vec<Mode> {
    let sizes: Vec<(u32, u32)> = match max {
        (0, _) | (_, 0) => vec![(3840, 2160), (2560, 1440), (1920, 1080)],
        (w, h) if w >= 3840 && h >= 2160 => vec![(w, h), (2560, 1440), (1920, 1080)],
        (w, h) if w >= 2560 && h >= 1440 => vec![(w, h), (1920, 1080)],
        size => vec![size],
    };
    let mut out = Vec::new();
    for (width, height) in sizes {
        for frequency in [24, 30, 50, 59, 60, 75, 100, 120, 144, 165, 240, 300] {
            if (width >= 3840 && frequency > 120) || (width >= 2560 && frequency > 165) {
                continue;
            }
            out.push(Mode { width, height, frequency, exact_rate: None });
        }
    }
    out
}

// ── choosing a destination ─────────────────────────────────────────────────────────────────────

/// Why a screen is suggested as the console screen; shown next to the suggestion.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum SuggestionReason {
    /// The only screen: Console Mode stays on it.
    OnlyScreen,
    /// Clearly larger than the others.
    Largest,
    /// Connected but off, like a TV that is used only for playing.
    Standby,
    /// Nothing tells the screens apart: the main one.
    Main,
}

/// A first guess for the console screen, from size and state alone. Never assumes a TV is there.
pub fn suggest_destination(screens: &[Screen]) -> Option<(&Screen, SuggestionReason)> {
    let usable: Vec<&Screen> = screens.iter().filter(|s| !s.saved_only && s.connection != Connection::Virtual).collect();
    let main = usable.iter().find(|s| s.primary).or(usable.first()).copied()?;
    if usable.len() == 1 {
        return Some((main, SuggestionReason::OnlyScreen));
    }
    let largest = usable.iter().filter_map(|s| Some((s.diagonal_inches()?, *s))).max_by_key(|(inches, _)| *inches);
    if let Some((inches, screen)) = largest {
        let next = usable.iter().filter(|s| s.stable_id() != screen.stable_id()).filter_map(|s| s.diagonal_inches()).max().unwrap_or(0);
        // a TV-sized screen, or one a good deal larger than the rest
        if inches >= 40 && inches > next || next > 0 && inches >= next + 8 {
            return Some((screen, SuggestionReason::Largest));
        }
    }
    if let Some(off) = usable.iter().find(|s| !s.active) {
        return Some((off, SuggestionReason::Standby));
    }
    Some((main, SuggestionReason::Main))
}
