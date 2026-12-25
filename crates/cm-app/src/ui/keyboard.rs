//! Letters to pick with a controller. A real keyboard types straight into the field, so this shows only
//! while a controller is in the user's hands.

use cm_ui::{Icon, Type, focus::Act, kit::Spot, pad::Press, theme::radius};
use gpui::{AnyElement, IntoElement, ParentElement, SharedString, StatefulInteractiveElement, Styled, div, prelude::FluentBuilder, rems};

use crate::{
    i18n::{language, t},
    ui::{Draw, root::Root},
};

/// What the keys show now.
#[derive(Clone, Copy, Debug, Default)]
pub struct Keys {
    pub shift: bool,
    pub page: usize,
}

type Rows = &'static [&'static str];

const DIGITS: &str = "1234567890";
const LATIN: Rows = &[DIGITS, "qwertyuiop", "asdfghjkl'", "zxcvbnm,.-"];
const RUSSIAN: Rows = &["йцукенгшщзхъ", "фывапролджэё", "ячсмитьбю,.-"];
const SIGNS: Rows = &["!?@#&%()[]", "/\\:;_-+=*~", "\"'.,<>{}|$"];

/// The pages of keys, each with what stands on the key that leads there.
fn pages() -> Vec<(&'static str, Rows)> {
    match language().code {
        "ru-RU" => vec![("АБВ", RUSSIAN), ("ABC", LATIN), ("#+=", SIGNS)],
        "pl-PL" => vec![("ABC", LATIN), ("ĄĆĘ", &["ąćęłńóśźż"]), ("#+=", SIGNS)],
        "pt-BR" => vec![("ABC", LATIN), ("ÃÇÉ", &["áàâãéêíóôõ", "úüç"]), ("#+=", SIGNS)],
        "es-ES" => vec![("ABC", LATIN), ("ÑÁÉ", &["áéíóúüñ¿¡"]), ("#+=", SIGNS)],
        "de-DE" => vec![("ABC", LATIN), ("ÄÖÜ", &["äöüß"]), ("#+=", SIGNS)],
        "fr-FR" => vec![("ABC", LATIN), ("ÉÈÇ", &["àâæçéèêëîï", "ôœùûüÿ"]), ("#+=", SIGNS)],
        _ => vec![("ABC", LATIN), ("#+=", SIGNS)],
    }
}

impl Keys {
    fn turn(&mut self) {
        self.page = (self.page + 1) % pages().len();
    }
}

/// The keys. They type into the field of the sheet on top.
pub fn keyboard(draw: &Draw<Root>, keys: Keys, done: Option<Act>) -> AnyElement {
    let pages = pages();
    let (_, rows) = pages[keys.page % pages.len()];
    let next = pages[(keys.page + 1) % pages.len()].0;
    let key = |name: SharedString, spoken: SharedString, wide: f32, face: AnyElement, act: Act, lit: bool, first: bool| {
        let theme = &draw.ui.theme;
        let (hover, pressed) = (theme.pressed, theme.line);
        let body = div()
            .flex_none()
            .w(rems(wide))
            .h(rems(2.625))
            .flex()
            .items_center()
            .justify_center()
            .rounded(radius::control())
            .bg(if lit { theme.accent } else { theme.surface })
            .text_color(if lit { theme.on_accent } else { theme.text })
            .when(theme.light || theme.contrast, |key| key.border_1().border_color(theme.line))
            .strong()
            .child(face);
        draw.ui
            .control(Spot::new(name, spoken).act(act).first(first), body, draw.cx)
            .when(!lit, |key| draw.ui.under_mouse(key, |style| style.bg(hover)).active(move |style| style.bg(pressed)))
            .into_any_element()
    };
    let mut lines: Vec<AnyElement> = rows
        .iter()
        .enumerate()
        .map(|(row, letters)| {
            let keys = letters
                .chars()
                .enumerate()
                .map(|(at, letter)| {
                    let text: SharedString = if keys.shift { letter.to_uppercase().to_string() } else { letter.to_string() }.into();
                    let typed = text.clone();
                    let act = draw.act(move |root, window, cx| root.type_text(&typed, window, cx));
                    // The place, not the letter, names a key, so the focus stays when the letters change.
                    key(format!("key {row} {at}").into(), text.clone(), 2.625, text.into_any_element(), act, false, row == 0 && at == 0)
                })
                .collect::<Vec<_>>();
            div().flex().justify_center().gap(rems(0.375)).children(keys).into_any_element()
        })
        .collect();
    let shift = draw.act(|root, _, cx| root.change_keys(|keys| keys.shift = !keys.shift, cx));
    let turn = draw.act(|root, _, cx| root.change_keys(Keys::turn, cx));
    let space = draw.act(|root, window, cx| root.type_text(" ", window, cx));
    let erase = draw.act(|root, window, cx| root.erase_text(window, cx));
    let with_glyph = |icon: Icon, press: Press| {
        div().flex().items_center().gap_2().child(icon.sized(1.25)).children(draw.ui.glyph(press)).into_any_element()
    };
    let mut last = vec![
        key("key shift".into(), t("KeyShift"), 4., Icon::SHIFT.sized(1.25).into_any_element(), shift, keys.shift, false),
        key("key page".into(), t("KeyPage"), 4.25, next.into_any_element(), turn, false, false),
        key("key space".into(), t("KeySpace"), 9., with_glyph(Icon::SPACE, Press::Alt), space, false, false),
        key("key erase".into(), t("KeyErase"), 5., with_glyph(Icon::ERASE, Press::Option), erase, false, false),
    ];
    if let Some(done) = done {
        last.push(key("key done".into(), t("Done"), 5.5, with_glyph(Icon::CHECK, Press::Menu), done, true, false));
    }
    lines.push(div().mt_1().flex().justify_center().gap(rems(0.375)).children(last).into_any_element());
    div().flex().flex_col().gap(rems(0.375)).children(lines).into_any_element()
}
