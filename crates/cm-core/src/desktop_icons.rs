//! Desktop icon positions (ported from 1.7's DesktopIconLayout). Windows can reshuffle the icons
//! when the primary display changes or a screen is disconnected (issue #30): the positions are read
//! before the session and put back after it.

use std::collections::{HashMap, HashSet};

use serde::{Deserialize, Serialize};

/// One desktop icon: the shell's parsing name (a path or a `::{CLSID}`) and where it sits.
#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
pub struct DesktopIcon {
    pub name: String,
    pub x: i32,
    pub y: i32,
}

/// The saved icons that are still on the desktop but somewhere else. Icons that were added or
/// removed during the session are left alone.
pub fn moves(saved: &[DesktopIcon], current: &[DesktopIcon]) -> Vec<DesktopIcon> {
    let now: HashMap<String, &DesktopIcon> =
        current.iter().filter(|i| !i.name.trim().is_empty()).map(|i| (i.name.to_lowercase(), i)).collect();
    let mut seen = HashSet::new();
    let mut out = Vec::new();
    for icon in saved {
        if icon.name.trim().is_empty() || !seen.insert(icon.name.to_lowercase()) {
            continue;
        }
        if now.get(&icon.name.to_lowercase()).is_some_and(|there| (there.x, there.y) != (icon.x, icon.y)) {
            out.push(icon.clone());
        }
    }
    out
}
