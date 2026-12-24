//! Which windows are open, and where. Each one exists only while it has something to show: closing the
//! main window to the tray frees all it held, and opening it on the television means a new one there.
//!
//! Everything the other threads report arrives here first, as one stream of messages.

use std::{cell::RefCell, rc::Rc, sync::mpsc::SyncSender, time::Duration};

use cm_core::{
    control,
    display::Rect,
    log,
    pads::{Action, GuideAction},
    session::{Event, Phase},
    shortcuts::Slot,
};
use cm_platform::{shell::ShellEvent, windows_list};
use gpui::{
    AnyWindowHandle, App, AppContext, Bounds, Context, Entity, Subscription, TitlebarOptions, Window, WindowBackgroundAppearance,
    WindowBounds, WindowHandle, WindowKind, WindowOptions, px, size,
};

use crate::{
    input::Input,
    model::{Look, Model},
    ui::{
        Host,
        confirm::Confirm,
        graphics::{self, Graphics},
        handle_of,
        notice::Notice,
        panel::Panel,
        press,
        root::Root,
    },
};

pub enum Message {
    Engine(Event),
    Shell(ShellEvent),
    Input(Input),
    /// Another start of the program, or a link, asks for something.
    Command(control::Command),
    /// The pipe does, and waits until it is under way. The answer is the launcher in the settings.
    Pipe(Option<control::Command>, SyncSender<String>),
    /// Something about the sound changed.
    Sound,
}

struct Opened<V: 'static> {
    handle: WindowHandle<V>,
    view: Entity<V>,
    /// Its number in Windows.
    number: isize,
}

impl<V: Host> Opened<V> {
    fn update<R>(&self, cx: &mut App, run: impl FnOnce(&Entity<V>, &mut Window, &mut App) -> R) -> Option<R> {
        AnyWindowHandle::from(self.handle).update(cx, |_, window, cx| run(&self.view, window, cx)).ok()
    }

    fn close(self, cx: &mut App) {
        self.update(cx, |_, window, _| window.remove_window());
    }

    /// Puts it on an area of the desktop. GPUI misses the new size when it comes in the middle of an update,
    /// as here, and would go on drawing for the old one.
    fn put(&self, area: Rect, cx: &mut App) {
        windows_list::set_bounds(self.number, area);
        self.update(cx, |_, window, cx| window.bounds_changed(cx));
    }

    fn put_back(&self, was: &windows_list::Placement, cx: &mut App) {
        windows_list::put_back(self.number, was);
        self.update(cx, |_, window, cx| window.bounds_changed(cx));
    }

    fn press(&self, action: Action, cx: &mut App) {
        self.update(cx, |view, window, cx| press(view, action, window, cx));
    }

    fn scroll(&self, pages: f32, cx: &mut App) {
        self.update(cx, |view, window, cx| {
            view.read(cx).nav().scroll(window.viewport_size().height * pages, window);
        });
    }
}

/// One of the windows. GPUI opens them a moment later than asked, and by then the wish may be gone.
enum Held<V: 'static> {
    Closed,
    /// Asked for, by the number of the request.
    Opening(usize),
    Open(Opened<V>),
}

impl<V: Host> Held<V> {
    fn get(&self) -> Option<&Opened<V>> {
        if let Held::Open(opened) = self { Some(opened) } else { None }
    }

    fn is_closed(&self) -> bool {
        matches!(self, Held::Closed)
    }

    /// Closes it, also when it isn't there yet.
    fn close(&mut self, cx: &mut App) {
        if let Held::Open(opened) = std::mem::replace(self, Held::Closed) {
            opened.close(cx);
        }
    }
}

/// Where the main window is.
#[derive(Clone, Copy, PartialEq)]
enum Place {
    Desk,
    /// It covers the game screen.
    Screen(Rect),
}

/// What decides about the main window, to notice when it changes.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Stage {
    Desk,
    OnTheWay,
    /// Console Mode's own menu is what the game screen shows.
    Menu,
    Opening,
    /// A launcher or a game is on the game screen.
    Playing,
}

/// How the main window lies on the desk, for the next one and for this one.
struct Lying {
    bounds: WindowBounds,
    placement: Option<windows_list::Placement>,
}

/// What a start is for, until the engine has said how it found the PC.
pub struct Start {
    pub command: control::Command,
    /// Windows started it with the account.
    pub with_windows: bool,
    /// It is only here to finish what an interrupted session left.
    pub recovers: bool,
}

/// How often a window that couldn't be opened is asked for again.
const TRIES: usize = 10;

pub struct Windows {
    model: Entity<Model>,
    main: Held<Root>,
    place: Place,
    /// The main window starts out minimized.
    minimize: bool,
    panel: Held<Panel>,
    /// The panel had the keyboard. Losing it again closes the panel.
    panel_was_active: bool,
    confirm: Held<Confirm>,
    /// The question it is about.
    asked: Option<u64>,
    notice: Held<Notice>,
    pub(super) graphics: Graphics,
    /// Counts the windows asked for.
    count: usize,
    stage: Stage,
    /// The main window was open on the desk before console mode took over.
    desk_was_open: bool,
    /// How it lay there.
    desk: Option<Lying>,
    /// Windows that couldn't be opened, since the last one that could.
    failed: usize,
    start: Option<Start>,
    intro_due: bool,
    quitting: bool,
    _watch: Subscription,
}

impl Windows {
    pub fn new(model: Entity<Model>, start: Start, cx: &mut Context<Self>) -> Self {
        let watch = cx.observe(&model, |windows, _, cx| windows.arrange(cx));
        Self {
            model,
            main: Held::Closed,
            place: Place::Desk,
            minimize: false,
            panel: Held::Closed,
            panel_was_active: false,
            confirm: Held::Closed,
            asked: None,
            notice: Held::Closed,
            graphics: Graphics::default(),
            count: 0,
            stage: Stage::Desk,
            desk_was_open: false,
            desk: None,
            failed: 0,
            start: Some(start),
            intro_due: true,
            quitting: false,
            _watch: watch,
        }
    }

    // ── what the other threads say ─────────────────────────────────────────────────────────────

    pub fn heard(&mut self, message: Message, cx: &mut Context<Self>) {
        match message {
            Message::Engine(event) => {
                let first = matches!(event, Event::View(_));
                // Someone who isn't looking at the window should still learn why nothing happened.
                let needs_window = match &event {
                    Event::NotStarted(problem) => !matches!(problem, cm_core::session::Problem::CalledOff),
                    Event::Back(left) => !left.is_empty(),
                    _ => false,
                };
                self.model.update(cx, |model, cx| {
                    model.heard(event, cx);
                    if needs_window {
                        model.show_window(cx);
                    }
                });
                if first && let Some(start) = self.start.take() {
                    self.begin(start, cx);
                }
            }
            Message::Shell(event) => self.shell(event, cx),
            Message::Input(input) => self.input(input, cx),
            Message::Command(command) => self.command(command, cx),
            Message::Pipe(command, answer) => {
                if let Some(command) = command {
                    self.command(command, cx);
                }
                let _ = answer.try_send(self.model.read(cx).config.fullscreen_mode.clone());
            }
            Message::Sound => self.model.update(cx, |model, cx| model.look(Look::Sound, cx)),
        }
    }

    /// The engine is there and knows whether the last session ended well. Now the start can do what it is for.
    fn begin(&mut self, start: Start, cx: &mut Context<Self>) {
        use cm_core::config::OpenAs;
        let model = self.model.read(cx);
        let config = &model.config;
        let (unfinished, usable) = (model.session.phase == Phase::Recovery, model.warning.is_none());
        // While the PC is locked, the engine waits with it until this account is back.
        let recover = unfinished && usable && config.startup.recover_automatically;
        let enter = !unfinished
            && usable
            && model.interactive
            && (start.command == control::Command::Start || (start.with_windows && config.startup.enter_automatically));
        let open_as = config.startup.open_as;
        let shown = match start.command {
            control::Command::Start => !enter && !recover,
            control::Command::Tray if start.recovers => model.shell.is_none() || (unfinished && !recover),
            // The tray needs an icon there, and a problem needs a window.
            control::Command::Tray => open_as != OpenAs::Tray || model.shell.is_none() || (unfinished && !recover),
            _ => true,
        };
        self.intro_due = shown && !enter && !unfinished;
        if recover {
            self.model.update(cx, |model, _| {
                model.recovering = true;
                model.engine.recover(true);
            });
        }
        if enter {
            self.model.update(cx, |model, cx| model.enter(None, cx));
        }
        if start.command == control::Command::Menu {
            self.toggle_panel(cx);
        } else if shown {
            self.minimize = start.command == control::Command::Tray && open_as == OpenAs::Minimized;
            self.open_main(Place::Desk, cx);
        }
        self.model.update(cx, |model, cx| {
            for what in [Look::Displays, Look::Sound, Look::Launchers, Look::Tools, Look::Account] {
                model.look(what, cx);
            }
            if model.config.check_updates {
                model.check_for_update(false, cx);
            }
            model.pass_on(cx);
        });
    }

    /// The engine has heard the same already (see `safety`).
    fn shell(&mut self, event: ShellEvent, cx: &mut Context<Self>) {
        match event {
            ShellEvent::Show => self.show(cx),
            ShellEvent::Panel => self.toggle_panel(cx),
            _ => self.model.update(cx, |model, cx| match event {
                ShellEvent::Toggle => model.toggle(cx),
                ShellEvent::Emergency | ShellEvent::CurtainEscape => (model.problem, model.launcher_lost) = (None, false),
                ShellEvent::Quit | ShellEvent::SigningOut => {
                    model.quitting = true;
                    cx.notify();
                }
                ShellEvent::DisplaysChanged => model.look(Look::Displays, cx),
                ShellEvent::DevicesChanged => {
                    if let Some(controllers) = &model.controllers {
                        controllers.devices_changed();
                    }
                }
                ShellEvent::Resumed => {
                    model.look(Look::Displays, cx);
                    model.look(Look::Sound, cx);
                }
                ShellEvent::Interactive(on) => {
                    model.interactive = on;
                    if on {
                        model.look(Look::Displays, cx);
                    } else {
                        model.panel = false;
                        model.hide_pointer(false);
                    }
                    model.pass_on(cx);
                }
                ShellEvent::Suspending | ShellEvent::Show | ShellEvent::Panel | ShellEvent::ProgramsChanged => {}
            }),
        }
    }

    fn command(&mut self, command: control::Command, cx: &mut Context<Self>) {
        let phase = self.model.read(cx).session.phase;
        match command {
            control::Command::Tray => {}
            control::Command::Show => self.show(cx),
            control::Command::Menu => self.toggle_panel(cx),
            control::Command::Start if phase == Phase::Desktop => self.model.update(cx, |model, cx| model.enter(None, cx)),
            control::Command::Start => {}
            // With nothing to go back from, the window at least answers the press.
            control::Command::Stop if phase == Phase::Desktop => self.show(cx),
            control::Command::Stop => self.model.update(cx, |model, cx| model.rescue(cx)),
        }
    }

    fn input(&mut self, input: Input, cx: &mut Context<Self>) {
        match input {
            Input::Action(action, kind) => {
                self.model.update(cx, |model, cx| model.touched(kind, cx));
                if let Some(confirm) = self.confirm.get() {
                    confirm.press(action, cx);
                } else if let Some(panel) = self.panel.get() {
                    panel.press(action, cx);
                } else if let Some(main) = self.main.get() {
                    main.press(action, cx);
                }
            }
            Input::Scroll(pages) => {
                if !self.confirm.is_closed() {
                    return;
                }
                if let Some(panel) = self.panel.get() {
                    panel.scroll(pages, cx);
                } else if let Some(main) = self.main.get() {
                    main.scroll(pages, cx);
                }
            }
            Input::Shortcut(slot, kind) => {
                self.model.update(cx, |model, cx| model.touched(kind, cx));
                self.shortcut(slot, cx);
            }
            Input::Guide(action, kind) => {
                self.model.update(cx, |model, cx| model.touched(kind, cx));
                if self.model.update(cx, |model, _| model.guide(action)) {
                    if action == GuideAction::Panel { self.toggle_panel(cx) } else { self.show(cx) }
                }
            }
            Input::Coming => self.graphics.get_ready(cx),
            Input::Connected => self.model.update(cx, |model, cx| {
                if model.connecting_starts() {
                    log!("Controle: conectado, entrando no modo console");
                    model.enter(None, cx);
                }
            }),
            Input::Captured(mask) => {
                if let Some(main) = self.main.get() {
                    main.update(cx, |root, window, cx| root.update(cx, |root, cx| root.captured(mask, window, cx)));
                }
            }
            _ => self.model.update(cx, |model, cx| {
                match input {
                    Input::Controllers(pads) => model.pads = pads,
                    Input::Batteries(batteries) => return model.batteries_read(batteries, cx),
                    Input::Capturing(mask) => model.capturing = mask,
                    Input::Test(pads) => model.tested = pads,
                    _ => return,
                }
                cx.notify();
            }),
        }
    }

    fn shortcut(&mut self, slot: Slot, cx: &mut Context<Self>) {
        let model = self.model.read(cx);
        let (phase, shows) = (model.session.phase, model.config.home_shortcut_action == "show");
        match slot {
            Slot::Home if shows => self.show(cx),
            Slot::Home if phase == Phase::Desktop => self.model.update(cx, |model, cx| model.enter(None, cx)),
            Slot::Home => {}
            Slot::Menu => self.toggle_panel(cx),
            Slot::Exit => self.model.update(cx, |model, cx| model.rescue(cx)),
            Slot::TaskView => {
                if let Some(controllers) = &model.controllers {
                    controllers.open_task_view();
                }
            }
        }
    }

    // ── which windows there are ────────────────────────────────────────────────────────────────

    fn stage(model: &Model) -> Stage {
        let view = &model.session;
        match view.phase {
            Phase::Desktop | Phase::Recovery => Stage::Desk,
            Phase::Entering | Phase::Restoring => Stage::OnTheWay,
            Phase::Console if view.launcher.is_none() => Stage::Menu,
            Phase::Console if view.opening => Stage::Opening,
            Phase::Console => Stage::Playing,
        }
    }

    /// Runs after every change of the model and brings the windows in line with it.
    fn arrange(&mut self, cx: &mut Context<Self>) {
        if self.quitting {
            return;
        }
        let model = self.model.read(cx);
        if model.quitting {
            return self.quit(cx);
        }
        let (stage, question, panel, wants_window, returned) =
            (Self::stage(model), model.session.question, model.panel, model.wants_window, model.returned);
        let area = model.session.screen.as_ref().map(|screen| screen.area);
        if stage != self.stage {
            let before = std::mem::replace(&mut self.stage, stage);
            self.stage_changed(before, area, cx);
        }
        if self.asked != question.map(|question| question.id) {
            self.confirm.close(cx);
            self.asked = question.map(|question| question.id);
            if question.is_none()
                && let Some(panel) = self.panel.get()
            {
                // The question came from there.
                windows_list::activate(panel.number);
            }
            if let Some(question) = question {
                let model = self.model.clone();
                self.open(
                    popup(),
                    |windows| &mut windows.confirm,
                    move |_, cx| Confirm::new(model, question, cx),
                    move |windows, opened, cx| {
                        lay_over(opened, question.area, cx);
                        windows_list::show(opened.number, true);
                        windows_list::activate(opened.number);
                        windows.watch_front(cx);
                    },
                    |windows, cx| {
                        windows.asked = None;
                        windows.arrange(cx);
                    },
                    cx,
                );
            }
        }
        if panel && self.panel.is_closed() {
            self.open_panel(cx);
        } else if !panel && !self.panel.is_closed() {
            self.panel_was_active = false;
            self.panel.close(cx);
            self.watch_front(cx);
        }
        if returned {
            self.model.update(cx, |model, _| model.returned = false);
            if self.stage == Stage::Playing {
                self.close_main(cx);
            }
        }
        self.follow_screen(cx);
        if wants_window {
            self.model.update(cx, |model, _| model.wants_window = false);
            self.show(cx);
        }
        self.show_news(cx);
        let closed = self.main.is_closed() && self.panel.is_closed() && self.confirm.is_closed() && self.notice.is_closed();
        self.graphics.arrange(!closed, cx);
    }

    fn stage_changed(&mut self, before: Stage, area: Option<Rect>, cx: &mut Context<Self>) {
        log!("Janelas: {before:?} -> {:?}", self.stage);
        match self.stage {
            Stage::OnTheWay if before == Stage::Desk => {
                self.desk_was_open = !self.main.is_closed();
                self.remember_desk(cx);
            }
            Stage::Menu => {
                if let Some(area) = area {
                    self.open_main(Place::Screen(area), cx);
                }
            }
            // What was opened has the screen now.
            Stage::Playing => self.close_main(cx),
            Stage::Desk => {
                let again = self.desk_was_open || self.model.read(cx).needs_recovery();
                if self.place != Place::Desk {
                    self.close_main(cx);
                }
                self.back_on_desk(cx);
                self.model.update(cx, |model, _| model.panel = false);
                if again {
                    self.open_main(Place::Desk, cx);
                }
            }
            Stage::OnTheWay | Stage::Opening => {}
        }
    }

    /// Brings the main window to where the user is: the desk, or the game screen.
    fn show(&mut self, cx: &mut Context<Self>) {
        self.model.update(cx, |model, _| {
            model.panel = false;
            model.remember_game();
        });
        let model = self.model.read(cx);
        let place = match &model.session.screen {
            Some(screen) if model.session.in_session() && !model.session.screen_lost => Place::Screen(screen.area),
            _ => Place::Desk,
        };
        self.open_main(place, cx);
    }

    fn open_main(&mut self, place: Place, cx: &mut Context<Self>) {
        if !self.main.is_closed() && self.place == place {
            if let Some(main) = self.main.get() {
                windows_list::activate(main.number);
            }
            return;
        }
        self.close_main(cx);
        self.place = place;
        let model = self.model.clone();
        let on_desk = place == Place::Desk;
        let normal = Bounds::centered(None, size(px(1240.), px(780.)), cx);
        let desk = self.desk.as_ref().filter(|_| on_desk).map(|desk| desk.bounds);
        // Not told which, GPUI takes the main screen.
        let display = desk.and_then(|desk| {
            let middle = desk.get_bounds().center();
            cx.displays().into_iter().find(|display| display.bounds().contains(&middle))
        });
        let bounds = if on_desk {
            desk.unwrap_or(WindowBounds::Maximized(normal))
        } else {
            // The game screen is the primary one during a session. Opening at its size, the window doesn't
            // jump when it goes to full screen.
            WindowBounds::Windowed(cx.primary_display().map_or(normal, |display| display.bounds()))
        };
        let options = WindowOptions {
            window_bounds: Some(bounds),
            titlebar: Some(TitlebarOptions { title: Some("Console Mode".into()), appears_transparent: true, traffic_light_position: None }),
            window_min_size: Some(size(px(880.), px(600.))),
            display_id: display.map(|display| display.id()),
            ..Default::default()
        };
        let intro = std::mem::take(&mut self.intro_due);
        let build = move |window: &mut Window, cx: &mut Context<Root>| {
            let mut root = Root::new(model, cx);
            let now = root.model().read(cx);
            let (setup, intro) = (
                !now.config.setup_wizard_done && now.session.phase == Phase::Desktop && now.warning.is_none(),
                intro && now.config.intro_animation,
            );
            if setup {
                root.open_setup(cx);
            }
            if intro {
                root.show_intro(cx);
            }
            cx.observe_window_appearance(window, |root, _, cx| root.model().clone().update(cx, |model, cx| model.windows_look_changed(cx)))
                .detach();
            root
        };
        self.open(
            options,
            |windows| &mut windows.main,
            build,
            move |windows, opened, cx| windows.main_opened(opened, cx),
            |windows, cx| windows.open_main(windows.place, cx),
            cx,
        );
    }

    /// Later in the session Windows may push the window to another screen.
    fn remember_desk(&mut self, cx: &mut Context<Self>) {
        if self.place == Place::Desk
            && let Some(main) = self.main.get()
            && let Some(bounds) = main.update(cx, |_, window, _| window.window_bounds())
        {
            self.desk = Some(Lying { bounds, placement: windows_list::placement(main.number) });
        }
    }

    fn back_on_desk(&self, cx: &mut App) {
        if let (Some(main), Some(was)) = (self.main.get(), self.desk.as_ref().and_then(|desk| desk.placement)) {
            main.put_back(&was, cx);
        }
    }

    fn main_opened(&mut self, opened: &Opened<Root>, cx: &mut Context<Self>) {
        let me = cx.weak_entity();
        opened.update(cx, |_, window, cx| {
            let (closing, seen) = (me.clone(), me);
            window.on_window_should_close(cx, move |_, cx| {
                let _ = closing.update(cx, |windows, cx| windows.main_closing(cx));
                false
            });
            window
                .observe_window_visibility(move |visibility, _, cx| {
                    let _ = seen.update(cx, |windows, cx| windows.main_seen(visibility.is_visible(), cx));
                })
                .detach();
        });
        if let Place::Screen(area) = self.place {
            opened.put(area, cx);
            opened.update(cx, |_, window, _| window.toggle_fullscreen());
        } else if let Some(was) = self.desk.as_ref().and_then(|desk| desk.placement) {
            opened.put_back(&was, cx);
        }
        let minimize = std::mem::take(&mut self.minimize);
        if minimize {
            opened.update(cx, |_, window, _| window.minimize_window());
        } else {
            windows_list::activate(opened.number);
        }
        self.model.update(cx, |model, cx| {
            model.visible = !minimize;
            for what in [Look::Displays, Look::Sound] {
                if model.knows(what) {
                    model.look(what, cx);
                }
            }
            cx.notify();
        });
        self.watch_front(cx);
    }

    fn close_main(&mut self, cx: &mut Context<Self>) {
        if self.main.is_closed() {
            return;
        }
        if self.stage == Stage::Desk {
            self.remember_desk(cx);
        }
        if let Some(main) = self.main.get() {
            // A sheet that listens to the controllers goes with the window.
            main.update(cx, |root, window, cx| root.update(cx, |root, cx| root.close_all(window, cx)));
        }
        self.main.close(cx);
        self.model.update(cx, |model, cx| {
            model.visible = false;
            model.forget_backdrop();
            cx.notify();
        });
        self.watch_front(cx);
    }

    /// The user closes the main window. The app goes on in the tray when it has a reason to.
    fn main_closing(&mut self, cx: &mut Context<Self>) {
        if !self.model.read(cx).stays_in_tray() {
            self.model.update(cx, |model, cx| {
                model.quitting = true;
                cx.notify();
            });
        } else if self.stage == Stage::Menu {
            // Without anything else on the game screen, closing its menu is leaving.
            self.model.update(cx, |model, cx| model.leave(cx));
        } else {
            self.close_later(cx);
        }
    }

    /// Windows is still in the middle of telling the window to close.
    fn close_later(&self, cx: &mut Context<Self>) {
        cx.spawn(async move |this, cx| {
            let _ = this.update(cx, |windows, cx| windows.close_main(cx));
        })
        .detach();
    }

    fn main_seen(&mut self, visible: bool, cx: &mut Context<Self>) {
        let minimized = !visible && self.main.get().is_some_and(|main| windows_list::is_minimized(main.number));
        if minimized && self.model.read(cx).config.minimize_to_tray && self.model.read(cx).shell.is_some() {
            return self.close_later(cx);
        }
        self.model.update(cx, |model, cx| {
            if model.visible != visible {
                model.visible = visible;
                cx.notify();
            }
        });
    }

    fn toggle_panel(&mut self, cx: &mut Context<Self>) {
        self.model.update(cx, |model, cx| {
            let allowed = match model.session.phase {
                Phase::Console => true,
                Phase::Desktop => model.config.menu_outside_session,
                _ => false,
            };
            if model.panel {
                model.panel = false;
                model.return_to_game(cx);
            } else if allowed {
                model.remember_game();
                model.panel = true;
            }
            cx.notify();
        });
    }

    /// The screen the user looks at: the game screen, and the main one without a session or while that one is gone.
    fn screen_in_use(model: &Model) -> Option<Rect> {
        let primary = || {
            model
                .displays
                .iter()
                .filter_map(|display| display.screen.layout.as_ref().map(|layout| (display.screen.primary, layout)))
                .max_by_key(|(primary, _)| *primary)
                .and_then(|(_, layout)| layout.position.map(|(x, y)| Rect { x, y, width: layout.width, height: layout.height }))
        };
        let game = model.session.screen.as_ref().filter(|_| !model.session.screen_lost).map(|screen| screen.area);
        game.or_else(primary).filter(|area| area.width > 0 && area.height > 0)
    }

    fn open_panel(&mut self, cx: &mut Context<Self>) {
        let Some(screen) = Self::screen_in_use(self.model.read(cx)) else {
            log!("Painel: tela desconhecida, não aberto");
            return self.model.update(cx, |model, _| model.panel = false);
        };
        let model = self.model.clone();
        self.open(
            popup(),
            |windows| &mut windows.panel,
            move |window, cx| Panel::new(model, screen, window, cx),
            move |windows, opened, cx| {
                lay_over(opened, screen, cx);
                windows.place_panel(opened, screen, cx);
                windows_list::show(opened.number, true);
                windows_list::activate(opened.number);
                windows.watch_front(cx);
            },
            Self::arrange,
            cx,
        );
    }

    /// Only on its screen is the scale known, which the width of the panel depends on.
    fn place_panel(&self, panel: &Opened<Panel>, screen: Rect, cx: &mut App) {
        let text = self.model.read(cx).config.appearance.text_scale;
        let scale = panel.update(cx, |view, window, cx| {
            view.update(cx, |panel, _| panel.screen = screen);
            window.scale_factor()
        });
        panel.put(Panel::place(screen, text, scale.unwrap_or(1.)), cx);
    }

    /// The game screen got another resolution, went away or came back while one of our windows lies on it.
    fn follow_screen(&mut self, cx: &mut Context<Self>) {
        let model = self.model.read(cx);
        let Some(now) = Self::screen_in_use(model) else { return };
        if let Place::Screen(before) = self.place
            && before != now
            && model.session.screen.is_some()
            && let Some(main) = self.main.get()
        {
            main.put(now, cx);
            self.place = Place::Screen(now);
        }
        if let Some(opened) = self.panel.get()
            && opened.view.read(cx).screen != now
        {
            self.place_panel(opened, now, cx);
        }
    }

    /// Short news gets a window of its own only when nothing else of ours is there to show it.
    fn show_news(&mut self, cx: &mut Context<Self>) {
        let model = self.model.read(cx);
        let wanted = !model.toasts.is_empty()
            && !model.visible
            && self.panel.is_closed()
            && self.confirm.is_closed()
            && model.interactive
            && !model.pc.is_pretend();
        if !wanted {
            return self.notice.close(cx);
        }
        if !self.notice.is_closed() {
            return;
        }
        let Some(screen) = Self::screen_in_use(model).filter(|_| model.session.screen.is_some()) else {
            // On the desk Windows has its own place for news.
            if let (Some(shell), Some(toast)) = (&model.shell, model.toasts.last()) {
                shell.notice("Console Mode", &toast.text);
            }
            return self.model.update(cx, |model, _| model.toasts.clear());
        };
        let model = self.model.clone();
        let options = WindowOptions { window_background: WindowBackgroundAppearance::Transparent, ..popup() };
        self.open(
            options,
            |windows| &mut windows.notice,
            move |_, cx| Notice::new(model, screen, cx),
            move |_, opened, cx| {
                let area = Notice::place(screen);
                windows_list::remove_frame(opened.number);
                opened.put(area, cx);
                opened.put(area, cx);
                windows_list::show_as_notice(opened.number);
            },
            Self::arrange,
            cx,
        );
    }

    // ── who has the keyboard ───────────────────────────────────────────────────────────────────

    /// Looks once the windows have settled: a window can't be asked while it is being changed.
    fn watch_front(&self, cx: &mut Context<Self>) {
        let me = cx.weak_entity();
        cx.defer(move |cx| {
            let _ = me.update(cx, |windows, cx| windows.look_at_front(false, cx));
        });
    }

    /// Windows is asked, not GPUI: that one learns of a change window by window, so between two of ours it
    /// would seem that the user had left both.
    fn look_at_front(&mut self, again: bool, cx: &mut Context<Self>) {
        let front = windows_list::foreground();
        if front == 0 && !again {
            // The keyboard is on its way from one window to another.
            return cx
                .spawn(async move |this, cx| {
                    cx.background_executor().timer(Duration::from_millis(150)).await;
                    let _ = this.update(cx, |windows, cx| windows.look_at_front(true, cx));
                })
                .detach();
        }
        let has = |number: Option<isize>| front != 0 && number == Some(front);
        let panel = has(self.panel.get().map(|panel| panel.number));
        let confirm = has(self.confirm.get().map(|confirm| confirm.number));
        let main = has(self.main.get().map(|main| main.number));
        let left = self.panel_was_active && !panel && !confirm && self.panel.get().is_some();
        self.panel_was_active = panel || (self.panel_was_active && confirm);
        self.model.update(cx, |model, cx| {
            let in_front = panel || confirm || main;
            if left {
                // The user went somewhere else, so there is nothing to go back to.
                model.panel = false;
            }
            if model.in_front != in_front || left {
                model.in_front = in_front;
                model.pass_on(cx);
            }
        });
    }

    /// Opens a window for `slot`. `place` runs once it is there, unless it was closed again before that.
    /// While Windows switches screens it may have none to open a window on. Then `again` runs a moment later.
    fn open<V: Host>(
        &mut self,
        options: WindowOptions,
        slot: fn(&mut Windows) -> &mut Held<V>,
        build: impl FnOnce(&mut Window, &mut Context<V>) -> V + 'static,
        place: impl FnOnce(&mut Windows, &Opened<V>, &mut Context<Windows>) + 'static,
        again: fn(&mut Windows, &mut Context<Windows>),
        cx: &mut Context<Self>,
    ) {
        graphics::wake(cx);
        self.count += 1;
        let (request, me, kept) = (self.count, cx.weak_entity(), Rc::new(RefCell::new(None)));
        *slot(self) = Held::Opening(request);
        let keep = kept.clone();
        let opening = cx.open_window(options, move |window, cx| {
            let view = cx.new(|cx| {
                cx.observe_window_activation(window, move |_, _, cx| {
                    let me = me.clone();
                    cx.defer(move |cx| {
                        let _ = me.update(cx, |windows, cx| windows.look_at_front(false, cx));
                    });
                })
                .detach();
                build(window, cx)
            });
            *keep.borrow_mut() = Some((view.clone(), handle_of(window)));
            view
        });
        cx.spawn(async move |this, cx| {
            let opened = opening.await;
            let _ = this.update(cx, |windows, cx| {
                let wanted = matches!(slot(windows), Held::Opening(waiting) if *waiting == request);
                let opened = match (opened, kept.take()) {
                    (Ok(handle), Some((view, number))) => Opened { handle, view, number },
                    (problem, _) => {
                        log!("Janelas: não aberta ({:?})", problem.err());
                        if wanted {
                            windows.failed += 1;
                            if windows.failed > TRIES {
                                *slot(windows) = Held::Closed;
                                // Otherwise the panel would be asked for again and again.
                                windows.model.update(cx, |model, _| model.panel = false);
                                return;
                            }
                            cx.spawn(async move |this, cx| {
                                cx.background_executor().timer(Duration::from_millis(300)).await;
                                let _ = this.update(cx, |windows, cx| {
                                    if matches!(slot(windows), Held::Opening(waiting) if *waiting == request) {
                                        *slot(windows) = Held::Closed;
                                        again(windows, cx);
                                    }
                                });
                            })
                            .detach();
                        }
                        return;
                    }
                };
                windows.failed = 0;
                if !wanted {
                    return opened.close(cx);
                }
                place(windows, &opened, cx);
                // Placing it may have closed it again.
                if matches!(slot(windows), Held::Opening(waiting) if *waiting == request) {
                    *slot(windows) = Held::Open(opened);
                } else {
                    opened.close(cx);
                }
            });
        })
        .detach();
    }

    fn quit(&mut self, cx: &mut Context<Self>) {
        self.quitting = true;
        // The program ends when the desktop is back (see `main`). A start that is under way needn't finish.
        self.model.read(cx).engine.call_off();
        cx.quit();
    }
}

/// A window over a game: no frame, above everything, and not in the taskbar. It is shown once it has its place.
fn popup() -> WindowOptions {
    WindowOptions {
        window_bounds: Some(WindowBounds::Windowed(Bounds { origin: Default::default(), size: size(px(640.), px(480.)) })),
        titlebar: None,
        focus: false,
        show: false,
        kind: WindowKind::PopUp,
        is_movable: false,
        is_resizable: false,
        is_minimizable: false,
        inactive_frame_interval: Some(Duration::from_millis(33)),
        ..Default::default()
    }
}

/// Puts a window over an area of the desktop, above everything there.
fn lay_over<V: Host>(opened: &Opened<V>, area: Rect, cx: &mut Context<Windows>) {
    windows_list::remove_frame(opened.number);
    // The first move can bring the window to a screen with another scale, and Windows then resizes it.
    opened.put(area, cx);
    opened.put(area, cx);
    windows_list::set_topmost(opened.number, true);
    opened.update(cx, |view, window, cx| {
        let view = view.clone();
        // Alt + F4 means the same as going back.
        window.on_window_should_close(cx, move |window, cx| {
            view.update(cx, |view, cx| view.back(window, cx));
            false
        });
    });
}
