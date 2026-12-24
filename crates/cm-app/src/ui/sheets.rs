//! What opens over a page of the main window: lists, pages of rows, questions, texts to type, the
//! search, and the two that take the controllers for themselves, recording a shortcut and testing pads.
//!
//! Sheets lie over each other. Only the one on top takes input, and closing it brings the focus back to
//! the control that opened it.

use std::rc::Rc;

use cm_core::{
    pads::{self, Action, Pad},
    shortcuts::Slot,
};
use cm_ui::{
    Icon, Type,
    focus::Act,
    kit::{Button, Control, Look, Row, Spot, Tone},
    pad::Press,
    text_field::TextField,
    theme::radius,
};
use gpui::{
    AnyElement, App, ClipboardItem, Context, Entity, InteractiveElement, IntoElement, KeyDownEvent, ParentElement, ScrollHandle,
    SharedString, StatefulInteractiveElement, Styled, Subscription, Window, div, prelude::FluentBuilder, relative, rems,
};

use crate::{
    i18n::{t, tf},
    model::{Model, Pads},
    texts,
    ui::{
        Draw, Host,
        keyboard::{self, Keys},
        root::Root,
        rows::{Do, MakeChoices, MakeSections},
        settings,
    },
};

pub struct Sheet {
    pub id: usize,
    pub kind: SheetKind,
    pub scroll: ScrollHandle,
}

pub enum SheetKind {
    Choices(MakeChoices),
    /// Rows under a title.
    Page(SharedString, MakeSections),
    Ask(Ask),
    /// A longer text to read or copy.
    Read(SharedString, SharedString),
    Entry(Entry),
    Search {
        field: Entity<TextField>,
        keys: Keys,
        _watch: Subscription,
    },
    Shortcut {
        slot: Slot,
        problem: Option<SharedString>,
    },
    Test,
}

/// A question before something that can't be undone.
pub struct Ask {
    title: SharedString,
    text: SharedString,
    yes: SharedString,
    look: Look,
    act: Do,
}

impl Ask {
    /// The catalog has `<key>Ask`, `<key>About` and `<key>` for the question, what follows, and the button.
    pub fn new(key: &str, act: impl Fn(&mut Root, &mut Window, &mut Context<Root>) + 'static) -> Self {
        Self { title: t(&format!("{key}Ask")), text: t(&format!("{key}About")), yes: t(key), look: Look::Danger, act: Rc::new(act) }
    }

    /// Nothing gets lost: the button isn't a warning.
    pub fn plain(mut self) -> Self {
        self.look = Look::Primary;
        self
    }

    /// With what the question is about in its title.
    pub fn on(mut self, key: &str, subject: impl std::fmt::Display) -> Self {
        self.title = tf(&format!("{key}Ask"), &[&subject]);
        self
    }
}

type Check = Rc<dyn Fn(&str) -> Option<SharedString>>;
type Save = Rc<dyn Fn(&mut Model, String, &mut Context<Model>)>;

/// A text the user is asked for.
pub struct Text {
    title: SharedString,
    about: SharedString,
    placeholder: SharedString,
    value: String,
    longest: usize,
    check: Check,
    save: Save,
}

impl Text {
    pub fn new(
        title: impl Into<SharedString>,
        value: impl Into<String>,
        save: impl Fn(&mut Model, String, &mut Context<Model>) + 'static,
    ) -> Self {
        Self {
            title: title.into(),
            about: "".into(),
            placeholder: "".into(),
            value: value.into(),
            longest: 260,
            check: Rc::new(|_| None),
            save: Rc::new(save),
        }
    }

    pub fn about(mut self, about: impl Into<SharedString>) -> Self {
        self.about = about.into();
        self
    }

    /// An example of what is expected.
    pub fn like(mut self, example: impl Into<SharedString>) -> Self {
        self.placeholder = example.into();
        self
    }

    pub fn longest(mut self, longest: usize) -> Self {
        self.longest = longest;
        self
    }

    /// Says what is wrong with a text, or None when it can be saved.
    pub fn check(mut self, check: impl Fn(&str) -> Option<SharedString> + 'static) -> Self {
        self.check = Rc::new(check);
        self
    }
}

pub struct Entry {
    title: SharedString,
    about: SharedString,
    field: Entity<TextField>,
    keys: Keys,
    check: Check,
    save: Save,
    problem: Option<SharedString>,
    _watch: Subscription,
}

impl SheetKind {
    /// What the buttons do while this sheet is on top.
    pub fn hints(&self) -> Vec<(Press, SharedString)> {
        match self {
            SheetKind::Choices(_) | SheetKind::Page(..) | SheetKind::Ask(_) | SheetKind::Read(..) => {
                vec![(Press::Confirm, t("HintSelect")), (Press::Back, t("Close"))]
            }
            SheetKind::Entry(_) => vec![(Press::Menu, t("Save")), (Press::Back, t("Cancel"))],
            SheetKind::Search { .. } => vec![(Press::Confirm, t("HintSelect")), (Press::Back, t("Close"))],
            // The buttons belong to the recording and to the test.
            SheetKind::Shortcut { .. } => Vec::new(),
            SheetKind::Test => vec![(Press::Back, t("HintHoldToClose"))],
        }
    }
}

const FIELD: &str = "entry field";
const SEARCH: &str = "search field";

impl Root {
    // ── opening ────────────────────────────────────────────────────────────────────────────────

    pub fn ask(&mut self, ask: Ask, cx: &mut Context<Self>) {
        self.open_sheet(SheetKind::Ask(ask), cx);
    }

    pub fn read(&mut self, title: SharedString, text: SharedString, cx: &mut Context<Self>) {
        self.open_sheet(SheetKind::Read(title, text), cx);
    }

    /// Asks for a text. An empty one is fine unless its check says otherwise.
    pub fn write(&mut self, text: Text, cx: &mut Context<Self>) {
        let Text { title, about, placeholder, value, longest, check, save } = text;
        let field = TextField::new(self.nav(), FIELD, &value, placeholder, longest, cx);
        let watch = cx.observe(&field, |root, _, cx| {
            if let Some(Sheet { kind: SheetKind::Entry(entry), .. }) = root.sheets.last_mut() {
                entry.problem = None;
            }
            cx.notify();
        });
        let entry = Entry { title, about, field, keys: Keys::default(), check, save, problem: None, _watch: watch };
        self.open_sheet(SheetKind::Entry(entry), cx);
    }

    pub fn record_shortcut(&mut self, slot: Slot, cx: &mut Context<Self>) {
        self.model().clone().update(cx, |model, cx| model.use_pads(Pads::Recording(slot), cx));
        self.open_sheet(SheetKind::Shortcut { slot, problem: None }, cx);
    }

    pub fn test_pads(&mut self, cx: &mut Context<Self>) {
        self.model().clone().update(cx, |model, cx| model.use_pads(Pads::Testing, cx));
        self.open_sheet(SheetKind::Test, cx);
    }

    // ── typing ─────────────────────────────────────────────────────────────────────────────────

    /// The field of the sheet on top.
    fn typing(&self) -> Option<Entity<TextField>> {
        match &self.sheets.last()?.kind {
            SheetKind::Entry(entry) => Some(entry.field.clone()),
            SheetKind::Search { field, .. } => Some(field.clone()),
            _ => None,
        }
    }

    pub fn type_text(&mut self, text: &str, window: &mut Window, cx: &mut Context<Self>) {
        if let Some(field) = self.typing() {
            field.update(cx, |field, cx| field.insert(text, window, cx));
        }
        // One capital at a time, as on a phone.
        self.change_keys(|keys| keys.shift = false, cx);
    }

    pub fn erase_text(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if let Some(field) = self.typing() {
            field.update(cx, |field, cx| field.erase(window, cx));
        }
    }

    pub fn change_keys(&mut self, change: impl FnOnce(&mut Keys), cx: &mut Context<Self>) {
        match self.sheets.last_mut().map(|sheet| &mut sheet.kind) {
            Some(SheetKind::Entry(Entry { keys, .. }) | SheetKind::Search { keys, .. }) => change(keys),
            _ => {}
        }
        cx.notify();
    }

    /// Saves what was typed, or says what is wrong with it.
    pub fn submit(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        let Some(Sheet { kind: SheetKind::Entry(entry), .. }) = self.sheets.last_mut() else { return };
        let text = entry.field.read(cx).text().trim().to_owned();
        entry.problem = (entry.check)(&text);
        if entry.problem.is_some() {
            return cx.notify();
        }
        let save = entry.save.clone();
        self.close(window, cx);
        self.model().clone().update(cx, |model, cx| save(model, text, cx));
    }

    /// The buttons that aren't for moving, choosing or going back, while a sheet is open.
    pub fn sheet_press(&mut self, action: Action, window: &mut Window, cx: &mut Context<Self>) {
        if self.typing().is_none() {
            return;
        }
        match action {
            Action::Option => self.erase_text(window, cx),
            Action::Alt => self.type_text(" ", window, cx),
            Action::Menu => self.submit(window, cx),
            _ => {}
        }
    }

    // ── drawing ────────────────────────────────────────────────────────────────────────────────

    /// All open sheets, each one layer above the one before.
    pub(super) fn stack(&self, draw: &Draw<Self>) -> Option<AnyElement> {
        self.stack_from(0, draw)
    }

    fn stack_from(&self, at: usize, draw: &Draw<Self>) -> Option<AnyElement> {
        let sheet = self.sheets.get(at)?;
        Some(draw.ui.over(|| {
            let (this, above) = (self.sheet(sheet, draw), self.stack_from(at + 1, draw));
            div().id(("sheet layer", sheet.id)).absolute().inset_0().child(this).children(above).into_any_element()
        }))
    }

    fn sheet(&self, sheet: &Sheet, draw: &Draw<Self>) -> AnyElement {
        let theme = &draw.ui.theme;
        match &sheet.kind {
            SheetKind::Choices(make) => {
                let choices = make(draw.model);
                let (title, about) = (choices.title.clone(), choices.about.clone());
                panel(draw, sheet, 36., title, about, || draw.choices(choices))
            }
            SheetKind::Page(title, make) => panel(draw, sheet, 52., title.clone(), "".into(), || draw.sections(make(draw.model), None)),
            SheetKind::Read(title, text) => {
                let copied = text.clone();
                let copy = draw.change(move |model, cx| {
                    cx.write_to_clipboard(ClipboardItem::new_string(copied.to_string()));
                    model.say(Tone::Good, t("Copied"), cx);
                });
                panel(draw, sheet, 52., title.clone(), "".into(), || {
                    div()
                        .px_4()
                        .flex()
                        .flex_col()
                        .items_start()
                        .gap_4()
                        .child(draw.button(Button::new("copy text", t("Copy"), copy).icon(Icon::COPY)))
                        .child(draw.ui.text("long text", text.clone()).w_full().text_color(theme.text))
                        .into_any_element()
                })
            }
            SheetKind::Ask(ask) => {
                let run = ask.act.clone();
                let yes = draw.act(move |root, window, cx| {
                    root.close(window, cx);
                    run(root, window, cx);
                });
                let content = question(
                    draw,
                    ask.title.clone(),
                    ask.text.clone(),
                    vec![
                        draw.button(Button::new("cancel", t("Cancel"), closes(draw)).first()),
                        draw.button(Button::new("yes", ask.yes.clone(), yes).look(ask.look)),
                    ],
                );
                draw.ui.dialog(sheet.id, content)
            }
            SheetKind::Entry(entry) => self.entry(sheet, entry, draw),
            SheetKind::Search { field, keys, .. } => search(sheet, field, *keys, draw),
            SheetKind::Shortcut { slot, problem } => recording(sheet, *slot, problem.as_ref(), draw),
            SheetKind::Test => {
                let about = tf("PadTestAbout", &[&draw.model.shortcut_text(cm_core::shortcuts::B)]);
                panel(draw, sheet, 46., t("PadTest"), about, || test(draw))
            }
        }
    }

    fn entry(&self, sheet: &Sheet, entry: &Entry, draw: &Draw<Self>) -> AnyElement {
        let (ui, theme) = (&draw.ui, &draw.ui.theme);
        let with_pad = ui.device.is_pad();
        let submit = draw.act(|root, window, cx| root.submit(window, cx));
        let field =
            ui.field(Spot::new(FIELD, entry.title.clone()).about(entry.about.clone()).first(!with_pad), None, &entry.field, draw.cx);
        let content = div()
            .flex()
            .flex_col()
            .gap_4()
            .child(ui.title("entry title", 1, entry.title.clone()))
            .children((!entry.about.is_empty()).then(|| ui.text("entry about", entry.about.clone())))
            .child(field)
            .children(entry.problem.clone().map(|problem| {
                div()
                    .flex()
                    .items_start()
                    .gap_2()
                    .body()
                    .text_color(theme.error)
                    .child(Icon::ERROR.sized(1.375))
                    .child(div().min_w_0().child(problem.clone()))
                    .id("entry problem")
                    .role(gpui::Role::Alert)
                    .aria_label(problem)
            }))
            .map(|content| {
                if with_pad {
                    content.child(keyboard::keyboard(draw, entry.keys, Some(submit.clone())))
                } else {
                    content.child(
                        div()
                            .mt_2()
                            .flex()
                            .justify_end()
                            .gap_3()
                            .child(draw.button(Button::new("cancel", t("Cancel"), closes(draw))))
                            .child(draw.button(Button::new("save", t("Save"), submit.clone()).look(Look::Primary))),
                    )
                }
            });
        ui.dialog(sheet.id, takes_typing(draw, FIELD, Some(submit), content))
    }
}

/// Keys that nothing else took: Enter in the field is done, and a letter goes into the field from
/// wherever the focus is.
fn takes_typing(draw: &Draw<Root>, name: &'static str, submit: Option<Act>, content: gpui::Div) -> AnyElement {
    let nav = draw.ui.nav.clone();
    let root = draw.me();
    content
        .on_key_down(move |event: &KeyDownEvent, window: &mut Window, cx: &mut App| {
            let (key, held) = (&event.keystroke, event.keystroke.modifiers);
            let in_field = nav.is_focused(name, window);
            if key.key == "enter" {
                if let Some(submit) = submit.as_ref().filter(|_| in_field) {
                    submit(window, cx);
                    cx.stop_propagation();
                }
                return;
            }
            // Ctrl + Alt is AltGr, which writes letters.
            let Some(typed) = key.key_char.clone().filter(|typed| !typed.trim().is_empty() && !typed.chars().any(char::is_control)) else {
                return;
            };
            if in_field || held.platform || held.control != held.alt {
                return;
            }
            if let Some(root) = root.upgrade() {
                root.update(cx, |root, cx| root.type_text(&typed, window, cx));
                nav.focus(name, window, cx);
                cx.stop_propagation();
            }
        })
        .into_any_element()
}

pub fn closes(draw: &Draw<Root>) -> Act {
    draw.act(|root, window, cx| root.close(window, cx))
}

/// A sheet from the right with its title, a way out for the mouse, and content that scrolls.
fn panel(
    draw: &Draw<Root>,
    sheet: &Sheet,
    width: f32,
    title: SharedString,
    about: SharedString,
    content: impl FnOnce() -> AnyElement,
) -> AnyElement {
    let ui = &draw.ui;
    let body = div()
        .size_full()
        .pt_6()
        .pl_6()
        .pr_4()
        .flex()
        .flex_col()
        .child(head(draw, sheet.id, title, about))
        .child(
            ui.scroll("sheet", &sheet.scroll, ui.theme.elevated, || div().px_1().pt_1().pb(rems(3.5)).child(content()).into_any_element()),
        )
        .into_any_element();
    ui.sheet(sheet.id, width, closes(draw), body)
}

fn head(draw: &Draw<Root>, id: usize, title: SharedString, about: SharedString) -> AnyElement {
    let ui = &draw.ui;
    let hover = ui.theme.text.opacity(0.08);
    let close = div()
        .flex_none()
        .size(rems(2.5))
        .flex()
        .items_center()
        .justify_center()
        .rounded(radius::control())
        .text_color(ui.theme.muted)
        .child(Icon::CLOSE.sized(1.375));
    let close = ui.control(Spot::new(format!("close {id}"), t("Close")).act(closes(draw)).passive(), close, draw.cx);
    let close = ui.under_mouse(close, |style| style.bg(hover));
    div()
        .flex_none()
        .pb_4()
        .flex()
        .items_start()
        .gap_3()
        .child(
            div()
                .flex_1()
                .min_w_0()
                .pl_4()
                .flex()
                .flex_col()
                .gap_1()
                .child(ui.title("sheet title", 1, title))
                .children((!about.is_empty()).then(|| ui.text("sheet about", about))),
        )
        .child(close)
        .into_any_element()
}

/// The inside of a dialog: what is asked, what follows from it, and the answers.
pub fn question<V: Host>(draw: &Draw<V>, title: SharedString, text: SharedString, answers: Vec<AnyElement>) -> AnyElement {
    let ui = &draw.ui;
    div()
        .flex()
        .flex_col()
        .gap_3()
        .child(ui.title("question", 1, title))
        .children((!text.is_empty()).then(|| ui.text("question about", text)))
        .child(div().mt_4().flex().flex_wrap().justify_end().gap_3().children(answers))
        .into_any_element()
}

// ── the search ─────────────────────────────────────────────────────────────────────────────────

fn search(sheet: &Sheet, field: &Entity<TextField>, keys: Keys, draw: &Draw<Root>) -> AnyElement {
    let ui = &draw.ui;
    let with_pad = ui.device.is_pad();
    let query = field.read(draw.cx).text().to_owned();
    let found = settings::find(draw.model, &query);
    let open = |found: &settings::Found| {
        let (key, name) = (found.category.key, found.name.clone());
        draw.act(move |root, window, cx| root.open_setting(key, name.clone(), window, cx))
    };
    // Enter in the field takes the best match.
    let best = found.first().map(open);
    let results = || {
        if query.trim().is_empty() {
            return div().px_4().child(ui.text("search help", t("SearchAbout"))).into_any_element();
        }
        if found.is_empty() {
            return ui.empty(Icon::SEARCH, tf("SearchNothing", &[&query.trim()]), t("SearchNothingAbout"), None).into_any_element();
        }
        let rows = found.iter().enumerate().map(|(index, found)| {
            let row = Row::new(format!("found {index}"), found.title.clone(), Control::Action("".into()))
                .text(found.place.clone())
                .icon(found.category.icon)
                .act(open(found));
            ui.row(row, draw.window, draw.cx)
        });
        div().flex().flex_col().children(rows).into_any_element()
    };
    let spot = Spot::new(SEARCH, t("SearchPlaceholder")).first(!with_pad);
    let body = div()
        .size_full()
        .pt_6()
        .pl_6()
        .pr_4()
        .flex()
        .flex_col()
        .child(head(draw, sheet.id, t("Search"), "".into()))
        .child(div().flex_none().px_1().pb_4().child(ui.field(spot, Some(Icon::SEARCH), field, draw.cx)))
        .children(with_pad.then(|| div().flex_none().pb_4().child(keyboard::keyboard(draw, keys, None))))
        .child(
            ui.scroll("sheet", &sheet.scroll, ui.theme.elevated, || div().px_1().pt_1().pb(rems(3.5)).child(results()).into_any_element()),
        );
    ui.sheet(sheet.id, 42., closes(draw), takes_typing(draw, SEARCH, best, body))
}

// ── the controllers ────────────────────────────────────────────────────────────────────────────

fn recording(sheet: &Sheet, slot: Slot, problem: Option<&SharedString>, draw: &Draw<Root>) -> AnyElement {
    let (ui, model) = (&draw.ui, draw.model);
    let theme = &ui.theme;
    let held = model.capturing;
    let shown = if held == 0 { t("ShortcutHold") } else { model.shortcut_text(held) };
    let help = if model.pads.is_empty() {
        t("NoControllerAbout")
    } else {
        tf("ShortcutHoldAbout", &[&model.shortcut_text(cm_core::shortcuts::B)])
    };
    let content = div()
        .flex()
        .flex_col()
        .gap_4()
        .child(ui.title("shortcut title", 1, texts::shortcut(slot)))
        .child(ui.text("shortcut help", help))
        .child(
            div()
                .w_full()
                .h(rems(6.))
                .flex()
                .items_center()
                .justify_center()
                .gap_3()
                .rounded(radius::control())
                .bg(theme.surface)
                .when(theme.light || theme.contrast, |well| well.border_1().border_color(theme.line))
                .text_color(if held == 0 { theme.muted } else { theme.text })
                .child(Icon::PAD.sized(1.75))
                .child(div().title().child(shown.clone()))
                .id("held")
                .role(gpui::Role::Status)
                .aria_label(shown),
        )
        .children(problem.cloned().map(|problem| {
            div()
                .flex()
                .items_start()
                .gap_2()
                .body()
                .text_color(theme.error)
                .child(Icon::ERROR.sized(1.375))
                .child(div().min_w_0().child(problem.clone()))
                .id("shortcut problem")
                .role(gpui::Role::Alert)
                .aria_label(problem)
        }))
        .child(div().mt_2().flex().justify_end().child(draw.button(Button::new("cancel", t("Cancel"), closes(draw)).first())))
        .into_any_element();
    ui.dialog(sheet.id, content)
}

fn test(draw: &Draw<Root>) -> AnyElement {
    let (ui, model) = (&draw.ui, draw.model);
    if model.pads.is_empty() {
        return ui.empty(Icon::PAD, t("NoController"), t("NoControllerAbout"), None).into_any_element();
    }
    // What the pads said last, or a pad at rest until it says something.
    let pads = model.pads.iter().map(|known| {
        let pad = model.tested.iter().find(|pad| pad.id == known.id).cloned().unwrap_or_default();
        let mut facts = vec![t(match known.wireless {
            Some(true) => "PadWireless",
            Some(false) => "PadWired",
            None => "PadLinkUnknown",
        })];
        if let Some(battery) = model.batteries.iter().find(|battery| battery.id == known.id.to_string()) {
            facts.push(tf(if battery.charging { "BatteryCharging" } else { "BatteryAt" }, &[&battery.percent]));
        }
        let facts = facts.iter().map(ToString::to_string).collect::<Vec<_>>().join(", ");
        one_pad(draw, known.name.clone().into(), facts.into(), &pad, known.id)
    });
    // Centre buttons that arrive through a device of their own.
    let centre = model.tested.iter().any(|pad| pad.id > u32::MAX / 2 && pad.buttons != 0);
    div()
        .px_4()
        .flex()
        .flex_col()
        .gap_8()
        .children(pads)
        .children(centre.then(|| ui.text("centre button", tf("PadCentre", &[&model.shortcut_text(cm_core::shortcuts::GUIDE)]))))
        .into_any_element()
}

fn one_pad(draw: &Draw<Root>, name: SharedString, facts: SharedString, pad: &Pad, id: u32) -> AnyElement {
    let ui = &draw.ui;
    let theme = ui.theme;
    let held = pads::describe(pad, draw.model.playstation());
    let stick = |(x, y): (f32, f32), label: SharedString| {
        let place = |value: f32| relative(0.5 + value.clamp(-1., 1.) * 0.38);
        div()
            .flex_none()
            .flex()
            .flex_col()
            .items_center()
            .gap_1()
            .child(
                div().relative().size(rems(5.)).rounded_full().border_1().border_color(theme.muted.opacity(0.6)).child(
                    div()
                        .absolute()
                        .left(place(x))
                        .top(place(-y))
                        .ml(rems(-0.5))
                        .mt(rems(-0.5))
                        .size(rems(1.))
                        .rounded_full()
                        .bg(if x.hypot(y) > 0.25 { theme.accent } else { theme.muted }),
                ),
            )
            .child(div().caption().text_color(theme.muted).child(label))
    };
    let trigger = |share: f32, label: SharedString| {
        div()
            .w_full()
            .flex()
            .items_center()
            .gap_3()
            .child(div().w(rems(6.)).flex_none().caption().text_color(theme.muted).child(label))
            .child(
                div()
                    .flex_1()
                    .h(rems(0.375))
                    .rounded_full()
                    .bg(theme.line)
                    .child(div().h_full().rounded_full().bg(theme.accent).w(relative(share.clamp(0., 1.)))),
            )
    };
    div()
        .flex()
        .flex_col()
        .gap_4()
        .child(
            div().flex().items_center().gap_3().child(Icon::PAD.sized(1.75).text_color(theme.muted)).child(
                div()
                    .flex_1()
                    .min_w_0()
                    .child(ui.title(("pad", id as usize), 2, name))
                    .child(div().caption().text_color(theme.muted).child(facts)),
            ),
        )
        .child(
            div()
                .h(rems(3.25))
                .px_4()
                .flex()
                .items_center()
                .rounded(radius::control())
                .bg(theme.surface)
                .heading()
                .text_color(if held.is_empty() { theme.muted } else { theme.text })
                .child(if held.is_empty() { t("PadPressAnything") } else { held.into() }),
        )
        .child(
            div()
                .flex()
                .items_center()
                .gap_8()
                .child(stick(pad.left, t("PadLeftStick")))
                .child(stick(pad.right, t("PadRightStick")))
                .child(
                    div()
                        .flex_1()
                        .min_w_0()
                        .flex()
                        .flex_col()
                        .gap_4()
                        .child(trigger(pad.triggers.0, t("PadLeftTrigger")))
                        .child(trigger(pad.triggers.1, t("PadRightTrigger"))),
                ),
        )
        .into_any_element()
}
