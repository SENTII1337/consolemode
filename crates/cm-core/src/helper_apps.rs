//! ControlFS (a file explorer) and JoyChromium (a browser for the TV): two controller-first programs the
//! session panel opens over the game. Neither is ever closed from here. JoyChromium goes back to a window
//! when the session that opened it ends. A missing one is installed only when the user asks: the setup of
//! its newest release, checked against GitHub's SHA-256, per user and without an elevation prompt.

use std::time::Duration;

use serde_json::Value;

use crate::update::{Asset, check_asset};

/// One of the two apps.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum App {
    ControlFs,
    JoyChromium,
}

pub const APPS: [App; 2] = [App::ControlFs, App::JoyChromium];

/// The setup is given this long, then stopped (its child process too), as in 1.7.
pub const SETUP_TIMEOUT: Duration = Duration::from_secs(5 * 60);

/// ControlFS's exe, in the folder it was installed to.
pub const CONTROLFS_EXE: &str = "ControlFS.exe";
/// ControlFS's only setup (x64).
pub const CONTROLFS_SETUP: &str = "ControlFS-Setup-x64.exe";
/// JoyChromium's uninstall key under HKCU: a UUID derived from its appId, the same in every version.
pub const JOYCHROMIUM_UNINSTALL_KEY: &str = r"Software\Microsoft\Windows\CurrentVersion\Uninstall\1fc20e06-e3c1-52c5-9ba1-fcb355e6851d";
/// Back to a window, for this run only; handed to the open instance when going back to the PC.
pub const JOYCHROMIUM_WINDOW_ARG: &str = "--window";

impl App {
    /// The name in logs and in the diagnostic report.
    pub fn name(self) -> &'static str {
        match self {
            App::ControlFs => "ControlFS",
            App::JoyChromium => "JoyChromium",
        }
    }

    /// The process to look for (exe name without `.exe`).
    pub fn process(self) -> &'static str {
        self.name()
    }

    pub fn repository(self) -> &'static str {
        match self {
            App::ControlFs => "nextestudios/ControlFS",
            App::JoyChromium => "lippdev/joychromium",
        }
    }

    /// What opens in the browser when it can't be installed from the menu.
    pub fn releases_page(self) -> String {
        match self {
            App::ControlFs => format!("https://github.com/{}/releases/latest", self.repository()),
            App::JoyChromium => format!("https://github.com/{}/releases", self.repository()),
        }
    }

    /// GitHub's list of its releases, newest first.
    pub fn releases_api(self) -> String {
        format!("https://api.github.com/repos/{}/releases?per_page=10", self.repository())
    }

    /// How it starts from the menu: ControlFS opens (or comes to the front, one instance per user);
    /// JoyChromium opens full screen for this run only, or hands that to the open one.
    pub fn open_args(self) -> &'static [&'static str] {
        match self {
            App::ControlFs => &["--start"],
            App::JoyChromium => &["--tv"],
        }
    }

    /// Silent, per user, no reboot: Inno Setup for ControlFS, NSIS one-click for JoyChromium.
    pub fn silent_args(self) -> &'static [&'static str] {
        match self {
            App::ControlFs => &["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"],
            App::JoyChromium => &["/S"],
        }
    }

    /// A process of a setup still at work (Inno's child is "ControlFS-Setup-x64.tmp"; JoyChromium's
    /// setup is "JoyChromium-0.1.3-alpha-win-x64", the browser itself has no dash): never a second one.
    pub fn is_setup_process(self, exe: &str) -> bool {
        let prefix = match self {
            App::ControlFs => "controlfs-setup",
            App::JoyChromium => "joychromium-",
        };
        exe.to_ascii_lowercase().starts_with(prefix)
    }

    /// The setup asset for this PC: ControlFS has only x64; JoyChromium's per processor, not the both-in-one "-win.exe".
    pub fn is_setup_asset(self, name: &str, arm64: bool) -> bool {
        let lower = name.to_ascii_lowercase();
        match self {
            App::ControlFs => lower == CONTROLFS_SETUP.to_ascii_lowercase(),
            App::JoyChromium => lower.starts_with("joychromium-") && lower.ends_with(if arm64 { "-win-arm64.exe" } else { "-win-x64.exe" }),
        }
    }
}

/// The setup of the newest release that has one (GitHub lists them newest first). Drafts don't count, test
/// builds do. Without an address in its own repository and a published hash nothing is run.
pub fn pick_setup(app: App, releases_json: &str, arm64: bool) -> Option<Asset> {
    let list: Value = serde_json::from_str(releases_json).ok()?;
    for release in list.as_array()?.iter().filter(|r| r.get("draft").and_then(Value::as_bool) != Some(true)) {
        let assets = release.get("assets").and_then(Value::as_array).map(Vec::as_slice).unwrap_or_default();
        let found = assets.iter().find(|a| a.get("name").and_then(Value::as_str).is_some_and(|n| app.is_setup_asset(n, arm64)));
        if let Some(asset) = found {
            return check_asset(asset, app.repository(), release.get("tag_name").and_then(Value::as_str).unwrap_or(""));
        }
    }
    None
}

/// A path as typed or stored: no blanks, no quotes around it.
fn clean(path: &str) -> &str {
    path.trim().trim_matches('"').trim()
}

/// Where ControlFS may be, most reliable first (its uninstall entry's InstallLocation, then the per-user
/// and the machine-wide folders), without blanks or repeats.
pub fn controlfs_folders(install_location: Option<&str>, local_app_data: Option<&str>, program_files: Option<&str>) -> Vec<String> {
    let mut folders: Vec<String> = Vec::new();
    let mut add = |path: Option<String>| {
        let Some(path) = path else { return };
        let c = clean(&path).trim_end_matches(['\\', '/']);
        if !c.is_empty() && !folders.iter().any(|f| f.eq_ignore_ascii_case(c)) {
            folders.push(c.to_string());
        }
    };
    add(install_location.map(str::to_string));
    add(local_app_data.filter(|l| !l.trim().is_empty()).map(|l| format!(r"{}\Programs\ControlFS", l.trim_end_matches(['\\', '/']))));
    add(program_files.filter(|p| !p.trim().is_empty()).map(|p| format!(r"{}\ControlFS", p.trim_end_matches(['\\', '/']))));
    folders
}

/// The first folder that really has ControlFS.exe, or None (not installed).
pub fn controlfs_exe(folders: &[String], exists: impl Fn(&str) -> bool) -> Option<String> {
    folders.iter().map(|f| format!(r"{f}\{CONTROLFS_EXE}")).find(|exe| exists(exe))
}

/// Where JoyChromium's per-user setup puts it.
pub fn joychromium_default_path(local_app_data: &str) -> String {
    format!(r"{}\Programs\joychromium\JoyChromium.exe", local_app_data.trim_end_matches(['\\', '/']))
}

/// The exe in an uninstall key's DisplayIcon (`"C:\…\JoyChromium.exe",0`): its InstallLocation comes
/// empty, so the icon is the path to trust. None when it isn't an exe.
pub fn exe_from_display_icon(display_icon: &str) -> Option<String> {
    let mut value = display_icon.trim();
    if value.is_empty() {
        return None;
    }
    // an icon index after the path (",0", ",-101"), outside the quotes when there are any
    if let Some(comma) = value.rfind(',') {
        if comma > 0 && value[comma + 1..].trim().parse::<i32>().is_ok() {
            value = &value[..comma];
        }
    }
    let value = clean(value);
    value.to_ascii_lowercase().ends_with(".exe").then(|| value.to_string())
}

/// The first JoyChromium that exists: the default folder, then the uninstall key's icon path.
pub fn joychromium_exe(default_path: Option<&str>, display_icon: Option<&str>, exists: impl Fn(&str) -> bool) -> Option<String> {
    let from_icon = display_icon.and_then(exe_from_display_icon);
    [default_path.map(str::to_string), from_icon].into_iter().flatten().find(|c| !c.trim().is_empty() && exists(c))
}

/// Full screen is exactly the screen: a maximized window hangs about 8 px over each edge, so it does
/// not count. A pixel of tolerance for rounding. Rects are (x, y, width, height).
pub fn is_full_screen(window: (i32, i32, i32, i32), screen: (i32, i32, i32, i32)) -> bool {
    screen.2 > 0
        && screen.3 > 0
        && (window.0 - screen.0).abs() <= 1
        && (window.1 - screen.1).abs() <= 1
        && (window.2 - screen.2).abs() <= 1
        && (window.3 - screen.3).abs() <= 1
}

/// Going back to the PC with the JoyChromium the menu opened still running: it leaves full screen and
/// stays (tabs and all). One the user had open on the desk on their own is left alone.
pub fn should_return_to_window(opened_from_menu: bool, running: bool) -> bool {
    opened_from_menu && running
}

/// What a press on the app's row does.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Press {
    /// Installing: nothing, the row shows the progress.
    Busy,
    /// Missing: download and install it (the next press opens it).
    Install,
    /// The menu closes and the app opens over the game (if that fails: its release page).
    Open,
    /// The install failed: its release page opens in the browser.
    ReleasePage,
}

/// What the row says.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Status {
    /// The setup is running (no percentage any more).
    Installing,
    /// Downloading, in percent.
    Downloading(u32),
    /// Installed by the last press: the next one opens it.
    JustInstalled,
    Ready,
    Failed,
    Missing,
}

/// One app's row in the session menu (1.7 MainViewModel.SessionMenu / .JoyChromium).
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Row {
    pub installed: bool,
    /// The install asked from the row is running (it goes on if the menu closes meanwhile).
    pub installing: bool,
    /// The download, 0 to 1.
    pub progress: f32,
    pub setup_running: bool,
    pub failed: bool,
    pub just_installed: bool,
}

impl Row {
    /// The menu opened: installed or not is read again, and a failed install is offered again.
    pub fn menu_opened(&mut self, installed: bool) {
        self.installed = installed;
        if !self.installing {
            self.failed = false;
        }
        self.just_installed = false;
    }

    /// A press, with `installed` read right now.
    pub fn press(&mut self, installed: bool) -> Press {
        if self.installing {
            return Press::Busy;
        }
        self.installed = installed;
        if installed {
            Press::Open
        } else if self.failed {
            Press::ReleasePage
        } else {
            Press::Install
        }
    }

    pub fn install_started(&mut self) {
        self.installing = true;
        self.progress = 0.;
        self.setup_running = false;
    }

    /// Download progress (0..1), or None once the setup itself runs. A late report after the end is ignored.
    pub fn install_progress(&mut self, progress: Option<f32>) {
        if !self.installing {
            return;
        }
        match progress {
            Some(p) => self.progress = p.clamp(0., 1.),
            None => self.setup_running = true,
        }
    }

    pub fn install_finished(&mut self, ok: bool) {
        self.installing = false;
        self.setup_running = false;
        if ok {
            self.installed = true;
            self.just_installed = true;
            self.failed = false;
        } else {
            self.failed = true;
        }
    }

    pub fn status(&self) -> Status {
        if self.setup_running {
            Status::Installing
        } else if self.installing {
            Status::Downloading((self.progress * 100.) as u32)
        } else if self.just_installed {
            Status::JustInstalled
        } else if self.installed {
            Status::Ready
        } else if self.failed {
            Status::Failed
        } else {
            Status::Missing
        }
    }
}
