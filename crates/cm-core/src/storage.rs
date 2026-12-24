//! Files that must survive a crash in the middle of a write, with a size limit on the way back in.

use std::fs::{self, File};
use std::io::{self, Read, Write};
use std::path::{Path, PathBuf};

pub const STATE_LIMIT: u64 = 64 * 1024;
pub const LAYOUT_LIMIT: u64 = 1024 * 1024;
pub const JOURNAL_LIMIT: u64 = 8 * 1024 * 1024;

pub fn too_large() -> io::Error {
    io::Error::new(io::ErrorKind::FileTooLarge, "arquivo acima do limite")
}

/// Reads a text file, refusing one over `limit` before allocating for it. A UTF-8 mark is dropped.
pub fn read_text(path: &Path, limit: u64) -> io::Result<String> {
    let mut file = File::open(path)?;
    if file.metadata()?.len() > limit {
        return Err(too_large());
    }
    let mut text = String::new();
    file.read_to_string(&mut text)?;
    Ok(text.strip_prefix('\u{feff}').map(str::to_string).unwrap_or(text))
}

/// A sibling name nothing else uses, so two writers never share a temporary file.
fn temporary(path: &Path) -> PathBuf {
    use std::sync::atomic::{AtomicU32, Ordering};
    static COUNTER: AtomicU32 = AtomicU32::new(0);
    let mut name = path.file_name().unwrap_or_default().to_os_string();
    name.push(format!(".{}-{}.tmp", std::process::id(), COUNTER.fetch_add(1, Ordering::Relaxed)));
    path.with_file_name(name)
}

/// Replaces the file in one step: readers see the old content or the new one, never half of it.
/// `durable` also waits for the disk, for data the recovery depends on.
pub fn write(path: &Path, content: &[u8], durable: bool) -> io::Result<()> {
    let temp = write_temporary(path, content, durable)?;
    fs::rename(&temp, path).inspect_err(|_| {
        let _ = fs::remove_file(&temp);
    })
}

/// Like [`write`], but fails with `AlreadyExists` instead of replacing a file someone else created.
pub fn write_new(path: &Path, content: &[u8], durable: bool) -> io::Result<()> {
    let temp = write_temporary(path, content, durable)?;
    // a hard link fails when the name is taken; file systems without links get a plain check
    let result = match fs::hard_link(&temp, path) {
        Err(e) if e.kind() != io::ErrorKind::AlreadyExists => {
            if path.exists() {
                Err(io::ErrorKind::AlreadyExists.into())
            } else {
                fs::rename(&temp, path)
            }
        }
        other => other,
    };
    let _ = fs::remove_file(&temp);
    result
}

fn write_temporary(path: &Path, content: &[u8], durable: bool) -> io::Result<PathBuf> {
    if let Some(folder) = path.parent().filter(|f| !f.as_os_str().is_empty()) {
        fs::create_dir_all(folder)?;
    }
    let temp = temporary(path);
    let written = (|| {
        let mut file = File::create_new(&temp)?;
        file.write_all(content)?;
        if durable {
            file.sync_all()?;
        }
        Ok(())
    })();
    written
        .inspect_err(|_| {
            let _ = fs::remove_file(&temp);
        })
        .map(|()| temp)
}

/// Writes state the next start may need, never larger than it would accept.
pub fn write_state(path: &Path, content: &str, limit: u64) -> io::Result<()> {
    if content.len() as u64 > limit {
        return Err(too_large());
    }
    write(path, content.as_bytes(), true)
}

/// Deletes a file; one that is already gone is fine.
pub fn remove(path: &Path) -> io::Result<()> {
    match fs::remove_file(path) {
        Err(e) if e.kind() == io::ErrorKind::NotFound => Ok(()),
        other => other,
    }
}

/// Property names of a JSON tree in camelCase. Console Mode 1.x wrote some recovery files with
/// .NET's PascalCase names; both read the same after this.
pub fn camel_keys(value: serde_json::Value) -> serde_json::Value {
    rename_keys(value, &|k| {
        let mut c = k.chars();
        c.next().map(|f| f.to_lowercase().chain(c).collect()).unwrap_or_default()
    })
}

/// The opposite, for files the 1.x app must still be able to read after a downgrade.
pub fn pascal_keys(value: serde_json::Value) -> serde_json::Value {
    rename_keys(value, &|k| {
        let mut c = k.chars();
        c.next().map(|f| f.to_uppercase().chain(c).collect()).unwrap_or_default()
    })
}

fn rename_keys(value: serde_json::Value, rename: &dyn Fn(&str) -> String) -> serde_json::Value {
    use serde_json::Value;
    match value {
        Value::Object(map) => Value::Object(map.into_iter().map(|(k, v)| (rename(&k), rename_keys(v, rename))).collect()),
        Value::Array(list) => Value::Array(list.into_iter().map(|v| rename_keys(v, rename)).collect()),
        other => other,
    }
}
