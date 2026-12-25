//! The Windows side of `cm_core::borrowed`: variable refresh rate, power plans and quiet notifications.

use cm_core::borrowed::{PowerPlan, PowerPlans, TextSetting};
use cm_core::display::same;
use windows::Win32::Foundation::{ERROR_NO_MORE_ITEMS, ERROR_SUCCESS, HLOCAL, LocalFree};
use windows::Win32::System::Com::{CLSCTX_LOCAL_SERVER, CoCreateInstance, CoTaskMemFree};
use windows::Win32::System::Power::{ACCESS_SCHEME, PowerEnumerate, PowerGetActiveScheme, PowerReadFriendlyName, PowerSetActiveScheme};
use windows::core::{GUID, HRESULT, IUnknown, IUnknown_Vtbl, PCWSTR, PWSTR, interface};
use winreg::RegKey;
use winreg::enums::{HKEY_CURRENT_USER, KEY_READ, KEY_WRITE, REG_SZ, RegType};

use crate::com;
use crate::text::{from_wide, wide};

// ── variable refresh rate ──────────────────────────────────────────────────────────────────────

/// `DirectXUserGlobalSettings`, where Windows keeps "Variable refresh rate" among other switches.
pub struct VariableRefresh;

const DIRECTX: &str = r"Software\Microsoft\DirectX\UserGpuPreferences";
const GLOBAL: &str = "DirectXUserGlobalSettings";

fn text_value(key: &RegKey) -> Result<Option<String>, String> {
    match key.get_raw_value(GLOBAL) {
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(None),
        Err(e) => Err(e.to_string()),
        Ok(value) if value.vtype != REG_SZ as RegType => Err("tipo de preferências do DirectX desconhecido".into()),
        Ok(_) => key.get_value(GLOBAL).map(Some).map_err(|e| e.to_string()),
    }
}

impl TextSetting for VariableRefresh {
    fn read(&self) -> Result<Option<String>, String> {
        match RegKey::predef(HKEY_CURRENT_USER).open_subkey(DIRECTX) {
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(None),
            Err(e) => Err(e.to_string()),
            Ok(key) => text_value(&key),
        }
    }

    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        let (key, _) =
            RegKey::predef(HKEY_CURRENT_USER).create_subkey_with_flags(DIRECTX, KEY_READ | KEY_WRITE).map_err(|e| e.to_string())?;
        if text_value(&key)?.as_deref() != expected {
            return Err("as preferências do DirectX mudaram".into());
        }
        match next {
            Some(text) => key.set_value(GLOBAL, &text),
            None => key.delete_value(GLOBAL),
        }
        .map_err(|e| e.to_string())
    }
}

// ── power plans ────────────────────────────────────────────────────────────────────────────────

pub struct WindowsPowerPlans;

fn guid_text(id: &GUID) -> String {
    format!("{id:?}").to_lowercase()
}

fn active_plan() -> Option<GUID> {
    let mut id = std::ptr::null_mut();
    // SAFETY: on success Windows allocated one GUID, which is copied and freed.
    unsafe {
        if PowerGetActiveScheme(None, &mut id) != ERROR_SUCCESS || id.is_null() {
            return None;
        }
        let value = *id;
        let _ = LocalFree(Some(HLOCAL(id.cast())));
        Some(value)
    }
}

fn plan_ids() -> Vec<GUID> {
    let mut out = Vec::new();
    for index in 0..128 {
        let (mut id, mut size) = (GUID::zeroed(), size_of::<GUID>() as u32);
        // SAFETY: the buffer is one GUID and its size says so.
        let code = unsafe { PowerEnumerate(None, None, None, ACCESS_SCHEME, index, Some((&raw mut id).cast()), &mut size) };
        if code == ERROR_NO_MORE_ITEMS || code != ERROR_SUCCESS || size as usize != size_of::<GUID>() {
            break;
        }
        out.push(id);
    }
    out
}

fn plan_name(id: &GUID) -> String {
    let (mut name, mut size) = ([0u16; 512], 1024u32);
    // SAFETY: the size is the buffer's, in bytes.
    let code = unsafe { PowerReadFriendlyName(None, Some(id), None, None, Some(name.as_mut_ptr().cast()), &mut size) };
    let name = if code == ERROR_SUCCESS { from_wide(&name).trim().to_string() } else { String::new() };
    if name.is_empty() { guid_text(id) } else { name }
}

impl TextSetting for WindowsPowerPlans {
    fn read(&self) -> Result<Option<String>, String> {
        Ok(active_plan().map(|id| guid_text(&id)))
    }

    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        let next = next.ok_or("sem plano de energia")?;
        let id = plan_ids().into_iter().find(|id| same(&guid_text(id), next)).ok_or("plano de energia desconhecido")?;
        if active_plan().map(|id| guid_text(&id)).as_deref() != expected.map(str::to_lowercase).as_deref() {
            return Err("o plano de energia mudou".into());
        }
        // SAFETY: a GUID Windows itself just listed.
        let code = unsafe { PowerSetActiveScheme(None, Some(&id)) };
        if code == ERROR_SUCCESS { Ok(()) } else { Err(format!("plano de energia recusado (código {})", code.0)) }
    }
}

impl PowerPlans for WindowsPowerPlans {
    fn plans(&self) -> Vec<PowerPlan> {
        plan_ids().iter().map(|id| PowerPlan { id: guid_text(id), name: plan_name(id) }).collect()
    }
}

// ── quiet notifications ────────────────────────────────────────────────────────────────────────

/// The interface behind Windows' own "Do not disturb" switch. It isn't documented, so every answer is
/// checked and a Windows that doesn't have it simply reports that quiet notifications are unavailable.
#[interface("6BFF4732-81EC-4FFB-AE67-B6C1BC29631F")]
unsafe trait IQuietHoursSettings: IUnknown {
    unsafe fn get_user_selected_profile(&self, profile: *mut PWSTR) -> HRESULT;
    unsafe fn set_user_selected_profile(&self, profile: PCWSTR) -> HRESULT;
}

const QUIET_HOURS: GUID = GUID::from_u128(0xF53321FA_34F8_4B7F_B9A3_361877CB94CF);

pub struct QuietNotifications;

fn quiet_hours() -> windows::core::Result<IQuietHoursSettings> {
    // SAFETY: a COM class of the shell; `com::run` entered COM on this thread.
    unsafe { CoCreateInstance(&QUIET_HOURS, None, CLSCTX_LOCAL_SERVER) }
}

impl TextSetting for QuietNotifications {
    fn read(&self) -> Result<Option<String>, String> {
        com::run(|| {
            let mut profile = PWSTR::null();
            // SAFETY: on success the text belongs to us and is freed after being copied.
            unsafe {
                quiet_hours()?.get_user_selected_profile(&mut profile).ok()?;
                let text = profile.to_string().ok();
                CoTaskMemFree(Some(profile.0.cast()));
                Ok(text)
            }
        })
        .map_err(|e| format!("notificações ({:08X})", e.code().0))
    }

    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        if self.read()?.as_deref() != expected {
            return Err("o modo de notificações mudou".into());
        }
        let profile = wide(next.ok_or("sem perfil de notificações")?);
        // SAFETY: the text outlives the call.
        com::run(|| unsafe { quiet_hours()?.set_user_selected_profile(PCWSTR(profile.as_ptr())) }.ok())
            .map_err(|e| format!("notificações ({:08X})", e.code().0))
    }
}
