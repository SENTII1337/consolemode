//! Icons: glyphs of the bundled Material Symbols font (Rounded, filled), so they are vectors that take
//! the colour and size of the text around them.

use gpui::{Div, ParentElement, SharedString, Styled, div, rems};

use crate::theme::ICONS;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Icon(char);

macro_rules! icons {
    ($($name:ident = $code:literal),* $(,)?) => {
        impl Icon { $(pub const $name: Icon = Icon($code);)* }
    };
}

icons! {
    HOME = '\u{e88a}', TUNE = '\u{e429}', SETTINGS = '\u{e8b8}', SEARCH = '\u{e8b6}', BACK = '\u{e5c4}',
    RIGHT = '\u{e5cc}', LEFT = '\u{e5cb}', DOWN = '\u{e313}', CLOSE = '\u{e5cd}', CHECK = '\u{e5ca}',
    ADD = '\u{e145}', MORE = '\u{e5d3}', REFRESH = '\u{e5d5}', PLAY = '\u{e037}', STOP = '\u{e047}',
    DESK = '\u{e30c}', TV = '\u{e333}', TV_OFF = '\u{e647}', SOFA = '\u{e16b}', MONITOR = '\u{ef5b}',
    SOUND = '\u{e050}', MUTED = '\u{e04f}', SPEAKER = '\u{e32d}', HEADPHONES = '\u{e310}',
    PAD = '\u{ea28}', BLUETOOTH = '\u{e1a7}', CABLE = '\u{efe6}', APPS = '\u{e5c3}',
    BATTERY = '\u{e1a4}', BATTERY_HALF = '\u{ebdd}', BATTERY_LOW = '\u{e19c}', CHARGING = '\u{e1a3}',
    DISPLAY = '\u{eb97}', SPEED = '\u{e9e4}', PALETTE = '\u{e40a}', LANGUAGE = '\u{e894}',
    PEOPLE = '\u{e7fb}', PERSON = '\u{e7fd}', SWITCH_USER = '\u{e9ed}', LOCK = '\u{e88d}',
    POWER = '\u{e8ac}', LOGIN = '\u{ea77}', LEAVE = '\u{e9ba}', RESTORE = '\u{e8ba}', UNDO = '\u{e166}',
    TOOLS = '\u{e869}', BUG = '\u{e868}', DOCUMENT = '\u{e873}', FOLDER = '\u{e2c8}',
    DOWNLOAD = '\u{f090}', UPDATE = '\u{e923}', INFO = '\u{e88e}', WARNING = '\u{e002}',
    ERROR = '\u{e000}', DONE = '\u{e86c}', HELP = '\u{e887}', HISTORY = '\u{e889}', DELETE = '\u{e872}',
    EDIT = '\u{e3c9}', VISIBLE = '\u{e8f4}', HIDDEN = '\u{e8f5}', QUIET = '\u{e7f6}', BOLT = '\u{ea0b}',
    MOUSE = '\u{e323}', KEYBOARD = '\u{e312}', WINDOWS = '\u{e6fa}', LAYERS = '\u{e53b}',
    IMAGE = '\u{e3f4}', COPY = '\u{e14d}', OPEN = '\u{e89e}', TIMER = '\u{e425}', WEB = '\u{e80b}',
    ERASE = '\u{e14a}', SHIFT = '\u{e5f2}', LAUNCH = '\u{eb9b}', SELECTED = '\u{e837}',
    UNSELECTED = '\u{e836}', HISTORY_CLOCK = '\u{e8b3}', HDR = '\u{e3ee}', FEEDBACK = '\u{ef49}',
    MENU = '\u{e5d2}', PIN = '\u{f10d}',
    MINIMIZE = '\u{e931}', MAXIMIZE = '\u{e3c1}', UNMAXIMIZE = '\u{e3e0}', RETURN = '\u{e31b}',
    SPACE = '\u{e256}',
}

impl Icon {
    pub(crate) fn text(self) -> SharedString {
        self.0.to_string().into()
    }

    /// The icon in a square `size` rems wide.
    pub fn sized(self, size: f32) -> Div {
        div()
            .flex_none()
            .flex()
            .items_center()
            .justify_center()
            .size(rems(size))
            .font_family(ICONS)
            .text_size(rems(size))
            .line_height(rems(size))
            .child(self.text())
    }
}
