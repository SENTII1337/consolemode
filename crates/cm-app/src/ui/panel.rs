//! The panel over a game: what someone changes in the middle of playing, without leaving the game's
//! screen. It has three short pages, and gives the focus back to the game when it closes.

use std::{cell::RefCell, rc::Rc, time::Duration};

use cm_core::{
    controller_battery,
    display::{Mode, Rect},
    helper_apps::{App as Helper, Status},
    rtss_overlay,
    session::{Command, Phase},
    session_menu_tour::{Stop, progress, stops},
};
use cm_platform::{system, thumbnails::Thumbnails, windows_list::Switchable};
use cm_ui::{
    Icon, Nav, Type,
    kit::{Button, Control, Look, Row, Spot, Tone},
    pad::{Device, Press},
    theme::radius,
};
use gpui::{
    AnyElement, App, Context, Entity, InteractiveElement, IntoElement, ParentElement, Render, ScrollHandle, StatefulInteractiveElement,
    Styled, Subscription, Window, canvas, div, prelude::FluentBuilder, rems,
};

use crate::{
    i18n::{t, tf},
    model::{Look as Read, Model},
    texts,
    ui::{
        Draw, Host, draw, handle_of, lists,
        rows::{Banner, Kind, MakeChoices, Section, Setting},
        settings::{modes_of, volume},
        sheets::question,
    },
};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Page {
    Quick,
    Windows,
    Tools,
}

const PAGES: [(Page, &str); 3] = [(Page::Quick, "PanelQuick"), (Page::Windows, "PanelWindows"), (Page::Tools, "PanelTools")];

enum Over {
    Choices(MakeChoices<Panel>),
    CloseWindow(Switchable),
}

pub struct Panel {
    model: Entity<Model>,
    nav: Nav,
    page: Page,
    over: Vec<(usize, Over, ScrollHandle)>,
    scrolls: [ScrollHandle; 3],
    count: usize,
    /// The screen the panel lies on, in real pixels. Letters are as large as in the main window.
    pub screen: Rect,
    /// The guided tour, and the stop it is at.
    tour: Option<(Vec<Stop>, usize)>,
    thumbnails: Rc<RefCell<Option<Thumbnails>>>,
    _watch: Subscription,
}

/// How wide the panel is, in rems.
const WIDTH: f32 = 33.;
/// Height of the line that says what the buttons do, in rems.
const HINTS: f32 = 3.25;

impl Panel {
    pub fn new(model: Entity<Model>, screen: Rect, window: &Window, cx: &mut Context<Self>) -> Self {
        let watch = cx.observe(&model, |_, _, cx| cx.notify());
        model.update(cx, |model, cx| {
            model.look(Read::Sound, cx);
            model.look(Read::Displays, cx);
            model.look(Read::Tools, cx);
            model.read_windows(cx);
        });
        cx.spawn(async move |this, cx| {
            loop {
                cx.background_executor().timer(Duration::from_secs(60 - system::second().min(59))).await;
                if this.update(cx, |_: &mut Self, cx| cx.notify()).is_err() {
                    break;
                }
            }
        })
        .detach();
        let pretend = model.read(cx).pc.is_pretend();
        let thumbnails = (!pretend).then(|| Thumbnails::new(handle_of(window)));
        Self {
            model,
            nav: Nav::default(),
            page: Page::Quick,
            over: Vec::new(),
            scrolls: Default::default(),
            count: 0,
            screen,
            tour: None,
            thumbnails: Rc::new(RefCell::new(thumbnails)),
            _watch: watch,
        }
    }

    /// Where the panel goes on a screen: along its right edge, over its whole height.
    pub fn place(screen: Rect, text_percent: u32, scale: f32) -> Rect {
        let rem = cm_ui::theme::rem_for(screen.width as f32 / scale, screen.height as f32 / scale, text_percent) * scale;
        let width = ((WIDTH * rem) as u32).min(screen.width * 7 / 10).max(1);
        Rect { x: screen.x + (screen.width - width) as i32, y: screen.y, width, height: screen.height }
    }

    /// Closes the panel. `to_game`: the window that was under it takes over again.
    pub fn close(&mut self, to_game: bool, cx: &mut Context<Self>) {
        self.model.update(cx, |model, cx| {
            model.panel = false;
            if to_game {
                model.return_to_game(cx);
            }
            cx.notify();
        });
    }

    fn open(&mut self, page: Page, window: &mut Window, cx: &mut Context<Self>) {
        if self.page != page {
            self.page = page;
            if page == Page::Windows {
                self.model.update(cx, |model, cx| model.read_windows(cx));
            }
            self.nav.release(window, cx);
            cx.notify();
        }
    }

    fn put_over(&mut self, over: Over, cx: &mut Context<Self>) {
        self.count += 1;
        self.over.push((self.count, over, ScrollHandle::new()));
        cx.notify();
    }

    // ── the tour ───────────────────────────────────────────────────────────────────────────────

    pub fn start_tour(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        self.tour = Some((stops(false), 0));
        self.seen_tour(cx);
        self.go_to_stop(window, cx);
    }

    fn seen_tour(&mut self, cx: &mut Context<Self>) {
        self.model.update(cx, |model, cx| model.change(cx, |config| config.session_menu_tour_done = true));
    }

    fn next_stop(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        let Some((stops, at)) = &mut self.tour else { return };
        *at += 1;
        if *at >= stops.len() {
            self.tour = None;
            self.page = Page::Quick;
            self.nav.release(window, cx);
            cx.notify();
        } else {
            self.go_to_stop(window, cx);
        }
    }

    fn go_to_stop(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        let Some(stop) = self.stop() else { return };
        let (page, row, _) = place_of(stop, self.model.read(cx).session.in_session());
        self.page = page;
        self.nav.set_ring(true);
        self.nav.focus(row, window, cx);
        cx.notify();
    }

    fn stop(&self) -> Option<Stop> {
        self.tour.as_ref().and_then(|(stops, at)| stops.get(*at).copied())
    }

    /// Leaves only the row the tour talks about, with the explanation under it. Pressing it goes on.
    fn explain(&self, sections: Vec<Section<Panel>>, model: &Model) -> Vec<Section<Panel>> {
        let Some((all, at)) = &self.tour else { return sections };
        let Some(stop) = all.get(*at).copied() else { return sections };
        let (_, name, text) = place_of(stop, model.session.in_session());
        let count = progress(all, *at).map(|(at, of)| tf("TourProgress", &[&at, &of])).unwrap_or_default();
        let explained = |mut row: Setting<Panel>| {
            row.kind = Kind::Action(count.clone(), Rc::new(|panel: &mut Panel, window, cx| panel.next_stop(window, cx)));
            row.about = t(text);
            row.note = None;
            row.enabled = true;
            row
        };
        let known = sections.iter().any(|section| section.rows.iter().any(|row| row.name == name));
        let mut sections: Vec<Section<Panel>> = sections
            .into_iter()
            .map(|mut section| {
                section.banner = None;
                section.rows =
                    section.rows.into_iter().map(|row| if row.name == name { explained(row) } else { row.enabled(false) }).collect();
                section
            })
            .collect();
        if !known {
            // This PC has nothing to show there right now. The tour tells about it all the same.
            sections.insert(0, Section::new("").row(explained(Setting::info(name, ""))));
        }
        sections
    }

    // ── what the pages offer ───────────────────────────────────────────────────────────────────

    fn quick(&self, model: &Model) -> Vec<Section<Panel>> {
        let session = &model.session;
        let playing = session.in_session();
        let mut sections = Vec::new();
        let invite = (!model.config.session_menu_tour_done && self.tour.is_none()).then(|| {
            Banner::new(Tone::Neutral, t("TourInvite"), t("TourInviteAbout"))
                .action("TourStart", |panel: &mut Panel, window, cx| panel.start_tour(window, cx))
                .action("NotNow", |panel: &mut Panel, _, cx| panel.seen_tour(cx))
        });
        let mut first = Section::new("").banner(invite);
        if playing || model.game_window != 0 {
            let name = session.game.as_ref().map(|game| texts::game(&game.key, game.name.as_deref()));
            let mut row = Setting::action("ReturnToGame", "", |panel: &mut Panel, _, cx| panel.close(true, cx)).icon(Icon::RETURN);
            if playing && session.launcher.is_none() {
                // Nothing was opened yet: under the panel is the app itself.
                row.title = tf("ReturnTo", &[&"Console Mode"]);
            }
            first = first.row(match name {
                Some(name) => row.text(name),
                None => row,
            });
        }
        if !playing {
            first = first.about(t("PanelOutsideNote"));
        }
        sections.push(first);
        let mut sound = Section::new("Sound").rows(volume(model).unwrap_or_default());
        let output = model.sound.as_ref().and_then(|sound| sound.default_output());
        sound = sound.row(
            Setting::choice("SoundOutputNow", output.map_or_else(|| t("NoSound"), |output| output.name.clone().into()), lists::outputs_now)
                .icon(Icon::SPEAKER),
        );
        sections.push(sound);
        sections.push(picture(model));
        sections.push(self.frames(model));
        let pointer = if playing {
            Setting::switch_with("PadMouse", model.pad_mouse, |model, on, cx| {
                model.pad_mouse = on;
                model.pass_on(cx);
            })
            .about()
            .icon(Icon::MOUSE)
        } else {
            Setting::info("PadMouse", t("OnlyInSession")).icon(Icon::MOUSE)
        };
        sections.push(
            Section::new("RouteController").row(pointer).row(
                Setting::switch_with("HidePointer", model.pointer_hidden, |model, on, cx| {
                    model.hide_pointer(on);
                    cx.notify();
                })
                .about(),
            ),
        );
        if let Some(game) = session.game.as_ref().filter(|_| playing) {
            let name = texts::game(&game.key, game.name.as_deref());
            let label = if game.has_profile { t("ProfileHas") } else { "".into() };
            sections.push(
                Section::new("GameProfile").row(
                    Setting::does("SaveProfile", label, |model, cx| save_profile(model, cx))
                        .text(tf("SaveProfileAbout", &[&name]))
                        .icon(Icon::TUNE),
                ),
            );
        }
        sections.push(
            Section::new("").row(match session.phase {
                Phase::Desktop => Setting::action("EnterConsoleMode", "", |panel: &mut Panel, _, cx| {
                    panel.close(false, cx);
                    panel.model.update(cx, |model, cx| model.enter(None, cx));
                })
                .text(model.launcher_title())
                .icon(Icon::SOFA),
                Phase::Recovery => Setting::action("RestoreDesktop", "", |panel: &mut Panel, _, cx| {
                    panel.close(false, cx);
                    panel.model.update(cx, |model, cx| model.recover(cx));
                })
                .icon(Icon::RESTORE),
                _ => Setting::action("BackToDesktop", "", |panel: &mut Panel, _, cx| {
                    panel.close(false, cx);
                    panel.model.update(cx, |model, cx| model.leave(cx));
                })
                .about()
                .icon(Icon::DESK),
            }),
        );
        sections
    }

    fn frames(&self, model: &Model) -> Section<Panel> {
        let playing = model.session.in_session();
        let can = playing && model.limiter.as_ref().is_some_and(|limiter| limiter.can_limit);
        let limit = Setting::choice(
            "FrameLimit",
            if playing { lists::limit(model.session.fps_limit as i32) } else { t("OnlyInSession") },
            |model| {
                lists::limits(Some(model.session.fps_limit as i32), None, |model, fps, _| {
                    model.engine.send(Command::Limit(fps.unwrap_or(0).max(0) as u32))
                })
            },
        )
        .icon(Icon::SPEED)
        .enabled(can);
        let limit = if model.knows(Read::Tools) && model.limiter.is_none() { limit.text(t("RtssMissing")) } else { limit };
        let counter = Setting::choice("FrameCounter", lists::counter(model.counter_now()), |model| {
            lists::counters(model.counter_now(), |model, style, cx| {
                model.counter = Some(style);
                model.engine.send(Command::Counter(style.to_owned(), model.config.fps_overlay_layout.clone()));
                cx.notify();
            })
        })
        .enabled(playing && model.limiter.is_some());
        Section::new("Frames").row(limit).row(counter)
    }

    fn tools(&self, model: &Model) -> Vec<Section<Panel>> {
        let helper = |app: Helper, key: &'static str, icon: Icon| {
            let act = move |panel: &mut Panel, _: &mut Window, cx: &mut Context<Panel>| {
                if panel.model.update(cx, |model, cx| model.press_helper(app, cx)) {
                    panel.close(false, cx);
                }
            };
            let row = match model.helper(app).status() {
                Status::Installing => Setting::busy(key, t("Installing")),
                Status::Downloading(percent) => Setting::busy(key, tf("Downloading", &[&percent])),
                Status::JustInstalled | Status::Ready => Setting::action(key, "", act),
                Status::Failed => Setting::action(key, t("OpenPage"), act).note(Tone::Bad, t("HelperFailed")),
                Status::Missing => Setting::action(key, t("HelperInstall"), act),
            };
            row.about().named(key, app.name()).icon(icon)
        };
        let mut windows = Section::new("PanelMore").row(
            Setting::action("TaskView", "", |panel: &mut Panel, _, cx| {
                panel.close(false, cx);
                if let Some(controllers) = &panel.model.read(cx).controllers {
                    controllers.open_task_view();
                }
            })
            .about()
            .icon(Icon::LAYERS),
        );
        windows = windows
            .row(
                Setting::action("OpenMainWindow", "", |panel: &mut Panel, _, cx| {
                    panel.close(false, cx);
                    panel.model.update(cx, |model, cx| model.show_window(cx));
                })
                .about()
                .icon(Icon::SETTINGS),
            )
            .row(Setting::action("PanelTour", "", |panel: &mut Panel, window, cx| panel.start_tour(window, cx)).icon(Icon::HELP));
        vec![
            Section::new("PanelApps").row(helper(Helper::ControlFs, "ControlFs", Icon::FOLDER)).row(helper(
                Helper::JoyChromium,
                "JoyChromium",
                Icon::WEB,
            )),
            windows,
        ]
    }

    // ── drawing ────────────────────────────────────────────────────────────────────────────────

    fn windows_page(&self, draw: &Draw<Self>) -> AnyElement {
        if self.tour.is_some() {
            return draw.sections(self.explain(Vec::new(), draw.model), None);
        }
        let windows = &draw.model.extras.windows;
        if windows.is_empty() {
            return draw.ui.empty(Icon::WINDOWS, t("NoWindows"), t("NoWindowsAbout"), None).into_any_element();
        }
        let hidden = !self.over.is_empty();
        if let Some(thumbnails) = self.thumbnails.borrow_mut().as_mut() {
            let shown: Vec<isize> = if hidden { Vec::new() } else { windows.iter().map(|window| window.identity.handle).collect() };
            thumbnails.keep(&shown);
        }
        let rows = windows
            .iter()
            .enumerate()
            .map(|(index, window)| {
                let target = window.clone();
                let act = draw.act(move |panel, _, cx| {
                    let (pc, target) = (panel.model.read(cx).pc.clone(), target.clone());
                    panel.close(false, cx);
                    drop(crate::model::work("switch window", move || pc.switch_to(&target)));
                });
                let program = window.identity.process.clone();
                let row = Row::new(format!("window {}", window.identity.handle), window.title.clone(), Control::Action("".into()))
                    .text(program)
                    .act(act)
                    .first(index == 0)
                    .picture(Some(self.picture(window.identity.handle, hidden, draw)));
                draw.ui.row(row, draw.window, draw.cx)
            })
            .collect::<Vec<_>>();
        div().flex().flex_col().gap_1().children(rows).into_any_element()
    }

    /// Room for Windows' live picture of a window. It is placed once the row has its place, and only while
    /// the whole row is in view, because the picture lies above everything drawn here.
    fn picture(&self, handle: isize, hidden: bool, draw: &Draw<Self>) -> AnyElement {
        let (thumbnails, scroll) = (self.thumbnails.clone(), self.scrolls[Page::Windows as usize].clone());
        div()
            .flex_none()
            .w(rems(7.5))
            .h(rems(4.25))
            .rounded(radius::control())
            .bg(draw.ui.theme.background)
            .flex()
            .items_center()
            .justify_center()
            .child(Icon::WINDOWS.sized(1.75).text_color(draw.ui.theme.muted))
            .child(
                canvas(
                    |_, _, _| (),
                    move |bounds, (), window, _| {
                        let mut thumbnails = thumbnails.borrow_mut();
                        let Some(thumbnails) = thumbnails.as_mut().filter(|_| !hidden) else { return };
                        let view = scroll.bounds();
                        if bounds.top() < view.top() || bounds.bottom() > view.bottom() {
                            // Out of view for now: an empty area hides it without letting go of it.
                            thumbnails.place(handle, Rect { x: 0, y: 0, width: 0, height: 0 });
                            return;
                        }
                        let scale = window.scale_factor();
                        let px = |length: gpui::Pixels| f32::from(length) * scale;
                        thumbnails.place(
                            handle,
                            Rect {
                                x: px(bounds.left()) as i32,
                                y: px(bounds.top()) as i32,
                                width: px(bounds.size.width) as u32,
                                height: px(bounds.size.height) as u32,
                            },
                        );
                    },
                )
                .absolute()
                .size_full(),
            )
            .into_any_element()
    }

    fn head(&self, draw: &Draw<Self>) -> AnyElement {
        let (ui, model) = (&draw.ui, draw.model);
        let theme = &ui.theme;
        let title = match (&model.session.game, &model.session.launcher) {
            (Some(game), _) => texts::game(&game.key, game.name.as_deref()),
            (None, Some(launcher)) => texts::launcher(launcher, &model.config),
            (None, None) => texts::phase(model.session.phase),
        };
        let battery = controller_battery::lowest(&model.batteries).map(|battery| {
            let low = battery.percent <= 15 && !battery.charging;
            div()
                .flex()
                .items_center()
                .gap_1()
                .text_color(if low { theme.warning } else { theme.muted })
                .child(Icon::PAD.sized(1.125))
                .child(div().body().child(format!("{}%", battery.percent)))
                .id("battery")
                .role(gpui::Role::Label)
                .aria_label(tf("BatteryLabel", &[&battery.name, &battery.percent]))
        });
        let tabs = ui.zone("tabs", || {
            PAGES.map(|(page, name)| {
                let act = draw.act(move |panel, window, cx| panel.open(page, window, cx));
                ui.tab(Spot::new(format!("tab {name}"), t(name)).act(act), self.page == page, draw.cx).into_any_element()
            })
        });
        ui.nav.prefer("tabs", format!("tab {}", PAGES[self.page as usize].1));
        let glyph = |press| ui.device.is_pad().then(|| ui.glyph(press)).flatten();
        div()
            .flex_none()
            .flex()
            .flex_col()
            .child(
                div()
                    .px_6()
                    .pt_5()
                    .pb_2()
                    .flex()
                    .items_center()
                    .gap_4()
                    .child(div().flex_1().min_w_0().child(ui.title("panel title", 1, title).truncate()))
                    .children(battery)
                    .child(div().flex_none().body().text_color(theme.muted).child(system::clock())),
            )
            .child(
                div()
                    .px_4()
                    .pb_2()
                    .flex()
                    .items_center()
                    .gap_1()
                    .children(glyph(Press::Previous))
                    .child(div().flex().items_center().children(tabs))
                    .children(glyph(Press::Next)),
            )
            .into_any_element()
    }

    fn hints(&self, draw: &Draw<Self>) -> Option<AnyElement> {
        let list = if self.tour.is_some() {
            vec![(Press::Confirm, t("Next")), (Press::Back, t("TourEnd"))]
        } else if !self.over.is_empty() {
            vec![(Press::Confirm, t("HintSelect")), (Press::Back, t("Back"))]
        } else if self.page == Page::Windows && !draw.model.extras.windows.is_empty() {
            vec![(Press::Confirm, t("SwitchTo")), (Press::Option, t("CloseWindow")), (Press::Back, t("Close"))]
        } else {
            vec![(Press::Confirm, t("HintSelect")), (Press::Back, t("Close"))]
        };
        let hints: Vec<_> = list.into_iter().filter_map(|(press, label)| draw.ui.hint(press, label)).collect();
        (!hints.is_empty())
            .then(|| div().flex_none().h(rems(HINTS)).px_6().flex().items_center().gap_6().children(hints).into_any_element())
    }

    fn over(&self, at: usize, draw: &Draw<Self>) -> Option<AnyElement> {
        let (id, over, scroll) = self.over.get(at)?;
        let ui = &draw.ui;
        Some(ui.over(|| {
            let content = match over {
                Over::Choices(make) => {
                    let choices = make(draw.model);
                    let (title, about) = (choices.title.clone(), choices.about.clone());
                    div()
                        .size_full()
                        .bg(ui.theme.elevated)
                        .px_5()
                        .pt_5()
                        .flex()
                        .flex_col()
                        .when(ui.device != Device::Mouse, |list| list.pb(rems(HINTS)))
                        .child(
                            div()
                                .flex_none()
                                .px_4()
                                .pb_4()
                                .flex()
                                .flex_col()
                                .gap_1()
                                .child(ui.title("list title", 1, title))
                                .children((!about.is_empty()).then(|| ui.text("list about", about))),
                        )
                        .child(ui.scroll("list", scroll, ui.theme.elevated, || {
                            div().px_1().pt_1().pb(rems(3.5)).child(draw.choices(choices)).into_any_element()
                        }))
                        .into_any_element()
                }
                Over::CloseWindow(window) => {
                    let target = window.clone();
                    let close = draw.act(move |panel, _, cx| {
                        panel.over.pop();
                        panel.model.update(cx, |model, cx| model.close_window(&target, cx));
                        cx.notify();
                    });
                    let stay = draw.act(|panel, window, cx| panel.back(window, cx));
                    ui.dialog(
                        *id,
                        question(
                            draw,
                            tf("CloseWindowAsk", &[&window.title]),
                            t("CloseWindowAbout"),
                            vec![
                                draw.button(Button::new("cancel", t("Cancel"), stay).first()),
                                draw.button(Button::new("close window", t("CloseWindow"), close).look(Look::Danger)),
                            ],
                        ),
                    )
                }
            };
            div().id(("over", *id)).occlude().absolute().inset_0().child(content).children(self.over(at + 1, draw)).into_any_element()
        }))
    }
}

/// Where the tour finds what it talks about: the page, the row, and the text in the catalog.
fn place_of(stop: Stop, playing: bool) -> (Page, &'static str, &'static str) {
    match stop {
        Stop::Invite | Stop::BackToGame => (Page::Quick, "ReturnToGame", "TourReturn"),
        Stop::Windows => (Page::Windows, "PanelWindows", "TourWindows"),
        Stop::Display => (Page::Quick, "Resolution", if playing { "TourPicture" } else { "TourPictureOutside" }),
        Stop::Volume => (Page::Quick, "Volume", "TourVolume"),
        Stop::Fps => (Page::Quick, "FrameLimit", "TourFrames"),
        Stop::TaskView => (Page::Tools, "TaskView", "TaskViewAbout"),
        Stop::Apps => (Page::Tools, "ControlFs", "TourApps"),
        Stop::Exit if playing => (Page::Quick, "BackToDesktop", "TourLeave"),
        Stop::Exit => (Page::Quick, "EnterConsoleMode", "TourEnter"),
    }
}

/// The picture right now. A change is tried first, and stays only when someone says they see it.
fn picture(model: &Model) -> Section<Panel> {
    let id = model.session.screen.as_ref().map(|screen| screen.id.clone());
    let display = match &id {
        Some(id) => model.display(id),
        None => model
            .game_screen()
            .filter(|display| display.screen.is_running())
            .or_else(|| model.displays.iter().find(|display| display.screen.primary)),
    };
    let section = Section::new("PictureNow");
    let Some(display) = display.filter(|_| !model.session.screen_lost) else {
        return section.about(t("ScreenNotConnected"));
    };
    let (id, hdr) = (display.screen.stable_id(), display.hdr);
    let current = |model: &Model, id: &str| model.display(id).and_then(|display| display.screen.mode());
    let now = display.screen.mode();
    let try_mode = {
        let id = id.clone();
        move |model: &mut Model, mode: Option<Mode>, _: &mut Context<Model>| {
            model.engine.send(Command::Try { screen: id.clone(), mode, hdr: None });
        }
    };
    let (sizes, rates) = ((display.screen.clone(), id.clone(), try_mode.clone()), (display.screen.clone(), id.clone(), try_mode));
    section
        .row(
            Setting::choice("Resolution", now.map(|now| format!("{} × {}", now.width, now.height)).unwrap_or_default(), move |model| {
                lists::resolutions(&modes_of(model, &sizes.0), current(model, &sizes.1), None, sizes.2.clone())
            })
            .icon(Icon::DISPLAY),
        )
        .row(Setting::choice(
            "RefreshRate",
            now.map(|now| format!("{} Hz", now.rate_text(crate::i18n::language().decimal))).unwrap_or_default(),
            move |model| lists::rates(&modes_of(model, &rates.0), current(model, &rates.1), None, rates.2.clone()),
        ))
        .row(match hdr {
            Some(on) => Setting::switch_with("Hdr", on, move |model, on, _| {
                model.engine.send(Command::Try { screen: id.clone(), mode: None, hdr: Some(on) })
            }),
            None => Setting::info("Hdr", "").text(t("HdrMissing")),
        })
}

/// Keeps the picture, the limit and the sound of this moment for the game that runs.
fn save_profile(model: &mut Model, cx: &mut Context<Model>) {
    let Some(mut profile) = model.profile_of_running_game() else {
        return model.say(Tone::Caution, t("NoGameNow"), cx);
    };
    let display = model.session.screen.as_ref().and_then(|screen| model.display(&screen.id));
    if let Some(display) = display {
        (profile.mode, profile.hdr) = (display.screen.mode(), display.hdr);
    }
    profile.fps_limit = Some(model.session.fps_limit as i32);
    if let Some(output) = model.sound.as_ref().and_then(|sound| sound.default_output()) {
        (profile.audio_device_id, profile.audio_device_name) = (Some(output.id.clone()), Some(output.name.clone()));
    }
    let name = profile.name.clone();
    model.save_profile(profile, cx);
    model.say(Tone::Good, tf("ProfileSaved", &[&name]), cx);
}

impl Host for Panel {
    fn model(&self) -> &Entity<Model> {
        &self.model
    }

    fn nav(&self) -> &Nav {
        &self.nav
    }

    fn place(&self, _: &App) -> String {
        let mut place = PAGES[self.page as usize].1.to_owned();
        for (id, ..) in &self.over {
            place.push_str(&format!("/{id}"));
        }
        place
    }

    fn back(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if self.tour.take().is_some() {
            self.nav.release(window, cx);
            cx.notify();
        } else if self.over.pop().is_some() {
            cx.notify();
        } else {
            self.close(true, cx);
        }
    }

    fn choose(&mut self, choices: MakeChoices<Self>, _: &mut Window, cx: &mut Context<Self>) {
        self.put_over(Over::Choices(choices), cx);
    }

    /// X on a window asks whether to close it.
    fn option(&mut self, window: &mut Window, cx: &mut Context<Self>) {
        if self.page != Page::Windows || !self.over.is_empty() || self.tour.is_some() {
            return;
        }
        let focus = self.nav.current(window).unwrap_or_default();
        let Some(handle) = focus.strip_prefix("window ").and_then(|handle| handle.parse::<isize>().ok()) else { return };
        let target = self.model.read(cx).extras.windows.iter().find(|window| window.identity.handle == handle).cloned();
        if let Some(target) = target {
            self.put_over(Over::CloseWindow(target), cx);
        }
    }

    fn menu(&mut self, _: &mut Window, cx: &mut Context<Self>) {
        self.close(true, cx);
    }

    fn tab(&mut self, by: i32, window: &mut Window, cx: &mut Context<Self>) {
        if self.over.is_empty() && self.tour.is_none() {
            let next = (self.page as i32 + by).clamp(0, 2) as usize;
            self.open(PAGES[next].0, window, cx);
        }
    }

    /// The panel covers only a part of the screen, but its letters are as large as on all of it.
    fn measured_from(&self, window: &Window) -> (f32, f32) {
        let scale = window.scale_factor();
        (self.screen.width as f32 / scale, self.screen.height as f32 / scale)
    }
}

impl Render for Panel {
    fn render(&mut self, window: &mut Window, cx: &mut Context<Self>) -> impl IntoElement {
        draw(self, window, cx, |panel, draw| {
            let theme = &draw.ui.theme;
            if panel.page != Page::Windows
                && let Some(thumbnails) = panel.thumbnails.borrow_mut().as_mut()
            {
                thumbnails.keep(&[]);
            }
            let content = || {
                let content = match panel.page {
                    Page::Quick => draw.sections(panel.explain(panel.quick(draw.model), draw.model), None),
                    Page::Windows => panel.windows_page(draw),
                    Page::Tools => draw.sections(panel.explain(panel.tools(draw.model), draw.model), None),
                };
                div().px_1().pt_2().child(content).into_any_element()
            };
            let scroll = draw.ui.scroll(PAGES[panel.page as usize].1, &panel.scrolls[panel.page as usize], theme.secondary, content);
            let toasts = &draw.model.toasts;
            let page = div()
                .bg(theme.secondary)
                .when(theme.contrast, |page| page.border_l_1().border_color(theme.line))
                .flex()
                .flex_col()
                .child(panel.head(draw))
                .child(div().flex_1().min_h_0().px_4().flex().flex_col().child(scroll))
                .children(panel.over(0, draw))
                .children(panel.hints(draw))
                .children((!toasts.is_empty()).then(|| {
                    div()
                        .absolute()
                        .bottom(rems(3.5))
                        .left_0()
                        .right_0()
                        .px_4()
                        .flex()
                        .flex_col()
                        .items_center()
                        .gap_2()
                        .children(toasts.iter().map(|toast| draw.ui.toast(toast.id, toast.tone, toast.text.clone())))
                }));
            draw.frame(page).into_any_element()
        })
    }
}

impl Model {
    /// The counter in effect: chosen in the panel for this session, else the one in the settings.
    pub fn counter_now(&self) -> &str {
        self.counter.unwrap_or_else(|| rtss_overlay::normalize(&self.config.fps_overlay))
    }
}
