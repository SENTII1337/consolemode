//! `config.json`: the same file and names Console Mode 1.7 uses, so an update keeps everything and
//! going back to 1.7 still works.
//!
//! Version 3 only adds settings; 1.7 ignores the ones it doesn't know and writes them back. The file as
//! it was before the first 2.0 save stays beside it as `config.v<n>-original.json`.

use std::collections::BTreeMap;
use std::fs::{File, OpenOptions};
use std::io::{self, Read};
use std::path::{Path, PathBuf};

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};

use crate::display::{Mode, Screen};
use crate::games::GameProfile;
use crate::journal::strip_nulls;
use crate::launcher::{self, CustomApp, LauncherId};
use crate::rtss_overlay::{self, FpsOverlayLayout};
use crate::storage;
use crate::tv::TvControl;

pub const VERSION: u32 = 3;
/// From this version on, monitor fields hold stable ids instead of `\\.\DISPLAYn`.
const STABLE_IDS: u32 = 2;
const MAX_BYTES: u64 = 8 * 1024 * 1024;

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Config {
    pub version: u32,
    /// Empty: follow Windows.
    pub app_language: String,
    /// Stable id of the game screen; empty while none is chosen.
    pub focus_monitor: String,
    /// The user left the game screen empty on purpose, so nothing is suggested again.
    #[serde(skip_serializing_if = "std::ops::Not::not")]
    pub focus_monitor_cleared: bool,
    pub hide_monitors: Vec<String>,
    /// See [`crate::desktop::DISCONNECT`] and the other two.
    pub hide_strategy: String,
    /// What 1.7 opens. [`Config::launcher`] is the setting to use.
    pub fullscreen_mode: String,
    /// The launcher, including the ones 1.7 doesn't know.
    pub launcher: String,

    pub rtss_path: String,
    pub playnite_path: String,

    // the selected custom program, spelled out the way 1.7 starts it
    pub custom_app_path: String,
    pub custom_app_working_directory: String,
    pub custom_app_launcher_mouse: bool,
    pub steam_launcher_mouse: bool,
    pub custom_app_arguments: String,
    pub custom_app_watch_process: String,
    pub custom_apps: Vec<CustomApp>,
    pub library: Library,
    pub custom_app_id: String,

    pub audio_device_id: String,
    pub audio_device_name: String,
    /// Use the game screen's own sound when it appears.
    pub audio_auto_switch: bool,

    /// 0: no limit.
    pub fps_limit: i32,
    pub fps_overlay: String,
    pub fps_overlay_layout: FpsOverlayLayout,
    /// Chosen mode per screen, by stable id. No entry: keep the screen's own.
    pub monitor_modes: BTreeMap<String, Mode>,
    pub hdr_enable: bool,
    pub vrr_enable: bool,
    pub low_resource_mode: bool,
    /// GUID of the Windows power plan for the session.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub session_power_plan: Option<String>,
    pub focus_mode_enabled: bool,
    /// "auto" | "xbox" | "playstation": how buttons are drawn.
    pub controller_layout: String,

    pub console_tour_done: bool,
    pub setup_wizard_done: bool,
    pub session_menu_tour_done: bool,
    /// The last [`Config::setup_key`] the user confirmed seeing.
    pub confirmed_setup: String,
    /// Pictures the user confirmed seeing, so a game's own mode isn't asked about at every start.
    pub confirmed_pictures: Vec<String>,

    pub check_updates: bool,
    pub beta_updates: bool,
    pub skipped_update_version: String,

    /// Controller shortcuts are XInput button masks; 0 means off.
    pub home_shortcut: i32,
    pub home_shortcut_action: String,
    pub menu_shortcut: i32,
    pub menu_shortcut_offered: bool,
    pub exit_shortcut: i32,
    pub task_view_shortcut: i32,
    pub task_view_play_station: bool,
    pub task_view_hints_shown: i32,
    pub shortcuts_onboarding_done: bool,
    pub home_button_short_press: bool,
    pub guide_button_gestures: bool,

    pub close_steam_on_restore: bool,
    pub restore_desktop_icons: bool,
    pub hide_desktop_icons: bool,
    pub park_pointer: bool,
    pub auto_start_on_controller: bool,

    pub interface_sounds: bool,
    pub intro_animation: bool,
    pub intro_sound: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub intro_style: Option<String>,

    pub minimize_to_tray: bool,
    pub menu_outside_session: bool,
    pub console_background: String,
    pub console_background_image: String,

    pub tv: TvControl,
    pub game_profiles: Vec<GameProfile>,

    // ── added in version 3 ──
    pub startup: Startup,
    pub appearance: Appearance,
    pub controls: Controls,

    /// Settings of other versions, kept as they came.
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

/// Favorites and shortcuts of the 1.7 library, and whether play time is recorded.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Library {
    pub history_enabled: bool,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

/// What happens when this user signs in to Windows, and after a session that was cut short.
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Startup {
    /// How the app opens when Windows starts it.
    pub open_as: OpenAs,
    /// Enter console mode by itself once this account's desktop is ready.
    pub enter_automatically: bool,
    /// Bring the desktop back without asking when the last session didn't finish.
    pub recover_automatically: bool,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum OpenAs {
    Window,
    Minimized,
    #[default]
    Tray,
}

impl Default for Startup {
    fn default() -> Self {
        Self { open_as: OpenAs::Tray, enter_automatically: false, recover_automatically: true, other: Map::new() }
    }
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Appearance {
    /// "graphite" | "black" | "light".
    pub theme: String,
    /// Accent color name (see the interface's palette).
    pub accent: String,
    /// "system" | "on" | "off".
    pub reduce_motion: String,
    pub high_contrast: String,
    /// Percent, on top of the Windows scale.
    pub text_scale: u32,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

impl Default for Appearance {
    fn default() -> Self {
        Self {
            theme: "graphite".into(),
            accent: "blue".into(),
            reduce_motion: "system".into(),
            high_contrast: "system".into(),
            text_scale: 100,
            other: Map::new(),
        }
    }
}

impl Appearance {
    pub const TEXT_SCALES: [u32; 5] = [90, 100, 115, 130, 150];
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Controls {
    /// Confirm with the button on the right, as on Nintendo pads.
    pub swap_confirm: bool,
    /// Pointer speed in launchers, percent.
    pub pointer_speed: u32,
    #[serde(flatten)]
    pub other: Map<String, Value>,
}

impl Default for Controls {
    fn default() -> Self {
        Self { swap_confirm: false, pointer_speed: 100, other: Map::new() }
    }
}

impl Default for Config {
    fn default() -> Self {
        Self {
            version: VERSION,
            app_language: String::new(),
            focus_monitor: String::new(),
            focus_monitor_cleared: false,
            hide_monitors: Vec::new(),
            hide_strategy: crate::desktop::DISCONNECT.into(),
            fullscreen_mode: launcher::BIG_PICTURE.into(),
            launcher: String::new(),
            rtss_path: String::new(),
            playnite_path: String::new(),
            custom_app_path: String::new(),
            custom_app_working_directory: String::new(),
            custom_app_launcher_mouse: false,
            steam_launcher_mouse: true,
            custom_app_arguments: String::new(),
            custom_app_watch_process: String::new(),
            custom_apps: Vec::new(),
            library: Library::default(),
            custom_app_id: String::new(),
            audio_device_id: String::new(),
            audio_device_name: String::new(),
            audio_auto_switch: false,
            fps_limit: 0,
            fps_overlay: rtss_overlay::EXTERNAL.into(),
            fps_overlay_layout: FpsOverlayLayout::default(),
            monitor_modes: BTreeMap::new(),
            hdr_enable: false,
            vrr_enable: false,
            low_resource_mode: false,
            session_power_plan: None,
            focus_mode_enabled: true,
            controller_layout: "auto".into(),
            console_tour_done: false,
            setup_wizard_done: false,
            session_menu_tour_done: false,
            confirmed_setup: String::new(),
            confirmed_pictures: Vec::new(),
            check_updates: true,
            beta_updates: false,
            skipped_update_version: String::new(),
            home_shortcut: 0,
            home_shortcut_action: "start".into(),
            menu_shortcut: 0,
            menu_shortcut_offered: false,
            exit_shortcut: 0,
            task_view_shortcut: 0x0020 | 0x4000,
            task_view_play_station: true,
            task_view_hints_shown: 0,
            shortcuts_onboarding_done: false,
            home_button_short_press: false,
            guide_button_gestures: true,
            close_steam_on_restore: true,
            restore_desktop_icons: true,
            hide_desktop_icons: false,
            park_pointer: true,
            auto_start_on_controller: false,
            interface_sounds: true,
            intro_animation: true,
            intro_sound: true,
            intro_style: None,
            minimize_to_tray: false,
            menu_outside_session: true,
            console_background: "auto".into(),
            console_background_image: String::new(),
            tv: TvControl::default(),
            game_profiles: Vec::new(),
            startup: Startup::default(),
            appearance: Appearance::default(),
            controls: Controls::default(),
            other: Map::new(),
        }
    }
}

impl Config {
    /// Settings for a user who has none yet.
    fn first_run() -> Self {
        Self {
            menu_shortcut: crate::shortcuts::suggested(crate::shortcuts::Slot::Menu) as i32,
            menu_outside_session: false,
            menu_shortcut_offered: true,
            ..Self::default()
        }
    }

    pub fn parse(json: &str) -> Result<Self, String> {
        let value = strip_nulls(serde_json::from_str(json).map_err(|e| e.to_string())?);
        let Value::Object(map) = value else { return Err("configuração sem objeto".into()) };
        // 1.7 reads names in any case, so files edited by hand may have them
        let known = serde_json::to_value(Self {
            session_power_plan: Some(String::new()),
            intro_style: Some(String::new()),
            focus_monitor_cleared: true,
            ..Self::default()
        })
        .map_err(|e| e.to_string())?;
        let known: Vec<&String> = known.as_object().map(|m| m.keys().collect()).unwrap_or_default();
        let mut named = Map::new();
        for (key, value) in map {
            let name = known.iter().find(|k| k.eq_ignore_ascii_case(&key)).map_or(key, |k| k.to_string());
            named.insert(name, value);
        }
        named.remove("rdr2DisplaySyncEnabled");
        // before versions were written, the file had none
        named.entry("version").or_insert(0.into());
        serde_json::from_value::<Self>(Value::Object(named)).map(Self::normalized).map_err(|e| e.to_string())
    }

    fn normalized(mut self) -> Self {
        self.hide_monitors.retain(|m| !m.trim().is_empty());
        self.custom_apps.retain(|a| !a.id.trim().is_empty());
        self.monitor_modes.retain(|k, _| !k.trim().is_empty());
        self.tv.samsung_profiles = crate::samsung::normalize_profiles(std::mem::take(&mut self.tv.samsung_profiles));
        self.session_power_plan = self.session_power_plan.filter(|p| is_guid(p));
        if !Appearance::TEXT_SCALES.contains(&self.appearance.text_scale) {
            self.appearance.text_scale = 100;
        }
        self.controls.pointer_speed = self.controls.pointer_speed.clamp(25, 300);
        // versions with a single custom program had no list
        if self.custom_apps.is_empty() && !self.custom_app_path.trim().is_empty() {
            self.custom_apps.push(CustomApp {
                id: "1".into(),
                path: self.custom_app_path.clone(),
                arguments: self.custom_app_arguments.clone(),
                working_directory: self.custom_app_working_directory.clone(),
                launcher_mouse: self.custom_app_launcher_mouse,
                watch_process: self.custom_app_watch_process.clone(),
                ..CustomApp::default()
            });
            self.custom_app_id = "1".into();
        }
        self
    }

    pub fn to_json(&self) -> Result<String, String> {
        serde_json::to_string_pretty(self).map_err(|e| e.to_string())
    }

    // ── launcher ──

    /// The launcher in use. `launcher` counts only while `fullscreenMode` still says what 2.0 wrote:
    /// otherwise 1.7 changed it since, and the user's latest choice wins.
    pub fn launcher(&self) -> LauncherId {
        let legacy = match self.fullscreen_mode.as_str() {
            launcher::CUSTOM => LauncherId::Custom(self.custom_app_id.clone()),
            other => LauncherId::parse(other).unwrap_or(LauncherId::Menu),
        };
        match LauncherId::parse(&self.launcher) {
            Some(id) if id.legacy_mode() == self.fullscreen_mode && !matches!(id, LauncherId::Custom(_)) => id,
            _ => legacy,
        }
    }

    pub fn set_launcher(&mut self, id: &LauncherId) {
        self.launcher = id.key();
        self.fullscreen_mode = id.legacy_mode().into();
        if let LauncherId::Custom(custom) = id {
            self.custom_app_id = custom.clone();
            self.refresh_selected_app();
        }
    }

    pub fn custom_app(&self, id: &str) -> Option<&CustomApp> {
        self.custom_apps.iter().find(|a| a.id == id)
    }

    /// Copies the selected program into the fields 1.7 starts it from.
    pub fn refresh_selected_app(&mut self) {
        let Some(app) = self.custom_app(&self.custom_app_id).cloned() else { return };
        self.custom_app_path = app.path;
        self.custom_app_arguments = app.arguments;
        self.custom_app_working_directory = app.working_directory;
        self.custom_app_launcher_mouse = app.launcher_mouse;
        self.custom_app_watch_process = app.watch_process;
    }

    /// Removes a program. A deleted launcher leaves no launcher selected instead of a random one.
    pub fn remove_custom_app(&mut self, id: &str) {
        if self.launcher() == LauncherId::Custom(id.into()) {
            self.set_launcher(&LauncherId::Menu);
        }
        self.custom_apps.retain(|a| a.id != id);
        if self.custom_app_id == id {
            self.custom_app_id.clear();
            self.custom_app_path.clear();
            self.custom_app_arguments.clear();
            self.custom_app_working_directory.clear();
            self.custom_app_watch_process.clear();
            self.custom_app_launcher_mouse = false;
        }
    }

    // ── screens ──

    pub fn mode_for(&self, screen: &str) -> Option<Mode> {
        self.monitor_modes.iter().find(|(k, _)| crate::display::same(k, screen)).map(|(_, m)| *m)
    }

    pub fn set_mode(&mut self, screen: &str, mode: Option<Mode>) {
        self.monitor_modes.retain(|k, _| !crate::display::same(k, screen));
        if let Some(mode) = mode {
            self.monitor_modes.insert(screen.to_string(), mode);
        }
    }

    /// Choosing the game screen also takes it off the list of screens to hide.
    pub fn set_focus_monitor(&mut self, id: &str) {
        self.focus_monitor = id.into();
        self.focus_monitor_cleared = id.is_empty();
        self.hide_monitors.retain(|h| !crate::display::same(h, id));
    }

    /// Identifies the picture setup the user already confirmed seeing.
    pub fn setup_key(&self) -> String {
        let mode = self.mode_for(&self.focus_monitor).map_or_else(|| "current".into(), |m| m.key());
        format!("{}|{mode}{}{}", self.focus_monitor, if self.hdr_enable { "|hdr" } else { "" }, if self.vrr_enable { "|vrr" } else { "" })
    }

    /// Old files name screens `\\.\DISPLAYn`. Names of screens that aren't listed now stay as they are
    /// and the version isn't raised, so the next start tries again.
    pub fn adopt_stable_ids(&mut self, screens: &[Screen]) {
        if self.version >= STABLE_IDS || screens.is_empty() {
            return;
        }
        let stable = |id: &str| screens.iter().find(|s| s.matches(id)).map_or_else(|| id.to_string(), Screen::stable_id);
        self.focus_monitor = stable(&self.focus_monitor);
        for id in &mut self.hide_monitors {
            *id = stable(id);
        }
        self.monitor_modes = std::mem::take(&mut self.monitor_modes).into_iter().map(|(k, m)| (stable(&k), m)).collect();
        let leftover = |id: &String| crate::display::is_temporary_name(id);
        if !leftover(&self.focus_monitor) && !self.hide_monitors.iter().any(leftover) {
            self.version = VERSION;
        }
    }
}

pub fn is_guid(text: &str) -> bool {
    let groups: Vec<&str> = text.trim().trim_start_matches('{').trim_end_matches('}').split('-').collect();
    groups.iter().map(|g| g.len()).eq([8, 4, 4, 4, 12]) && groups.iter().all(|g| g.bytes().all(|b| b.is_ascii_hexdigit()))
}

// ── the file ───────────────────────────────────────────────────────────────────────────────────

/// Why the settings on screen may not be the user's own. Nothing starts by itself while one is set.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ConfigWarning {
    /// The file was damaged; the previous copy is in use.
    BackupLoaded,
    /// Neither could be read: these are defaults, not the user's choices.
    DefaultsLoaded,
    TooLarge,
}

#[derive(Clone, Debug)]
pub struct Loaded {
    pub config: Config,
    pub warning: Option<ConfigWarning>,
    pub first_run: bool,
}

/// Why a save was refused. The file on disk is untouched in every case.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum SaveError {
    /// Another program changed the file since it was read.
    Changed,
    TooLarge,
    /// The file could not be read at start, so replacing it could lose settings.
    Unread(String),
    Io(String),
}

impl std::fmt::Display for SaveError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            SaveError::Changed => write!(f, "arquivo alterado por outro programa"),
            SaveError::TooLarge => write!(f, "arquivo acima do limite"),
            SaveError::Unread(e) | SaveError::Io(e) => write!(f, "{e}"),
        }
    }
}

pub struct ConfigStore {
    path: PathBuf,
    /// The exact text last read or written; None when there was no file.
    last: Option<String>,
    invalid: bool,
    failure: Option<SaveError>,
}

impl ConfigStore {
    pub fn new(path: PathBuf) -> Self {
        Self { path, last: None, invalid: false, failure: None }
    }

    pub fn path(&self) -> &Path {
        &self.path
    }

    pub fn load(&mut self) -> Loaded {
        (self.last, self.invalid, self.failure) = (None, false, None);
        let warning = match read(&self.path) {
            Ok(text) => {
                let parsed = Config::parse(&text);
                self.last = Some(text);
                match parsed {
                    Ok(config) => return Loaded { config, warning: None, first_run: false },
                    Err(e) => {
                        self.invalid = true;
                        crate::log!("Configuração: arquivo inválido ({e}), tentando a cópia anterior");
                        match read(&sibling(&self.path, ".bak")).map_err(|e| e.to_string()).and_then(|t| Config::parse(&t)) {
                            // the picture that worked may not be this older one
                            Ok(config) => {
                                return Loaded {
                                    config: Config { confirmed_setup: String::new(), ..config },
                                    warning: Some(ConfigWarning::BackupLoaded),
                                    first_run: false,
                                };
                            }
                            Err(e) => crate::log!("Configuração: cópia anterior indisponível ({e})"),
                        }
                    }
                }
                ConfigWarning::DefaultsLoaded
            }
            Err(e) if e.kind() == io::ErrorKind::NotFound => return Loaded { config: Config::first_run(), warning: None, first_run: true },
            Err(e) => {
                crate::log!("Configuração: falha na leitura ({e})");
                let large = e.kind() == io::ErrorKind::FileTooLarge;
                self.failure = Some(if large { SaveError::TooLarge } else { SaveError::Unread(e.to_string()) });
                if large { ConfigWarning::TooLarge } else { ConfigWarning::DefaultsLoaded }
            }
        };
        Loaded { config: Config::default(), warning: Some(warning), first_run: false }
    }

    /// Saves the settings. Never replaces a file that failed to load or that someone else changed.
    pub fn save(&mut self, config: &Config) -> Result<(), SaveError> {
        if let Some(failure) = &self.failure {
            return Err(failure.clone());
        }
        // files from 1.7 become version 3 here, once their screens have stable ids
        let config = if config.version == STABLE_IDS { &Config { version: VERSION, ..config.clone() } } else { config };
        let json = config.to_json().map_err(SaveError::Io)?;
        if json.len() as u64 > MAX_BYTES {
            return Err(SaveError::TooLarge);
        }
        let io_error = |e: io::Error| SaveError::Io(e.to_string());
        match &self.last {
            None => storage::write_new(&self.path, json.as_bytes(), false)
                .map_err(|e| if e.kind() == io::ErrorKind::AlreadyExists { SaveError::Changed } else { io_error(e) })?,
            Some(last) => {
                // held open so nobody writes into the file between the check and the replacement
                let mut current =
                    open(&self.path).map_err(|e| if e.kind() == io::ErrorKind::NotFound { SaveError::Changed } else { io_error(e) })?;
                let mut now = String::new();
                current.by_ref().take(MAX_BYTES + 1).read_to_string(&mut now).map_err(io_error)?;
                if now != *last {
                    return Err(SaveError::Changed);
                }
                if !self.invalid && json == *last {
                    return Ok(());
                }
                let copy = if self.invalid {
                    sibling(&self.path, &format!(".invalid-{}", stamp()))
                } else {
                    self.keep_original(last)?;
                    sibling(&self.path, ".bak")
                };
                storage::write(&copy, last.as_bytes(), false).map_err(io_error)?;
                if storage::write(&self.path, json.as_bytes(), false).is_err() {
                    // not every file system can replace a file that is still open
                    drop(current);
                    storage::write(&self.path, json.as_bytes(), false).map_err(io_error)?;
                }
            }
        }
        self.invalid = false;
        self.last = Some(json);
        Ok(())
    }

    /// Before the first save of a file from an older version: a copy that is never written again.
    fn keep_original(&self, text: &str) -> Result<(), SaveError> {
        let version = serde_json::from_str::<Value>(text)
            .ok()
            .and_then(|v| v.as_object()?.iter().find(|(k, _)| k.eq_ignore_ascii_case("version"))?.1.as_u64())
            .unwrap_or(0);
        if version >= VERSION as u64 {
            return Ok(());
        }
        match storage::write_new(&self.path.with_file_name(format!("config.v{version}-original.json")), text.as_bytes(), true) {
            Err(e) if e.kind() != io::ErrorKind::AlreadyExists => Err(SaveError::Io(e.to_string())),
            _ => Ok(()),
        }
    }
}

fn sibling(path: &Path, suffix: &str) -> PathBuf {
    let mut name = path.file_name().unwrap_or_default().to_os_string();
    name.push(suffix);
    path.with_file_name(name)
}

fn stamp() -> String {
    let now = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap_or_default();
    format!("{:x}", now.as_millis())
}

/// Readers and renames are allowed while it is open; writers in place are not.
fn open(path: &Path) -> io::Result<File> {
    let mut options = OpenOptions::new();
    options.read(true);
    #[cfg(windows)]
    {
        use std::os::windows::fs::OpenOptionsExt;
        options.share_mode(0x1 | 0x4); // FILE_SHARE_READ | FILE_SHARE_DELETE
    }
    let file = options.open(path)?;
    if file.metadata()?.len() > MAX_BYTES {
        return Err(storage::too_large());
    }
    Ok(file)
}

fn read(path: &Path) -> io::Result<String> {
    let mut text = String::new();
    open(path)?.read_to_string(&mut text)?;
    Ok(text)
}
