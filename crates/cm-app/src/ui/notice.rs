//! Short news over a game, while none of our other windows is there to show it. It takes neither the
//! focus nor a click, and goes away by itself.

use cm_core::display::Rect;
use cm_ui::Nav;
use gpui::{
    App, Context, Entity, IntoElement, ParentElement, Render, Styled, Subscription, Window, div,
};

use crate::{
    model::Model,
    ui::{Host, draw, rows::MakeChoices},
};

pub struct Notice {
    model: Entity<Model>,
    nav: Nav,
    /// The size of the screen it is on, in real pixels.
    screen: (u32, u32),
    _watch: Subscription,
}

impl Notice {
    pub fn new(model: Entity<Model>, screen: Rect, cx: &mut Context<Self>) -> Self {
        let watch = cx.observe(&model, |_, _, cx| cx.notify());
        Self { model, nav: Nav::default(), screen: (screen.width, screen.height), _watch: watch }
    }

    /// At the top in the middle, where games keep the least.
    pub fn place(screen: Rect) -> Rect {
        let (width, height) = ((screen.width / 2).max(1), (screen.height / 6).max(1));
        Rect { x: screen.x + (screen.width - width) as i32 / 2, y: screen.y + (screen.height / 40) as i32, width, height }
    }
}

impl Host for Notice {
    fn model(&self) -> &Entity<Model> {
        &self.model
    }

    fn nav(&self) -> &Nav {
        &self.nav
    }

    fn place(&self, _: &App) -> String {
        "notice".into()
    }

    fn back(&mut self, _: &mut Window, _: &mut Context<Self>) {}

    fn choose(&mut self, _: MakeChoices<Self>, _: &mut Window, _: &mut Context<Self>) {}

    fn measured_from(&self, window: &Window) -> (f32, f32) {
        let scale = window.scale_factor();
        (self.screen.0 as f32 / scale, self.screen.1 as f32 / scale)
    }
}

impl Render for Notice {
    fn render(&mut self, window: &mut Window, cx: &mut Context<Self>) -> impl IntoElement {
        draw(self, window, cx, |_, draw| {
            // Only the newest: over a game, less is more.
            let toast = draw.model.toasts.last().map(|toast| draw.ui.toast(toast.id, toast.tone, toast.text.clone()));
            let page = div().size_full().flex().flex_col().items_center().children(toast);
            draw.ui.root(page).font_family(cm_ui::theme::text_face()).text_color(draw.ui.theme.text).into_any_element()
        })
    }
}
