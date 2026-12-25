//! What a session opens: which launchers exist, how a custom program is started, and when closing it
//! means the session is over. Finding and starting them is `cm_platform::launchers`.

use std::collections::{HashSet, VecDeque};
use std::path::{Path, PathBuf};
use std::time::Duration;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};

pub const BIG_PICTURE: &str = "bigPicture";
pub const PLAYNITE: &str = "playnite";
pub const XBOX: &str = "xboxMode";
pub const CUSTOM: &str = "customApp";
/// No launcher: Console Mode's own Home stays on the console screen and opens them from there.
pub const MENU: &str = "consoleMenu";

/// A launcher the user can pick. The text form is what the settings file and commands use.
#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub enum LauncherId {
    BigPicture,
    Playnite,
    Xbox,
    Store(Store),
    /// One of the user's own programs, by its id in the settings.
    Custom(String),
    Menu,
}

/// Store clients. They have no full-screen mode of their own, so they open maximized on the console
/// screen, with the controller moving the pointer while they are in front.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum Store {
    Epic,
    Gog,
    Ea,
    Ubisoft,
    BattleNet,
    Rockstar,
}

impl Store {
    pub const ALL: [Store; 6] = [Store::Epic, Store::Gog, Store::Ea, Store::Ubisoft, Store::BattleNet, Store::Rockstar];

    pub fn key(self) -> &'static str {
        match self {
            Store::Epic => "epic",
            Store::Gog => "gogGalaxy",
            Store::Ea => "eaApp",
            Store::Ubisoft => "ubisoftConnect",
            Store::BattleNet => "battleNet",
            Store::Rockstar => "rockstar",
        }
    }

    /// Brand names, the same in every language.
    pub fn name(self) -> &'static str {
        match self {
            Store::Epic => "Epic Games",
            Store::Gog => "GOG Galaxy",
            Store::Ea => "EA app",
            Store::Ubisoft => "Ubisoft Connect",
            Store::BattleNet => "Battle.net",
            Store::Rockstar => "Rockstar Games",
        }
    }

    /// The processes that own the client's window, the main one first.
    pub fn processes(self) -> &'static [&'static str] {
        match self {
            Store::Epic => &["EpicGamesLauncher"],
            Store::Gog => &["GalaxyClient"],
            Store::Ea => &["EADesktop"],
            Store::Ubisoft => &["upc", "UbisoftConnect"],
            Store::BattleNet => &["Battle.net"],
            Store::Rockstar => &["Launcher", "RockstarService", "LauncherPatcher"],
        }
    }

    /// Whether a running program is this client. Some have everyday names ("Launcher"), so it also has to
    /// run from the client's folder.
    pub fn owns_image(self, folder: &Path, image: &str) -> bool {
        let (image, name) = (image.to_lowercase(), file_stem(image));
        let folder = folder.to_string_lossy().trim_end_matches('\\').to_lowercase();
        self.processes().iter().any(|p| p.eq_ignore_ascii_case(&name))
            && image.strip_prefix(&folder).is_some_and(|rest| rest.starts_with('\\'))
    }
}

impl LauncherId {
    /// Everything that comes with Console Mode, in the order the pickers show it.
    pub const BUILT_IN: [LauncherId; 9] = [
        LauncherId::BigPicture,
        LauncherId::Playnite,
        LauncherId::Xbox,
        LauncherId::Store(Store::Epic),
        LauncherId::Store(Store::Gog),
        LauncherId::Store(Store::Ea),
        LauncherId::Store(Store::Ubisoft),
        LauncherId::Store(Store::BattleNet),
        LauncherId::Store(Store::Rockstar),
    ];

    pub fn key(&self) -> String {
        match self {
            LauncherId::BigPicture => BIG_PICTURE.into(),
            LauncherId::Playnite => PLAYNITE.into(),
            LauncherId::Xbox => XBOX.into(),
            LauncherId::Menu => MENU.into(),
            LauncherId::Store(s) => s.key().into(),
            LauncherId::Custom(id) => format!("{CUSTOM}:{id}"),
        }
    }

    pub fn parse(key: &str) -> Option<Self> {
        Some(match key {
            BIG_PICTURE => LauncherId::BigPicture,
            PLAYNITE => LauncherId::Playnite,
            XBOX => LauncherId::Xbox,
            MENU => LauncherId::Menu,
            _ => match key.strip_prefix(CUSTOM).and_then(|k| k.strip_prefix(':')) {
                Some(id) if !id.is_empty() => LauncherId::Custom(id.to_string()),
                Some(_) => return None,
                None => LauncherId::Store(Store::ALL.into_iter().find(|s| s.key() == key)?),
            },
        })
    }

    /// The value 1.x keeps in `fullscreenMode`. It has no word for the store clients, so it gets the
    /// mode that opens its own Home and still works there.
    pub fn legacy_mode(&self) -> &'static str {
        match self {
            LauncherId::BigPicture => BIG_PICTURE,
            LauncherId::Playnite => PLAYNITE,
            LauncherId::Xbox => XBOX,
            LauncherId::Custom(_) => CUSTOM,
            LauncherId::Store(_) | LauncherId::Menu => MENU,
        }
    }
}

// ── custom programs ────────────────────────────────────────────────────────────────────────────

/// A program the user added as a launcher.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct CustomApp {
    pub id: String,
    pub path: String,
    pub arguments: String,
    pub working_directory: String,
    pub name: String,
    pub launcher_mouse: bool,
    /// Process that keeps the session going when it isn't the program itself.
    pub watch_process: String,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

impl CustomApp {
    pub fn title(&self) -> String {
        if self.name.trim().is_empty() { file_stem(&self.path) } else { self.name.trim().to_string() }
    }
}

pub fn clean_path(path: &str) -> &str {
    path.trim().trim_matches('"').trim()
}

/// `C:\Games\RetroArch.exe` to `RetroArch`: how processes are named and compared.
pub fn file_stem(path_or_name: &str) -> String {
    let file = clean_path(path_or_name).rsplit(['\\', '/']).next().unwrap_or("");
    match file.len().checked_sub(4).and_then(|at| file.is_char_boundary(at).then(|| file.split_at(at))) {
        Some((stem, ext)) if ext.eq_ignore_ascii_case(".exe") => stem.trim().to_string(),
        _ => file.trim().to_string(),
    }
}

pub fn next_custom_id(apps: &[CustomApp]) -> String {
    (1u32..).map(|n| n.to_string()).find(|n| apps.iter().all(|a| a.id != *n)).unwrap_or_default()
}

/// What is wrong with a program path, for the message beside the field.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PathProblem {
    Missing,
    NotExe,
    NotFound,
}

/// Checks a program's path. This touches the disk, so it belongs on a worker, never in a view.
pub fn check_program(path: &str) -> Result<PathBuf, PathProblem> {
    let clean = clean_path(path);
    if clean.is_empty() {
        return Err(PathProblem::Missing);
    }
    if !clean.to_ascii_lowercase().ends_with(".exe") {
        return Err(PathProblem::NotExe);
    }
    let path = PathBuf::from(clean);
    if path.is_file() { Ok(path) } else { Err(PathProblem::NotFound) }
}

/// Why a launcher didn't open.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum LaunchError {
    NotInstalled,
    Program(PathProblem),
    /// The user said no when Windows asked for an administrator.
    Refused,
    Failed(String),
}

/// Longest argument text accepted from settings or a shortcut.
pub const MAX_ARGUMENTS: usize = 8192;

/// A checked way to start one program: an existing .exe, its arguments kept separate, and the folder it
/// runs in (emulators look for their files there). Nothing is ever passed to a shell.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct LaunchRecipe {
    pub program: PathBuf,
    pub arguments: String,
    pub folder: PathBuf,
}

impl LaunchRecipe {
    /// `program` and `folder` already have environment variables expanded.
    pub fn new(program: &str, arguments: &str, folder: &str) -> Result<Self, PathProblem> {
        let program = check_program(program)?;
        if !program.is_absolute() {
            return Err(PathProblem::NotFound);
        }
        let base = program.parent().map(Path::to_path_buf).unwrap_or_default();
        let folder = match clean_path(folder) {
            "" => base,
            f => base.join(f),
        };
        if !folder.is_dir() || arguments.contains('\0') || arguments.len() > MAX_ARGUMENTS {
            return Err(PathProblem::NotFound);
        }
        Ok(Self { program, arguments: arguments.trim().to_string(), folder })
    }
}

// ── when the session is over ───────────────────────────────────────────────────────────────────

/// Playnite may run this long without its big window before the session ends: it swaps a loading
/// window for the main one on slow starts.
pub const PLAYNITE_WINDOW_GRACE: Duration = Duration::from_secs(20);

/// `put_away`: its window exists but is hidden or minimized, which Playnite does while a game runs.
pub fn playnite_exited(running: bool, showing: bool, put_away: bool, missing_for: Option<Duration>) -> bool {
    !running || (!showing && !put_away && missing_for.is_some_and(|d| d >= PLAYNITE_WINDOW_GRACE))
}

/// One missing sample is often just Steam recreating the window.
pub fn big_picture_exited(appeared: bool, absent_samples: u32) -> bool {
    appeared && absent_samples >= 2
}

/// Between two looks at a launcher or a game that is up. Windows announces what matters, so this is for
/// what it doesn't: a launcher that closes behind the game.
pub const STEADY: Duration = Duration::from_secs(8);
/// How long a watched program may be gone before the session ends (restarts and hand-offs).
pub const EXIT_GRACE: Duration = Duration::from_secs(8);
/// How long to wait for a program or launcher to show up at all.
pub const APPEAR_TIMEOUT: Duration = Duration::from_secs(90);

pub fn program_exited(appeared: bool, running: bool, gone_for: Option<Duration>) -> bool {
    appeared && !running && gone_for.is_some_and(|d| d >= EXIT_GRACE)
}

/// A launcher that died before it had a window. Slow updates and hand-offs are allowed for, then two
/// samples without its process are needed.
pub fn lost_before_window(appeared: bool, waited: Duration, absent_samples: u32) -> bool {
    !appeared && waited >= APPEAR_TIMEOUT && absent_samples >= 2
}

/// What one look at the launcher found.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Look {
    pub running: bool,
    /// Its main window, while it is on screen.
    pub window: Option<isize>,
    /// Hidden or minimized on purpose, which launchers do while a game runs.
    pub put_away: bool,
}

/// How closing a launcher is recognized.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ExitRule {
    /// Its window is what counts: Steam keeps running after Big Picture closes.
    Window,
    Playnite,
    /// Its process is what counts. Store clients hide in the tray while their game runs, so a missing
    /// window says nothing.
    Process,
    /// Windows doesn't say. The session stays open until the user ends it.
    Unknown,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Change {
    None,
    Appeared,
    /// The user closed it: the session goes back to where it came from.
    Ended,
    /// It never showed up and isn't running any more.
    Lost,
    /// It is taking longer than expected; reported once, and the session stays open.
    Overdue,
}

/// Follows one launcher from its start to its end.
pub struct Presence {
    rule: ExitRule,
    started: Duration,
    appeared: bool,
    absent: u32,
    /// The last look that counted as one without it.
    missed: Option<Duration>,
    missing_since: Option<Duration>,
    overdue: bool,
}

impl Presence {
    /// Windows' notices can cause several looks within a moment. Closer together than this, they are one.
    const ONE_LOOK: Duration = Duration::from_millis(900);

    pub fn new(rule: ExitRule, started: Duration) -> Self {
        Self { rule, started, appeared: false, absent: 0, missed: None, missing_since: None, overdue: false }
    }

    fn miss(&mut self, now: Duration) {
        if self.missed.is_none_or(|at| now.saturating_sub(at) >= Self::ONE_LOOK) {
            (self.missed, self.absent) = (Some(now), self.absent + 1);
        }
    }

    pub fn appeared(&self) -> bool {
        self.appeared
    }

    /// Gone for a moment, which may still be a restart.
    pub fn is_missing(&self) -> bool {
        self.missing_since.is_some()
    }

    pub fn note(&mut self, look: Look, now: Duration) -> Change {
        let here = match self.rule {
            ExitRule::Window | ExitRule::Playnite => look.window.is_some(),
            ExitRule::Process | ExitRule::Unknown => look.running,
        };
        if here {
            (self.absent, self.missed, self.missing_since) = (0, None, None);
        }
        if !self.appeared {
            if here {
                self.appeared = true;
                return Change::Appeared;
            }
            let waited = now.saturating_sub(self.started);
            // Unknown programs may legitimately take their time; a launcher without a process is gone
            if look.running {
                (self.absent, self.missed) = (0, None);
            } else {
                self.miss(now);
            }
            if matches!(self.rule, ExitRule::Window | ExitRule::Playnite) && lost_before_window(false, waited, self.absent) {
                return Change::Lost;
            }
            if waited >= APPEAR_TIMEOUT && !self.overdue {
                self.overdue = true;
                return Change::Overdue;
            }
            return Change::None;
        }
        if here {
            return Change::None;
        }
        self.miss(now);
        let missing = if look.put_away {
            self.missing_since = None;
            None
        } else {
            Some(now.saturating_sub(*self.missing_since.get_or_insert(now)))
        };
        let ended = match self.rule {
            ExitRule::Window => big_picture_exited(true, self.absent),
            ExitRule::Playnite => playnite_exited(look.running, false, look.put_away, missing),
            ExitRule::Process => program_exited(true, false, missing),
            ExitRule::Unknown => false,
        };
        if ended { Change::Ended } else { Change::None }
    }

    /// How long to wait before the next look when Windows announces nothing until then. It says when
    /// another window comes to the front, which is what a launcher that opens or closes brings about.
    pub fn poll_after(&self) -> Duration {
        match (self.rule, self.appeared) {
            (ExitRule::Window | ExitRule::Playnite | ExitRule::Process, true) if self.absent > 0 => Duration::from_secs(1),
            (_, true) => STEADY,
            (_, false) if self.overdue => Duration::from_secs(5),
            (_, false) => Duration::from_millis(1500),
        }
    }
}

// ── following a program ────────────────────────────────────────────────────────────────────────

/// One process, held open so its id can't be reused while it is watched.
pub trait WatchedProcess {
    fn id(&self) -> u32;
    /// Creation time; 0 when unknown.
    fn created(&self) -> u64;
    fn image(&self) -> String;
    fn running(&self) -> bool;
}

/// What the watch needs from Windows.
pub trait ProcessSource {
    type Process: WatchedProcess;
    /// Processes with this name in this Windows session.
    fn ids(&self, name: &str) -> Vec<u32>;
    fn open(&self, id: u32) -> Option<Self::Process>;
    /// (id, parent id, name) of every process.
    fn tree(&self) -> Vec<(u32, u32, String)>;
}

/// The program a launched stub handed over to: its only living descendant that isn't a console helper.
/// Two candidates are ambiguous, and a parent that still lives has handed nothing over.
pub fn hand_off_target(processes: &[(u32, u32, String)], launched: u32) -> Option<(u32, String)> {
    const HELPERS: [&str; 3] = ["conhost", "cmd", "werfault"];
    if launched == 0 || processes.iter().any(|(pid, ..)| *pid == launched) {
        return None;
    }
    let mut seen = HashSet::from([launched]);
    let mut frontier = VecDeque::from([launched]);
    let mut target = None;
    while let Some(parent) = frontier.pop_front() {
        for (pid, ppid, name) in processes {
            if *ppid != parent || *pid == parent || *pid == 0 || !seen.insert(*pid) {
                continue;
            }
            let name = file_stem(name);
            if HELPERS.contains(&name.to_lowercase().as_str()) {
                frontier.push_back(*pid);
            } else if name.is_empty() {
                continue;
            } else if target.is_some() {
                return None;
            } else {
                target = Some((*pid, name));
            }
        }
    }
    target
}

/// Follows one launched program. A healthy process needs no scans at all; names and the process tree
/// are only read while it hasn't appeared or after it is gone.
pub struct ProgramWatch<S: ProcessSource> {
    source: S,
    /// When it was launched, in the same clock as [`WatchedProcess::created`].
    started: u64,
    launch_image: Option<String>,
    /// Exact programs that count (a GOG game started through Galaxy); empty: go by name.
    game_images: Vec<String>,
    image: Option<String>,
    current: Option<S::Process>,
    first_miss: Option<Duration>,
    scans: usize,
}

impl<S: ProcessSource> ProgramWatch<S> {
    const SCAN_AFTER: [u64; 6] = [0, 2, 6, 15, 30, 60];

    pub fn new(source: S, started: u64, launch_image: Option<String>, game_images: Vec<String>) -> Self {
        Self { source, started, launch_image, game_images, image: None, current: None, first_miss: None, scans: 0 }
    }

    pub fn current(&self) -> Option<&S::Process> {
        self.current.as_ref().filter(|p| p.running())
    }

    /// The program itself when it is certain enough to have its own profile: the user named it, or it is
    /// one of the installed game's own files. A launcher or its child alone says nothing about the game.
    pub fn game_image(&self, named_by_user: bool) -> Option<String> {
        let image = self.current()?.image();
        (named_by_user || self.game_images.iter().any(|i| i.eq_ignore_ascii_case(&image))).then_some(image)
    }

    /// Whether the program is running. `preferred`: the process id Windows gave at launch.
    pub fn observe(&mut self, name: &str, preferred: Option<u32>) -> bool {
        if self.current().is_some() {
            return true;
        }
        self.current = None;
        if !self.game_images.is_empty() {
            return self.observe_images();
        }
        let ids = self.source.ids(name);
        if ids.is_empty() {
            return false;
        }
        let id = preferred.filter(|p| ids.contains(p)).or_else(|| (ids.len() == 1).then(|| ids[0]));
        // Several or protected processes keep the session open by name, but never let a window be
        // moved or a profile be applied.
        let Some(candidate) = id.and_then(|id| self.source.open(id).map(|p| (id, p))) else { return true };
        let (id, process) = candidate;
        let wrong_image = self.image.as_ref().is_some_and(|i| !i.eq_ignore_ascii_case(&process.image()));
        // A single-instance program may forward to its older copy: accepted once, and only at the exact path.
        let older = preferred.is_some()
            && process.created() < self.started
            && (self.image.is_some() || !self.launch_image.as_ref().is_some_and(|i| i.eq_ignore_ascii_case(&process.image())));
        if !is_program(&process, id, name) || wrong_image || older {
            return false;
        }
        self.adopt(process);
        true
    }

    fn observe_images(&mut self) -> bool {
        let mut found: Vec<S::Process> = Vec::new();
        for image in &self.game_images {
            for id in self.source.ids(&file_stem(image)) {
                if found.iter().any(|p| p.id() == id) {
                    continue;
                }
                let Some(p) = self.source.open(id) else { continue };
                let known = self.game_images.iter().any(|i| i.eq_ignore_ascii_case(&p.image()))
                    && self.image.as_ref().is_none_or(|i| i.eq_ignore_ascii_case(&p.image()));
                if known && p.running() && p.created() > 0 {
                    found.push(p);
                }
            }
        }
        if found.len() != 1 {
            return !found.is_empty();
        }
        if let Some(process) = found.pop() {
            self.adopt(process);
        }
        true
    }

    /// Looks for the program a launched stub started, a few times with growing pauses. Returns its name.
    pub fn follow(&mut self, launched: u32, name: &str, now: Duration) -> Option<String> {
        if self.current.is_some() || self.scans == Self::SCAN_AFTER.len() {
            return None;
        }
        let first = *self.first_miss.get_or_insert(now);
        if now.saturating_sub(first) < Duration::from_secs(Self::SCAN_AFTER[self.scans]) {
            return None;
        }
        self.scans += 1;
        let (id, target) = hand_off_target(&self.source.tree(), launched)?;
        if target.eq_ignore_ascii_case(name) {
            return None;
        }
        let process = self.source.open(id)?;
        if !is_program(&process, id, &target) || process.created() < self.started {
            return None;
        }
        self.adopt(process);
        Some(target)
    }

    fn adopt(&mut self, process: S::Process) {
        self.image = Some(process.image());
        self.current = Some(process);
    }
}

fn is_program(process: &impl WatchedProcess, id: u32, name: &str) -> bool {
    process.id() == id && process.created() > 0 && process.running() && file_stem(&process.image()).eq_ignore_ascii_case(name)
}

/// Desktop launchers known to sit in front of a game. Matched by exact name: a game never counts
/// because its name looks similar.
pub fn is_launcher_program(process: &str) -> bool {
    matches!(file_stem(process).to_lowercase().as_str(), "galaxyclient" | "goggalaxy" | "redlauncher" | "redprelauncher" | "launcher")
}

/// The installed game a GOG Galaxy command starts, from the game's own `goggame-*.info`: its primary
/// tasks that exist inside the game folder. Never rewrites the command.
pub fn gog_primary_images(info: &str, root: &Path) -> Vec<PathBuf> {
    let Ok(data) = serde_json::from_str::<Value>(info) else { return Vec::new() };
    let tasks = data.get("playTasks").and_then(Value::as_array).cloned().unwrap_or_default();
    tasks
        .iter()
        .filter(|t| t.get("isPrimary") == Some(&Value::Bool(true)))
        .filter_map(|t| t.get("path")?.as_str().map(|p| p.replace('/', "\\")))
        .filter(|p| !p.split('\\').any(|part| part == "..") && !Path::new(p).is_absolute() && p.to_ascii_lowercase().ends_with(".exe"))
        .map(|p| root.join(p))
        .filter(|p| p.is_file() && !is_launcher_program(&p.to_string_lossy()))
        .collect()
}

/// The game folder in a Galaxy command (`/path="D:\Games\X"`).
pub fn gog_path_argument(arguments: &str) -> Option<String> {
    static PATH: std::sync::LazyLock<regex::Regex> =
        std::sync::LazyLock::new(|| regex::Regex::new(r#"(?i)(?:^|\s)/path(?:=|\s+)(?:"([^"]+)"|(\S+))"#).unwrap());
    let found = PATH.captures(arguments)?;
    found.get(1).or_else(|| found.get(2)).map(|m| m.as_str().to_string())
}
