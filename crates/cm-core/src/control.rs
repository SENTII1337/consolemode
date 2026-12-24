//! What a second start, a `consolemode://` link or another program on this PC may ask of the running app.
//! The words, the pipe and its answers are the ones Console Mode 1.7 has, so Stream Deck buttons, scripts
//! and shortcuts keep working.

use serde_json::{Map, Value};

pub const SCHEME: &str = "consolemode";
pub const TRAY_ARGUMENT: &str = "--tray";
pub const START_ARGUMENT: &str = "--start";
/// Into the tray like `--tray`, but only to finish what an interrupted session left.
pub const RECOVERY_ARGUMENT: &str = "--recover";
/// A request over the pipe is one line, at most this long.
pub const MAX_REQUEST: usize = 4096;

/// In order of weight: when several arrive while the app is still opening, the highest one counts. Going
/// back to the PC always wins over entering console mode.
#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord)]
pub enum Command {
    Tray,
    Show,
    Menu,
    Start,
    Stop,
}

impl Command {
    /// The ones that can be sent to a running copy.
    pub const SENT: [Command; 4] = [Command::Show, Command::Menu, Command::Start, Command::Stop];

    /// As 1.7 names its events.
    pub fn event_name(self) -> &'static str {
        match self {
            Command::Tray => "Tray",
            Command::Show => "Show",
            Command::Menu => "Menu",
            Command::Start => "Start",
            Command::Stop => "Stop",
        }
    }

    /// What a new start of the program needs to be told for it, if anything.
    pub fn argument(self) -> Option<String> {
        match self {
            Command::Show => None,
            Command::Tray => Some(TRAY_ARGUMENT.into()),
            Command::Start => Some(START_ARGUMENT.into()),
            Command::Menu | Command::Stop => Some(format!("{SCHEME}://{}", self.event_name().to_ascii_lowercase())),
        }
    }

    fn parse(word: &str) -> Option<Self> {
        Some(match word.trim().to_ascii_lowercase().as_str() {
            "show" => Self::Show,
            "menu" => Self::Menu,
            "start" => Self::Start,
            "stop" => Self::Stop,
            _ => return None,
        })
    }
}

/// `consolemode://start/`, `consolemode:start` and `consolemode://START?x=1` all mean start.
pub fn from_address(address: &str) -> Option<Command> {
    let (scheme, rest) = address.split_once(':')?;
    if !scheme.eq_ignore_ascii_case(SCHEME) {
        return None;
    }
    Command::parse(rest.trim_start_matches('/').split(['/', '?', '#']).next()?)
}

/// What this start is for. No argument opens the window; `--tray` alone stays in the tray.
pub fn from_arguments<'a>(arguments: impl IntoIterator<Item = &'a str>) -> Command {
    let (mut chosen, mut tray) = (Command::Tray, false);
    for argument in arguments {
        if [TRAY_ARGUMENT, RECOVERY_ARGUMENT].iter().any(|quiet| argument.eq_ignore_ascii_case(quiet)) {
            tray = true;
            continue;
        }
        let asked = from_address(argument)
            .or_else(|| Command::parse(argument.strip_prefix("--")?).filter(|c| matches!(c, Command::Start | Command::Stop)));
        chosen = chosen.max(asked.unwrap_or(Command::Tray));
    }
    if chosen == Command::Tray && !tray { Command::Show } else { chosen }
}

// ── the pipe ───────────────────────────────────────────────────────────────────────────────────

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Request {
    Status,
    Do(Command),
}

/// `{"cmd":"start"}`, with the word given exactly once.
pub fn parse_request(line: &[u8]) -> Option<Request> {
    if line.len() > MAX_REQUEST {
        return None;
    }
    let text = std::str::from_utf8(line).ok()?;
    // a repeated name would let two readers see two different commands
    if text.matches("\"cmd\"").count() != 1 {
        return None;
    }
    let word = serde_json::from_str::<Map<String, Value>>(text).ok()?.get("cmd")?.as_str()?.trim().to_ascii_lowercase();
    if word == "status" {
        return Some(Request::Status);
    }
    // the panel is only opened by the user's own hands
    Command::parse(&word).filter(|c| *c != Command::Menu).map(Request::Do)
}

/// What the app is doing, as the answer reports it.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Status {
    pub active: bool,
    pub starting: bool,
    pub restoring: bool,
    /// Something of the last session is still waiting to be put back.
    pub restore_pending: bool,
    /// `fullscreenMode` as 1.7 writes it.
    pub mode: String,
    /// This account is the one at the PC. Another one never gets to change the screens.
    pub interactive: bool,
}

pub fn answer(request: Option<Request>, status: &Status, version: &str) -> String {
    let busy = status.starting || status.restoring;
    let error = match request {
        None => Some("unknown command"),
        Some(Request::Do(_)) if !status.interactive => Some("session_inactive"),
        Some(Request::Do(Command::Start)) if !status.active || busy => Some("console mode did not start"),
        Some(Request::Do(Command::Stop)) if status.active || busy || status.restore_pending => Some("restore did not finish"),
        Some(_) => None,
    };
    let mut out = Map::new();
    out.insert("ok".into(), error.is_none().into());
    if let Some(error) = error {
        out.insert("error".into(), error.into());
    }
    out.insert("active".into(), status.active.into());
    out.insert("restoring".into(), status.restoring.into());
    if status.restore_pending {
        out.insert("restorePending".into(), true.into());
    }
    out.insert("mode".into(), status.mode.as_str().into());
    out.insert("version".into(), version.into());
    Value::Object(out).to_string()
}
