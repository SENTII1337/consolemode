//! Finds the launchers installed on this PC, starts the chosen one, and watches it. Nothing is assumed
//! about drives or folders: each one is asked for where its installer registered it.

use std::path::{Path, PathBuf};
use std::sync::Arc;
use std::time::Duration;

use cm_core::config::Config;
use cm_core::display::Rect;
use cm_core::launcher::{
    self, CustomApp, ExitRule, LaunchError, LaunchRecipe, LauncherId, Look, PathProblem, ProgramWatch, Store, WatchedProcess, file_stem,
};
use cm_core::launcher_pointer::{PointerProfile, PointerTarget, owns_image};
use cm_core::log;

use crate::processes::{self, ExitNotice, Process, Processes, StartError};
use crate::text::expand;
use crate::windows_list::{self, Sight};
use crate::{registry, steam, xbox};

const PLAYNITE_FULLSCREEN: &str = "Playnite.FullscreenApp.exe";

/// Program Files, in whatever drive and language this Windows has them.
fn program_folders() -> impl Iterator<Item = PathBuf> {
    ["ProgramFiles", "ProgramFiles(x86)"].into_iter().filter_map(std::env::var_os).map(PathBuf::from)
}

fn first_file(candidates: impl IntoIterator<Item = Option<PathBuf>>) -> Option<PathBuf> {
    candidates.into_iter().flatten().find(|p| p.is_file())
}

/// Playnite's full-screen program: the folder or file the user chose, then where it installs itself.
pub fn playnite(chosen: &str) -> Option<PathBuf> {
    let chosen = PathBuf::from(expand(launcher::clean_path(chosen)));
    if chosen.is_absolute() {
        let folder = if chosen.is_dir() { Some(chosen.as_path()) } else { chosen.parent() };
        // the desktop program was chosen: its full-screen sibling is the one to open
        let found = first_file([
            folder.map(|f| f.join(PLAYNITE_FULLSCREEN)),
            Some(chosen.clone()).filter(|p| p.extension().is_some_and(|e| e.eq_ignore_ascii_case("exe"))),
        ]);
        if found.is_some() {
            return found;
        }
    }
    let local = std::env::var_os("LOCALAPPDATA").map(|p| Path::new(&p).join("Playnite"));
    first_file(
        local
            .into_iter()
            .chain(program_folders().map(|p| p.join("Playnite")))
            .chain(registry::uninstall_folder("Playnite_is1"))
            .map(|f| Some(f.join(PLAYNITE_FULLSCREEN))),
    )
}

fn store_program(store: Store) -> Option<PathBuf> {
    let at = |key: &str, value: &str| registry::installed(key, value).map(|p| PathBuf::from(p.trim().trim_matches('"')));
    let inside = |folder: Option<PathBuf>, file: &str| folder.map(|f| f.join(file));
    match store {
        Store::Epic => first_file([
            registry::protocol_program("com.epicgames.launcher"),
            inside(program_folders().nth(1), r"Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe"),
            inside(program_folders().nth(1), r"Epic Games\Launcher\Portal\Binaries\Win32\EpicGamesLauncher.exe"),
        ]),
        Store::Gog => first_file([
            inside(at(r"SOFTWARE\GOG.com\GalaxyClient\paths", "client"), "GalaxyClient.exe"),
            registry::protocol_program("goggalaxy"),
        ]),
        Store::Ea => first_file([
            at(r"SOFTWARE\Electronic Arts\EA Desktop", "LauncherAppPath"),
            at(r"SOFTWARE\Electronic Arts\EA Desktop", "DesktopAppPath"),
            inside(at(r"SOFTWARE\Electronic Arts\EA Desktop", "InstallLocation"), "EADesktop.exe"),
        ]),
        Store::Ubisoft => first_file([
            inside(at(r"SOFTWARE\Ubisoft\Launcher", "InstallDir"), "UbisoftConnect.exe"),
            inside(at(r"SOFTWARE\Ubisoft\Launcher", "InstallDir"), "upc.exe"),
            registry::protocol_program("uplay"),
        ]),
        Store::BattleNet => first_file([
            inside(registry::uninstall_folder("Battle.net"), "Battle.net Launcher.exe"),
            inside(registry::uninstall_folder("Battle.net"), "Battle.net.exe"),
            registry::uninstall_program("Battle.net"),
            registry::protocol_program("battlenet"),
        ]),
        Store::Rockstar => first_file([
            inside(at(r"SOFTWARE\Rockstar Games\Launcher", "InstallFolder"), "Launcher.exe"),
            registry::uninstall_program("Rockstar Games Launcher"),
        ]),
    }
}

/// The program behind a launcher, None when it isn't on this PC. Xbox is a packaged app without one.
pub fn program(id: &LauncherId, config: &Config) -> Option<PathBuf> {
    match id {
        LauncherId::BigPicture => steam::program(),
        LauncherId::Playnite => playnite(&config.playnite_path),
        LauncherId::Store(store) => store_program(*store),
        LauncherId::Custom(id) => launcher::check_program(&expand(&config.custom_app(id)?.path)).ok(),
        LauncherId::Xbox | LauncherId::Menu => None,
    }
}

pub fn is_available(id: &LauncherId, config: &Config) -> bool {
    match id {
        LauncherId::Menu => true,
        LauncherId::Xbox => xbox::is_installed(),
        _ => program(id, config).is_some(),
    }
}

/// Every launcher found here, the user's own programs included. Reads the disk and the registry, so it
/// runs on a worker.
pub fn discover(config: &Config) -> Vec<(LauncherId, Option<PathBuf>)> {
    let custom = config.custom_apps.iter().map(|a| LauncherId::Custom(a.id.clone()));
    LauncherId::BUILT_IN
        .into_iter()
        .filter(|id| is_available(id, config))
        .chain(custom)
        .map(|id| {
            let program = program(&id, config);
            (id, program)
        })
        .collect()
}

// ── starting ───────────────────────────────────────────────────────────────────────────────────

impl From<StartError> for LaunchError {
    fn from(e: StartError) -> Self {
        match e {
            StartError::Refused => Self::Refused,
            StartError::Failed(why) => Self::Failed(why),
        }
    }
}

/// Builds the way to start a custom program, with this user's environment variables filled in.
pub fn recipe(app: &CustomApp) -> Result<LaunchRecipe, PathProblem> {
    LaunchRecipe::new(&expand(&app.path), &app.arguments, &expand(&app.working_directory))
}

/// Stops a session before anything changes on screen when its launcher can't be opened.
pub fn require(id: &LauncherId, config: &Config) -> Result<(), LaunchError> {
    match id {
        LauncherId::Custom(app) => {
            recipe(config.custom_app(app).ok_or(LaunchError::NotInstalled)?).map(|_| ()).map_err(LaunchError::Program)
        }
        _ if is_available(id, config) => Ok(()),
        _ => Err(LaunchError::NotInstalled),
    }
}

/// How one kind of launcher is recognized while it runs.
enum Kind {
    BigPicture,
    Playnite { window: isize, process: u32, checked_hidden: Option<Duration> },
    Xbox { full_screen: bool },
    Store { store: Store, folder: PathBuf },
    Program { watch: Box<ProgramWatch<Processes>>, name: String, launched: Option<u32>, follow: bool, named: bool },
}

/// A launcher this app started.
pub struct Running {
    kind: Kind,
    pointer: Option<PointerProfile>,
    /// The program whose end is announced.
    exit: Option<(u32, ExitNotice)>,
    ended: Arc<dyn Fn() + Send + Sync>,
}

/// `ended` hears when the program that is watched ends. It must return at once.
pub fn start(id: &LauncherId, config: &Config, ended: Arc<dyn Fn() + Send + Sync>) -> Result<Option<Running>, LaunchError> {
    let mut pointer = None;
    let kind = match id {
        LauncherId::Menu => return Ok(None),
        LauncherId::BigPicture => {
            if steam::program().is_none() {
                return Err(LaunchError::NotInstalled);
            }
            processes::open_address("steam://open/bigpicture")?;
            Kind::BigPicture
        }
        LauncherId::Playnite => {
            let program = playnite(&config.playnite_path).ok_or(LaunchError::NotInstalled)?;
            processes::start(&LaunchRecipe::new(&program.to_string_lossy(), "", "").map_err(LaunchError::Program)?)?;
            Kind::Playnite { window: 0, process: 0, checked_hidden: None }
        }
        LauncherId::Xbox => {
            if !xbox::is_installed() {
                return Err(LaunchError::NotInstalled);
            }
            Kind::Xbox { full_screen: xbox::start().map_err(LaunchError::Failed)? }
        }
        LauncherId::Store(store) => {
            let program = store_program(*store).ok_or(LaunchError::NotInstalled)?;
            let folder = program.parent().map(Path::to_path_buf).unwrap_or_default();
            processes::start(&LaunchRecipe::new(&program.to_string_lossy(), "", "").map_err(LaunchError::Program)?)?;
            Kind::Store { store: *store, folder }
        }
        LauncherId::Custom(id) => {
            let app = config.custom_app(id).ok_or(LaunchError::NotInstalled)?;
            let recipe = recipe(app).map_err(LaunchError::Program)?;
            if app.launcher_mouse {
                pointer = Some(PointerProfile {
                    program: recipe.program.clone(),
                    folder: steam::pointer_folder(&recipe.arguments, &recipe.folder),
                });
            }
            let named = !file_stem(&app.watch_process).is_empty();
            let images = if named { Vec::new() } else { gog_images(&recipe) };
            let started = processes::now();
            let launched = processes::start(&recipe)?;
            let program = recipe.program.to_string_lossy().into_owned();
            Kind::Program {
                name: file_stem(if named { &app.watch_process } else { &program }),
                launched,
                named,
                follow: images.is_empty() && !named,
                watch: Box::new(ProgramWatch::new(Processes, started, Some(program), images)),
            }
        }
    };
    Ok(Some(Running { kind, pointer, exit: None, ended }))
}

/// The game files behind a GOG command, from the `goggame-*.info` in its folder.
fn gog_images(recipe: &LaunchRecipe) -> Vec<String> {
    if !launcher::is_launcher_program(&recipe.program.to_string_lossy()) {
        return Vec::new();
    }
    let named = launcher::gog_path_argument(&recipe.arguments).map(PathBuf::from).filter(|p| steam::is_local(p));
    for root in [Some(recipe.folder.clone()), named].into_iter().flatten().filter(|f| f.is_dir()) {
        let infos: Vec<PathBuf> = std::fs::read_dir(&root)
            .into_iter()
            .flatten()
            .flatten()
            .map(|e| e.path())
            .filter(|p| {
                p.file_name().is_some_and(|n| {
                    let n = n.to_string_lossy().to_lowercase();
                    n.starts_with("goggame-") && n.ends_with(".info")
                })
            })
            .take(4)
            .collect();
        if infos.is_empty() {
            continue;
        }
        // either renderer of the two known releases may be the one that starts
        let known: Vec<PathBuf> = [r"bin\x64\Cyberpunk2077.exe", r"bin\x64\witcher3.exe", r"bin\x64_dx12\witcher3.exe"]
            .iter()
            .map(|p| root.join(p))
            .filter(|p| p.is_file())
            .collect();
        let found = if known.is_empty() {
            infos
                .iter()
                .filter(|p| std::fs::metadata(p).is_ok_and(|m| m.len() <= 1024 * 1024))
                .filter_map(|p| std::fs::read_to_string(p).ok())
                .flat_map(|text| launcher::gog_primary_images(&text, &root))
                .collect()
        } else {
            known
        };
        if !found.is_empty() {
            return found.iter().map(|p| p.to_string_lossy().into_owned()).collect();
        }
    }
    Vec::new()
}

/// The store client's own processes. Some have everyday names ("Launcher"), so they also have to run from
/// the client's folder.
fn store_processes(store: Store, folder: &Path) -> Vec<u32> {
    processes::ids(store.processes())
        .into_iter()
        .filter(|id| Process::open(*id).is_some_and(|p| store.owns_image(folder, &p.image())))
        .collect()
}

impl Running {
    pub fn rule(&self) -> ExitRule {
        match &self.kind {
            Kind::BigPicture => ExitRule::Window,
            Kind::Playnite { .. } => ExitRule::Playnite,
            // Windows only says when the full-screen mode ends; the plain app may close without that meaning much
            Kind::Xbox { full_screen } if *full_screen && xbox::is_active().is_some() => ExitRule::Process,
            Kind::Xbox { .. } => ExitRule::Unknown,
            Kind::Store { .. } | Kind::Program { .. } => ExitRule::Process,
        }
    }

    pub fn look(&mut self, now: Duration) -> Look {
        let (look, program) = self.see(now);
        if self.exit.as_ref().map(|(id, _)| *id) != program {
            self.exit = program.and_then(|id| {
                let ended = self.ended.clone();
                Some((id, Process::open(id)?.on_exit(move || ended())?))
            });
        }
        look
    }

    /// The launcher now, and the program whose end would end it.
    fn see(&mut self, now: Duration) -> (Look, Option<u32>) {
        match &mut self.kind {
            Kind::BigPicture => {
                let window = steam::big_picture_window().filter(|w| w.area() > windows_list::MAIN_WINDOW_AREA).map(|w| w.handle);
                (Look { running: window.is_some() || steam::is_running(), window, put_away: false }, None)
            }
            Kind::Playnite { window, process, checked_hidden } => {
                let sight = windows_list::look_at(*window, *process);
                if sight != Sight::PutAway {
                    *checked_hidden = None;
                }
                // a hidden window can be a splash screen that was replaced: look for another one now and then
                let settled = sight == Sight::Showing
                    || (sight == Sight::PutAway && checked_hidden.is_some_and(|at| now.saturating_sub(at) < Duration::from_secs(30)));
                if settled {
                    let window = (sight == Sight::Showing).then_some(*window);
                    return (Look { running: true, window, put_away: sight == Sight::PutAway }, Some(*process));
                }
                if sight == Sight::PutAway {
                    *checked_hidden = Some(now);
                }
                let ids = processes::ids(&[PLAYNITE_FULLSCREEN]);
                let found =
                    windows_list::of_processes(&ids).into_iter().find(|w| windows_list::look_at(w.handle, w.process) == Sight::Showing);
                if let Some(w) = &found {
                    (*window, *process) = (w.handle, w.process);
                }
                let look = Look { running: !ids.is_empty(), window: found.map(|w| w.handle), put_away: sight == Sight::PutAway };
                (look, ids.first().copied())
            }
            Kind::Xbox { full_screen } => {
                let window = xbox::window().map(|w| w.handle);
                let running = if *full_screen { xbox::is_active().unwrap_or(window.is_some()) } else { window.is_some() };
                (Look { running, window, put_away: false }, None)
            }
            Kind::Store { store, folder } => {
                let ids = store_processes(*store, folder);
                let window =
                    windows_list::of_processes(&ids).into_iter().find(|w| w.area() > windows_list::MAIN_WINDOW_AREA).map(|w| w.handle);
                (Look { running: !ids.is_empty(), window, put_away: window.is_none() }, ids.first().copied())
            }
            Kind::Program { watch, name, launched, follow, .. } => {
                let mut running = watch.observe(name, launched.filter(|_| *follow));
                if !running
                    && *follow
                    && let Some(target) = launched.and_then(|id| watch.follow(id, name, now))
                {
                    log!("Loop: {name} abriu {target} e fechou; a sessão passa a acompanhar {target}");
                    (*name, *follow, running) = (target, false, true);
                }
                if let Some(p) = watch.current() {
                    *name = file_stem(&p.image());
                }
                let window = watch
                    .current()
                    .and_then(|p| windows_list::of_processes(&[p.id()]).into_iter().find(|w| w.area() > windows_list::MAIN_WINDOW_AREA))
                    .map(|w| w.handle);
                (Look { running, window, put_away: false }, watch.current().map(|p| p.id()))
            }
        }
    }

    /// Puts the launcher's window on the game screen. Store clients are ordinary windows, so they are
    /// maximized there; the others draw their own full screen.
    pub fn place(&self, window: isize, area: Rect) -> bool {
        match self.kind {
            Kind::Store { .. } => windows_list::maximize_on(window, area),
            Kind::Xbox { .. } => windows_list::is_on(window, area),
            _ => windows_list::fill(window, area),
        }
    }

    /// Whether the window should be brought forward once it is in place. Full-screen launchers do it themselves.
    pub fn needs_focus(&self) -> bool {
        matches!(self.kind, Kind::Store { .. } | Kind::Program { .. })
    }

    /// The program of the game itself, when it is certain enough for its own profile and play time.
    pub fn game_program(&self) -> Option<String> {
        match &self.kind {
            Kind::Program { watch, named, .. } => watch.game_image(*named),
            _ => None,
        }
    }

    /// The name of the program being watched, for the log and play history.
    pub fn program_name(&self) -> Option<&str> {
        match &self.kind {
            Kind::Program { name, .. } => Some(name),
            _ => None,
        }
    }

    /// Where the controller works as a mouse while this runs.
    pub fn pointer(&self) -> Option<PointerTarget> {
        match &self.kind {
            Kind::Store { store, folder } => Some(PointerTarget::Store(*store, folder.clone())),
            _ => self.pointer.clone().map(PointerTarget::Launcher),
        }
    }

    pub fn is_big_picture(&self) -> bool {
        matches!(self.kind, Kind::BigPicture)
    }

    /// Closes what this session opened, politely. Programs with unsaved work are only ever asked.
    pub fn leave(&self) {
        match &self.kind {
            Kind::BigPicture => {
                let closed = steam::close_big_picture(Duration::from_secs(6));
                log!("Steam: Big Picture {}", if closed { "fechado" } else { "ainda aberto" });
            }
            Kind::Xbox { full_screen: true } => xbox::leave(),
            _ => {}
        }
    }
}

/// Whether the window in front is the one the controller may use as a mouse: a client's own window, or
/// the recognized launcher of what was started. Asked ten times a second while a launcher runs, so the
/// program is only looked up when another window comes to the front. One for each target.
#[derive(Default)]
pub struct PointerPlace(Option<(isize, u32, bool)>);

impl PointerPlace {
    pub fn is_in(&mut self, target: &PointerTarget) -> bool {
        let window = windows_list::foreground();
        let process = windows_list::process_of(window);
        if let Some((known, of, answer)) = self.0
            && (known, of) == (window, process)
        {
            return answer;
        }
        let image = Process::open(process).map(|p| p.image());
        let answer = image.as_deref().is_some_and(|image| match target {
            PointerTarget::Store(store, folder) => store.owns_image(folder, image),
            PointerTarget::Launcher(profile) => {
                let shared =
                    std::env::var_os("LOCALAPPDATA").map(|p| Path::new(&p).join(r"Programs\CD Projekt Red\REDlauncher\REDlauncher.exe"));
                owns_image(profile, image, shared.as_deref())
            }
        });
        // A program that couldn't be looked at yet is asked again.
        self.0 = image.map(|_| (window, process, answer));
        answer
    }
}
