//! The desktop must come back even when this program is killed in the middle of a session. So a second,
//! sleeping copy of it stays beside the session, and takes over when the first one is gone.
//!
//! The two are joined by a pipe. The session writes a byte into it when the screens are free again. A pipe
//! that ends without one means that the program ended without a word, however that happened. The copy
//! doesn't run at all until then, and isn't there outside a session.

use std::io::{Read, Write};
use std::os::windows::process::CommandExt;
use std::process::{Child, Command, Stdio};
use std::thread::JoinHandle;

use cm_core::log;
use windows::Win32::System::Threading::CREATE_NO_WINDOW;
use windows::Win32::UI::WindowsAndMessaging::{GetSystemMetrics, SM_SHUTTINGDOWN};

pub const ARGUMENT: &str = "--guard";

/// The copy beside a session. Dropping this sends it away.
pub struct Guard(Option<JoinHandle<std::io::Result<Child>>>);

impl Guard {
    /// Starting a program takes a moment, and the session doesn't have to wait for it.
    pub fn post() -> Self {
        let start = || {
            Command::new(std::env::current_exe()?)
                .arg(ARGUMENT)
                .stdin(Stdio::piped())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .creation_flags(CREATE_NO_WINDOW.0)
                .spawn()
        };
        Self(std::thread::Builder::new().name("guard".into()).spawn(start).inspect_err(|e| log!("Guarda: {e}")).ok())
    }
}

impl Drop for Guard {
    fn drop(&mut self) {
        match self.0.take().map(JoinHandle::join) {
            Some(Ok(Ok(mut child))) => {
                if let Some(mut pipe) = child.stdin.take() {
                    let _ = pipe.write_all(b".");
                }
            }
            Some(Ok(Err(e))) => log!("Guarda: não iniciada ({e})"),
            _ => {}
        }
    }
}

/// What the copy does. True: the program it stood beside is gone and left the session as it was.
pub fn stand_by() -> bool {
    let word = std::io::stdin().read(&mut [0]);
    // SAFETY: no preconditions.
    let closing = unsafe { GetSystemMetrics(SM_SHUTTINGDOWN) } != 0;
    !matches!(word, Ok(1..)) && !closing
}
