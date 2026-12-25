//! What Console Mode reads from Steam: which windows are its own, when it may be put away, game names
//! and install folders from its manifests, and the user's non-Steam shortcuts. Parsing only.

use std::collections::HashMap;

pub const MAX_INDEX_BYTES: u64 = 2 * 1024 * 1024;
pub const MAX_MANIFEST_BYTES: u64 = 256 * 1024;

pub fn is_steam_process(name: &str) -> bool {
    name.eq_ignore_ascii_case("steam") || name.eq_ignore_ascii_case("steamwebhelper")
}

/// Big Picture's window. The regular client is an SDL_app too, so that class only counts when it fills
/// its screen; a game in full screen is never taken for it, because Steam must own the window.
pub fn is_big_picture(title: &str, class: &str, fullscreen: bool, process: &str) -> bool {
    is_steam_process(process) && (title.to_lowercase().contains("big picture") || (class == "SDL_app" && fullscreen))
}

/// The client's own window, the only one that is ever asked to close.
pub fn is_client_window(process: &str, title: &str, class: &str, visible: bool, has_owner: bool) -> bool {
    visible
        && !has_owner
        && is_steam_process(process)
        && title.trim().eq_ignore_ascii_case("Steam")
        && matches!(class, "Chrome_WidgetWin_1" | "vguiPopupWindow" | "SDL_app")
}

/// Whether Steam's window goes to the tray after a session, and why not.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PutAway {
    CloseToTray,
    /// Another launcher ran: Steam was never ours to close.
    NotOurs,
    SettingOff,
    NotRunning,
    GameRunning(u32),
    /// Steam didn't say whether a game runs, so it stays open.
    Unknown,
}

pub fn put_away(big_picture_session: bool, setting: bool, running: bool, game: Option<u32>) -> PutAway {
    match game {
        _ if !big_picture_session => PutAway::NotOurs,
        _ if !setting => PutAway::SettingOff,
        _ if !running => PutAway::NotRunning,
        None => PutAway::Unknown,
        Some(id) if id > 0 => PutAway::GameRunning(id),
        Some(_) => PutAway::CloseToTray,
    }
}

/// A name fit to show: trimmed, without control characters, not absurdly long.
pub fn display_name(raw: &str) -> Option<String> {
    let name = raw.trim();
    (!name.is_empty() && raw.len() <= 512 && !name.chars().any(char::is_control)).then(|| name.to_string())
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct InstalledGame {
    pub app_id: u32,
    pub name: String,
    /// Folder name under `steamapps\common`.
    pub folder: String,
}

/// Reads an `appmanifest_<id>.acf`. None for a game that isn't fully installed, a half-written file, or
/// a folder name that would leave the library.
pub fn parse_manifest(text: &str, app_id: u32) -> Option<InstalledGame> {
    let fields = app_state(text)?;
    let number = |key: &str| fields.get(key)?.parse::<u32>().ok();
    let state = number("stateflags")?;
    let folder = fields.get("installdir")?;
    let safe_folder =
        display_name(folder).as_deref() == Some(folder.as_str()) && !folder.ends_with('.') && !folder.contains(['/', '\\', ':']);
    if app_id == 0 || number("appid")? != app_id || state & 4 == 0 || state & (1 | 2048) != 0 || !safe_folder {
        return None;
    }
    Some(InstalledGame { app_id, name: display_name(fields.get("name")?)?, folder: folder.clone() })
}

/// Only the game's name, also for one that is updating.
pub fn manifest_name(text: &str) -> Option<String> {
    display_name(app_state(text)?.get("name")?)
}

/// The scalar fields directly under `AppState`. Nested blocks hold names and ids of their own.
fn app_state(text: &str) -> Option<HashMap<String, String>> {
    let mut p = Vdf { text: text.strip_prefix('\u{feff}').unwrap_or(text) };
    if !p.quoted()?.eq_ignore_ascii_case("AppState") || !p.take('{') {
        return None;
    }
    let (mut depth, mut fields) = (1, HashMap::new());
    while depth > 0 {
        if p.take('}') {
            depth -= 1;
            continue;
        }
        let key = p.quoted()?;
        if p.take('{') {
            depth += 1;
            if depth > 32 {
                return None;
            }
            continue;
        }
        let value = p.quoted()?;
        if depth == 1 && fields.insert(key.to_lowercase(), value).is_some() {
            return None;
        }
    }
    p.skip_space();
    p.text.is_empty().then_some(fields)
}

struct Vdf<'a> {
    text: &'a str,
}

impl Vdf<'_> {
    fn skip_space(&mut self) {
        loop {
            self.text = self.text.trim_start();
            let Some(comment) = self.text.strip_prefix("//") else { return };
            self.text = comment.split_once('\n').map_or("", |(_, rest)| rest);
        }
    }

    fn take(&mut self, c: char) -> bool {
        self.skip_space();
        let Some(rest) = self.text.strip_prefix(c) else { return false };
        self.text = rest;
        true
    }

    fn quoted(&mut self) -> Option<String> {
        if !self.take('"') {
            return None;
        }
        let mut out = String::new();
        let mut chars = self.text.char_indices();
        while let Some((i, c)) = chars.next() {
            match c {
                '"' => {
                    self.text = &self.text[i + 1..];
                    return Some(out);
                }
                '\\' => match self.text[i + 1..].chars().next() {
                    Some(escaped @ ('\\' | '"')) => {
                        out.push(escaped);
                        chars.next();
                    }
                    _ => out.push('\\'),
                },
                _ => out.push(c),
            }
        }
        None
    }
}

/// Every library folder in `libraryfolders.vdf`.
pub fn library_paths(vdf: &str) -> Vec<String> {
    static PATH: std::sync::LazyLock<regex::Regex> =
        std::sync::LazyLock::new(|| regex::Regex::new(r#"(?i)"path"\s+"((?:[^"\\]|\\.)*)""#).unwrap());
    let mut out: Vec<String> = Vec::new();
    for found in PATH.captures_iter(vdf) {
        let path = found[1].replace(r"\\", r"\").replace("\\\"", "\"");
        if !path.is_empty() && !out.iter().any(|p| p.eq_ignore_ascii_case(&path)) {
            out.push(path);
        }
    }
    out
}

/// App ids listed in `libraryfolders.vdf`, for the cover background.
pub fn installed_app_ids(vdf: &str) -> Vec<u32> {
    use std::sync::LazyLock;
    static APPS: LazyLock<regex::Regex> = LazyLock::new(|| regex::Regex::new(r#"(?is)"apps"\s*\{([^}]*)\}"#).unwrap());
    static LINE: LazyLock<regex::Regex> = LazyLock::new(|| regex::Regex::new(r#""(\d+)"\s*"\d+""#).unwrap());
    let mut out = Vec::new();
    for block in APPS.captures_iter(vdf) {
        for id in LINE.captures_iter(&block[1]).filter_map(|l| l[1].parse().ok()) {
            if id > 0 && !out.contains(&id) {
                out.push(id);
            }
        }
    }
    out
}

/// A program the user added to Steam, from the binary `shortcuts.vdf`.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Shortcut {
    pub app_id: u32,
    pub program: String,
    pub arguments: String,
    pub folder: String,
}

/// Finds one shortcut. None for a damaged file or two entries with the same id.
pub fn find_shortcut(bytes: &[u8], app_id: u32) -> Option<Shortcut> {
    if app_id == 0 || bytes.is_empty() || bytes.len() as u64 > MAX_INDEX_BYTES {
        return None;
    }
    let mut reader = Binary { bytes, budget: 65_536 };
    let root = reader.map(0)?;
    if !reader.bytes.is_empty() {
        return None;
    }
    let Some(Node::Map(entries)) = root.get("shortcuts") else { return None };
    let mut found = entries.values().filter_map(|n| match n {
        Node::Map(m) if matches!(m.get("appid"), Some(Node::Number(id)) if *id == app_id) => Some(m),
        _ => None,
    });
    let entry = found.next()?;
    if found.next().is_some() {
        return None;
    }
    let text = |key: &str| match entry.get(key) {
        Some(Node::Text(t)) => Some(t.clone()),
        _ => None,
    };
    Some(Shortcut {
        app_id,
        program: text("exe")?,
        arguments: text("launchoptions").unwrap_or_default(),
        folder: text("startdir").unwrap_or_default(),
    })
}

enum Node {
    Map(HashMap<String, Node>),
    Text(String),
    Number(u32),
    Other,
}

struct Binary<'a> {
    bytes: &'a [u8],
    budget: u32,
}

impl Binary<'_> {
    fn take(&mut self, n: usize) -> Option<&[u8]> {
        let (head, rest) = self.bytes.split_at_checked(n)?;
        self.bytes = rest;
        Some(head)
    }

    fn text(&mut self, limit: usize) -> Option<String> {
        let end = self.bytes.iter().take(limit + 1).position(|b| *b == 0)?;
        let text = std::str::from_utf8(self.take(end)?).ok()?.to_string();
        self.take(1)?;
        Some(text)
    }

    fn map(&mut self, depth: u32) -> Option<HashMap<String, Node>> {
        if depth > 8 {
            return None;
        }
        let mut out = HashMap::new();
        loop {
            let kind = self.take(1)?[0];
            if kind == 8 {
                return Some(out);
            }
            self.budget = self.budget.checked_sub(1)?;
            let name = self.text(256)?.to_lowercase();
            let node = match kind {
                0 => Node::Map(self.map(depth + 1)?),
                1 => Node::Text(self.text(32_768)?),
                2 => Node::Number(u32::from_le_bytes(self.take(4)?.try_into().ok()?)),
                3 | 4 | 6 => {
                    self.take(4)?;
                    Node::Other
                }
                7 => {
                    self.take(8)?;
                    Node::Other
                }
                _ => return None,
            };
            if out.insert(name, node).is_some() {
                return None;
            }
        }
    }
}
