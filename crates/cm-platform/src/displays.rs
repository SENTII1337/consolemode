//! Windows' display stack: reading the connected screens and changing them through the CCD API, GDI for
//! whole layouts, DXGI for exact refresh rates and DDC/CI for standby. The order and the checks between
//! changes are `cm_core::game_screen` and `cm_core::desktop`.

use std::collections::HashMap;
use std::mem::size_of;
use std::sync::Mutex;

use cm_core::display::{self, Connection, LayoutEntry, Mode, Rate, Rect, Screen, Wiring};
use cm_core::game_screen::{Displays, Hdr, ModeChange};
use cm_core::log;
use windows::Win32::Devices::Display::*;
use windows::Win32::Foundation::{ERROR_INSUFFICIENT_BUFFER, LPARAM, LUID, RECT};
use windows::Win32::Graphics::Dxgi::Common::{
    DXGI_FORMAT_R8G8B8A8_UNORM, DXGI_MODE_DESC, DXGI_MODE_SCANLINE_ORDER_PROGRESSIVE, DXGI_MODE_SCANLINE_ORDER_UNSPECIFIED,
};
use windows::Win32::Graphics::Dxgi::{CreateDXGIFactory1, DXGI_ENUM_MODES, IDXGIFactory1, IDXGIOutput};
use windows::Win32::Graphics::Gdi::*;
use windows::core::{BOOL, PCWSTR};
use winreg::RegKey;
use winreg::enums::HKEY_LOCAL_MACHINE;

use crate::text::{from_wide, wide};

/// Refused: it would leave the PC without a screen.
const LAST_SCREEN: i32 = -2;
const NOT_FOUND: i32 = -100;
const INVALID_INDEX: u32 = 0xFFFF_FFFF;

type Adapter = (i32, u32);
type Target = (Adapter, u32);

fn adapter(id: LUID) -> Adapter {
    (id.HighPart, id.LowPart)
}

/// The source each target had while it was on, so turning it on again keeps the same `\\.\DISPLAYn`.
static LAST_SOURCE: Mutex<Option<HashMap<Target, u32>>> = Mutex::new(None);

struct Config {
    paths: Vec<DISPLAYCONFIG_PATH_INFO>,
    modes: Vec<DISPLAYCONFIG_MODE_INFO>,
}

impl Config {
    fn query(flags: QUERY_DISPLAY_CONFIG_FLAGS) -> Option<Self> {
        for _ in 0..3 {
            let (mut paths_len, mut modes_len) = (0, 0);
            // SAFETY: both counts are valid out pointers.
            unsafe { GetDisplayConfigBufferSizes(flags, &mut paths_len, &mut modes_len) }.ok().ok()?;
            let mut paths = vec![DISPLAYCONFIG_PATH_INFO::default(); paths_len as usize];
            let mut modes = vec![DISPLAYCONFIG_MODE_INFO::default(); modes_len as usize];
            // SAFETY: the buffers hold exactly the counts passed with them.
            let status = unsafe { QueryDisplayConfig(flags, &mut paths_len, paths.as_mut_ptr(), &mut modes_len, modes.as_mut_ptr(), None) };
            // the setup changed between the two calls
            if status == ERROR_INSUFFICIENT_BUFFER {
                continue;
            }
            status.ok().ok()?;
            paths.truncate(paths_len as usize);
            modes.truncate(modes_len as usize);
            return Some(Self { paths, modes });
        }
        None
    }

    fn apply(&self, flags: SET_DISPLAY_CONFIG_FLAGS) -> i32 {
        // SAFETY: the slices outlive the call; Windows only reads them.
        unsafe { SetDisplayConfig(Some(&self.paths), Some(&self.modes), SDC_USE_SUPPLIED_DISPLAY_CONFIG | flags) }
    }

    fn source_mode(&self, index: u32) -> Option<DISPLAYCONFIG_SOURCE_MODE> {
        let mode = self.modes.get(index as usize).filter(|m| m.infoType == DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)?;
        // SAFETY: infoType says the union holds a source mode.
        Some(unsafe { mode.Anonymous.sourceMode })
    }

    /// The index of the only path that shows this GDI source. A mirrored one has several.
    fn single_path(&self, name: &str) -> Option<usize> {
        let mut found = self
            .paths
            .iter()
            .enumerate()
            .filter(|(_, p)| source_name(p.sourceInfo.adapterId, p.sourceInfo.id).is_some_and(|n| display::same(&n, name)))
            .map(|(i, _)| i);
        found.next().filter(|_| found.next().is_none())
    }

    /// Moves screens by name; `place` gives the new position of a source, or None to leave it.
    fn reposition(&mut self, place: impl Fn(&str, (i32, i32)) -> Option<(i32, i32)>) -> i32 {
        let mut changed = false;
        for mode in self.modes.iter_mut().filter(|m| m.infoType == DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE) {
            let Some(name) = source_name(mode.adapterId, mode.id) else { continue };
            // SAFETY: infoType says the union holds a source mode.
            let position = unsafe { &mut mode.Anonymous.sourceMode.position };
            let now = (position.x, position.y);
            if let Some(target) = place(&name, now).filter(|t| *t != now) {
                (position.x, position.y) = target;
                changed = true;
            }
        }
        if changed { self.apply(SDC_APPLY | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES) } else { 0 }
    }
}

fn header(kind: DISPLAYCONFIG_DEVICE_INFO_TYPE, size: usize, adapter: LUID, id: u32) -> DISPLAYCONFIG_DEVICE_INFO_HEADER {
    DISPLAYCONFIG_DEVICE_INFO_HEADER { r#type: kind, size: size as u32, adapterId: adapter, id }
}

fn source_name(adapter: LUID, id: u32) -> Option<String> {
    let mut name = DISPLAYCONFIG_SOURCE_DEVICE_NAME {
        header: header(DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME, size_of::<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(), adapter, id),
        ..Default::default()
    };
    // SAFETY: the header describes the struct it starts.
    (unsafe { DisplayConfigGetDeviceInfo(&mut name.header) } == 0).then(|| from_wide(&name.viewGdiDeviceName)).filter(|n| !n.is_empty())
}

/// (friendly name, device path, connection) of a target.
fn target_name(adapter: LUID, id: u32) -> (String, String, Connection) {
    let mut name = DISPLAYCONFIG_TARGET_DEVICE_NAME {
        header: header(DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME, size_of::<DISPLAYCONFIG_TARGET_DEVICE_NAME>(), adapter, id),
        ..Default::default()
    };
    // SAFETY: the header describes the struct it starts.
    if unsafe { DisplayConfigGetDeviceInfo(&mut name.header) } != 0 {
        return Default::default();
    }
    (from_wide(&name.monitorFriendlyDeviceName), from_wide(&name.monitorDevicePath), connection(name.outputTechnology))
}

fn connection(technology: DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY) -> Connection {
    match technology {
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HDMI => Connection::Hdmi,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EXTERNAL => Connection::DisplayPort,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL
        | DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED
        | DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED
        | DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS => Connection::Internal,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DVI => Connection::Dvi,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HD15 => Connection::Vga,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST | DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_WIRED => Connection::Wireless,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL => Connection::Virtual,
        _ => Connection::Other,
    }
}

struct Connected {
    adapter: LUID,
    source: u32,
    target: u32,
    gdi: String,
    active: bool,
    position: (i32, i32),
    friendly: String,
    device_path: String,
    connection: Connection,
    rate: Option<Rate>,
}

/// A connected screen while the paths of a query are gone through: its adapter as Windows wants it back,
/// the path it is shown by, and what Windows could show it with.
struct Found {
    adapter: LUID,
    path: Option<usize>,
    wiring: Wiring<Target, (Adapter, u32)>,
}

fn connected() -> Vec<Connected> {
    let Some(config) = Config::query(QDC_ALL_PATHS) else { return Vec::new() };
    let mut found: Vec<Found> = Vec::new();
    for (i, path) in config.paths.iter().enumerate().filter(|(_, p)| p.targetInfo.targetAvailable.as_bool()) {
        let target = (adapter(path.targetInfo.adapterId), path.targetInfo.id);
        let at = found.iter().position(|f| f.wiring.target == target).unwrap_or_else(|| {
            let wiring = Wiring { target, active: None, preferred: None, candidates: Vec::new() };
            found.push(Found { adapter: path.targetInfo.adapterId, path: None, wiring });
            found.len() - 1
        });
        let Found { path: shown_by, wiring, .. } = &mut found[at];
        // a source belongs to an adapter, so sources of two graphics cards never collide
        let source = (target.0, path.sourceInfo.id);
        if !wiring.candidates.contains(&source) {
            wiring.candidates.push(source);
        }
        if path.flags & DISPLAYCONFIG_PATH_ACTIVE != 0 && shown_by.is_none() {
            (*shown_by, wiring.active) = (Some(i), Some(source));
        }
    }
    let assigned = {
        let mut last = LAST_SOURCE.lock().unwrap_or_else(|e| e.into_inner());
        let last = last.get_or_insert_default();
        for wiring in found.iter_mut().map(|f| &mut f.wiring) {
            match wiring.active {
                Some((_, source)) => drop(last.insert(wiring.target, source)),
                None => wiring.preferred = last.get(&wiring.target).map(|source| (wiring.target.0, *source)),
            }
        }
        display::assign_sources(&found.iter().map(|f| &f.wiring).collect::<Vec<_>>())
    };
    found
        .iter()
        .filter_map(|Found { adapter: id, path, wiring }| {
            let key = wiring.target;
            let source = assigned.iter().find(|(k, _)| *k == key)?.1.1;
            let gdi = source_name(*id, source)?;
            let path = path.map(|i| &config.paths[i]);
            // SAFETY: without virtual-mode awareness these unions hold plain mode indexes.
            let source_mode = path.and_then(|p| config.source_mode(unsafe { p.sourceInfo.Anonymous.modeInfoIdx }));
            let (friendly, device_path, connection) = target_name(*id, key.1);
            Some(Connected {
                adapter: *id,
                source,
                target: key.1,
                gdi,
                active: path.is_some(),
                position: source_mode.map_or((0, 0), |m| (m.position.x, m.position.y)),
                friendly,
                device_path,
                connection,
                rate: path.and_then(|p| signal_rate(p, &config.modes)),
            })
        })
        .collect()
}

/// The refresh rate the signal really has; the path's own number is only what was asked for.
fn signal_rate(path: &DISPLAYCONFIG_PATH_INFO, modes: &[DISPLAYCONFIG_MODE_INFO]) -> Option<Rate> {
    let mut timing = path.targetInfo.refreshRate;
    // SAFETY: as above, the union holds a plain mode index.
    let index = unsafe { path.targetInfo.Anonymous.modeInfoIdx };
    if let Some(mode) = modes.get(index as usize).filter(|m| m.infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET) {
        // SAFETY: infoType says the union holds a target mode.
        let signal = unsafe { mode.Anonymous.targetMode.targetVideoSignalInfo.vSyncFreq };
        if signal.Numerator > 0 && signal.Denominator > 0 {
            timing = signal;
        }
    }
    Some(Rate { numerator: timing.Numerator, denominator: timing.Denominator }).filter(|r| r.is_valid())
}

fn registry(instance: &str) -> (Option<String>, Vec<u8>) {
    if instance.trim().is_empty() {
        return (None, Vec::new());
    }
    let Ok(key) = RegKey::predef(HKEY_LOCAL_MACHINE).open_subkey(format!(r"SYSTEM\CurrentControlSet\Enum\{instance}")) else {
        return (None, Vec::new());
    };
    let edid = key.open_subkey("Device Parameters").and_then(|p| p.get_raw_value("EDID")).map(|v| v.bytes.to_vec()).unwrap_or_default();
    (key.get_value("Driver").ok(), edid)
}

fn devmode() -> DEVMODEW {
    DEVMODEW { dmSize: size_of::<DEVMODEW>() as u16, ..Default::default() }
}

fn current_settings(name: &str) -> Option<DEVMODEW> {
    let (name, mut mode) = (wide(name), devmode());
    // SAFETY: `name` is null-terminated and `mode` announces its size.
    unsafe { EnumDisplaySettingsW(PCWSTR(name.as_ptr()), ENUM_CURRENT_SETTINGS, &mut mode) }.as_bool().then_some(mode)
}

fn gdi_modes(name: &str) -> Vec<Mode> {
    let (name, mut mode) = (wide(name), devmode());
    let mut out: Vec<Mode> = Vec::new();
    for i in 0.. {
        // SAFETY: as in `current_settings`; the call fails past the last mode.
        if !unsafe { EnumDisplaySettingsW(PCWSTR(name.as_ptr()), ENUM_DISPLAY_SETTINGS_MODE(i), &mut mode) }.as_bool() {
            break;
        }
        let found = Mode { width: mode.dmPelsWidth, height: mode.dmPelsHeight, frequency: mode.dmDisplayFrequency, exact_rate: None };
        if !out.contains(&found) {
            out.push(found);
        }
    }
    out
}

/// The driver's progressive desktop timings, with exact rates.
fn dxgi_timings(name: &str) -> windows::core::Result<Vec<(u32, u32, Rate)>> {
    // SAFETY: plain COM calls; every interface releases itself when dropped.
    unsafe {
        let factory: IDXGIFactory1 = CreateDXGIFactory1()?;
        for a in 0..64 {
            let Ok(adapter) = factory.EnumAdapters1(a) else { break };
            for o in 0..64 {
                let Ok(output) = adapter.EnumOutputs(o) else { break };
                let Ok(desc) = output.GetDesc() else { continue };
                if desc.AttachedToDesktop.as_bool() && display::same(&from_wide(&desc.DeviceName), name) {
                    return output_timings(&output);
                }
            }
        }
    }
    Ok(Vec::new())
}

/// # Safety
/// `output` must be a live DXGI output.
unsafe fn output_timings(output: &IDXGIOutput) -> windows::core::Result<Vec<(u32, u32, Rate)>> {
    let mut count = 0;
    let mut modes = Vec::new();
    // SAFETY: the first call only counts; the second writes at most `count` entries into a buffer that size.
    unsafe {
        output.GetDisplayModeList(DXGI_FORMAT_R8G8B8A8_UNORM, DXGI_ENUM_MODES(0), &mut count, None)?;
        if count == 0 || count > 16_384 {
            return Ok(Vec::new());
        }
        modes.resize(count as usize, DXGI_MODE_DESC::default());
        output.GetDisplayModeList(DXGI_FORMAT_R8G8B8A8_UNORM, DXGI_ENUM_MODES(0), &mut count, Some(modes.as_mut_ptr()))?;
    }
    modes.truncate(count as usize);
    Ok(modes
        .iter()
        .filter(|m| [DXGI_MODE_SCANLINE_ORDER_UNSPECIFIED, DXGI_MODE_SCANLINE_ORDER_PROGRESSIVE].contains(&m.ScanlineOrdering))
        .map(|m| (m.Width, m.Height, Rate { numerator: m.RefreshRate.Numerator, denominator: m.RefreshRate.Denominator }))
        .collect())
}

/// The modes a connected screen offers right now, with exact rates where the driver gives them.
pub fn supported_modes(name: &str) -> Vec<Mode> {
    let precise = dxgi_timings(name).unwrap_or_else(|e| {
        log!("Telas: frequências DXGI indisponíveis ({:08X})", e.code().0);
        Vec::new()
    });
    display::merge_timings(&gdi_modes(name), &precise)
}

/// (handle, bounds, is primary) of the monitor with this GDI name.
fn monitor(name: &str) -> Option<(HMONITOR, Rect, bool)> {
    struct Search<'a> {
        name: &'a str,
        found: Option<(HMONITOR, Rect, bool)>,
    }
    unsafe extern "system" fn visit(handle: HMONITOR, _: HDC, _: *mut RECT, data: LPARAM) -> BOOL {
        let mut info = MONITORINFOEXW::default();
        info.monitorInfo.cbSize = size_of::<MONITORINFOEXW>() as u32;
        // SAFETY: `data` is the Search below, alive during the enumeration; `info` announces its size.
        unsafe {
            let search = &mut *(data.0 as *mut Search);
            if GetMonitorInfoW(handle, &mut info as *mut _ as *mut MONITORINFO).as_bool()
                && display::same(&from_wide(&info.szDevice), search.name)
            {
                let r = info.monitorInfo.rcMonitor;
                let bounds =
                    Rect { x: r.left, y: r.top, width: (r.right - r.left).max(0) as u32, height: (r.bottom - r.top).max(0) as u32 };
                search.found = Some((handle, bounds, info.monitorInfo.dwFlags & 1 != 0));
                return BOOL(0);
            }
        }
        BOOL(1)
    }
    let mut search = Search { name, found: None };
    // SAFETY: the callback only runs during this call.
    let _ = unsafe { EnumDisplayMonitors(None, None, Some(visit), LPARAM(&mut search as *mut Search as isize)) };
    search.found
}

/// The real display stack.
#[derive(Clone, Copy, Default)]
pub struct WindowsDisplays;

impl Displays for WindowsDisplays {
    fn screens(&self) -> Vec<Screen> {
        let mut screens: Vec<Screen> = connected()
            .into_iter()
            .map(|m| {
                let (hardware_id, instance) = display::parse_device_path(&m.device_path).unwrap_or_default();
                let (driver, edid) = registry(&instance);
                let edid = display::parse_edid(&edid);
                let monitor_id = display::monitor_id(&hardware_id, driver.as_deref());
                let layout = m.active.then(|| current_settings(&m.gdi)).flatten().map(|d| LayoutEntry {
                    name: m.gdi.clone(),
                    monitor_id: monitor_id.clone(),
                    device_path: m.device_path.clone(),
                    serial: edid.serial.clone(),
                    bits_per_pixel: d.dmBitsPerPel,
                    width: d.dmPelsWidth,
                    height: d.dmPelsHeight,
                    frequency: d.dmDisplayFrequency,
                    exact_rate: m.rate.filter(|r| (r.hertz() - d.dmDisplayFrequency as f64).abs() < 1.),
                    // SAFETY: display devices use this member of the union.
                    orientation: Some(unsafe { d.Anonymous1.Anonymous2.dmDisplayOrientation.0 } as u8),
                    position: Some(m.position),
                });
                Screen {
                    primary: m.active && monitor(&m.gdi).is_some_and(|(_, _, primary)| primary),
                    friendly: if m.friendly.trim().is_empty() { edid.name } else { m.friendly },
                    name: m.gdi,
                    device_path: m.device_path,
                    hardware_id,
                    monitor_id,
                    serial: edid.serial,
                    number: 0,
                    active: m.active,
                    layout,
                    max_size: edid.preferred,
                    size_cm: edid.size_cm,
                    hdmi_input: edid.hdmi_input,
                    connection: m.connection,
                    saved_only: false,
                }
            })
            .collect();
        screens.sort_by_key(|s| !s.active);
        for (i, screen) in screens.iter_mut().enumerate() {
            screen.number = i as u32 + 1;
        }
        screens
    }

    fn bounds(&self, name: &str) -> Option<Rect> {
        monitor(name).map(|(_, bounds, _)| bounds)
    }

    fn enable(&self, names: &[String]) -> i32 {
        let wanted: Vec<Connected> = connected().into_iter().filter(|m| !m.active && display::contains(names, &m.gdi)).collect();
        if wanted.is_empty() {
            return 0;
        }
        let Some(mut config) = Config::query(QDC_ALL_PATHS) else { return -1 };
        let mut selected: Vec<_> = config.paths.iter().filter(|p| p.flags & DISPLAYCONFIG_PATH_ACTIVE != 0).copied().collect();
        let before = selected.len();
        for m in &wanted {
            let path = config.paths.iter().find(|p| {
                p.targetInfo.targetAvailable.as_bool()
                    && p.targetInfo.id == m.target
                    && p.sourceInfo.id == m.source
                    && p.targetInfo.adapterId == m.adapter
            });
            let Some(mut path) = path.copied() else {
                log!("Telas: caminho para {} não encontrado", m.gdi);
                continue;
            };
            path.flags |= DISPLAYCONFIG_PATH_ACTIVE;
            path.sourceInfo.Anonymous.modeInfoIdx = INVALID_INDEX;
            path.targetInfo.Anonymous.modeInfoIdx = INVALID_INDEX;
            selected.push(path);
        }
        if selected.len() == before {
            return NOT_FOUND;
        }
        config.paths = selected;
        let code = config.apply(SDC_APPLY | SDC_ALLOW_CHANGES | SDC_SAVE_TO_DATABASE);
        log!("Telas: ativar {} => {code}", wanted.iter().map(|m| m.gdi.as_str()).collect::<Vec<_>>().join("+"));
        code
    }

    fn disable(&self, names: &[String]) -> i32 {
        let Some(mut config) = Config::query(QDC_ONLY_ACTIVE_PATHS) else { return -1 };
        let (mut remaining, mut changed) = (0, false);
        for path in &mut config.paths {
            if source_name(path.sourceInfo.adapterId, path.sourceInfo.id).is_some_and(|n| display::contains(names, &n)) {
                (path.flags, changed) = (0, true);
            } else {
                remaining += 1;
            }
        }
        if !changed {
            return 0;
        }
        if remaining == 0 {
            log!("Telas: desativar {} deixaria o PC sem tela; ignorado", names.join("+"));
            return LAST_SCREEN;
        }
        let code = config.apply(SDC_APPLY | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES);
        log!("Telas: desativar {} => {code}", names.join("+"));
        code
    }

    fn detach(&self, name: &str) -> i32 {
        self.disable(&[name.to_string()])
    }

    fn extend_all(&self) -> i32 {
        // SAFETY: a topology request takes no arrays.
        unsafe { SetDisplayConfig(None, None, SDC_APPLY | SDC_TOPOLOGY_EXTEND) }
    }

    fn set_primary(&self, name: &str) -> i32 {
        let Some(mut config) = Config::query(QDC_ONLY_ACTIVE_PATHS) else { return -1 };
        let origin = config
            .modes
            .iter()
            .filter(|m| m.infoType == DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
            .find(|m| source_name(m.adapterId, m.id).is_some_and(|n| display::same(&n, name)))
            // SAFETY: infoType says the union holds a source mode.
            .map(|m| unsafe { m.Anonymous.sourceMode.position });
        let Some(origin) = origin else { return NOT_FOUND };
        // the main screen is the one at 0,0: the whole desktop moves so it is this one
        config.reposition(|_, (x, y)| Some((x - origin.x, y - origin.y)))
    }

    fn set_positions(&self, positions: &[(String, (i32, i32))]) -> i32 {
        let Some(mut config) = Config::query(QDC_ONLY_ACTIVE_PATHS) else { return -1 };
        config.reposition(|name, _| positions.iter().find(|(n, _)| display::same(n, name)).map(|(_, p)| *p))
    }

    fn change_mode(&self, name: &str, mode: &Mode, change: ModeChange, device_path: Option<&str>) -> i32 {
        let code = if mode.exact_rate.is_some() { exact_mode(name, device_path, mode, change) } else { plain_mode(name, mode, change) };
        if code != 0 {
            log!("Telas: modo {} em {name}, teste={}, código {code}", mode.key(), change == ModeChange::Test);
        }
        code
    }

    fn load_layout(&self, entries: &[(String, LayoutEntry)]) -> i32 {
        let mut queued = false;
        for (name, entry) in entries.iter().filter(|(_, e)| e.is_active()) {
            queued |= queue_layout(name, entry) == 0;
        }
        if !queued {
            return 0;
        }
        // SAFETY: no device and no mode means "apply what was queued".
        let code = unsafe { ChangeDisplaySettingsExW(None, None, None, CDS_TYPE(0), None) }.0;
        log!("Telas: layout restaurado => {code}");
        code
    }

    fn set_power(&self, name: &str, on: bool) -> bool {
        let Some((handle, ..)) = monitor(name) else { return false };
        let mut count = 0;
        // SAFETY: the count sizes the buffer; every handle received is destroyed below.
        unsafe {
            if GetNumberOfPhysicalMonitorsFromHMONITOR(handle, &mut count).is_err() || count == 0 {
                return false;
            }
            let mut physical = vec![PHYSICAL_MONITOR::default(); count as usize];
            if GetPhysicalMonitorsFromHMONITOR(handle, &mut physical).is_err() {
                return false;
            }
            // every one is told, also after one that refuses
            let refused = physical.iter().filter(|p| SetVCPFeature(p.hPhysicalMonitor, 0xD6, if on { 1 } else { 4 }) == 0).count();
            let _ = DestroyPhysicalMonitors(&physical);
            let ok = refused == 0;
            if !ok {
                log!("Telas: DDC/CI {} {name} falhou", if on { "ligar" } else { "desligar" });
            }
            ok
        }
    }

    fn hdr(&self, name: &str, device_path: &str) -> Hdr {
        hdr_target(name, device_path).map_or(Hdr::Unknown, |target| match color_flags_2(target) {
            Some(flags) => Hdr::from_color_flags_2(flags),
            None => color_flags(target).map_or(Hdr::Unknown, Hdr::from_color_flags),
        })
    }

    fn set_hdr(&self, name: &str, device_path: &str, on: bool) -> i32 {
        let Some(target) = hdr_target(name, device_path) else { return -1 };
        // the older request would also change automatic color management where Windows has both
        let kind = if color_flags_2(target).is_some() { SET_HDR_STATE } else { DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE };
        // both requests are a header and one flag
        let mut state = DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE {
            header: header(kind, size_of::<DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>(), target.0, target.1),
            ..Default::default()
        };
        state.Anonymous.value = on as u32;
        // SAFETY: the header describes the struct it starts.
        unsafe { DisplayConfigSetDeviceInfo(&state.header) }
    }
}

// ── HDR ────────────────────────────────────────────────────────────────────────────────────────

/// Windows 11 24H2 tells HDR and automatic color management apart. From wingdi.h; not in the bindings yet.
const GET_ADVANCED_COLOR_INFO_2: DISPLAYCONFIG_DEVICE_INFO_TYPE = DISPLAYCONFIG_DEVICE_INFO_TYPE(15);
const SET_HDR_STATE: DISPLAYCONFIG_DEVICE_INFO_TYPE = DISPLAYCONFIG_DEVICE_INFO_TYPE(16);

/// `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2`.
#[repr(C)]
#[derive(Default)]
struct AdvancedColorInfo2 {
    header: DISPLAYCONFIG_DEVICE_INFO_HEADER,
    flags: u32,
    color_encoding: u32,
    bits_per_channel: u32,
    active_mode: u32,
}

/// None: this Windows doesn't know the request.
fn color_flags_2((adapter, id): (LUID, u32)) -> Option<u32> {
    let mut info = AdvancedColorInfo2 {
        header: header(GET_ADVANCED_COLOR_INFO_2, size_of::<AdvancedColorInfo2>(), adapter, id),
        ..Default::default()
    };
    // SAFETY: the header describes the struct it starts.
    (unsafe { DisplayConfigGetDeviceInfo(&mut info.header) } == 0).then_some(info.flags)
}

fn color_flags((adapter, id): (LUID, u32)) -> Option<u32> {
    let size = size_of::<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>();
    let mut info = DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO {
        header: header(DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO, size, adapter, id),
        ..Default::default()
    };
    // SAFETY: the header describes the struct it starts; its flags are plain bits.
    unsafe { (DisplayConfigGetDeviceInfo(&mut info.header) == 0).then_some(info.Anonymous.value) }
}

/// The screen now behind a GDI name, only while it is still the expected device.
fn hdr_target(name: &str, device_path: &str) -> Option<(LUID, u32)> {
    let config = Config::query(QDC_ONLY_ACTIVE_PATHS)?;
    let path =
        config.paths.iter().find(|p| source_name(p.sourceInfo.adapterId, p.sourceInfo.id).is_some_and(|n| display::same(&n, name)))?;
    let (adapter, id) = (path.targetInfo.adapterId, path.targetInfo.id);
    (device_path.is_empty() || display::same(&target_name(adapter, id).1, device_path)).then_some((adapter, id))
}

fn plain_mode(name: &str, mode: &Mode, change: ModeChange) -> i32 {
    let Some(mut dm) = current_settings(name) else { return -1 };
    let size = (if mode.width > 0 { mode.width } else { dm.dmPelsWidth }, if mode.height > 0 { mode.height } else { dm.dmPelsHeight });
    // an estimate, a remembered mode or a profile is never proof that the driver has it now
    if change == ModeChange::Test
        && !gdi_modes(name).iter().any(|m| (m.width, m.height) == size && (mode.frequency == 0 || m.frequency == mode.frequency))
    {
        return -1;
    }
    dm.dmFields = DEVMODE_FIELD_FLAGS(0);
    set_size(&mut dm, mode.width, mode.height, mode.frequency);
    if dm.dmFields.0 == 0 {
        return -1;
    }
    let flags = match change {
        ModeChange::Test => CDS_TEST,
        ModeChange::Persistent => CDS_UPDATEREGISTRY,
        ModeChange::Temporary => CDS_TYPE(0),
    };
    change_settings(name, &dm, flags)
}

fn set_size(dm: &mut DEVMODEW, width: u32, height: u32, frequency: u32) {
    if width > 0 && height > 0 {
        (dm.dmPelsWidth, dm.dmPelsHeight) = (width, height);
        dm.dmFields |= DM_PELSWIDTH | DM_PELSHEIGHT;
    }
    if frequency > 0 {
        dm.dmDisplayFrequency = frequency;
        dm.dmFields |= DM_DISPLAYFREQUENCY;
    }
}

fn change_settings(name: &str, dm: &DEVMODEW, flags: CDS_TYPE) -> i32 {
    let name = wide(name);
    // SAFETY: `name` is null-terminated and `dm` announces its size.
    unsafe { ChangeDisplaySettingsExW(PCWSTR(name.as_ptr()), Some(dm), None, flags, None) }.0
}

fn queue_layout(name: &str, entry: &LayoutEntry) -> i32 {
    let Some(mut dm) = current_settings(name) else {
        log!("Telas: {name} sem modo atual; posição e modo não aplicados");
        return -1;
    };
    dm.dmFields = DEVMODE_FIELD_FLAGS(0);
    set_size(&mut dm, entry.width, entry.height, entry.frequency);
    if entry.bits_per_pixel > 0 {
        dm.dmBitsPerPel = entry.bits_per_pixel;
        dm.dmFields |= DM_BITSPERPEL;
    }
    if let Some((x, y)) = entry.position {
        dm.Anonymous1.Anonymous2.dmPosition = windows::Win32::Foundation::POINTL { x, y };
        dm.dmFields |= DM_POSITION;
    }
    // SAFETY: display devices use this member of the union.
    let turned = entry.orientation.filter(|o| *o as u32 != unsafe { dm.Anonymous1.Anonymous2.dmDisplayOrientation.0 });
    if let Some(orientation) = turned {
        dm.Anonymous1.Anonymous2.dmDisplayOrientation = DEVMODE_DISPLAY_ORIENTATION(orientation as u32);
        dm.dmFields |= DM_DISPLAYORIENTATION;
    }
    let code = change_settings(name, &dm, CDS_UPDATEREGISTRY | CDS_NORESET);
    if code != 0 {
        log!("Telas: modo {} em {name} => {code}", entry.mode().key());
    }
    code
}

/// 59.94 and 60 Hz are the same number to GDI, so an exact rate goes through the CCD API: only a rate
/// the driver lists right now, every other screen untouched, and no permission to pick something else.
fn exact_mode(name: &str, device_path: Option<&str>, mode: &Mode, change: ModeChange) -> i32 {
    let Some(device_path) = device_path.filter(|p| !p.trim().is_empty()) else { return -1 };
    let available = supported_modes(name);
    let Some(mut config) = Config::query(QDC_ONLY_ACTIVE_PATHS) else { return -1 };
    let Some(index) = config.single_path(name) else { return -1 };
    let target = config.paths[index].targetInfo;
    // SAFETY: the union holds a plain mode index.
    let source = unsafe { config.paths[index].sourceInfo.Anonymous.modeInfoIdx };
    let Some(current) = config.source_mode(source) else { return -1 };
    if !target.targetAvailable.as_bool() || !display::same(&target_name(target.adapterId, target.id).1, device_path) {
        return -1;
    }
    let Some((offered, rate)) = display::offered(&available, mode, (current.width, current.height)).and_then(|m| Some((m, m.exact_rate?)))
    else {
        return -1;
    };
    // the union holds a source mode, checked by `source_mode` above
    (config.modes[source as usize].Anonymous.sourceMode.width, config.modes[source as usize].Anonymous.sourceMode.height) =
        (offered.width, offered.height);
    let target = &mut config.paths[index].targetInfo;
    target.Anonymous.modeInfoIdx = INVALID_INDEX;
    target.refreshRate = DISPLAYCONFIG_RATIONAL { Numerator: rate.numerator, Denominator: rate.denominator };
    target.scanLineOrdering = DISPLAYCONFIG_SCANLINE_ORDERING_PROGRESSIVE;
    let valid = config.apply(SDC_VALIDATE);
    if change == ModeChange::Test || valid != 0 {
        return valid;
    }
    config.apply(if change == ModeChange::Persistent { SDC_APPLY | SDC_SAVE_TO_DATABASE } else { SDC_APPLY })
}
