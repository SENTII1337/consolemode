//! The plain-text diagnostic report people paste into an issue (1.7 DiagnosticsReport.cs and
//! FeedbackService.cs). English on purpose (it is read by whoever answers the issue) and redacted: no
//! user name in paths, no secrets. Pure formatting; gathering what goes in it is cm-app's `report.rs`.
//! Nothing here sends anything anywhere: the report goes to the clipboard and to a file, and the issue
//! page opens in the browser for the user to review and submit.

use std::{borrow::Cow, sync::LazyLock};

use regex::Regex;

pub const UNAVAILABLE: &str = "unavailable";
pub const LOG_LINES: usize = 50;

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct SystemInfo {
    pub app_version: String,
    pub channel: String,
    pub windows: String,
    pub runtime: String,
    pub language: String,
}

/// `mode`: "3840 × 2160 @ 120 Hz", or empty when unknown. `hdr`: "on" | "off" | "unsupported" | "" (unknown).
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct DisplayInfo {
    pub name: String,
    pub mode: String,
    pub hdr: String,
    pub active: bool,
    pub primary: bool,
    pub focus: bool,
    pub hidden: bool,
}

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct AudioInfo {
    pub name: String,
    pub active: bool,
    pub is_default: bool,
    pub configured: bool,
}

/// One connected controller. `detail` is free text printed after the type (a battery level).
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct ControllerInfo {
    pub name: String,
    pub kind: String,
    pub detail: Option<String>,
}

/// `path`: None when the program wasn't found.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct AppInfo {
    pub name: String,
    pub path: Option<String>,
    pub version: Option<String>,
}

/// Everything the report shows. A `None` section is one that failed to load ("unavailable").
#[derive(Clone, Debug, Default)]
pub struct Report {
    pub system: Option<SystemInfo>,
    pub displays: Option<Vec<DisplayInfo>>,
    pub audio: Option<Vec<AudioInfo>>,
    pub controllers: Option<Vec<ControllerInfo>>,
    pub apps: Option<Vec<AppInfo>>,
    /// The launcher the Início opens by default (config `fullscreenMode`).
    pub launches: Option<String>,
    pub log: Option<Vec<String>>,
}

pub fn format(data: &Report) -> String {
    let mut out = String::new();
    section(
        &mut out,
        "Console Mode",
        data.system.as_ref().map(|s| {
            vec![
                format!("Version: {} ({})", s.app_version, s.channel),
                format!("Windows: {}", s.windows),
                format!("Runtime: {}", s.runtime),
                format!("Language: {}", s.language),
            ]
        }),
    );
    section(
        &mut out,
        "Displays",
        data.displays.as_ref().map(|list| {
            list.iter()
                .map(|d| {
                    let mut tags = Vec::new();
                    if d.focus {
                        tags.push("game screen");
                    }
                    if d.hidden {
                        tags.push("hidden in console mode");
                    }
                    if d.primary {
                        tags.push("primary");
                    }
                    if !d.active {
                        tags.push("off");
                    }
                    let mode = if d.mode.is_empty() { "mode unknown" } else { d.mode.as_str() };
                    let hdr = if d.hdr.is_empty() { String::new() } else { format!(", HDR {}", d.hdr) };
                    let tag_text = if tags.is_empty() { String::new() } else { format!(" [{}]", tags.join(", ")) };
                    format!("- {}: {mode}{hdr}{tag_text}", d.name)
                })
                .collect()
        }),
    );
    section(
        &mut out,
        "Audio outputs",
        data.audio.as_ref().map(|list| {
            list.iter()
                .map(|a| {
                    let mut tags = Vec::new();
                    if !a.active {
                        tags.push("inactive");
                    }
                    if a.is_default {
                        tags.push("Windows default");
                    }
                    if a.configured {
                        tags.push("chosen in Console Mode");
                    }
                    format!("- {}{}", a.name, if tags.is_empty() { String::new() } else { format!(" [{}]", tags.join(", ")) })
                })
                .collect()
        }),
    );
    section(
        &mut out,
        "Controllers",
        data.controllers.as_ref().map(|list| {
            list.iter()
                .map(|c| {
                    format!(
                        "- {}: {}{}",
                        c.name,
                        c.kind,
                        c.detail.as_deref().filter(|d| !d.trim().is_empty()).map(|d| format!(", {d}")).unwrap_or_default()
                    )
                })
                .collect()
        }),
    );
    let apps = data.apps.as_ref().map(|list| {
        let mut lines: Vec<String> = list
            .iter()
            .map(|a| match &a.path {
                None => format!("- {}: not found", a.name),
                Some(p) => format!(
                    "- {}: {p}{}",
                    a.name,
                    a.version.as_deref().filter(|v| !v.trim().is_empty()).map(|v| format!(" ({v})")).unwrap_or_default()
                ),
            })
            .collect();
        if let Some(l) = data.launches.as_deref().filter(|l| !l.is_empty()) {
            lines.insert(0, format!("Launches: {l}"));
        }
        lines
    });
    section(&mut out, "Programs", apps);
    // on its own: when it starts in the middle of a key, all before the key's end goes, and that must not be
    // the rest of the report
    let log = data.log.as_ref().map(|lines| redact(&lines[lines.len().saturating_sub(LOG_LINES)..].join("\n")).into_owned());
    section(&mut out, &format!("Log (last {LOG_LINES} lines)"), log.map(|text| text.lines().map(String::from).collect()));
    out.truncate(out.trim_end().len());
    out.push('\n');
    redact(&out).into_owned()
}

fn section(out: &mut String, title: &str, lines: Option<Vec<String>>) {
    if !out.is_empty() {
        out.push('\n');
    }
    out.push_str(&format!("== {title} ==\n"));
    match lines {
        None => out.push_str(&format!("{UNAVAILABLE}\n")),
        Some(l) if l.is_empty() => out.push_str("(none)\n"),
        Some(l) => {
            for line in l {
                out.push_str(&line);
                out.push('\n');
            }
        }
    }
}

/// What has to be hidden, and the words without which it can't be there: most lines have none of them, and
/// then no pattern is even built.
struct Secret {
    signs: &'static [&'static str],
    pattern: LazyLock<Regex>,
    replacement: &'static str,
}

macro_rules! secret {
    ([$($sign:literal),+], $pattern:literal, $replacement:literal) => {
        Secret { signs: &[$($sign),+], pattern: LazyLock::new(|| Regex::new($pattern).expect("valid pattern")), replacement: $replacement }
    };
}

/// In this order: a later one may rely on what an earlier one left.
static SECRETS: [Secret; 10] = [
    secret!(["-----begin "], r"(?is)-----BEGIN [A-Z0-9 -]+-----.*?(?:-----END [A-Z0-9 -]+-----|\z)", "[redacted key]"),
    // the end of a log may start in the middle of a key
    secret!(["-----end "], r"(?is)\A.*?-----END [A-Z0-9 -]+-----", "[redacted key]"),
    // Console Mode 1.x wrote these, and the log goes on after an update
    secret!(["startup: exe="], r"(?i)(Startup: exe=[^\r\n]*?, args=)[^\r\n]*", "${1}[redacted]"),
    secret!(["janelas: "], r#"(?i)(Janelas: (?:trocar para|fechar) )"[^\r\n]*"#, "${1}[redacted]"),
    secret!(
        ["aplicativo personalizado", "atalho criado:", "ícone de"],
        r"(?i)((?:Aplicativo personalizado: (?:adicionado|removido)|Start: aplicativo personalizado|Atalho criado:|Início: ícone de) )[^\r\n]+",
        "${1}[redacted]"
    ),
    secret!(["dpapi:"], r"(?i)dpapi:[A-Za-z0-9+/=]+", "dpapi:[redacted]"),
    secret!(["authorization"], r"(?i)(\bauthorization[ \t]*:[ \t]*)[^\r\n]+", "${1}[redacted]"),
    // the value in double quotes, in single ones or without; an unfinished quote ends with the line
    secret!(
        ["token", "passw", "secret", "key", "\u{212a}"],
        r#"(?ix)
        (\b(?:(?:(?:access|refresh|auth|pairing|samsung|session|id)[_-]?)?token|password|passwd
            |(?:client[_-]?)?secret|(?:api|private|pairing|auth|client)[_-]?key)["']?[\ \t]*[:=][\ \t]*)
        (?: (")(?:\\[^\r\n]|[^"\\\r\n])*"? | (')(?:\\[^\r\n]|[^'\\\r\n])*'? | (?:(?:bearer|basic)[\ \t]+)?[^\s"',;&]+ )"#,
        "${1}${2}${3}[redacted]${2}${3}"
    ),
    secret!(["users", "documents and settings"], r#"(?i)\b([a-z]:[\\/]+(?:users|documents and settings)[\\/]+)[^\\/\r\n"]+"#, "${1}…"),
    secret!(
        ["…"],
        r#"(?i)(\b[a-z]:[\\/]+(?:users|documents and settings)[\\/]+…[\\/]+(?:desktop|documents|downloads|pictures|music|videos|saved games|onedrive))(?: - [^\\/\r\n"]+)?([\\/]+)[^\r\n"]+"#,
        "${1}${2}[redacted]"
    ),
];

/// Hides the Windows user name in profile paths, personal files, and anything that looks like a key or a
/// token.
pub fn redact(text: &str) -> Cow<'_, str> {
    let mut text = Cow::Borrowed(text);
    for secret in &SECRETS {
        if secret.signs.iter().any(|sign| has(&text, sign))
            && let Cow::Owned(hidden) = secret.pattern.replace_all(&text, secret.replacement)
        {
            text = Cow::Owned(hidden);
        }
    }
    text
}

/// Whether `sign`, given in lower case, is somewhere in the text, in any case of its ASCII letters.
fn has(text: &str, sign: &str) -> bool {
    text.as_bytes().windows(sign.len()).any(|part| part.eq_ignore_ascii_case(sign.as_bytes()))
}

// ───────────── the issue page ─────────────

/// Only non-personal details: app version and channel, Windows version and the UI language.
pub fn environment(app_version: &str, channel: &str, os_version: &str, architecture: &str, language: &str) -> String {
    format!("Console Mode {app_version} ({channel})\nWindows {os_version} ({architecture})\nLanguage: {language}")
}

fn percent_encode(s: &str) -> String {
    s.bytes()
        .map(|b| {
            if b.is_ascii_alphanumeric() || matches!(b, b'-' | b'_' | b'.' | b'~') { (b as char).to_string() } else { format!("%{b:02X}") }
        })
        .collect()
}

/// A new GitHub issue with a title and a body already filled in. No token or API call is involved: the
/// user reviews and submits the issue in the browser.
pub fn issue_url(repository: &str, title: &str, body: &str) -> String {
    format!("https://github.com/{repository}/issues/new?title={}&body={}", percent_encode(title), percent_encode(body))
}
