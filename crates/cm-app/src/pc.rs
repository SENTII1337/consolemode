//! What the interface asks of the PC outside a session. Everything here may block, so it is called from
//! a worker, except where a comment says otherwise.
//!
//! With the `preview` feature the app can run on a pretend PC with made-up devices. Then nothing in
//! here reaches Windows, which makes the whole interface safe to look at on any computer.
#![cfg_attr(not(feature = "preview"), allow(irrefutable_let_patterns))]

use std::{
    path::{Path, PathBuf},
    sync::{Arc, atomic::AtomicBool},
};

use cm_core::{
    audio::{AudioPort, Inventory},
    borrowed::{PowerPlan, PowerPlans, TextSetting},
    config::Config,
    controller_wake::WakeDevice,
    display::{Mode, Screen},
    game_screen::{Displays, Hdr},
    games::{self, PlayRecord},
    helper_apps::App,
    launcher::LauncherId,
    log, mode_cache,
    samsung::SamsungTv,
    steam::InstalledGame,
    tv::{PAIRING_TIMEOUT, TurnedOn, TvControl, TvError, TvStage},
    update::{Asset, Package, Update},
};
use cm_platform::{
    audio::{self, Volume, WindowsAudio},
    borrowed_settings::{VariableRefresh, WindowsPowerPlans},
    desk,
    displays::{self, WindowsDisplays},
    folders::{self, Folders},
    gamebar, helper_apps, launchers, log_file, processes, programs,
    registration::{self, StartsWithWindows},
    rtss::{self, Rtss},
    session::{self, Account},
    steam, system, tv, update, wake,
    windows_list::{self, Switchable},
};

#[derive(Clone)]
pub enum Pc {
    Real(Arc<Real>),
    #[cfg(feature = "preview")]
    Pretend,
}

pub struct Real {
    pub folders: Folders,
    /// This program's own file.
    pub program: PathBuf,
}

/// A screen, and what its picture can do.
#[derive(Clone, Debug, PartialEq)]
pub struct Display {
    pub screen: Screen,
    /// None: this screen has no HDR, or it is off and can't say.
    pub hdr: Option<bool>,
}

/// The modes of a screen: what it offers now, or offered when it was on last.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Modes {
    pub offered: Vec<Mode>,
    pub remembered: Vec<Mode>,
}

#[derive(Clone, Debug, PartialEq)]
pub struct Limiter {
    pub version: String,
    /// The helper that changes the limit is there too. Without it only the counter works.
    pub can_limit: bool,
}

/// A launcher found on this PC.
#[derive(Clone, Debug, PartialEq)]
pub struct Installed {
    pub id: LauncherId,
    pub program: Option<PathBuf>,
}

/// What this account may do, and what Windows starts for it.
#[derive(Clone, Debug)]
pub struct Person {
    pub name: String,
    pub kind: Account,
}

macro_rules! on_pc {
    ($self:ident, $real:ident => $answer:expr, $pretend:expr) => {
        match $self {
            Pc::Real($real) => $answer,
            #[cfg(feature = "preview")]
            Pc::Pretend => $pretend,
        }
    };
}

impl Pc {
    pub fn displays(&self) -> Vec<Display> {
        on_pc!(self, _real => {
            let port = WindowsDisplays;
            port.screens().into_iter().map(|screen| {
                let hdr = if screen.is_running() { port.hdr(&screen.name, &screen.device_path) } else { Hdr::Unknown };
                let hdr = match hdr {
                    Hdr::On => Some(true),
                    Hdr::Off => Some(false),
                    Hdr::Unknown | Hdr::Unsupported => None,
                };
                Display { hdr, screen }
            }).collect()
        }, crate::preview::displays())
    }

    /// What a screen offers. The list is kept, so a TV can be set up while it is off.
    pub fn modes(&self, screen: &Screen) -> Modes {
        on_pc!(self, real => {
            let file = real.folders.file(mode_cache::FILE);
            let Some(key) = screen.mode_cache_key() else { return Modes::default() };
            if !screen.is_running() {
                return Modes { offered: Vec::new(), remembered: mode_cache::find(&mode_cache::read(&file), &key).to_vec() };
            }
            let offered = displays::supported_modes(&screen.name);
            if let Err(problem) = mode_cache::remember(&file, &key, &offered) {
                log!("Telas: modos não gravados ({problem})");
            }
            Modes { offered, remembered: Vec::new() }
        }, Modes { offered: crate::preview::modes(&screen.name), remembered: Vec::new() })
    }

    /// None when Windows doesn't answer, which is different from having no outputs.
    pub fn sound(&self) -> Option<Inventory> {
        on_pc!(self, _real => WindowsAudio.inventory(), Some(crate::preview::sound()))
    }

    pub fn volume(&self) -> Option<Volume> {
        on_pc!(self, _real => audio::read_volume(), Some(crate::preview::volume()))
    }

    pub fn set_volume(&self, endpoint: &str, percent: Option<u8>, muted: bool) -> Result<(), String> {
        on_pc!(self, _real => audio::write_volume(endpoint, percent, muted), Ok(()))
    }

    pub fn launchers(&self, config: &Config) -> Vec<Installed> {
        on_pc!(self, _real => {
            launchers::discover(config).into_iter().map(|(id, program)| Installed { id, program }).collect()
        }, crate::preview::launchers(config))
    }

    /// The picture Windows shows for a launcher.
    pub fn icon(&self, launcher: &Installed) -> Option<programs::Picture> {
        on_pc!(self, _real => match (&launcher.id, &launcher.program) {
            (LauncherId::Xbox, _) => programs::icon(cm_platform::xbox::ICON, 256),
            (_, Some(program)) => programs::icon(&program.to_string_lossy(), 256),
            _ => None,
        }, { let _ = launcher; None })
    }

    pub fn limiter(&self, config: &Config) -> Option<Limiter> {
        on_pc!(self, real => {
            let found = Rtss::find(&config.rtss_path, &desk::tools(&real.folders.data))?;
            Some(Limiter { version: found.version(), can_limit: found.can_limit() })
        }, { let _ = config; Some(Limiter { version: "7.3.6".into(), can_limit: true }) })
    }

    pub fn install_limiter(&self) -> bool {
        on_pc!(self, _real => rtss::install(), false)
    }

    pub fn power_plans(&self) -> Vec<PowerPlan> {
        on_pc!(self, _real => WindowsPowerPlans.plans(), crate::preview::power_plans())
    }

    pub fn has_variable_refresh(&self) -> bool {
        on_pc!(self, _real => VariableRefresh.read().is_ok(), true)
    }

    // ── this account ───────────────────────────────────────────────────────────────────────────

    pub fn person(&self) -> Person {
        on_pc!(self, _real => Person { name: session::user_name(), kind: session::account() },
            Person { name: "Alex".into(), kind: Account::Standard })
    }

    pub fn starts_with_windows(&self) -> StartsWithWindows {
        on_pc!(self, _real => registration::starts_with_windows(), StartsWithWindows::No)
    }

    pub fn set_starts_with_windows(&self, on: bool) -> std::io::Result<()> {
        on_pc!(self, real => registration::set_starts_with_windows(&real.program, on), { let _ = on; Ok(()) })
    }

    /// Windows' lock screen, for signing in with another account.
    pub fn lock(&self) -> bool {
        on_pc!(self, _real => system::lock_pc(), true)
    }

    pub fn takes_guide_button(&self) -> bool {
        on_pc!(self, _real => gamebar::takes_guide_button(), true)
    }

    pub fn set_takes_guide_button(&self, on: bool) -> std::io::Result<()> {
        on_pc!(self, _real => gamebar::set_takes_guide_button(on), { let _ = on; Ok(()) })
    }

    pub fn wake_devices(&self) -> Vec<WakeDevice> {
        on_pc!(self, _real => wake::read(), crate::preview::wake_devices())
    }

    /// Windows asks for an administrator first.
    pub fn allow_wake(&self, id: &str) -> wake::Outcome {
        on_pc!(self, _real => wake::allow(id), { let _ = id; wake::Outcome::Declined })
    }

    // ── files and folders ──────────────────────────────────────────────────────────────────────

    pub fn open_address(&self, address: &str) -> bool {
        on_pc!(self, _real => processes::open_address(address).is_ok(), { let _ = address; true })
    }

    pub fn open_data_folder(&self) -> bool {
        on_pc!(self, real => processes::open_folder(&real.folders.data).is_ok(), true)
    }

    /// The user's choice of a file. None: they closed the dialog, or this is a preview.
    pub fn pick(&self, owner: isize, title: &str, filter: (&str, &str)) -> Option<PathBuf> {
        on_pc!(self, _real => programs::pick(owner, title, filter).unwrap_or_else(|problem| {
            log!("Arquivos: o seletor não abriu ({problem})");
            None
        }), { let _ = (owner, title, filter); None })
    }

    pub fn create_desktop_shortcut(&self, name: &str, description: &str) -> Result<PathBuf, String> {
        on_pc!(self, real => registration::create_desktop_shortcut(&real.program, name, description),
            { let _ = description; Ok(PathBuf::from(name)) })
    }

    pub fn history(&self) -> Result<Vec<PlayRecord>, String> {
        on_pc!(self, real => games::read_history(&real.folders.file("library-history.json")), Ok(crate::preview::history()))
    }

    pub fn write_history(&self, records: &[PlayRecord]) -> Result<(), String> {
        on_pc!(self, real => games::write_history(&real.folders.file("library-history.json"), records), { let _ = records; Ok(()) })
    }

    pub fn save_report(&self, text: &str) -> Result<PathBuf, String> {
        on_pc!(self, real => {
            let folder = folders::desktop().unwrap_or_else(|| real.folders.data.clone());
            let file = folder.join(format!("ConsoleMode-{}.txt", log_file::timestamp().replace([':', ' ', '.'], "-")));
            std::fs::write(&file, text).map(|()| file).map_err(|problem| problem.to_string())
        }, { let _ = text; Ok(PathBuf::from("ConsoleMode.txt")) })
    }

    pub fn log_lines(&self, count: usize) -> Vec<String> {
        on_pc!(self, real => log_file::recent(&real.folders.data, count), { let _ = count; Vec::new() })
    }

    // ── games, windows and other apps ──────────────────────────────────────────────────────────

    pub fn games(&self) -> Vec<InstalledGame> {
        on_pc!(self, _real => steam::installed_games(), crate::preview::games())
    }

    pub fn covers(&self, count: usize) -> Vec<PathBuf> {
        on_pc!(self, _real => steam::covers(count), { let _ = count; Vec::new() })
    }

    /// Steam isn't running a game, as far as it says itself.
    pub fn may_open_big_picture(&self) -> bool {
        on_pc!(self, _real => !steam::is_running() || steam::running_game() == Some(0), true)
    }

    /// The windows Alt + Tab would offer, without our own.
    pub fn windows(&self) -> Vec<Switchable> {
        on_pc!(self, _real => {
            let own = std::process::id();
            windows_list::switchable().into_iter().filter(|window| window.identity.process_id != own).collect()
        }, crate::preview::windows())
    }

    pub fn switch_to(&self, window: &Switchable) -> bool {
        on_pc!(self, _real => window.activate(), { let _ = window; true })
    }

    /// Asks the window to close, as its own X button would.
    pub fn close(&self, window: &Switchable) -> bool {
        on_pc!(self, _real => window.request_close(), { let _ = window; true })
    }

    pub fn has_helper(&self, app: App) -> bool {
        on_pc!(self, _real => helper_apps::find(app).is_some(), app == App::JoyChromium)
    }

    pub fn open_helper(&self, app: App) -> bool {
        on_pc!(self, _real => helper_apps::open(app), { let _ = app; true })
    }

    pub fn install_helper(&self, app: App, progress: &mut dyn FnMut(Option<f32>)) -> Result<(), String> {
        on_pc!(self, _real => helper_apps::install(app, progress).map(drop), { let _ = (app, progress); Err("preview".into()) })
    }

    // ── TVs ────────────────────────────────────────────────────────────────────────────────────

    pub fn find_tvs(&self, called_off: Arc<AtomicBool>) -> Result<Vec<SamsungTv>, TvError> {
        on_pc!(self, _real => tv::discover(&tv::Limit::new(cm_core::tv::START_TIMEOUT, called_off)),
            { let _ = called_off; Ok(crate::preview::tvs()) })
    }

    /// Turns the TV on and picks this PC's input, as the start of a session does.
    pub fn test_tv(&self, settings: &TvControl, screen: &str, called_off: Arc<AtomicBool>, stage: &dyn Fn(TvStage)) -> Result<TurnedOn, TvError> {
        on_pc!(self, real => {
            let limit = tv::Limit::new(tv::time_for(settings, true), called_off);
            tv::turn_on(&tv::Request {
                tv: settings, screen, input: &|| desk::hdmi_input(screen), approval: PAIRING_TIMEOUT, data: &real.folders.data, stage,
            }, &limit)
        }, { let _ = (settings, screen, called_off, stage); Err(TvError::Unreachable("TV".into())) })
    }

    // ── updates ────────────────────────────────────────────────────────────────────────────────

    pub fn package(&self) -> Package {
        on_pc!(self, real => real.folders.package, Package::Portable)
    }

    pub fn check_for_update(&self, wants_tests: bool) -> Result<Option<Update>, String> {
        on_pc!(self, real => update::check(crate::VERSION, wants_tests, real.folders.package), { let _ = wants_tests; Ok(None) })
    }

    /// Downloads, checks and starts the new version. After `Ok` this one has to close.
    pub fn install_update(&self, asset: &Asset, progress: &mut dyn FnMut(f32) -> bool) -> Result<(), update::UpdateError> {
        on_pc!(self, real => {
            let staged = update::Staged::fetch(asset, progress)?;
            update::apply(staged, asset, &real.folders)
        }, { let _ = (asset, progress); Err(update::UpdateError::NotStarted) })
    }

    pub fn is_pretend(&self) -> bool {
        on_pc!(self, _real => false, true)
    }

    pub fn program(&self) -> &Path {
        on_pc!(self, real => &real.program, Path::new("ConsoleMode.exe"))
    }

    pub fn data(&self) -> Option<&Path> {
        on_pc!(self, real => Some(&real.folders.data), None)
    }
}
