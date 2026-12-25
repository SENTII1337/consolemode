//! The first start: which screen, which sound, what to open. Everything in it is an ordinary setting, so
//! leaving at any moment loses nothing.

use cm_ui::{
    Icon, Type,
    kit::{Button, Look},
    motion,
};
use gpui::{AnimationExt, AnyElement, Context, Div, IntoElement, ParentElement, Styled, Window, div, rems};

use crate::{
    i18n::{t, tf},
    model::{Look as Read, Model},
    ui::{
        Draw, Host, home, lists,
        root::{Root, margin},
        rows, settings,
    },
};

// Named for this window, so that closures know what they act on.
type Choices = rows::Choices<Root>;
type Section = rows::Section<Root>;
type Setting = rows::Setting<Root>;

#[derive(Default)]
pub struct Setup {
    pub step: usize,
}

const STEPS: [&str; 4] = ["SetupScreen", "SetupSound", "SetupLauncher", "SetupDone"];

impl Root {
    pub(super) fn setup_page(&self, draw: &Draw<Self>) -> AnyElement {
        let step = self.setup.as_ref().map_or(0, |setup| setup.step).min(STEPS.len() - 1);
        let (ui, model) = (&draw.ui, draw.model);
        let key = STEPS[step];
        let reading = |what: Read, text: &'static str| {
            (!model.knows(what)).then(|| {
                div()
                    .px_4()
                    .py_4()
                    .flex()
                    .items_center()
                    .gap_3()
                    .text_color(ui.theme.muted)
                    .child(ui.spinner("reading", 1.25, ui.theme.muted))
                    .child(div().body().child(t(text)))
                    .into_any_element()
            })
        };
        // Choosing keeps the step open, so the choice can be seen and changed before going on.
        let list = |choices: Choices| draw.choices(Choices { title: key.into(), ..choices.several() });
        let content = || match step {
            0 => reading(Read::Displays, "LookingForScreens").unwrap_or_else(|| {
                let others =
                    model.displays.iter().filter(|display| display.screen.active).count() > 1 && !model.config.focus_monitor.is_empty();
                let list = list(lists::screens(model));
                div()
                    .flex()
                    .flex_col()
                    .gap_6()
                    .child(list)
                    .children(others.then(|| draw.sections(vec![Section::new("").row(others_off(model))], Some(&"".into()))))
                    .into_any_element()
            }),
            1 => reading(Read::Sound, "LookingForSound").unwrap_or_else(|| list(lists::outputs(model))),
            2 => reading(Read::Launchers, "LookingForLaunchers").unwrap_or_else(|| list(lists::launchers(model))),
            _ => draw.sections(vec![summary(model)], Some(&"".into())),
        };
        let last = step == STEPS.len() - 1;
        let has_screen = !model.config.focus_monitor.is_empty();
        let buttons = ui.zone("buttons", || {
            let mut buttons = Vec::new();
            if last && has_screen {
                let start = draw.act(|root, _, cx| {
                    root.leave_setup(cx);
                    root.model().clone().update(cx, |model, cx| model.enter(None, cx));
                });
                buttons.push(
                    draw.button(Button::new("start", t("EnterConsoleMode"), start).look(Look::Primary).large().icon(Icon::SOFA).first()),
                );
            }
            if last {
                let home = Button::new("home", t("SetupFinish"), draw.act(|root, _, cx| root.leave_setup(cx))).large();
                buttons.push(draw.button(if has_screen { home } else { home.look(Look::Primary).first() }));
            } else {
                let next = Button::new("next", t("Next"), draw.act(|root, window, cx| root.setup_step(1, window, cx)));
                buttons.push(draw.button(next.look(Look::Primary).large()));
            }
            if step > 0 {
                buttons.push(
                    draw.button(Button::new("previous", t("Back"), draw.act(|root, window, cx| root.setup_step(-1, window, cx))).large()),
                );
            }
            if !last {
                buttons.push(
                    draw.button(
                        Button::new("later", t("SetupSkip"), draw.act(|root, _, cx| root.leave_setup(cx))).look(Look::Quiet).large(),
                    ),
                );
            }
            buttons
        });
        let count = tf("SetupStep", &[&(step + 1), &STEPS.len()]);
        let page: Div =
            div().flex_1().min_h_0().px(rems(margin(draw.window))).pt(rems(1.)).flex().flex_col().items_center().child(
                div()
                    .w_full()
                    .max_w(rems(48.))
                    .flex_1()
                    .min_h_0()
                    .flex()
                    .flex_col()
                    .child(div().px_4().body().text_color(ui.theme.muted).child(count))
                    .child(div().px_4().child(ui.title("setup", 1, t(key))))
                    .child(div().px_4().pt_1().pb_4().child(ui.text("setup about", t(&format!("{key}About")))))
                    .child(ui.scroll(key, &self.scroll(key), ui.theme.background, || {
                        div().px_1().pt_1().pb_4().child(content()).into_any_element()
                    }))
                    .child(div().flex_none().px_4().py_4().flex().flex_wrap().gap_3().children(buttons)),
            );
        page.with_animation(("setup", step), motion::enter(motion::PAGE), |page, t| page.opacity(t)).into_any_element()
    }

    fn setup_step(&mut self, by: i32, window: &mut Window, cx: &mut Context<Self>) {
        let Some(setup) = &mut self.setup else { return };
        let before = setup.step;
        setup.step = (before as i32 + by).clamp(0, STEPS.len() as i32 - 1) as usize;
        if before == 0 && by > 0 {
            // Going on without a choice of one's own takes the screen that is suggested there.
            self.model().clone().update(cx, |model, cx| {
                let undecided = model.config.focus_monitor.is_empty() && !model.config.focus_monitor_cleared;
                if let Some((display, _)) = model.suggestion().filter(|_| undecided) {
                    model.choose_screen(&display.screen.stable_id(), cx);
                }
            });
        }
        self.nav().release(window, cx);
        cx.notify();
    }
}

fn others_off(model: &Model) -> Setting {
    Setting::switch_with("SetupOthersOff", !model.config.hide_monitors.is_empty(), |model, on, cx| {
        let chosen = model.config.focus_monitor.clone();
        let others = if on {
            model
                .displays
                .iter()
                .filter(|display| display.screen.active && !display.screen.matches(&chosen))
                .map(|display| display.screen.stable_id())
                .collect()
        } else {
            Vec::new()
        };
        model.change(cx, |config| config.hide_monitors = others);
    })
    .about()
    .icon(Icon::MONITOR)
}

fn summary(model: &Model) -> Section {
    let screen = match model.display(&model.config.focus_monitor).filter(|_| !model.config.focus_monitor.is_empty()) {
        Some(display) => model.screen_name(&display.screen).into(),
        None => t("NoScreen"),
    };
    let mut section = Section::new("")
        .row(Setting::info("SetupScreenRow", screen).icon(Icon::TV))
        .row(Setting::info("SetupSoundRow", model.output_title()).icon(Icon::SPEAKER))
        .row(Setting::info("SetupLauncherRow", model.launcher_title()).icon(Icon::PLAY));
    if !model.config.focus_monitor.is_empty() {
        section = section.about(home::plan(model));
    }
    section.row(
        Setting::action("SetupTv", "", |root, _, cx| {
            root.leave_setup(cx);
            root.open_category(settings::TV, cx);
        })
        .about()
        .icon(Icon::POWER),
    )
}
