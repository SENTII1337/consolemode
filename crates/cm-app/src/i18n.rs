//! Texts in the user's language. Each language is one file in `locales`; the build checks that all of
//! them have the same keys and placeholders (see `build.rs`).

use std::{
    collections::HashMap,
    fmt::Display,
    sync::{
        OnceLock,
        atomic::{AtomicUsize, Ordering},
    },
};

use gpui::SharedString;

pub struct Language {
    pub code: &'static str,
    /// In the language itself.
    pub name: &'static str,
    /// Between the whole part and the fraction of a number.
    pub decimal: char,
    /// Windows' primary language id.
    windows: u16,
    source: &'static str,
}

macro_rules! languages {
    ($($code:literal $name:literal $decimal:literal $windows:literal),* $(,)?) => {
        &[$(Language {
            code: $code,
            name: $name,
            decimal: $decimal,
            windows: $windows,
            source: include_str!(concat!("../locales/", $code, ".json")),
        }),*]
    };
}

/// English first: it stands in for anything a language lacks.
pub static LANGUAGES: &[Language] = languages![
    "en-US" "English" '.' 0x09,
    "pl-PL" "Polski" ',' 0x15,
    "pt-BR" "Português (Brasil)" ',' 0x16,
    "es-ES" "Español" ',' 0x0a,
    "de-DE" "Deutsch" ',' 0x07,
    "fr-FR" "Français" ',' 0x0c,
    "ru-RU" "Русский" ',' 0x19,
];

static CURRENT: AtomicUsize = AtomicUsize::new(0);
type Catalog = HashMap<String, SharedString>;
static CATALOGS: [OnceLock<Catalog>; 7] = [const { OnceLock::new() }; 7];

fn catalog(index: usize) -> &'static Catalog {
    CATALOGS[index].get_or_init(|| {
        let texts: HashMap<String, String> = serde_json::from_str(LANGUAGES[index].source).unwrap_or_default();
        texts.into_iter().map(|(key, text)| (key, text.into())).collect()
    })
}

/// The text for a key.
pub fn t(key: &str) -> SharedString {
    let current = CURRENT.load(Ordering::Relaxed);
    [current, 0].into_iter().find_map(|language| catalog(language).get(key).cloned()).unwrap_or_else(|| key.to_owned().into())
}

/// The text for a key, with `{0}`, `{1}` and so on filled in.
pub fn tf(key: &str, values: &[&dyn Display]) -> SharedString {
    let text = t(key);
    let mut filled = String::with_capacity(text.len() + 16);
    let mut rest: &str = &text;
    while let Some(open) = rest.find('{') {
        let digit = rest.as_bytes().get(open + 1).copied().unwrap_or(0).wrapping_sub(b'0') as usize;
        match values.get(digit) {
            Some(value) if rest.as_bytes().get(open + 2) == Some(&b'}') => {
                filled.push_str(&rest[..open]);
                filled.push_str(&value.to_string());
                rest = &rest[open + 3..];
            }
            _ => {
                filled.push_str(&rest[..=open]);
                rest = &rest[open + 1..];
            }
        }
    }
    filled.push_str(rest);
    filled.into()
}

pub fn language() -> &'static Language {
    &LANGUAGES[CURRENT.load(Ordering::Relaxed)]
}

/// Chooses the language: the setting, then the one picked in the installer, then Windows' own.
pub fn choose(setting: &str, installer: Option<&str>, windows: u16) {
    let by_code = |code: &str| {
        let short = |code: &str| code.split('-').next().unwrap_or_default().to_ascii_lowercase();
        (!code.is_empty()).then(|| LANGUAGES.iter().position(|language| short(language.code) == short(code))).flatten()
    };
    let chosen = by_code(setting)
        .or_else(|| by_code(installer?))
        .or_else(|| LANGUAGES.iter().position(|language| language.windows == windows & 0x3ff));
    CURRENT.store(chosen.unwrap_or(0), Ordering::Relaxed);
}

/// A number with one decimal at most, in the language's own notation.
pub fn number(value: f64) -> String {
    let text = format!("{value:.1}");
    text.strip_suffix(".0").map_or_else(|| text.replace('.', &language().decimal.to_string()), str::to_owned)
}
