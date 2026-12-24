//! The page the app opens on: what the PC is now, the one button that changes that, what it opens, and
//! the route there.

use std::time::Duration;

use cm_core::{
    config::{ConfigWarning, SaveError},
    desktop::CURTAIN,
    launcher::LauncherId,
    session::{Command, Phase, Problem},
};
use cm_platform::system;
use cm_ui::{
    Icon, Type,
    kit::{Button, Look, Spot, Tone},
    motion,
    theme::radius,
};
use gpui::{
    AnimationExt, AnyElement, Context, ImageSource, InteractiveElement, IntoElement, ObjectFit, ParentElement, Role, SharedString,
    StatefulInteractiveElement, Styled, StyledImage, Window, div, img, linear_color_stop, linear_gradient, prelude::FluentBuilder,
    relative, rems,
};

use crate::{
    i18n::{language, t, tf},
    model::{Look as Read, Model},
    texts,
    ui::{
        Draw, Host, lists,
        root::{Root, margin},
        rows,
        sheets::Ask,
    },
};

// Named for this window, so that closures know what they act on.
type Banner = rows::Banner<Root>;
type Choices = rows::Choices<Root>;

/// What the upper half of the page says and offers.
struct Hero {
    icon: Icon,
    mode: SharedString,
    title: SharedString,
    text: SharedString,
    banner: Option<Banner>,
    buttons: Vec<AnyElement>,
}

impl Root {
    pub(super) fn home(&self, draw: &Draw<Self>) -> AnyElement {
        let clear = draw.ui.theme.background.opacity(0.);
        let content = || {
            div()
                .min_h_full()
                .px(rems(margin(draw.window)))
                .pt(rems(0.5))
                .pb(rems(0.375))
                .flex()
                .flex_col()
                .child(div().flex_1().min_h(rems(0.5)))
                .child(self.hero(draw))
                .children(draw.ui.zone("tiles", || self.tiles(draw)))
                .child(div().flex_none().mt(rems(1.75)).ml(rems(-0.5)).child(self.route(draw)))
                .into_any_element()
        };
        // Room for the scroll bar, which lies just outside what scrolls.
        div()
            .flex_1()
            .min_h_0()
            .pr(rems(0.625))
            .flex()
            .flex_col()
            .child(draw.ui.scroll("home", &self.scroll("home"), clear, content))
            .into_any_element()
    }

    /// The launcher the page talks about: the last tile that had the focus, else the one set to open.
    pub(super) fn subject(&self, model: &Model) -> LauncherId {
        let shown = self.shown.clone().filter(|_| model.session.phase == Phase::Desktop);
        shown.unwrap_or_else(|| model.config.launcher())
    }

    pub(super) fn start(&mut self, id: &LauncherId, cx: &mut Context<Self>) {
        self.shown = None;
        self.model().clone().update(cx, |model, cx| {
            if !model.just_changed() {
                model.enter(Some(id), cx);
            }
        });
    }

    fn hero(&self, draw: &Draw<Self>) -> AnyElement {
        let hero = draw.ui.zone("buttons", || match draw.model.session.phase {
            Phase::Desktop => self.at_the_desk(draw),
            Phase::Entering | Phase::Restoring => on_the_way(draw),
            Phase::Console => self.in_console(draw),
            Phase::Recovery => unfinished(draw),
        });
        let (ui, theme) = (&draw.ui, &draw.ui.theme);
        let Hero { icon, mode, title, text, banner, buttons } = hero;
        let banner = file_banner(draw.model).or(banner);
        let has_banner = banner.is_some();
        div()
            .flex_none()
            .w_full()
            .max_w(rems(58.))
            .flex()
            .flex_col()
            .child(
                div()
                    .flex()
                    .items_center()
                    .gap(rems(0.625))
                    .text_color(theme.muted)
                    .child(icon.sized(1.375))
                    .child(div().heading().child(mode.clone()))
                    .id("mode")
                    .role(Role::Status)
                    .aria_label(mode),
            )
            .child(ui.title("hero", 1, title).hero().line_clamp(2).mt(rems(0.375)))
            .children((!has_banner && !text.is_empty()).then(|| {
                ui.text("plan", text)
                    .mt(rems(0.625))
                    .max_w(rems(46.))
                    .text_size(rems(1.125))
                    .line_height(rems(1.625))
                    .text_color(theme.text.opacity(if theme.contrast { 1. } else { 0.84 }))
            }))
            .children(banner.map(|banner| div().mt(rems(1.)).max_w(rems(48.)).child(draw.banner(banner))))
            .child(div().mt(rems(1.5)).flex().flex_wrap().gap(rems(0.75)).children(buttons))
            .into_any_element()
    }

    fn at_the_desk(&self, draw: &Draw<Self>) -> Hero {
        let model = draw.model;
        let subject = self.subject(model);
        let has_screen = !model.config.focus_monitor.is_empty();
        let primary = if has_screen {
            let id = subject.clone();
            Button::new("primary", t("EnterConsoleMode"), draw.act(move |root, _, cx| root.start(&id, cx))).icon(Icon::SOFA)
        } else {
            Button::new("primary", t("ChooseScreen"), draw.act(|root, window, cx| root.choose_from(lists::screens, window, cx)))
                .icon(Icon::TV)
        };
        let id = subject.key();
        let options = draw.act(move |root, window, cx| root.launcher_options(&id, window, cx));
        Hero {
            icon: Icon::DESK,
            mode: texts::phase(Phase::Desktop),
            title: if has_screen { texts::launcher(&subject, &model.config) } else { t("HomeNoScreen") },
            text: if has_screen { plan(model) } else { t("HomeNoScreenAbout") },
            banner: problem(model).or_else(|| missing(model, &subject)),
            buttons: vec![
                draw.button(primary.look(Look::Primary).large().first()),
                draw.button(Button::new("options", t("LauncherOptions"), options).look(Look::Quiet).large()),
            ],
        }
    }

    fn in_console(&self, draw: &Draw<Self>) -> Hero {
        let model = draw.model;
        let view = &model.session;
        let name = view.launcher.as_ref().map(|id| texts::launcher(id, &model.config));
        let place = view.screen.as_ref().map(|screen| screen.title.clone()).unwrap_or_default();
        let text = match &name {
            Some(name) if view.overdue => tf("LauncherOverdue", &[name]),
            Some(name) if view.opening => tf("LauncherOpening", &[name]),
            Some(name) => tf("LauncherOpen", &[name, &place]),
            None => t("ConsoleMenuAbout"),
        };
        let banner = if model.launcher_lost {
            let lost = texts::launcher(&model.config.launcher(), &model.config);
            Some(
                Banner::new(Tone::Bad, tf("LauncherLost", &[&lost]), t("LauncherLostAbout"))
                    .action("TryAgain", |root, _, cx| root.model().clone().update(cx, |model, cx| model.enter(None, cx))),
            )
        } else if view.screen_lost {
            Some(Banner::new(Tone::Caution, tf("ScreenLost", &[&place]), t("ScreenLostAbout")))
        } else {
            None
        };
        let leave = draw.change(|model, cx| {
            if !model.just_changed() {
                model.leave(cx);
            }
        });
        let back = Button::new("primary", t("BackToDesktop"), leave).look(Look::Primary).large().icon(Icon::DESK);
        let mut buttons = vec![draw.button(if name.is_some() || model.launchers.is_empty() { back.first() } else { back })];
        if let Some(name) = name.filter(|_| !view.opening) {
            let act = draw.change(|model, cx| model.return_to_game(cx));
            buttons.push(draw.button(Button::new("return", tf("ReturnTo", &[&name]), act).large().icon(Icon::RETURN)));
        }
        Hero { icon: Icon::SOFA, mode: texts::phase(Phase::Console), title: name_or_menu(model), text, banner, buttons }
    }

    // ── what can be opened ─────────────────────────────────────────────────────────────────────

    fn tiles(&self, draw: &Draw<Self>) -> Option<AnyElement> {
        let (ui, model) = (&draw.ui, draw.model);
        let phase = model.session.phase;
        if phase == Phase::Recovery {
            return None;
        }
        let ready = matches!(phase, Phase::Desktop | Phase::Console) && !model.config.focus_monitor.is_empty();
        let default = model.config.launcher();
        let in_menu = phase == Phase::Console && model.session.launcher.is_none();
        if model.launchers.is_empty() && !model.knows(Read::Launchers) {
            return Some(
                div()
                    .flex_none()
                    .mt(rems(2.5))
                    .h(rems(7.25))
                    .flex()
                    .items_center()
                    .gap_3()
                    .text_color(ui.theme.muted)
                    .child(ui.spinner("looking", 1.25, ui.theme.muted))
                    .child(div().body().child(t("LookingForLaunchers")))
                    .into_any_element(),
            );
        }
        let room = f32::from(draw.window.viewport_size().width / draw.window.rem_size()) - 2. * margin(draw.window);
        let count = model.launchers.len() + 2;
        let width = ((room / count as f32) - 0.75).clamp(6.75, 8.);
        let mut tiles = Vec::with_capacity(count);
        for (index, launcher) in model.launchers.iter().enumerate() {
            let icon = match &launcher.icon {
                Some(icon) => img(ImageSource::Render(icon.clone())).size(rems(2.75)).object_fit(ObjectFit::Contain).into_any_element(),
                None => glyph(&launcher.id).sized(2.25).text_color(ui.theme.muted).into_any_element(),
            };
            let first = in_menu && (launcher.id == default || index == 0);
            tiles.push(self.tile(draw, width, &launcher.id, launcher.title.clone(), icon, launcher.id == default, ready, first));
        }
        if phase == Phase::Desktop {
            let icon = Icon::HOME.sized(2.25).text_color(ui.theme.muted).into_any_element();
            tiles.push(self.tile(draw, width, &LauncherId::Menu, t("LauncherNone"), icon, default == LauncherId::Menu, ready, false));
            let add = draw.act(|root, window, cx| root.choose_from(ways_to_add, window, cx));
            tiles.push(self.plate(
                draw,
                width,
                Spot::new("add", t("AddLauncher")).act(add),
                t("AddLauncher"),
                Icon::ADD.sized(2.25).text_color(ui.theme.muted).into_any_element(),
                false,
            ));
        }
        Some(div().flex_none().mt(rems(2.5)).flex().flex_wrap().gap(rems(0.75)).children(tiles).into_any_element())
    }

    #[allow(clippy::too_many_arguments)]
    fn tile(
        &self,
        draw: &Draw<Self>,
        width: f32,
        id: &LauncherId,
        title: SharedString,
        icon: AnyElement,
        default: bool,
        ready: bool,
        first: bool,
    ) -> AnyElement {
        let label = if default { tf("OpensByDefault", &[&title]) } else { title.clone() };
        let mut spot = Spot::new(format!("tile {}", id.key()), label).first(first);
        let id = id.clone();
        spot = if ready {
            spot.act(draw.act(move |root, _, cx| root.start(&id, cx)))
        } else if draw.model.config.focus_monitor.is_empty() {
            // Nothing can start yet, and this is what is missing.
            spot.act(draw.act(|root, window, cx| root.choose_from(lists::screens, window, cx)))
        } else {
            spot
        };
        self.plate(draw, width, spot, title, icon, default)
    }

    /// A tile: the picture above, the name below, always both.
    fn plate(&self, draw: &Draw<Self>, width: f32, spot: Spot, title: SharedString, icon: AnyElement, marked: bool) -> AnyElement {
        let (ui, theme) = (&draw.ui, &draw.ui.theme);
        let (hover, pressed) = (theme.elevated.blend(theme.text.opacity(0.06)), theme.pressed);
        let changing = draw.model.session.phase.is_changing();
        let body = div()
            .relative()
            .flex_none()
            .w(rems(width))
            .h(rems(7.25))
            .p(rems(0.875))
            .flex()
            .flex_col()
            .justify_between()
            .rounded(radius::tile())
            .bg(theme.elevated.opacity(if theme.light || theme.contrast { 1. } else { 0.9 }))
            .when(theme.light || theme.contrast, |tile| tile.border_1().border_color(theme.line))
            .when(changing, |tile| tile.opacity(0.5))
            .child(div().h(rems(2.75)).flex().items_center().child(icon))
            .child(div().w_full().text_size(rems(0.9375)).line_height(rems(1.125)).line_clamp(2).text_color(theme.text).child(title))
            .when(marked, |tile| {
                tile.child(div().absolute().bottom_0().left(rems(0.875)).w(rems(1.75)).h(rems(0.1875)).rounded_full().bg(theme.accent))
            });
        ui.control(spot.radius(0.75), body, draw.cx)
            .when(!changing, |tile| ui.under_mouse(tile, |style| style.bg(hover)).active(move |style| style.bg(pressed)))
            .into_any_element()
    }

    /// What else can be done with a launcher, without opening it.
    pub(super) fn launcher_options(&mut self, key: &str, window: &mut Window, cx: &mut Context<Self>) {
        let Some(id) = LauncherId::parse(key) else { return };
        self.choose(std::rc::Rc::new(move |model| options(model, &id)), window, cx);
    }

    // ── the picture behind the page ────────────────────────────────────────────────────────────

    /// The launcher's landscape, dimmed where the text is.
    pub(super) fn backdrop(&self, draw: &Draw<Self>) -> Option<AnyElement> {
        let theme = &draw.ui.theme;
        let backdrop = &draw.model.extras.backdrop;
        let cover = |picture: &std::sync::Arc<gpui::RenderImage>| {
            img(ImageSource::Render(picture.clone())).absolute().inset_0().size_full().object_fit(ObjectFit::Cover)
        };
        if theme.contrast || (backdrop.picture.is_none() && backdrop.covers.is_empty()) {
            return None;
        }
        let picture = match &backdrop.picture {
            Some(picture) => div()
                .absolute()
                .inset_0()
                .children(backdrop.previous.as_ref().map(cover))
                .child(div().absolute().inset_0().child(cover(picture)).with_animation(
                    ("backdrop", backdrop.count),
                    motion::enter(Duration::from_millis(420)),
                    |picture, t| picture.opacity(t),
                ))
                .into_any_element(),
            // The covers of the user's own games, small and to the right, where no text is.
            None => div()
                .absolute()
                .top(rems(4.5))
                .right(rems(2.))
                .w(relative(0.42))
                .flex()
                .flex_wrap()
                .justify_end()
                .gap(rems(0.75))
                .opacity(0.75)
                .children(backdrop.covers.iter().map(|cover| {
                    img(ImageSource::Render(cover.clone()))
                        .w(rems(5.25))
                        .h(rems(7.875))
                        .rounded(radius::control())
                        .object_fit(ObjectFit::Cover)
                }))
                .into_any_element(),
        };
        let behind = theme.background;
        let shade = |angle: f32, strong: f32, weak: f32| {
            div().absolute().inset_0().bg(linear_gradient(
                angle,
                linear_color_stop(behind.opacity(strong), 0.),
                linear_color_stop(behind.opacity(weak), 1.),
            ))
        };
        Some(
            div()
                .absolute()
                .inset_0()
                .overflow_hidden()
                .child(picture)
                .child(shade(90., 0.9, 0.05))
                .child(shade(0., 0.96, 0.12))
                .into_any_element(),
        )
    }
}

/// What entering console mode is about to do, in a sentence or two.
pub(super) fn plan(model: &Model) -> SharedString {
    let config = &model.config;
    if !model.knows(Read::Displays) {
        return "\u{a0}".into();
    }
    let Some(display) = model.game_screen() else { return t(if config.tv.is_enabled() { "PlanTvAsleep" } else { "PlanScreenAway" }) };
    let (screen, name) = (&display.screen, model.screen_name(&display.screen));
    let opens = match config.mode_for(&screen.stable_id()).or_else(|| screen.mode()) {
        Some(mode) => tf("PlanMode", &[&name, &texts::mode(&mode)]),
        None => tf("Plan", &[&name]),
    };
    let others: Vec<_> = model.displays.iter().filter(|other| other.screen.active && !other.screen.matches(&screen.stable_id())).collect();
    let goes_dark = others.iter().any(|other| config.hide_monitors.iter().any(|id| other.screen.matches(id)));
    let rest = match (others.is_empty(), goes_dark) {
        (true, _) => t("PlanSameScreen"),
        (_, true) if config.hide_strategy == CURTAIN => t("PlanOthersBlack"),
        (_, true) => t("PlanOthersOff"),
        (_, false) => t("PlanOthersStay"),
    };
    format!("{opens} {rest}").into()
}

fn name_or_menu(model: &Model) -> SharedString {
    match &model.session.launcher {
        Some(id) => texts::launcher(id, &model.config),
        None => t("ConsoleMenu"),
    }
}

fn on_the_way(draw: &Draw<Root>) -> Hero {
    let view = &draw.model.session;
    let entering = view.phase == Phase::Entering;
    let cancel = draw.change(|model, cx| {
        if !model.just_changed() {
            model.leave(cx);
        }
    });
    Hero {
        icon: if entering { Icon::SOFA } else { Icon::DESK },
        mode: texts::phase(view.phase),
        title: if entering { texts::launcher(&draw.model.config.launcher(), &draw.model.config) } else { t("RouteDesk") },
        text: view.step.map(texts::step).unwrap_or_else(|| "\u{a0}".into()),
        banner: None,
        buttons: if entering {
            vec![draw.button(Button::new("cancel", t("CancelEntering"), cancel).large().icon(Icon::UNDO).first())]
        } else {
            vec![draw.button(Button::new("cancel", t("OneMoment"), draw.act(|_, _, _| ())).large().busy(true))]
        },
    }
}

/// The last way back didn't finish. Everything that can be done about it is here.
fn unfinished(draw: &Draw<Root>) -> Hero {
    let model = draw.model;
    let record = model.session.unfinished.as_ref();
    let readable = record.is_none_or(|record| record.readable);
    let since = record.and_then(|record| system::date_of(&record.started_at, language().code));
    let parts = model.waiting_parts();
    let mut text = if !readable {
        t("UnfinishedUnreadable")
    } else if parts.is_empty() {
        t("UnfinishedAbout")
    } else {
        tf("UnfinishedParts", &[&texts::parts(&parts)])
    };
    if let Some(since) = since {
        text = format!("{text} {}", tf("UnfinishedSince", &[&since])).into();
    }
    let keep = draw.act(|root, _, cx| {
        root.ask(
            Ask::new("KeepDesktop", |root, _, cx| {
                root.model().clone().update(cx, |model, _| model.engine.send(Command::KeepDesktop));
            }),
            cx,
        );
    });
    let restore = Button::new("primary", t("RestoreDesktop"), draw.change(|model, cx| model.recover(cx)));
    Hero {
        icon: Icon::RESTORE,
        mode: texts::phase(Phase::Recovery),
        title: t("Unfinished"),
        text,
        banner: problem(model),
        buttons: vec![
            draw.button(restore.look(Look::Primary).large().icon(Icon::RESTORE).first()),
            draw.button(
                Button::new("all screens", t("TurnOnScreens"), draw.change(|model, _| model.engine.send(Command::TurnOnScreens))).large(),
            ),
            draw.button(Button::new("keep", t("KeepDesktop"), keep).look(Look::Quiet).large()),
        ],
    }
}

/// Trouble with the settings file comes before everything else: what is on screen may not be the user's.
fn file_banner(model: &Model) -> Option<Banner> {
    let folder = |banner: Banner| banner.action("OpenDataFolder", |root, _, cx| root.model().read(cx).open_data_folder());
    if let Some(warning) = model.warning {
        let (title, text) = match warning {
            ConfigWarning::BackupLoaded => ("SettingsFromCopy", "SettingsFromCopyAbout"),
            ConfigWarning::DefaultsLoaded => ("SettingsUnreadable", "SettingsUnreadableAbout"),
            ConfigWarning::TooLarge => ("SettingsTooLarge", "SettingsTooLargeAbout"),
        };
        let banner = Banner::new(Tone::Bad, t(title), t(text))
            .action("ReadAgain", |root, _, cx| root.model().clone().update(cx, |model, cx| model.reload_settings(cx)));
        return Some(folder(if warning == ConfigWarning::TooLarge {
            banner
        } else {
            banner.action("UseTheseSettings", |root, _, cx| root.model().clone().update(cx, |model, cx| model.keep_settings(cx)))
        }));
    }
    let problem = model.unsaved.as_ref()?;
    let banner = Banner::new(Tone::Bad, t("SettingsNotSaved"), texts::save_problem(problem));
    Some(match problem {
        SaveError::Changed => {
            banner.action("ReadAgain", |root, _, cx| root.model().clone().update(cx, |model, cx| model.reload_settings(cx)))
        }
        _ => folder(banner.action("TryAgain", |root, _, cx| root.model().clone().update(cx, |model, cx| model.save(cx)))),
    })
}

/// Why console mode didn't start, with what fits that problem.
fn problem(model: &Model) -> Option<Banner> {
    let problem = model.problem.as_ref()?;
    let (title, text) = texts::problem(problem, model);
    let again =
        |banner: Banner| banner.action("TryAgain", |root, _, cx| root.model().clone().update(cx, |model, cx| model.enter(None, cx)));
    let screens = |banner: Banner| banner.action("ChooseOtherScreen", |root, window, cx| root.choose_from(lists::screens, window, cx));
    let tv = |banner: Banner| banner.action("TvSettings", |root, _, cx| root.open_category("Tv", cx));
    let mut banner = Banner::new(Tone::Bad, title, text);
    banner = match problem {
        Problem::NoScreenChosen => screens(banner),
        Problem::ScreenMissing | Problem::ScreenDidNotTurnOn if model.config.tv.is_enabled() => tv(screens(again(banner))),
        Problem::ScreenMissing | Problem::ScreenDidNotTurnOn | Problem::NotConfirmed => screens(again(banner)),
        Problem::ModeRefused(_) => {
            again(banner.action("ChooseOtherPicture", |root, window, cx| root.open_setting("Screens", "Resolution".into(), window, cx)))
        }
        Problem::CurtainsRefused => {
            again(banner.action("ScreenSettings", |root, window, cx| root.open_setting("Screens", "HideStrategy".into(), window, cx)))
        }
        Problem::Television(_) => tv(again(banner)),
        Problem::Launcher(..) => {
            again(banner.action("ChooseOtherLauncher", |root, window, cx| root.choose_from(lists::launchers, window, cx)))
        }
        Problem::RestoreFirst => {
            banner.action("RestoreDesktop", |root, _, cx| root.model().clone().update(cx, |model, cx| model.recover(cx)))
        }
        _ => again(banner),
    };
    if let Some(details) = texts::details(problem) {
        banner = banner.action("ShowDetails", move |root, _, cx| root.read(t("Details"), details.clone().into(), cx));
    }
    Some(banner.action("HideMessage", |root, _, cx| {
        root.model().clone().update(cx, |model, cx| {
            model.problem = None;
            cx.notify();
        });
    }))
}

/// Something the next start would stumble over, said before it does.
fn missing(model: &Model, subject: &LauncherId) -> Option<Banner> {
    let config = &model.config;
    if config.focus_monitor.is_empty() {
        return None;
    }
    if model.knows(Read::Displays) && model.game_screen().is_none() && !config.tv.is_enabled() {
        return Some(
            Banner::new(Tone::Caution, t("GameScreenAway"), t("GameScreenAwayAbout"))
                .action("ChooseOtherScreen", |root, window, cx| root.choose_from(lists::screens, window, cx))
                .action("LookAgain", |root, _, cx| root.model().clone().update(cx, |model, cx| model.look(Read::Displays, cx))),
        );
    }
    let known = model.knows(Read::Launchers) && *subject != LauncherId::Menu;
    (known && model.launcher(subject).is_none()).then(|| {
        Banner::new(Tone::Caution, tf("LaunchNotInstalled", &[&texts::launcher(subject, config)]), t("LaunchNotInstalledAbout"))
            .action("ChooseOtherLauncher", |root, window, cx| root.choose_from(lists::launchers, window, cx))
    })
}

fn options(model: &Model, id: &LauncherId) -> Choices {
    let (start, default) = (id.clone(), id.clone());
    let mut choices = Choices::new(texts::launcher(id, &model.config)).about(texts::about_launcher(id));
    if !model.config.focus_monitor.is_empty() && matches!(model.session.phase, Phase::Desktop | Phase::Console) {
        choices = choices.opens(t("OpenInConsoleMode"), false, move |root, _, cx| root.start(&start, cx)).with(t("OpenInConsoleModeAbout"));
    }
    if model.config.launcher() != *id {
        choices = choices.set(t("MakeDefault"), false, move |config| config.set_launcher(&default)).with(t("MakeDefaultAbout"));
    }
    if let LauncherId::Custom(app) = id {
        let app = app.clone();
        choices = choices.opens(t("EditApp"), false, move |root, _, cx| root.edit_app(&app, cx));
    }
    choices.opens(t("AllLaunchers"), false, |root, _, cx| root.open_category("Launchers", cx)).without_marks()
}

fn ways_to_add(_: &Model) -> Choices {
    Choices::new(t("AddLauncher"))
        .about(t("AddLauncherAbout"))
        .opens(t("AddProgram"), false, |root, window, cx| root.add_program(window, cx))
        .with(t("AddProgramAbout"))
        .opens(t("AddShortcut"), false, |root, window, cx| root.add_shortcut(window, cx))
        .with(t("AddShortcutAbout"))
        .without_marks()
}

pub(super) fn glyph(id: &LauncherId) -> Icon {
    match id {
        LauncherId::BigPicture | LauncherId::Playnite | LauncherId::Xbox => Icon::PAD,
        LauncherId::Store(_) => Icon::APPS,
        LauncherId::Custom(_) => Icon::LAUNCH,
        LauncherId::Menu => Icon::HOME,
    }
}
