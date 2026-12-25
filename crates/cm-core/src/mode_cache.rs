//! The modes each screen offered the last time it was on, so that a TV can be set up while it is off.
//! `monitor_modes_cache.json`, shared with 1.7.

use std::collections::BTreeMap;
use std::io;
use std::path::Path;

use serde_json::{Value, json};

use crate::display::{Mode, same};
use crate::storage;

pub const FILE: &str = "monitor_modes_cache.json";
const LIMIT: u64 = 8 * 1024 * 1024;

pub type Remembered = BTreeMap<String, Vec<Mode>>;

fn mode(value: &Value) -> Option<Mode> {
    let object = value.as_object()?;
    let number = |name: &str| {
        object
            .iter()
            .find(|(k, _)| k.eq_ignore_ascii_case(name))
            .and_then(|(_, v)| v.as_u64())
            .and_then(|n| u32::try_from(n).ok())
            .filter(|n| *n > 0)
    };
    Some(Mode { width: number("width")?, height: number("height")?, frequency: number("frequency")?, exact_rate: None })
}

fn tidy(modes: impl IntoIterator<Item = Mode>) -> Vec<Mode> {
    let mut list: Vec<Mode> =
        modes.into_iter().filter(|m| m.width > 0 && m.height > 0 && m.frequency > 0).map(|m| Mode { exact_rate: None, ..m }).collect();
    list.sort_by_key(|m| (m.width, m.height, m.frequency));
    list.dedup();
    list
}

/// What is remembered. A damaged file counts as empty: turning the screen on fills it again.
pub fn read(path: &Path) -> Remembered {
    let all: Option<Value> = storage::read_text(path, LIMIT).ok().and_then(|text| serde_json::from_str(&text).ok());
    let entries = all.as_ref().and_then(Value::as_object).into_iter().flatten();
    entries.filter_map(|(key, list)| Some((key.clone(), tidy(list.as_array()?.iter().filter_map(mode))))).collect()
}

pub fn find<'a>(all: &'a Remembered, key: &str) -> &'a [Mode] {
    all.iter().find(|(k, _)| same(k, key)).map_or(&[], |(_, modes)| modes)
}

pub fn remember(path: &Path, key: &str, modes: &[Mode]) -> io::Result<()> {
    let modes = tidy(modes.iter().copied());
    let mut all = read(path);
    if modes.is_empty() || find(&all, key) == modes {
        return Ok(());
    }
    all.retain(|k, _| !same(k, key));
    all.insert(key.into(), modes);
    let file: serde_json::Map<String, Value> = all
        .into_iter()
        .map(|(key, modes)| {
            (key, modes.iter().map(|m| json!({ "width": m.width, "height": m.height, "frequency": m.frequency })).collect())
        })
        .collect();
    storage::write(path, serde_json::to_string_pretty(&file)?.as_bytes(), false)
}
