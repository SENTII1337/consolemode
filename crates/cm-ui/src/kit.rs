//! The components. Each one shows its states (under the pointer, pressed, focused, selected, disabled,
//! busy) without moving anything around it, and describes itself to screen readers.

use std::cell::{Cell, RefCell};

use gpui::{
    AnimationExt, AnyElement, App, Bounds, BoxShadow, Div, ElementId, Hsla, InteractiveElement, IntoElement, ParentElement, PathBuilder,
    Pixels, Role, ScrollHandle, SharedString, SpringAnimation, Stateful, StatefulInteractiveElement, StyleRefinement, Styled, Toggled,
    Window, canvas, div, linear_color_stop, linear_gradient, point, prelude::FluentBuilder, px, quad, relative, rems, transparent_black,
};

use crate::{
    focus::{Act, Adjust, Item, Nav},
    icon::Icon,
    motion,
    pad::{Device, Press},
    theme::{Theme, Type, radius},
};

/// What components need to know about the window they are in. Made anew for every frame.
pub struct Ui {
    pub theme: Theme,
    pub nav: Nav,
    pub device: Device,
    layer: Cell<u8>,
    zone: Cell<&'static str>,
    scroll: RefCell<Option<ScrollHandle>>,
}

/// A control as the focus, the mouse and a screen reader see it.
pub struct Spot {
    name: SharedString,
    label: SharedString,
    about: Option<SharedString>,
    role: Role,
    radius: f32,
    act: Option<Act>,
    adjust: Option<Adjust>,
    first: bool,
    passive: bool,
}

impl Spot {
    /// `name` is unique in the window and stays the same between frames. `label` is what a screen
    /// reader says.
    pub fn new(name: impl Into<SharedString>, label: impl Into<SharedString>) -> Self {
        Self {
            name: name.into(),
            label: label.into(),
            about: None,
            role: Role::Button,
            radius: 0.5,
            act: None,
            adjust: None,
            first: false,
            passive: false,
        }
    }

    pub fn act(mut self, act: Act) -> Self {
        self.act = Some(act);
        self
    }

    pub fn adjust(mut self, adjust: Adjust) -> Self {
        self.adjust = Some(adjust);
        self
    }

    pub fn about(mut self, about: impl Into<SharedString>) -> Self {
        self.about = Some(about.into());
        self
    }

    pub fn role(mut self, role: Role) -> Self {
        self.role = role;
        self
    }

    pub fn radius(mut self, rems: f32) -> Self {
        self.radius = rems;
        self
    }

    /// Gets the focus when its page or sheet opens.
    pub fn first(mut self, first: bool) -> Self {
        self.first = first;
        self
    }

    /// Never gets the focus on its own.
    pub fn passive(mut self) -> Self {
        self.passive = true;
        self
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Look {
    /// The one thing most people came to do. At most one on a page.
    Primary,
    #[default]
    Plain,
    /// Without a background until it is pointed at.
    Quiet,
    /// Deletes or ends something.
    Danger,
}

pub struct Button {
    spot: Spot,
    look: Look,
    icon: Option<Icon>,
    large: bool,
    wide: bool,
    busy: bool,
}

impl Button {
    pub fn new(name: impl Into<SharedString>, label: impl Into<SharedString>, act: Act) -> Self {
        Self { spot: Spot::new(name, label).act(act), look: Look::Plain, icon: None, large: false, wide: false, busy: false }
    }

    pub fn look(mut self, look: Look) -> Self {
        self.look = look;
        self
    }

    pub fn icon(mut self, icon: Icon) -> Self {
        self.icon = Some(icon);
        self
    }

    /// The size of a page's main action.
    pub fn large(mut self) -> Self {
        self.large = true;
        self
    }

    pub fn wide(mut self) -> Self {
        self.wide = true;
        self
    }

    pub fn first(mut self) -> Self {
        self.spot.first = true;
        self
    }

    pub fn about(mut self, about: impl Into<SharedString>) -> Self {
        self.spot.about = Some(about.into());
        self
    }

    pub fn enabled(mut self, enabled: bool) -> Self {
        if !enabled {
            self.spot.act = None;
        }
        self
    }

    /// Already at work: shows it, and ignores further presses.
    pub fn busy(mut self, busy: bool) -> Self {
        self.busy = busy;
        if busy {
            self.spot.act = None;
        }
        self
    }
}

/// What a row lets the user do, on its right side.
pub enum Control {
    /// Only tells something.
    Info(SharedString),
    Switch(bool),
    /// Opens a list. Shows what is chosen now.
    Choice(SharedString),
    /// Opens something else, or does something at once.
    Action(SharedString),
    /// One of several, inside a list.
    Pick(bool),
    /// `share`: the value from 0 to 1.
    Slider {
        share: f32,
        value: SharedString,
    },
    Busy(SharedString),
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tone {
    Neutral,
    Good,
    Caution,
    Bad,
}

impl Tone {
    pub fn icon(self) -> Icon {
        match self {
            Tone::Neutral => Icon::INFO,
            Tone::Good => Icon::DONE,
            Tone::Caution => Icon::WARNING,
            Tone::Bad => Icon::ERROR,
        }
    }

    pub fn color(self, theme: &Theme) -> Hsla {
        match self {
            Tone::Neutral => theme.muted,
            Tone::Good => theme.success,
            Tone::Caution => theme.warning,
            Tone::Bad => theme.error,
        }
    }
}

pub struct Row {
    spot: Spot,
    title: SharedString,
    icon: Option<Icon>,
    picture: Option<AnyElement>,
    /// Something about this row that needs attention.
    note: Option<(Tone, SharedString)>,
    control: Control,
    enabled: bool,
}

impl Row {
    pub fn new(name: impl Into<SharedString>, title: impl Into<SharedString>, control: Control) -> Self {
        let title = title.into();
        Self { spot: Spot::new(name, title.clone()), title, icon: None, picture: None, note: None, control, enabled: true }
    }

    pub fn act(mut self, act: Act) -> Self {
        self.spot.act = Some(act);
        self
    }

    pub fn adjust(mut self, adjust: Adjust) -> Self {
        self.spot.adjust = Some(adjust);
        self
    }

    pub fn text(mut self, text: impl Into<SharedString>) -> Self {
        let text = text.into();
        self.spot.about = (!text.is_empty()).then_some(text);
        self
    }

    pub fn icon(mut self, icon: Icon) -> Self {
        self.icon = Some(icon);
        self
    }

    /// A picture in place of the icon.
    pub fn picture(mut self, picture: Option<AnyElement>) -> Self {
        self.picture = picture;
        self
    }

    pub fn note(mut self, tone: Tone, text: impl Into<SharedString>) -> Self {
        self.note = Some((tone, text.into()));
        self
    }

    pub fn first(mut self, first: bool) -> Self {
        self.spot.first = first;
        self
    }

    pub fn enabled(mut self, enabled: bool) -> Self {
        self.enabled = enabled;
        self
    }
}

impl Ui {
    pub fn new(theme: Theme, nav: Nav, device: Device) -> Self {
        Self { theme, nav, device, layer: Cell::new(0), zone: Cell::new("page"), scroll: RefCell::new(None) }
    }

    /// Lights up a control while the mouse is over it. With a controller in the user's hands the mouse
    /// just lies somewhere, and what is under it would look like a second focus.
    pub fn under_mouse(&self, control: Stateful<Div>, light: impl FnOnce(StyleRefinement) -> StyleRefinement) -> Stateful<Div> {
        if self.device.is_pad() { control } else { control.hover(light) }
    }

    /// Builds something that lies over the page: only its controls can be reached while it is open.
    pub fn over<T>(&self, build: impl FnOnce() -> T) -> T {
        let (layer, scroll) = (self.layer.get(), self.scroll.take());
        self.layer.set(layer + 1);
        let built = self.zone("sheet", build);
        self.layer.set(layer);
        *self.scroll.borrow_mut() = scroll;
        built
    }

    /// Builds controls that belong together. They have to be made inside `build`: a control notes its
    /// zone, layer and scrolling area when it is made, not when it becomes a child.
    pub fn zone<T>(&self, zone: &'static str, build: impl FnOnce() -> T) -> T {
        let before = self.zone.replace(zone);
        let built = build();
        self.zone.set(before);
        built
    }

    /// Everything on a page goes into this: it keeps the focus on something that exists.
    pub fn root(&self, page: Div) -> Div {
        let nav = self.nav.clone();
        page.relative().child(canvas(move |_, window, cx| nav.settle(window, cx), |_, _, _, _| ()).absolute().size_0())
    }

    /// Makes an element a control: reachable, pressable, and named.
    pub fn control(&self, spot: Spot, element: Div, cx: &App) -> Stateful<Div> {
        let handle = self.nav.handle(&spot.name, cx);
        let mut item = Item {
            name: spot.name.clone(),
            bounds: Bounds::default(),
            layer: self.layer.get(),
            zone: self.zone.get(),
            scroll: self.scroll.borrow().clone(),
            act: spot.act.clone(),
            adjust: spot.adjust,
            first: spot.first,
            passive: spot.passive,
        };
        let (nav, name, color, corner) = (self.nav.clone(), spot.name.clone(), self.theme.focus, spot.radius);
        let register = nav.clone();
        let ring = canvas(
            move |bounds, _, _| {
                item.bounds = bounds;
                register.add(item);
            },
            move |bounds, (), window, cx| {
                let level = nav.level(&name, window, cx);
                if level > 0. {
                    paint_ring(bounds, corner, color, level, window);
                }
            },
        );
        element
            .relative()
            .child(ring.absolute().inset_0())
            .id(ElementId::Name(spot.name))
            .track_focus(&handle)
            .role(spot.role)
            .aria_label(spot.label)
            .when_some(spot.about, |element, about| element.aria_description(about))
            .when_some(spot.act, |element, act| {
                element.cursor_pointer().on_click(move |_, window, cx| {
                    cx.stop_propagation();
                    act(window, cx);
                })
            })
    }

    /// Whether to show a control as held down by a controller button.
    fn is_pressed(&self, name: &str, window: &Window) -> bool {
        self.nav.is_pressed(name, window)
    }

    pub fn button(&self, button: Button, window: &Window, cx: &App) -> Stateful<Div> {
        let Button { spot, look, icon, large, wide, busy } = button;
        let theme = &self.theme;
        let ink = |amount: f32| theme.text.opacity(amount);
        let (rest, hover, pressed, text) = match look {
            Look::Primary => (
                theme.accent,
                theme.accent.blend(theme.on_accent.opacity(if theme.light { 0.14 } else { 0. })).blend(ink(if theme.light {
                    0.
                } else {
                    0.18
                })),
                theme.accent.blend(theme.background.opacity(0.22)),
                theme.on_accent,
            ),
            Look::Plain => (theme.surface.blend(ink(0.07)), theme.surface.blend(ink(0.12)), theme.pressed, theme.text),
            Look::Quiet => (transparent_black(), ink(0.07), ink(0.12), theme.text),
            Look::Danger => (theme.error, theme.error.blend(ink(0.16)), theme.error.blend(theme.background.opacity(0.22)), theme.on_accent),
        };
        let label = spot.label.clone();
        let (idle, held) = (spot.act.is_some(), self.is_pressed(&spot.name, window));
        let outline = theme.contrast && look != Look::Primary;
        let body = div()
            .flex_none()
            .flex()
            .items_center()
            .justify_center()
            .gap(rems(0.625))
            .rounded(radius::control())
            .bg(if held { pressed } else { rest })
            .text_color(text)
            .strong()
            .whitespace_nowrap()
            .map(|body| if large { body.h(rems(3.5)).px(rems(1.75)).text_size(rems(1.125)) } else { body.h(rems(2.75)).px(rems(1.25)) })
            .when(wide, |body| body.w_full())
            .when(outline, |body| body.border_1().border_color(theme.line))
            .when(look == Look::Plain && theme.light && !outline, |body| body.border_1().border_color(theme.line))
            .when(!idle && !busy, |body| body.opacity(0.45))
            .map(|body| match (busy, icon) {
                (true, _) => body.child(self.spinner("busy", 1.125, text)),
                (false, Some(icon)) => body.child(icon.sized(if large { 1.5 } else { 1.25 })),
                (false, None) => body,
            })
            .child(div().min_w_0().truncate().child(label));
        self.control(spot, body, cx)
            .when(idle, |body| self.under_mouse(body, |style| style.bg(hover)).active(move |style| style.bg(pressed)))
    }

    /// One setting: what it is on the left, what can be done with it on the right.
    pub fn row(&self, row: Row, window: &Window, cx: &App) -> AnyElement {
        let Row { mut spot, title, icon, picture, note, control, enabled } = row;
        let theme = &self.theme;
        if !enabled {
            spot.act = None;
            spot.adjust = None;
        }
        let interactive = spot.act.is_some() || spot.adjust.is_some();
        let held = self.is_pressed(&spot.name, window);
        let lit = self.nav.level(&spot.name, window, cx);
        let chosen = matches!(control, Control::Pick(true));
        let about = spot.about.clone();
        let (role, spoken) = match &control {
            Control::Switch(_) => (Role::Switch, None),
            Control::Choice(value) => (Role::ComboBox, Some(value.clone())),
            Control::Action(_) | Control::Busy(_) => (Role::Button, None),
            Control::Pick(_) => (Role::RadioButton, None),
            Control::Slider { value, .. } => (Role::Slider, Some(value.clone())),
            Control::Info(value) => (Role::Label, Some(value.clone())),
        };
        spot.role = role;
        let side = self.row_side(&spot.name, &control, enabled);
        let words = div()
            .flex_1()
            .min_w_0()
            .flex()
            .flex_col()
            .child(div().body().text_color(theme.text).child(title))
            .children(about.map(|about| div().caption().max_w(rems(46.)).text_color(theme.muted).child(about)))
            .children(note.map(|(tone, text)| {
                div()
                    .mt_1()
                    .flex()
                    .items_start()
                    .gap_1p5()
                    .caption()
                    .text_color(tone.color(theme))
                    .child(tone.icon().sized(1.125))
                    .child(div().min_w_0().child(text))
            }));
        let body = div()
            .w_full()
            .flex()
            .items_center()
            .gap_4()
            .px_4()
            .py(rems(0.75))
            .min_h(rems(3.5))
            .rounded(radius::control())
            .when(lit > 0., |body| body.bg(theme.surface.opacity(lit)))
            .when(held, |body| body.bg(theme.pressed))
            .when(!enabled, |body| body.opacity(0.5))
            .map(|body| match (picture, icon) {
                (Some(picture), _) => body.child(picture),
                (None, Some(icon)) => body.child(icon.sized(1.5).text_color(if chosen { theme.accent } else { theme.muted })),
                (None, None) => body,
            })
            .child(words)
            .child(side);
        if !interactive && enabled {
            let label = match spoken {
                Some(value) => format!("{}: {value}", spot.label).into(),
                None => spot.label,
            };
            return body.id(ElementId::Name(spot.name)).role(Role::Label).aria_label(label).into_any_element();
        }
        let (hover, pressed) = (theme.surface, theme.pressed);
        self.control(spot, body, cx)
            .when_some(spoken, |body, value| body.aria_value(value))
            .map(|body| match control {
                Control::Switch(on) | Control::Pick(on) => body.aria_toggled(if on { Toggled::True } else { Toggled::False }),
                Control::Slider { share, .. } => {
                    body.aria_numeric_value(share as f64).aria_min_numeric_value(0.).aria_max_numeric_value(1.)
                }
                _ => body,
            })
            .when(enabled, |body| self.under_mouse(body, |style| style.bg(hover)).active(move |style| style.bg(pressed)))
            .into_any_element()
    }

    fn row_side(&self, name: &SharedString, control: &Control, enabled: bool) -> AnyElement {
        let theme = &self.theme;
        let value = |text: &SharedString| div().min_w_0().body().truncate().child(text.clone());
        let side = div().flex_none().max_w(relative(0.5)).flex().items_center().justify_end().gap_2();
        match control {
            Control::Info(text) => side.text_color(theme.muted).child(value(text)).into_any_element(),
            Control::Choice(text) => {
                side.text_color(theme.text).child(value(text)).child(Icon::RIGHT.sized(1.25).text_color(theme.muted)).into_any_element()
            }
            Control::Action(text) if text.is_empty() => side.child(Icon::RIGHT.sized(1.25).text_color(theme.muted)).into_any_element(),
            Control::Action(text) => side.text_color(theme.accent).child(value(text)).into_any_element(),
            Control::Pick(on) => side
                .child(if *on { Icon::SELECTED } else { Icon::UNSELECTED }.sized(1.375).text_color(if *on {
                    theme.accent
                } else {
                    theme.muted
                }))
                .into_any_element(),
            Control::Busy(text) => {
                side.text_color(theme.muted).child(value(text)).child(self.spinner("busy", 1.125, theme.muted)).into_any_element()
            }
            Control::Switch(on) => side.child(self.switch(name, *on)).into_any_element(),
            Control::Slider { share, value: text } => side
                .child(value(text).text_color(if enabled { theme.text } else { theme.muted }))
                .child(self.slider(name, *share))
                .into_any_element(),
        }
    }

    /// The picture of a switch. The knob's place says on or off as clearly as its colour.
    pub fn switch(&self, name: &str, on: bool) -> AnyElement {
        let theme = self.theme;
        let track = div().flex_none().relative().w(rems(2.75)).h(rems(1.5)).rounded_full().border(px(1.5));
        track
            .with_spring(format!("switch {name}"), SpringAnimation::new(motion::SPRING).to(on), move |track, phase| {
                let rest = theme.muted.opacity(0.);
                track
                    .bg(phase.interpolate_clamped(rest, theme.accent))
                    .border_color(phase.interpolate_clamped(theme.muted, theme.accent))
                    .child(
                        div()
                            .absolute()
                            .top(rems(0.1875))
                            .left(rems(phase.interpolate_clamped(0.1875, 1.4375)))
                            .size(rems(0.9375))
                            .rounded_full()
                            .bg(phase.interpolate_clamped(theme.muted, theme.on_accent)),
                    )
            })
            .into_any_element()
    }

    fn slider(&self, name: &str, share: f32) -> AnyElement {
        let theme = self.theme;
        div()
            .flex_none()
            .relative()
            .w(rems(10.))
            .h(rems(1.5))
            .with_spring(format!("slider {name}"), SpringAnimation::new(motion::SPRING).to(share.clamp(0., 1.)), move |el, share| {
                let share = share.clamp(0., 1.);
                let bar = || div().absolute().top(rems(0.625)).left_0().h(rems(0.25)).rounded_full();
                el.child(bar().w_full().bg(theme.line))
                    .child(bar().w(relative(share)).bg(theme.accent))
                    .child(div().absolute().top(rems(0.25)).left(rems(9. * share)).size(rems(1.)).rounded_full().bg(theme.text))
            })
            .into_any_element()
    }

    /// Something is under way. It stands still when motion is reduced.
    pub fn spinner(&self, id: impl Into<ElementId>, size: f32, color: Hsla) -> AnyElement {
        let turning = gpui::Animation::new(std::time::Duration::from_millis(900)).repeat().with_max_fps(60.);
        div()
            .flex_none()
            .size(rems(size))
            .with_animation(id, turning, move |el, t| {
                el.child(canvas(|_, _, _| (), move |bounds, _, window, _| paint_arc(bounds, t, color, window)).size_full())
            })
            .into_any_element()
    }

    /// An entry of the list of categories beside a page.
    pub fn category(&self, spot: Spot, icon: Icon, selected: bool, window: &Window, cx: &App) -> Stateful<Div> {
        let theme = &self.theme;
        let (label, held) = (spot.label.clone(), self.is_pressed(&spot.name, window));
        let color = if selected { theme.text } else { theme.muted };
        let hover = theme.surface;
        let body = div()
            .w_full()
            .flex()
            .items_center()
            .gap_3()
            .min_h(rems(3.))
            .py_1()
            .px_4()
            .rounded(radius::control())
            .when(selected, |body| body.bg(theme.surface))
            .when(held, |body| body.bg(theme.pressed))
            .text_color(color)
            .child(icon.sized(1.375).text_color(if selected { theme.accent } else { theme.muted }))
            .child(div().min_w_0().line_clamp(2).body().when(selected, |text| text.strong()).child(label));
        self.under_mouse(self.control(spot.role(Role::Tab), body, cx).aria_selected(selected), |style| style.bg(hover))
    }

    /// One of the pages named at the top of the window.
    pub fn tab(&self, spot: Spot, selected: bool, cx: &App) -> Stateful<Div> {
        let theme = &self.theme;
        let label = spot.label.clone();
        let hover = theme.text;
        let body = div()
            .flex_none()
            .flex()
            .flex_col()
            .items_center()
            .justify_center()
            .h(rems(2.75))
            .px_4()
            .rounded(radius::control())
            .heading()
            .text_color(if selected { theme.text } else { theme.muted })
            .child(label)
            .child(
                div()
                    .absolute()
                    .bottom(rems(0.125))
                    .left(rems(1.))
                    .right(rems(1.))
                    .h(rems(0.1875))
                    .rounded_full()
                    .when(selected, |line| line.bg(theme.accent)),
            );
        self.under_mouse(self.control(spot.role(Role::Tab).passive(), body, cx).aria_selected(selected), |style| style.text_color(hover))
    }

    /// The title of a page or of a part of it.
    pub fn title(&self, id: impl Into<ElementId>, level: usize, text: impl Into<SharedString>) -> Stateful<Div> {
        let text = text.into();
        div()
            .map(|title| if level == 1 { title.title() } else { title.heading() })
            .text_color(self.theme.text)
            .child(text.clone())
            .id(id)
            .role(Role::Heading)
            .aria_level(level)
            .aria_label(text)
    }

    /// Text that is only read.
    pub fn text(&self, id: impl Into<ElementId>, text: impl Into<SharedString>) -> Div {
        div().body().text_color(self.theme.muted).child(gpui::Text::new(id.into(), text.into()))
    }

    /// Scrolls its content, and shows that there is more above or below.
    pub fn scroll(&self, id: &'static str, handle: &ScrollHandle, behind: Hsla, content: impl FnOnce() -> AnyElement) -> Div {
        let outer = self.scroll.replace(Some(handle.clone()));
        let content = content();
        *self.scroll.borrow_mut() = outer;
        let (above, below) = (handle.offset().y < px(-1.), handle.offset().y > -handle.max_offset().y + px(1.));
        let clear = behind.opacity(0.);
        let edge = |angle: f32| {
            div().absolute().left_0().right_0().h(rems(2.)).bg(linear_gradient(
                angle,
                linear_color_stop(behind, 0.),
                linear_color_stop(clear, 1.),
            ))
        };
        let (thumb, color) = (handle.clone(), self.theme.muted.opacity(0.7));
        div()
            .relative()
            .flex_1()
            .min_h_0()
            .child(div().id(id).size_full().overflow_y_scroll().track_scroll(handle).child(content))
            .when(above, |area| area.child(edge(180.).top_0()))
            .when(below, |area| area.child(edge(0.).bottom_0()))
            .child(
                canvas(
                    |_, _, _| (),
                    move |bounds, _, window, _| {
                        let (view, more) = (bounds.size.height, thumb.max_offset().y);
                        if more <= px(1.) {
                            return;
                        }
                        let length = (view * (view / (view + more))).max(px(24.));
                        let top = bounds.top() + (view - length) * (-thumb.offset().y / more).clamp(0., 1.);
                        let bar = Bounds::new(point(bounds.left(), top), gpui::size(bounds.size.width, length));
                        window.paint_quad(gpui::fill(bar, color).corner_radii(bounds.size.width / 2.));
                    },
                )
                .absolute()
                .top_1()
                .bottom_1()
                .right(rems(-0.5))
                .w(rems(0.1875)),
            )
    }

    /// A panel that comes in from the right, over the page. Build its content inside [`Ui::over`].
    pub fn sheet(&self, id: usize, width: f32, close: Act, content: AnyElement) -> AnyElement {
        let theme = &self.theme;
        let panel = div()
            .occlude()
            .absolute()
            .top_0()
            .bottom_0()
            .w(rems(width))
            .max_w(relative(0.94))
            .flex()
            .flex_col()
            .bg(theme.elevated)
            .when(theme.contrast, |panel| panel.border_l_1().border_color(theme.line))
            .shadow(vec![BoxShadow::new(px(0.), px(0.), gpui::black().opacity(0.4)).blur_radius(px(40.))])
            .child(content);
        div()
            .occlude()
            .absolute()
            .inset_0()
            .child(div().id("behind the sheet").absolute().inset_0().on_click(move |_, window, cx| close(window, cx)).with_animation(
                ("dim", id),
                motion::enter(motion::DIALOG),
                {
                    let scrim = theme.scrim;
                    move |el, t| el.bg(scrim.opacity(t))
                },
            ))
            .child(
                panel.with_animation(("sheet", id), motion::enter(motion::DIALOG), |panel, t| panel.right(rems(-3. * (1. - t))).opacity(t)),
            )
            .into_any_element()
    }

    /// A question in the middle of the window. Build its content inside [`Ui::over`].
    pub fn dialog(&self, id: usize, content: AnyElement) -> AnyElement {
        let theme = &self.theme;
        let panel = div()
            .occlude()
            .w(rems(34.))
            .max_w(relative(0.9))
            .p_8()
            .flex()
            .flex_col()
            .gap_4()
            .rounded(radius::tile())
            .bg(theme.elevated)
            .when(theme.contrast, |panel| panel.border_1().border_color(theme.line))
            .child(content);
        div()
            .occlude()
            .absolute()
            .inset_0()
            .flex()
            .items_center()
            .justify_center()
            .bg(theme.scrim)
            .child(panel.with_animation(("dialog", id), motion::enter(motion::DIALOG), |panel, t| panel.opacity(t).mt(rems(1. - t))))
            .into_any_element()
    }

    /// A problem or a fact in the place it is about, with what can be done right beside it.
    pub fn banner(&self, tone: Tone, title: impl Into<SharedString>, text: Option<SharedString>, actions: Vec<AnyElement>) -> Div {
        let theme = &self.theme;
        let (title, text) = (title.into(), text.filter(|text| !text.is_empty()));
        let spoken = text.as_ref().map_or_else(|| title.clone(), |text| format!("{title} {text}").into());
        div().w_full().child(
            div()
                .flex()
                .items_start()
                .gap_3()
                .p_4()
                .rounded(radius::control())
                .bg(theme.surface)
                .when(theme.contrast || theme.light, |banner| banner.border_1().border_color(theme.line))
                .child(tone.icon().sized(1.5).text_color(tone.color(theme)))
                .child(
                    div()
                        .flex_1()
                        .min_w_0()
                        .flex()
                        .flex_col()
                        .gap_1()
                        .child(div().strong().text_color(theme.text).child(title))
                        .children(text.map(|text| div().body().text_color(theme.muted).child(text)))
                        .when(!actions.is_empty(), |words| words.child(div().mt_2().flex().flex_wrap().gap_2().children(actions))),
                )
                .id("banner")
                .role(if tone == Tone::Bad { Role::Alert } else { Role::Status })
                .aria_label(spoken),
        )
    }

    /// Short news that goes away by itself.
    pub fn toast(&self, id: usize, tone: Tone, text: impl Into<SharedString>) -> AnyElement {
        let (theme, text) = (&self.theme, text.into());
        div()
            .max_w(rems(46.))
            .flex()
            .items_center()
            .gap_3()
            .px_5()
            .py_3()
            .rounded(radius::control())
            .bg(theme.elevated)
            .when(theme.contrast || theme.light, |toast| toast.border_1().border_color(theme.line))
            .shadow(vec![BoxShadow::new(px(0.), px(4.), gpui::black().opacity(0.35)).blur_radius(px(24.))])
            .child(tone.icon().sized(1.375).text_color(tone.color(theme)))
            .child(div().min_w_0().body().text_color(theme.text).child(text.clone()))
            .id(("toast", id))
            .role(if tone == Tone::Bad { Role::Alert } else { Role::Status })
            .aria_label(text)
            .with_animation(("toast in", id), motion::enter(motion::DIALOG), |toast, t| toast.opacity(t).mt(rems(0.75 * (1. - t))))
            .into_any_element()
    }

    /// A place with nothing in it yet, and what to do about that.
    pub fn empty(&self, icon: Icon, title: impl Into<SharedString>, text: impl Into<SharedString>, action: Option<AnyElement>) -> Div {
        div()
            .flex()
            .flex_col()
            .items_start()
            .gap_2()
            .p_4()
            .child(icon.sized(2.).text_color(self.theme.muted))
            .child(div().mt_1().heading().text_color(self.theme.text).child(title.into()))
            .child(div().max_w(rems(36.)).body().text_color(self.theme.muted).child(text.into()))
            .children(action.map(|action| div().mt_2().child(action)))
    }

    /// "Ⓐ Start". Nothing with a mouse.
    pub fn hint(&self, press: Press, label: impl Into<SharedString>) -> Option<Div> {
        let glyph = self.glyph(press)?;
        Some(div().flex_none().flex().items_center().gap_2().caption().text_color(self.theme.muted).child(glyph).child(label.into()))
    }
}

fn paint_ring(bounds: Bounds<Pixels>, corner: f32, color: Hsla, level: f32, window: &mut Window) {
    let rem = window.rem_size();
    let away = rem * (0.1875 + 0.25 * (1. - level));
    let ring = bounds.dilate(away);
    window.paint_quad(quad(ring, rem * corner + away, transparent_black(), rem * 0.15, color.opacity(level), gpui::BorderStyle::Solid));
}

fn paint_arc(bounds: Bounds<Pixels>, turn: f32, color: Hsla, window: &mut Window) {
    let (center, width) = (bounds.center(), bounds.size.width * 0.13);
    let radius = bounds.size.width / 2. - width;
    let at = |share: f32| {
        let angle = share * std::f32::consts::TAU;
        point(center.x + radius * angle.cos(), center.y + radius * angle.sin())
    };
    let mut path = PathBuilder::stroke(width);
    path.move_to(at(turn));
    path.arc_to(point(radius, radius), px(0.), false, true, at(turn + 0.36));
    path.arc_to(point(radius, radius), px(0.), false, true, at(turn + 0.72));
    if let Ok(path) = path.build() {
        window.paint_path(path, color);
    }
}
