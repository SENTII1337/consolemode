//! The game that is running: what identifies it, the settings the user keeps for it, how long it was
//! played, and the window to go back to when the menu closes.

use std::sync::{Mutex, PoisonError};

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};
use sha2::{Digest, Sha256};

use crate::audio::Roles;
use crate::display::Mode;
use crate::storage;

/// A Steam game, or another program by the hash of its verified path. Tile ids are reused and process
/// names repeat; the path itself would put a folder name of the user in the settings.
#[derive(Clone, Debug, Default, PartialEq, Eq, Hash)]
pub enum GameKey {
    #[default]
    None,
    Steam(u32),
    Program(String),
}

impl GameKey {
    pub fn steam(id: u32) -> Self {
        if id > 0 { Self::Steam(id) } else { Self::None }
    }

    /// From the full path Windows reports for a running process.
    pub fn program(image: &str) -> Self {
        let path = image.replace('/', "\\");
        let b = path.as_bytes();
        let absolute = (b.len() > 3 && b[0].is_ascii_alphabetic() && b[1] == b':' && b[2] == b'\\') || path.starts_with(r"\\");
        if !absolute || !path.to_ascii_lowercase().ends_with(".exe") {
            return Self::None;
        }
        Self::Program(Sha256::digest(path.to_uppercase()).iter().map(|b| format!("{b:02X}")).collect())
    }

    pub fn of(profile: &GameProfile) -> Self {
        match &profile.executable_id {
            None => Self::steam(profile.steam_app_id),
            Some(id) if profile.steam_app_id == 0 && is_program_id(id) => Self::Program(id.to_uppercase()),
            Some(_) => Self::None,
        }
    }

    pub fn is_none(&self) -> bool {
        *self == Self::None
    }
    pub fn is_program(&self) -> bool {
        matches!(self, Self::Program(_))
    }

    pub fn record_id(&self) -> String {
        match self {
            Self::Program(id) => format!("exe:{id}"),
            Self::Steam(id) => format!("steam:{id}"),
            Self::None => String::new(),
        }
    }

    /// The running game. Steam's answer comes first, even when a custom launcher started it. `steam`
    /// None (no answer) must not replace a known Steam game: the result is then unknown (None).
    pub fn resolve(previous: &GameKey, steam: Option<u32>, program: Option<GameKey>) -> Option<GameKey> {
        match steam {
            Some(id) if id > 0 => Some(Self::Steam(id)),
            None if matches!(previous, Self::Steam(_)) => None,
            _ => Some(program.filter(GameKey::is_program).unwrap_or_default()),
        }
    }
}

fn is_program_id(id: &str) -> bool {
    id.len() == 64 && id.bytes().all(|b| b.is_ascii_hexdigit())
}

/// One game's own settings. What is None keeps the session's value.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct GameProfile {
    #[serde(deserialize_with = "crate::display::lenient_u32")]
    pub steam_app_id: u32,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub executable_id: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub launch_arguments: Option<String>,
    pub name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub mode: Option<Mode>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub hdr: Option<bool>,
    /// 0 is "no limit", a real choice of its own.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub fps_limit: Option<i32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub audio_device_id: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub audio_device_name: Option<String>,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

impl GameProfile {
    pub fn output(&self) -> Option<&str> {
        self.audio_device_id.as_deref().filter(|s| !s.trim().is_empty())
    }

    pub fn is_empty(&self) -> bool {
        self.mode.is_none()
            && self.hdr.is_none()
            && self.fps_limit.is_none()
            && self.output().is_none()
            && self.launch_arguments.as_deref().is_none_or(|a| a.trim().is_empty())
    }
}

/// Argument text a profile may keep.
pub fn clean_arguments(raw: &str) -> Option<String> {
    (!raw.trim().is_empty() && raw.len() <= 512 && !raw.chars().any(char::is_control)).then(|| raw.trim().to_string())
}

pub fn find_profile<'a>(profiles: &'a [GameProfile], game: &GameKey) -> Option<&'a GameProfile> {
    if game.is_none() {
        return None;
    }
    profiles.iter().find(|p| GameKey::of(p) == *game)
}

/// Adds or replaces a game's profile, sorted by name. An empty one is removed instead.
pub fn put_profile(profiles: &mut Vec<GameProfile>, profile: GameProfile) {
    let key = GameKey::of(&profile);
    if key.is_none() {
        return;
    }
    remove_profile(profiles, &key);
    if !profile.is_empty() {
        profiles.push(profile);
    }
    profiles.sort_by_key(|p| p.name.to_lowercase());
}

pub fn remove_profile(profiles: &mut Vec<GameProfile>, game: &GameKey) {
    profiles.retain(|p| game.is_none() || GameKey::of(p) != *game);
}

/// A game that just closed may be restarting: its settings stay on during the exit grace.
pub fn hold_for_restart(previous: &GameKey, current: Option<&GameKey>, missing: bool) -> bool {
    previous.is_program() && current == Some(&GameKey::None) && missing
}

/// The session's own values from before a profile was applied, and what the profile set. Undoing only
/// touches the settings the profile changed and nobody changed after it.
#[derive(Clone, Debug, Default)]
pub struct Baseline {
    pub mode: Option<Mode>,
    pub hdr: Option<bool>,
    pub fps_limit: i32,
    /// This session had already set the limiter. Otherwise RTSS may still have a limit of its own.
    pub limiter_used: bool,
    pub audio: Option<Roles>,
    pub applied: Applied,
}

#[derive(Clone, Debug, Default, PartialEq)]
pub struct Applied {
    pub mode: Option<Mode>,
    pub hdr: Option<bool>,
    pub fps_limit: Option<i32>,
    pub output: Option<String>,
}

impl Baseline {
    /// Which parts of the profile can be applied, because there is a way back for each.
    pub fn track(&mut self, profile: &GameProfile) -> Applied {
        let sized = self.mode.is_some_and(|m| m.width > 0 && m.height > 0);
        let now = Applied {
            mode: profile.mode.filter(|m| sized && m.is_valid()),
            hdr: profile.hdr.filter(|_| self.hdr.is_some()),
            fps_limit: profile.fps_limit.filter(|f| *f >= 0),
            output: profile.output().filter(|_| self.audio.as_ref().is_some_and(Roles::is_complete)).map(str::to_string),
        };
        let a = &mut self.applied;
        a.mode = now.mode.or(a.mode);
        a.hdr = now.hdr.or(a.hdr);
        a.fps_limit = now.fps_limit.or(a.fps_limit);
        a.output = now.output.clone().or(a.output.take());
        now
    }

    pub fn needs_limit(&self, requested: i32) -> bool {
        self.fps_limit != requested || (!self.limiter_used && requested == 0)
    }

    /// What to undo: the applied settings that are still in effect. `None` readings leave that part alone.
    pub fn still_owned(&self, mode: Option<&Mode>, hdr: Option<bool>, fps_limit: i32, output: Option<&str>) -> Applied {
        Applied {
            mode: self.applied.mode.filter(|m| mode.is_some_and(|now| m.fits(now, true))),
            hdr: self.applied.hdr.filter(|h| hdr == Some(*h)),
            fps_limit: self.applied.fps_limit.filter(|f| *f == fps_limit),
            output: self.applied.output.clone().filter(|o| output.is_some_and(|now| now.eq_ignore_ascii_case(o))),
        }
    }
}

// ── play history (off by default, on this PC only) ─────────────────────────────────────────────

pub const HISTORY_FILE: &str = "library-history.json";
pub const HISTORY_LIMIT: usize = 100;
const HISTORY_BYTES: u64 = 512 * 1024;

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
pub struct PlayRecord {
    #[serde(alias = "Key")]
    pub key: String,
    #[serde(alias = "Name")]
    pub name: String,
    #[serde(alias = "StartedUtc", rename = "startedUtc")]
    pub started_utc: i64,
    #[serde(alias = "Seconds")]
    pub seconds: i64,
    #[serde(alias = "CpuPercent", rename = "cpuPercent", default)]
    pub cpu_percent: Option<u8>,
    #[serde(alias = "GpuPercent", rename = "gpuPercent", default)]
    pub gpu_percent: Option<u8>,
}

impl PlayRecord {
    pub fn is_valid(&self) -> bool {
        let key_ok = match self.key.split_once(':') {
            Some(("steam", id)) => id.parse::<u32>().is_ok_and(|i| i > 0),
            Some(("exe", id)) => is_program_id(id),
            _ => false,
        };
        key_ok
            && (1..253_402_214_400).contains(&self.started_utc)
            && (1..=31_536_000).contains(&self.seconds)
            && [self.cpu_percent, self.gpu_percent].iter().flatten().all(|p| *p <= 100)
            && safe_title(&self.name).is_some()
    }
}

/// A window or game title that can't be a path of the user.
pub fn safe_title(title: &str) -> Option<String> {
    crate::steam::display_name(title).filter(|n| n.chars().count() <= 180 && !n.contains('\\') && !n.contains(":/") && !n.starts_with('/'))
}

/// Held while the file is read and written back: the session adds a record while someone may be deleting
/// another one on the history page.
static CHANGING: Mutex<()> = Mutex::new(());

/// Reads the history. A damaged file is an error, never an empty history that the next game overwrites.
pub fn read_history(path: &std::path::Path) -> Result<Vec<PlayRecord>, String> {
    let text = match storage::read_text(path, HISTORY_BYTES) {
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => return Ok(Vec::new()),
        other => other.map_err(|e| e.to_string())?,
    };
    let records: Vec<PlayRecord> = serde_json::from_str(&text).map_err(|e| e.to_string())?;
    if records.len() > HISTORY_LIMIT || !records.iter().all(PlayRecord::is_valid) {
        return Err("histórico danificado".into());
    }
    Ok(records)
}

/// Puts a record at the top. The oldest one goes when there are too many.
pub fn add_to_history(path: &std::path::Path, record: PlayRecord) -> Result<(), String> {
    let _changing = CHANGING.lock().unwrap_or_else(PoisonError::into_inner);
    let mut records = read_history(path)?;
    records.insert(0, record);
    records.truncate(HISTORY_LIMIT);
    write_history(path, &records)
}

/// Deletes one record, or all of them. Deleting all is also the way out of a damaged file.
pub fn forget_history(path: &std::path::Path, record: Option<&PlayRecord>) -> Result<(), String> {
    let _changing = CHANGING.lock().unwrap_or_else(PoisonError::into_inner);
    let mut left = Vec::new();
    if let Some(record) = record {
        left = read_history(path)?;
        left.retain(|other| (&other.key, other.started_utc) != (&record.key, record.started_utc));
    }
    write_history(path, &left)
}

fn write_history(path: &std::path::Path, records: &[PlayRecord]) -> Result<(), String> {
    if records.is_empty() {
        return storage::remove(path).map_err(|e| e.to_string());
    }
    // 1.x reads these with .NET's own names
    let json = storage::pascal_keys(serde_json::to_value(records).map_err(|e| e.to_string())?);
    storage::write(path, json.to_string().as_bytes(), false).map_err(|e| e.to_string())
}

/// Counts the time between two positive, neighbouring observations of the same game. It has no timer
/// of its own: the session's checks feed it.
#[derive(Default)]
pub struct PlayClock {
    current: Option<Span>,
}

struct Span {
    game: GameKey,
    title: String,
    started_utc: i64,
    last: Option<u64>,
    confirmed: u64,
    milliseconds: u64,
    cpu: Average,
    gpu: Average,
}

#[derive(Default)]
struct Average {
    sum: f64,
    count: u32,
}

impl Average {
    fn add(&mut self, sample: Option<f64>) {
        if let Some(s) = sample.filter(|s| (0. ..=100.).contains(s)) {
            self.sum += s;
            self.count += 1;
        }
    }
    fn value(&self) -> Option<u8> {
        (self.count > 0).then(|| (self.sum / self.count as f64).round() as u8)
    }
}

impl PlayClock {
    const MAX_GAP: u64 = 12_000;

    /// One observation. `game` None: unknown right now, so this stretch isn't counted. Returns a finished
    /// record when the game changed.
    pub fn observe(
        &mut self,
        game: Option<&GameKey>,
        now_ms: u64,
        utc: i64,
        name: impl FnOnce() -> Option<String>,
        cpu: Option<f64>,
        gpu: Option<f64>,
    ) -> Option<PlayRecord> {
        let Some(game) = game else {
            if let Some(c) = &mut self.current {
                c.last = None;
            }
            return None;
        };
        let ended = self.current.as_ref().is_some_and(|c| c.game != *game || now_ms.saturating_sub(c.confirmed) > 120_000);
        let finished = if ended { self.finish() } else { None };
        if game.is_none() {
            return finished;
        }
        match &mut self.current {
            None => {
                let title = name().and_then(|n| safe_title(&n)).unwrap_or_else(|| game.record_id());
                self.current = Some(Span {
                    game: game.clone(),
                    title,
                    started_utc: utc,
                    last: Some(now_ms),
                    confirmed: now_ms,
                    milliseconds: 0,
                    cpu: Average::default(),
                    gpu: Average::default(),
                });
            }
            Some(c) => {
                if let Some(gap) = c.last.and_then(|l| now_ms.checked_sub(l)).filter(|g| *g > 0 && *g <= Self::MAX_GAP) {
                    c.milliseconds += gap;
                    c.cpu.add(cpu);
                    c.gpu.add(gpu);
                }
                c.last = Some(now_ms);
                c.confirmed = now_ms;
            }
        }
        finished
    }

    pub fn finish(&mut self) -> Option<PlayRecord> {
        let c = self.current.take()?;
        let record = PlayRecord {
            key: c.game.record_id(),
            name: c.title,
            started_utc: c.started_utc,
            seconds: (c.milliseconds / 1000) as i64,
            cpu_percent: c.cpu.value(),
            gpu_percent: c.gpu.value(),
        };
        record.is_valid().then_some(record)
    }
}

// ── going back to the game ─────────────────────────────────────────────────────────────────────

/// A window and the exact process instance that owned it when the menu opened.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct WindowIdentity {
    pub handle: isize,
    pub process_id: u32,
    pub started: u64,
    pub process: String,
}

impl WindowIdentity {
    fn is_valid(&self) -> bool {
        self.handle != 0 && self.process_id != 0 && self.started != 0
    }
    /// A game may replace its window; it is still the same game while the process instance is.
    pub fn same_process(&self, other: &Self) -> bool {
        self.is_valid()
            && other.is_valid()
            && self.process_id == other.process_id
            && self.started == other.started
            && self.process.eq_ignore_ascii_case(&other.process)
    }
    pub fn same_window(&self, other: &Self) -> bool {
        self.handle == other.handle && self.same_process(other)
    }
}

pub fn is_steam_overlay(process: &str) -> bool {
    process.eq_ignore_ascii_case("GameOverlayUI") || process.eq_ignore_ascii_case("GameOverlayUI64")
}

fn is_rockstar_launcher(process: &str) -> bool {
    ["PlayRDR2", "Launcher", "LauncherPatcher", "SocialClubHelper"].iter().any(|n| process.eq_ignore_ascii_case(n))
}

/// The program that has to be looked for when this one is in front: a launcher that stays above its game.
pub fn game_behind(process: &str) -> Option<&'static str> {
    is_rockstar_launcher(process).then_some("RDR2")
}

/// The window to return to: the one in front, or the game behind a launcher that is above it.
pub fn resume_target(windows: &[WindowIdentity], foreground: isize, own_process: u32) -> Option<WindowIdentity> {
    let candidates = || windows.iter().filter(|w| w.is_valid() && w.process_id != own_process && !is_steam_overlay(&w.process));
    let front = candidates().find(|w| w.handle == foreground)?;
    match game_behind(&front.process) {
        Some(game) => candidates().find(|w| w.process.eq_ignore_ascii_case(game)),
        None => Some(front),
    }
    .cloned()
}
