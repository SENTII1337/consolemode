//! Red Dead Redemption 2 keeps its own resolution and refresh rate, and changes the screen back to them
//! when it opens. For a session its settings file gets the mode of the console screen, and the PC's own
//! values return once the game is closed. Only those numbers are touched, digit by digit: the rest of
//! the file stays as the game wrote it.

use std::ops::Range;
use std::path::{Path, PathBuf};

use serde::{Deserialize, Serialize};

use crate::display::{Rate, same};
use crate::storage::{self, JOURNAL_LIMIT};

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Rdr2Error {
    /// The game isn't installed or never ran: nothing to do.
    Missing,
    Invalid,
    /// The game saved its settings meanwhile.
    Changed,
    Running,
    Disk(String),
}

impl std::fmt::Display for Rdr2Error {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Missing => f.write_str("sem arquivo de vídeo"),
            Self::Invalid => f.write_str("arquivo de vídeo não reconhecido"),
            Self::Changed => f.write_str("o arquivo mudou durante a gravação"),
            Self::Running => f.write_str("o jogo está aberto"),
            Self::Disk(e) => f.write_str(e),
        }
    }
}

// ── the numbers in the file ────────────────────────────────────────────────────────────────────

const ROOT: &str = "rage__fwuiSystemSettingsCollection";
const SIZE: [&str; 4] = ["screenWidth", "screenHeight", "screenWidthWindowed", "screenHeightWindowed"];
const NUMERATOR: &str = "refreshRateNumerator";
const DENOMINATOR: &str = "refreshRateDenominator";
const WINDOWED: &str = "windowed";

/// The `<video>` block: where it is, and where the digits of each known field are.
struct Video {
    span: Range<usize>,
    fields: Vec<(&'static str, u32, Range<usize>)>,
}

struct Element<'a> {
    name: &'a str,
    path: Vec<&'a str>,
    span: Range<usize>,
    value: Option<Range<usize>>,
}

/// Lists the elements of a small, well-formed XML text. None for anything this file never contains:
/// a document type, CDATA, or tags that don't match.
fn elements(xml: &str) -> Option<Vec<Element<'_>>> {
    let (mut out, mut open): (Vec<Element>, Vec<(usize, &str)>) = (Vec::new(), Vec::new());
    let mut at = 0;
    while let Some(found) = xml[at..].find('<') {
        let start = at + found;
        let rest = &xml[start..];
        if rest.starts_with("<!--") {
            at = start + rest.find("-->")? + 3;
            continue;
        }
        if rest.starts_with("<?") {
            at = start + rest.find("?>")? + 2;
            continue;
        }
        if rest.starts_with("<!") {
            return None;
        }
        let end = start + rest.find('>')? + 1;
        let tag = &xml[start + 1..end - 1];
        at = end;
        if let Some(name) = tag.strip_prefix('/') {
            let (index, opened) = open.pop()?;
            if opened != name.trim() {
                return None;
            }
            out[index].span.end = end;
            continue;
        }
        let (tag, closed) = match tag.strip_suffix('/') {
            Some(t) => (t, true),
            None => (tag, false),
        };
        let name = tag.split_whitespace().next()?;
        let value = tag.find("value=").and_then(|i| {
            let quote = tag[i + 6..].chars().next().filter(|c| matches!(c, '"' | '\''))?;
            let from = i + 7;
            Some(start + 1 + from..start + 1 + from + tag[from..].find(quote)?)
        });
        let path = open.iter().map(|(_, n)| *n).collect();
        if !closed {
            open.push((out.len(), name));
        }
        out.push(Element { name, path, span: start..end, value });
    }
    (open.is_empty() && !out.is_empty()).then_some(out)
}

impl Video {
    /// From the whole settings file, or from a backup that holds just the block.
    fn read(xml: &str, inside: &[&str]) -> Result<Self, Rdr2Error> {
        let all = elements(xml).ok_or(Rdr2Error::Invalid)?;
        let mut blocks = all.iter().filter(|e| e.name == "video" && e.path == inside);
        let (Some(block), None) = (blocks.next(), blocks.next()) else { return Err(Rdr2Error::Invalid) };
        let mut fields = Vec::new();
        for name in SIZE.into_iter().chain([NUMERATOR, DENOMINATOR, WINDOWED]) {
            let mut found = all.iter().filter(|e| e.name == name && e.path.len() == inside.len() + 1 && e.path.last() == Some(&"video"));
            let Some(field) = found.next() else {
                // some installations have no windowed size
                if name.ends_with("Windowed") {
                    continue;
                }
                return Err(Rdr2Error::Invalid);
            };
            let digits = field.value.clone().ok_or(Rdr2Error::Invalid)?;
            let number: u32 = xml[digits.clone()].parse().map_err(|_| Rdr2Error::Invalid)?;
            if found.next().is_some() || (number == 0 && name != WINDOWED) {
                return Err(Rdr2Error::Invalid);
            }
            fields.push((name, number, digits));
        }
        Ok(Self { span: block.span.clone(), fields })
    }

    fn of_file(xml: &str) -> Result<Self, Rdr2Error> {
        Self::read(xml, &[ROOT])
    }

    fn get(&self, name: &str) -> Option<u32> {
        self.fields.iter().find(|(n, ..)| *n == name).map(|(_, v, _)| *v)
    }
}

/// Puts new numbers in place of the old ones, from the back so earlier positions stay right.
fn write_fields(xml: &str, video: &Video, values: &[(&str, u32)]) -> String {
    let mut edits: Vec<(Range<usize>, u32)> = video
        .fields
        .iter()
        .filter_map(|(name, now, at)| values.iter().find(|(n, _)| n == name).filter(|(_, v)| v != now).map(|(_, v)| (at.clone(), *v)))
        .collect();
    edits.sort_by_key(|(at, _)| std::cmp::Reverse(at.start));
    let mut out = xml.to_string();
    for (at, value) in edits {
        out.replace_range(at, &value.to_string());
    }
    out
}

fn with_mode(xml: &str, width: u32, height: u32, rate: Rate) -> Result<String, Rdr2Error> {
    let video = Video::of_file(xml)?;
    if width == 0 || height == 0 || rate.numerator == 0 || rate.denominator == 0 {
        return Err(Rdr2Error::Invalid);
    }
    let mut values = vec![(SIZE[0], width), (SIZE[1], height), (SIZE[2], width), (SIZE[3], height)];
    let (n, d) = (video.get(NUMERATOR).unwrap_or(0), video.get(DENOMINATOR).unwrap_or(1));
    // the same rate written differently is left as it is
    if u64::from(n) * u64::from(rate.denominator) != u64::from(rate.numerator) * u64::from(d) {
        values.extend([(NUMERATOR, rate.numerator), (DENOMINATOR, rate.denominator)]);
    }
    Ok(write_fields(xml, &video, &values))
}

/// The file with the PC's numbers back, except those the player changed in the meantime.
fn with_original(xml: &str, original: &str, applied: Option<&str>) -> Result<String, Rdr2Error> {
    let (now, before) = (Video::of_file(xml)?, Video::read(original, &[])?);
    let applied = applied.map(|a| Video::read(a, &[])).transpose()?;
    // the first version kept only the original and always forced borderless at a whole-number rate
    let legacy = applied.is_none();
    if legacy
        && (now.get(WINDOWED) != Some(2)
            || now.get(DENOMINATOR) != Some(1)
            || now.get(SIZE[2]).is_some_and(|w| Some(w) != now.get(SIZE[0]))
            || now.get(SIZE[3]).is_some_and(|h| Some(h) != now.get(SIZE[1])))
    {
        return Ok(xml.to_string());
    }
    let ours = |name: &str| applied.as_ref().is_none_or(|a| a.get(name) == now.get(name));
    let mut values: Vec<(&str, u32)> = SIZE.into_iter().filter(|n| ours(n)).filter_map(|n| Some((n, before.get(n)?))).collect();
    // the two halves of a rate only make sense together
    if ours(NUMERATOR) && ours(DENOMINATOR) {
        values.extend([NUMERATOR, DENOMINATOR].iter().filter_map(|n| Some((*n, before.get(n)?))));
    }
    if legacy {
        values.extend(before.get(WINDOWED).map(|w| (WINDOWED, w)));
    }
    Ok(write_fields(xml, &now, &values))
}

// ── the loan ───────────────────────────────────────────────────────────────────────────────────

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
struct Backup {
    version: u32,
    #[serde(default)]
    applied_video: Option<String>,
    settings_path: String,
    original_video: String,
    #[serde(default)]
    restore_requested: bool,
}

pub struct Rdr2Sync {
    settings: PathBuf,
    backup: PathBuf,
}

impl Rdr2Sync {
    /// `documents`: the user's Documents folder, wherever Windows keeps it.
    pub fn new(documents: &Path, data: &Path) -> Self {
        Self {
            settings: documents.join(r"Rockstar Games\Red Dead Redemption 2\Settings\system.xml"),
            backup: data.join("rdr2_video_backup.json"),
        }
    }

    pub fn pending(&self) -> bool {
        self.backup.exists()
    }

    fn read_settings(&self) -> Result<String, Rdr2Error> {
        match std::fs::metadata(&self.settings) {
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Err(Rdr2Error::Missing),
            Err(e) => Err(Rdr2Error::Disk(e.to_string())),
            Ok(m) if m.len() > JOURNAL_LIMIT => Err(Rdr2Error::Invalid),
            // kept exactly, a byte order mark included; anything but UTF-8 is refused rather than rewritten
            Ok(_) => std::fs::read_to_string(&self.settings)
                .map_err(|e| if e.kind() == std::io::ErrorKind::InvalidData { Rdr2Error::Invalid } else { Rdr2Error::Disk(e.to_string()) }),
        }
    }

    fn replace(&self, expected: &str, next: &str, running: &dyn Fn() -> bool) -> Result<(), Rdr2Error> {
        if self.read_settings()? != expected {
            return Err(Rdr2Error::Changed);
        }
        if running() {
            return Err(Rdr2Error::Running);
        }
        storage::write(&self.settings, next.as_bytes(), true).map_err(|e| Rdr2Error::Disk(e.to_string()))
    }

    fn save(&self, backup: &Backup, first: bool) -> Result<(), Rdr2Error> {
        let text = serde_json::to_string_pretty(backup).map_err(|e| Rdr2Error::Disk(e.to_string()))?;
        let written = if first {
            storage::write_new(&self.backup, text.as_bytes(), true)
        } else {
            storage::write_state(&self.backup, &text, JOURNAL_LIMIT)
        };
        written.map_err(|e| Rdr2Error::Disk(e.to_string()))
    }

    /// Gives the game the console screen's mode. False when it already had it.
    pub fn prepare(&self, width: u32, height: u32, rate: Rate, running: &dyn Fn() -> bool) -> Result<bool, Rdr2Error> {
        if running() {
            return Err(Rdr2Error::Running);
        }
        if self.pending() {
            return Err(Rdr2Error::Invalid);
        }
        let current = self.read_settings()?;
        let next = with_mode(&current, width, height, rate)?;
        if next == current {
            return Ok(false);
        }
        let block = |xml: &str| Video::of_file(xml).map(|v| xml[v.span].to_string());
        let mut backup = Backup {
            version: 2,
            applied_video: Some(block(&next)?),
            settings_path: self.settings.to_string_lossy().into_owned(),
            original_video: block(&current)?,
            restore_requested: false,
        };
        self.save(&backup, true)?;
        self.replace(&current, &next, running).inspect_err(|e| {
            // nothing was written: what is there now belongs to the player, even if it looks like ours
            if !matches!(e, Rdr2Error::Disk(_)) {
                backup.applied_video = Some(backup.original_video.clone());
            }
            backup.restore_requested = true;
            let _ = self.save(&backup, false);
        })?;
        Ok(true)
    }

    /// Puts the PC's values back. False: the game is open, so it has to be tried again later.
    pub fn restore(&self, running: &dyn Fn() -> bool) -> Result<bool, Rdr2Error> {
        let text = match storage::read_text(&self.backup, JOURNAL_LIMIT) {
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => return Ok(true),
            other => other.map_err(|e| Rdr2Error::Disk(e.to_string()))?,
        };
        let mut backup: Backup = serde_json::from_str(&text).map_err(|_| Rdr2Error::Invalid)?;
        // a journal for another file must never become a write to this one
        if !matches!(backup.version, 1 | 2) || !same(&backup.settings_path, &self.settings.to_string_lossy()) {
            return Err(Rdr2Error::Invalid);
        }
        if backup.version == 1 {
            backup.applied_video = None;
        } else if backup.applied_video.is_none() {
            return Err(Rdr2Error::Invalid);
        }
        if !backup.restore_requested {
            backup.restore_requested = true;
            self.save(&backup, false)?;
        }
        if running() {
            return Ok(false);
        }
        let current = self.read_settings()?;
        let next = with_original(&current, &backup.original_video, backup.applied_video.as_deref())?;
        if next != current {
            self.replace(&current, &next, running)?;
        }
        storage::remove(&self.backup).map_err(|e| Rdr2Error::Disk(e.to_string()))?;
        Ok(true)
    }
}
