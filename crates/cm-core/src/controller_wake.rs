//! Waking the PC from sleep with a controller. What wakes it is the device the controller talks through:
//! the Xbox wireless adapter, the Bluetooth radio, or the controller itself on a cable. Windows lets each
//! one only while "Allow this device to wake the computer" is on.

#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord)]
pub enum WakeKind {
    XboxAdapter,
    Bluetooth,
    Controller,
}

/// A device that can wake the PC, and whether it may.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct WakeDevice {
    /// The first hardware id: unlike the name, it isn't translated.
    pub id: String,
    pub name: String,
    pub kind: WakeKind,
    pub allowed: bool,
}

/// Xbox Wireless Adapter for Windows: the original, the slim one, and the newer revisions.
const XBOX_ADAPTERS: [&str; 4] = ["PID_02E6", "PID_02FE", "PID_02F9", "PID_091E"];
const SONY_PADS: [&str; 5] = ["PID_0CE6", "PID_0DF2", "PID_05C4", "PID_09CC", "PID_0BA0"];

/// What a device is to a player, from its setup class and hardware ids. None: a keyboard, a mouse, a
/// network card and so on, or a pad paired over Bluetooth, which the radio wakes the PC for.
pub fn classify(class: &str, ids: &[String]) -> Option<WakeKind> {
    let ids: Vec<String> = ids.iter().map(|id| id.to_uppercase()).collect();
    let id = ids.first()?;
    let (usb, hid) = (id.starts_with(r"USB\"), id.starts_with(r"HID\") && !id.starts_with(r"HID\{"));
    let class = class.to_uppercase();
    if class == "BLUETOOTH" && (usb || id.starts_with(r"PCI\")) {
        return Some(WakeKind::Bluetooth);
    }
    if !usb && !hid {
        return None;
    }
    let part = |p: &str| id.split(['\\', '&']).any(|x| x == p);
    if usb && part("VID_045E") && XBOX_ADAPTERS.iter().any(|p| part(p)) {
        return Some(WakeKind::XboxAdapter);
    }
    if matches!(class.as_str(), "XNACOMPOSITE" | "XBOXCOMPOSITE") {
        return Some(WakeKind::Controller);
    }
    let gamepad =
        ids.iter().any(|id| matches!(id.as_str(), "HID_DEVICE_SYSTEM_GAME" | "HID_DEVICE_UP:0001_U:0004" | "HID_DEVICE_UP:0001_U:0005"));
    let sony = part("VID_054C") && SONY_PADS.iter().any(|p| part(p)) && (hid || !id.contains("&MI_"));
    (gamepad || id.contains("&IG_") || sony || (hid && part("VID_2DC8") && part("PID_3106"))).then_some(WakeKind::Controller)
}

/// The adapter first, then Bluetooth, then controllers, each by name.
pub fn sort(devices: &mut [WakeDevice]) {
    devices.sort_by_cached_key(|d| (d.kind, d.name.to_lowercase()));
}
