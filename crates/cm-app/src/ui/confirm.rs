//! "Do you see this screen?" It covers the screen in question, so whoever can read it can also answer.
//! Without an answer everything goes back to how it was.

use std::time::{Duration, Instant};

use cm_core::session::{Asked, Question};
use cm_ui::{
    Icon, Nav, Type,
    kit::{Button, Look},
    pad::Press,
};
use gpui::{
    App, Context, Entity, InteractiveElement, IntoElement, ParentElement, Render, StatefulInteractiveElement, Styled, Subscription, Window,
    div, relative, rems,
};

use crate::{
    i18n::{t, tf},
    model::Model,
    ui::{Draw, Host, draw, rows::MakeChoices},
};

pub struct Confirm {
    model: Entity<Model>,
    nav: Nav,
    question: Question,
    asked: Instant,
    _watch: Subscription,
}

impl Confirm {
    pub fn new(model: Entity<Model>, question: Question, cx: &mut Context<Self>) -> Self {
        let watch = cx.observe(&model, |_, _, cx| cx.notify());
        cx.spawn(async move |this, cx| {
            loop {
                cx.background_executor().timer(Duration::from_millis(500)).await;
                if this.update(cx, |_: &mut Self, cx| cx.notify()).is_err() {
                    break;
                }
            }
        })
        .detach();
        Self { model, nav: Nav::default(), question, asked: Instant::now(), _watch: watch }
    }

    fn answer(&mut self, yes: bool, cx: &mut Context<Self>) {
        self.model.read(cx).engine.answer(self.question.id, yes);
    }

    fn page(&self, draw: &Draw<Self>) -> gpui::Div {
        let ui = &draw.ui;
        let theme = &ui.theme;
        let left = (self.question.seconds as u64).saturating_sub(self.asked.elapsed().as_secs());
        let share = 1. - (self.asked.elapsed().as_secs_f32() / self.question.seconds.max(1) as f32).min(1.);
        let (title, about) = match self.question.asked {
            Asked::Setup => (t("ConfirmSetup"), t("ConfirmSetupAbout")),
            Asked::Picture => (t("ConfirmPicture"), t("ConfirmPictureAbout")),
        };
        let yes = draw.act(|confirm, _, cx| confirm.answer(true, cx));
        let no = draw.act(|confirm, _, cx| confirm.answer(false, cx));
        let hints: Vec<_> = [(Press::Confirm, t("HintSelect")), (Press::Back, t("ConfirmNo"))]
            .into_iter()
            .filter_map(|(press, label)| ui.hint(press, label))
            .collect();
        div()
            .bg(theme.background)
            .flex()
            .flex_col()
            .items_center()
            .justify_center()
            .child(
                div()
                    .w(rems(46.))
                    .max_w(relative(0.9))
                    .flex()
                    .flex_col()
                    .gap_4()
                    .child(Icon::TV.sized(3.).text_color(theme.accent))
                    .child(ui.title("confirm", 1, title).hero())
                    .child(ui.text("confirm about", about).text_size(rems(1.125)).line_height(rems(1.625)))
                    .child(
                        div()
                            .mt_4()
                            .flex()
                            .gap_3()
                            .child(
                                draw.button(Button::new("yes", t("ConfirmYes"), yes).look(Look::Primary).large().icon(Icon::CHECK).first()),
                            )
                            .child(draw.button(Button::new("no", t("ConfirmNo"), no).large().icon(Icon::UNDO))),
                    )
                    .child(
                        div()
                            .mt_4()
                            .w_full()
                            .h(rems(0.25))
                            .rounded_full()
                            .bg(theme.line)
                            .child(div().h_full().rounded_full().bg(theme.accent).w(relative(share))),
                    )
                    .child(
                        div()
                            .body()
                            .text_color(theme.muted)
                            .child(tf("ConfirmLeft", &[&left]))
                            .id("left")
                            .role(gpui::Role::Timer)
                            .aria_label(tf("ConfirmLeft", &[&left])),
                    ),
            )
            .child(div().absolute().bottom_0().left_0().h(rems(3.)).px(rems(3.)).flex().items_center().gap_6().children(hints))
    }
}

impl Host for Confirm {
    fn model(&self) -> &Entity<Model> {
        &self.model
    }

    fn nav(&self) -> &Nav {
        &self.nav
    }

    fn place(&self, _: &App) -> String {
        "confirm".into()
    }

    fn back(&mut self, _: &mut Window, cx: &mut Context<Self>) {
        self.answer(false, cx);
    }

    fn choose(&mut self, _: MakeChoices<Self>, _: &mut Window, _: &mut Context<Self>) {}
}

impl Render for Confirm {
    fn render(&mut self, window: &mut Window, cx: &mut Context<Self>) -> impl IntoElement {
        draw(self, window, cx, |confirm, draw| draw.frame(confirm.page(draw)).into_any_element())
    }
}
