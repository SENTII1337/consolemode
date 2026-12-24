//! ControlFS and JoyChromium on this PC: finding, opening over the game, installing on request. The rules
//! are `cm_core::helper_apps`.

use std::path::{Path, PathBuf};
use std::time::{Duration, Instant};

use cm_core::display::Rect;
use cm_core::helper_apps::{self as rules, App};
use cm_core::launcher::LaunchRecipe;
use cm_core::log;
use windows::Win32::UI::Input::KeyboardAndMouse::VK_F11;

use crate::update::{Staged, UpdateError};
use crate::windows_list::{self, MAIN_WINDOW_AREA, Window};
use crate::{keys, processes, registry, web};

const UNINSTALL: &str = r"Software\Microsoft\Windows\CurrentVersion\Uninstall";

pub fn find(app: App) -> Option<PathBuf> {
    let exists = |p: &str| Path::new(p).is_file();
    let local = std::env::var("LOCALAPPDATA").ok().filter(|l| !l.trim().is_empty());
    match app {
        App::ControlFs => {
            let listed = registry::uninstall_entry("ControlFS")
                .and_then(|key| registry::installed(&format!(r"{UNINSTALL}\{key}"), "InstallLocation"));
            rules::controlfs_exe(
                &rules::controlfs_folders(listed.as_deref(), local.as_deref(), std::env::var("ProgramFiles").ok().as_deref()),
                exists,
            )
        }
        App::JoyChromium => {
            let icon: Option<String> = registry::user(rules::JOYCHROMIUM_UNINSTALL_KEY, "DisplayIcon");
            rules::joychromium_exe(local.map(|l| rules::joychromium_default_path(&l)).as_deref(), icon.as_deref(), exists)
        }
    }
    .map(PathBuf::from)
}

pub fn is_running(app: App) -> bool {
    processes::is_running(app.process())
}

fn window(app: App, smallest: i64) -> Option<Window> {
    windows_list::of_processes(&processes::ids(&[app.process()])).into_iter().find(|w| w.area() > smallest)
}

fn start(program: &Path, argument: &str) -> bool {
    LaunchRecipe::new(&program.to_string_lossy(), argument, "").ok().is_some_and(|r| processes::start(&r).is_ok())
}

/// Opens it, or brings the open one forward. False: it isn't installed or didn't start.
pub fn open(app: App) -> bool {
    let Some(program) = find(app) else { return false };
    // a second ControlFS would be another window; JoyChromium hands the request to the open one
    if app == App::ControlFs
        && let Some(open) = window(app, 0)
    {
        windows_list::activate(open.handle);
        return true;
    }
    let opened = start(&program, &app.open_args().join(" "));
    log!("{}: {}", app.name(), if opened { "aberto pelo painel da sessão" } else { "não foi possível abrir" });
    opened
}

fn covers(window: isize, screen: Rect) -> bool {
    let sides = |r: Rect| (r.x, r.y, r.width as i32, r.height as i32);
    windows_list::rect_of(window).is_some_and(|r| rules::is_full_screen(sides(r), sides(screen)))
}

/// Looks until it is so, at most this long. Whether it is.
fn until(limit: Duration, is_so: impl Fn() -> bool) -> bool {
    let end = Instant::now() + limit;
    while !is_so() {
        if Instant::now() >= end {
            return false;
        }
        std::thread::sleep(Duration::from_millis(30));
    }
    true
}

/// Puts its window over the session's screen once it is there. Blocks for up to 15 s.
pub fn cover_screen(app: App, screen: Rect) {
    let deadline = Instant::now() + Duration::from_secs(15);
    let smallest = if app == App::ControlFs { 0 } else { MAIN_WINDOW_AREA };
    let window = loop {
        if let Some(found) = window(app, smallest) {
            break found.handle;
        }
        if Instant::now() > deadline {
            return log!("{}: a janela não apareceu", app.name());
        }
        std::thread::sleep(Duration::from_millis(250));
    };
    // it may be on its way there by itself
    if until(Duration::from_millis(500), || covers(window, screen)) {
        return;
    }
    match app {
        App::JoyChromium => {
            windows_list::fill(window, screen);
            windows_list::activate(window);
        }
        App::ControlFs => {
            // it goes full screen on the screen it is on, and only with its own key
            let (margin, width, height) = (80, screen.width.saturating_sub(160).max(400), screen.height.saturating_sub(160).max(300));
            windows_list::fill(window, Rect { x: screen.x + margin, y: screen.y + margin, width, height });
            until(Duration::from_millis(300), || windows_list::is_on(window, screen));
            windows_list::activate(window);
            let covered = until(Duration::from_millis(500), || windows_list::foreground() == window) && {
                keys::press(&[VK_F11]);
                until(Duration::from_secs(1), || covers(window, screen))
            };
            if !covered {
                windows_list::maximize_on(window, screen);
            }
        }
    }
}

/// Back on the desktop: the JoyChromium the session opened leaves full screen and keeps its tabs.
pub fn return_to_window() {
    if let Some(program) = find(App::JoyChromium)
        && is_running(App::JoyChromium)
    {
        start(&program, rules::JOYCHROMIUM_WINDOW_ARG);
    }
}

/// Downloads, checks and silently runs the setup. `progress`: the download from 0 to 1, then None while
/// the setup works. Blocks for minutes.
pub fn install(app: App, progress: &mut dyn FnMut(Option<f32>)) -> Result<PathBuf, String> {
    if processes::tree().iter().any(|(_, _, name)| app.is_setup_process(name)) {
        return Err("outro instalador ainda está rodando".into());
    }
    let arm64 = std::env::consts::ARCH == "aarch64";
    let setup = rules::pick_setup(app, &web::github(&app.releases_api()).map_err(|e| e.to_string())?, arm64)
        .ok_or("nenhuma versão com instalador verificável")?;
    let staged = Staged::fetch(&setup, &mut |done| {
        progress(Some(done));
        true
    })
    .map_err(|e: UpdateError| e.to_string())?;
    log!("{}: instalador baixado e verificado", app.name());
    progress(None);
    let output = processes::run(&staged.file, app.silent_args(), rules::SETUP_TIMEOUT).map_err(|e| e.to_string())?;
    if output.code != 0 {
        return Err(format!("o instalador saiu com o código {}", output.code));
    }
    find(app).ok_or_else(|| "instalado, mas o programa não foi encontrado".into())
}
