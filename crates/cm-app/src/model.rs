//! What the app knows, shared by all of its windows, and what the user can ask of it.
//!
//! Reading and changing the PC never happens on the interface's thread: a worker does it, and the
//! answer comes back here. The session itself belongs to the engine (`cm_core::engine`); this only
//! shows its state and passes on requests.

use std::{
    collections::{BTreeMap, HashSet},
    path::PathBuf,
    sync::{Arc, Mutex, PoisonError},
    time::{Duration, Instant},
};

use cm_core::{
    audio::Inventory,
    borrowed::PowerPlan,
    config::{Config, ConfigStore, ConfigWarning, OpenAs, SaveError},
    controller_battery::{BatteryReading, LowBatteryAlarm},
    controller_connect::{self, RESTORE_GRACE},
    display::{Screen, SuggestionReason, same, suggest_destination},
    display_trial::Decision,
    engine::Handle,
    games::WindowIdentity,
    helper_apps::{APPS, App as Helper},
    launcher::LauncherId,
    log,
    pads::{Pad, PadKind},
    session::{Command, Event, Part, Phase, Problem, View},
    shortcuts::{self, GUIDE, Slot},
};
use cm_platform::{
    audio::Volume,
    pointer::PointerHider,
    registration::StartsWithWindows,
    shell::{HotKeys, Shell, TrayMenu},
};
use cm_ui::{
    Accent, Base, Theme,
    kit::Tone,
    pad::{Device, Face},
};
use futures::channel::oneshot;
use gpui::{AsyncApp, Context, RenderImage, SharedString, WeakEntity};

use crate::{
    extras::{Extras, Updating},
    i18n::{self, t, tf},
    input::{Controller, Controllers, Rules},
    pc::{Display, Installed, Limiter, Modes, Pc},
    sound::{Sound, Sounds},
    texts,
};

/// A launcher as the tiles and lists show it.
#[derive(Clone)]
pub struct Launcher {
    pub id: LauncherId,
    pub title: SharedString,
    pub icon: Option<Arc<RenderImage>>,
}

pub struct Toast {
    pub id: usize,
    pub tone: Tone,
    pub text: SharedString,
}

/// Something about the PC that is read in the background.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum Look {
    Displays,
    Sound,
    Launchers,
    Tools,
    Account,
}

/// What Windows says about this account's start.
#[derive(Clone, Debug)]
pub struct AccountState {
    pub name: String,
    pub kind: cm_platform::session::Account,
    pub starts: StartsWithWindows,
}

/// Where the interface draws attention to a recording or a test of the controllers.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Pads {
    #[default]
    Normal,
    /// A shortcut is being recorded.
    Recording(Slot),
    Testing,
}

pub struct Model {
    pub pc: Pc,
    pub engine: Handle,
    pub sounds: Sounds,
    pub controllers: Option<Controllers>,
    pub shell: Option<Arc<Shell>>,
    hider: Option<PointerHider>,
    started: Instant,

    pub config: Config,
    pub warning: Option<ConfigWarning>,
    /// Why the last change of a setting isn't on disk.
    pub unsaved: Option<SaveError>,
    store: Arc<Mutex<ConfigStore>>,
    saving: bool,
    save_again: bool,

    pub session: View,
    /// When the phase last changed.
    phase_since: Instant,
    /// Why console mode didn't start, until the next attempt.
    pub problem: Option<Problem>,
    /// What the last way back couldn't put back.
    pub left_behind: Vec<Part>,
    /// The launcher closed before it showed a window.
    pub launcher_lost: bool,
    /// This start puts a desktop back without having been asked to.
    pub recovering: bool,
    quiet_until: Duration,

    pub displays: Vec<Display>,
    pub modes: BTreeMap<String, Modes>,
    pub sound: Option<Inventory>,
    pub volume: Option<Volume>,
    pub launchers: Vec<Launcher>,
    pub limiter: Option<Limiter>,
    pub power_plans: Vec<PowerPlan>,
    pub has_vrr: bool,
    pub account: Option<AccountState>,
    looking: HashSet<Look>,
    look_again: HashSet<Look>,
    looked: HashSet<Look>,

    pub pads: Vec<Controller>,
    pub batteries: Vec<BatteryReading>,
    alarms: Vec<(String, LowBatteryAlarm)>,
    pub device: Device,
    /// This account has the PC.
    pub interactive: bool,
    /// One of our windows has the keyboard.
    pub in_front: bool,
    /// The main window is on screen.
    pub visible: bool,
    pub pad_use: Pads,
    /// The buttons held while a shortcut is being recorded.
    pub capturing: u16,
    /// What the pads report while the controller test is open.
    pub tested: Vec<Pad>,
    pub pad_mouse: bool,
    pub pointer_hidden: bool,

    pub toasts: Vec<Toast>,
    next_toast: usize,
    /// The window that was in front when one of ours came over the game.
    pub game_window: Option<WindowIdentity>,
    /// The side panel is open.
    pub panel: bool,
    /// Something asked for the main window, which `ui::windows` then opens.
    pub wants_window: bool,
    /// The user went back to the game. A window of ours on its screen has nothing left to show.
    pub returned: bool,
    /// The counter chosen in the panel, until the session ends.
    pub counter: Option<&'static str>,
    pub quitting: bool,
    windows_reduce_motion: bool,
    windows_contrast: bool,
    pub extras: Extras,
}

/// What a new model is made from.
pub struct Parts {
    pub pc: Pc,
    pub engine: Handle,
    pub sounds: Sounds,
    pub controllers: Option<Controllers>,
    pub shell: Option<Arc<Shell>>,
    pub config: Config,
    pub warning: Option<ConfigWarning>,
    pub store: ConfigStore,
}

impl Model {
    pub fn new(parts: Parts) -> Self {
        let hider = parts.pc.data().map(PointerHider::new);
        Self {
            engine: parts.engine,
            sounds: parts.sounds,
            controllers: parts.controllers,
            shell: parts.shell,
            hider,
            started: Instant::now(),
            config: parts.config,
            warning: parts.warning,
            unsaved: None,
            store: Arc::new(Mutex::new(parts.store)),
            saving: false,
            save_again: false,
            session: View::default(),
            phase_since: Instant::now(),
            problem: None,
            left_behind: Vec::new(),
            launcher_lost: false,
            recovering: false,
            quiet_until: Duration::ZERO,
            displays: Vec::new(),
            modes: BTreeMap::new(),
            sound: None,
            volume: None,
            launchers: Vec::new(),
            limiter: None,
            power_plans: Vec::new(),
            has_vrr: false,
            account: None,
            looking: HashSet::new(),
            look_again: HashSet::new(),
            looked: HashSet::new(),
            pads: Vec::new(),
            batteries: Vec::new(),
            alarms: Vec::new(),
            device: Device::Mouse,
            interactive: parts.pc.is_pretend() || cm_platform::session::is_interactive(),
            in_front: false,
            visible: false,
            pad_use: Pads::Normal,
            capturing: 0,
            tested: Vec::new(),
            game_window: None,
            pad_mouse: false,
            pointer_hidden: false,
            toasts: Vec::new(),
            next_toast: 0,
            panel: false,
            wants_window: false,
            returned: false,
            counter: None,
            quitting: false,
            windows_reduce_motion: !cm_platform::system::animations_enabled(),
            windows_contrast: cm_platform::system::high_contrast(),
            extras: Extras::default(),
            pc: parts.pc,
        }
    }

    // ── settings ───────────────────────────────────────────────────────────────────────────────

    /// Changes a setting: it takes effect at once and is saved in the background.
    pub fn change(&mut self, cx: &mut Context<Self>, change: impl FnOnce(&mut Config)) {
        let before = self.config.clone();
        change(&mut self.config);
        if self.config == before {
            return;
        }
        self.engine.send(Command::Settings(Box::new(self.config.clone())));
        if self.config.app_language != before.app_language {
            self.choose_language();
        }
        if self.config.custom_apps != before.custom_apps || self.config.playnite_path != before.playnite_path {
            self.look(Look::Launchers, cx);
        }
        if self.config.rtss_path != before.rtss_path {
            self.look(Look::Tools, cx);
        }
        self.save(cx);
        self.pass_on(cx);
    }

    pub fn choose_language(&self) {
        let installer = cm_platform::registration::installer_language();
        i18n::choose(&self.config.app_language, installer.as_deref(), cm_platform::system::language());
    }

    /// Writes the settings on a worker, once more if they change meanwhile.
    pub fn save(&mut self, cx: &mut Context<Self>) {
        if std::mem::replace(&mut self.saving, true) {
            self.save_again = true;
            return;
        }
        let (store, config) = (self.store.clone(), self.config.clone());
        let saved = work("settings", move || store.lock().unwrap_or_else(PoisonError::into_inner).save(&config));
        cx.spawn(async move |this, cx| {
            let saved = saved.await.unwrap_or_else(|_| Err(SaveError::Io("worker".into())));
            let _ = this.update(cx, |this, cx| {
                this.saving = false;
                if let Err(problem) = &saved {
                    log!("Configurações: não salvas ({problem:?})");
                }
                this.unsaved = saved.err();
                cx.notify();
                if std::mem::take(&mut this.save_again) {
                    this.save(cx);
                }
            });
        })
        .detach();
    }

    /// Writes what a worker hasn't written yet. Only for the moment the app closes.
    pub fn save_now(&mut self) {
        if self.saving || self.save_again {
            let _ = self.store.lock().unwrap_or_else(PoisonError::into_inner).save(&self.config);
        }
    }

    /// Takes the settings file as it is now after another program changed it, or replaces a damaged one.
    pub fn reload_settings(&mut self, cx: &mut Context<Self>) {
        let store = self.store.clone();
        let loaded = work("settings", move || store.lock().unwrap_or_else(PoisonError::into_inner).load());
        cx.spawn(async move |this, cx| {
            let Ok(loaded) = loaded.await else { return };
            let _ = this.update(cx, |this, cx| {
                this.config = loaded.config;
                this.warning = loaded.warning;
                this.unsaved = None;
                this.engine.send(Command::Settings(Box::new(this.config.clone())));
                this.choose_language();
                this.pass_on(cx);
            });
        })
        .detach();
    }

    /// Goes on with the settings on screen after the file turned out damaged. The damaged one is kept
    /// beside the new one.
    pub fn keep_settings(&mut self, cx: &mut Context<Self>) {
        self.warning = None;
        self.save(cx);
        self.pass_on(cx);
    }

    // ── the session ────────────────────────────────────────────────────────────────────────────

    /// The page just changed under the user's finger: the second press of a double one shouldn't undo
    /// what the first one did.
    pub fn just_changed(&self) -> bool {
        self.phase_since.elapsed() < Duration::from_millis(700)
    }

    /// Enters console mode, or opens a launcher from the menu inside it.
    pub fn enter(&mut self, launcher: Option<&LauncherId>, cx: &mut Context<Self>) {
        if let Some(id) = launcher {
            self.change(cx, |config| config.set_launcher(id));
        }
        self.problem = None;
        self.launcher_lost = false;
        self.left_behind.clear();
        let config = Box::new(self.config.clone());
        let command = match self.session.phase {
            Phase::Console => Command::Launch(config),
            _ => Command::Start { ask: self.needs_a_look(), config },
        };
        if !self.engine.forward(command) {
            log!("Início: pedido ignorado, outra operação em andamento");
        }
        cx.notify();
    }

    /// The first time with these screens, someone has to say they see the picture. With nothing about
    /// the picture changing there is nothing to ask.
    fn needs_a_look(&self) -> bool {
        let config = &self.config;
        if config.setup_key() == config.confirmed_setup {
            return false;
        }
        let stays = self.game_screen().is_some_and(|display| {
            display.screen.is_running()
                && (self.on_screens() == 1 || (display.screen.primary && config.hide_monitors.is_empty()))
                && config
                    .mode_for(&display.screen.stable_id())
                    .is_none_or(|mode| display.screen.mode().is_some_and(|now| mode.fits(&now, false)))
                && (!config.hdr_enable || display.hdr != Some(false))
        });
        !stays
    }

    pub fn leave(&mut self, cx: &mut Context<Self>) {
        self.launcher_lost = false;
        self.engine.back();
        cx.notify();
    }

    /// The tray's and the keyboard's one action.
    pub fn toggle(&mut self, cx: &mut Context<Self>) {
        match self.session.phase {
            Phase::Desktop => self.enter(None, cx),
            Phase::Entering | Phase::Console => self.leave(cx),
            Phase::Recovery => self.recover(cx),
            Phase::Restoring => {}
        }
    }

    pub fn recover(&mut self, cx: &mut Context<Self>) {
        self.problem = None;
        self.engine.recover(false);
        cx.notify();
    }

    /// Brings the desktop back, whatever is going on.
    pub fn rescue(&mut self, cx: &mut Context<Self>) {
        (self.problem, self.launcher_lost) = (None, false);
        self.engine.rescue();
        cx.notify();
    }

    pub fn heard(&mut self, event: Event, cx: &mut Context<Self>) {
        match event {
            Event::View(view) => {
                let before = std::mem::replace(&mut self.session, *view);
                self.session_changed(&before, cx);
            }
            Event::NotStarted(problem) => {
                log!("Início: não começou ({problem:?})");
                self.play(Sound::Back);
                self.problem = (!matches!(problem, Problem::CalledOff)).then_some(problem);
            }
            Event::Refused(problem) => {
                let (title, _) = texts::problem(&problem, self);
                self.say(Tone::Bad, title, cx);
            }
            Event::Skipped(part) => self.say(Tone::Caution, texts::skipped(part), cx),
            Event::SetupConfirmed(key) => self.change(cx, |config| config.confirmed_setup = key),
            Event::PictureConfirmed(key) => self.change(cx, |config| {
                config.confirmed_pictures.retain(|known| *known != key);
                config.confirmed_pictures.push(key);
                let extra = config.confirmed_pictures.len().saturating_sub(40);
                config.confirmed_pictures.drain(..extra);
            }),
            Event::PictureTried(decision) => {
                match decision {
                    Decision::Unchanged | Decision::Accepted => {}
                    Decision::Reverted => self.say(Tone::Neutral, t("PictureReverted"), cx),
                    Decision::Failed => self.say(Tone::Bad, t("PictureFailed"), cx),
                    Decision::Pending => self.say(Tone::Bad, t("PicturePending"), cx),
                }
                self.look(Look::Displays, cx);
            }
            Event::LauncherClosed { lost } => self.launcher_lost = lost,
            Event::TelevisionMoved(settings) => self.change(cx, |config| config.tv = *settings),
            Event::HistoryChanged => self.read_history(cx),
            Event::Back(parts) => {
                if std::mem::take(&mut self.recovering) && parts.is_empty() {
                    self.say(Tone::Neutral, t("RecoveredByItself"), cx);
                }
                self.quiet_until = self.started.elapsed() + RESTORE_GRACE;
                self.left_behind = parts;
                self.look(Look::Displays, cx);
                self.look(Look::Sound, cx);
            }
        }
        cx.notify();
    }

    fn session_changed(&mut self, before: &View, cx: &mut Context<Self>) {
        if before.phase != self.session.phase {
            self.phase_since = Instant::now();
        }
        if before.in_session() != self.session.in_session() {
            // Both only make sense inside the session they were chosen in.
            self.pad_mouse = false;
            self.counter = None;
            self.hide_pointer(false);
        }
        if self.session.phase == Phase::Entering {
            self.launcher_lost = false;
        }
        if before.output != self.session.output {
            self.look(Look::Sound, cx);
        }
        self.pass_on(cx);
    }

    pub fn hide_pointer(&mut self, hide: bool) {
        self.pointer_hidden = hide;
        if let Some(hider) = &self.hider {
            hider.set_hidden(hide);
        }
    }

    /// Tells the other threads what follows from the settings and the session.
    pub fn pass_on(&mut self, cx: &mut Context<Self>) {
        let phase = self.session.phase;
        cx.set_reduce_motion(match self.config.appearance.reduce_motion.as_str() {
            "on" => true,
            "off" => false,
            _ => self.windows_reduce_motion,
        });
        if let Some(controllers) = &self.controllers {
            controllers.set_rules(self.rules());
        }
        if let Some(shell) = &self.shell {
            shell.set_hot_keys(HotKeys { emergency: phase != Phase::Desktop, toggle: true });
            let toggle = match phase {
                Phase::Desktop => t("EnterConsoleMode"),
                Phase::Recovery => t("RestoreDesktop"),
                _ => t("BackToDesktop"),
            };
            let panel = phase == Phase::Console || (phase == Phase::Desktop && self.config.menu_outside_session);
            shell.set_menu(TrayMenu {
                tooltip: format!("Console Mode\n{}", texts::phase(phase)),
                show: t("ShowWindow").into(),
                toggle: toggle.into(),
                toggle_enabled: phase != Phase::Restoring && self.warning.is_none(),
                panel: panel.then(|| t("SessionPanel").into()),
                quit: t("Quit").into(),
                closing: t("PhaseRestoring").into(),
            });
        }
        cx.notify();
    }

    fn rules(&self) -> Rules {
        let (config, phase) = (&self.config, self.session.phase);
        let active = phase == Phase::Console;
        let masks = shortcuts::masks(config);
        let shows = config.home_shortcut_action == "show";
        let mut holds = [0; 4];
        if self.pad_use == Pads::Normal {
            let when = |slot: Slot, on: bool| if on { masks[slot.index()] } else { 0 };
            holds[Slot::Home.index()] = when(Slot::Home, shows || phase == Phase::Desktop);
            holds[Slot::Menu.index()] = when(Slot::Menu, active || (config.menu_outside_session && phase == Phase::Desktop));
            holds[Slot::Exit.index()] = when(Slot::Exit, phase != Phase::Desktop);
            holds[Slot::TaskView.index()] = when(Slot::TaskView, true);
        }
        Rules {
            interactive: self.interactive,
            in_front: self.in_front,
            holds,
            chords: masks,
            quick_home: config.home_button_short_press && masks[Slot::Home.index()] == GUIDE,
            guide_gestures: config.guide_button_gestures && self.pad_use == Pads::Normal,
            swap_confirm: config.controls.swap_confirm,
            task_view_playstation: config.task_view_play_station,
            recording: matches!(self.pad_use, Pads::Recording(_)),
            testing: self.pad_use == Pads::Testing,
            launcher: self.session.pointer.clone().filter(|_| active),
            mouse: self.pad_mouse && active,
            pointer_speed: config.controls.pointer_speed,
        }
    }

    /// Gives the controllers to a recording or a test, or back to the app.
    pub fn use_pads(&mut self, pad_use: Pads, cx: &mut Context<Self>) {
        self.pad_use = pad_use;
        self.capturing = 0;
        self.tested.clear();
        self.pass_on(cx);
    }

    // ── what is connected ──────────────────────────────────────────────────────────────────────

    /// Reads one thing about the PC again. Asking while it is being read asks for one more time.
    pub fn look(&mut self, what: Look, cx: &mut Context<Self>) {
        if !self.looking.insert(what) {
            self.look_again.insert(what);
            return;
        }
        let (pc, config) = (self.pc.clone(), self.config.clone());
        macro_rules! read {
            ($read:expr, $take:expr) => {{
                let found = work("discovery", $read);
                cx.spawn(async move |this: WeakEntity<Self>, cx: &mut AsyncApp| {
                    let found = found.await;
                    let _ = this.update(cx, |this, cx| {
                        this.looking.remove(&what);
                        this.looked.insert(what);
                        if let Ok(found) = found {
                            let take: fn(&mut Self, _, &mut Context<Self>) = $take;
                            take(this, found, cx);
                        }
                        cx.notify();
                        if this.look_again.remove(&what) {
                            this.look(what, cx);
                        }
                    });
                })
                .detach();
            }};
        }
        match what {
            Look::Displays => read!(
                move || {
                    let displays = pc.displays();
                    let modes =
                        displays.iter().map(|display| (display.screen.stable_id(), pc.modes(&display.screen))).collect::<BTreeMap<_, _>>();
                    (displays, modes)
                },
                |this, (displays, modes): (Vec<Display>, BTreeMap<String, Modes>), cx| {
                    this.modes = modes;
                    let screens: Vec<Screen> = displays.iter().map(|display| display.screen.clone()).collect();
                    this.displays = displays;
                    if this.warning.is_none() {
                        this.change(cx, |config| config.adopt_stable_ids(&screens));
                    }
                }
            ),
            Look::Sound => read!(move || (pc.sound(), pc.volume()), |this, (sound, volume), _| {
                this.sound = sound;
                this.volume = volume;
            }),
            Look::Launchers => read!(
                move || pc
                    .launchers(&config)
                    .into_iter()
                    .map(|found| {
                        let icon = pc.icon(&found).and_then(render);
                        (found, icon)
                    })
                    .collect::<Vec<_>>(),
                |this, found: Vec<(Installed, Option<Arc<RenderImage>>)>, _| {
                    this.launchers = found
                        .into_iter()
                        .map(|(found, icon)| Launcher { title: texts::launcher(&found.id, &this.config), id: found.id, icon })
                        .collect();
                }
            ),
            Look::Tools => read!(
                move || (pc.limiter(&config), pc.power_plans(), pc.has_variable_refresh(), APPS.map(|app| pc.has_helper(app))),
                |this, (limiter, plans, has_vrr, helpers), _| {
                    (this.limiter, this.power_plans, this.has_vrr) = (limiter, plans, has_vrr);
                    for (row, installed) in this.extras.helpers.iter_mut().zip(helpers) {
                        row.menu_opened(installed);
                    }
                }
            ),
            Look::Account => read!(move || (pc.person(), pc.starts_with_windows()), |this, (person, starts): (crate::pc::Person, _), _| {
                this.account = Some(AccountState { name: person.name, kind: person.kind, starts });
            }),
        }
    }

    /// Whether something has been read at least once, so an empty list means there is nothing.
    pub fn knows(&self, what: Look) -> bool {
        self.looked.contains(&what)
    }

    pub fn is_looking(&self, what: Look) -> bool {
        self.looking.contains(&what)
    }

    /// The chosen game screen, when Windows knows it at the moment.
    pub fn game_screen(&self) -> Option<&Display> {
        let id = &self.config.focus_monitor;
        self.displays.iter().find(|display| !id.is_empty() && display.screen.matches(id) && !display.screen.saved_only)
    }

    pub fn display(&self, id: &str) -> Option<&Display> {
        self.displays.iter().find(|display| display.screen.matches(id))
    }

    /// The screens Windows knows, and those in the settings it doesn't see at the moment.
    pub fn all_displays(&self) -> Vec<Display> {
        let mut all = self.displays.clone();
        let saved = std::iter::once(&self.config.focus_monitor).chain(&self.config.hide_monitors);
        for id in saved.filter(|id| !id.trim().is_empty()) {
            if !all.iter().any(|display| display.screen.matches(id)) {
                all.push(Display { screen: Screen::remembered(id), hdr: None });
            }
        }
        all
    }

    /// A screen's name. Two of the same kind are told apart by the number Windows gives them.
    pub fn screen_name(&self, screen: &Screen) -> String {
        let title = screen.title();
        let twins = self.displays.iter().filter(|display| display.screen.title() == title).count();
        let number = screen.name.trim_start_matches(|c: char| !c.is_ascii_digit());
        if twins > 1 && !number.is_empty() { format!("{title} ({number})") } else { title }
    }

    pub fn clear_screen(&mut self, cx: &mut Context<Self>) {
        self.change(cx, |config| config.set_focus_monitor(""));
    }

    /// Notes what the user was in before one of our windows opens over it.
    pub fn remember_game(&mut self) {
        use cm_platform::windows_list;
        // one of ours in front leaves what was remembered: the game is still under it
        if windows_list::process_of(windows_list::foreground()) != std::process::id() {
            self.game_window = windows_list::in_front();
        }
    }

    /// Brings back the window the user was in, else the one on top of the game screen. Ours closes then.
    pub fn return_to_game(&mut self, cx: &mut Context<Self>) {
        if self.pc.is_pretend() {
            return;
        }
        if self.session.in_session() && self.session.launcher.is_none() {
            // Console Mode's own menu was in front, not a game.
            return self.show_window(cx);
        }
        let (pc, before, area) = (self.pc.clone(), self.game_window.clone(), self.session.screen.as_ref().map(|screen| screen.area));
        let done = work("return to game", move || {
            use cm_platform::windows_list;
            if before.is_some_and(|window| windows_list::return_to(&window)) {
                return;
            }
            let Some(area) = area else { return };
            if let Some(window) = pc.windows().iter().find(|window| windows_list::is_on(window.identity.handle, area)) {
                pc.switch_to(window);
            }
        });
        cx.spawn(async move |model, cx| {
            let _ = done.await;
            let _ = model.update(cx, |model, cx| {
                model.returned = true;
                cx.notify();
            });
        })
        .detach();
    }

    pub fn show_window(&mut self, cx: &mut Context<Self>) {
        self.wants_window = true;
        cx.notify();
    }

    pub fn open_data_folder(&self) {
        let pc = self.pc.clone();
        drop(work("data folder", move || pc.open_data_folder()));
    }

    fn on_screens(&self) -> usize {
        self.displays.iter().filter(|display| display.screen.active).count()
    }

    pub fn suggestion(&self) -> Option<(Display, SuggestionReason)> {
        let screens: Vec<Screen> = self.displays.iter().map(|display| display.screen.clone()).collect();
        let (screen, reason) = suggest_destination(&screens)?;
        Some((self.display(&screen.stable_id())?.clone(), reason))
    }

    /// Chooses the game screen and turns the others off while playing, unless there are none.
    pub fn choose_screen(&mut self, id: &str, cx: &mut Context<Self>) {
        let others: Vec<String> = self
            .displays
            .iter()
            .filter(|display| display.screen.active && !display.screen.matches(id))
            .map(|display| display.screen.stable_id())
            .collect();
        let first_choice = self.config.focus_monitor.is_empty() && !self.config.focus_monitor_cleared;
        self.change(cx, |config| {
            let previous = std::mem::take(&mut config.focus_monitor);
            config.set_focus_monitor(id);
            config.focus_monitor_cleared = false;
            if first_choice {
                config.hide_monitors = others;
            } else if !previous.is_empty() && !same(&previous, id) && !config.hide_monitors.is_empty() {
                // The screen that was for playing now goes dark like the others did.
                config.hide_monitors.push(previous);
            }
        });
    }

    /// The sound to use: chosen, or found by itself.
    pub fn output_title(&self) -> SharedString {
        let config = &self.config;
        if let Some(id) = &self.session.output
            && let Some(output) = self.sound.as_ref().and_then(|sound| sound.find(id))
        {
            return output.name.clone().into();
        }
        if config.audio_auto_switch {
            return t("SoundAutomatic");
        }
        if config.audio_device_id.is_empty() {
            return t("SoundUnchanged");
        }
        let known = self.sound.as_ref().map(|sound| sound.outputs.as_slice()).unwrap_or_default();
        cm_core::audio::saved_name(known, &config.audio_device_id, &config.audio_device_name).into()
    }

    /// Uses this output from now on: in a session until it ends, on the desktop for good.
    pub fn use_output_now(&mut self, endpoint: &str, cx: &mut Context<Self>) {
        self.engine.send(Command::Output(endpoint.to_owned()));
        cx.spawn(async move |this, cx| {
            cx.background_executor().timer(Duration::from_millis(400)).await;
            let _ = this.update(cx, |this, cx| this.look(Look::Sound, cx));
        })
        .detach();
    }

    pub fn change_volume(&mut self, by: i32, mute: Option<bool>, cx: &mut Context<Self>) {
        let Some(volume) = &mut self.volume else { return };
        let Some(percent) = volume.percent else { return };
        let next = (percent as i32 + by).clamp(0, 100) as u8;
        volume.muted = mute.unwrap_or(volume.muted && by <= 0);
        volume.percent = Some(next);
        let (pc, volume) = (self.pc.clone(), volume.clone());
        drop(work("volume", move || {
            if let Err(problem) = pc.set_volume(&volume.endpoint, volume.percent, volume.muted) {
                log!("Volume: não alterado ({problem})");
            }
        }));
        cx.notify();
    }

    // ── launchers ──────────────────────────────────────────────────────────────────────────────

    pub fn launcher_title(&self) -> SharedString {
        texts::launcher(&self.config.launcher(), &self.config)
    }

    pub fn launcher(&self, id: &LauncherId) -> Option<&Launcher> {
        self.launchers.iter().find(|launcher| launcher.id == *id)
    }

    // ── controllers ────────────────────────────────────────────────────────────────────────────

    pub fn face(&self, kind: PadKind) -> Face {
        match (self.config.controller_layout.as_str(), kind) {
            ("xbox", _) => Face::Xbox,
            ("playstation", _) => Face::PlayStation,
            (_, PadKind::PlayStation) => Face::PlayStation,
            (_, PadKind::Nintendo) => Face::Nintendo,
            _ => Face::Xbox,
        }
    }

    /// Whether shortcuts are written with PlayStation names.
    pub fn playstation(&self) -> bool {
        self.face(self.pads.first().map_or(PadKind::Generic, |pad| pad.kind)) == Face::PlayStation
    }

    pub fn shortcut_text(&self, mask: u16) -> SharedString {
        match mask {
            0 => t("ShortcutNone"),
            GUIDE => {
                if self.playstation() {
                    "PS".into()
                } else {
                    t("GuideButton")
                }
            }
            mask => shortcuts::format(mask, self.playstation()).into(),
        }
    }

    pub fn touched(&mut self, kind: PadKind, cx: &mut Context<Self>) {
        self.uses(Device::Pad { face: self.face(kind), swapped: self.config.controls.swap_confirm }, cx);
    }

    /// Notes what the user holds. It changes only the hints on screen.
    pub fn uses(&mut self, device: Device, cx: &mut Context<Self>) {
        if self.device != device {
            self.device = device;
            cx.notify();
        }
    }

    pub fn batteries_read(&mut self, batteries: Vec<BatteryReading>, cx: &mut Context<Self>) {
        self.alarms.retain(|(id, _)| batteries.iter().any(|battery| battery.id == *id));
        for battery in &batteries {
            if !self.alarms.iter().any(|(id, _)| *id == battery.id) {
                self.alarms.push((battery.id.clone(), LowBatteryAlarm::new()));
            }
            let alarm = self.alarms.iter_mut().find(|(id, _)| *id == battery.id);
            if alarm.and_then(|(_, alarm)| alarm.update(battery.percent, battery.charging)).is_some() {
                self.say(Tone::Caution, tf("BatteryLow", &[&battery.name, &battery.percent]), cx);
            }
        }
        if self.batteries != batteries {
            self.batteries = batteries;
            cx.notify();
        }
    }

    /// Whether a controller that was just turned on should start console mode.
    pub fn connecting_starts(&self) -> bool {
        let can = self.config.auto_start_on_controller
            && self.interactive
            && !self.visible
            && self.session.phase == Phase::Desktop
            && self.warning.is_none();
        controller_connect::should_trigger(self.started.elapsed(), Duration::ZERO, self.quiet_until, can)
    }

    /// Whether closing the window leaves the app running in the tray.
    pub fn stays_in_tray(&self) -> bool {
        let config = &self.config;
        self.shell.is_some()
            && (config.minimize_to_tray
                || config.guide_button_gestures
                || config.auto_start_on_controller
                || shortcuts::masks(config)[Slot::Home.index()] != 0
                || config.startup.open_as == OpenAs::Tray
                || self.session.phase != Phase::Desktop)
    }

    // ── appearance and news ────────────────────────────────────────────────────────────────────

    pub fn theme(&self) -> Theme {
        let look = &self.config.appearance;
        let contrast = match look.high_contrast.as_str() {
            "on" => true,
            "off" => false,
            _ => self.windows_contrast,
        };
        Theme::new(Base::parse(&look.theme), Accent::parse(&look.accent), contrast)
    }

    pub fn windows_look_changed(&mut self, cx: &mut Context<Self>) {
        self.windows_reduce_motion = !cm_platform::system::animations_enabled();
        self.windows_contrast = cm_platform::system::high_contrast();
        self.pass_on(cx);
    }

    /// Short news, gone after a few seconds.
    pub fn say(&mut self, tone: Tone, text: impl Into<SharedString>, cx: &mut Context<Self>) {
        let (id, text) = (self.next_toast, text.into());
        self.next_toast += 1;
        self.toasts.retain(|toast| toast.text != text);
        let extra = (self.toasts.len() + 1).saturating_sub(3);
        self.toasts.drain(..extra);
        let stay = Duration::from_millis(3500 + 45 * text.chars().count().min(160) as u64);
        self.toasts.push(Toast { id, tone, text });
        cx.spawn(async move |this, cx| {
            cx.background_executor().timer(stay).await;
            let _ = this.update(cx, |this, cx| {
                this.toasts.retain(|toast| toast.id != id);
                cx.notify();
            });
        })
        .detach();
        cx.notify();
    }

    /// Sounds answer the controller, and only when the user wants them.
    pub fn play(&self, sound: Sound) {
        if self.config.interface_sounds && self.device.is_pad() {
            self.sounds.play(sound);
        }
    }

    pub fn has_update(&self) -> bool {
        matches!(&self.extras.updating, Updating::Available(update) if update.version != self.config.skipped_update_version)
    }
}

/// Runs something that may block on a thread of its own.
pub fn work<T: Send + 'static>(name: &str, work: impl FnOnce() -> T + Send + 'static) -> oneshot::Receiver<T> {
    let (done, result) = oneshot::channel();
    let started = std::thread::Builder::new().name(name.into()).spawn(move || {
        let _ = done.send(work());
    });
    if let Err(problem) = started {
        log!("Tarefa {name}: não iniciada ({problem})");
    }
    result
}

/// A picture from Windows as GPUI draws it: both keep blue first.
pub fn render(picture: cm_platform::programs::Picture) -> Option<Arc<RenderImage>> {
    let buffer = image::RgbaImage::from_raw(picture.width, picture.height, picture.pixels)?;
    Some(Arc::new(RenderImage::new(vec![image::Frame::new(buffer)])))
}

/// Reads a picture file, no larger than `longest` pixels on a side.
pub fn load_picture(bytes: &[u8], longest: u32) -> Option<Arc<RenderImage>> {
    let picture = image::load_from_memory(bytes).ok()?;
    let picture = if picture.width().max(picture.height()) > longest {
        picture.resize(longest, longest, image::imageops::FilterType::Triangle)
    } else {
        picture
    };
    let mut pixels = picture.into_rgba8();
    for pixel in pixels.pixels_mut() {
        pixel.0.swap(0, 2);
    }
    Some(Arc::new(RenderImage::new(vec![image::Frame::new(pixels)])))
}

impl Model {
    pub fn helper(&self, app: Helper) -> &cm_core::helper_apps::Row {
        &self.extras.helpers[APPS.iter().position(|each| *each == app).unwrap_or(0)]
    }

    /// A path the user picked, as text for the settings.
    pub fn path_text(path: PathBuf) -> String {
        path.to_string_lossy().into_owned()
    }
}
