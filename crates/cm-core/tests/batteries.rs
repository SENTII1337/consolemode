//! The batteries of the controllers, when to warn about them, and which devices wake the PC.

use cm_core::controller_battery::{BatteryReading, LowBatteryAlarm, Power, SONY_VENDOR, combine, lowest, reading_for};
use cm_core::controller_wake::{WakeDevice, WakeKind, classify, sort};

fn reading(name: &str, vendor: u16, percent: u8, bluetooth: bool) -> BatteryReading {
    BatteryReading { id: name.into(), name: name.into(), percent, vendor, product: 1, bluetooth, ..BatteryReading::default() }
}

#[test]
fn a_pad_without_a_battery_shows_none() {
    assert_eq!(reading_for(Power::Charged, 100, true, false), None, "an Xbox pad on its cable");
    assert_eq!(reading_for(Power::OnBattery, 40, true, false), None);
    assert_eq!(reading_for(Power::NoBattery, -1, false, false), None);
    assert_eq!(reading_for(Power::Unknown, 50, false, false), None);
    assert_eq!(reading_for(Power::OnBattery, -1, false, false), None);
}

#[test]
fn levels_come_through_as_they_are() {
    assert_eq!(reading_for(Power::OnBattery, 40, false, false), Some((40, false)));
    assert_eq!(reading_for(Power::Charging, 35, true, true), Some((35, true)), "a PlayStation pad does charge on its cable");
    assert_eq!(reading_for(Power::Charged, -1, true, true), Some((100, true)));
    assert_eq!(reading_for(Power::OnBattery, 250, false, false), Some((100, false)));
}

#[test]
fn windows_level_replaces_a_wrong_one_of_the_same_pad_only() {
    let luna = |percent, bluetooth| reading("Luna", 0x1949, percent, bluetooth);
    let other = reading("Other", 0x2DC8, 60, false);
    let both = combine(vec![luna(10, false), other.clone()], vec![luna(90, true)]);
    assert_eq!(both, [other, luna(90, true)]);
    assert_eq!(combine(vec![], vec![luna(90, true)]), [luna(90, true)]);

    let sony = |percent, bluetooth| reading("DualSense", SONY_VENDOR, percent, bluetooth);
    assert_eq!(combine(vec![sony(75, false)], vec![sony(10, true)]), [sony(75, false)]);
    let nameless = reading("Pad", 0, 40, false);
    assert_eq!(combine(vec![nameless.clone()], vec![reading("Pad", 0, 90, true)]).len(), 2);
    assert_eq!(lowest(&[sony(75, false), nameless.clone()]), Some(&nameless));
    assert_eq!(lowest(&[]), None);
}

#[test]
fn a_low_battery_is_announced_twice_at_most() {
    let warnings = |levels: &[(u8, bool)]| {
        let mut alarm = LowBatteryAlarm::default();
        levels.iter().filter_map(|(percent, charging)| alarm.update(*percent, *charging)).collect::<Vec<_>>()
    };
    assert_eq!(warnings(&[(40, false), (16, false), (15, false), (12, false), (6, false), (5, false), (3, false), (1, false)]), [15, 5]);
    assert_eq!(warnings(&[(4, false), (4, false)]), [5], "seen for the first time when nearly empty");
    assert_eq!(warnings(&[(15, false), (17, false), (14, false)]), [15], "a level that wavers is no news");
    assert_eq!(warnings(&[(15, false), (15, true), (14, false)]), [15, 15]);
    assert_eq!(warnings(&[(5, false), (100, false), (15, false)]), [5, 15], "new batteries");
}

#[test]
fn what_can_wake_the_pc_is_told_by_class_and_id() {
    use WakeKind::*;
    for (id, class, expected) in [
        (r"USB\VID_045E&PID_02FE", "XboxWirelessAdapter", Some(XboxAdapter)),
        (r"USB\VID_045E&PID_02E6", "Net", Some(XboxAdapter)),
        (r"USB\VID_8087&PID_0033", "Bluetooth", Some(Bluetooth)),
        (r"PCI\VEN_8086&DEV_51F1", "Bluetooth", Some(Bluetooth)),
        (r"BTHENUM\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002045E_PID&0B13", "Bluetooth", None),
        (r"HID\VID_045E&PID_0B12&IG_00", "HIDClass", Some(Controller)),
        (r"USB\VID_045E&PID_0B12", "XnaComposite", Some(Controller)),
        (r"HID\VID_054C&PID_0CE6&MI_03", "HIDClass", Some(Controller)),
        (r"USB\VID_054C&PID_0CE6", "USB", Some(Controller)),
        (r"HID\VID_2DC8&PID_3106", "HIDClass", Some(Controller)),
        (r"HID\VID_046D&PID_C547&MI_00", "Mouse", None),
        (r"HID\VID_045E&PID_07B2&MI_00", "Keyboard", None),
        (r"PCI\VEN_10EC&DEV_8168", "Net", None),
        (r"USB\VID_054C&PID_1234", "HIDClass", None),
        (r"USB\ROOT_HUB30", "USB", None),
        (r"HID\VID_046D&PID_C547&MI_02", "HIDClass", None),
        ("", "Bluetooth", None),
    ] {
        assert_eq!(classify(class, &[id.to_string()]), expected, "{id} {class}");
    }
    assert_eq!(classify("HIDClass", &[]), None);
    let generic = [r"HID\VID_0F0D&PID_00C1".to_string(), "HID_DEVICE_SYSTEM_GAME".to_string()];
    assert_eq!(classify("HIDClass", &generic), Some(Controller), "any brand that says it is a game controller");
}

#[test]
fn the_adapter_is_listed_first() {
    let device = |name: &str, kind| WakeDevice { id: name.into(), name: name.into(), kind, allowed: false };
    let mut devices = [
        device("Radio", WakeKind::Bluetooth),
        device("pad b", WakeKind::Controller),
        device("Pad A", WakeKind::Controller),
        device("Xbox", WakeKind::XboxAdapter),
    ];
    sort(&mut devices);
    assert_eq!(devices.map(|d| d.name), ["Xbox", "Radio", "Pad A", "pad b"]);
}
