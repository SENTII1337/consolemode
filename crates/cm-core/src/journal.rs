//! What the running session changed, on disk before each change happens. It is left behind only when a
//! session never got to its restore, and it uses the same file and names as Console Mode 1.7, so
//! either version can finish the other's recovery.

use std::fs;
use std::io;
use std::path::{Path, PathBuf};

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};

use crate::audio::{AudioPort, Roles, apply_roles};
use crate::desktop::SavedDesktop;
use crate::desktop_icons::DesktopIcon;
use crate::storage;

/// Automatic recoveries of the same session before waiting for the user: a layout that keeps failing
/// must not turn every start into another attempt.
pub const MAX_AUTOMATIC_ATTEMPTS: u32 = 2;

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Journal {
    /// ISO 8601, for the recovery message.
    pub started_at: String,
    pub fullscreen_mode: String,
    pub displays: Option<SavedDesktop>,
    pub big_picture_launched: Option<bool>,
    /// Only in journals older than 1.7.4: one friendly id for every role.
    pub backup_audio_id: Option<String>,
    pub backup_audio_defaults: Option<Roles>,
    /// The outputs this app set and Windows confirmed.
    pub session_audio: Option<Roles>,
    /// A change on its way: after a crash either side of it may be the current one.
    pub pending_audio: Option<Roles>,
    pub audio_restore_targets: Option<Roles>,
    pub desktop_icons: Option<Vec<DesktopIcon>>,
    pub desktop_icons_hidden: bool,
    pub pointer_x: Option<i32>,
    pub pointer_y: Option<i32>,
    pub recovery_attempts: u32,
    /// Anything a newer or older version recorded is kept.
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

impl Journal {
    pub fn pointer(&self) -> Option<(i32, i32)> {
        Some((self.pointer_x?, self.pointer_y?))
    }

    pub fn parse(json: &str) -> Option<Self> {
        let journal: Self = serde_json::from_value(strip_nulls(serde_json::from_str(json).ok()?)).ok()?;
        let icons_ok = journal.desktop_icons.iter().flatten().all(|i| !i.name.is_empty());
        let displays_ok = journal.displays.as_ref().is_none_or(|d| d.entries().is_some());
        (!journal.started_at.trim().is_empty()
            && !journal.started_at.starts_with("0001-")
            && !journal.fullscreen_mode.trim().is_empty()
            && icons_ok
            && displays_ok)
            .then_some(journal)
    }

    pub fn serialize(&self) -> String {
        serde_json::to_string_pretty(self).unwrap_or_default()
    }

    pub fn write(&self, path: &Path) -> io::Result<()> {
        storage::write_state(path, &self.serialize(), storage::JOURNAL_LIMIT)
    }

    /// Steam is closed on recovery only when this session opened Big Picture, and only the first time.
    pub fn close_steam_on_recovery(&self, automatic: bool) -> bool {
        automatic
            && self.recovery_attempts == 1
            && self.fullscreen_mode == crate::launcher::BIG_PICTURE
            && self.big_picture_launched != Some(false)
    }

    /// Changes the session's outputs. The intent is saved before Windows is asked, so a crash in
    /// between still knows both outputs each role may have.
    pub fn apply_audio(
        &mut self,
        port: &dyn AudioPort,
        requested: &Roles,
        checkpoint: &dyn Fn(&Journal) -> io::Result<()>,
    ) -> Result<(), String> {
        let backup = self.backup_audio_defaults.clone().ok_or("saídas anteriores indisponíveis")?;
        let targets = requested.restrict_to(&backup);
        if targets.is_empty() {
            return Ok(());
        }
        let mut prior = self.session_audio.clone().unwrap_or(backup);
        if self.pending_audio.as_ref() != Some(&targets) {
            if let Some(previous) = &self.pending_audio {
                prior = prior.with_confirmed(previous, &port.roles().ok_or("não foi possível verificar a troca anterior")?)?;
            }
            let original = (self.session_audio.replace(prior.clone()), self.pending_audio.replace(targets.clone()));
            if let Err(e) = checkpoint(self) {
                (self.session_audio, self.pending_audio) = original;
                return Err(format!("registro da sessão: {e}"));
            }
        }
        apply_roles(port, &targets)?;
        self.session_audio = Some(prior.with_confirmed(&targets, &targets)?);
        self.pending_audio = None;
        Ok(())
    }
}

/// null means "not set" in the files .NET wrote.
pub(crate) fn strip_nulls(value: Value) -> Value {
    match value {
        Value::Object(map) => Value::Object(map.into_iter().filter(|(_, v)| !v.is_null()).map(|(k, v)| (k, strip_nulls(v))).collect()),
        Value::Array(list) => Value::Array(list.into_iter().filter(|v| !v.is_null()).map(strip_nulls).collect()),
        other => other,
    }
}

/// What is on disk from an earlier session.
#[derive(Debug)]
pub enum Leftover {
    /// The last session finished its restore.
    None,
    Session(Box<Journal>),
    /// There is a record, but it can't be read or trusted. It is never treated as "nothing there".
    Unreadable(String),
}

/// The session record and the files that belong to it.
pub struct JournalStore {
    path: PathBuf,
    snapshots: Vec<PathBuf>,
}

impl JournalStore {
    pub fn new(path: PathBuf, snapshots: Vec<PathBuf>) -> Self {
        Self { path, snapshots }
    }

    pub fn path(&self) -> &Path {
        &self.path
    }

    pub fn read(&self) -> Leftover {
        match storage::read_text(&self.path, storage::JOURNAL_LIMIT) {
            Err(e) if e.kind() == io::ErrorKind::NotFound => Leftover::None,
            // an access error is not proof that the old session is gone
            Err(e) => Leftover::Unreadable(e.to_string()),
            Ok(text) => Journal::parse(&text)
                .map_or_else(|| Leftover::Unreadable("registro da sessão danificado".into()), |j| Leftover::Session(Box::new(j))),
        }
    }

    /// Counts an automatic attempt before it runs. None when the limit is reached or the count can't be
    /// saved: an unverifiable layout must not be applied again and again.
    pub fn begin_automatic(&self, mut journal: Journal) -> Option<Journal> {
        if journal.recovery_attempts >= MAX_AUTOMATIC_ATTEMPTS {
            return None;
        }
        journal.recovery_attempts += 1;
        journal.write(&self.path).ok()?;
        Some(journal)
    }

    /// The desktop is back: the record can go.
    pub fn finish(&self) -> io::Result<()> {
        storage::remove(&self.path)
    }

    /// "Keep the desktop as it is": moves the record and its snapshots to a folder of their own instead
    /// of deleting them. The record moves last, so any earlier failure leaves it recoverable.
    pub fn archive(&self, stamp: &str) -> io::Result<Option<PathBuf>> {
        if matches!(self.read(), Leftover::None) {
            return Ok(None);
        }
        let folder = self.path.with_file_name(format!("recovery-{stamp}"));
        fs::create_dir_all(&folder)?;
        for file in &self.snapshots {
            match fs::copy(file, folder.join(file.file_name().unwrap_or_default())) {
                Err(e) if e.kind() != io::ErrorKind::NotFound => return Err(e),
                _ => {}
            }
        }
        fs::rename(&self.path, folder.join(self.path.file_name().unwrap_or_default()))?;
        Ok(Some(folder))
    }
}
