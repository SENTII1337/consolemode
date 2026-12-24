//! Sound outputs through Core Audio: reading them, choosing the default for each role, volume, and
//! hearing about HDMI outputs that appear late. The rules are `cm_core::audio`.

use std::sync::mpsc::{Sender, channel};
use std::thread::JoinHandle;

use cm_core::audio::{AudioPort, Endpoint, Inventory, Roles, display_name};
use windows::Win32::Devices::FunctionDiscovery::{PKEY_Device_DeviceDesc, PKEY_DeviceInterface_FriendlyName};
use windows::Win32::Foundation::{ERROR_NOT_FOUND, PROPERTYKEY};
use windows::Win32::Media::Audio::Endpoints::IAudioEndpointVolume;
use windows::Win32::Media::Audio::*;
use windows::Win32::System::Com::StructuredStorage::{PropVariantClear, PropVariantToStringAlloc};
use windows::Win32::System::Com::{CLSCTX_ALL, CoCreateInstance, CoTaskMemFree, STGM_READ};
use windows::Win32::UI::Shell::PropertiesSystem::IPropertyStore;
use windows::core::{GUID, HRESULT, IUnknown, IUnknown_Vtbl, PCWSTR, PWSTR, Result, implement, interface};

use crate::com;
use crate::text::wide;

const ROLES: [ERole; 3] = [eConsole, eMultimedia, eCommunications];

/// Windows has no documented way to choose the default output. This is the interface its own sound
/// settings use, unchanged since Windows 7; only the last two methods are called.
#[interface("f8679f50-850a-41cf-9c72-430f290290c8")]
unsafe trait IPolicyConfig: IUnknown {
    unsafe fn reserved_mix_format(&self) -> HRESULT;
    unsafe fn reserved_device_format(&self) -> HRESULT;
    unsafe fn reserved_reset_format(&self) -> HRESULT;
    unsafe fn reserved_set_format(&self) -> HRESULT;
    unsafe fn reserved_period(&self) -> HRESULT;
    unsafe fn reserved_set_period(&self) -> HRESULT;
    unsafe fn reserved_share_mode(&self) -> HRESULT;
    unsafe fn reserved_set_share_mode(&self) -> HRESULT;
    unsafe fn reserved_property(&self) -> HRESULT;
    unsafe fn reserved_set_property(&self) -> HRESULT;
    unsafe fn set_default_endpoint(&self, device: PCWSTR, role: ERole) -> HRESULT;
    unsafe fn set_endpoint_visibility(&self, device: PCWSTR, visible: i32) -> HRESULT;
}

const POLICY_CONFIG_CLIENT: GUID = GUID::from_u128(0x870af99c_171d_4f9e_af0d_e63df40c2bc9);

fn enumerator() -> Result<IMMDeviceEnumerator> {
    // SAFETY: a documented in-process COM class; callers entered COM through `com::run`.
    unsafe { CoCreateInstance(&MMDeviceEnumerator, None, CLSCTX_ALL) }
}

fn policy() -> Result<IPolicyConfig> {
    // SAFETY: as above.
    unsafe { CoCreateInstance(&POLICY_CONFIG_CLIENT, None, CLSCTX_ALL) }
}

/// # Safety
/// `text` must come from the COM allocator; it is freed here.
unsafe fn take_string(text: PWSTR) -> String {
    // SAFETY: the caller guarantees a null-terminated string owned by us.
    unsafe {
        let value = text.to_string().unwrap_or_default();
        CoTaskMemFree(Some(text.0.cast()));
        value
    }
}

fn property(store: &IPropertyStore, key: &PROPERTYKEY) -> String {
    // SAFETY: the variant is cleared after its text was copied.
    unsafe {
        let Ok(mut value) = store.GetValue(key) else { return String::new() };
        let text = PropVariantToStringAlloc(&value).map(|t| take_string(t)).unwrap_or_default();
        let _ = PropVariantClear(&mut value);
        text
    }
}

fn endpoint(device: &IMMDevice, active: bool) -> Result<Endpoint> {
    // SAFETY: plain calls on a live device.
    unsafe {
        let store = device.OpenPropertyStore(STGM_READ)?;
        Ok(Endpoint {
            id: take_string(device.GetId()?),
            name: property(&store, &PKEY_Device_DeviceDesc),
            adapter: property(&store, &PKEY_DeviceInterface_FriendlyName),
            active,
        })
    }
}

fn default_id(devices: &IMMDeviceEnumerator, role: ERole) -> Result<Option<String>> {
    // SAFETY: plain calls on live interfaces.
    match unsafe { devices.GetDefaultAudioEndpoint(eRender, role) } {
        // SAFETY: Windows allocates the id for the caller.
        Ok(device) => Ok(Some(unsafe { take_string(device.GetId()?) })),
        // no output at all
        Err(e) if e.code() == ERROR_NOT_FOUND.to_hresult() => Ok(None),
        Err(e) => Err(e),
    }
}

fn read_roles(devices: &IMMDeviceEnumerator) -> Result<Roles> {
    let mut ids = [None, None, None];
    for (slot, role) in ids.iter_mut().zip(ROLES) {
        *slot = default_id(devices, role)?;
    }
    let [console, multimedia, communications] = ids;
    Ok(Roles { console, multimedia, communications })
}

fn read_inventory() -> Result<Inventory> {
    let devices = enumerator()?;
    let mut endpoints = Vec::new();
    // SAFETY: plain calls on live interfaces.
    unsafe {
        let states = DEVICE_STATE(DEVICE_STATE_ACTIVE.0 | DEVICE_STATE_DISABLED.0 | DEVICE_STATE_UNPLUGGED.0);
        let list = devices.EnumAudioEndpoints(eRender, states)?;
        for i in 0..list.GetCount()? {
            let device = list.Item(i)?;
            endpoints.push(endpoint(&device, device.GetState()? == DEVICE_STATE_ACTIVE)?);
        }
    }
    Ok(Inventory::new(read_roles(&devices)?, endpoints))
}

/// Windows' sound outputs.
#[derive(Clone, Copy, Default)]
pub struct WindowsAudio;

impl WindowsAudio {
    fn change(&self, endpoint: &str, action: impl Fn(&IPolicyConfig, PCWSTR) -> HRESULT) -> std::result::Result<(), String> {
        let id = wide(endpoint);
        com::run(|| action(&policy()?, PCWSTR(id.as_ptr())).ok()).map_err(|e| e.to_string())
    }
}

impl AudioPort for WindowsAudio {
    fn inventory(&self) -> Option<Inventory> {
        com::run(read_inventory).inspect_err(|e| cm_core::log!("Áudio: leitura falhou ({:08X})", e.code().0)).ok()
    }

    fn roles(&self) -> Option<Roles> {
        com::run(|| read_roles(&enumerator()?)).ok()
    }

    fn set_role(&self, role: usize, endpoint: &str) -> std::result::Result<(), String> {
        let role = *ROLES.get(role).ok_or("função de áudio desconhecida")?;
        // SAFETY: the interface and the string are alive during the call.
        self.change(endpoint, |policy, id| unsafe { policy.set_default_endpoint(id, role) })
    }

    fn enable(&self, endpoint: &str) -> std::result::Result<(), String> {
        // SAFETY: as above.
        self.change(endpoint, |policy, id| unsafe { policy.set_endpoint_visibility(id, 1) })
    }
}

// ── volume of the default output ───────────────────────────────────────────────────────────────

#[derive(Clone, Debug, Default, PartialEq)]
pub struct Volume {
    pub name: String,
    pub endpoint: String,
    /// None when the output has no volume of its own.
    pub percent: Option<u8>,
    pub muted: bool,
}

fn volume_of(device: &IMMDevice) -> Result<IAudioEndpointVolume> {
    // SAFETY: activation without parameters, as documented for this interface.
    unsafe { device.Activate(CLSCTX_ALL, None) }
}

/// None when there is no output, or Windows didn't answer.
pub fn read_volume() -> Option<Volume> {
    com::run(|| {
        // SAFETY: plain calls on live interfaces.
        unsafe {
            let device = enumerator()?.GetDefaultAudioEndpoint(eRender, eConsole)?;
            let output = endpoint(&device, true)?;
            let mut volume = Volume { name: display_name(&output.name, &output.adapter), endpoint: output.id, percent: None, muted: false };
            if let Ok(control) = volume_of(&device) {
                volume.percent = control.GetMasterVolumeLevelScalar().ok().map(|v| (v * 100.).round() as u8);
                volume.muted = control.GetMute().is_ok_and(|m| m.as_bool());
            }
            Ok(volume)
        }
    })
    .ok()
}

pub fn write_volume(endpoint: &str, percent: Option<u8>, muted: bool) -> std::result::Result<(), String> {
    let id = wide(endpoint);
    com::run(|| {
        // SAFETY: `id` is null-terminated and outlives the call; no event context is needed.
        unsafe {
            let control = volume_of(&enumerator()?.GetDevice(PCWSTR(id.as_ptr()))?)?;
            if let Some(percent) = percent {
                control.SetMasterVolumeLevelScalar(percent.min(100) as f32 / 100., std::ptr::null())?;
            }
            control.SetMute(muted, std::ptr::null())
        }
    })
    .map_err(|e| e.to_string())
}

// ── changes ────────────────────────────────────────────────────────────────────────────────────

#[implement(IMMNotificationClient)]
struct Listener {
    changed: Box<dyn Fn() + Send + Sync>,
}

impl IMMNotificationClient_Impl for Listener_Impl {
    fn OnDeviceStateChanged(&self, _: &PCWSTR, _: DEVICE_STATE) -> Result<()> {
        (self.changed)();
        Ok(())
    }
    fn OnDeviceAdded(&self, _: &PCWSTR) -> Result<()> {
        (self.changed)();
        Ok(())
    }
    fn OnDeviceRemoved(&self, _: &PCWSTR) -> Result<()> {
        (self.changed)();
        Ok(())
    }
    fn OnDefaultDeviceChanged(&self, flow: EDataFlow, _: ERole, _: &PCWSTR) -> Result<()> {
        if flow == eRender {
            (self.changed)();
        }
        Ok(())
    }
    fn OnPropertyValueChanged(&self, _: &PCWSTR, _: &PROPERTYKEY) -> Result<()> {
        Ok(())
    }
}

/// Keeps the notification registered until it is dropped. It has a thread of its own because it holds on to
/// COM for as long as it listens: on the caller's thread that would choose the mode for everything after it,
/// and the interface can't start on a thread that isn't single-threaded.
pub struct AudioEvents {
    stop: Option<Sender<()>>,
    thread: Option<JoinHandle<()>>,
}

impl AudioEvents {
    /// `changed` runs on a Windows thread and must return at once (send a message, set a flag).
    pub fn listen(changed: impl Fn() + Send + Sync + 'static) -> Option<Self> {
        let (stop, stopped) = channel::<()>();
        let thread = std::thread::Builder::new()
            .name("audio events".into())
            .spawn(move || {
                let listened = com::run(|| {
                    let devices = enumerator()?;
                    let client: IMMNotificationClient = Listener { changed: Box::new(changed) }.into();
                    // SAFETY: `client` stays alive until the same one is unregistered below.
                    unsafe { devices.RegisterEndpointNotificationCallback(&client) }?;
                    // Nothing is ever sent: this ends when the sender is dropped.
                    let _ = stopped.recv();
                    // SAFETY: as above.
                    unsafe { devices.UnregisterEndpointNotificationCallback(&client) }
                });
                if let Err(e) = listened {
                    cm_core::log!("Áudio: mudanças não acompanhadas ({:08X})", e.code().0);
                }
            })
            .ok()?;
        Some(Self { stop: Some(stop), thread: Some(thread) })
    }
}

impl Drop for AudioEvents {
    fn drop(&mut self) {
        drop(self.stop.take());
        if let Some(thread) = self.thread.take() {
            let _ = thread.join();
        }
    }
}
