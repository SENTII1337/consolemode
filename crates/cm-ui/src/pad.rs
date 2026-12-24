//! Button hints: what to press, drawn for the device in the user's hands. The shapes are drawn here, so
//! no controller maker's artwork ships with the app.

use gpui::{
    AnyElement, Bounds, Div, IntoElement, ParentElement, PathBuilder, Pixels, SharedString, Styled, Window, canvas, div, point, px, rems,
};

use crate::{icon::Icon, kit::Ui, theme::Type};

/// What is printed on the face buttons.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Face {
    #[default]
    Xbox,
    PlayStation,
    Nintendo,
}

/// What the user is holding. It only changes what the hints show, never where the focus is.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Device {
    #[default]
    Mouse,
    Keyboard,
    /// `swapped`: confirm is the button that usually goes back.
    Pad {
        face: Face,
        swapped: bool,
    },
}

/// A press, by what it does.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Press {
    Confirm,
    Back,
    /// More about what has the focus.
    Option,
    /// Search, or the second action of a page.
    Alt,
    Previous,
    Next,
    Menu,
}

#[derive(Clone, Copy)]
enum Shape {
    Letter(&'static str),
    Cross,
    Circle,
    Square,
    Triangle,
}

impl Device {
    pub fn is_pad(self) -> bool {
        matches!(self, Device::Pad { .. })
    }
}

fn shape(press: Press, face: Face, swapped: bool) -> Shape {
    use Shape::*;
    let press = match (press, swapped) {
        (Press::Confirm, true) => Press::Back,
        (Press::Back, true) => Press::Confirm,
        (press, _) => press,
    };
    match (face, press) {
        (Face::PlayStation, Press::Confirm) => Cross,
        (Face::PlayStation, Press::Back) => Circle,
        (Face::PlayStation, Press::Option) => Square,
        (Face::PlayStation, Press::Alt) => Triangle,
        (Face::PlayStation, Press::Previous) => Letter("L1"),
        (Face::PlayStation, Press::Next) => Letter("R1"),
        (Face::Nintendo, Press::Previous) => Letter("L"),
        (Face::Nintendo, Press::Next) => Letter("R"),
        (_, Press::Confirm) => Letter("A"),
        (_, Press::Back) => Letter("B"),
        (_, Press::Option) => Letter("X"),
        (_, Press::Alt) => Letter("Y"),
        (_, Press::Previous) => Letter("LB"),
        (_, Press::Next) => Letter("RB"),
        (_, Press::Menu) => Letter("\u{e5d2}"),
    }
}

impl Ui {
    /// The button for a press. None with a mouse, which needs no hints.
    pub fn glyph(&self, press: Press) -> Option<AnyElement> {
        match self.device {
            Device::Mouse => None,
            Device::Keyboard => {
                let key = match press {
                    Press::Confirm => "Enter",
                    Press::Back => "Esc",
                    Press::Option => "Shift + F10",
                    Press::Alt => "Ctrl + F",
                    Press::Previous => "Page Up",
                    Press::Next => "Page Down",
                    Press::Menu => "F10",
                };
                Some(self.key_cap(key).into_any_element())
            }
            Device::Pad { face, swapped } => Some(self.pad_button(press, face, swapped)),
        }
    }

    /// A key as it is printed on the keyboard.
    pub fn key_cap(&self, key: impl Into<SharedString>) -> Div {
        div()
            .flex_none()
            .flex()
            .items_center()
            .h(rems(1.5))
            .px(rems(0.45))
            .rounded(rems(0.25))
            .border_1()
            .border_color(self.theme.muted.opacity(0.6))
            .caption()
            .text_color(self.theme.text)
            .child(key.into())
    }

    fn pad_button(&self, press: Press, face: Face, swapped: bool) -> AnyElement {
        let color = self.theme.text;
        let shoulder = matches!(press, Press::Previous | Press::Next);
        let base = div().flex_none().flex().items_center().justify_center().h(rems(1.5)).border_color(color.opacity(0.7));
        let base = if shoulder { base.w(rems(2.125)).rounded(rems(0.375)) } else { base.w(rems(1.5)).rounded_full() };
        let base = base.border(px(1.5));
        match shape(press, face, swapped) {
            Shape::Letter("\u{e5d2}") => base.child(Icon::MENU.sized(0.875).text_color(color)).into_any_element(),
            Shape::Letter(letter) => base.strong().text_size(rems(0.8125)).text_color(color).child(letter).into_any_element(),
            shape => base
                .child(canvas(|_, _, _| (), move |bounds, _, window, _| symbol(shape, bounds, color, window)).size(rems(0.75)))
                .into_any_element(),
        }
    }
}

fn symbol(shape: Shape, bounds: Bounds<Pixels>, color: gpui::Hsla, window: &mut Window) {
    let side = bounds.size.width;
    let at = |x: f32, y: f32| point(bounds.left() + side * x, bounds.top() + side * y);
    let mut path = PathBuilder::stroke((side * 0.14).max(px(1.25)));
    match shape {
        Shape::Cross => {
            path.move_to(at(0.1, 0.1));
            path.line_to(at(0.9, 0.9));
            path.move_to(at(0.9, 0.1));
            path.line_to(at(0.1, 0.9));
        }
        Shape::Circle => {
            let radius = point(side * 0.44, side * 0.44);
            path.move_to(at(0.06, 0.5));
            path.arc_to(radius, px(0.), false, true, at(0.94, 0.5));
            path.arc_to(radius, px(0.), false, true, at(0.06, 0.5));
        }
        Shape::Square => path.add_polygon(&[at(0.1, 0.1), at(0.9, 0.1), at(0.9, 0.9), at(0.1, 0.9)], true),
        Shape::Triangle => path.add_polygon(&[at(0.5, 0.06), at(0.96, 0.86), at(0.04, 0.86)], true),
        Shape::Letter(_) => return,
    }
    if let Ok(path) = path.build() {
        window.paint_path(path, color);
    }
}
