//! Tokens: colours, type and radii. Components take every value from here.

use std::{borrow::Cow, sync::OnceLock};

use gpui::{App, FontWeight, Hsla, Rems, Styled, rems, rgb};

/// Display titles.
pub const DISPLAY: &str = "Geologica";
pub(crate) const ICONS: &str = "Material Symbols Rounded Filled";
static TEXT: OnceLock<&'static str> = OnceLock::new();

/// Registers the bundled fonts and picks the text face. Call once, before the first window.
pub fn load_fonts(cx: &App) {
    let fonts = vec![
        Cow::Borrowed(include_bytes!("../assets/fonts/Geologica.ttf").as_slice()),
        Cow::Borrowed(include_bytes!("../assets/fonts/MaterialSymbolsRounded-Filled.ttf").as_slice()),
    ];
    // Without them the text still shows, in Windows' own face.
    let _ = cx.text_system().add_fonts(fonts);
    let installed = cx.text_system().all_font_names();
    let variable = "Segoe UI Variable Text"; // Windows 11
    TEXT.get_or_init(|| if installed.iter().any(|name| name == variable) { variable } else { "Segoe UI" });
}

pub fn text_face() -> &'static str {
    TEXT.get().copied().unwrap_or("Segoe UI")
}

/// The size every rem is measured from: about 48 rows of it fit in the height and 76 in the width, so
/// text covers the same share of a television as of a laptop. In logical pixels.
pub fn rem_for(width: f32, height: f32, text_percent: u32) -> f32 {
    (height / 48.).min(width / 76.).clamp(13.5, 64.) * text_percent as f32 / 100.
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Base {
    #[default]
    Graphite,
    Black,
    Light,
}

impl Base {
    pub const ALL: [Base; 3] = [Base::Graphite, Base::Black, Base::Light];

    pub fn key(self) -> &'static str {
        match self {
            Base::Graphite => "graphite",
            Base::Black => "black",
            Base::Light => "light",
        }
    }

    pub fn parse(key: &str) -> Self {
        Self::ALL.into_iter().find(|base| base.key() == key).unwrap_or_default()
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Accent {
    #[default]
    Blue,
    Teal,
    Green,
    Amber,
    Coral,
    Violet,
}

impl Accent {
    pub const ALL: [Accent; 6] = [Accent::Blue, Accent::Teal, Accent::Green, Accent::Amber, Accent::Coral, Accent::Violet];

    pub fn key(self) -> &'static str {
        match self {
            Accent::Blue => "blue",
            Accent::Teal => "teal",
            Accent::Green => "green",
            Accent::Amber => "amber",
            Accent::Coral => "coral",
            Accent::Violet => "violet",
        }
    }

    pub fn parse(key: &str) -> Self {
        Self::ALL.into_iter().find(|accent| accent.key() == key).unwrap_or_default()
    }

    /// The dark value carries white text on a light window; the bright one carries dark text.
    pub fn color(self, light: bool) -> Hsla {
        let hex = match (self, light) {
            (Accent::Blue, false) => 0x609bff,
            (Accent::Blue, true) => 0x1f5fd0,
            (Accent::Teal, false) => 0x45c4c0,
            (Accent::Teal, true) => 0x0b7371,
            (Accent::Green, false) => 0x72c784,
            (Accent::Green, true) => 0x23733a,
            (Accent::Amber, false) => 0xedb35a,
            (Accent::Amber, true) => 0x855400,
            (Accent::Coral, false) => 0xff8a72,
            (Accent::Coral, true) => 0xb03f28,
            (Accent::Violet, false) => 0xa795ff,
            (Accent::Violet, true) => 0x5b46c7,
        };
        rgb(hex).into()
    }
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Theme {
    pub background: Hsla,
    /// Rails and bars beside the content.
    pub secondary: Hsla,
    /// Controls and the row under the pointer.
    pub surface: Hsla,
    /// Sheets, dialogs, and a control under the pointer.
    pub elevated: Hsla,
    pub pressed: Hsla,
    pub text: Hsla,
    pub muted: Hsla,
    /// Hairlines, empty tracks and the outline of an unselected control.
    pub line: Hsla,
    pub accent: Hsla,
    pub on_accent: Hsla,
    pub success: Hsla,
    pub warning: Hsla,
    pub error: Hsla,
    /// The ring around what has the focus.
    pub focus: Hsla,
    /// What dims the page behind a sheet.
    pub scrim: Hsla,
    pub light: bool,
    pub contrast: bool,
}

impl Theme {
    pub fn new(base: Base, accent: Accent, contrast: bool) -> Self {
        let color = |hex: u32| Hsla::from(rgb(hex));
        let light = base == Base::Light;
        let mut theme = if light {
            Self {
                background: color(0xf3f5f8),
                secondary: color(0xe9edf2),
                surface: color(0xffffff),
                elevated: color(0xffffff),
                pressed: color(0xdde3ea),
                text: color(0x12161c),
                muted: color(0x4d5764),
                line: color(0x12161c).opacity(0.22),
                accent: accent.color(true),
                on_accent: color(0xffffff),
                success: color(0x1b7340),
                warning: color(0x805200),
                error: color(0xb3261e),
                focus: color(0x12161c),
                scrim: color(0x12161c).opacity(0.38),
                light,
                contrast,
            }
        } else {
            Self {
                background: color(0x0b0d10),
                secondary: color(0x111419),
                surface: color(0x171b21),
                elevated: color(0x1d222a),
                pressed: color(0x272e38),
                text: color(0xf5f7fa),
                muted: color(0xa0a8b5),
                line: color(0xf5f7fa).opacity(0.16),
                accent: accent.color(false),
                on_accent: color(0x0b0d10),
                success: color(0x50c878),
                warning: color(0xf0b44c),
                error: color(0xef6464),
                focus: color(0xf5f7fa),
                scrim: color(0x000000).opacity(0.62),
                light,
                contrast,
            }
        };
        if base == Base::Black {
            theme.background = color(0x000000);
            theme.secondary = color(0x08090b);
            theme.surface = color(0x111419);
            theme.elevated = color(0x171b21);
        }
        if contrast {
            theme.background = color(if light { 0xffffff } else { 0x000000 });
            theme.secondary = theme.background;
            theme.text = color(if light { 0x000000 } else { 0xffffff });
            theme.muted = color(if light { 0x20262e } else { 0xe1e6ec });
            theme.line = theme.text.opacity(0.75);
            theme.focus = theme.text;
            theme.scrim = color(0x000000).opacity(0.8);
        }
        theme
    }
}

/// Corner radii. Small enough to look like equipment, not like bubbles.
pub mod radius {
    use super::{Rems, rems};
    pub fn control() -> Rems {
        rems(0.5)
    }
    pub fn tile() -> Rems {
        rems(0.75)
    }
}

/// The type scale. Two faces: one for titles, one for everything that is read.
pub trait Type: Styled + Sized {
    fn hero(self) -> Self {
        self.font_family(DISPLAY).font_weight(FontWeight::SEMIBOLD).text_size(rems(3.25)).line_height(rems(3.625))
    }
    fn title(self) -> Self {
        self.font_family(DISPLAY).font_weight(FontWeight::MEDIUM).text_size(rems(1.875)).line_height(rems(2.375))
    }
    fn heading(self) -> Self {
        self.font_family(DISPLAY).font_weight(FontWeight::MEDIUM).text_size(rems(1.1875)).line_height(rems(1.625))
    }
    fn body(self) -> Self {
        self.font_family(text_face()).font_weight(FontWeight::NORMAL).text_size(rems(1.)).line_height(rems(1.5))
    }
    fn strong(self) -> Self {
        self.body().font_weight(FontWeight::SEMIBOLD)
    }
    fn caption(self) -> Self {
        self.font_family(text_face()).font_weight(FontWeight::NORMAL).text_size(rems(0.875)).line_height(rems(1.25))
    }
}

impl<E: Styled> Type for E {}
