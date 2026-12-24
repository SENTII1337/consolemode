//! Settings as data. A page is a list of sections with rows; what a row shows comes from the model every
//! time it is drawn, so nothing on screen can be out of date. The search goes through the same data.

use std::rc::Rc;

use cm_core::config::Config;
use cm_ui::{
    Icon,
    focus::Act,
    kit::{Button, Control, Row, Tone},
};
use gpui::{AnyElement, Context, IntoElement, ParentElement, SharedString, Styled, Window, div, rems};

use crate::{
    i18n::t,
    model::Model,
    ui::{Draw, Host, root::Root},
};

pub type Do<V = Root> = Rc<dyn Fn(&mut V, &mut Window, &mut Context<V>)>;
pub type MakeChoices<V = Root> = Rc<dyn Fn(&Model) -> Choices<V>>;
pub type MakeSections = Rc<dyn Fn(&Model) -> Vec<Section>>;
/// Gives the model a new value of `T`.
pub type Set<T> = Rc<dyn Fn(&mut Model, T, &mut Context<Model>)>;

pub enum Kind<V: Host = Root> {
    Switch(bool, Set<bool>),
    /// Opens a list to choose from.
    Choice(SharedString, MakeChoices<V>),
    Action(SharedString, Do<V>),
    /// `adjust` gets how many steps to go, and which way.
    Slider {
        share: f32,
        value: SharedString,
        adjust: Set<i32>,
    },
    Info(SharedString),
    Busy(SharedString),
}

pub struct Setting<V: Host = Root> {
    pub name: SharedString,
    pub title: SharedString,
    pub about: SharedString,
    pub kind: Kind<V>,
    pub icon: Option<Icon>,
    pub note: Option<(Tone, SharedString)>,
    pub enabled: bool,
}

impl<V: Host> Setting<V> {
    /// `key` names the row and its title. [`Setting::about`] takes the text `<key>About`.
    fn new(key: &'static str, kind: Kind<V>) -> Self {
        Self { name: key.into(), title: t(key), about: "".into(), kind, icon: None, note: None, enabled: true }
    }

    pub fn switch(key: &'static str, on: bool, set: impl Fn(&mut Config, bool) + 'static) -> Self {
        let set = Rc::new(set);
        Self::new(
            key,
            Kind::Switch(
                on,
                Rc::new(move |model, on, cx| {
                    let set = set.clone();
                    model.change(cx, move |config| set(config, on));
                }),
            ),
        )
    }

    /// A switch for something that isn't a plain setting.
    pub fn switch_with(key: &'static str, on: bool, set: impl Fn(&mut Model, bool, &mut Context<Model>) + 'static) -> Self {
        Self::new(key, Kind::Switch(on, Rc::new(set)))
    }

    pub fn choice(key: &'static str, value: impl Into<SharedString>, choices: impl Fn(&Model) -> Choices<V> + 'static) -> Self {
        Self::new(key, Kind::Choice(value.into(), Rc::new(choices)))
    }

    /// `label`: what is on the right side; empty for a row that opens something.
    pub fn action(key: &'static str, label: impl Into<SharedString>, act: impl Fn(&mut V, &mut Window, &mut Context<V>) + 'static) -> Self {
        Self::new(key, Kind::Action(label.into(), Rc::new(act)))
    }

    /// An action that only concerns the model.
    pub fn does(key: &'static str, label: impl Into<SharedString>, act: impl Fn(&mut Model, &mut Context<Model>) + 'static) -> Self {
        Self::action(key, label, move |view, _, cx| view.model().clone().update(cx, |model, cx| act(model, cx)))
    }

    pub fn slider(
        key: &'static str,
        share: f32,
        value: impl Into<SharedString>,
        adjust: impl Fn(&mut Model, i32, &mut Context<Model>) + 'static,
    ) -> Self {
        Self::new(key, Kind::Slider { share, value: value.into(), adjust: Rc::new(adjust) })
    }

    pub fn info(key: &'static str, value: impl Into<SharedString>) -> Self {
        Self::new(key, Kind::Info(value.into()))
    }

    pub fn busy(key: &'static str, value: impl Into<SharedString>) -> Self {
        Self::new(key, Kind::Busy(value.into()))
    }

    /// For rows made from a list: a name of its own, and a title that isn't in the catalog.
    pub fn named(mut self, name: impl Into<SharedString>, title: impl Into<SharedString>) -> Self {
        self.name = name.into();
        self.title = title.into();
        self
    }

    pub fn about(mut self) -> Self {
        self.about = t(&format!("{}About", self.name));
        self
    }

    pub fn text(mut self, text: impl Into<SharedString>) -> Self {
        self.about = text.into();
        self
    }

    pub fn icon(mut self, icon: Icon) -> Self {
        self.icon = Some(icon);
        self
    }

    pub fn note(mut self, tone: Tone, text: impl Into<SharedString>) -> Self {
        self.note = Some((tone, text.into()));
        self
    }

    pub fn enabled(mut self, enabled: bool) -> Self {
        self.enabled = enabled;
        self
    }

    /// Whether the focus can go to it and do something there.
    pub fn can_be_used(&self) -> bool {
        self.enabled && !matches!(self.kind, Kind::Info(_) | Kind::Busy(_))
    }
}

impl Setting {
    /// Opens a page of rows over this one.
    pub fn page(key: &'static str, value: impl Into<SharedString>, sections: impl Fn(&Model) -> Vec<Section> + 'static) -> Self {
        let sections: MakeSections = Rc::new(sections);
        Self::action(key, value, move |root, window, cx| root.open_page(t(key), sections.clone(), window, cx))
    }
}

pub struct Section<V: Host = Root> {
    pub title: SharedString,
    pub about: SharedString,
    pub banner: Option<Banner<V>>,
    pub rows: Vec<Setting<V>>,
}

/// Something that needs attention, with what can be done about it.
pub struct Banner<V: Host = Root> {
    pub tone: Tone,
    pub title: SharedString,
    pub text: SharedString,
    pub actions: Vec<(&'static str, Do<V>)>,
}

impl<V: Host> Banner<V> {
    pub fn new(tone: Tone, title: impl Into<SharedString>, text: impl Into<SharedString>) -> Self {
        Self { tone, title: title.into(), text: text.into(), actions: Vec::new() }
    }

    pub fn action(mut self, key: &'static str, act: impl Fn(&mut V, &mut Window, &mut Context<V>) + 'static) -> Self {
        self.actions.push((key, Rc::new(act)));
        self
    }
}

impl<V: Host> Section<V> {
    pub fn new(title: &'static str) -> Self {
        Self::titled(if title.is_empty() { "".into() } else { t(title) })
    }

    /// With a title that isn't in the catalog.
    pub fn titled(title: impl Into<SharedString>) -> Self {
        Self { title: title.into(), about: "".into(), banner: None, rows: Vec::new() }
    }

    pub fn about(mut self, text: impl Into<SharedString>) -> Self {
        self.about = text.into();
        self
    }

    pub fn row(mut self, row: Setting<V>) -> Self {
        self.rows.push(row);
        self
    }

    pub fn row_if(self, on: bool, row: impl FnOnce() -> Setting<V>) -> Self {
        if on { self.row(row()) } else { self }
    }

    pub fn rows(mut self, rows: impl IntoIterator<Item = Setting<V>>) -> Self {
        self.rows.extend(rows);
        self
    }

    pub fn banner(mut self, banner: Option<Banner<V>>) -> Self {
        self.banner = banner;
        self
    }
}

/// A list to choose from.
pub struct Choices<V: Host = Root> {
    pub title: SharedString,
    pub about: SharedString,
    pub options: Vec<Choice<V>>,
    /// Said when there is nothing to choose from.
    pub empty: SharedString,
    /// Several can be on at once, so the list stays open.
    pub several: bool,
    /// The options do something instead of being a choice, so none is marked as chosen.
    pub plain: bool,
    /// Where the focus starts when none is chosen.
    pub start: usize,
}

pub struct Choice<V: Host = Root> {
    pub label: SharedString,
    pub about: SharedString,
    pub chosen: bool,
    pub act: Do<V>,
}

impl<V: Host> Choices<V> {
    pub fn new(title: impl Into<SharedString>) -> Self {
        Self {
            title: title.into(),
            about: "".into(),
            options: Vec::new(),
            empty: t("NothingToChoose"),
            several: false,
            plain: false,
            start: 0,
        }
    }

    pub fn about(mut self, text: impl Into<SharedString>) -> Self {
        self.about = text.into();
        self
    }

    pub fn empty(mut self, text: impl Into<SharedString>) -> Self {
        self.empty = text.into();
        self
    }

    pub fn several(mut self) -> Self {
        self.several = true;
        self
    }

    pub fn without_marks(mut self) -> Self {
        self.plain = true;
        self
    }

    /// An option that opens something of its own.
    pub fn opens(
        mut self,
        label: impl Into<SharedString>,
        chosen: bool,
        act: impl Fn(&mut V, &mut Window, &mut Context<V>) + 'static,
    ) -> Self {
        self.options.push(Choice { label: label.into(), about: "".into(), chosen, act: Rc::new(act) });
        self
    }

    pub fn does(self, label: impl Into<SharedString>, chosen: bool, act: impl Fn(&mut Model, &mut Context<Model>) + 'static) -> Self {
        self.opens(label, chosen, move |view, _, cx| view.model().clone().update(cx, |model, cx| act(model, cx)))
    }

    /// An option that sets something in the settings.
    pub fn set(self, label: impl Into<SharedString>, chosen: bool, set: impl Fn(&mut Config) + 'static) -> Self {
        self.does(label, chosen, move |model, cx| model.change(cx, |config| set(config)))
    }

    /// Says more about the option added last.
    pub fn with(mut self, about: impl Into<SharedString>) -> Self {
        if let Some(option) = self.options.last_mut() {
            option.about = about.into();
        }
        self
    }
}

/// Values the settings keep as a word, each with its name from the catalog.
pub fn choose_key<V: Host>(
    title: &'static str,
    current: &str,
    keys: &[(&'static str, &'static str)],
    set: fn(&mut Config, String),
) -> Choices<V> {
    keys.iter().fold(Choices::new(t(title)), |choices, (key, name)| {
        let key = *key;
        choices.set(t(name), current == key, move |config| set(config, key.to_owned()))
    })
}

impl<V: Host> Draw<'_, V> {
    /// Draws sections of rows. `first`: the name of the row to start at.
    pub fn sections(&self, sections: Vec<Section<V>>, first: Option<&SharedString>) -> AnyElement {
        let ui = &self.ui;
        let mut unclaimed = first.is_none();
        let children = sections
            .into_iter()
            .enumerate()
            .map(|(index, section)| {
                let head = (!section.title.is_empty() || !section.about.is_empty()).then(|| {
                    div()
                        .px_4()
                        .pb_2()
                        .flex()
                        .flex_col()
                        .gap_1()
                        .children((!section.title.is_empty()).then(|| ui.title(("section", index), 2, section.title.clone())))
                        .children((!section.about.is_empty()).then(|| ui.text(("about", index), section.about.clone()).max_w(rems(46.))))
                });
                let banner = section.banner.map(|banner| div().pb_2().child(self.banner(banner)));
                let rows: Vec<AnyElement> = section
                    .rows
                    .into_iter()
                    .map(|row| {
                        let is_first = first.is_some_and(|first| *first == row.name) || std::mem::take(&mut unclaimed);
                        self.setting(row, is_first)
                    })
                    .collect();
                div().flex().flex_col().children(head).children(banner).children(rows)
            })
            .collect::<Vec<_>>();
        div().flex().flex_col().gap_8().pb_8().children(children).into_any_element()
    }

    pub fn banner(&self, banner: Banner<V>) -> AnyElement {
        let Banner { tone, title, text, actions } = banner;
        let actions =
            self.ui.zone("banner", || actions.into_iter().map(|(key, run)| self.button(Button::new(key, t(key), self.run(run)))).collect());
        self.ui.banner(tone, title, Some(text), actions).into_any_element()
    }

    pub fn setting(&self, row: Setting<V>, first: bool) -> AnyElement {
        let Setting { name, title, about, kind, icon, note, enabled } = row;
        let (control, press, adjust): (Control, Option<Act>, _) = match kind {
            Kind::Switch(on, set) => (Control::Switch(on), Some(self.change(move |model, cx| set(model, !on, cx))), None),
            Kind::Choice(value, choices) => {
                (Control::Choice(value), Some(self.act(move |view, window, cx| view.choose(choices.clone(), window, cx))), None)
            }
            Kind::Action(label, run) => (Control::Action(label), Some(self.run(run)), None),
            Kind::Slider { share, value, adjust } => {
                let model = self.model_entity();
                let adjust: cm_ui::focus::Adjust = Rc::new(move |by, _, cx| model.update(cx, |model, cx| adjust(model, by, cx)));
                (Control::Slider { share, value }, None, Some(adjust))
            }
            Kind::Info(value) => (Control::Info(value), None, None),
            Kind::Busy(value) => (Control::Busy(value), None, None),
        };
        let mut row = Row::new(name, title, control).text(about).first(first).enabled(enabled);
        if let Some(press) = press {
            row = row.act(press);
        }
        if let Some(adjust) = adjust {
            row = row.adjust(adjust);
        }
        if let Some(icon) = icon {
            row = row.icon(icon);
        }
        if let Some((tone, text)) = note {
            row = row.note(tone, text);
        }
        self.ui.row(row, self.window, self.cx)
    }

    /// The options of a list. Choosing one closes it, unless several can be on.
    pub fn choices(&self, choices: Choices<V>) -> AnyElement {
        if choices.options.is_empty() {
            return self.ui.empty(Icon::INFO, choices.empty, "", None).into_any_element();
        }
        // One list can lie over another, so each names its options after itself.
        let any = choices.options.iter().any(|option| option.chosen);
        let (several, plain, start, title) = (choices.several, choices.plain, choices.start, choices.title);
        let rows = choices.options.into_iter().enumerate().map(|(index, option)| {
            let run = option.act;
            let act = self.act(move |view: &mut V, window, cx| {
                if !several {
                    view.back(window, cx);
                }
                run(view, window, cx);
            });
            let row = Row::new(
                format!("option {title} {index}"),
                option.label,
                if plain { Control::Action("".into()) } else { Control::Pick(option.chosen) },
            )
            .text(option.about)
            .act(act)
            .first(if any { option.chosen } else { index == start });
            self.ui.row(row, self.window, self.cx)
        });
        div().flex().flex_col().children(rows).into_any_element()
    }

    pub fn run(&self, run: Do<V>) -> Act {
        self.act(move |view, window, cx| run(view, window, cx))
    }
}
