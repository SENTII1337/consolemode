//! The diagnostic log: `consolemode.log` in this account's folder. Kept small, and without user names,
//! keys or tokens, so it can be shown to someone who helps.

use std::fs::OpenOptions;
use std::io::{Read, Seek, SeekFrom, Write};
use std::path::{Path, PathBuf};
use std::sync::Mutex;

use cm_core::{diagnostics, storage};
use windows::Win32::System::SystemInformation::GetLocalTime;

pub const NAME: &str = "consolemode.log";
const MAX_BYTES: u64 = 500 * 1024;
const KEEP_BYTES: u64 = 128 * 1024;
const KEEP_LINES: usize = 1000;
const MAX_LINE: usize = 8192;

static FILE: Mutex<Option<PathBuf>> = Mutex::new(None);

/// Starts writing to this folder. Until then messages go nowhere.
pub fn start(folder: &Path) {
    *FILE.lock().unwrap_or_else(|e| e.into_inner()) = Some(folder.join(NAME));
    cm_core::logging::set_sink(append);
}

/// `yyyy-MM-dd HH:mm:ss.fff`, local time.
pub fn timestamp() -> String {
    // SAFETY: no preconditions.
    let t = unsafe { GetLocalTime() };
    format!("{:04}-{:02}-{:02} {:02}:{:02}:{:02}.{:03}", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, t.wMilliseconds)
}

fn append(message: &str) {
    // hidden before it is cut: half of a quoted key would no longer look like one
    let mut line = diagnostics::redact(&format!("{}  {message}", timestamp())).into_owned();
    if line.len() > MAX_LINE {
        line.truncate(line.floor_char_boundary(MAX_LINE - 3));
        line.push('…');
    }
    line.push_str("\r\n");
    let file = FILE.lock().unwrap_or_else(|e| e.into_inner());
    // writing the log must never break what it reports about
    if let Some(path) = file.as_deref() {
        let _ = write(path, &line);
    }
}

fn write(path: &Path, line: &str) -> std::io::Result<()> {
    let mut file = OpenOptions::new().create(true).append(true).open(path)?;
    file.write_all(line.as_bytes())?;
    let size = file.metadata()?.len();
    drop(file);
    if size > MAX_BYTES {
        let tail = tail(path, KEEP_LINES);
        storage::write(path, if tail.is_empty() { line } else { &tail }.as_bytes(), false)?;
    }
    Ok(())
}

/// The last whole lines of the file.
fn tail(path: &Path, lines: usize) -> String {
    let read = || -> std::io::Result<String> {
        let mut file = std::fs::File::open(path)?;
        let start = file.metadata()?.len().saturating_sub(KEEP_BYTES);
        file.seek(SeekFrom::Start(start))?;
        let mut bytes = Vec::new();
        file.take(KEEP_BYTES).read_to_end(&mut bytes)?;
        // the first line is probably cut
        let from = if start == 0 { 0 } else { bytes.iter().position(|b| *b == b'\n').map_or(bytes.len(), |i| i + 1) };
        Ok(String::from_utf8_lossy(&bytes[from..]).into_owned())
    };
    let text = read().unwrap_or_default();
    let skip = text.lines().count().saturating_sub(lines);
    text.split_inclusive('\n').skip(skip).collect()
}

pub fn recent(folder: &Path, lines: usize) -> Vec<String> {
    tail(&folder.join(NAME), lines).lines().map(str::to_string).collect()
}
