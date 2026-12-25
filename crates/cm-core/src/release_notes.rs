//! Reads the notes of a GitHub release.
//!
//! The body has one section per language, each opened by a fixed `## …` heading; a body without
//! language headings is English-only and shown to everyone. A hidden summary per translated
//! changelog (`<!-- summary pt-BR: first item -->`) wins over the English notes.

pub const PORTUGUESE_HEADING: &str = "## Português (Brasil)";
pub const ENGLISH_HEADING: &str = "## English (US)";
/// `<!-- summary pt-BR: first item -->`: an HTML comment, so GitHub doesn't show it.
pub const SUMMARY_PREFIX: &str = "<!-- summary ";
/// The longest item shown.
const MAX_CHARS: usize = 140;

/// First real line of the notes in `language` (a catalog code such as "pt-BR"), skipping headings and
/// list markers, or None when the release has no notes in that language.
pub fn first_line(notes: Option<&str>, language: &str) -> Option<String> {
    let notes = notes.filter(|n| !n.trim().is_empty())?;
    let notes = notes.replace("\r\n", "\n");
    let lines: Vec<&str> = notes.split('\n').collect();
    if let Some(summary) = summary(&lines, language) {
        return Some(summary);
    }

    // the release body has pt-BR and en-US sections; every other language reads the English one
    let mut english = language != "pt-BR";
    let bilingual = lines.iter().any(|l| is_heading(l, PORTUGUESE_HEADING) || is_heading(l, ENGLISH_HEADING));
    // since 1.5.0-beta.6 the body is English only (Portuguese lives in CHANGELOG.md, linked from the body),
    // so a body without language headings is shown to everyone
    if !bilingual {
        english = false;
    }

    let (wanted, other) = if english { (ENGLISH_HEADING, PORTUGUESE_HEADING) } else { (PORTUGUESE_HEADING, ENGLISH_HEADING) };
    let mut in_section = !bilingual;
    for raw in lines {
        if is_heading(raw, wanted) {
            in_section = true;
            continue;
        }
        if is_heading(raw, other) {
            in_section = false;
            continue;
        }
        if !in_section {
            continue;
        }
        let trimmed = raw.trim();
        if trimmed.is_empty() || trimmed.starts_with('#') || trimmed == "---" {
            continue;
        }
        let line = clean(trimmed);
        if !line.is_empty() {
            return Some(line);
        }
    }
    None
}

/// The hidden summary for exactly `language`, if the release has one.
fn summary(lines: &[&str], language: &str) -> Option<String> {
    let prefix = format!("{SUMMARY_PREFIX}{language}:");
    for raw in lines {
        let trimmed = raw.trim();
        if !trimmed.starts_with(&prefix) || !trimmed.ends_with("-->") {
            continue;
        }
        let line = clean(&trimmed[prefix.len()..trimmed.len() - 3]);
        if !line.is_empty() {
            return Some(line);
        }
    }
    None
}

/// Plain text for the notice: no list marker, bold or link syntax, at most 140 characters.
fn clean(text: &str) -> String {
    let t = text.trim().trim_start_matches(['-', '*', ' ']).replace("**", "");
    let line = strip_links(&t).trim().to_string();
    if line.chars().count() > MAX_CHARS { format!("{}…", line.chars().take(MAX_CHARS).collect::<String>()) } else { line }
}

/// `[text](url)` → `text`.
fn strip_links(s: &str) -> String {
    let mut out = String::with_capacity(s.len());
    let mut rest = s;
    while let Some(open) = rest.find('[') {
        let after = &rest[open + 1..];
        let link = after.find(']').and_then(|close| {
            let tail = &after[close + 1..];
            if !tail.starts_with('(') || after[..close].is_empty() {
                return None;
            }
            tail.find(')').map(|end| (close, close + 1 + end + 1))
        });
        match link {
            Some((close, used)) => {
                out.push_str(&rest[..open]);
                out.push_str(&after[..close]);
                rest = &after[used..];
            }
            None => {
                out.push_str(&rest[..=open]);
                rest = after;
            }
        }
    }
    out.push_str(rest);
    out
}

fn is_heading(line: &str, heading: &str) -> bool {
    line.trim().trim_start_matches('\u{feff}') == heading
}
