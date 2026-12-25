//! What Windows itself counts about a process: the time and the wake-ups of each thread, memory, handles and
//! file work. Two samples and the time between them say what the program costs while nothing happens.

use std::collections::BTreeMap;
use std::mem::size_of;
use std::time::Instant;

use serde_json::{Map, Value, json};
use windows::Wdk::System::SystemInformation::{NtQuerySystemInformation, SystemProcessInformation};
use windows::Win32::Foundation::{CloseHandle, HANDLE, HLOCAL, LocalFree, STATUS_INFO_LENGTH_MISMATCH};
use windows::Win32::System::ProcessStatus::{GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS, PROCESS_MEMORY_COUNTERS_EX2};
use windows::Win32::System::Threading::{
    GR_GDIOBJECTS, GR_USEROBJECTS, GetGuiResources, GetProcessHandleCount, GetProcessIoCounters, GetThreadDescription, IO_COUNTERS,
    OpenProcess, OpenThread, PROCESS_QUERY_INFORMATION, PROCESS_VM_READ, THREAD_QUERY_LIMITED_INFORMATION,
};
use windows::Win32::System::WindowsProgramming::{SYSTEM_PROCESS_INFORMATION, SYSTEM_THREAD_INFORMATION};

/// One thread: how often it was switched to, and how long it ran, in 100 ns.
#[derive(Clone, Copy, Default)]
struct Thread {
    switches: u32,
    time: i64,
}

pub struct Sample {
    at: Instant,
    threads: BTreeMap<u32, Thread>,
    files: (u64, u64),
}

/// The threads of a process, from the list Windows keeps of everything that runs.
fn threads(process: u32) -> BTreeMap<u32, Thread> {
    let mut buffer: Vec<u64> = vec![0; 64 * 1024];
    loop {
        let (size, mut needed) = ((buffer.len() * 8) as u32, 0);
        // SAFETY: the buffer is as long as it says.
        let status = unsafe { NtQuerySystemInformation(SystemProcessInformation, buffer.as_mut_ptr().cast(), size, &mut needed) };
        if status == STATUS_INFO_LENGTH_MISMATCH {
            buffer.resize(needed.max(size) as usize / 8 + 8 * 1024, 0);
            continue;
        }
        if status.is_err() {
            return BTreeMap::new();
        }
        break;
    }
    let start = buffer.as_ptr().cast::<u8>();
    let mut at = 0;
    loop {
        // SAFETY: Windows wrote a chain of entries, each at the offset the one before it names, and right
        // after each one as many threads as it counts. All of it is inside the buffer.
        unsafe {
            let entry = &*start.add(at).cast::<SYSTEM_PROCESS_INFORMATION>();
            if entry.UniqueProcessId.0 as usize == process as usize {
                let first = start.add(at + size_of::<SYSTEM_PROCESS_INFORMATION>()).cast::<SYSTEM_THREAD_INFORMATION>();
                let all = std::slice::from_raw_parts(first, entry.NumberOfThreads as usize);
                // Reserved1: time in the kernel, time in the program, start. Reserved3: times switched to.
                let read = |t: &SYSTEM_THREAD_INFORMATION| Thread { switches: t.Reserved3, time: t.Reserved1[0] + t.Reserved1[1] };
                return all.iter().map(|t| (t.ClientId.UniqueThread.0 as u32, read(t))).collect();
            }
            if entry.NextEntryOffset == 0 {
                return BTreeMap::new();
            }
            at += entry.NextEntryOffset as usize;
        }
    }
}

/// The name a thread gave itself.
fn name(thread: u32) -> String {
    // SAFETY: the handle is closed and the text freed once it is copied.
    unsafe {
        let Ok(handle) = OpenThread(THREAD_QUERY_LIMITED_INFORMATION, false, thread) else { return "gone".into() };
        let text = GetThreadDescription(handle);
        let _ = CloseHandle(handle);
        let Ok(text) = text else { return "unnamed".into() };
        let name = text.to_string().unwrap_or_default();
        LocalFree(Some(HLOCAL(text.0.cast())));
        if name.is_empty() { "unnamed".into() } else { name }
    }
}

/// A process opened for looking at it.
pub struct Observed {
    pub id: u32,
    handle: HANDLE,
}

impl Observed {
    pub fn open(id: u32) -> Option<Self> {
        // SAFETY: the handle is closed on drop.
        let handle = unsafe { OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, false, id) }.ok()?;
        Some(Self { id, handle })
    }

    pub fn sample(&self) -> Sample {
        let mut files = IO_COUNTERS::default();
        // SAFETY: a live handle and a valid out pointer.
        let _ = unsafe { GetProcessIoCounters(self.handle, &mut files) };
        Sample {
            at: Instant::now(),
            threads: threads(self.id),
            files: (files.ReadOperationCount + files.WriteOperationCount + files.OtherOperationCount, files.WriteTransferCount),
        }
    }

    /// Memory in MB, and what else is held open.
    pub fn holds(&self) -> Map<String, Value> {
        let megabytes = |bytes: usize| json!((bytes as f64 / 104_857.6).round() / 10.);
        let mut out = Map::new();
        let mut memory = PROCESS_MEMORY_COUNTERS_EX2::default();
        let mut handles = 0;
        // SAFETY: a live handle; each struct is as long as the size passed with it. An older Windows takes
        // the shorter one, which is the beginning of the longer.
        unsafe {
            let pointer = (&raw mut memory).cast::<PROCESS_MEMORY_COUNTERS>();
            let whole = GetProcessMemoryInfo(self.handle, pointer, size_of::<PROCESS_MEMORY_COUNTERS_EX2>() as u32).is_ok();
            if whole || GetProcessMemoryInfo(self.handle, pointer, size_of::<PROCESS_MEMORY_COUNTERS>() as u32).is_ok() {
                out.insert("working_set_mb".into(), megabytes(memory.WorkingSetSize));
                out.insert("committed_mb".into(), megabytes(memory.PagefileUsage));
                out.insert("peak_committed_mb".into(), megabytes(memory.PeakPagefileUsage));
            }
            if whole {
                out.insert("private_working_set_mb".into(), megabytes(memory.PrivateWorkingSetSize));
            }
            let _ = GetProcessHandleCount(self.handle, &mut handles);
            out.insert("handles".into(), handles.into());
            out.insert("gdi".into(), GetGuiResources(self.handle, GR_GDIOBJECTS).into());
            out.insert("user".into(), GetGuiResources(self.handle, GR_USEROBJECTS).into());
        }
        out.insert("threads".into(), threads(self.id).len().into());
        out
    }
}

impl Drop for Observed {
    fn drop(&mut self) {
        // SAFETY: opened by `open`.
        let _ = unsafe { CloseHandle(self.handle) };
    }
}

/// What happened between two samples, each second.
pub fn between(before: &Sample, after: &Sample) -> Map<String, Value> {
    let seconds = after.at.duration_since(before.at).as_secs_f64();
    let round = |value: f64| json!((value * 1000.).round() / 1000.);
    let mut threads: BTreeMap<String, (u64, i64, u32)> = BTreeMap::new();
    let (mut switches, mut time) = (0, 0);
    for (id, now) in &after.threads {
        let was = before.threads.get(id).copied().unwrap_or_default();
        let (more, ran) = (u64::from(now.switches.wrapping_sub(was.switches)), now.time - was.time);
        (switches, time) = (switches + more, time + ran);
        if more > 0 || ran > 0 {
            let sum = threads.entry(name(*id)).or_default();
            *sum = (sum.0 + more, sum.1 + ran, sum.2 + 1);
        }
    }
    let share = |time: i64| round(time as f64 / 100_000. / seconds);
    let mut list: Vec<_> = threads.into_iter().collect();
    list.sort_by_key(|(_, (switches, ..))| std::cmp::Reverse(*switches));
    let list: Map<String, Value> = list
        .into_iter()
        .map(|(name, (switches, time, count))| {
            (name, json!({ "threads": count, "wakeups_per_s": round(switches as f64 / seconds), "cpu_percent": share(time) }))
        })
        .collect();
    let mut out = Map::new();
    out.insert("seconds".into(), round(seconds));
    out.insert("cpu_percent_of_one_core".into(), share(time));
    out.insert("wakeups_per_s".into(), round(switches as f64 / seconds));
    out.insert("io_calls".into(), (after.files.0 - before.files.0).into());
    out.insert("written_bytes".into(), (after.files.1 - before.files.1).into());
    out.insert("by_thread".into(), list.into());
    out
}
