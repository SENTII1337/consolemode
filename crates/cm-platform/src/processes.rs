//! Programs in this Windows session: finding them, holding one open so its id can't be reused, starting
//! them, and running a short helper with a time limit. Another account's programs are never seen here.

use std::io::Read;
use std::os::windows::io::AsRawHandle;
use std::os::windows::process::CommandExt;
use std::path::Path;
use std::process::{Command, Stdio};
use std::sync::mpsc;
use std::time::Duration;

use cm_core::launcher::{LaunchRecipe, ProcessSource, WatchedProcess, file_stem};
use windows::Win32::Foundation::{ERROR_CANCELLED, FILETIME, HANDLE, WAIT_TIMEOUT};
use windows::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, PROCESSENTRY32W, Process32FirstW, Process32NextW, TH32CS_SNAPPROCESS,
};
use windows::Win32::System::JobObjects::{
    AssignProcessToJobObject, CreateJobObjectW, JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE, JOBOBJECT_EXTENDED_LIMIT_INFORMATION,
    JobObjectExtendedLimitInformation, SetInformationJobObject, TerminateJobObject,
};
use windows::Win32::System::SystemInformation::GetSystemTimeAsFileTime;
use windows::Win32::System::Threading::{
    CREATE_NO_WINDOW, GetProcessId, GetProcessTimes, OpenProcess, PROCESS_NAME_WIN32, PROCESS_QUERY_LIMITED_INFORMATION,
    PROCESS_SYNCHRONIZE, QueryFullProcessImageNameW, WaitForSingleObject,
};
use windows::Win32::UI::Shell::{SEE_MASK_FLAG_NO_UI, SEE_MASK_NOCLOSEPROCESS, SHELLEXECUTEINFOW, ShellExecuteExW};
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;
use windows::core::{PCWSTR, PWSTR};

use crate::session::{self, Owned};
use crate::text::{from_wide, wide};
use crate::waits::Notice;

fn ticks(time: FILETIME) -> u64 {
    u64::from(time.dwHighDateTime) << 32 | u64::from(time.dwLowDateTime)
}

/// Now, in the clock of [`WatchedProcess::created`].
pub fn now() -> u64 {
    // SAFETY: no preconditions.
    ticks(unsafe { GetSystemTimeAsFileTime() })
}

/// A process of this session, held open.
pub struct Process {
    handle: Owned,
    id: u32,
    created: u64,
    image: String,
}

impl Process {
    pub fn open(id: u32) -> Option<Self> {
        if id == 0 || session::session_of(id)? != session::session_id() {
            return None;
        }
        // SAFETY: the handle is owned from here on; the out pointers are valid for each call.
        unsafe {
            let handle = Owned(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SYNCHRONIZE, false, id).ok()?);
            let (mut created, mut a, mut b, mut c) = Default::default();
            GetProcessTimes(handle.0, &mut created, &mut a, &mut b, &mut c).ok()?;
            let (mut path, mut length) = ([0u16; 1024], 1024);
            QueryFullProcessImageNameW(handle.0, PROCESS_NAME_WIN32, PWSTR(path.as_mut_ptr()), &mut length).ok()?;
            let process = Self { handle, id, created: ticks(created), image: from_wide(&path) };
            process.running().then_some(process)
        }
    }
}

/// Tells once when a program ends, until it is dropped.
pub struct ExitNotice {
    // The order matters: the wait ends before the handle closes.
    _notice: Notice,
    _process: Process,
}

impl Process {
    /// `tell` runs on a thread of Windows and must return at once.
    pub fn on_exit(self, tell: impl Fn() + Send + Sync + 'static) -> Option<ExitNotice> {
        // SAFETY: a handle with the right to wait, which closes after the notice is gone.
        let notice = unsafe { Notice::new(self.handle.0, true, tell) }?;
        Some(ExitNotice { _notice: notice, _process: self })
    }
}

impl WatchedProcess for Process {
    fn id(&self) -> u32 {
        self.id
    }
    fn created(&self) -> u64 {
        self.created
    }
    fn image(&self) -> String {
        self.image.clone()
    }
    fn running(&self) -> bool {
        // SAFETY: a live handle with the right to wait.
        unsafe { WaitForSingleObject(self.handle.0, 0) == WAIT_TIMEOUT }
    }
}

/// (id, parent id, program name) of every process in this session.
pub fn tree() -> Vec<(u32, u32, String)> {
    let mut out = Vec::new();
    // SAFETY: the entry announces its size, and the snapshot is closed by `Owned`.
    unsafe {
        let Ok(snapshot) = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0).map(Owned) else { return out };
        let mut entry = PROCESSENTRY32W { dwSize: size_of::<PROCESSENTRY32W>() as u32, ..Default::default() };
        let mut more = Process32FirstW(snapshot.0, &mut entry).is_ok();
        while more {
            if session::session_of(entry.th32ProcessID) == Some(session::session_id()) {
                out.push((entry.th32ProcessID, entry.th32ParentProcessID, from_wide(&entry.szExeFile)));
            }
            more = Process32NextW(snapshot.0, &mut entry).is_ok();
        }
    }
    out
}

/// Ids of the programs with one of these names, with or without `.exe`.
pub fn ids(names: &[&str]) -> Vec<u32> {
    let names: Vec<String> = names.iter().map(|n| file_stem(n)).filter(|n| !n.is_empty()).collect();
    tree().into_iter().filter(|(_, _, exe)| names.iter().any(|n| n.eq_ignore_ascii_case(&file_stem(exe)))).map(|(id, ..)| id).collect()
}

pub fn is_running(name: &str) -> bool {
    !ids(&[name]).is_empty()
}

/// This session's programs, for `cm_core::launcher::ProgramWatch`.
#[derive(Clone, Copy, Default)]
pub struct Processes;

impl ProcessSource for Processes {
    type Process = Process;
    fn ids(&self, name: &str) -> Vec<u32> {
        ids(&[name])
    }
    fn open(&self, id: u32) -> Option<Process> {
        Process::open(id)
    }
    fn tree(&self) -> Vec<(u32, u32, String)> {
        tree()
    }
}

// ── starting ───────────────────────────────────────────────────────────────────────────────────

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum StartError {
    /// The user said no to Windows' elevation prompt.
    Refused,
    Failed(String),
}

/// Starts one program with its own arguments and folder. Windows asks first when the program needs an
/// administrator. Its process id, when Windows gave one.
pub fn start(recipe: &LaunchRecipe) -> Result<Option<u32>, StartError> {
    execute(&recipe.program.to_string_lossy(), &recipe.arguments, &recipe.folder.to_string_lossy())
}

/// Opens an address registered by a program (`steam://…`). Only fixed addresses of this app come here.
pub fn open_address(address: &str) -> Result<(), StartError> {
    execute(address, "", "").map(|_| ())
}

/// Opens a folder in Explorer.
pub fn open_folder(folder: &Path) -> Result<(), StartError> {
    if !folder.is_dir() {
        return Err(StartError::Failed("pasta não encontrada".into()));
    }
    execute(&folder.to_string_lossy(), "", "").map(|_| ())
}

fn execute(target: &str, arguments: &str, folder: &str) -> Result<Option<u32>, StartError> {
    let _com = crate::com::Apartment::single();
    let (file, parameters, directory) = (wide(target), wide(arguments), wide(folder));
    let optional = |text: &Vec<u16>| if text.len() > 1 { PCWSTR(text.as_ptr()) } else { PCWSTR::null() };
    let mut info = SHELLEXECUTEINFOW {
        cbSize: size_of::<SHELLEXECUTEINFOW>() as u32,
        fMask: SEE_MASK_NOCLOSEPROCESS | SEE_MASK_FLAG_NO_UI,
        lpFile: PCWSTR(file.as_ptr()),
        lpParameters: optional(&parameters),
        lpDirectory: optional(&directory),
        nShow: SW_SHOWNORMAL.0,
        ..Default::default()
    };
    // SAFETY: the strings outlive the call; the process handle it may return is owned here.
    unsafe {
        ShellExecuteExW(&mut info)
            .map_err(|e| if e.code() == ERROR_CANCELLED.to_hresult() { StartError::Refused } else { StartError::Failed(e.message()) })?;
        if info.hProcess.is_invalid() {
            return Ok(None);
        }
        let process = Owned(info.hProcess);
        Ok(Some(GetProcessId(process.0)).filter(|id| *id != 0))
    }
}

/// Waits for a process of this session to end.
pub fn wait_until_gone(id: u32, limit: Duration) {
    if let Some(process) = Process::open(id) {
        // SAFETY: a live handle opened with the right to wait.
        unsafe { WaitForSingleObject(process.handle.0, limit.as_millis() as u32) };
    }
}

// ── helpers with a time limit ──────────────────────────────────────────────────────────────────

/// What a helper printed is kept up to this many bytes; more is an error, never a cut result.
pub const MAX_OUTPUT: usize = 256 * 1024;

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Output {
    pub code: i32,
    pub text: String,
    pub error: String,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum RunError {
    Start(String),
    Timeout,
    TooMuchOutput,
}

impl std::fmt::Display for RunError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            RunError::Start(e) => write!(f, "não iniciou: {e}"),
            RunError::Timeout => f.write_str("tempo esgotado"),
            RunError::TooMuchOutput => f.write_str("resposta grande demais"),
        }
    }
}

/// Groups a helper with everything it starts, so a time-out ends all of it.
struct Job(Owned);

impl Job {
    fn new() -> Option<Self> {
        // SAFETY: an unnamed job, owned here.
        let job = Self(Owned(unsafe { CreateJobObjectW(None, PCWSTR::null()) }.ok()?));
        job.end_with_us(true).then_some(job)
    }

    fn end_with_us(&self, on: bool) -> bool {
        let mut limits = JOBOBJECT_EXTENDED_LIMIT_INFORMATION::default();
        if on {
            limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        }
        // SAFETY: the struct matches the class and its size.
        unsafe {
            SetInformationJobObject(self.0.0, JobObjectExtendedLimitInformation, (&raw const limits).cast(), size_of_val(&limits) as u32)
        }
        .is_ok()
    }
}

fn drain(mut from: impl Read + Send + 'static) -> mpsc::Receiver<Vec<u8>> {
    let (tx, rx) = mpsc::channel();
    std::thread::spawn(move || {
        let (mut kept, mut buffer) = (Vec::new(), [0u8; 4096]);
        // keeps reading past the limit so the helper never blocks on a full pipe
        while let Ok(n) = from.read(&mut buffer) {
            if n == 0 {
                break;
            }
            if kept.len() <= MAX_OUTPUT {
                kept.extend_from_slice(&buffer[..n]);
            }
        }
        let _ = tx.send(kept);
    });
    rx
}

/// Runs a helper without a window and waits for it, at most `limit`.
pub fn run(program: &Path, arguments: &[&str], limit: Duration) -> Result<Output, RunError> {
    let mut child = Command::new(program)
        .args(arguments)
        .creation_flags(CREATE_NO_WINDOW.0)
        .stdin(Stdio::null())
        .stdout(Stdio::piped())
        .stderr(Stdio::piped())
        .spawn()
        .map_err(|e| RunError::Start(e.to_string()))?;
    let handle = HANDLE(child.as_raw_handle());
    let job = Job::new();
    // SAFETY: both handles are alive.
    let grouped = job.as_ref().is_some_and(|job| unsafe { AssignProcessToJobObject(job.0.0, handle) }.is_ok());
    let output = child.stdout.take().map(drain);
    let errors = child.stderr.take().map(drain);
    // SAFETY: `child` keeps the handle alive.
    if unsafe { WaitForSingleObject(handle, limit.as_millis().min(u32::MAX as u128 - 1) as u32) } == WAIT_TIMEOUT {
        if let Some(job) = job.as_ref().filter(|_| grouped) {
            // SAFETY: a live job that only holds this helper and its children.
            let _ = unsafe { TerminateJobObject(job.0.0, 1) };
        }
        let _ = child.kill();
        let _ = child.wait();
        return Err(RunError::Timeout);
    }
    // finished on its own: what it left running stays
    if let Some(job) = &job {
        job.end_with_us(false);
    }
    let code = child.wait().ok().and_then(|s| s.code()).unwrap_or(-1);
    let read = |pipe: Option<mpsc::Receiver<Vec<u8>>>| pipe.and_then(|p| p.recv_timeout(Duration::from_secs(2)).ok()).unwrap_or_default();
    let (text, error) = (read(output), read(errors));
    if text.len() > MAX_OUTPUT {
        return Err(RunError::TooMuchOutput);
    }
    let clean = |bytes: &[u8]| String::from_utf8_lossy(bytes).trim().to_string();
    Ok(Output { code, text: clean(&text), error: clean(&error[..error.len().min(4096)]) })
}
