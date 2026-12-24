//! The plain-text diagnostic report people paste into an issue (1.7 DiagnosticsReport.cs and
//! FeedbackService.cs). English on purpose (it is read by whoever answers the issue) and redacted: no
//! user name in paths, no secrets. Pure formatting; gathering what goes in it is cm-app's `report.rs`.
//! Nothing here sends anything anywhere: the report goes to the clipboard and to a file, and the issue
//! page opens in the browser for the user to review and submit.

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
    section(&mut out, &format!("Log (last {LOG_LINES} lines)"), data.log.as_ref().map(|l| l[l.len().saturating_sub(LOG_LINES)..].to_vec()));
    redact(&format!("{}\n", out.trim_end()))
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

/// Hides the Windows user name in profile paths and anything that looks like a key or token.
pub fn redact(text: &str) -> String {
    use std::sync::LazyLock;
    fn pattern(text: &str) -> Regex {
        Regex::new(text).expect("valid pattern")
    }
    static PEM: LazyLock<Regex> = LazyLock::new(|| pattern(r"(?s)-----BEGIN [A-Z ]+-----.*?(?:-----END [A-Z ]+-----|$)"));
    static DPAPI: LazyLock<Regex> = LazyLock::new(|| pattern(r"dpapi:[A-Za-z0-9+/=]+"));
    static NAMED: LazyLock<Regex> = LazyLock::new(|| {
        pattern(
            r#"(?i)\b(token|accesstoken|password|passwd|secret|api[_-]?key|private[_-]?key|pairing[_-]?key|auth[_-]?key|authorization)("?\s*[:=]\s*"?)(?:bearer\s+)?[^\s",;]+"#,
        )
    });
    static USER: LazyLock<Regex> = LazyLock::new(|| pattern(r#"(?i)\b([a-z]:[\\/]+(?:users|documents and settings)[\\/]+)[^\\/\r\n"']+"#));
    let text = PEM.replace_all(text, "[redacted key]");
    let text = DPAPI.replace_all(&text, "dpapi:[redacted]");
    let text = NAMED.replace_all(&text, "${1}${2}[redacted]");
    USER.replace_all(&text, "${1}…").into_owned()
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
