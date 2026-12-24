//! RivaTuner Statistics Server, when the user has it: its frame limit, and a counter of our own drawn in
//! its overlay. RTSS is never installed or started unless something the user turned on needs it.

use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicI32, Ordering};
use std::sync::{Arc, Condvar, Mutex};
use std::time::{Duration, Instant};

use cm_core::borrowed::FrameLimiter;
use cm_core::launcher::LaunchRecipe;
use cm_core::log;
use cm_core::rtss_overlay::{self as overlay, FpsOverlayLayout, HardwareSample};
use windows::Win32::System::Memory::{
    FILE_MAP_READ, FILE_MAP_WRITE, MEMORY_BASIC_INFORMATION, MEMORY_MAPPED_VIEW_ADDRESS, MapViewOfFile, OpenFileMappingW, UnmapViewOfFile,
    VirtualQuery,
};
use windows::core::w;

use crate::hardware::Hardware;
use crate::session::Owned;
use crate::{processes, programs, registry};

pub const DOWNLOAD_PAGE: &str = "https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/";
/// SHA-256 of the one `rtss-cli.exe` this app runs.
const CLI_SHA256: &str = include_str!("../../../src/ConsoleMode/Assets/rtss-cli.sha256");
const CLI: &str = "rtss-cli.exe";

pub struct Rtss {
    pub program: PathBuf,
    /// The helper that changes RTSS' limit. Without it the counter still works.
    cli: Option<PathBuf>,
}

fn is_rtss(path: &Path) -> bool {
    path.is_absolute()
        && !path.to_string_lossy().starts_with(r"\\")
        && path.file_name().is_some_and(|n| n.eq_ignore_ascii_case("RTSS.exe"))
        && path.is_file()
        && programs::details(path).is_some_and(|d| {
            d.original_name.eq_ignore_ascii_case("RTSS.exe") && matches!(d.product.as_str(), "RTSS" | "RivaTuner Statistics Server")
        })
        && programs::is_signed(path)
}

fn is_our_cli(path: &Path) -> bool {
    std::fs::metadata(path).is_ok_and(|m| (1..=1024 * 1024).contains(&m.len()))
        && cm_core::update::sha256_file(path).is_ok_and(|h| h.eq_ignore_ascii_case(CLI_SHA256.trim()))
}

impl Rtss {
    /// `chosen`: a path from the settings, tried first. `tools`: where the helper is kept.
    pub fn find(chosen: &str, tools: &Path) -> Option<Self> {
        let usual = ["ProgramFiles(x86)", "ProgramFiles"]
            .iter()
            .filter_map(std::env::var_os)
            .map(|p| PathBuf::from(p).join(r"RivaTuner Statistics Server\RTSS.exe"));
        let chosen = Some(PathBuf::from(chosen.trim().trim_matches('"'))).filter(|p| !p.as_os_str().is_empty());
        let program = chosen.into_iter().chain(usual).find(|p| is_rtss(p)).or_else(|| {
            let running = processes::ids(&["RTSS"])
                .into_iter()
                .filter_map(processes::Process::open)
                .map(|p| PathBuf::from(cm_core::launcher::WatchedProcess::image(&p)));
            let listed = registry::uninstall_entry("RivaTuner Statistics Server")
                .and_then(|key| registry::uninstall_folder(&key))
                .map(|f| f.join("RTSS.exe"));
            running.chain(listed).find(|p| is_rtss(p))
        })?;
        let beside = std::env::current_exe().ok().and_then(|p| Some(p.parent()?.join(CLI)));
        let cli = [Some(tools.join(CLI)), beside].into_iter().flatten().find(|p| is_our_cli(p));
        Some(Self { program, cli })
    }

    pub fn version(&self) -> String {
        programs::details(&self.program).map(|d| d.version).unwrap_or_default()
    }

    pub fn can_limit(&self) -> bool {
        self.cli.is_some()
    }

    /// Starts it, hidden in the tray as it always starts, if it isn't running.
    pub fn ensure_running(&self) -> bool {
        if is_running() {
            return true;
        }
        if !is_rtss(&self.program) {
            return false;
        }
        let Ok(recipe) = LaunchRecipe::new(&self.program.to_string_lossy(), "", "") else { return false };
        if processes::start(&recipe).is_err() {
            return false;
        }
        std::thread::sleep(Duration::from_millis(1500));
        is_running()
    }

    fn cli(&self, arguments: &[&str]) -> Result<String, String> {
        use std::os::windows::fs::OpenOptionsExt;
        let cli = self.cli.as_deref().ok_or("auxiliar do RTSS ausente")?;
        if !self.ensure_running() {
            return Err("RTSS indisponível".into());
        }
        // held open for reading only, so nobody swaps the file between the check and the start
        let _held = std::fs::OpenOptions::new().read(true).share_mode(1).open(cli).map_err(|e| e.to_string())?;
        if !is_our_cli(cli) {
            return Err("auxiliar do RTSS alterado".into());
        }
        let output = processes::run(cli, arguments, Duration::from_secs(8)).map_err(|e| e.to_string())?;
        if output.code == 0 { Ok(output.text) } else { Err(format!("rtss-cli {}: código {}", arguments.join(" "), output.code)) }
    }
}

impl FrameLimiter for Rtss {
    fn read(&self) -> Result<(u32, bool), String> {
        let limit = self.cli(&["limit:get"])?.parse().map_err(|_| "limite de FPS inválido")?;
        let state = self.cli(&["limiter:get"])?;
        let on = match state.to_ascii_lowercase().as_str() {
            "true" => true,
            "false" => false,
            n => n.parse::<i32>().map_err(|_| "estado do limitador inválido")? != 0,
        };
        Ok((limit, on))
    }

    fn set_limit(&self, fps: u32) -> Result<(), String> {
        self.cli(&["limit:set", &fps.to_string()]).map(|_| ())
    }

    fn set_enabled(&self, on: bool) -> Result<(), String> {
        self.cli(&["limiter:set", if on { "1" } else { "0" }]).map(|_| ())
    }
}

pub fn is_running() -> bool {
    !processes::ids(&["RTSS", "RTSSHooksLoader64", "RTSSHooksLoader"]).is_empty()
}

/// Puts the bundled helper in the tools folder. A different file already there is kept beside it.
pub fn unpack_cli(bytes: &[u8], tools: &Path) -> std::io::Result<()> {
    let path = tools.join(CLI);
    if is_our_cli(&path) {
        return Ok(());
    }
    std::fs::create_dir_all(tools)?;
    if path.exists() {
        std::fs::rename(&path, tools.join(format!("{CLI}.bak-{}", processes::now())))?;
    }
    cm_core::storage::write(&path, bytes, true)
}

/// Asks Windows' package manager to install RTSS, in a window the user answers. Blocks until it ends.
pub fn install() -> bool {
    let Some(winget) =
        std::env::var_os("LOCALAPPDATA").map(|l| PathBuf::from(l).join(r"Microsoft\WindowsApps\winget.exe")).filter(|p| p.exists())
    else {
        return false;
    };
    std::process::Command::new(winget)
        .args(["install", "--id", "Guru3D.RTSS", "--exact", "--source", "winget", "--interactive", "--no-upgrade"])
        .status()
        .is_ok_and(|s| s.success())
}

// ── the overlay's shared memory ────────────────────────────────────────────────────────────────

/// `RTSSSharedMemoryV2` as its SDK describes it. Every offset in it is checked against the mapped size
/// before it is used.
struct SharedMemory {
    base: *mut u8,
    size: usize,
    _mapping: Owned,
}

const FRAME: usize = 32;
const BUSY: usize = 36;
const OWNER_AT: usize = 256;
const LONG_TEXT: usize = 512;
const LONG_TEXT_SIZE: usize = 4096;
const SECOND_TEXT: usize = LONG_TEXT + LONG_TEXT_SIZE + 262_144;
const AFTERBURNER: &[u8] = b"MSIAfterburner";

#[derive(Clone, Copy, PartialEq, Eq)]
struct Slots {
    at: usize,
    size: usize,
    count: usize,
    long: bool,
    second: bool,
    lock: bool,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Written {
    Done,
    Busy,
    Unavailable,
}

impl SharedMemory {
    /// None while RTSS isn't running.
    fn open() -> Option<Self> {
        let access = FILE_MAP_READ | FILE_MAP_WRITE;
        // SAFETY: a view of the whole mapping, unmapped on drop; Windows tells its size.
        unsafe {
            let mapping = Owned(OpenFileMappingW(access.0, false, w!("RTSSSharedMemoryV2")).ok()?);
            let view = MapViewOfFile(mapping.0, access, 0, 0, 0);
            if view.Value.is_null() {
                return None;
            }
            let mut info = MEMORY_BASIC_INFORMATION::default();
            VirtualQuery(Some(view.Value), &mut info, size_of::<MEMORY_BASIC_INFORMATION>());
            Some(Self { base: view.Value.cast(), size: info.RegionSize, _mapping: mapping })
        }
    }

    fn number(&self, at: usize) -> usize {
        debug_assert!(at + 4 <= self.size);
        // SAFETY: only called with header offsets, which `slots` checked first.
        unsafe { self.base.add(at).cast::<u32>().read_volatile() as usize }
    }

    fn slots(&self) -> Option<Slots> {
        if self.size < BUSY + 4 || self.number(0) != 0x5254_5353 {
            return None;
        }
        let version = self.number(4);
        let (long, lock) = (version >= 0x0002_0007, version >= 0x0002_000e);
        let (size, at, count) = (self.number(20), self.number(24), self.number(28));
        let smallest = if long { LONG_TEXT + LONG_TEXT_SIZE } else { LONG_TEXT };
        let fits = version >> 16 == 2
            && at >= if lock { BUSY + 4 } else { BUSY }
            && at <= self.size
            && size >= smallest
            && count > 0
            && count <= (self.size - at) / size;
        fits.then_some(Slots { at, size, count, long, second: version >= 0x0002_0014 && size > SECOND_TEXT, lock })
    }

    fn slot(&self, slots: Slots, index: usize) -> Slot<'_> {
        Slot { memory: self, at: slots.at + index * slots.size, size: slots.size }
    }

    fn counter(&self, at: usize) -> &AtomicI32 {
        // SAFETY: an aligned header field that every program changes with interlocked calls.
        unsafe { AtomicI32::from_ptr(self.base.add(at).cast()) }
    }

    fn try_lock(&self) -> bool {
        self.counter(BUSY).fetch_or(1, Ordering::SeqCst) & 1 == 0
    }

    fn unlock(&self) {
        self.counter(BUSY).fetch_and(!1, Ordering::SeqCst);
    }

    fn redraw(&self) {
        self.counter(FRAME).fetch_add(1, Ordering::SeqCst);
    }

    /// Our text, or None to give the slot back. Slot 0 is for the main program (Afterburner).
    fn write(&self, text: Option<&str>) -> Written {
        let Some(slots) = self.slots() else { return Written::Unavailable };
        if slots.lock {
            let until = Instant::now() + Duration::from_millis(if text.is_none() { 200 } else { 16 });
            while !self.try_lock() {
                if Instant::now() > until {
                    return Written::Busy;
                }
                std::thread::sleep(Duration::from_millis(1));
            }
        }
        // RTSS may have rebuilt its slots while someone else held the lock
        let result = if self.slots() == Some(slots) { self.write_locked(slots, text) } else { Written::Unavailable };
        if slots.lock {
            self.unlock();
        }
        result
    }

    fn write_locked(&self, slots: Slots, text: Option<&str>) -> Written {
        let owner = overlay::OWNER.as_bytes();
        let mut all = (1..slots.count).map(|index| self.slot(slots, index));
        let Some(text) = text else {
            for slot in all.filter(|slot| slot.is_owned_by(owner)) {
                slot.write(0, slot.size, []);
                self.redraw();
            }
            return Written::Done;
        };
        let ours = all.clone().find(|slot| slot.is_owned_by(owner));
        let Some(slot) = ours.or_else(|| all.find(|slot| slot.get(OWNER_AT) == 0)) else { return Written::Unavailable };
        slot.write(OWNER_AT, owner.len() + 1, owner.iter().copied());
        let (at, size) = if slots.long { (LONG_TEXT, LONG_TEXT_SIZE) } else { (0, OWNER_AT) };
        // RTSS draws Latin-1, and the text ends with a zero
        slot.write(at, size, text.chars().map(|c| u8::try_from(u32::from(c)).unwrap_or(b'?')).take(size - 1));
        self.redraw();
        Written::Done
    }

    /// Empties Afterburner's text. True when there was one; None when RTSS is gone.
    fn hide_afterburner(&self) -> Option<bool> {
        let slots = self.slots()?;
        let slot = self.slot(slots, 0);
        if !slot.is_owned_by(AFTERBURNER) {
            return Some(false);
        }
        let texts = [Some(0), slots.long.then_some(LONG_TEXT), slots.second.then_some(SECOND_TEXT)];
        if texts.iter().flatten().all(|at| slot.get(*at) == 0) || (slots.lock && !self.try_lock()) {
            return Some(false);
        }
        for at in texts.iter().flatten() {
            slot.set(*at, 0);
        }
        if slots.lock {
            self.unlock();
        }
        self.redraw();
        Some(true)
    }
}

impl Drop for SharedMemory {
    fn drop(&mut self) {
        // SAFETY: mapped by `open`.
        let _ = unsafe { UnmapViewOfFile(MEMORY_MAPPED_VIEW_ADDRESS { Value: self.base.cast() }) };
    }
}

/// One program's text in the mapping. RTSS and other programs change these bytes at any time, so they are
/// read and written one by one and never borrowed. Only the slot this program owns, or Afterburner's text
/// under the lock, is changed.
#[derive(Clone, Copy)]
struct Slot<'a> {
    memory: &'a SharedMemory,
    at: usize,
    size: usize,
}

impl Slot<'_> {
    fn place(&self, at: usize) -> *mut u8 {
        assert!(at < self.size && self.at + at < self.memory.size, "outside the slot");
        // SAFETY: inside the mapping, which lives as long as the borrow of it.
        unsafe { self.memory.base.add(self.at + at) }
    }

    fn get(&self, at: usize) -> u8 {
        // SAFETY: `place` is inside the mapping, and any byte is a valid u8.
        unsafe { self.place(at).read_volatile() }
    }

    fn set(&self, at: usize, byte: u8) {
        // SAFETY: `place` is inside the mapping, which is writable.
        unsafe { self.place(at).write_volatile(byte) }
    }

    /// Puts bytes at the start of a field and zeros in the rest of it.
    fn write(&self, at: usize, size: usize, bytes: impl IntoIterator<Item = u8>) {
        let bytes = bytes.into_iter().chain(std::iter::repeat(0));
        (at..at + size).zip(bytes).for_each(|(at, byte)| self.set(at, byte));
    }

    fn is_owned_by(&self, owner: &[u8]) -> bool {
        owner.iter().chain([&0]).zip(OWNER_AT..).all(|(byte, at)| self.get(at) == *byte)
    }
}

// ── the counter ────────────────────────────────────────────────────────────────────────────────

/// What a counter shows and how often its hardware values change.
#[derive(Clone)]
pub struct Counter {
    pub style: String,
    pub layout: FpsOverlayLayout,
    pub interval: Duration,
}

#[derive(Default)]
struct Shared {
    generation: Mutex<u64>,
    changed: Condvar,
    sample: Mutex<Option<HardwareSample>>,
}

impl Shared {
    fn advance(&self) -> u64 {
        let mut generation = self.generation.lock().unwrap_or_else(|e| e.into_inner());
        *generation += 1;
        self.changed.notify_all();
        *generation
    }

    /// False when something newer took over while waiting.
    fn wait(&self, mine: u64, time: Duration) -> bool {
        let generation = self.generation.lock().unwrap_or_else(|e| e.into_inner());
        let (generation, _) = self.changed.wait_timeout_while(generation, time, |g| *g == mine).unwrap_or_else(|e| e.into_inner());
        *generation == mine
    }

    /// Writes only while still current, so a session that just ended never gets its counter back.
    fn write(&self, mine: u64, text: Option<&str>) -> Written {
        let generation = self.generation.lock().unwrap_or_else(|e| e.into_inner());
        if *generation != mine {
            return Written::Unavailable;
        }
        SharedMemory::open().map_or(Written::Unavailable, |m| m.write(text))
    }
}

/// The counter on screen. At most one; showing another replaces it.
#[derive(Default)]
pub struct Overlay(Arc<Shared>);

impl Overlay {
    pub fn show(&self, rtss: Arc<Rtss>, counter: Counter) {
        let (shared, mine) = (self.0.clone(), self.0.advance());
        let _ = std::thread::Builder::new().name("counter".into()).spawn(move || run(&shared, mine, &rtss, &counter));
    }

    /// Takes it off the screen; Afterburner's own text comes back with its next update.
    pub fn clear(&self) {
        let mine = self.0.advance();
        for attempt in 0..3 {
            if attempt > 0 && !self.0.wait(mine, Duration::from_millis(100 * attempt)) {
                return;
            }
            if self.0.write(mine, None) != Written::Busy {
                return;
            }
        }
    }

    /// The values last shown, for the session panel.
    pub fn sample(&self) -> Option<HardwareSample> {
        self.0.sample.lock().unwrap_or_else(|e| e.into_inner()).clone()
    }
}

fn run(shared: &Arc<Shared>, mine: u64, rtss: &Rtss, counter: &Counter) {
    let first = overlay::text(&counter.style, &counter.layout, None);
    let hide = overlay::hides_others(&counter.style);
    let hide_afterburner = || {
        if hide {
            let shared = shared.clone();
            let _ = std::thread::Builder::new().name("counter-alone".into()).spawn(move || keep_alone(&shared, mine));
        }
    };
    if first.is_empty() {
        shared.write(mine, None);
        // "off" never starts RTSS just to hide what isn't there
        if is_running() {
            hide_afterburner();
        }
        return;
    }
    // right after RTSS starts its memory may take a moment
    let shown = rtss.ensure_running()
        && (0..10).any(|i| (i == 0 || shared.wait(mine, Duration::from_millis(300))) && shared.write(mine, Some(&first)) == Written::Done);
    if !shown {
        if shared.wait(mine, Duration::ZERO) {
            log!("RTSS: o contador não pôde ser exibido");
        }
        return;
    }
    hide_afterburner();
    let needs = overlay::needs(&counter.style, &counter.layout);
    if !needs.any() {
        return;
    }
    let Some(mut hardware) = Hardware::open(needs) else { return log!("RTSS: contadores do Windows indisponíveis") };
    let mut delay = Duration::from_millis(500);
    while shared.wait(mine, delay) {
        let sample = hardware.sample();
        match shared.write(mine, Some(&overlay::text(&counter.style, &counter.layout, Some(&sample)))) {
            Written::Done => {
                *shared.sample.lock().unwrap_or_else(|e| e.into_inner()) = Some(sample);
                delay = counter.interval;
            }
            // RTSS closed or is busy: ask less and less often
            _ => delay = (delay * 2).min(Duration::from_secs(10)),
        }
    }
    *shared.sample.lock().unwrap_or_else(|e| e.into_inner()) = None;
}

/// RTSS can't hide a slot, so Afterburner's text is emptied right after each of its updates. Those come at
/// an even pace, which is learned: between two of them this thread sleeps.
fn keep_alone(shared: &Shared, mine: u64) {
    let Some(memory) = SharedMemory::open() else { return };
    const WATCH: Duration = Duration::from_millis(4);
    let (mut last, mut pace) = (Instant::now(), Duration::ZERO);
    let mut delay = WATCH;
    while shared.wait(mine, delay) {
        match memory.hide_afterburner() {
            None => return,
            Some(true) => {
                pace = last.elapsed().min(Duration::from_secs(2));
                last = Instant::now();
                delay = pace.mul_f32(0.8).max(WATCH);
            }
            // watched closely around the next one; far past it, Afterburner is closed or paused
            Some(false) => delay = if last.elapsed() > pace * 3 + Duration::from_secs(3) { Duration::from_millis(100) } else { WATCH },
        }
    }
}
