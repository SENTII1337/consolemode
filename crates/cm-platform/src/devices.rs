//! Windows' device tree: what is plugged in or paired, and what each device says about itself.

use windows::Win32::Devices::DeviceAndDriverInstallation::*;
use windows::Win32::Devices::Properties::{
    DEVPKEY_Device_DeviceDesc, DEVPKEY_Device_FriendlyName, DEVPKEY_Device_InstanceId, DEVPROP_TYPE_BYTE, DEVPROP_TYPE_STRING,
    DEVPROP_TYPE_STRING_LIST, DEVPROPTYPE,
};
use windows::Win32::Foundation::DEVPROPKEY;
use windows::core::{GUID, PCWSTR};

use crate::text::{from_wide, wide};

/// One device. Only good while the device stays connected: a stale one simply answers nothing.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub(crate) struct Device(u32);

fn split(list: &[u16]) -> Vec<String> {
    list.split(|c| *c == 0).take_while(|s| !s.is_empty()).map(String::from_utf16_lossy).collect()
}

fn units(bytes: &[u8]) -> Vec<u16> {
    bytes.as_chunks().0.iter().map(|pair| u16::from_le_bytes(*pair)).collect()
}

/// Reads a list whose size Windows tells first. It may grow in between, so it is asked again.
fn list(size: impl Fn(&mut u32) -> CONFIGRET, read: impl Fn(&mut [u16]) -> CONFIGRET) -> Vec<String> {
    for _ in 0..3 {
        let mut length = 0;
        if size(&mut length) != CR_SUCCESS {
            break;
        }
        let mut buffer = vec![0u16; length as usize + 256];
        match read(&mut buffer) {
            CR_SUCCESS => return split(&buffer),
            CR_BUFFER_SMALL => {}
            _ => break,
        }
    }
    Vec::new()
}

/// Every device present now.
pub(crate) fn present() -> Vec<Device> {
    let flags = CM_GETIDLIST_FILTER_PRESENT;
    // SAFETY: valid out pointers; the buffer carries its own length.
    let ids = list(
        |n| unsafe { CM_Get_Device_ID_List_SizeW(n, PCWSTR::null(), flags) },
        |b| unsafe { CM_Get_Device_ID_ListW(PCWSTR::null(), b, flags) },
    );
    ids.iter().filter_map(|id| Device::from_instance(id)).collect()
}

/// Paths of the present devices that offer this interface.
pub(crate) fn interfaces(class: &GUID) -> Vec<String> {
    let flags = CM_GET_DEVICE_INTERFACE_LIST_PRESENT;
    // SAFETY: as above.
    list(
        |n| unsafe { CM_Get_Device_Interface_List_SizeW(n, class, PCWSTR::null(), flags) },
        |b| unsafe { CM_Get_Device_Interface_ListW(class, PCWSTR::null(), b, flags) },
    )
}

/// A property's type and bytes. `read` is called for the size, then for the value.
fn property(read: impl Fn(&mut DEVPROPTYPE, Option<*mut u8>, &mut u32) -> CONFIGRET) -> Option<(DEVPROPTYPE, Vec<u8>)> {
    let (mut kind, mut size) = (DEVPROPTYPE(0), 0);
    if read(&mut kind, None, &mut size) != CR_BUFFER_SMALL || size == 0 || size > 64 * 1024 {
        return None;
    }
    let mut bytes = vec![0u8; size as usize];
    if read(&mut kind, Some(bytes.as_mut_ptr()), &mut size) != CR_SUCCESS {
        return None;
    }
    bytes.truncate(size as usize);
    Some((kind, bytes))
}

impl Device {
    fn from_instance(id: &str) -> Option<Self> {
        let (id, mut node) = (wide(id), 0);
        // SAFETY: a null-terminated id and a valid out pointer.
        (unsafe { CM_Locate_DevNodeW(&mut node, PCWSTR(id.as_ptr()), CM_LOCATE_DEVNODE_NORMAL) } == CR_SUCCESS).then_some(Self(node))
    }

    /// The device behind an interface path.
    pub fn from_interface(path: &str) -> Option<Self> {
        let path = wide(path);
        // SAFETY: a null-terminated path; `property` passes a buffer with its size.
        let (kind, bytes) = property(|kind, buffer, size| unsafe {
            CM_Get_Device_Interface_PropertyW(PCWSTR(path.as_ptr()), &DEVPKEY_Device_InstanceId, kind, buffer, size, 0)
        })?;
        (kind == DEVPROP_TYPE_STRING).then(|| from_wide(&units(&bytes))).and_then(|id| Self::from_instance(&id))
    }

    pub fn parent(self) -> Option<Self> {
        let mut parent = 0;
        // SAFETY: a valid out pointer.
        (unsafe { CM_Get_Parent(&mut parent, self.0, 0) } == CR_SUCCESS).then_some(Self(parent))
    }

    fn read(self, key: &DEVPROPKEY, wanted: DEVPROPTYPE) -> Option<Vec<u8>> {
        // SAFETY: as in `from_interface`.
        property(|kind, buffer, size| unsafe { CM_Get_DevNode_PropertyW(self.0, key, kind, buffer, size, 0) })
            .filter(|(kind, _)| *kind == wanted)
            .map(|(_, bytes)| bytes)
    }

    pub fn text(self, key: &DEVPROPKEY) -> Option<String> {
        self.read(key, DEVPROP_TYPE_STRING).map(|b| from_wide(&units(&b))).filter(|s| !s.trim().is_empty())
    }

    pub fn texts(self, key: &DEVPROPKEY) -> Vec<String> {
        self.read(key, DEVPROP_TYPE_STRING_LIST).map(|b| split(&units(&b))).unwrap_or_default()
    }

    pub fn byte(self, key: &DEVPROPKEY) -> Option<u8> {
        self.read(key, DEVPROP_TYPE_BYTE)?.first().copied()
    }

    /// The name Windows shows for it, in the user's language.
    pub fn name(self) -> Option<String> {
        self.text(&DEVPKEY_Device_FriendlyName).or_else(|| self.text(&DEVPKEY_Device_DeviceDesc))
    }

    pub fn instance_id(self) -> Option<String> {
        self.text(&DEVPKEY_Device_InstanceId)
    }
}
