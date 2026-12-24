//! The windows, and what they share: how presses reach them and what a page is drawn with.
//!
//! A controller, the keyboard and the mouse end up in the same place: a control's own action. That
//! action changes the window's view, so it must never run while the view is being updated already;
//! this is why [`press`] works from outside of it.

pub mod confirm;
pub mod home;
pub mod intro;
pub mod keyboard;
pub mod lists;
pub mod notice;
pub mod onboarding;
pub mod panel;
pub mod root;
pub mod route;
pub mod rows;
pub mod settings;
pub mod sheets;
pub mod windows;

use std::rc::Rc;

use cm_core::pads::Action;
use cm_ui::{
    Direction, Nav, Ui,
    focus::Act,
    kit::Button,
    pad::Device,
    theme::{self, Type},
};
use gpui::{
    AnyElement, App, Context, Div, Entity, InteractiveElement, IntoElement, KeyDownEvent, Render, Styled, WeakEntity, Window,
    px,
};

use crate::{model::Model, sound::Sound};
use rows::MakeChoices;

/// A window that a controller, the keyboard and the mouse drive alike.
pub trait Host: Render + Sized + 'static {
    fn model(&self) -> &Entity<Model>;
    fn nav(&self) -> &Nav;
    /// Names what is on screen, so each page remembers where the user was.
    fn place(&self, cx: &App) -> String;
    /// Closes what is open, or goes one step back.
    fn back(&mut self, window: &mut Window, cx: &mut Context<Self>);
    /// Opens a list to choose from.
    fn choose(&mut self, choices: MakeChoices<Self>, window: &mut Window, cx: &mut Context<Self>);
    /// X: more about what has the focus.
    fn option(&mut self, _window: &mut Window, _cx: &mut Context<Self>) {}
    /// Y: the page's second action.
    fn alt(&mut self, _window: &mut Window, _cx: &mut Context<Self>) {}
    fn menu(&mut self, _window: &mut Window, _cx: &mut Context<Self>) {}
    fn tab(&mut self, _by: i32, _window: &mut Window, _cx: &mut Context<Self>) {}
    /// The focus went to another control.
    fn moved(&mut self, _window: &mut Window, _cx: &mut Context<Self>) {}
    /// What sizes are measured from, in logical pixels: the window, unless it covers only part of a screen.
    fn measured_from(&self, window: &Window) -> (f32, f32) {
        let size = window.viewport_size();
        (size.width.into(), size.height.into())
    }
    /// Something covers the whole window for a moment. Any press only ends that.
    fn is_covered(&self) -> bool {
        false
    }
    fn uncover(&mut self, _window: &mut Window, _cx: &mut Context<Self>) {}
}

/// Everything a page is drawn with. It only reads, so pages can't change anything while they draw.
pub struct Draw<'a, V: Host> {
    pub ui: Ui,
    pub model: &'a Model,
    pub window: &'a Window,
    pub cx: &'a App,
    me: WeakEntity<V>,
    entity: Entity<Model>,
}

impl<V: Host> Draw<'_, V> {
    /// Something a control of this window does.
    pub fn act(&self, run: impl Fn(&mut V, &mut Window, &mut Context<V>) + 'static) -> Act {
        let me = self.me.clone();
        Rc::new(move |window, cx| {
            let _ = me.update(cx, |view, cx| run(view, window, cx));
        })
    }

    /// Something that only concerns the model.
    pub fn change(&self, run: impl Fn(&mut Model, &mut Context<Model>) + 'static) -> Act {
        let model = self.entity.clone();
        Rc::new(move |_, cx| model.update(cx, |model, cx| run(model, cx)))
    }

    /// The window being drawn, for handlers that need more than [`Draw::act`].
    pub fn me(&self) -> WeakEntity<V> {
        self.me.clone()
    }

    pub fn model_entity(&self) -> Entity<Model> {
        self.entity.clone()
    }

    pub fn button(&self, button: Button) -> AnyElement {
        self.ui.button(button, self.window, self.cx).into_any_element()
    }

    /// The control with the focus, when its ring is on screen.
    pub fn focused(&self) -> Option<gpui::SharedString> {
        self.ui.nav.current(self.window)
    }

    /// The window's outermost element: colours, the text face, keys and the mouse.
    pub fn frame(&self, page: Div) -> Div {
        let theme = &self.ui.theme;
        let (me, covered, moved, down) = (self.me.clone(), self.me.clone(), self.entity.clone(), self.entity.clone());
        let (nav, nav_down) = (self.ui.nav.clone(), self.ui.nav.clone());
        self.ui
            .root(page)
            .size_full()
            .overflow_hidden()
            .text_color(theme.text)
            .font_family(theme::text_face())
            .body()
            .capture_key_down(move |_, window, cx| {
                if let Some(view) = covered.upgrade().filter(|view| view.read(cx).is_covered()) {
                    view.update(cx, |view, cx| view.uncover(window, cx));
                    cx.stop_propagation();
                }
            })
            .on_key_down(move |event, window, cx| {
                if let Some(view) = me.upgrade() {
                    key(&view, event, window, cx);
                }
            })
            .on_mouse_move(move |event, window, cx| {
                // Windows repeats the last position when a window opens under the pointer.
                if moved.read(cx).pointer.get() != Some(event.position) {
                    let first = moved.read(cx).pointer.replace(Some(event.position)).is_none();
                    if !first {
                        mouse(&nav, &moved, window, cx);
                    }
                }
            })
            .on_any_mouse_down(move |_, window, cx| mouse(&nav_down, &down, window, cx))
    }
}

/// The window's number in Windows, 0 where there is none.
pub fn handle_of(window: &Window) -> isize {
    use raw_window_handle::{HasWindowHandle, RawWindowHandle};
    match HasWindowHandle::window_handle(window).map(|handle| handle.as_raw()) {
        Ok(RawWindowHandle::Win32(handle)) => handle.hwnd.get(),
        _ => 0,
    }
}

fn mouse(nav: &Nav, model: &Entity<Model>, window: &mut Window, cx: &mut App) {
    if nav.set_ring(false) {
        window.refresh();
    }
    if model.read(cx).device != Device::Mouse {
        model.update(cx, |model, cx| model.uses(Device::Mouse, cx));
    }
}

/// Starts a frame, then draws with everything borrowed for reading only.
pub fn draw<V: Host>(view: &V, window: &mut Window, cx: &mut Context<V>, page: impl FnOnce(&V, &Draw<V>) -> AnyElement) -> AnyElement {
    let entity = view.model().clone();
    let scale = entity.read(cx).config.appearance.text_scale;
    let (width, height) = view.measured_from(window);
    window.set_rem_size(px(theme::rem_for(width, height, scale)));
    if entity.read(cx).device != Device::Mouse {
        // Also in a window that only just opened: what the first press will do has to be on screen.
        view.nav().set_ring(true);
    }
    view.nav().begin(view.place(cx), window, cx);
    let me = cx.weak_entity();
    let (window, cx): (&Window, &App) = (window, cx);
    let model = entity.read(cx);
    let ui = Ui::new(model.theme(), view.nav().clone(), model.device);
    page(view, &Draw { ui, model, window, cx, me, entity: entity.clone() })
}

/// A press from a controller or a key. `view` must not be in use by the caller.
pub fn press<V: Host>(view: &Entity<V>, action: Action, window: &mut Window, cx: &mut App) {
    if view.read(cx).is_covered() {
        return view.update(cx, |view, cx| view.uncover(window, cx));
    }
    let nav = view.read(cx).nav().clone();
    // Whoever presses has to see where they are, also right after a change of page.
    nav.set_ring(true);
    let on_view = |run: fn(&mut V, &mut Window, &mut Context<V>), window: &mut Window, cx: &mut App| view.update(cx, |view, cx| run(view, window, cx));
    let sound = match action {
        Action::Confirm => nav.press(window, cx).then_some(Sound::Confirm),
        Action::Up => step(view, &nav, Direction::Up, window, cx),
        Action::Down => step(view, &nav, Direction::Down, window, cx),
        Action::Left if nav.adjust(-1, window, cx) => Some(Sound::Move),
        Action::Left => step(view, &nav, Direction::Left, window, cx),
        Action::Right if nav.adjust(1, window, cx) => Some(Sound::Move),
        Action::Right => step(view, &nav, Direction::Right, window, cx),
        Action::Back => {
            on_view(V::back, window, cx);
            Some(Sound::Back)
        }
        Action::Option => {
            on_view(V::option, window, cx);
            None
        }
        Action::Alt => {
            on_view(V::alt, window, cx);
            None
        }
        Action::Menu => {
            on_view(V::menu, window, cx);
            None
        }
        Action::PreviousTab | Action::NextTab => {
            let by = if action == Action::NextTab { 1 } else { -1 };
            view.update(cx, |view, cx| view.tab(by, window, cx));
            Some(Sound::Tab)
        }
    };
    if let Some(sound) = sound {
        view.read(cx).model().read(cx).play(sound);
    }
}

fn step<V: Host>(view: &Entity<V>, nav: &Nav, direction: Direction, window: &mut Window, cx: &mut App) -> Option<Sound> {
    nav.step(direction, window, cx).then(|| {
        view.update(cx, |view, cx| view.moved(window, cx));
        Sound::Move
    })
}

fn key<V: Host>(view: &Entity<V>, event: &KeyDownEvent, window: &mut Window, cx: &mut App) {
    let (name, held) = (event.keystroke.key.as_str(), event.keystroke.modifiers);
    if held.alt || held.platform {
        return;
    }
    if name == "tab" && !held.control {
        let nav = view.read(cx).nav().clone();
        nav.cycle(!held.shift, window, cx);
        view.update(cx, |view, cx| view.moved(window, cx));
    } else {
        let action = match name {
            "f" if held.control => Action::Alt,
            "f10" if held.shift => Action::Option,
            _ if held.control || held.shift => return,
            "up" => Action::Up,
            "down" => Action::Down,
            "left" => Action::Left,
            "right" => Action::Right,
            "escape" if !event.is_held => Action::Back,
            "pageup" => Action::PreviousTab,
            "pagedown" => Action::NextTab,
            "menu" => Action::Option,
            "f10" => Action::Menu,
            _ => return,
        };
        press(view, action, window, cx);
    }
    cx.stop_propagation();
    let model = view.read(cx).model().clone();
    if model.read(cx).device != Device::Keyboard {
        model.update(cx, |model, cx| model.uses(Device::Keyboard, cx));
    }
}
