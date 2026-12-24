//! Steam on this PC, read from what Steam itself keeps: where it is, whether it runs, which game it
//! runs, the installed games and their covers. Nothing is downloaded and Steam's files are never written.

use std::path::{Path, PathBuf};
use std::time::{Duration, Instant, SystemTime};

use cm_core::launcher::{WatchedProcess, gog_path_argument};
use cm_core::launcher_pointer::{PointerProfile, SteamLease, shortcut_allowed, steam_programs};
use cm_core::steam::{self, InstalledGame, MAX_INDEX_BYTES, MAX_MANIFEST_BYTES};
use windows::Win32::Storage::FileSystem::GetDriveTypeW;
use windows::Win32::System::WindowsProgramming::{DRIVE_FIXED, DRIVE_REMOVABLE};
use windows::Win32::UI::WindowsAndMessaging::{GW_OWNER, GetWindow};
use windows::core::PCWSTR;

use crate::processes::{self, Process};
use crate::text::{expand, wide};
use crate::windows_list::{self, Sight, Window};
use crate::{registry, session};

pub(crate) const KEY: &str = r"Software\Valve\Steam";
const MAX_LIBRARIES: usize = 64;
const MAX_MANIFESTS: usize = 16_384;

/// A path on a drive of this PC. A cached location can point at a share or a mapped drive that is gone,
/// and asking for it would hang; so it is refused before anything touches the disk.
pub fn is_local(path: &Path) -> bool {
    let text = path.to_string_lossy();
    let mut chars = text.chars();
    let (Some(letter), Some(':'), Some('\\' | '/')) = (chars.next(), chars.next(), chars.next()) else { return false };
    if !letter.is_ascii_alphabetic() || text.chars().any(char::is_control) {
        return false;
    }
    let root = wide(&format!("{letter}:\\"));
    // SAFETY: a null-terminated drive root.
    matches!(unsafe { GetDriveTypeW(PCWSTR(root.as_ptr())) }, DRIVE_FIXED | DRIVE_REMOVABLE)
}

/// Reads a small text file, None when it is missing, too big or not text.
fn read_text(path: &Path, limit: u64) -> Option<String> {
    let size = std::fs::metadata(path).ok()?.len();
    if size == 0 || size > limit {
        return None;
    }
    std::fs::read_to_string(path).ok()
}

pub fn program() -> Option<PathBuf> {
    let known = registry::user::<String>(KEY, "SteamExe").map(PathBuf::from);
    let folder = registry::user::<String>(KEY, "SteamPath").map(|f| Path::new(&f).join("steam.exe"));
    let machine = registry::machine::<String>(r"SOFTWARE\Valve\Steam", "InstallPath").map(|f| Path::new(&f).join("steam.exe"));
    known
        .into_iter()
        .chain(folder)
        .chain(machine)
        .map(|p| PathBuf::from(p.to_string_lossy().replace('/', "\\")))
        .find(|p| is_local(p) && p.is_file())
}

fn root() -> Option<PathBuf> {
    program()?.parent().map(Path::to_path_buf)
}

pub fn is_running() -> bool {
    !processes::ids(&["steam", "steamwebhelper"]).is_empty()
}

/// The game Steam says is running: 0 for none, None when it doesn't say (then Steam is left alone).
pub fn running_game() -> Option<u32> {
    registry::user(KEY, "RunningAppID")
}

/// More than the cached id: Steam itself has to be alive and call the game running. Without that the time
/// isn't counted.
pub fn confirms_game(app_id: u32) -> bool {
    registry::user::<u32>(&format!(r"{KEY}\Apps\{app_id}"), "Running") == Some(1)
        && registry::user::<u32>(&format!(r"{KEY}\ActiveProcess"), "pid")
            .and_then(Process::open)
            .is_some_and(|p| p.image().to_lowercase().ends_with(r"\steam.exe"))
}

fn libraries(root: &Path) -> Vec<PathBuf> {
    let index = read_text(&root.join(r"steamapps\libraryfolders.vdf"), MAX_INDEX_BYTES).unwrap_or_default();
    let mut out = vec![root.to_path_buf()];
    for path in steam::library_paths(&index).into_iter().map(PathBuf::from) {
        if out.len() < MAX_LIBRARIES
            && is_local(&path)
            && !out.iter().any(|p| p.to_string_lossy().eq_ignore_ascii_case(&path.to_string_lossy()))
        {
            out.push(path);
        }
    }
    out
}

fn manifest(library: &Path, app_id: u32) -> Option<String> {
    read_text(&library.join(format!(r"steamapps\appmanifest_{app_id}.acf")), MAX_MANIFEST_BYTES)
}

pub fn game_name(app_id: u32) -> Option<String> {
    if app_id == 0 {
        return None;
    }
    registry::user::<String>(&format!(r"{KEY}\Apps\{app_id}"), "Name")
        .and_then(|n| steam::display_name(&n))
        .or_else(|| libraries(&root()?).iter().find_map(|l| steam::manifest_name(&manifest(l, app_id)?)))
}

/// Fully installed games, by name. A library on a drive that is gone doesn't hide the others.
pub fn installed_games() -> Vec<InstalledGame> {
    let Some(root) = root() else { return Vec::new() };
    let (mut games, mut seen): (Vec<InstalledGame>, usize) = (Vec::new(), 0);
    for library in libraries(&root) {
        let apps = library.join("steamapps");
        for entry in std::fs::read_dir(&apps).into_iter().flatten().flatten() {
            let name = entry.file_name().to_string_lossy().into_owned();
            let Some(id) = name.strip_prefix("appmanifest_").and_then(|n| n.strip_suffix(".acf")).and_then(|n| n.parse().ok()) else {
                continue;
            };
            seen += 1;
            if seen > MAX_MANIFESTS {
                break;
            }
            if games.iter().any(|g| g.app_id == id) {
                continue;
            }
            let Some(game) = read_text(&entry.path(), MAX_MANIFEST_BYTES).and_then(|t| steam::parse_manifest(&t, id)) else { continue };
            if apps.join("common").join(&game.folder).is_dir() {
                games.push(game);
            }
        }
    }
    games.sort_by_key(|g| g.name.to_lowercase());
    games
}

fn install_folder(root: &Path, app_id: u32) -> Option<PathBuf> {
    libraries(root).into_iter().find_map(|library| {
        let game = steam::parse_manifest(&manifest(&library, app_id)?, app_id)?;
        Some(library.join(r"steamapps\common").join(game.folder)).filter(|f| f.is_dir())
    })
}

/// The cover Steam keeps for a game. It lies in the game's own cache folder, or one level below.
pub fn cover(app_id: u32) -> Option<PathBuf> {
    let folder = root()?.join(r"appcache\librarycache").join(app_id.to_string());
    let direct = folder.join("library_600x900.jpg");
    if direct.is_file() {
        return Some(direct);
    }
    std::fs::read_dir(&folder)
        .ok()?
        .flatten()
        .take(64)
        .filter(|e| e.path().is_dir())
        .flat_map(|e| ["library_600x900.jpg", "library_capsule.jpg"].map(|f| e.path().join(f)))
        .find(|p| p.is_file())
}

/// Covers of installed games, for the "games" background.
pub fn covers(count: usize) -> Vec<PathBuf> {
    let Some(root) = root() else { return Vec::new() };
    let index = read_text(&root.join(r"steamapps\libraryfolders.vdf"), MAX_INDEX_BYTES).unwrap_or_default();
    steam::installed_app_ids(&index).into_iter().filter_map(cover).take(count).collect()
}

// ── windows ────────────────────────────────────────────────────────────────────────────────────

/// Steam's windows and the program each belongs to. Asks only the programs that have a window, which are a
/// few of the hundreds that run.
fn windows() -> Vec<(Window, String)> {
    let mut names: Vec<(u32, String)> = Vec::new();
    windows_list::visible()
        .into_iter()
        .filter_map(|w| {
            if !names.iter().any(|(id, _)| *id == w.process) {
                let name = Process::open(w.process).map(|p| cm_core::launcher::file_stem(&p.image())).unwrap_or_default();
                names.push((w.process, name));
            }
            let (_, name) = names.iter().find(|(id, _)| *id == w.process)?;
            steam::is_steam_process(name).then(|| (w, name.clone()))
        })
        .collect()
}

/// Big Picture's window: by its title first, then the largest full-screen one Steam owns.
pub fn big_picture_window() -> Option<Window> {
    let titled = |w: &Window| w.title.to_lowercase().contains("big picture");
    windows()
        .into_iter()
        .filter(|(w, process)| {
            steam::is_big_picture(&w.title, &w.class, w.class == "SDL_app" && windows_list::is_fullscreen(w.handle), process)
        })
        .map(|(w, _)| w)
        .max_by_key(|w| (titled(w), w.area()))
}

/// Leaves Big Picture through Steam's own address, then asks its window if that wasn't enough. True when
/// it is gone. The desktop waits for this, so the end is noticed soon: one window is cheap to look at, and
/// all of them are gone through only when it is gone or, now and then, in case it turned into something else.
pub fn close_big_picture(limit: Duration) -> bool {
    const PAUSE: Duration = Duration::from_millis(40);
    const SEARCH: usize = 10;
    let Some(mut window) = big_picture_window() else { return true };
    if let Err(e) = processes::open_address("steam://close/bigpicture") {
        cm_core::log!("Fechar Big Picture: {e:?}");
    }
    let (started, mut asked) = (Instant::now(), false);
    for look in 1.. {
        std::thread::sleep(PAUSE);
        if look % SEARCH == 0 || windows_list::look_at(window.handle, window.process) != Sight::Showing {
            match big_picture_window() {
                Some(found) => window = found,
                None => return true,
            }
        }
        if started.elapsed() > limit {
            break;
        }
        if !asked && started.elapsed() > limit / 2 {
            asked = true;
            windows_list::request_close(window.handle);
        }
    }
    false
}

/// Closes Steam's own window, which sends Steam to the tray. The process keeps running.
pub fn close_window_to_tray() -> bool {
    windows()
        .into_iter()
        .find(|(w, process)| {
            // SAFETY: no preconditions.
            let owned = unsafe { GetWindow(windows::Win32::Foundation::HWND(w.handle as *mut _), GW_OWNER) }.is_ok_and(|o| !o.is_invalid());
            steam::is_client_window(process, &w.title, &w.class, true, owned)
        })
        .is_some_and(|(w, _)| windows_list::request_close(w.handle))
}

// ── the controller as a mouse in a game's launcher ─────────────────────────────────────────────

/// Finds the launcher that belongs to the game Steam is running: one of the two known releases, or a
/// shortcut the user added themselves. Files are read again only when they changed, at most every 2 s.
#[derive(Default)]
pub struct PointerReader {
    lease: SteamLease,
    game: Option<(u32, u32)>,
    profile: Option<PointerProfile>,
    checked: Option<Instant>,
    written: Option<SystemTime>,
}

impl PointerReader {
    pub fn read(&mut self, now: Duration) -> Option<PointerProfile> {
        if !session::is_interactive() {
            return None;
        }
        let active = format!(r"{KEY}\ActiveProcess");
        let account = registry::user::<u32>(&active, "ActiveUser").unwrap_or(0);
        let steam = program();
        let alive = registry::user::<u32>(&active, "pid")
            .and_then(Process::open)
            .is_some_and(|p| steam.as_ref().is_some_and(|s| s.to_string_lossy().eq_ignore_ascii_case(&p.image())));
        let game = running_game().filter(|_| account != 0 && alive);
        let (Some(game), Some(root)) = (game, steam.as_deref().and_then(Path::parent)) else {
            return self.lease.select(None, 0, None, now);
        };
        if game == 0 {
            return self.lease.select(Some(0), account, None, now);
        }
        let changed = self.game != Some((account, game));
        if changed || self.checked.is_none_or(|at| at.elapsed() >= Duration::from_secs(2)) {
            self.checked = Some(Instant::now());
            if !steam_programs(game).is_empty() {
                self.profile = known_release(root, game);
            } else {
                let file = root.join("userdata").join(account.to_string()).join(r"config\shortcuts.vdf");
                let written = std::fs::metadata(&file).and_then(|m| m.modified()).ok();
                if changed || written != self.written {
                    self.written = written;
                    self.profile = shortcut(&file, game);
                }
            }
            self.game = Some((account, game));
        }
        self.lease.select(Some(game), account, self.profile.clone(), now)
    }
}

fn known_release(root: &Path, game: u32) -> Option<PointerProfile> {
    let folder = install_folder(root, game)?;
    steam_programs(game)
        .iter()
        .map(|p| folder.join(p))
        .find(|p| p.is_file())
        .map(|program| PointerProfile { program, folder: folder.clone() })
}

fn shortcut(file: &Path, game: u32) -> Option<PointerProfile> {
    let size = std::fs::metadata(file).ok()?.len();
    if size == 0 || size > MAX_INDEX_BYTES {
        return None;
    }
    let found = steam::find_shortcut(&std::fs::read(file).ok()?, game)?;
    let program = PathBuf::from(expand(cm_core::launcher::clean_path(&found.program)));
    if !shortcut_allowed(&found.program) || !is_local(&program) || !program.is_file() {
        return None;
    }
    let folder = Some(PathBuf::from(expand(cm_core::launcher::clean_path(&found.folder))))
        .filter(|f| is_local(f) && f.is_dir())
        .or_else(|| program.parent().map(Path::to_path_buf))?;
    Some(PointerProfile { folder: pointer_folder(&found.arguments, &folder), program })
}

/// The game folder a Galaxy command names, or the folder it starts in.
pub fn pointer_folder(arguments: &str, folder: &Path) -> PathBuf {
    gog_path_argument(arguments).map(|p| folder.join(p)).filter(|p| is_local(p) && p.is_dir()).unwrap_or_else(|| folder.to_path_buf())
}
