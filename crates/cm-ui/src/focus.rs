//! Moving through a window with a controller or the arrow keys.
//!
//! Every control registers itself while a frame is laid out: its name, its place on screen, and what
//! pressing it does. Directions then go to the nearest control that way, so no page describes its own
//! order. The focus is never lost: when its control goes away, a sheet opens, or one closes, the
//! focus moves to where the user was on that page, or to the place the page suggests.

use std::{
    cell::RefCell,
    collections::HashMap,
    rc::Rc,
    time::{Duration, Instant},
};

use gpui::{App, Bounds, FocusHandle, Pixels, Point, ScrollHandle, SharedString, Window, point, px};

use crate::motion;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Direction {
    Up,
    Down,
    Left,
    Right,
}

/// What pressing a control does.
pub type Act = Rc<dyn Fn(&mut Window, &mut App)>;
/// What left (-1) and right (1) do to a slider.
pub type Adjust = Rc<dyn Fn(i32, &mut Window, &mut App)>;

/// One control as this frame shows it.
#[derive(Clone)]
pub(crate) struct Item {
    pub name: SharedString,
    pub bounds: Bounds<Pixels>,
    /// Sheets lie on higher layers. Only the highest one takes input.
    pub layer: u8,
    /// Controls that belong together. Coming back to a zone returns to where the user left it.
    pub zone: &'static str,
    pub scroll: Option<ScrollHandle>,
    pub act: Option<Act>,
    pub adjust: Option<Adjust>,
    /// Gets the focus when its page or sheet opens.
    pub first: bool,
    /// Reachable, but never chosen on its own (the tabs).
    pub passive: bool,
}

struct Glide {
    scroll: ScrollHandle,
    from: Point<Pixels>,
    to: Point<Pixels>,
    started: Instant,
}

#[derive(Default)]
struct State {
    handles: HashMap<SharedString, FocusHandle>,
    items: Vec<Item>,
    page: SharedString,
    /// Where the focus was when the last frame ended.
    last: Option<(SharedString, u8, SharedString, Bounds<Pixels>)>,
    since: Option<Instant>,
    places: HashMap<(SharedString, u8), SharedString>,
    zones: HashMap<&'static str, SharedString>,
    reveal: bool,
    ring: bool,
    pressed: Option<(SharedString, Instant)>,
    /// Has the focus only because its page had no better place yet, such as while a list is being read.
    stand_in: Option<SharedString>,
    glides: Vec<Glide>,
    /// Where the pointer is, and when it last moved.
    pointer: Option<Point<Pixels>>,
    moved: Option<Instant>,
}

/// The controls of one window. Cloning gives another handle to the same window.
#[derive(Clone, Default)]
pub struct Nav(Rc<RefCell<State>>);

impl Nav {
    /// Starts a frame. `page` names what the window shows, so each page remembers its own place.
    pub fn begin(&self, page: impl Into<SharedString>, window: &Window, cx: &App) {
        let mut state = self.0.borrow_mut();
        state.page = page.into();
        state.items.clear();
        let still = cx.reduce_motion();
        state.glides.retain(|glide| {
            let t = if still { 1. } else { progress(glide.started, motion::SCROLL) };
            glide.scroll.set_offset(glide.from + (glide.to - glide.from) * motion::ease_out(t));
            t < 1.
        });
        if !state.glides.is_empty() {
            window.request_animation_frame();
        }
    }

    pub(crate) fn handle(&self, name: &SharedString, cx: &App) -> FocusHandle {
        self.0.borrow_mut().handles.entry(name.clone()).or_insert_with(|| cx.focus_handle()).clone()
    }

    pub(crate) fn add(&self, item: Item) {
        self.0.borrow_mut().items.push(item);
    }

    /// Ends a frame, once everything has its place: makes sure something in the highest layer has the
    /// focus and is in view.
    pub(crate) fn settle(&self, window: &mut Window, cx: &mut App) {
        let mut state = self.0.borrow_mut();
        let state = &mut *state;
        let layer = state.items.iter().map(|item| item.layer).max().unwrap_or(0);
        let page = state.page.clone();
        state.places.retain(|(_, of), _| *of <= layer);
        let focused = state
            .items
            .iter()
            .find(|item| item.layer == layer && state.handles.get(&item.name).is_some_and(|handle| handle.is_focused(window)));
        if let Some(item) = focused.cloned() {
            if state.stand_in.as_ref() == Some(&item.name)
                && let Some(first) = state.items.iter().find(|item| item.layer == layer && item.first).map(|item| item.name.clone())
            {
                state.stand_in = None;
                let nav = self.clone();
                return window.defer(cx, move |window, cx| nav.go(first, window, cx));
            }
            if state.last.as_ref().is_none_or(|(_, _, name, _)| *name != item.name) {
                state.since = Some(Instant::now());
            }
            state.places.insert((page.clone(), layer), item.name.clone());
            state.zones.insert(item.zone, item.name.clone());
            state.last = Some((page, layer, item.name.clone(), item.bounds));
            if std::mem::take(&mut state.reveal) {
                reveal(&mut state.glides, &item);
                if !state.glides.is_empty() {
                    window.request_animation_frame();
                }
            }
            return;
        }
        let here = |item: &&Item| item.layer == layer;
        let remembered = state.places.get(&(page.clone(), layer));
        let stayed = state.last.as_ref().filter(|(at, of, _, _)| *at == page && *of == layer);
        let place = state
            .items
            .iter()
            .filter(here)
            .find(|item| Some(&item.name) == remembered)
            // Its control went away while the page stayed: the nearest one that is left.
            .or_else(|| {
                let (_, _, _, bounds) = stayed?;
                state
                    .items
                    .iter()
                    .filter(here)
                    .filter(|item| !item.passive)
                    .min_by(|a, b| distance(bounds, &a.bounds).total_cmp(&distance(bounds, &b.bounds)))
            })
            .or_else(|| state.items.iter().filter(here).find(|item| item.first));
        let next = place.or_else(|| state.items.iter().filter(here).find(|item| !item.passive)).or_else(|| state.items.iter().find(here));
        let stands_in = place.is_none();
        if let Some(name) = next.map(|item| item.name.clone()) {
            state.stand_in = stands_in.then(|| name.clone());
            let nav = self.clone();
            window.defer(cx, move |window, cx| nav.go(name, window, cx));
        }
    }

    /// Gives a control the focus and scrolls to it, also when it only appears in the next frame.
    pub fn focus(&self, name: impl Into<SharedString>, window: &mut Window, cx: &mut App) {
        self.stay();
        self.go(name, window, cx);
    }

    /// The user is here now, so the focus doesn't move by itself any more.
    fn stay(&self) {
        self.0.borrow_mut().stand_in = None;
    }

    fn go(&self, name: impl Into<SharedString>, window: &mut Window, cx: &mut App) {
        let handle = self.handle(&name.into(), cx);
        self.0.borrow_mut().reveal = true;
        window.focus(&handle, cx);
        window.refresh();
    }

    /// Lets go of the focus, so the page now open takes it to its own place.
    pub fn release(&self, window: &mut Window, cx: &mut App) {
        window.blur(cx);
        window.refresh();
    }

    /// Forgets where the user was on a page, so it opens at its suggested place.
    pub fn forget(&self, page: &str) {
        self.0.borrow_mut().places.retain(|(of, _), _| of != page);
    }

    /// The same, only when the place is one that `wrong` names.
    pub fn forget_if(&self, page: &str, wrong: impl Fn(&str) -> bool) {
        self.0.borrow_mut().places.retain(|(of, _), name| of != page || !wrong(name));
    }

    /// Names the control a zone is entered at, such as the selected category.
    pub fn prefer(&self, zone: &'static str, name: impl Into<SharedString>) {
        self.0.borrow_mut().zones.insert(zone, name.into());
    }

    pub fn is_focused(&self, name: &str, window: &Window) -> bool {
        self.0.borrow().handles.get(name).is_some_and(|handle| handle.is_focused(window))
    }

    /// The control with the focus.
    pub fn current(&self, window: &Window) -> Option<SharedString> {
        self.focused(window).map(|item| item.name)
    }

    /// Whether a hand is on the mouse. Windows repeats the pointer's place to a window that opens under
    /// it, and console mode itself puts the pointer out of the way. Those come alone, a hand makes many.
    pub fn is_hand_moving(&self, to: Point<Pixels>) -> bool {
        let mut state = self.0.borrow_mut();
        if state.pointer.replace(to).is_none_or(|before| before == to) {
            return false;
        }
        state.moved.replace(Instant::now()).is_some_and(|before| before.elapsed() < Duration::from_millis(500))
    }

    /// Whether the ring is drawn. Moving the mouse hides it, a key or a button brings it back.
    pub fn ring(&self) -> bool {
        self.0.borrow().ring
    }

    /// Returns true when that changed.
    pub fn set_ring(&self, on: bool) -> bool {
        std::mem::replace(&mut self.0.borrow_mut().ring, on) != on
    }

    /// How far the focus has settled on a control: 0 without it, 1 once the ring is at rest.
    pub fn level(&self, name: &str, window: &Window, cx: &App) -> f32 {
        let state = self.0.borrow();
        if !state.ring || !state.handles.get(name).is_some_and(|handle| handle.is_focused(window)) {
            return 0.;
        }
        // Until the frame that notices the change has ended, the time still belongs to the last one.
        let arrived = state.last.as_ref().is_some_and(|(_, _, last, _)| last == name);
        let t = match state.since {
            _ if cx.reduce_motion() => 1.,
            Some(since) if arrived => progress(since, motion::FOCUS),
            _ => 0.,
        };
        if t < 1. {
            window.request_animation_frame();
        }
        motion::ease_out(t)
    }

    /// Whether a control was pressed a moment ago with a controller, which has no "held down" of its
    /// own on screen.
    pub fn is_pressed(&self, name: &str, window: &Window) -> bool {
        let state = self.0.borrow();
        let pressed = state.pressed.as_ref().is_some_and(|(of, at)| of == name && at.elapsed() < motion::PRESS);
        if pressed {
            window.request_animation_frame();
        }
        pressed
    }

    /// Moves the focus. False when there is nothing that way.
    pub fn step(&self, direction: Direction, window: &mut Window, cx: &mut App) -> bool {
        self.set_ring(true);
        self.stay();
        let next = {
            let state = self.0.borrow();
            let Some(from) = self.focused(window) else {
                window.refresh();
                return false;
            };
            let beside = state.beside(&from, direction);
            let reachable =
                state.items.iter().filter(|item| item.layer == from.layer && item.name != from.name && !beside.contains(&item.zone));
            let nearest = reachable
                .filter_map(|item| Some((cost(&from, item, direction)?, item)))
                .min_by(|(a, _), (b, _)| a.total_cmp(b))
                .map(|(_, item)| item);
            nearest.map(|item| {
                // Entering another group of controls: back to where the user left it.
                let left_at = state.zones.get(item.zone).filter(|_| item.zone != from.zone);
                let returned = left_at.and_then(|name| {
                    state
                        .items
                        .iter()
                        .find(|other| other.layer == from.layer && other.name == *name && cost(&from, other, direction).is_some())
                });
                returned.unwrap_or(item).name.clone()
            })
        };
        match next {
            Some(name) => {
                self.focus(name, window, cx);
                true
            }
            None => {
                window.refresh();
                false
            }
        }
    }

    /// Tab and Shift + Tab: every control of the highest layer in reading order, and around again.
    pub fn cycle(&self, forward: bool, window: &mut Window, cx: &mut App) {
        self.set_ring(true);
        let Some(from) = self.focused(window) else { return window.refresh() };
        let next = {
            let state = self.0.borrow();
            let here: Vec<&Item> = state.items.iter().filter(|item| item.layer == from.layer).collect();
            let at = here.iter().position(|item| item.name == from.name).unwrap_or(0);
            let step = if forward { 1 } else { here.len() - 1 };
            here[(at + step) % here.len()].name.clone()
        };
        self.focus(next, window, cx);
    }

    /// Presses the control with the focus.
    pub fn press(&self, window: &mut Window, cx: &mut App) -> bool {
        self.set_ring(true);
        let Some(item) = self.focused(window) else { return false };
        let Some(act) = item.act else { return false };
        self.0.borrow_mut().pressed = Some((item.name, Instant::now()));
        window.refresh();
        act(window, cx);
        true
    }

    /// Changes the slider with the focus. False when what has the focus isn't one.
    pub fn adjust(&self, by: i32, window: &mut Window, cx: &mut App) -> bool {
        let Some(adjust) = self.focused(window).and_then(|item| item.adjust) else { return false };
        self.set_ring(true);
        adjust(by, window, cx);
        true
    }

    /// Scrolls the page the focus is on, for the right stick and for pages that are only read.
    pub fn scroll(&self, by: Pixels, window: &mut Window) {
        let state = self.0.borrow();
        let layer = state.items.iter().map(|item| item.layer).max().unwrap_or(0);
        let with_focus = self.focused(window).and_then(|item| item.scroll);
        let any = || state.items.iter().rev().filter(|item| item.layer == layer).find_map(|item| item.scroll.clone());
        if let Some(scroll) = with_focus.or_else(any) {
            let (before, end) = (scroll.offset(), scroll.max_offset().y);
            let after = point(before.x, (before.y - by).max(-end).min(px(0.)));
            if after != before {
                scroll.set_offset(after);
                window.refresh();
            }
        }
    }

    fn focused(&self, window: &Window) -> Option<Item> {
        let state = self.0.borrow();
        let layer = state.items.iter().map(|item| item.layer).max()?;
        let focused = |item: &&Item| state.handles.get(&item.name).is_some_and(|handle| handle.is_focused(window));
        state.items.iter().filter(|item| item.layer == layer).find(focused).cloned()
    }
}

impl State {
    /// The groups that don't lie past a control as a whole in a direction. Down from the last category
    /// has nothing to go to, even though some of the settings next to it are further down.
    fn beside(&self, from: &Item, direction: Direction) -> Vec<&'static str> {
        let vertical = matches!(direction, Direction::Up | Direction::Down);
        let slack = 0.5 * f32::from(if vertical { from.bounds.size.height } else { from.bounds.size.width });
        let past = |to: &Item| match direction {
            Direction::Up => f32::from(to.bounds.bottom() - from.bounds.top()) <= slack,
            Direction::Down => f32::from(to.bounds.top() - from.bounds.bottom()) >= -slack,
            Direction::Left => f32::from(to.bounds.right() - from.bounds.left()) <= slack,
            Direction::Right => f32::from(to.bounds.left() - from.bounds.right()) >= -slack,
        };
        let others = self.items.iter().filter(|item| item.layer == from.layer && item.zone != from.zone && !item.out_of_sight());
        others.filter(|item| !past(item)).map(|item| item.zone).collect()
    }
}

impl Item {
    /// Rows scrolled away still have a place on screen, often under another control.
    fn out_of_sight(&self) -> bool {
        self.scroll.as_ref().is_some_and(|scroll| !scroll.bounds().intersects(&self.bounds))
    }
}

fn progress(since: Instant, length: Duration) -> f32 {
    (since.elapsed().as_secs_f32() / length.as_secs_f32()).min(1.)
}

/// Scrolls just enough to show the item with some of what comes after it.
fn reveal(glides: &mut Vec<Glide>, item: &Item) {
    let Some(scroll) = &item.scroll else { return };
    let (view, bounds, from, max) = (scroll.bounds(), item.bounds, scroll.offset(), scroll.max_offset());
    let nudge = |start: Pixels, end: Pixels, first: Pixels, last: Pixels| {
        let room = ((last - first) - (end - start)).max(px(0.));
        let margin = ((last - first) * 0.16).min(room / 2.);
        if start < first + margin {
            first + margin - start
        } else if end > last - margin {
            last - margin - end
        } else {
            px(0.)
        }
    };
    let to = point(
        (from.x + nudge(bounds.left(), bounds.right(), view.left(), view.right())).clamp(-max.x, px(0.)),
        (from.y + nudge(bounds.top(), bounds.bottom(), view.top(), view.bottom())).clamp(-max.y, px(0.)),
    );
    if to != from {
        glides.clear();
        glides.push(Glide { scroll: scroll.clone(), from, to, started: Instant::now() });
    }
}

fn distance(a: &Bounds<Pixels>, b: &Bounds<Pixels>) -> f32 {
    let (a, b) = (a.center(), b.center());
    f32::from(a.x - b.x).hypot(f32::from(a.y - b.y))
}

/// How far a control is in a direction, None when it isn't that way at all. Being beside the path
/// weighs more than being further along it.
fn cost(from: &Item, to: &Item, direction: Direction) -> Option<f32> {
    let span = |bounds: &Bounds<Pixels>, vertical: bool| {
        if vertical { (f32::from(bounds.top()), f32::from(bounds.bottom())) } else { (f32::from(bounds.left()), f32::from(bounds.right())) }
    };
    let vertical = matches!(direction, Direction::Up | Direction::Down);
    let (mut a, mut b) = (span(&from.bounds, vertical), span(&to.bounds, vertical));
    if matches!(direction, Direction::Up | Direction::Left) {
        (a, b) = ((-a.1, -a.0), (-b.1, -b.0));
    }
    let gap = b.0 - a.1;
    let overlap_allowed = 0.5 * (a.1 - a.0).min(b.1 - b.0);
    if b.0 + b.1 <= a.0 + a.1 + 1. || gap < -overlap_allowed {
        return None;
    }
    let (across, over) = (span(&from.bounds, !vertical), span(&to.bounds, !vertical));
    let aside = (over.0 - across.1).max(across.0 - over.1).max(0.);
    // What lies under a wide row belongs to all of it, so the row leads to the first of the next group.
    let under = vertical && from.zone != to.zone && over.0 >= across.0 && over.1 <= across.1;
    let off_center = if under { over.0 - across.0 } else { ((over.0 + over.1) - (across.0 + across.1)).abs() / 2. };
    let hidden = to.out_of_sight() && !(from.zone == to.zone && from.scroll.is_some());
    Some(gap.max(0.) + 2.5 * aside + 0.15 * off_center + if hidden { 100_000. } else { 0. })
}
