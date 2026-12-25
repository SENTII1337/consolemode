//! Processor, graphics and memory readings for the counter over a game. Only what is shown is measured.

use std::collections::HashMap;

use cm_core::rtss_overlay::{HardwareSample, Needs};
use windows::Win32::System::Performance::{
    PDH_CSTATUS_NEW_DATA, PDH_CSTATUS_VALID_DATA, PDH_FMT, PDH_FMT_COUNTERVALUE, PDH_FMT_COUNTERVALUE_ITEM_W, PDH_FMT_DOUBLE, PDH_HCOUNTER,
    PDH_HQUERY, PDH_MORE_DATA, PdhAddEnglishCounterW, PdhCloseQuery, PdhCollectQueryData, PdhGetFormattedCounterArrayW,
    PdhGetFormattedCounterValue, PdhOpenQueryW,
};
use windows::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};
use windows::core::PCWSTR;

use crate::text::wide;

const MB: f64 = 1024. * 1024.;
/// Doubles, and without a cap at 100: a processor above its base clock reads more.
const FORMAT: PDH_FMT = PDH_FMT(PDH_FMT_DOUBLE.0 | 0x8000);
const MAX_BUFFER: u32 = 16 * 1024 * 1024;

pub struct Hardware {
    needs: Needs,
    query: PDH_HQUERY,
    cpu: Option<PDH_HCOUNTER>,
    cpu_performance: Option<PDH_HCOUNTER>,
    cpu_frequency: Option<PDH_HCOUNTER>,
    engines: Option<PDH_HCOUNTER>,
    memory: Option<PDH_HCOUNTER>,
    buffer: Vec<u64>,
}

impl Hardware {
    pub fn open(needs: Needs) -> Option<Self> {
        let mut query = PDH_HQUERY::default();
        // SAFETY: a valid out pointer; the query is closed on drop.
        if unsafe { PdhOpenQueryW(PCWSTR::null(), 0, &mut query) } != 0 {
            return None;
        }
        let add = |wanted: bool, path: &str| {
            let (path, mut counter) = (wide(path), PDH_HCOUNTER::default());
            // SAFETY: the query is open and the path null-terminated.
            (wanted && unsafe { PdhAddEnglishCounterW(query, PCWSTR(path.as_ptr()), 0, &mut counter) } == 0).then_some(counter)
        };
        let driver = needs.gpu_clock || needs.gpu_temp || needs.vram;
        let hardware = Self {
            needs,
            query,
            cpu: add(needs.cpu, r"\Processor Information(_Total)\% Processor Utility")
                .or_else(|| add(needs.cpu, r"\Processor Information(_Total)\% Processor Time")),
            cpu_performance: add(needs.cpu_clock, r"\Processor Information(_Total)\% Processor Performance"),
            cpu_frequency: add(needs.cpu_clock, r"\Processor Information(_Total)\Processor Frequency"),
            engines: add(needs.gpu || driver, r"\GPU Engine(*)\Utilization Percentage"),
            memory: add(driver, r"\GPU Adapter Memory(*)\Dedicated Usage"),
            buffer: Vec::new(),
        };
        hardware.collect();
        Some(hardware)
    }

    fn collect(&self) {
        // SAFETY: the query is open.
        unsafe { PdhCollectQueryData(self.query) };
    }

    /// Usage is measured since the call before.
    pub fn sample(&mut self) -> HardwareSample {
        self.collect();
        let (frequency, performance) = (read(self.cpu_frequency), read(self.cpu_performance));
        let mut gpus = Gpus::default();
        self.each(self.engines, |name, value| gpus.add_engine(name, value));
        self.each(self.memory, |name, value| gpus.add_memory(name, value));
        let gpu = gpus.busiest();
        let driver = gpu.map(|g| ask_driver(g, self.needs)).unwrap_or_default();
        let (ram_used_mb, ram_total_mb) = if self.needs.ram { memory() } else { (None, None) };
        HardwareSample {
            cpu_usage: read(self.cpu).map(|v| v.clamp(0., 100.)),
            cpu_clock_mhz: frequency.zip(performance).filter(|(f, p)| *f > 0. && *p > 0.).map(|(f, p)| f * p / 100.),
            gpu_usage: gpu.filter(|_| self.needs.gpu).map(|g| g.usage),
            gpu_clock_mhz: driver.clock_mhz,
            gpu_temp_c: driver.temperature_c,
            vram_total_mb: driver.dedicated_mb,
            vram_used_mb: gpu.filter(|_| self.needs.vram).and_then(|g| gpus.memory.get(&g.id)).map(|bytes| bytes / MB),
            ram_used_mb,
            ram_total_mb,
        }
    }

    /// Every instance of a counter. There can be hundreds, one per program and engine.
    fn each(&mut self, counter: Option<PDH_HCOUNTER>, mut visit: impl FnMut(&str, f64)) {
        let Some(counter) = counter else { return };
        for _ in 0..2 {
            let mut size = (self.buffer.len() * 8) as u32;
            let mut count = 0;
            let items = self.buffer.as_mut_ptr().cast::<PDH_FMT_COUNTERVALUE_ITEM_W>();
            // SAFETY: the buffer is 8-byte aligned and `size` bytes long. On success it starts with `count`
            // items, whose names lie in the same buffer and end with a null.
            unsafe {
                match PdhGetFormattedCounterArrayW(counter, FORMAT, &mut size, &mut count, (size > 0).then_some(items)) {
                    PDH_MORE_DATA if size <= MAX_BUFFER => self.buffer.resize(size as usize / 8 + 512, 0),
                    0 if size > 0 => {
                        let mut name = String::new();
                        for item in std::slice::from_raw_parts(items, count as usize) {
                            if let Some(value) = valid(&item.FmtValue) {
                                name.clear();
                                name.extend(char::decode_utf16(item.szName.as_wide().iter().copied()).flatten());
                                visit(&name, value);
                            }
                        }
                        return;
                    }
                    _ => return,
                }
            }
        }
    }
}

impl Drop for Hardware {
    fn drop(&mut self) {
        // SAFETY: opened by `open`; its counters end with it.
        unsafe { PdhCloseQuery(self.query) };
    }
}

fn valid(value: &PDH_FMT_COUNTERVALUE) -> Option<f64> {
    // SAFETY: every value was asked for as a double.
    let number = unsafe { value.Anonymous.doubleValue };
    (matches!(value.CStatus, PDH_CSTATUS_VALID_DATA | PDH_CSTATUS_NEW_DATA) && number.is_finite() && number >= 0.).then_some(number)
}

fn read(counter: Option<PDH_HCOUNTER>) -> Option<f64> {
    let mut value = PDH_FMT_COUNTERVALUE::default();
    // SAFETY: a counter of an open query.
    (unsafe { PdhGetFormattedCounterValue(counter?, FORMAT, None, &mut value) } == 0).then(|| valid(&value)).flatten()
}

fn memory() -> (Option<f64>, Option<f64>) {
    let mut status = MEMORYSTATUSEX { dwLength: size_of::<MEMORYSTATUSEX>() as u32, ..Default::default() };
    // SAFETY: the struct announces its size.
    if unsafe { GlobalMemoryStatusEx(&mut status) }.is_err() || status.ullTotalPhys == 0 {
        return (None, None);
    }
    (Some((status.ullTotalPhys - status.ullAvailPhys) as f64 / MB), Some(status.ullTotalPhys as f64 / MB))
}

// ── which graphics adapter ─────────────────────────────────────────────────────────────────────

/// An adapter as the counters name it: `luid_0x<high>_0x<low>_phys_<n>`.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
struct AdapterId {
    high: u32,
    low: u32,
    physical: u32,
}

#[derive(Clone, Copy, Debug)]
struct Adapter {
    id: AdapterId,
    node: u32,
    is_3d: bool,
    usage: f64,
}

#[derive(Default)]
struct Gpus {
    engines: HashMap<(AdapterId, u32), (f64, bool)>,
    memory: HashMap<AdapterId, f64>,
}

/// The adapter in an instance name, and the text after it.
fn adapter(name: &str) -> Option<(AdapterId, &str)> {
    let rest = &name[name.find("luid_0x")? + 7..];
    let (high, rest) = (u32::from_str_radix(rest.get(..8)?, 16).ok()?, rest.get(8..)?.strip_prefix("_0x")?);
    let (low, rest) = (u32::from_str_radix(rest.get(..8)?, 16).ok()?, rest.get(8..)?.strip_prefix("_phys_")?);
    let (physical, rest) = number(rest)?;
    Some((AdapterId { high, low, physical }, rest))
}

fn number(text: &str) -> Option<(u32, &str)> {
    let end = text.find(|c: char| !c.is_ascii_digit()).unwrap_or(text.len());
    Some((text[..end].parse().ok()?, &text[end..]))
}

impl Gpus {
    /// One program's share of one engine; they add up to the engine's use.
    fn add_engine(&mut self, name: &str, value: f64) {
        let Some((id, rest)) = adapter(name) else { return };
        let Some((node, rest)) = rest.strip_prefix("_eng_").and_then(number) else { return };
        let Some(kind) = rest.strip_prefix("_engtype_") else { return };
        let engine = self.engines.entry((id, node)).or_default();
        engine.0 += value;
        engine.1 |= kind == "3D" || kind.starts_with("3D#");
    }

    fn add_memory(&mut self, name: &str, bytes: f64) {
        if let Some((id, _)) = adapter(name) {
            self.memory.insert(id, bytes);
        }
    }

    /// The adapter doing the most work; between equals, the one with more memory in use. Its clock is read
    /// from the first 3D engine.
    fn busiest(&self) -> Option<Adapter> {
        let mut adapters: HashMap<AdapterId, Adapter> = HashMap::new();
        for ((id, node), (usage, is_3d)) in &self.engines {
            let (new, usage) = (Adapter { id: *id, node: *node, is_3d: *is_3d, usage: *usage }, *usage);
            let best = adapters.entry(*id).or_insert(new);
            let prefer =
                if new.is_3d { !best.is_3d || new.node < best.node } else { !best.is_3d && (usage, best.node) > (best.usage, new.node) };
            let most = best.usage.max(usage);
            if prefer {
                *best = new;
            }
            best.usage = most;
        }
        let memory = |a: &Adapter| self.memory.get(&a.id).copied().unwrap_or(0.);
        adapters
            .into_values()
            .map(|a| Adapter { usage: a.usage.min(100.), ..a })
            .max_by(|a, b| a.usage.total_cmp(&b.usage).then(memory(a).total_cmp(&memory(b))))
    }
}

// ── the display driver ─────────────────────────────────────────────────────────────────────────

/// d3dkmthk.h. Task Manager reads the same values this way.
mod kmt {
    #[repr(C)]
    pub struct OpenAdapterFromLuid {
        pub low: u32,
        pub high: i32,
        pub adapter: u32,
    }
    #[repr(C)]
    pub struct QueryAdapterInfo {
        pub adapter: u32,
        pub kind: i32,
        pub data: *mut core::ffi::c_void,
        pub size: u32,
    }
    #[repr(C)]
    #[derive(Default)]
    pub struct SegmentSize {
        pub dedicated_video: u64,
        pub dedicated_system: u64,
        pub shared_system: u64,
    }
    #[repr(C)]
    #[derive(Default)]
    pub struct NodePerformance {
        pub node: u32,
        pub physical: u32,
        pub frequency: u64,
        pub max_frequency: u64,
        pub max_overclocked: u64,
        pub voltage: u32,
        pub max_voltage: u32,
        pub max_voltage_overclocked: u32,
        pub max_latency: u64,
    }
    #[repr(C)]
    #[derive(Default)]
    pub struct AdapterPerformance {
        pub physical: u32,
        pub memory_frequency: u64,
        pub max_memory_frequency: u64,
        pub max_memory_overclocked: u64,
        pub memory_bandwidth: u64,
        pub pcie_bandwidth: u64,
        pub fan_rpm: u32,
        pub power: u32,
        pub temperature: u32,
        pub power_override: u8,
    }
    pub const SEGMENT_SIZE: i32 = 3;
    pub const NODE_PERFORMANCE: i32 = 61;
    pub const ADAPTER_PERFORMANCE: i32 = 62;

    #[link(name = "gdi32")]
    unsafe extern "system" {
        pub fn D3DKMTOpenAdapterFromLuid(open: *mut OpenAdapterFromLuid) -> i32;
        pub fn D3DKMTCloseAdapter(adapter: *const u32) -> i32;
        pub fn D3DKMTQueryAdapterInfo(query: *const QueryAdapterInfo) -> i32;
    }
}

#[derive(Default)]
struct Driver {
    temperature_c: Option<f64>,
    clock_mhz: Option<f64>,
    dedicated_mb: Option<f64>,
}

fn ask_driver(gpu: Adapter, needs: Needs) -> Driver {
    if !(needs.gpu_clock || needs.gpu_temp || needs.vram) {
        return Driver::default();
    }
    let mut open = kmt::OpenAdapterFromLuid { low: gpu.id.low, high: gpu.id.high as i32, adapter: 0 };
    // SAFETY: a complete request; the adapter is closed below.
    if unsafe { kmt::D3DKMTOpenAdapterFromLuid(&mut open) } != 0 {
        return Driver::default();
    }
    fn ask<T>(adapter: u32, wanted: bool, kind: i32, mut data: T) -> Option<T> {
        let query = kmt::QueryAdapterInfo { adapter, kind, data: (&raw mut data).cast(), size: size_of::<T>() as u32 };
        // SAFETY: `data` is the structure this kind fills, with its size.
        (wanted && unsafe { kmt::D3DKMTQueryAdapterInfo(&query) } == 0).then_some(data)
    }
    let positive = |value: f64| Some(value).filter(|v| *v > 0.);
    let driver = Driver {
        temperature_c: ask(open.adapter, needs.gpu_temp, kmt::ADAPTER_PERFORMANCE, kmt::AdapterPerformance::default())
            .and_then(|a| positive(f64::from(a.temperature) / 10.)),
        clock_mhz: ask(open.adapter, needs.gpu_clock, kmt::NODE_PERFORMANCE, kmt::NodePerformance { node: gpu.node, ..Default::default() })
            .and_then(|n| positive(n.frequency as f64 / 1e6)),
        dedicated_mb: ask(open.adapter, needs.vram, kmt::SEGMENT_SIZE, kmt::SegmentSize::default())
            .and_then(|s| positive(s.dedicated_video as f64 / MB)),
    };
    // SAFETY: opened above.
    unsafe { kmt::D3DKMTCloseAdapter(&open.adapter) };
    driver
}
