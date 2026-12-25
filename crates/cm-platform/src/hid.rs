//! What the controller library doesn't give: the battery level Windows keeps for Bluetooth pads, and the
//! centre button of pads that report it apart from their other buttons.
//!
//! Devices are looked at without asking for access, so nothing is taken away from a game or another
//! program. Only a collection that declares a centre button is opened, shared, and read by a thread that
//! sleeps until the pad reports something.

use std::collections::{BTreeMap, HashSet};
use std::sync::{Arc, Mutex};

use cm_core::controller_battery::{self, BatteryReading};
use cm_core::hid_usage::{self, Usage};
use cm_core::log;
use windows::Win32::Devices::HumanInterfaceDevice::*;
use windows::Win32::Foundation::{DEVPROPKEY, GENERIC_READ};
use windows::Win32::Storage::FileSystem::{
    CreateFileW, FILE_FLAGS_AND_ATTRIBUTES, FILE_SHARE_READ, FILE_SHARE_WRITE, OPEN_EXISTING, ReadFile,
};
use windows::core::{GUID, PCWSTR};

use crate::devices::{self, Device};
use crate::session::Owned;
use crate::text::wide;

/// The level Settings › Bluetooth shows: one byte, 0 to 100.
const BLUETOOTH_BATTERY: DEVPROPKEY = DEVPROPKEY { fmtid: GUID::from_u128(0x104ea319_6ee2_4701_bd47_8ddbf425bbe5), pid: 2 };

fn paths() -> Vec<String> {
    // SAFETY: no preconditions.
    devices::interfaces(&unsafe { HidD_GetHidGuid() })
}

fn open(path: &str, access: u32) -> Option<Owned> {
    let path = wide(path);
    // SAFETY: a null-terminated path; the handle is owned from here on.
    unsafe {
        CreateFileW(
            PCWSTR(path.as_ptr()),
            access,
            FILE_SHARE_READ | FILE_SHARE_WRITE,
            None,
            OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES(0),
            None,
        )
    }
    .ok()
    .map(Owned)
}

/// A collection's parsed report description.
struct Description(PHIDP_PREPARSED_DATA);

// SAFETY: a block of data that Windows only reads after creating it.
unsafe impl Send for Description {}

impl Description {
    fn of(device: &Owned) -> Option<Self> {
        let mut data = PHIDP_PREPARSED_DATA::default();
        // SAFETY: an open device and a valid out pointer; freed on drop.
        unsafe { HidD_GetPreparsedData(device.0, &mut data) }.then_some(Self(data))
    }

    /// The centre button it declares, if any.
    fn home(&self) -> Option<Usage> {
        hid_usage::HOME_USAGES.into_iter().find(|(page, id)| {
            // SAFETY: plain data; Windows fills at most `length` of them.
            unsafe {
                let mut caps: [HIDP_BUTTON_CAPS; 8] = std::mem::zeroed();
                let mut length = caps.len() as u16;
                HidP_GetSpecificButtonCaps(HidP_Input, Some(*page), Some(0), Some(*id), caps.as_mut_ptr(), &mut length, self.0)
                    == HIDP_STATUS_SUCCESS
                    && length > 0
            }
        })
    }

    /// The buttons down in a report; None when this kind of report has no buttons.
    fn pressed(&self, report: &mut [u8]) -> Option<Vec<Usage>> {
        let mut list = [USAGE_AND_PAGE::default(); 64];
        let mut count = list.len() as u32;
        // SAFETY: both buffers carry their lengths.
        let status = unsafe { HidP_GetUsagesEx(HidP_Input, Some(0), list.as_mut_ptr(), &mut count, self.0, report) };
        (status == HIDP_STATUS_SUCCESS).then(|| list[..count as usize].iter().map(|u| (u.UsagePage, u.Usage)).collect())
    }
}

impl Drop for Description {
    fn drop(&mut self) {
        // SAFETY: from HidD_GetPreparsedData.
        unsafe {
            let _ = HidD_FreePreparsedData(self.0);
        }
    }
}

struct Info {
    vendor: u16,
    product: u16,
    usage: Usage,
    report: usize,
    home: Option<Usage>,
}

fn query(path: &str) -> Option<Info> {
    let device = open(path, 0)?;
    let mut ids = HIDD_ATTRIBUTES { Size: size_of::<HIDD_ATTRIBUTES>() as u32, ..Default::default() };
    let mut caps = HIDP_CAPS::default();
    let description = Description::of(&device)?;
    // SAFETY: complete structures for an open device.
    let known = unsafe { HidD_GetAttributes(device.0, &mut ids) && HidP_GetCaps(description.0, &mut caps) == HIDP_STATUS_SUCCESS };
    known.then(|| Info {
        vendor: ids.VendorID,
        product: ids.ProductID,
        usage: (caps.UsagePage, caps.Usage),
        report: caps.InputReportByteLength as usize,
        home: description.home(),
    })
}

/// The battery of each controller paired over Bluetooth. Its level sits a few steps above the collection
/// the input comes from; pads on a cable or a dongle have none. Takes a moment: not for the UI thread.
pub fn bluetooth_batteries() -> Vec<BatteryReading> {
    let mut seen = HashSet::new();
    paths()
        .iter()
        .filter_map(|path| {
            let info = query(path).filter(|i| hid_usage::is_game_controller(i.usage.0, i.usage.1))?;
            let (device, level) = std::iter::successors(Device::from_interface(path), |d| d.parent())
                .take(6)
                .find_map(|d| Some((d, d.byte(&BLUETOOTH_BATTERY)?)))?;
            if !seen.insert(device) {
                return None;
            }
            Some(BatteryReading {
                id: format!("bt:{}", device.instance_id()?),
                name: device.name().unwrap_or_else(|| "Bluetooth".into()),
                percent: controller_battery::from_bluetooth(level)?,
                charging: false,
                vendor: info.vendor,
                product: info.product,
                bluetooth: true,
            })
        })
        .collect()
}

// ── the centre button ──────────────────────────────────────────────────────────────────────────

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum State {
    Ignored,
    Refused,
    Read { held: bool },
}

struct Collection {
    info: Info,
    state: State,
}

/// The separate centre buttons of the connected controllers.
#[derive(Clone, Default)]
pub struct HomeButtons(Arc<Mutex<BTreeMap<String, Collection>>>);

impl HomeButtons {
    fn with<T>(&self, work: impl FnOnce(&mut BTreeMap<String, Collection>) -> T) -> T {
        work(&mut self.0.lock().unwrap_or_else(|e| e.into_inner()))
    }

    /// Looks for controllers that came or went. Call it when Windows reports a change of devices.
    pub fn refresh(&self) {
        let paths = paths();
        // a reader ends on its own when its pad goes, and removes its entry
        self.with(|all| all.retain(|path, c| matches!(c.state, State::Read { .. }) || paths.contains(path)));
        let new: Vec<_> =
            paths.into_iter().filter(|p| self.with(|all| !all.contains_key(p))).filter_map(|p| query(&p).map(|i| (p, i))).collect();
        self.with(|all| all.extend(new.into_iter().map(|(path, info)| (path, Collection { info, state: State::Ignored }))));
        let wanted: Vec<(String, usize)> = self.with(|all| {
            // the button may sit in another collection of the same device
            let pads: HashSet<_> = all
                .values()
                .filter(|c| hid_usage::is_game_controller(c.info.usage.0, c.info.usage.1) && hid_usage::reads_home_from_hid(c.info.vendor))
                .map(|c| (c.info.vendor, c.info.product))
                .collect();
            all.iter()
                .filter(|(_, c)| c.state == State::Ignored && c.info.home.is_some() && pads.contains(&(c.info.vendor, c.info.product)))
                .map(|(p, c)| (p.clone(), c.info.report))
                .collect()
        });
        for (path, length) in wanted {
            let reader = open(&path, GENERIC_READ.0).filter(|_| length > 0).and_then(|d| Description::of(&d).map(|t| (d, t)));
            let state = if reader.is_some() { State::Read { held: false } } else { State::Refused };
            self.with(|all| {
                if let Some(c) = all.get_mut(&path) {
                    c.state = state;
                    log!(
                        "Controle: botão central pelo HID ({:04X}:{:04X}): {}",
                        c.info.vendor,
                        c.info.product,
                        if state == State::Refused { "o Windows não deixa ler" } else { "lendo" }
                    );
                }
            });
            if let Some((device, description)) = reader {
                let all = self.clone();
                let _ =
                    std::thread::Builder::new().name("home-button".into()).spawn(move || all.read(&path, &device, &description, length));
            }
        }
    }

    fn read(&self, path: &str, device: &Owned, description: &Description, length: usize) {
        let (mut report, mut count) = (vec![0u8; length], 0);
        // SAFETY: the buffer is one report long, and this thread owns both handles.
        while unsafe { ReadFile(device.0, Some(&mut report), Some(&mut count), None) }.is_ok() && count > 0 {
            if let Some(pressed) = description.pressed(&mut report[..count as usize]) {
                let held = hid_usage::holds_home(&pressed);
                self.with(|all| {
                    if let Some(c) = all.get_mut(path) {
                        c.state = State::Read { held };
                    }
                });
            }
        }
        self.with(|all| all.remove(path));
    }

    /// Tells for each separate centre button whether it is down.
    pub fn each(&self, mut tell: impl FnMut(bool)) {
        self.with(|all| {
            for collection in all.values() {
                if let State::Read { held } = collection.state {
                    tell(held);
                }
            }
        });
    }

    /// One line per collection of the pads concerned, for the report.
    pub fn describe(&self) -> Vec<String> {
        self.with(|all| {
            let mut lines: Vec<String> = all
                .values()
                .filter(|c| c.state != State::Ignored)
                .map(|c| {
                    let state = match c.state {
                        State::Refused => "not readable",
                        State::Read { held: true } => "read, held",
                        _ => "read",
                    };
                    format!(
                        "HID {:04X}:{:04X} {}: {state}",
                        c.info.vendor,
                        c.info.product,
                        c.info.home.map(hid_usage::describe).unwrap_or_default()
                    )
                })
                .collect();
            lines.sort();
            lines
        })
    }
}
