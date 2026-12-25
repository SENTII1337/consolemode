//! How the running app is told what to do from outside: by a second start of the program (named events)
//! and by scripts or a Stream Deck (a named pipe). Both belong to one account in one Windows session and
//! use the names of 1.7, so either version hands over to the other instead of fighting for the screens.

use std::sync::Arc;
use std::sync::atomic::{AtomicUsize, Ordering};
use std::thread::JoinHandle;
use std::time::{Duration, Instant};

use cm_core::control::{Command, MAX_REQUEST, Request, parse_request};
use cm_core::log;
use windows::Win32::Foundation::{ERROR_IO_PENDING, ERROR_NO_SUCH_USER, ERROR_PIPE_CONNECTED, HANDLE, WAIT_EVENT, WAIT_OBJECT_0};
use windows::Win32::Storage::FileSystem::{FILE_FLAG_FIRST_PIPE_INSTANCE, FILE_FLAG_OVERLAPPED, PIPE_ACCESS_DUPLEX, ReadFile, WriteFile};
use windows::Win32::System::IO::{CancelIoEx, GetOverlappedResult, OVERLAPPED};
use windows::Win32::System::Pipes::{
    ConnectNamedPipe, CreateNamedPipeW, PIPE_READMODE_BYTE, PIPE_REJECT_REMOTE_CLIENTS, PIPE_TYPE_BYTE, PIPE_WAIT,
};
use windows::Win32::System::Threading::{CreateEventW, INFINITE, SetEvent, WaitForMultipleObjects, WaitForSingleObject};
use windows::Win32::UI::WindowsAndMessaging::{ASFW_ANY, AllowSetForegroundWindow};
use windows::core::PCWSTR;

use crate::session::{self, Descriptor, Owned, SingleInstance};
use crate::text::wide;

const MAX_CLIENTS: usize = 8;
const READ_TIME: Duration = Duration::from_secs(5);
/// Between tries to open the pipe, when another program has its name. Each pause is twice the one before.
const RETRY: Duration = Duration::from_secs(2);
const MAX_RETRY: Duration = Duration::from_secs(120);

/// The app's own copy for this account and session. None: one is already running.
pub fn only_instance() -> Option<SingleInstance> {
    let name = format!(r"Local\ConsoleMode.Instance.{}", session::suffix()?);
    SingleInstance::acquire(&name).inspect_err(|e| log!("Início: {e}")).ok().flatten()
}

fn event(name: Option<&str>) -> Option<Owned> {
    let name = name.map(wide);
    // SAFETY: the name, when there is one, outlives the call. An automatic event: one wait takes one signal.
    unsafe { CreateEventW(None, false, false, name.as_ref().map_or(PCWSTR::null(), |n| PCWSTR(n.as_ptr()))) }.ok().map(Owned)
}

fn wait(handles: &[HANDLE], limit: u32) -> WAIT_EVENT {
    // SAFETY: live handles that the caller owns.
    unsafe { WaitForMultipleObjects(handles, false, limit) }
}

fn is_set(handle: &Owned) -> bool {
    // SAFETY: a live event.
    unsafe { WaitForSingleObject(handle.0, 0) == WAIT_OBJECT_0 }
}

fn set(handle: &Owned) {
    // SAFETY: a live event.
    let _ = unsafe { SetEvent(handle.0) };
}

/// One event per command. They exist from the first moment, so a request made while the app is still
/// opening waits for it.
pub struct Signals([Owned; 4]);

impl Signals {
    pub fn open() -> Option<Self> {
        let suffix = session::suffix()?;
        let [a, b, c, d] = Command::SENT.map(|c| event(Some(&format!(r"Local\ConsoleMode.{suffix}.{}", c.event_name()))));
        Some(Self([a?, b?, c?, d?]))
    }

    /// Hands a command to the running copy, and the right to come to the front with it.
    pub fn send(&self, command: Command) {
        // SAFETY: no preconditions; it fails harmlessly when this process has no such right to give.
        unsafe {
            let _ = AllowSetForegroundWindow(ASFW_ANY);
        }
        if let Some(i) = Command::SENT.iter().position(|c| *c == command) {
            set(&self.0[i]);
        }
    }

    /// The weightiest request that came in while opening.
    pub fn take(&self) -> Option<Command> {
        Command::SENT.iter().zip(&self.0).filter(|(_, e)| is_set(e)).map(|(c, _)| *c).max()
    }
}

/// Listens until dropped.
pub struct Control {
    stop: Arc<Owned>,
    thread: Option<JoinHandle<()>>,
}

impl Control {
    /// `command` gets what another start asks. `answer` replies to one line from the pipe and may wait for
    /// the outcome; it is called on a thread of its own.
    pub fn listen(
        signals: Signals,
        command: impl Fn(Command) + Send + 'static,
        answer: impl Fn(Option<Request>) -> String + Send + Sync + 'static,
    ) -> Option<Self> {
        let stop = Arc::new(event(None)?);
        let thread = std::thread::Builder::new()
            .name("control".into())
            .spawn({
                let stop = stop.clone();
                move || serve(&signals, &stop, &command, &Arc::new(answer))
            })
            .ok()?;
        Some(Self { stop, thread: Some(thread) })
    }
}

impl Drop for Control {
    fn drop(&mut self) {
        set(&self.stop);
        if let Some(thread) = self.thread.take() {
            let _ = thread.join();
        }
    }
}

type Answer = dyn Fn(Option<Request>) -> String + Send + Sync;

fn serve(
    signals: &Signals,
    stop: &Owned,
    command: &dyn Fn(Command),
    answer: &Arc<impl Fn(Option<Request>) -> String + Send + Sync + 'static>,
) {
    let answer: Arc<Answer> = answer.clone();
    let clients = Arc::new(AtomicUsize::new(0));
    let (mut pipe, mut pause) = (None, Duration::ZERO);
    let mut next_try = Instant::now();
    loop {
        if pipe.is_none() && Instant::now() >= next_try && clients.load(Ordering::Acquire) < MAX_CLIENTS {
            pipe = Listener::open(clients.load(Ordering::Acquire) == 0)
                .inspect_err(|e| {
                    if pause.is_zero() {
                        log!("Controle: {}", e.message());
                    }
                })
                .ok();
            pause = if pipe.is_some() { Duration::ZERO } else { (pause * 2).clamp(RETRY, MAX_RETRY) };
            next_try = Instant::now() + pause;
        }
        let [a, b, c, d] = signals.0.each_ref().map(|e| e.0);
        let connected = pipe.as_ref().map(|p| p.connected.event.0);
        let handles = [stop.0, a, b, c, d, connected.unwrap_or_default()];
        let index = match connected {
            Some(_) => wait(&handles, INFINITE),
            None => wait(&handles[..5], pause.max(RETRY).as_millis() as u32),
        };
        match index.0.wrapping_sub(WAIT_OBJECT_0.0) as usize {
            0 => return,
            sent @ 1..=4 => command(Command::SENT[sent - 1]),
            5 => {
                if let Some(listener) = pipe.take() {
                    next_try = Instant::now();
                    clients.fetch_add(1, Ordering::AcqRel);
                    let (answer, done) = (answer.clone(), clients.clone());
                    let started = std::thread::Builder::new().name("control client".into()).spawn(move || {
                        if let Some(line) = listener.read_line() {
                            listener.write(answer(parse_request(&line)).as_bytes());
                        }
                        drop(listener);
                        done.fetch_sub(1, Ordering::AcqRel);
                    });
                    if started.is_err() {
                        clients.fetch_sub(1, Ordering::AcqRel);
                    }
                }
            }
            _ => {}
        }
    }
}

/// An overlapped call. Boxed, because Windows writes to it until the call is over.
struct Pending {
    event: Owned,
    state: Box<OVERLAPPED>,
}

// SAFETY: the event and the state are only used by the thread that owns the pipe at that moment.
unsafe impl Send for Pending {}

impl Pending {
    fn new() -> windows::core::Result<Self> {
        // SAFETY: an unnamed event that stays set until the next call resets it.
        let event = Owned(unsafe { CreateEventW(None, true, false, None) }?);
        let state = Box::new(OVERLAPPED { hEvent: event.0, ..Default::default() });
        Ok(Self { event, state })
    }
}

struct Listener {
    connected: Pending,
    pipe: Owned,
}

impl Listener {
    fn open(first: bool) -> windows::core::Result<Self> {
        let unknown = || windows::core::Error::from(ERROR_NO_SUCH_USER);
        let name = wide(&format!(r"\\.\pipe\ConsoleMode.Control.{}", session::suffix().ok_or_else(unknown)?));
        let descriptor = Descriptor::private().ok_or_else(unknown)?;
        // as the first one, it refuses a name some other program already took
        let mode = PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED | if first { FILE_FLAG_FIRST_PIPE_INSTANCE } else { Default::default() };
        // SAFETY: the name and the descriptor outlive the call.
        let pipe = unsafe {
            CreateNamedPipeW(
                PCWSTR(name.as_ptr()),
                mode,
                PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS,
                MAX_CLIENTS as u32,
                4096,
                4096,
                0,
                Some(&descriptor.attributes()),
            )
        };
        if pipe.is_invalid() {
            return Err(windows::core::Error::from_thread());
        }
        let mut listener = Self { connected: Pending::new()?, pipe: Owned(pipe) };
        // SAFETY: the state is boxed, and `drop` waits until Windows no longer uses it.
        match unsafe { ConnectNamedPipe(listener.pipe.0, Some(&mut *listener.connected.state)) } {
            // someone connected between the two calls
            Err(e) if e.code() == ERROR_PIPE_CONNECTED.to_hresult() => set(&listener.connected.event),
            Err(e) if e.code() != ERROR_IO_PENDING.to_hresult() => return Err(e),
            _ => {}
        }
        Ok(listener)
    }

    /// Waits for a read or write that was started, and calls it off when its time is over.
    fn finish(&self, pending: &Pending, started: windows::core::Result<()>, until: Instant) -> Option<usize> {
        // SAFETY: the state belongs to the call that was just started on this pipe. After cancelling, the
        // last wait makes sure Windows no longer uses it.
        unsafe {
            if started.is_err_and(|e| e.code() != ERROR_IO_PENDING.to_hresult()) {
                return None;
            }
            let left = until.saturating_duration_since(Instant::now()).as_millis() as u32;
            let mut count = 0;
            let in_time = WaitForSingleObject(pending.event.0, left) == WAIT_OBJECT_0;
            if !in_time {
                let _ = CancelIoEx(self.pipe.0, Some(&*pending.state));
            }
            let done = GetOverlappedResult(self.pipe.0, &*pending.state, &mut count, true);
            (in_time && done.is_ok()).then_some(count as usize)
        }
    }

    fn read_line(&self) -> Option<Vec<u8>> {
        let until = Instant::now() + READ_TIME;
        let mut line = Vec::new();
        while line.len() <= MAX_REQUEST {
            let mut buffer = [0u8; 1024];
            let mut pending = Pending::new().ok()?;
            // SAFETY: the buffer and the state stay alive until `finish` returns.
            let started = unsafe { ReadFile(self.pipe.0, Some(&mut buffer), None, Some(&mut *pending.state)) };
            let count = match self.finish(&pending, started, until) {
                Some(n) if n > 0 => n,
                _ => break,
            };
            if let Some(end) = buffer[..count].iter().position(|b| matches!(b, b'\r' | b'\n')) {
                line.extend_from_slice(&buffer[..end]);
                break;
            }
            line.extend_from_slice(&buffer[..count]);
        }
        (Instant::now() < until || !line.is_empty()).then_some(line)
    }

    fn write(&self, text: &[u8]) {
        let Ok(mut pending) = Pending::new() else { return };
        let line = [text, b"\n"].concat();
        // SAFETY: as in `read_line`.
        let started = unsafe { WriteFile(self.pipe.0, Some(&line), None, Some(&mut *pending.state)) };
        self.finish(&pending, started, Instant::now() + READ_TIME);
    }
}

impl Drop for Listener {
    fn drop(&mut self) {
        let mut count = 0;
        // SAFETY: makes sure Windows is done with the connection's state before it is freed.
        unsafe {
            if CancelIoEx(self.pipe.0, Some(&*self.connected.state)).is_ok() {
                let _ = GetOverlappedResult(self.pipe.0, &*self.connected.state, &mut count, true);
            }
        }
    }
}
