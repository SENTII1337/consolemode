//! Windows settings a session borrows: HDR, variable refresh rate, the power plan and quiet
//! notifications. The old value is on disk before the new one is set. It is only put back while the
//! setting still holds what the session gave it, so a later choice of the user's always wins.

use std::path::{Path, PathBuf};
use std::time::Duration;

use serde::{Deserialize, Serialize, de::DeserializeOwned};

use crate::audio::{AudioPort, Roles, apply_roles};
use crate::display::{Screen, same};
use crate::game_screen::{Displays, Hdr};
use crate::storage::{self, STATE_LIMIT};
use crate::waiting::{Looks, Time};

fn read_backup<T: DeserializeOwned>(file: &Path) -> Result<Option<T>, String> {
    match storage::read_text(file, STATE_LIMIT) {
        Ok(text) => serde_json::from_str(&text).map(Some).map_err(|e| format!("cópia inválida: {e}")),
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(None),
        Err(e) => Err(format!("cópia ilegível: {e}")),
    }
}

/// Never replaces a backup that is already there: it holds the value from before.
fn write_backup(file: &Path, backup: &impl Serialize) -> Result<(), String> {
    let text = serde_json::to_string_pretty(backup).map_err(|e| e.to_string())?;
    storage::write_new(file, text.as_bytes(), true).map_err(|e| format!("cópia não gravada: {e}"))
}

fn forget(file: &Path) -> Result<(), String> {
    storage::remove(file).map_err(|e| format!("cópia não removida: {e}"))
}

// ── HDR ────────────────────────────────────────────────────────────────────────────────────────

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
struct HdrBackup {
    owner: String,
    device_path: String,
    enabled: bool,
}

const HDR_OWNER: &str = "ConsoleMode.HDR.v1";

/// HDR of the console screen.
pub struct HdrSession {
    file: PathBuf,
}

impl HdrSession {
    pub fn new(folder: &Path) -> Self {
        Self { file: folder.join("hdr_backup.json") }
    }

    pub fn pending(&self) -> bool {
        self.file.exists()
    }

    /// Turns HDR on or off for this session and confirms it. A change back to the first value ends the loan.
    pub fn set(&self, d: &dyn Displays, screen: &Screen, on: bool, time: &dyn Time) -> Result<(), String> {
        let target = find(&d.screens(), |s| same(&s.name, &screen.name) && same(&s.device_path, &screen.device_path))?;
        let current = read_hdr(d, &target)?;
        let backup = self.backup()?;
        if backup.as_ref().is_some_and(|b| !same(&b.device_path, &target.device_path)) {
            return Err("a tela de jogo mudou durante a sessão".into());
        }
        if current != on {
            if backup.is_none() {
                write_backup(
                    &self.file,
                    &HdrBackup { owner: HDR_OWNER.into(), device_path: target.device_path.clone(), enabled: current },
                )?;
            }
            write_hdr(d, &target, on, time)?;
        }
        if backup.map_or(current, |b| b.enabled) == on { forget(&self.file) } else { Ok(()) }
    }

    pub fn restore(&self, d: &dyn Displays, time: &dyn Time) -> Result<(), String> {
        let Some(backup) = self.backup()? else { return Ok(()) };
        let target = find(&d.screens(), |s| same(&s.device_path, &backup.device_path))?;
        if read_hdr(d, &target)? != backup.enabled {
            write_hdr(d, &target, backup.enabled, time)?;
        }
        forget(&self.file)
    }

    fn backup(&self) -> Result<Option<HdrBackup>, String> {
        match read_backup::<HdrBackup>(&self.file)? {
            Some(b) if b.owner != HDR_OWNER || b.device_path.trim().is_empty() => Err("cópia de HDR inválida".into()),
            other => Ok(other),
        }
    }
}

/// The one active screen that matches. A mirrored output stands for several, and guessing one would
/// change the wrong screen.
fn find(screens: &[Screen], matches: impl Fn(&Screen) -> bool) -> Result<Screen, String> {
    let active: Vec<&Screen> = screens.iter().filter(|s| s.active && !s.device_path.is_empty()).collect();
    active
        .iter()
        .find(|s| matches(s))
        .filter(|t| {
            active.iter().filter(|s| same(&s.name, &t.name)).count() == 1
                && active.iter().filter(|s| same(&s.device_path, &t.device_path)).count() == 1
        })
        .map(|s| (*s).clone())
        .ok_or_else(|| "tela de HDR ausente ou ambígua".into())
}

fn read_hdr(d: &dyn Displays, screen: &Screen) -> Result<bool, String> {
    match d.hdr(&screen.name, &screen.device_path) {
        Hdr::On => Ok(true),
        Hdr::Off => Ok(false),
        Hdr::Unsupported => Err("a tela não oferece HDR".into()),
        Hdr::Unknown => Err("estado do HDR indisponível".into()),
    }
}

/// Changes HDR and waits until Windows reports it; some drivers pass through another state first.
pub fn write_hdr(d: &dyn Displays, screen: &Screen, on: bool, time: &dyn Time) -> Result<(), String> {
    let code = d.set_hdr(&screen.name, &screen.device_path, on);
    if code != 0 {
        return Err(format!("HDR recusado (código {code})"));
    }
    let mut looks = Looks::new(time, Duration::from_millis(600));
    loop {
        if read_hdr(d, screen) == Ok(on) {
            return Ok(());
        }
        if looks.again() != Ok(true) {
            return Err("mudança de HDR não confirmada".into());
        }
    }
}

// ── an output that is away ─────────────────────────────────────────────────────────────────────

/// The sound output from before may be gone when the desktop comes back: a headset switches itself off, say.
/// That is no reason to stop anyone. It is chosen again as soon as it is there, unless another one was
/// chosen meanwhile.
pub struct LateSound {
    file: PathBuf,
}

#[derive(Serialize, Deserialize)]
struct Late {
    wanted: Roles,
    /// What Windows used in their place.
    left: Roles,
}

impl LateSound {
    pub fn new(folder: &Path) -> Self {
        Self { file: folder.join("sound_backup.json") }
    }

    pub fn pending(&self) -> bool {
        self.file.exists()
    }

    /// One that is still open from an earlier session stays: it holds the user's own choice.
    pub fn keep(&self, wanted: Roles, left: Roles) -> Result<(), String> {
        if self.pending() { Ok(()) } else { write_backup(&self.file, &Late { wanted, left }) }
    }

    /// Chooses the outputs that are back.
    pub fn settle(&self, audio: &dyn AudioPort) -> Result<(), String> {
        let Ok(Some(late)) = read_backup::<Late>(&self.file) else { return forget(&self.file) };
        let now = audio.inventory().ok_or("saídas de áudio atuais desconhecidas")?;
        let untouched = |role, _: &str| match (late.left.get(role), now.roles.get(role)) {
            (Some(left), Some(current)) => same(left, current) || !now.is_active(left),
            _ => true,
        };
        let open = late.wanted.filter(untouched);
        if !open.filter(|_, id| !now.is_active(id)).is_empty() {
            return Ok(());
        }
        apply_roles(audio, &open)?;
        forget(&self.file)
    }
}

// ── settings that are one text ─────────────────────────────────────────────────────────────────

/// A Windows setting kept as text. None: the value doesn't exist.
pub trait TextSetting {
    fn read(&self) -> Result<Option<String>, String>;
    /// Writes `next` only while the setting still is `expected`.
    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String>;
}

// ── variable refresh rate ──────────────────────────────────────────────────────────────────────

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
struct VrrBackup {
    owner: String,
    /// What the flag was: 1 = the whole value was missing, 2 = only the flag was, 3 = off.
    state: u8,
}

const VRR_OWNER: &str = "ConsoleMode.VRR.v1";
const VRR_FLAG: &str = "VRROptimizeEnable";

/// One `name=value;` field of the DirectX preferences.
struct Flag {
    start: usize,
    end: usize,
    digit: usize,
    on: bool,
}

fn vrr_flag(text: &str) -> Result<Option<Flag>, String> {
    let (mut found, mut start) = (None, 0);
    while start < text.len() {
        let end = text[start..].find(';').map_or(text.len(), |i| start + i);
        let field = &text[start..end];
        let (name, value) = field.split_once('=').unwrap_or((field, ""));
        if name.trim().eq_ignore_ascii_case(VRR_FLAG) {
            if found.is_some() || !matches!(value.trim(), "0" | "1") {
                return Err("opção de VRR ambígua".into());
            }
            found =
                Some(Flag { start, end: (end + 1).min(text.len()), digit: start + field.trim_end().len() - 1, on: value.trim() == "1" });
        }
        start = end + 1;
    }
    Ok(found)
}

fn with_digit(text: &str, flag: &Flag, digit: &str) -> String {
    format!("{}{digit}{}", &text[..flag.digit], &text[flag.digit + 1..])
}

/// Windows' "Variable refresh rate" for games that don't ask for it themselves.
pub struct VrrSession {
    file: PathBuf,
}

impl VrrSession {
    pub fn new(folder: &Path) -> Self {
        Self { file: folder.join("vrr_backup.json") }
    }

    pub fn pending(&self) -> bool {
        self.file.exists()
    }

    pub fn enable(&self, setting: &dyn TextSetting) -> Result<(), String> {
        self.restore(setting)?;
        let current = setting.read()?;
        let text = current.as_deref().unwrap_or("");
        let flag = vrr_flag(text)?;
        if flag.as_ref().is_some_and(|f| f.on) {
            return Ok(());
        }
        let (state, next) = match &flag {
            Some(flag) => (3, with_digit(text, flag, "1")),
            None => (if current.is_none() { 1 } else { 2 }, format!("{VRR_FLAG}=1;{text}")),
        };
        write_backup(&self.file, &VrrBackup { owner: VRR_OWNER.into(), state })?;
        setting.replace(current.as_deref(), Some(&next))?;
        if vrr_flag(&setting.read()?.unwrap_or_default())?.is_some_and(|f| f.on) { Ok(()) } else { Err("VRR não confirmado".into()) }
    }

    pub fn restore(&self, setting: &dyn TextSetting) -> Result<(), String> {
        let Some(backup) = read_backup::<VrrBackup>(&self.file)? else { return Ok(()) };
        if backup.owner != VRR_OWNER || !(1..=3).contains(&backup.state) {
            return Err("cópia de VRR inválida".into());
        }
        let current = setting.read()?;
        let text = current.as_deref().unwrap_or("");
        // off by now: the user or another program decided since
        if let Some(flag) = vrr_flag(text)?.filter(|f| f.on) {
            let next =
                if backup.state == 3 { with_digit(text, &flag, "0") } else { format!("{}{}", &text[..flag.start], &text[flag.end..]) };
            let next = (backup.state != 1 || !next.is_empty()).then_some(next);
            setting.replace(current.as_deref(), next.as_deref())?;
            if setting.read()? != next {
                return Err("restauração de VRR não confirmada".into());
            }
        }
        forget(&self.file)
    }
}

// ── power plan ─────────────────────────────────────────────────────────────────────────────────

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
struct PlanBackup {
    original: String,
    applied: String,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct PowerPlan {
    /// GUID in lower case, without braces.
    pub id: String,
    pub name: String,
}

pub trait PowerPlans: TextSetting {
    /// Every plan on this PC, as Windows names them.
    fn plans(&self) -> Vec<PowerPlan>;
}

pub struct PowerSession {
    file: PathBuf,
}

impl PowerSession {
    pub fn new(folder: &Path) -> Self {
        Self { file: folder.join("power-plan.json") }
    }

    pub fn pending(&self) -> bool {
        self.file.exists()
    }

    pub fn begin(&self, plans: &dyn PowerPlans, requested: &str) -> Result<(), String> {
        let known = plans.plans();
        let known = |id: &str| known.iter().any(|p| same(&p.id, id));
        if self.pending() {
            return Err("plano anterior ainda não devolvido".into());
        }
        let active = plans.read()?.filter(|a| known(a)).ok_or("plano atual desconhecido")?;
        if !known(requested) {
            return Err("o plano escolhido não existe mais".into());
        }
        if same(&active, requested) {
            return Ok(());
        }
        write_backup(&self.file, &PlanBackup { original: active.clone(), applied: requested.to_lowercase() })?;
        if let Err(e) = plans.replace(Some(&active), Some(requested)) {
            forget(&self.file)?;
            return Err(e);
        }
        // an answer that can't be read keeps the backup: the change may have happened
        if plans.read()?.is_some_and(|a| same(&a, requested)) { Ok(()) } else { Err("plano de energia não confirmado".into()) }
    }

    pub fn restore(&self, plans: &dyn PowerPlans) -> Result<(), String> {
        let Some(backup) = read_backup::<PlanBackup>(&self.file)? else { return Ok(()) };
        if backup.original.is_empty() || same(&backup.original, &backup.applied) {
            return Err("cópia do plano de energia inválida".into());
        }
        let now = plans.read()?.ok_or("plano atual desconhecido")?;
        if same(&now, &backup.applied) {
            plans.replace(Some(&now), Some(&backup.original))?;
            if !plans.read()?.is_some_and(|a| same(&a, &backup.original)) {
                return Err("o plano anterior não foi confirmado".into());
            }
        }
        forget(&self.file)
    }
}

// ── quiet notifications ────────────────────────────────────────────────────────────────────────

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
struct QuietBackup {
    version: u32,
    owner: String,
    original_profile: String,
    applied_profile: String,
}

const QUIET_OWNER: &str = "ConsoleMode.FocusMode";
const ALARMS_ONLY: &str = "Microsoft.QuietHoursProfile.AlarmsOnly";
const PROFILES: [&str; 3] = ["Microsoft.QuietHoursProfile.Unrestricted", "Microsoft.QuietHoursProfile.PriorityOnly", ALARMS_ONLY];

/// "Do not disturb" at its quietest, so nothing pops up over a game.
pub struct QuietSession {
    file: PathBuf,
}

impl QuietSession {
    pub fn new(folder: &Path) -> Self {
        Self { file: folder.join("focus_mode_backup.json") }
    }

    pub fn pending(&self) -> bool {
        self.file.exists()
    }

    fn profile(setting: &dyn TextSetting) -> Result<String, String> {
        setting.read()?.filter(|p| PROFILES.contains(&p.as_str())).ok_or_else(|| "perfil de notificações desconhecido".into())
    }

    pub fn begin(&self, setting: &dyn TextSetting) -> Result<(), String> {
        self.restore(setting)?;
        let original = Self::profile(setting)?;
        if original == ALARMS_ONLY {
            return Ok(());
        }
        write_backup(
            &self.file,
            &QuietBackup { version: 1, owner: QUIET_OWNER.into(), original_profile: original.clone(), applied_profile: ALARMS_ONLY.into() },
        )?;
        let changed = setting.replace(Some(&original), Some(ALARMS_ONLY)).and_then(|()| Self::profile(setting));
        if changed.as_deref() == Ok(ALARMS_ONLY) {
            return Ok(());
        }
        // a call that failed can still have changed it
        let _ = self.restore(setting);
        Err(changed.err().unwrap_or_else(|| "modo silencioso não confirmado".into()))
    }

    pub fn restore(&self, setting: &dyn TextSetting) -> Result<(), String> {
        let Some(backup) = read_backup::<QuietBackup>(&self.file)? else { return Ok(()) };
        let valid = backup.version == 1
            && backup.owner == QUIET_OWNER
            && backup.applied_profile == ALARMS_ONLY
            && PROFILES[..2].contains(&backup.original_profile.as_str());
        if !valid {
            return Err("cópia das notificações inválida".into());
        }
        if Self::profile(setting)? == ALARMS_ONLY {
            setting.replace(Some(ALARMS_ONLY), Some(&backup.original_profile))?;
            if Self::profile(setting)? != backup.original_profile {
                return Err("notificações não confirmadas".into());
            }
        }
        forget(&self.file)
    }
}

// ── frame limit ────────────────────────────────────────────────────────────────────────────────

/// RTSS' global frame limit.
pub trait FrameLimiter {
    /// The limit, and whether it is on.
    fn read(&self) -> Result<(u32, bool), String>;
    fn set_limit(&self, fps: u32) -> Result<(), String>;
    fn set_enabled(&self, on: bool) -> Result<(), String>;
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
struct LimitBackup {
    framerate_limit: u32,
    limiter_enabled: bool,
    /// Ties the receipt to the backup it belongs to.
    #[serde(default)]
    saved_at: String,
}

impl LimitBackup {
    fn holds(&self, (limit, on): (u32, bool)) -> bool {
        (self.framerate_limit, self.limiter_enabled) == (limit, on)
    }
}

/// The user's own limit is kept in `backup_rtss_fps.json`. Two values have to change, so a second file,
/// the receipt, says what was set once both were confirmed; without it the backup is what counts.
pub struct LimitSession {
    file: PathBuf,
    receipt: PathBuf,
}

impl LimitSession {
    pub fn new(folder: &Path) -> Self {
        let file = folder.join("backup_rtss_fps.json");
        Self { receipt: folder.join("backup_rtss_fps.json.applied"), file }
    }

    pub fn pending(&self) -> bool {
        self.file.exists()
    }

    /// Sets a limit for the session (0: none). False: the user changed RTSS meanwhile, and `keep_theirs`
    /// leaves that alone. `now` is a time stamp.
    pub fn set(&self, rtss: &dyn FrameLimiter, fps: u32, keep_theirs: bool, now: &str) -> Result<bool, String> {
        let current = rtss.read()?;
        let mut backup = read_backup::<LimitBackup>(&self.file)?;
        if let Some(saved) = &backup
            && self.changed_by_user(saved, current)?
        {
            self.release()?;
            if keep_theirs {
                return Ok(false);
            }
            backup = None;
        }
        let backup = match backup {
            Some(backup) => backup,
            None => {
                forget(&self.receipt)?;
                let backup = LimitBackup { framerate_limit: current.0, limiter_enabled: current.1, saved_at: now.into() };
                write_backup(&self.file, &backup)?;
                backup
            }
        };
        forget(&self.receipt)?;
        if fps > 0 {
            rtss.set_limit(fps)?;
        }
        rtss.set_enabled(fps > 0)?;
        let wanted = (if fps > 0 { fps } else { current.0 }, fps > 0);
        if rtss.read()? != wanted {
            return Err("o RTSS não confirmou o limite".into());
        }
        write_backup(&self.receipt, &LimitBackup { framerate_limit: wanted.0, limiter_enabled: wanted.1, saved_at: backup.saved_at })?;
        Ok(true)
    }

    pub fn restore(&self, rtss: &dyn FrameLimiter) -> Result<(), String> {
        let Some(backup) = read_backup::<LimitBackup>(&self.file)? else { return Ok(()) };
        let current = rtss.read()?;
        if !self.changed_by_user(&backup, current)? {
            forget(&self.receipt)?;
            rtss.set_limit(backup.framerate_limit)?;
            rtss.set_enabled(backup.limiter_enabled)?;
            if !backup.holds(rtss.read()?) {
                return Err("o RTSS não confirmou os valores originais".into());
            }
        }
        self.release()
    }

    fn changed_by_user(&self, backup: &LimitBackup, current: (u32, bool)) -> Result<bool, String> {
        match read_backup::<LimitBackup>(&self.receipt)? {
            None => Ok(false),
            Some(applied) if applied.saved_at != backup.saved_at => Err("registro do limite de FPS inválido".into()),
            Some(applied) => Ok(!applied.holds(current)),
        }
    }

    fn release(&self) -> Result<(), String> {
        forget(&self.file)?;
        forget(&self.receipt)
    }
}
