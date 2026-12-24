//! The controller as a mouse in a game's own desktop launcher (REDlauncher, GOG Galaxy). It only ever
//! applies to a launcher that provably belongs to what the user started, and never clicks by itself.

use std::path::{Path, PathBuf};
use std::time::Duration;

use crate::launcher::{file_stem, is_launcher_program};

/// The program that was started and the game folder it belongs to.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct PointerProfile {
    pub program: PathBuf,
    pub folder: PathBuf,
}

/// Where the controller works as a mouse while a launcher runs.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum PointerTarget {
    Launcher(PointerProfile),
    /// A store's own client, installed in this folder.
    Store(crate::launcher::Store, PathBuf),
}

const KNOWN: [&str; 6] = ["galaxyclient", "goggalaxy", "redlauncher", "redprelauncher", "cyberpunk2077", "witcher3"];

/// Whether a Steam shortcut may opt in: a generic `Launcher.exe` somewhere else never does.
pub fn shortcut_allowed(program: &str) -> bool {
    KNOWN.contains(&file_stem(program).to_lowercase().as_str())
}

/// Steam's own releases whose launcher gets the pointer, with the game programs that identify them.
pub fn steam_programs(app_id: u32) -> &'static [&'static str] {
    match app_id {
        1_091_500 => &[r"bin\x64\Cyberpunk2077.exe"],
        292_030 => &[r"bin\x64\witcher3.exe", r"bin\x64_dx12\witcher3.exe"],
        _ => &[],
    }
}

/// Whether the window in front belongs to the launcher of this profile. `shared`: the one REDlauncher
/// CD PROJEKT RED installs per user, outside every game folder.
pub fn owns_image(profile: &PointerProfile, image: &str, shared: Option<&Path>) -> bool {
    let normal = |p: &str| p.replace('/', "\\").to_lowercase();
    let image = normal(image);
    if !is_launcher_program(&image) {
        return false;
    }
    if image == normal(&profile.program.to_string_lossy()) {
        return true;
    }
    let name = file_stem(&image);
    if shortcut_allowed(&profile.program.to_string_lossy())
        && name == "redlauncher"
        && shared.is_some_and(|s| normal(&s.to_string_lossy()) == image)
    {
        return true;
    }
    let folder = normal(&profile.folder.to_string_lossy());
    let folder = folder.trim_end_matches('\\');
    folder.len() > 3 && image.starts_with(&format!("{folder}\\")) && matches!(name.as_str(), "redlauncher" | "redprelauncher")
}

/// Keeps the pointer in a launcher for a moment after Steam reports no game: some launchers restart
/// between windows. Another Steam account ends it at once.
#[derive(Default)]
pub struct SteamLease {
    profile: Option<PointerProfile>,
    account: u32,
    last_running: Duration,
}

impl SteamLease {
    const HOLD: Duration = Duration::from_secs(90);

    pub fn select(&mut self, app_id: Option<u32>, account: u32, profile: Option<PointerProfile>, now: Duration) -> Option<PointerProfile> {
        if app_id.is_none() || account == 0 || (self.account != 0 && self.account != account) {
            self.profile = None;
        }
        self.account = account;
        match app_id {
            Some(id) if id > 0 => {
                self.profile = profile;
                self.last_running = now;
            }
            _ => {
                if now.saturating_sub(self.last_running) > Self::HOLD {
                    self.profile = None;
                }
            }
        }
        self.profile.clone()
    }
}

/// Which pad moves the pointer: the first one touched after every pad was at rest, until the launcher
/// is left. A pad that disconnects hands over to nobody, so its held click can't finish on another one.
#[derive(Default)]
pub struct PointerOwner {
    ready: bool,
    owner: Option<u32>,
}

impl PointerOwner {
    pub fn select<'a>(&mut self, pads: &'a [crate::pads::Pad]) -> Option<&'a crate::pads::Pad> {
        let moved = |p: &crate::pads::Pad| p.is_touched() || p.right.0.abs() > 0.3 || p.right.1.abs() > 0.3;
        if !self.ready {
            self.ready = !pads.is_empty() && !pads.iter().any(moved);
            return None;
        }
        if let Some(owner) = self.owner {
            let pad = pads.iter().find(|p| p.id == owner);
            if pad.is_none() {
                *self = Self::default();
            }
            return pad;
        }
        let pad = pads.iter().find(|p| moved(p))?;
        self.owner = Some(pad.id);
        Some(pad)
    }
}
