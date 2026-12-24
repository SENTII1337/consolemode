//! The route from the desk to the sofa: a line with everything console mode takes with it. The bright
//! part shows where the PC is now, and moves while it is on its way. Each station can be changed
//! right there.

use cm_core::{
    controller_battery,
    session::{Phase, Step, View},
};
use cm_ui::{
    Icon, Type,
    focus::Act,
    kit::{Spot, Tone},
    motion,
    theme::radius,
};
use gpui::{
    AnimationExt, AnyElement, Bounds, InteractiveElement, IntoElement, ParentElement, SharedString, SpringAnimation,
    StatefulInteractiveElement, Styled, canvas, div, fill, point, prelude::FluentBuilder, px, rems, size,
};

use crate::{
    i18n::{t, tf},
    model::{Look, Model},
    texts,
    ui::{Draw, lists, root::Root},
};

/// A stop on the route and what it says.
struct Station {
    icon: Icon,
    label: SharedString,
    value: SharedString,
    detail: SharedString,
    tone: Tone,
}

/// The five stops, by their place on the line.
const DESK: usize = 0;
const SCREEN: usize = 1;
const SOUND: usize = 2;
const CONTROLLER: usize = 3;
const SOFA: usize = 4;

/// How far the PC is along the route, and the stop being worked on.
fn progress(view: &View) -> (f32, Option<usize>) {
    let Some(step) = view.step.filter(|_| view.phase.is_changing()) else {
        return (if view.phase == Phase::Console { 4. } else { 0. }, view.opening.then_some(SOFA));
    };
    let (reached, at) = match step {
        Step::Checking | Step::SavingDesktop => (0., DESK),
        Step::TurningOnTv => (0.3, SCREEN),
        Step::Screens => (0.6, SCREEN),
        Step::Picture => (0.85, SCREEN),
        Step::Sound => (1.5, SOUND),
        Step::Extras => (2.5, CONTROLLER),
        Step::OpeningLauncher | Step::ClosingLauncher => (3.5, SOFA),
        Step::RestoringScreens => (2.5, SCREEN),
        Step::RestoringSound => (1.5, SOUND),
        Step::RestoringRest => (0.5, DESK),
    };
    (reached, Some(at))
}

fn screen(model: &Model) -> Station {
    let label = t("RouteScreen");
    let config = &model.config;
    let station = |icon, value: SharedString, detail, tone| Station { icon, label: label.clone(), value, detail, tone };
    if model.session.in_session()
        && let Some(screen) = &model.session.screen
    {
        let detail = if model.session.screen_lost {
            t("ScreenNotConnected")
        } else {
            screen.mode.map(|mode| texts::mode(&mode)).unwrap_or_default()
        };
        let (icon, tone) = if model.session.screen_lost { (Icon::TV_OFF, Tone::Caution) } else { (Icon::TV, Tone::Neutral) };
        return station(icon, screen.title.clone().into(), detail, tone);
    }
    if config.focus_monitor.is_empty() {
        return station(Icon::TV, t("ChooseScreen"), "".into(), Tone::Caution);
    }
    match model.game_screen() {
        Some(display) => {
            let mode = config.mode_for(&display.screen.stable_id()).or_else(|| display.screen.mode());
            let detail = mode.map(|mode| texts::mode(&mode)).unwrap_or_else(|| t("ScreenOff"));
            station(Icon::TV, model.screen_name(&display.screen).into(), detail, Tone::Neutral)
        }
        None => {
            let name = model
                .all_displays()
                .iter()
                .find(|display| display.screen.matches(&config.focus_monitor))
                .map(|display| display.screen.title());
            let name = name.map_or_else(|| t("GameScreenName"), SharedString::from);
            // A TV that this app turns on itself is only asleep.
            if !model.knows(Look::Displays) || config.tv.is_enabled() {
                station(Icon::TV, name, if config.tv.is_enabled() { t("ScreenAsleep") } else { "".into() }, Tone::Neutral)
            } else {
                station(Icon::TV_OFF, name, t("ScreenNotConnected"), Tone::Caution)
            }
        }
    }
}

fn sound(model: &Model) -> Station {
    let volume = model.volume.as_ref();
    let detail = if model.session.waiting_for_sound {
        t("SoundWaiting")
    } else if model.session.in_session() {
        match volume {
            Some(volume) if volume.muted => t("Muted"),
            Some(volume) => volume.percent.map(|percent| tf("VolumeAt", &[&percent])).unwrap_or_default(),
            None => "".into(),
        }
    } else if !model.config.audio_auto_switch && model.config.audio_device_id.is_empty() {
        model.sound.as_ref().and_then(|sound| sound.default_output()).map(|output| output.name.clone().into()).unwrap_or_default()
    } else {
        "".into()
    };
    let icon = if model.session.in_session() && volume.is_some_and(|volume| volume.muted) { Icon::MUTED } else { Icon::SOUND };
    Station { icon, label: t("RouteSound"), value: model.output_title(), detail, tone: Tone::Neutral }
}

fn controller(model: &Model) -> Station {
    let label = t("RouteController");
    let Some(pad) = model.pads.first() else {
        return Station { icon: Icon::PAD, label, value: t("NoController"), detail: t("NoControllerHow"), tone: Tone::Neutral };
    };
    let more = model.pads.len() - 1;
    let value = if more > 0 { tf("AndMore", &[&pad.name, &more]) } else { pad.name.clone().into() };
    let battery = controller_battery::lowest(&model.batteries);
    let (detail, tone) = match battery {
        Some(battery) if battery.percent <= 15 && !battery.charging => (tf("BatteryAt", &[&battery.percent]), Tone::Caution),
        Some(battery) if battery.charging => (tf("BatteryCharging", &[&battery.percent]), Tone::Neutral),
        Some(battery) => (tf("BatteryAt", &[&battery.percent]), Tone::Neutral),
        None => (t("Connected"), Tone::Neutral),
    };
    Station { icon: Icon::PAD, label, value, detail, tone }
}

impl Root {
    pub(super) fn route(&self, draw: &Draw<Self>) -> AnyElement {
        let (ui, model) = (&draw.ui, draw.model);
        let view = &model.session;
        let (reached, working) = progress(view);
        let changing = view.phase.is_changing();
        let place = |phases: &[Phase]| phases.contains(&view.phase);
        let desk = Station {
            icon: Icon::DESK,
            label: "".into(),
            value: t("RouteDesk"),
            detail: if place(&[Phase::Desktop, Phase::Recovery]) { t("YouAreHere") } else { "".into() },
            tone: Tone::Neutral,
        };
        let sofa = Station {
            icon: Icon::SOFA,
            label: "".into(),
            value: t("RouteSofa"),
            detail: if place(&[Phase::Console]) { t("YouAreHere") } else { "".into() },
            tone: Tone::Neutral,
        };
        let in_session = view.in_session();
        let choose_screen =
            draw.act(
                move |root, window, cx| {
                    if in_session { root.open_category("Screens", cx) } else { root.choose_from(lists::screens, window, cx) }
                },
            );
        let choose_sound = draw.act(move |root, window, cx| {
            root.choose_from(if in_session { lists::outputs_now } else { lists::outputs }, window, cx);
        });
        let controllers = draw.act(|root, _, cx| root.open_category("Controllers", cx));
        let idle = !changing;
        // In the order of their places: `DESK` to `SOFA`.
        let stops: [(Station, Option<(&str, Act)>); 5] = [
            (desk, None),
            (screen(model), Some(("station screen", choose_screen))),
            (sound(model), Some(("station sound", choose_sound))),
            (controller(model), Some(("station controller", controllers))),
            (sofa, None),
        ];
        let theme = ui.theme;
        // The line runs behind the stops, from the middle of the first to the middle of the last.
        let line = div().absolute().top_0().left_0().w_full().h(rems(4.)).with_spring(
            "route line",
            SpringAnimation::new(motion::SPRING).to(reached),
            move |line, reached| {
                line.child(
                    canvas(
                        |_, _, _| (),
                        move |bounds, (), window, _| {
                            let rem = window.rem_size();
                            let (start, y) = (bounds.left() + rem * 2., bounds.top() + rem * 2.);
                            let step = bounds.size.width / 5.;
                            let mut bar = |from: gpui::Pixels, to: gpui::Pixels, thick: f32, color| {
                                let thick = (rem * thick).max(px(1.5));
                                let area = Bounds::new(point(from, y - thick / 2.), size(to - from, thick));
                                window.paint_quad(fill(area, color).corner_radii(thick / 2.));
                            };
                            bar(start, start + step * 4., 0.125, theme.text.opacity(if theme.contrast { 0.9 } else { 0.28 }));
                            if reached > 0.01 {
                                bar(start, start + step * reached.clamp(0., 4.), 0.1875, theme.accent);
                            }
                        },
                    )
                    .size_full(),
                )
            },
        );
        let stops = stops.into_iter().enumerate().map(|(at, (station, press))| {
            let Station { icon, label, value, detail, tone } = station;
            let here = !changing && ((at == DESK && place(&[Phase::Desktop, Phase::Recovery])) || (at == SOFA && place(&[Phase::Console])));
            let passed = reached >= at as f32 && reached > 0.;
            let busy = working == Some(at) && (changing || view.opening);
            let (fill, ink) = if here { (theme.accent, theme.on_accent) } else { (theme.elevated, theme.text) };
            let edge = match tone {
                Tone::Caution | Tone::Bad => tone.color(&theme),
                _ if passed => theme.accent,
                _ => theme.text.opacity(if theme.contrast { 0.9 } else { 0.28 }),
            };
            let circle = div()
                .relative()
                .flex_none()
                .size(rems(3.))
                .rounded_full()
                .bg(fill)
                .border(px(1.5))
                .border_color(edge)
                .flex()
                .items_center()
                .justify_center()
                .child(icon.sized(1.625).text_color(if matches!(tone, Tone::Caution | Tone::Bad) { tone.color(&theme) } else { ink }))
                .when(busy, |circle| {
                    circle.child(div().absolute().top(rems(-0.4375)).left(rems(-0.4375)).child(ui.spinner(
                        ("working", at),
                        3.75,
                        theme.accent,
                    )))
                });
            let words = div()
                .w_full()
                .min_w_0()
                .pr_4()
                .flex()
                .flex_col()
                .children((!label.is_empty()).then(|| div().caption().text_color(theme.muted).child(label.clone())))
                .child(div().strong().truncate().text_color(theme.text).child(value.clone()))
                .children((!detail.is_empty()).then(|| {
                    div()
                        .caption()
                        .truncate()
                        .text_color(if tone == Tone::Caution { tone.color(&theme) } else { theme.muted })
                        .child(detail.clone())
                }));
            let stop = div().flex_1().min_w_0().p(rems(0.5)).flex().flex_col().gap(rems(0.625)).child(circle).child(words);
            match press {
                Some((name, act)) => {
                    let spoken: SharedString = format!("{label}: {value}").into();
                    let mut spot = Spot::new(name, spoken).about(detail).radius(0.75);
                    if idle {
                        spot = spot.act(act);
                    }
                    let hover = theme.text.opacity(0.06);
                    ui.control(spot, stop.rounded(radius::tile()), draw.cx)
                        .when(idle, |stop| ui.under_mouse(stop, |style| style.bg(hover)))
                        .into_any_element()
                }
                None => {
                    let spoken: SharedString = if detail.is_empty() { value } else { format!("{value}: {detail}").into() };
                    stop.id(("stop", at)).role(gpui::Role::Label).aria_label(spoken).into_any_element()
                }
            }
        });
        ui.zone("route", || div().relative().w_full().max_w(rems(92.)).flex().child(line).children(stops).into_any_element())
    }
}
