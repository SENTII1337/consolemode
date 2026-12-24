//! The main window: three pages, the sheets that open over them, and what frames them.

use std::{cell::RefCell, collections::HashMap, path::PathBuf, rc::Rc, time::Duration};

use cm_core::{
    launcher::{CustomApp, LauncherId, next_custom_id},
    pads::Action,
    shortcuts::Slot,
};
use cm_platform::system;
use cm_ui::{
    Icon, Nav, Type,
    kit::{Button, Look, Spot, Tone},
    motion,
    pad::Press,
    text_field::TextField,
    theme::radius,
};
use gpui::{
    AnimationExt, AnyElement, App, Context, Div, Entity, InteractiveElement, IntoElement, ParentElement, Render, ScrollHandle,
    SharedString, StatefulInteractiveElement, Styled, Subscription, Window, WindowControlArea, div, prelude::FluentBuilder, rems,
};

use crate::{
    i18n::{t, tf},
    model::{Look as Read, Model, Pads, work},
    ui::{
        Draw, Host, draw, handle_of,
        intro::Intro,
        onboarding::Setup,
        rows::{self, MakeChoices, MakeSections},
        settings::{self, Category},
        sheets::{Sheet, SheetKind},
    },
};

// Named for this window, so that closures know what they act on.
type Choices = rows::Choices<Root>;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tab {
    Home,
    Session,
    System,
}

impl Tab {
    const ALL: [(Tab, &'static str); 3] = [(Tab::Home, "Home"), (Tab::Session, "Session"), (Tab::System, "System")];
}

pub struct Root {
    model: Entity<Model>,
    nav: Nav,
    pub tab: Tab,
    /// The launcher whose tile had the focus last.
    pub shown: Option<LauncherId>,
    /// The category open in Session, and the one in System.
    pub categories: [&'static str; 2],
    scrolls: RefCell<HashMap<String, ScrollHandle>>,
    pub sheets: Vec<Sheet>,
    pub setup: Option<Setup>,
    pub intro: Option<Intro>,
    /// Numbers sheets and openings, so none is mistaken for an earlier one.
    pub count: usize,
    _watch: Subscription,
}

impl Root {
    pub fn new(model: Entity<Model>, cx: &mut Context<Self>) -> Self {
        let watch = cx.observe(&model, |root, _, cx| root.model_changed(cx));
        cx.spawn(async move |this, cx| {
            // The clock. It wakes once a minute, and only draws a window that is on screen.
            loop {
                cx.background_executor().timer(Duration::from_secs(60 - system::second().min(59))).await;
                let shown = this.update(cx, |root: &mut Self, cx| {
                    if root.model.read(cx).visible {
                        cx.notify()
                    }
                });
                if shown.is_err() {
                    break;
                }
            }
        })
        .detach();
        Self {
            model,
            nav: Nav::default(),
            tab: Tab::Home,
            shown: None,
            categories: [settings::SESSION[0].key, settings::SYSTEM[0].key],
            scrolls: RefCell::default(),
            sheets: Vec::new(),
            setup: None,
            intro: None,
            count: 0,
            _watch: watch,
        }
    }

    fn model_changed(&mut self, cx: &mut Context<Self>) {
        let visible = self.model.read(cx).visible;
        let home = visible && self.tab == Tab::Home;
        if home {
            let launcher = self.model.read(cx).config.launcher().key();
            self.model.update(cx, |model, cx| model.read_backdrop(&launcher, cx));
        }
        if visible {
            cx.notify();
        }
    }

    pub fn scroll(&self, name: &str) -> ScrollHandle {
        self.scrolls.borrow_mut().entry(name.to_owned()).or_default().clone()
    }

    // ── pages ──────────────────────────────────────────────────────────────────────────────────

    pub fn go(&mut self, tab: Tab, cx: &mut Context<Self>) {
        if self.tab != tab {
            self.tab = tab;
            // Whoever left this page by a tab comes back to the page, not to that tab.
            self.nav.forget_if(&self.place(cx), |name| name.starts_with("tab "));
            if let Some(category) = self.category() {
                self.opened(category.key, cx);
                self.enter_at_first_setting(cx);
            }
        }
        self.model_changed(cx);
    }

    /// The categories of the open page, for the two pages that have them.
    pub fn category(&self) -> Option<&'static Category> {
        let (all, key) = match self.tab {
            Tab::Home => return None,
            Tab::Session => (settings::SESSION, self.categories[0]),
            Tab::System => (settings::SYSTEM, self.categories[1]),
        };
        all.iter().find(|category| category.key == key).or(all.first())
    }

    /// Opens a category of the settings, wherever it is.
    pub fn open_category(&mut self, key: &'static str, cx: &mut Context<Self>) {
        let was_open = self.category().is_some_and(|open| open.key == key);
        let session = settings::SESSION.iter().any(|category| category.key == key);
        self.tab = if session { Tab::Session } else { Tab::System };
        self.categories[usize::from(!session)] = key;
        let entry = format!("category {key}");
        // Whoever comes from another page starts at this category, not where they were here last time.
        self.nav.forget_if(if session { "session" } else { "system" }, |name| name != entry);
        self.nav.prefer("rail", entry);
        self.opened(key, cx);
        if !was_open {
            self.enter_at_first_setting(cx);
        }
        self.model_changed(cx);
    }

    /// Opens a category at one of its settings.
    pub fn open_setting(&mut self, key: &'static str, setting: SharedString, window: &mut Window, cx: &mut Context<Self>) {
        self.close_all(window, cx);
        self.open_category(key, cx);
        self.nav.set_ring(true);
        self.nav.focus(setting, window, cx);
    }

    /// Reads what a category shows and what may have changed since it was open.
    fn opened(&mut self, key: &str, cx: &mut Context<Self>) {
        self.model.update(cx, |model, cx| match key {
            "Screens" => model.look(Read::Displays, cx),
            "Sound" => model.look(Read::Sound, cx),
            "Launchers" => model.look(Read::Launchers, cx),
            "Performance" => model.look(Read::Tools, cx),
            "Games" => {
                model.read_history(cx);
                model.read_games(cx);
            }
            "Controllers" => model.read_wake_devices(cx),
            "Accounts" | "Startup" => model.look(Read::Account, cx),
            _ => {}
        });
    }

    /// The way from the categories into a page leads to its first setting, not to the one beside them.
    fn enter_at_first_setting(&self, cx: &App) {
        if let Some(first) = self.first_setting(cx) {
            self.nav.prefer("page", first);
        }
    }

    fn focus_rail(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if let Some(category) = self.category() {
            self.nav.focus(format!("category {}", category.key), window, cx);
        }
    }

    // ── sheets ─────────────────────────────────────────────────────────────────────────────────

    pub fn open_sheet(&mut self, kind: SheetKind, cx: &mut Context<Self>) {
        self.count += 1;
        self.sheets.push(Sheet { id: self.count, kind, scroll: ScrollHandle::new() });
        cx.notify();
    }

    pub fn open_page(&mut self, title: SharedString, sections: MakeSections, _: &mut Window, cx: &mut Context<Self>) {
        self.open_sheet(SheetKind::Page(title, sections), cx);
    }

    /// Closes the sheet on top. What it was editing stays as it was before.
    pub fn close(&mut self, _: &mut Window, cx: &mut Context<Self>) {
        if let Some(sheet) = self.sheets.pop()
            && matches!(sheet.kind, SheetKind::Shortcut { .. } | SheetKind::Test)
        {
            self.model.update(cx, |model, cx| model.use_pads(Pads::Normal, cx));
        }
        cx.notify();
    }

    pub fn close_all(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        while !self.sheets.is_empty() {
            self.close(window, cx);
        }
    }

    pub fn open_search(&mut self, cx: &mut Context<Self>) {
        if self.setup.is_some() || self.sheets.iter().any(|sheet| matches!(sheet.kind, SheetKind::Search { .. })) {
            return;
        }
        let field = TextField::new(&self.nav, "search field", "", t("SearchPlaceholder"), 60, cx);
        let watch = cx.observe(&field, |_, _, cx| cx.notify());
        self.open_sheet(SheetKind::Search { field, keys: Default::default(), _watch: watch }, cx);
    }

    /// A combination of buttons was held and let go while a shortcut was being recorded.
    pub fn captured(&mut self, mask: u16, window: &mut Window, cx: &mut Context<Self>) {
        use cm_core::shortcuts::{CaptureError, check_capture, masks};
        let Some(Sheet { kind: SheetKind::Shortcut { slot, problem }, .. }) = self.sheets.last_mut() else { return };
        let slot: Slot = *slot;
        let current = masks(&self.model.read(cx).config);
        match check_capture(slot, mask, &current) {
            Ok(mask) => {
                self.close(window, cx);
                self.model.update(cx, |model, cx| {
                    model.change(cx, |config| config.set_shortcut(slot, mask));
                    model.say(cm_ui::kit::Tone::Good, tf("ShortcutSaved", &[&model.shortcut_text(mask)]), cx);
                });
            }
            Err(CaptureError::Cancelled) => self.close(window, cx),
            Err(CaptureError::NotAllowed) => *problem = Some(t("ShortcutNotAllowed")),
            Err(CaptureError::InUse(other)) => *problem = Some(tf("ShortcutInUse", &[&crate::texts::shortcut(other)])),
        }
        cx.notify();
    }

    // ── lists, texts and files ─────────────────────────────────────────────────────────────────

    pub fn choose_from(&mut self, choices: impl Fn(&Model) -> Choices + 'static, window: &mut Window, cx: &mut Context<Self>) {
        self.choose(Rc::new(choices), window, cx);
    }

    /// Windows' own dialog for choosing a file. It runs on a worker, so the window stays alive behind it.
    pub fn pick(
        &mut self,
        title: SharedString,
        kind: (SharedString, &'static str),
        window: &Window,
        cx: &mut Context<Self>,
        then: impl FnOnce(&mut Self, PathBuf, &mut Context<Self>) + 'static,
    ) {
        let (pc, owner) = (self.model.read(cx).pc.clone(), handle_of(window));
        let picked = work("file dialog", move || pc.pick(owner, &title, (&kind.0, kind.1)));
        cx.spawn(async move |this, cx| {
            if let Ok(Some(path)) = picked.await {
                let _ = this.update(cx, |root, cx| then(root, path, cx));
            }
        })
        .detach();
    }

    pub fn add_program(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        self.pick(t("AddProgram"), (t("FilesPrograms"), "*.exe"), window, cx, |root, path, cx| {
            let details = cm_platform::programs::details(&path).unwrap_or_default();
            let name = [details.product, details.description].into_iter().find(|name| !name.trim().is_empty()).unwrap_or_default();
            root.add_app(CustomApp { path: Model::path_text(path), name, ..CustomApp::default() }, cx);
        });
    }

    /// A shortcut already knows the arguments and the folder a game needs.
    pub fn add_shortcut(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        self.pick(t("AddShortcut"), (t("FilesShortcuts"), "*.lnk"), window, cx, |root, path, cx| {
            let name = path.file_stem().map(|name| name.to_string_lossy().into_owned()).unwrap_or_default();
            let Some(recipe) = cm_platform::programs::read_shortcut(&path) else {
                return root.model.update(cx, |model, cx| model.say(Tone::Bad, t("ShortcutUnreadable"), cx));
            };
            root.add_app(
                CustomApp {
                    name,
                    path: Model::path_text(recipe.program),
                    arguments: recipe.arguments,
                    working_directory: Model::path_text(recipe.folder),
                    ..CustomApp::default()
                },
                cx,
            );
        });
    }

    /// Adds a launcher and shows its details, where its name and options can be changed.
    fn add_app(&mut self, mut app: CustomApp, cx: &mut Context<Self>) {
        let id = next_custom_id(&self.model.read(cx).config.custom_apps);
        app.id = id.clone();
        self.model.update(cx, |model, cx| {
            model.say(Tone::Good, tf("AppAdded", &[&app.title()]), cx);
            model.change(cx, |config| config.custom_apps.push(app));
        });
        self.edit_app(&id, cx);
    }

    pub fn edit_app(&mut self, id: &str, cx: &mut Context<Self>) {
        let app = id.to_owned();
        self.open_sheet(SheetKind::Page(t("EditApp"), Rc::new(move |model| settings::app(model, &app))), cx);
    }

    // ── the first start and the opening ────────────────────────────────────────────────────────

    pub fn open_setup(&mut self, cx: &mut Context<Self>) {
        self.setup = Some(Setup::default());
        self.model.update(cx, |model, cx| {
            for what in [Read::Displays, Read::Sound, Read::Launchers] {
                model.look(what, cx);
            }
        });
        cx.notify();
    }

    /// Leaving counts as done: everything in it is in the settings too.
    pub fn leave_setup(&mut self, cx: &mut Context<Self>) {
        self.setup = None;
        self.tab = Tab::Home;
        self.model.update(cx, |model, cx| model.change(cx, |config| config.setup_wizard_done = true));
        self.model_changed(cx);
    }

    pub fn skip_intro(&mut self, cx: &mut Context<Self>) {
        if self.intro.take().is_some() {
            self.model.read(cx).sounds.hush();
            cx.notify();
        }
    }

    // ── drawing ────────────────────────────────────────────────────────────────────────────────

    fn header(&self, draw: &Draw<Self>) -> AnyElement {
        let (ui, model) = (&draw.ui, draw.model);
        let theme = &ui.theme;
        let windowed = !draw.window.is_fullscreen();
        // The first setup is a page of its own, and the others are behind it.
        let setup = self.setup.is_some();
        let tabs = (!setup).then(|| {
            ui.zone("tabs", || {
                Tab::ALL.map(|(tab, name)| {
                    let act = draw.act(move |root, window, cx| {
                        root.close_all(window, cx);
                        root.go(tab, cx);
                    });
                    if self.tab == tab {
                        ui.nav.prefer("tabs", format!("tab {name}"));
                    }
                    ui.tab(Spot::new(format!("tab {name}"), t(name)).act(act), self.tab == tab, draw.cx).into_any_element()
                })
            })
        });
        let update = (model.has_update() && !setup).then(|| {
            ui.zone("tabs", || {
                let act = draw.act(|root, window, cx| root.open_setting("General", "CheckNow".into(), window, cx));
                draw.button(Button::new("update", t("UpdateReady"), act).look(Look::Quiet).icon(Icon::UPDATE))
            })
        });
        let battery = cm_core::controller_battery::lowest(&model.batteries).map(|battery| {
            let low = battery.percent <= 15 && !battery.charging;
            let icon = match battery.percent {
                _ if battery.charging => Icon::CHARGING,
                0..=15 => Icon::BATTERY_LOW,
                16..=60 => Icon::BATTERY_HALF,
                _ => Icon::BATTERY,
            };
            div()
                .flex()
                .items_center()
                .gap_2()
                .text_color(if low { theme.warning } else { theme.muted })
                .child(Icon::PAD.sized(1.25))
                .child(div().body().child(format!("{}%", battery.percent)))
                .child(icon.sized(1.125))
                .id("battery")
                .role(gpui::Role::Label)
                .aria_label(tf("BatteryLabel", &[&battery.name, &battery.percent]))
        });
        let space = |bar: Div| if windowed { bar.window_control_area(WindowControlArea::Drag) } else { bar };
        div()
            .flex_none()
            .flex()
            .flex_col()
            .when(windowed, |header| header.child(space(div().h(rems(0.5)).w_full())))
            .child(
                div()
                    .h(rems(3.75))
                    .flex()
                    .items_center()
                    .child(space(div().w(rems(2.)).h_full()))
                    .children((ui.device.is_pad() && !setup).then(|| ui.glyph(Press::Previous)).flatten())
                    .child(
                        div()
                            .px_1()
                            .flex()
                            .items_center()
                            .gap_1()
                            .children(tabs.into_iter().flatten())
                            .when(setup, |bar| bar.child(space(div().px_4().heading().text_color(theme.muted).child("Console Mode")))),
                    )
                    .children((ui.device.is_pad() && !setup).then(|| ui.glyph(Press::Next)).flatten())
                    .child(space(div().flex_1().h_full()))
                    .child(
                        div()
                            .flex()
                            .items_center()
                            .gap_6()
                            .children(update)
                            .children(battery)
                            .child(div().body().text_color(theme.text).child(system::clock())),
                    )
                    .child(if windowed { window_buttons(draw) } else { div().w(rems(3.)).into_any_element() }),
            )
            .into_any_element()
    }

    /// What the buttons do right now. Nothing with a mouse, which needs no hints.
    fn hints(&self, draw: &Draw<Self>) -> Option<AnyElement> {
        let ui = &draw.ui;
        let focus = draw.focused().unwrap_or_default();
        let list: Vec<(Press, SharedString)> = if let Some(sheet) = self.sheets.last() {
            sheet.kind.hints()
        } else if self.setup.is_some() {
            vec![(Press::Confirm, t("HintSelect")), (Press::Back, t("Later"))]
        } else if self.tab == Tab::Home {
            let mut list = Vec::new();
            if focus.starts_with("tile ") {
                list.push((Press::Confirm, t("HintStart")));
                list.push((Press::Option, t("HintOptions")));
            } else if focus.starts_with("station ") {
                list.push((Press::Confirm, t("HintChange")));
                list.push((Press::Option, t("HintMoreSettings")));
            } else {
                list.push((Press::Confirm, t("HintSelect")));
            }
            list.push((Press::Alt, t("HintSearch")));
            list
        } else {
            vec![(Press::Confirm, t("HintSelect")), (Press::Back, t("Back")), (Press::Alt, t("HintSearch"))]
        };
        let hints: Vec<Div> = list.into_iter().filter_map(|(press, label)| ui.hint(press, label)).collect();
        (!hints.is_empty()).then(|| {
            div().absolute().bottom_0().left_0().h(rems(3.)).px(rems(3.)).flex().items_center().gap_6().children(hints).into_any_element()
        })
    }

    fn toasts(&self, draw: &Draw<Self>) -> Option<AnyElement> {
        let toasts = &draw.model.toasts;
        (!toasts.is_empty()).then(|| {
            div()
                .absolute()
                .bottom(rems(3.5))
                .left_0()
                .right_0()
                .flex()
                .flex_col()
                .items_center()
                .gap_2()
                .children(toasts.iter().map(|toast| draw.ui.toast(toast.id, toast.tone, toast.text.clone())))
                .into_any_element()
        })
    }

    fn page(&self, draw: &Draw<Self>) -> AnyElement {
        let (number, page) = match self.category() {
            _ if self.setup.is_some() => (3, self.setup_page(draw)),
            None => (0, self.home(draw)),
            Some(category) => (self.tab as usize, self.settings_page(category, draw)),
        };
        // Only a change of page is animated: the same page is drawn again without it.
        div()
            .flex_1()
            .min_h_0()
            .flex()
            .flex_col()
            .child(page)
            .with_animation(("page", number), motion::enter(motion::PAGE), |page, t| page.opacity(t))
            .into_any_element()
    }
}

/// Minimize, maximize and close. Windows itself reacts to them, so snapping works as in any window.
fn window_buttons(draw: &Draw<Root>) -> AnyElement {
    let theme = draw.ui.theme;
    let maximized = draw.window.is_maximized();
    let button = |id: &'static str, icon: Icon, area: WindowControlArea| {
        let hover = if area == WindowControlArea::Close { theme.error } else { theme.text.opacity(0.09) };
        div()
            .id(id)
            .w(rems(3.))
            .h(rems(2.5))
            .flex()
            .items_center()
            .justify_center()
            .rounded(radius::control())
            .text_color(theme.muted)
            .hover(move |style| style.bg(hover).text_color(if area == WindowControlArea::Close { theme.on_accent } else { theme.text }))
            .window_control_area(area)
            .role(gpui::Role::Button)
            .aria_label(t(id))
            .child(icon.sized(1.125))
    };
    div()
        .flex_none()
        .ml_4()
        .mr_2()
        .flex()
        .items_center()
        .child(button("Minimize", Icon::MINIMIZE, WindowControlArea::Min))
        .child(button(
            if maximized { "Restore" } else { "Maximize" },
            if maximized { Icon::UNMAXIMIZE } else { Icon::MAXIMIZE },
            WindowControlArea::Max,
        ))
        .child(button("Close", Icon::CLOSE, WindowControlArea::Close))
        .into_any_element()
}

impl Host for Root {
    fn model(&self) -> &Entity<Model> {
        &self.model
    }

    fn nav(&self) -> &Nav {
        &self.nav
    }

    fn place(&self, _: &App) -> String {
        let mut place = match (&self.setup, self.tab) {
            (Some(setup), _) => format!("setup {}", setup.step),
            (None, Tab::Home) => "home".to_owned(),
            (None, Tab::Session) => "session".to_owned(),
            (None, Tab::System) => "system".to_owned(),
        };
        for sheet in &self.sheets {
            place.push_str(&format!("/{}", sheet.id));
        }
        place
    }

    fn back(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if !self.sheets.is_empty() {
            return self.close(window, cx);
        }
        if self.setup.is_some() {
            return self.leave_setup(cx);
        }
        let focus = self.nav.current(window).unwrap_or_default();
        match self.tab {
            Tab::Home => self.nav.focus("primary", window, cx),
            _ if focus.starts_with("category ") || focus == "search" => self.go(Tab::Home, cx),
            _ => self.focus_rail(window, cx),
        }
    }

    fn choose(&mut self, choices: MakeChoices, _: &mut Window, cx: &mut Context<Self>) {
        self.open_sheet(SheetKind::Choices(choices), cx);
    }

    fn option(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if !self.sheets.is_empty() {
            return self.sheet_press(Action::Option, window, cx);
        }
        let focus = self.nav.current(window).unwrap_or_default();
        if let Some(launcher) = focus.strip_prefix("tile ") {
            self.launcher_options(launcher, window, cx);
        } else {
            match focus.as_ref() {
                "station screen" => self.open_category("Screens", cx),
                "station sound" => self.open_category("Sound", cx),
                "station controller" => self.open_category("Controllers", cx),
                _ => {}
            }
        }
    }

    fn alt(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if self.sheets.is_empty() { self.open_search(cx) } else { self.sheet_press(Action::Alt, window, cx) }
    }

    fn menu(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if !self.sheets.is_empty() {
            return self.sheet_press(Action::Menu, window, cx);
        }
        if self.setup.is_none() {
            self.go(if self.tab == Tab::System { Tab::Home } else { Tab::System }, cx);
        }
    }

    fn tab(&mut self, by: i32, window: &mut Window, cx: &mut Context<Self>) {
        if !self.sheets.is_empty() || self.setup.is_some() {
            return;
        }
        let now = Tab::ALL.iter().position(|(tab, _)| *tab == self.tab).unwrap_or(0) as i32;
        let next = Tab::ALL[(now + by).clamp(0, 2) as usize].0;
        if next != self.tab {
            // The tabs themselves never keep the focus: the page that opens takes it.
            self.nav.release(window, cx);
            self.go(next, cx);
        }
    }

    fn moved(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        let Some(focus) = self.nav.current(window) else { return };
        if let Some(launcher) = focus.strip_prefix("tile ").and_then(LauncherId::parse) {
            self.shown = Some(launcher);
        }
        if self.sheets.is_empty()
            && let Some(key) = focus.strip_prefix("category ")
            && let Some(category) = settings::SESSION.iter().chain(settings::SYSTEM).find(|category| category.key == key)
        {
            self.open_category(category.key, cx);
        } else {
            cx.notify();
        }
    }

    fn is_behind(&self, model: &Model) -> bool {
        model.panel || model.session.question.is_some()
    }

    fn is_covered(&self) -> bool {
        self.intro.is_some()
    }

    fn uncover(&mut self, _: &mut Window, cx: &mut Context<Self>) {
        self.skip_intro(cx);
    }
}

impl Render for Root {
    fn render(&mut self, window: &mut Window, cx: &mut Context<Self>) -> impl IntoElement {
        draw(self, window, cx, |root, draw| {
            let theme = &draw.ui.theme;
            let home = root.tab == Tab::Home && root.setup.is_none();
            let page = div()
                .bg(theme.background)
                .flex()
                .flex_col()
                .children(home.then(|| root.backdrop(draw)).flatten())
                .child(root.header(draw))
                .child(root.page(draw))
                .child(div().flex_none().h(rems(if draw.ui.device == cm_ui::pad::Device::Mouse { 1.5 } else { 3. })))
                .children(root.stack(draw))
                .children(root.hints(draw))
                .children(root.toasts(draw))
                .children(root.intro.as_ref().map(|intro| intro.view(draw)));
            draw.frame(page).into_any_element()
        })
    }
}

/// The space beside a page, in rems: more of it on a wide window.
pub fn margin(window: &Window) -> f32 {
    let width = f32::from(window.viewport_size().width / window.rem_size());
    (width * 0.04).clamp(2., 6.)
}
