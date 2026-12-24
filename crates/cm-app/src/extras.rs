//! The parts of the app beside the session: TVs, updates, helper apps, play history, the windows for the
//! side panel, waking the PC, and the diagnostic report.

use std::{
    path::PathBuf,
    sync::{
        Arc,
        atomic::{AtomicBool, Ordering},
    },
    time::Duration,
};

use cm_core::{
    controller_battery,
    controller_wake::WakeDevice,
    diagnostics::{self, AppInfo, AudioInfo, ControllerInfo, DisplayInfo, Report, SystemInfo},
    games::{GameKey, GameProfile, PlayRecord, find_profile, put_profile},
    helper_apps::{APPS, App as Helper, Press, Row},
    log,
    pads::{GuideAction, PadKind},
    samsung::{self, SamsungTv},
    session::{Command, Part, Phase},
    steam::InstalledGame,
    tv::{Answer, SAMSUNG, TvError, TvStage},
    update::{Package, REPOSITORY, Update},
};
use cm_platform::{update::UpdateError, wake::Outcome, windows_list::Switchable};
use cm_ui::kit::Tone;
use futures::{StreamExt, channel::mpsc};
use gpui::{App, ClipboardItem, Context, RenderImage, SharedString};

use crate::{
    i18n::{language, t, tf},
    model::{Look, Model, load_picture, work},
    texts,
};

/// How long a new picture behind the home page fades in.
pub const BACKDROP_FADE: Duration = Duration::from_millis(420);

/// A window keeps the graphics card's copy of every picture it has drawn until it is told not to.
fn release(pictures: impl IntoIterator<Item = Arc<RenderImage>>, cx: &mut App) {
    for picture in pictures {
        cx.drop_image(picture, None);
    }
}

#[derive(Default)]
pub struct Extras {
    pub tv: TvWork,
    pub updating: Updating,
    pub installing_limiter: bool,
    pub helpers: [Row; 2],
    pub history: Option<Result<Vec<PlayRecord>, String>>,
    pub games: Option<Vec<InstalledGame>>,
    pub windows: Vec<Switchable>,
    pub wake: Option<Vec<WakeDevice>>,
    pub report: Option<SharedString>,
    pub backdrop: Backdrop,
}

#[derive(Default)]
pub struct TvWork {
    pub searching: bool,
    pub found: Option<Vec<SamsungTv>>,
    /// A test is running, and how far it got.
    pub testing: Option<Option<TvStage>>,
    pub outcome: Option<Result<Answer, TvError>>,
    stop: Arc<AtomicBool>,
}

#[derive(Default)]
pub enum Updating {
    #[default]
    Idle,
    Checking,
    Latest,
    Available(Update),
    Downloading(Update, f32),
    /// The new version is about to take over.
    Installing(Update),
    /// None: GitHub gave no answer about a new version.
    Failed(Option<UpdateError>),
}

/// The picture behind the home page.
#[derive(Default)]
pub struct Backdrop {
    key: String,
    pub picture: Option<Arc<RenderImage>>,
    /// The one before, which stays behind the new one while that fades in.
    pub previous: Option<Arc<RenderImage>>,
    /// Counts the pictures, so each fades in once.
    pub count: usize,
    pub covers: Vec<Arc<RenderImage>>,
}

impl Model {
    // ── TVs ────────────────────────────────────────────────────────────────────────────────────

    pub fn find_tvs(&mut self, cx: &mut Context<Self>) {
        self.search_tvs(false, cx);
    }

    fn search_tvs(&mut self, then_test: bool, cx: &mut Context<Self>) {
        if self.extras.tv.searching || self.extras.tv.testing.is_some() {
            return;
        }
        let stop = Arc::new(AtomicBool::new(false));
        self.extras.tv = TvWork { searching: true, stop: stop.clone(), ..TvWork::default() };
        let pc = self.pc.clone();
        let search = work("tv search", move || pc.find_tvs(stop));
        cx.spawn(async move |this, cx| {
            let found = search.await.unwrap_or(Err(TvError::Cancelled));
            let _ = this.update(cx, |this, cx| {
                this.extras.tv.searching = false;
                match found {
                    Ok(found) => {
                        let tv = &this.config.tv;
                        let chosen = samsung::choose_automatic(&found, &tv.samsung_host, &tv.mac_address, &tv.samsung_device_id).cloned();
                        this.extras.tv.found = Some(found);
                        if let Some(chosen) = chosen {
                            this.change(cx, |config| config.tv.select_samsung(&chosen));
                            if then_test {
                                this.test_tv(cx);
                            }
                        }
                    }
                    Err(TvError::Cancelled) => {}
                    Err(problem) => {
                        log!("TV: busca falhou ({})", problem.describe());
                        this.extras.tv.outcome = Some(Err(problem));
                    }
                }
                cx.notify();
            });
        })
        .detach();
        cx.notify();
    }

    /// Turns the TV on and picks its input, as entering console mode would.
    pub fn test_tv(&mut self, cx: &mut Context<Self>) {
        if self.extras.tv.testing.is_some() || self.extras.tv.searching {
            return;
        }
        if self.config.tv.provider == SAMSUNG && self.config.tv.mac_address.trim().is_empty() {
            // Nothing is known yet that could be woken.
            return self.search_tvs(true, cx);
        }
        let stop = Arc::new(AtomicBool::new(false));
        self.extras.tv = TvWork { testing: Some(None), stop: stop.clone(), found: self.extras.tv.found.take(), ..TvWork::default() };
        let (pc, settings, screen) = (self.pc.clone(), self.config.tv.clone(), self.config.focus_monitor.clone());
        let (stages, mut heard) = mpsc::unbounded();
        let test = work("tv test", move || pc.test_tv(&settings, &screen, stop, &|stage| drop(stages.unbounded_send(stage))));
        cx.spawn(async move |this, cx| {
            while let Some(stage) = heard.next().await {
                let _ = this.update(cx, |this, cx| {
                    if let Some(reached) = &mut this.extras.tv.testing {
                        *reached = Some(stage);
                        cx.notify();
                    }
                });
            }
            let outcome = test.await.unwrap_or(Err(TvError::Cancelled));
            let _ = this.update(cx, |this, cx| {
                this.extras.tv.testing = None;
                this.extras.tv.outcome = Some(match outcome {
                    Ok(turned_on) => {
                        if let Some(settings) = turned_on.settings {
                            this.change(cx, |config| config.tv = settings);
                        }
                        Ok(turned_on.answer)
                    }
                    Err(problem) => {
                        log!("TV: teste falhou ({})", problem.describe());
                        Err(problem)
                    }
                });
                this.look(Look::Displays, cx);
                cx.notify();
            });
        })
        .detach();
        cx.notify();
    }

    pub fn stop_tv(&mut self) {
        self.extras.tv.stop.store(true, Ordering::Release);
    }

    // ── updates ────────────────────────────────────────────────────────────────────────────────

    /// `asked`: the user pressed the button, so the answer is shown even when there is nothing new.
    pub fn check_for_update(&mut self, asked: bool, cx: &mut Context<Self>) {
        if matches!(self.extras.updating, Updating::Checking | Updating::Downloading(..) | Updating::Installing(_)) {
            return;
        }
        self.extras.updating = Updating::Checking;
        let (pc, wants_tests) = (self.pc.clone(), self.config.beta_updates);
        let check = work("update check", move || pc.check_for_update(wants_tests));
        cx.spawn(async move |this, cx| {
            let found = check.await.unwrap_or_else(|_| Err("worker".into()));
            let _ = this.update(cx, |this, cx| {
                this.extras.updating = match found {
                    Ok(Some(update)) => Updating::Available(update),
                    Ok(None) => Updating::Latest,
                    Err(problem) => {
                        log!("Atualização: consulta falhou ({problem})");
                        if asked { Updating::Failed(None) } else { Updating::Idle }
                    }
                };
                cx.notify();
            });
        })
        .detach();
        cx.notify();
    }

    /// Downloads and checks the new version, then hands over to it.
    pub fn install_update(&mut self, cx: &mut Context<Self>) {
        let Updating::Available(update) = &self.extras.updating else { return };
        let update = update.clone();
        let Some(asset) = update.asset.clone() else {
            self.open(&update.page);
            return;
        };
        self.extras.updating = Updating::Downloading(update.clone(), 0.);
        let pc = self.pc.clone();
        let (progress, mut heard) = mpsc::unbounded();
        let install = work("update", move || pc.install_update(&asset, &mut |share| progress.unbounded_send(share).is_ok()));
        cx.spawn(async move |this, cx| {
            while let Some(share) = heard.next().await {
                let _ = this.update(cx, |this, cx| {
                    if let Updating::Downloading(update, shown) = &mut this.extras.updating {
                        if share >= 1. {
                            this.extras.updating = Updating::Installing(update.clone());
                        } else {
                            *shown = share;
                        }
                        cx.notify();
                    }
                });
            }
            let outcome = install.await.unwrap_or_else(|_| Err(UpdateError::Disk("worker".into())));
            let _ = this.update(cx, |this, cx| {
                match outcome {
                    Ok(()) => {
                        this.extras.updating = Updating::Installing(update);
                        this.quitting = true;
                    }
                    Err(problem) => {
                        log!("Atualização: não instalada ({problem:?})");
                        this.extras.updating = Updating::Failed(Some(problem));
                    }
                }
                cx.notify();
            });
        })
        .detach();
        cx.notify();
    }

    pub fn update_note(&self) -> Option<String> {
        let Updating::Available(update) = &self.extras.updating else { return None };
        cm_core::release_notes::first_line(Some(&update.notes), language().code)
    }

    pub fn is_portable(&self) -> bool {
        self.pc.package() == Package::Portable
    }

    // ── RTSS and the helper apps ───────────────────────────────────────────────────────────────

    pub fn install_limiter(&mut self, cx: &mut Context<Self>) {
        if std::mem::replace(&mut self.extras.installing_limiter, true) {
            return;
        }
        let pc = self.pc.clone();
        let install = work("rtss setup", move || pc.install_limiter());
        cx.spawn(async move |this, cx| {
            let done = install.await.unwrap_or(false);
            let _ = this.update(cx, |this, cx| {
                this.extras.installing_limiter = false;
                if !done {
                    this.say(Tone::Caution, t("RtssNotInstalled"), cx);
                }
                this.look(Look::Tools, cx);
            });
        })
        .detach();
        cx.notify();
    }

    /// Opens ControlFS or JoyChromium over the game, or installs it first. True: it opens, so the panel
    /// should make room.
    pub fn press_helper(&mut self, app: Helper, cx: &mut Context<Self>) -> bool {
        let Some(index) = APPS.iter().position(|each| *each == app) else { return false };
        let row = &mut self.extras.helpers[index];
        let installed = row.installed;
        match row.press(installed) {
            Press::Busy => false,
            Press::ReleasePage => {
                self.open(&app.releases_page());
                false
            }
            Press::Open => {
                let pc = self.pc.clone();
                let open = work("helper app", move || pc.open_helper(app));
                if app == Helper::JoyChromium && self.session.in_session() {
                    self.engine.send(Command::BrowserOpened);
                }
                if let Some(screen) = self.session.screen.as_ref().filter(|_| !self.pc.is_pretend()) {
                    let area = screen.area;
                    drop(work("helper app window", move || cm_platform::helper_apps::cover_screen(app, area)));
                }
                cx.spawn(async move |this, cx| {
                    if !open.await.unwrap_or(false) {
                        let _ = this.update(cx, |this, cx| this.say(Tone::Bad, tf("AppDidNotOpen", &[&app.name()]), cx));
                    }
                })
                .detach();
                true
            }
            Press::Install => {
                row.install_started();
                let pc = self.pc.clone();
                let (progress, mut heard) = mpsc::unbounded();
                let install = work("helper app setup", move || pc.install_helper(app, &mut |share| drop(progress.unbounded_send(share))));
                cx.spawn(async move |this, cx| {
                    while let Some(share) = heard.next().await {
                        let _ = this.update(cx, |this, cx| {
                            this.extras.helpers[index].install_progress(share);
                            cx.notify();
                        });
                    }
                    let outcome = install.await.unwrap_or_else(|_| Err("worker".into()));
                    let _ = this.update(cx, |this, cx| {
                        if let Err(problem) = &outcome {
                            log!("{}: não instalado ({problem})", app.name());
                        }
                        this.extras.helpers[index].install_finished(outcome.is_ok());
                        cx.notify();
                    });
                })
                .detach();
                cx.notify();
                false
            }
        }
    }

    // ── games ──────────────────────────────────────────────────────────────────────────────────

    pub fn read_history(&mut self, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let read = work("history", move || pc.history());
        cx.spawn(async move |this, cx| {
            let history = read.await.unwrap_or_else(|_| Err("worker".into()));
            let _ = this.update(cx, |this, cx| {
                this.extras.history = Some(history);
                cx.notify();
            });
        })
        .detach();
    }

    /// Deletes one record, or all of them. All of them can go even when the file is damaged.
    pub fn forget_history(&mut self, record: Option<PlayRecord>, cx: &mut Context<Self>) {
        match (&mut self.extras.history, &record) {
            (Some(Ok(history)), Some(record)) => {
                history.retain(|other| (&other.key, other.started_utc) != (&record.key, record.started_utc))
            }
            (history, None) => *history = Some(Ok(Vec::new())),
            _ => return,
        }
        let pc = self.pc.clone();
        let write = work("history", move || pc.forget_history(record.as_ref()));
        cx.spawn(async move |this, cx| {
            if let Ok(Err(problem)) = write.await {
                log!("Histórico: não gravado ({problem})");
                let _ = this.update(cx, |this, cx| {
                    this.say(Tone::Bad, t("HistoryFailed"), cx);
                    this.read_history(cx);
                });
            }
        })
        .detach();
        cx.notify();
    }

    pub fn read_games(&mut self, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let read = work("games", move || pc.games());
        cx.spawn(async move |this, cx| {
            let games = read.await.unwrap_or_default();
            let _ = this.update(cx, |this, cx| {
                this.extras.games = Some(games);
                cx.notify();
            });
        })
        .detach();
    }

    /// The profile for the game that runs now, new ones with the session's present picture and sound.
    pub fn profile_of_running_game(&self) -> Option<GameProfile> {
        let game = self.session.game.as_ref()?;
        if let Some(profile) = find_profile(&self.config.game_profiles, &game.key) {
            return Some(profile.clone());
        }
        let mut profile = GameProfile { name: texts::game(&game.key, game.name.as_deref()).into(), ..GameProfile::default() };
        match &game.key {
            GameKey::Steam(id) => profile.steam_app_id = *id,
            GameKey::Program(id) => profile.executable_id = Some(id.clone()),
            GameKey::None => return None,
        }
        Some(profile)
    }

    pub fn save_profile(&mut self, profile: GameProfile, cx: &mut Context<Self>) {
        self.change(cx, |config| put_profile(&mut config.game_profiles, profile));
    }

    // ── windows, for the side panel ────────────────────────────────────────────────────────────

    pub fn read_windows(&mut self, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let read = work("windows", move || pc.windows());
        cx.spawn(async move |this, cx| {
            let windows = read.await.unwrap_or_default();
            let _ = this.update(cx, |this, cx| {
                this.extras.windows = windows;
                cx.notify();
            });
        })
        .detach();
    }

    pub fn close_window(&mut self, window: &Switchable, cx: &mut Context<Self>) {
        let (pc, window) = (self.pc.clone(), window.clone());
        let close = work("close window", move || pc.close(&window));
        cx.spawn(async move |this, cx| {
            let asked = close.await.unwrap_or(false);
            // A window with unsaved work may answer with a question of its own.
            cx.background_executor().timer(Duration::from_millis(600)).await;
            let _ = this.update(cx, |this, cx| {
                if !asked {
                    this.say(Tone::Caution, t("WindowGone"), cx);
                }
                this.read_windows(cx);
            });
        })
        .detach();
    }

    // ── controllers and the PC ─────────────────────────────────────────────────────────────────

    pub fn read_wake_devices(&mut self, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let read = work("wake devices", move || pc.wake_devices());
        cx.spawn(async move |this, cx| {
            let devices = read.await.unwrap_or_default();
            let _ = this.update(cx, |this, cx| {
                this.extras.wake = Some(devices);
                cx.notify();
            });
        })
        .detach();
    }

    pub fn allow_wake(&mut self, id: &str, cx: &mut Context<Self>) {
        let (pc, id) = (self.pc.clone(), id.to_owned());
        let ask = work("wake permission", move || pc.allow_wake(&id));
        cx.spawn(async move |this, cx| {
            let outcome = ask.await.unwrap_or(Outcome::Failed);
            let _ = this.update(cx, |this, cx| {
                match outcome {
                    Outcome::Done => {}
                    Outcome::Declined => this.say(Tone::Neutral, t("WakeDeclined"), cx),
                    Outcome::Gone => this.say(Tone::Caution, t("WakeGone"), cx),
                    Outcome::Failed => this.say(Tone::Bad, t("WakeFailed"), cx),
                }
                this.read_wake_devices(cx);
            });
        })
        .detach();
    }

    /// A tap of the Guide button opens Console Mode. Windows' own use of that button makes room for it,
    /// and gets it back with the setting.
    pub fn set_short_home(&mut self, on: bool, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let set = work("game bar", move || pc.set_takes_guide_button(!on));
        cx.spawn(async move |this, cx| {
            let done = matches!(set.await, Ok(Ok(())));
            let _ = this.update(cx, |this, cx| {
                if done {
                    this.change(cx, |config| config.home_button_short_press = on);
                } else {
                    this.say(Tone::Bad, t("GameBarFailed"), cx);
                }
            });
        })
        .detach();
    }

    /// The Guide button's gestures. True: the caller should open the panel or show the window.
    pub fn guide(&mut self, action: GuideAction) -> bool {
        match action {
            GuideAction::Steam => {
                if self.session.game.is_none() && matches!(self.session.phase, Phase::Desktop | Phase::Console) {
                    let pc = self.pc.clone();
                    drop(work("big picture", move || {
                        if pc.may_open_big_picture() {
                            pc.open_address("steam://open/bigpicture");
                        }
                    }));
                }
                false
            }
            GuideAction::ShowConsoleMode | GuideAction::Panel => true,
        }
    }

    pub fn set_starts_with_windows(&mut self, on: bool, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let set = work("startup", move || pc.set_starts_with_windows(on));
        cx.spawn(async move |this, cx| {
            let done = matches!(set.await, Ok(Ok(())));
            let _ = this.update(cx, |this, cx| {
                if !done {
                    this.say(Tone::Bad, t("StartupFailed"), cx);
                }
                this.look(Look::Account, cx);
            });
        })
        .detach();
    }

    pub fn open(&self, address: &str) {
        let (pc, address) = (self.pc.clone(), address.to_owned());
        drop(work("open", move || pc.open_address(&address)));
    }

    pub fn create_desktop_shortcut(&mut self, cx: &mut Context<Self>) {
        let pc = self.pc.clone();
        let (name, about) = (t("DesktopShortcutName"), t("DesktopShortcutAbout"));
        let create = work("shortcut", move || pc.create_desktop_shortcut(&name, &about));
        cx.spawn(async move |this, cx| {
            let created = create.await.unwrap_or_else(|_| Err("worker".into()));
            let _ = this.update(cx, |this, cx| match created {
                Ok(_) => this.say(Tone::Good, t("DesktopShortcutDone"), cx),
                Err(problem) => {
                    log!("Atalho: não criado ({problem})");
                    this.say(Tone::Bad, t("DesktopShortcutFailed"), cx);
                }
            });
        })
        .detach();
    }

    // ── the report ─────────────────────────────────────────────────────────────────────────────

    pub fn make_report(&mut self, cx: &mut Context<Self>) {
        let config = &self.config;
        let displays = self.displays.iter().map(|display| {
            let screen = &display.screen;
            DisplayInfo {
                name: screen.title(),
                mode: screen.mode().map(|mode| mode.label('.')).unwrap_or_default(),
                hdr: match display.hdr {
                    Some(true) => "on",
                    Some(false) => "off",
                    None => "unsupported",
                }
                .into(),
                active: screen.active,
                primary: screen.primary,
                focus: screen.matches(&config.focus_monitor),
                hidden: config.hide_monitors.iter().any(|id| screen.matches(id)),
            }
        });
        let audio = self.sound.as_ref().map(|sound| {
            sound
                .outputs
                .iter()
                .map(|output| AudioInfo {
                    name: output.name.clone(),
                    active: output.active,
                    is_default: output.is_default,
                    configured: output.id == config.audio_device_id,
                })
                .collect()
        });
        let controllers = self.pads.iter().map(|pad| ControllerInfo {
            name: pad.name.clone(),
            kind: match pad.kind {
                PadKind::Xbox => "Xbox",
                PadKind::PlayStation => "PlayStation",
                PadKind::Nintendo => "Nintendo",
                PadKind::Generic => "generic",
            }
            .into(),
            detail: self.batteries.iter().find(|battery| battery.id == pad.id.to_string()).map(controller_battery::describe),
        });
        let mut report = Report {
            system: Some(SystemInfo {
                app_version: crate::VERSION.into(),
                channel: if self.is_portable() { "portable" } else { "installed" }.into(),
                windows: String::new(),
                runtime: "Rust".into(),
                language: language().code.into(),
            }),
            displays: Some(displays.collect()),
            audio,
            controllers: Some(controllers.collect()),
            apps: Some(
                self.launchers
                    .iter()
                    .map(|launcher| AppInfo { name: launcher.title.to_string(), path: Some(String::new()), version: None })
                    .chain(self.limiter.iter().map(|limiter| AppInfo {
                        name: "RTSS".into(),
                        path: Some(String::new()),
                        version: Some(limiter.version.clone()),
                    }))
                    .collect(),
            ),
            launches: Some(config.launcher().key()),
            log: None,
        };
        let pc = self.pc.clone();
        let make = work("report", move || {
            if let Some(system) = &mut report.system {
                system.windows = cm_platform::system::windows_version();
            }
            report.log = Some(pc.log_lines(diagnostics::LOG_LINES));
            diagnostics::format(&report)
        });
        cx.spawn(async move |this, cx| {
            let Ok(report) = make.await else { return };
            let _ = this.update(cx, |this, cx| {
                this.extras.report = Some(report.into());
                cx.notify();
            });
        })
        .detach();
    }

    pub fn copy_report(&mut self, cx: &mut Context<Self>) {
        if let Some(report) = &self.extras.report {
            cx.write_to_clipboard(ClipboardItem::new_string(report.to_string()));
            self.say(Tone::Good, t("ReportCopied"), cx);
        }
    }

    pub fn save_report(&mut self, cx: &mut Context<Self>) {
        let Some(report) = self.extras.report.clone() else { return };
        let pc = self.pc.clone();
        let save = work("report", move || pc.save_report(&report));
        cx.spawn(async move |this, cx| {
            let saved: Result<PathBuf, String> = save.await.unwrap_or_else(|_| Err("worker".into()));
            let _ = this.update(cx, |this, cx| match saved {
                Ok(_) => this.say(Tone::Good, t("ReportSaved"), cx),
                Err(problem) => {
                    log!("Relatório: não salvo ({problem})");
                    this.say(Tone::Bad, t("ReportFailed"), cx);
                }
            });
        })
        .detach();
    }

    /// The project's own form for new issues, in the browser. Nothing is sent from here.
    pub fn send_feedback(&self) {
        let environment = diagnostics::environment(
            crate::VERSION,
            if self.is_portable() { "portable" } else { "installed" },
            &cm_platform::system::windows_version(),
            std::env::consts::ARCH,
            language().code,
        );
        self.open(&diagnostics::issue_url(REPOSITORY, "", &format!("\n\n---\n{environment}")));
    }

    // ── the picture behind the home page ───────────────────────────────────────────────────────

    /// Loads the picture for the chosen background and launcher. Does nothing while it is the same one.
    pub fn read_backdrop(&mut self, launcher: &str, cx: &mut Context<Self>) {
        let config = &self.config;
        let kind = if self.config.appearance.theme == "light" && config.console_background == "auto" {
            "gradient"
        } else {
            config.console_background.as_str()
        };
        let landscape = match launcher {
            "bigPicture" => "steam",
            "playnite" => "playnite",
            "xboxMode" => "xbox",
            _ => "neutral",
        };
        let key = match kind {
            "gradient" => "gradient".to_owned(),
            "covers" => "covers".to_owned(),
            "image" => format!("image {}", config.console_background_image),
            _ => landscape.to_owned(),
        };
        if self.extras.backdrop.key == key {
            return;
        }
        self.extras.backdrop.key = key.clone();
        let (pc, own) = (self.pc.clone(), PathBuf::from(&config.console_background_image));
        let read = work("background", move || match key.as_str() {
            "gradient" => (None, Vec::new()),
            "covers" => {
                let covers = pc
                    .covers(18)
                    .iter()
                    .filter_map(|path| std::fs::read(path).ok())
                    .filter_map(|bytes| load_picture(&bytes, 450))
                    .collect();
                (None, covers)
            }
            "steam" => (load_picture(include_bytes!("../assets/home/steam.jpg"), 2560), Vec::new()),
            "playnite" => (load_picture(include_bytes!("../assets/home/playnite.jpg"), 2560), Vec::new()),
            "xbox" => (load_picture(include_bytes!("../assets/home/xbox.jpg"), 2560), Vec::new()),
            "neutral" => (load_picture(include_bytes!("../assets/home/neutral.jpg"), 2560), Vec::new()),
            _ => (std::fs::read(own).ok().and_then(|bytes| load_picture(&bytes, 2560)), Vec::new()),
        });
        let wanted = self.extras.backdrop.key.clone();
        cx.spawn(async move |this, cx| {
            let Ok((picture, covers)) = read.await else { return };
            let _ = this.update(cx, |this, cx| {
                if this.extras.backdrop.key == wanted {
                    let backdrop = &mut this.extras.backdrop;
                    let mut old = std::mem::replace(&mut backdrop.covers, covers);
                    old.extend(std::mem::replace(&mut backdrop.previous, std::mem::replace(&mut backdrop.picture, picture)));
                    backdrop.count += 1;
                    let shown = backdrop.count;
                    release(old, cx);
                    cx.notify();
                    cx.spawn(async move |this, cx| {
                        cx.background_executor().timer(BACKDROP_FADE * 2).await;
                        let _ = this.update(cx, |this, cx| {
                            // The one before is covered by now.
                            if this.extras.backdrop.count == shown {
                                release(this.extras.backdrop.previous.take(), cx);
                                cx.notify();
                            }
                        });
                    })
                    .detach();
                }
            });
        })
        .detach();
    }

    /// The window that showed the picture is gone. The next one reads it again.
    pub fn forget_backdrop(&mut self) {
        self.extras.backdrop = Backdrop { count: self.extras.backdrop.count, ..Backdrop::default() };
    }

    // ── what the user should know first ────────────────────────────────────────────────────────

    pub fn needs_recovery(&self) -> bool {
        self.session.phase == Phase::Recovery
    }

    /// What of the last session is still waiting to be put back.
    pub fn waiting_parts(&self) -> Vec<Part> {
        let mut parts = self.session.pending.clone();
        for part in &self.left_behind {
            if !parts.contains(part) {
                parts.push(*part);
            }
        }
        parts
    }
}
