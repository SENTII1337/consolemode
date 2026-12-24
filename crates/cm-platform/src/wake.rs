//! Which devices may wake the PC. Reading needs no rights; allowing one does, so this program starts
//! itself elevated for that single change and Windows asks the user first.

use cm_core::controller_wake::{WakeDevice, classify, sort};
use cm_core::log;
use windows::Win32::Devices::Properties::{DEVPKEY_Device_Class, DEVPKEY_Device_HardwareIds};
use windows::Win32::Foundation::{ERROR_CANCELLED, WAIT_OBJECT_0};
use windows::Win32::System::Power::*;
use windows::Win32::System::Threading::{GetExitCodeProcess, WaitForSingleObject};
use windows::Win32::UI::Shell::{SEE_MASK_NOCLOSEPROCESS, SHELLEXECUTEINFOW, ShellExecuteExW};
use windows::Win32::UI::WindowsAndMessaging::SW_HIDE;
use windows::core::{PCWSTR, w};

use crate::devices;
use crate::session::Owned;
use crate::text::{from_wide, wide};

/// Followed by a hardware id: the elevated copy allows that device and ends.
pub const ARGUMENT: &str = "--allow-wake";
const GONE: i32 = 2;

/// First hardware id of every device in this wake state.
fn enumerate(filter: u32) -> Vec<String> {
    let mut ids = Vec::new();
    for index in 0..1024 {
        let mut buffer = [0u16; 2048];
        let mut size = size_of_val(&buffer) as u32;
        // SAFETY: the size is passed in bytes with the buffer.
        if !unsafe {
            DevicePowerEnumDevices(
                index,
                DEVICEPOWER_HARDWAREID | DEVICEPOWER_FILTER_DEVICES_PRESENT | filter,
                0,
                Some(buffer.as_mut_ptr().cast()),
                &mut size,
            )
        } {
            break;
        }
        ids.push(from_wide(&buffer));
    }
    ids
}

/// The devices a controller can wake this PC through.
pub fn read() -> Vec<WakeDevice> {
    // SAFETY: opens and closes this API's own device list.
    let (able, allowed) = unsafe {
        DevicePowerOpen(None);
        let lists = (enumerate(DEVICEPOWER_FILTER_WAKEPROGRAMMABLE), enumerate(DEVICEPOWER_FILTER_WAKEENABLED));
        DevicePowerClose();
        lists
    };
    let mut found: Vec<WakeDevice> = Vec::new();
    for device in devices::present() {
        let ids = device.texts(&DEVPKEY_Device_HardwareIds);
        let Some(id) = ids.first().filter(|id| able.contains(id) && !found.iter().any(|f| f.id == **id)) else { continue };
        let Some(kind) = classify(&device.text(&DEVPKEY_Device_Class).unwrap_or_default(), &ids) else { continue };
        found.push(WakeDevice { id: id.clone(), name: device.name().unwrap_or_else(|| id.clone()), kind, allowed: allowed.contains(id) });
    }
    sort(&mut found);
    found
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Outcome {
    Done,
    /// The user said no to Windows' question.
    Declined,
    /// The device isn't there any more.
    Gone,
    Failed,
}

/// Lets a device wake the PC. Blocks while Windows asks for permission; the change is read back.
pub fn allow(id: &str) -> Outcome {
    let Ok(program) = std::env::current_exe() else { return Outcome::Failed };
    if id.contains('"') {
        return Outcome::Failed;
    }
    let (program, arguments) = (wide(&program.to_string_lossy()), wide(&format!("{ARGUMENT} \"{id}\"")));
    let mut info = SHELLEXECUTEINFOW {
        cbSize: size_of::<SHELLEXECUTEINFOW>() as u32,
        fMask: SEE_MASK_NOCLOSEPROCESS,
        lpVerb: w!("runas"),
        lpFile: PCWSTR(program.as_ptr()),
        lpParameters: PCWSTR(arguments.as_ptr()),
        nShow: SW_HIDE.0,
        ..Default::default()
    };
    let mut code = 1;
    // SAFETY: a complete structure whose texts outlive the call; the process handle is owned.
    unsafe {
        if let Err(e) = ShellExecuteExW(&mut info) {
            return if e.code() == ERROR_CANCELLED.to_hresult() { Outcome::Declined } else { Outcome::Failed };
        }
        let process = Owned(info.hProcess);
        if WaitForSingleObject(process.0, 30_000) != WAIT_OBJECT_0 || GetExitCodeProcess(process.0, &mut code).is_err() {
            return Outcome::Failed;
        }
    }
    log!("Acordar pelo controle: código {code}");
    match code as i32 {
        0 if read().iter().any(|d| d.id == id && d.allowed) => Outcome::Done,
        GONE => Outcome::Gone,
        _ => Outcome::Failed,
    }
}

/// The elevated side. Only a device `read` lists can be changed, whatever the command line says.
pub fn allow_here(id: &str) -> i32 {
    if !read().iter().any(|d| d.id == id) {
        return GONE;
    }
    let id = wide(id);
    // SAFETY: a null-terminated id; this flag takes no data.
    unsafe {
        DevicePowerOpen(None);
        let result = DevicePowerSetDeviceState(PCWSTR(id.as_ptr()), DEVICEPOWER_SET_WAKEENABLED, None);
        DevicePowerClose();
        i32::from(result != 0)
    }
}
