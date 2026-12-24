//! The desktop before a session and the way back to it: a complete snapshot, how far the current
//! desktop is from it, and the steps that close the gap without ever leaving the PC without a screen.

use std::time::Duration;

use serde::{Deserialize, Serialize};

use crate::display::{LayoutEntry, Mode, Screen, contains, format_layout, parse_layout, same};
use crate::game_screen::{Displays, apply_mode, unique, unique_by};
use crate::log;
use crate::waiting::{Looks, Requests, Time};

pub const DISCONNECT: &str = "disconnect";
pub const CURTAIN: &str = "blackCurtain";
pub const TURN_OFF: &str = "turnOff";

/// What the session was about to change, so the way back can tell its own changes from the user's.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct RestoreContext {
    pub original_primary: String,
    /// The console screen was off before the session, so it goes off again.
    pub focus_was_inactive: bool,
    pub focus_monitor: String,
    pub hide_monitors: Vec<String>,
    pub hide_strategy: String,
}

/// The saved desktop with its context, kept together in the session journal.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct SavedDesktop {
    pub layout: String,
    pub count: usize,
    pub context: RestoreContext,
}

impl SavedDesktop {
    /// From the two files older versions kept it in.
    pub fn from_parts(layout: String, context: RestoreContext) -> Option<Self> {
        let count = parse_layout(&layout)?.len();
        Some(Self { layout, count, context })
    }

    /// The screens to go back to. None when the record is damaged or incomplete.
    pub fn entries(&self) -> Option<Vec<LayoutEntry>> {
        if self.context.original_primary.is_empty() || self.context.hide_monitors.iter().any(|h| h.trim().is_empty()) {
            return None;
        }
        let entries = parse_layout(&self.layout)?;
        let primary = entries.iter().find(|e| same(&e.name, &self.context.original_primary))?;
        (entries.len() == self.count && primary.is_active()).then_some(entries)
    }
}

/// Records the desktop. None while Windows' picture of it is incomplete or contradictory; the caller
/// tries again, and no session starts without it.
pub fn capture(screens: &[Screen], focus: &str, hide: &[String], hide_strategy: &str) -> Option<SavedDesktop> {
    let mut primaries = screens.iter().filter(|s| s.active && s.primary);
    let primary = primaries.next()?;
    let distinct = |key: &dyn Fn(&Screen) -> String| {
        let keys: std::collections::HashSet<String> = screens.iter().map(|s| key(s).to_lowercase()).collect();
        keys.len() == screens.len()
    };
    if primaries.next().is_some() || !distinct(&|s| s.name.clone()) || !distinct(&Screen::stable_id) {
        return None;
    }
    let mut entries = Vec::with_capacity(screens.len());
    for s in screens {
        if s.name.trim().is_empty() {
            return None;
        }
        let mut entry = if s.active {
            s.layout.clone().filter(LayoutEntry::is_active)?
        } else {
            LayoutEntry { name: s.name.clone(), monitor_id: s.monitor_id.clone(), serial: s.serial.clone(), ..Default::default() }
        };
        // Some drivers give no registry key. Their device path is still safer than a display number,
        // which Windows is most likely to hand to another screen while a TV wakes up.
        entry.device_path = if entry.monitor_id.trim().is_empty() { s.device_path.clone() } else { String::new() };
        entries.push(entry);
    }
    Some(SavedDesktop {
        layout: format_layout(&entries),
        count: entries.len(),
        context: RestoreContext {
            original_primary: primary.name.clone(),
            focus_was_inactive: !screens.iter().any(|s| s.active && s.matches(focus)),
            focus_monitor: unique(screens, focus).map_or_else(|| focus.to_string(), |s| s.name.clone()),
            hide_monitors: hide.iter().map(|h| unique(screens, h).map_or_else(|| h.clone(), |s| s.name.clone())).collect(),
            hide_strategy: hide_strategy.to_string(),
        },
    })
}

/// How far the current desktop is from the saved one.
#[derive(Clone, Debug, Default)]
pub struct RestorePlan {
    /// Screens that were on, by the name they have now.
    pub active: Vec<(String, LayoutEntry)>,
    /// Saved screens that can't be told apart or aren't connected.
    pub missing: Vec<String>,
    pub enable: Vec<String>,
    pub power_on: Vec<String>,
    pub disable: Vec<String>,
    pub wrong_modes: Vec<String>,
    /// Stable id and exact mode of screens whose rate was rounded on the way.
    pub wrong_rates: Vec<(String, Mode)>,
    pub misplaced: Vec<String>,
    pub primary: Option<String>,
    pub primary_restored: bool,
    pub can_extend_all: bool,
}

impl RestorePlan {
    pub fn ready(&self) -> bool {
        !self.active.is_empty() && self.missing.is_empty() && self.enable.is_empty()
    }
    /// Only take screens away once everything that was there is back.
    pub fn can_detach(&self) -> bool {
        self.ready() && self.primary_restored && !self.disable.is_empty()
    }
    pub fn complete(&self) -> bool {
        self.ready()
            && self.primary_restored
            && self.disable.is_empty()
            && self.wrong_modes.is_empty()
            && self.wrong_rates.is_empty()
            && self.misplaced.is_empty()
    }

    pub fn create(saved: &[LayoutEntry], context: &RestoreContext, screens: &[Screen]) -> Self {
        let mut plan = Self { primary_restored: true, ..Self::default() };
        let mut known: Vec<String> = Vec::new();
        for spec in saved {
            let is_it = |s: &Screen| {
                if !spec.monitor_id.trim().is_empty() {
                    same(&s.monitor_id, &spec.monitor_id)
                } else if !spec.device_path.trim().is_empty() {
                    same(&s.device_path, &spec.device_path)
                } else {
                    same(&s.name, &spec.name)
                }
            };
            let Some(screen) = unique_by(screens, is_it) else {
                if spec.is_active() || screens.iter().any(is_it) {
                    plan.missing.push(spec.name.clone());
                }
                continue;
            };
            if contains(&known, &screen.name) {
                plan.missing.push(spec.name.clone());
                continue;
            }
            known.push(screen.name.clone());
            if !spec.is_active() {
                if screen.active {
                    plan.disable.push(screen.name.clone());
                }
                continue;
            }
            plan.active.push((screen.name.clone(), spec.clone()));
            if context.hide_strategy == TURN_OFF && contains(&context.hide_monitors, &spec.name) {
                plan.power_on.push(screen.name.clone());
            }
            if same(&spec.name, &context.original_primary) {
                plan.primary = Some(screen.name.clone());
                plan.primary_restored = screen.primary;
            }
            let Some(now) = screen.layout.as_ref().filter(|_| screen.is_running()) else {
                plan.enable.push(screen.name.clone());
                continue;
            };
            let wanted = Mode { exact_rate: None, frequency: if spec.exact_rate.is_some() { 0 } else { spec.frequency }, ..spec.mode() };
            if !wanted.fits(&now.mode(), true) || spec.orientation.is_some_and(|o| now.orientation != Some(o)) {
                plan.wrong_modes.push(screen.name.clone());
            } else if spec.exact_rate.is_some_and(|r| !r.equivalent(now.exact_rate)) {
                plan.wrong_rates.push((screen.stable_id(), spec.mode()));
            }
            if spec.position.is_some() && spec.position != now.position {
                plan.misplaced.push(screen.name.clone());
            }
        }
        if !context.original_primary.trim().is_empty() && plan.primary.is_none() && !contains(&plan.missing, &context.original_primary) {
            plan.missing.push(context.original_primary.clone());
        }
        // A sleeping TV may have had no section at all in the backup. Then the saved focus is its
        // stable id; a reused display number is not enough to turn a screen off.
        let focus = &context.focus_monitor;
        if context.focus_was_inactive && !focus.is_empty() && !saved.iter().any(|e| same(&e.name, focus)) {
            let is_tv = |s: &Screen| same(&s.stable_id(), focus) && !same(&s.name, focus);
            match unique_by(screens, is_tv) {
                None if screens.iter().any(is_tv) => plan.missing.push(focus.clone()),
                Some(tv) if tv.active && !contains(&known, &tv.name) => plan.disable.push(tv.name.clone()),
                _ => {}
            }
        }
        // Extending turns every screen on, also ones this session never touched. Only when that is the whole job.
        plan.can_extend_all = plan.missing.is_empty()
            && !plan.enable.is_empty()
            && screens.iter().any(|s| !s.active)
            && screens.iter().all(|s| s.active || contains(&plan.enable, &s.name));
        plan
    }
}

/// The result of a restore, with what is still different from the saved desktop (for the log and details).
#[derive(Clone, Debug, Default)]
pub struct RestoreReport {
    pub complete: bool,
    pub issues: Vec<String>,
}

/// Puts the saved desktop back. Identities are read again after every change: an unplugged screen must
/// never be replaced by the one that inherited its number. The console screen stays on until everything
/// that was on before is back. `time` should be one that nothing calls off.
pub fn restore(d: &dyn Displays, saved: &[LayoutEntry], context: &RestoreContext, time: &dyn Time) -> RestoreReport {
    let read = || RestorePlan::create(saved, context, &d.screens());
    let wait_for = |done: &dyn Fn(&RestorePlan) -> bool, limit: u64| wait_for(time, &read, done, Duration::from_millis(limit));
    let mut plan = read();
    if !plan.power_on.is_empty() {
        for name in &plan.power_on {
            d.set_power(name, true);
        }
        // one that left the desktop while it slept comes back by itself
        plan = wait_for(&RestorePlan::ready, 300);
    }
    plan = turn_on(d, time, &read, plan);
    if plan.ready() {
        plan = restore_primary(d, time, &read, plan);
        plan = detach_extras(d, time, &read, plan);
    }
    // Positions and modes go back together. A driver may round a video rate or bring a screen back
    // when it applies the layout, so this is checked and repeated.
    for attempt in 1..=3 {
        if !plan.ready() || (plan.misplaced.is_empty() && plan.wrong_modes.is_empty()) {
            break;
        }
        let code = d.load_layout(&plan.active);
        plan = settle(time, &read, false);
        if !plan.wrong_modes.is_empty() || !plan.misplaced.is_empty() {
            log!("Restore: modo ou posição fora do backup (tentativa {attempt}/3, código {code})");
        }
    }
    if plan.ready() && !plan.disable.is_empty() {
        plan = restore_primary(d, time, &read, plan);
        plan = detach_extras(d, time, &read, plan);
    }
    if plan.ready() && !plan.misplaced.is_empty() {
        let positions: Vec<_> = plan.active.iter().filter_map(|(n, e)| Some((n.clone(), e.position?))).collect();
        log!("Restore: posições acertadas por CCD => {}", d.set_positions(&positions));
        plan = settle(time, &read, true);
    }
    plan = restore_primary(d, time, &read, plan);
    // The layout call rounds the refresh rate; only the remaining differences are corrected.
    for (id, _) in plan.wrong_rates.clone() {
        plan = read();
        let Some((_, mode)) = plan.wrong_rates.iter().find(|(i, _)| *i == id).cloned().filter(|_| plan.ready()) else { continue };
        if !matches!(apply_mode(d, &id, &mode, true, None, time), Ok(Some(_))) {
            log!("Restore: frequência não confirmada em {}", mode.key());
        }
        plan = read();
    }
    let mut issues = Vec::new();
    if !plan.ready() {
        let pending: Vec<&str> = plan.missing.iter().chain(&plan.enable).map(String::as_str).collect();
        issues.push(format!("nem todas as telas voltaram; a tela de jogo continua ligada. Pendentes: {}", pending.join(", ")));
    } else {
        if !plan.primary_restored {
            issues.push(format!("tela principal não confirmada em {}", plan.primary.as_deref().unwrap_or("?")));
        }
        if !plan.disable.is_empty() {
            issues.push(format!("não foi possível desconectar {}", plan.disable.join(", ")));
        }
        if !plan.misplaced.is_empty() {
            issues.push(format!("posição diferente do backup: {}", plan.misplaced.join(", ")));
        }
        if !plan.wrong_modes.is_empty() {
            issues.push(format!("modo ou rotação diferente do backup: {}", plan.wrong_modes.join(", ")));
        }
        if !plan.wrong_rates.is_empty() {
            issues.push(format!("frequência diferente do backup em {} tela(s)", plan.wrong_rates.len()));
        }
    }
    let complete = plan.complete();
    if complete {
        log!("Restore: concluído com sucesso");
    } else {
        log!("Restore: problemas: {}", issues.join(" | "));
    }
    RestoreReport { complete, issues }
}

fn wait_for(time: &dyn Time, read: &dyn Fn() -> RestorePlan, done: &dyn Fn(&RestorePlan) -> bool, limit: Duration) -> RestorePlan {
    let mut looks = Looks::new(time, limit);
    loop {
        let plan = read();
        if done(&plan) || looks.again() != Ok(true) {
            return plan;
        }
    }
}

/// Reads the plan until a layout change shows. A driver that brings back every screen, but in another
/// layout, isn't waited for as long as one that is still busy with the screens.
fn settle(time: &dyn Time, read: &dyn Fn() -> RestorePlan, positions_only: bool) -> RestorePlan {
    let settled = time.now() + Duration::from_millis(if positions_only { 600 } else { 800 });
    let limit = Duration::from_millis(if positions_only { 600 } else { 3300 });
    let applied = |p: &RestorePlan| p.misplaced.is_empty() && (positions_only || p.wrong_modes.is_empty());
    wait_for(time, read, &|p| p.ready() && (applied(p) || time.now() >= settled), limit)
}

/// How long one step of the way back is tried for.
const STEP: Duration = Duration::from_secs(13);

/// Turns on what was on before. A screen that isn't there yet, such as one in deep sleep, is waited for.
fn turn_on(d: &dyn Displays, time: &dyn Time, read: &dyn Fn() -> RestorePlan, mut plan: RestorePlan) -> RestorePlan {
    let until = time.now() + STEP;
    let mut requests = Requests::new(time, Duration::from_secs(5));
    while !plan.ready() && time.now() < until {
        let wanted = plan.enable.clone();
        let code = match requests.made {
            // whoever is asked can't turn on what isn't there; one that comes back later is noticed
            0 if wanted.is_empty() => 0,
            _ if wanted.is_empty() => break,
            0 => d.enable(&wanted),
            n if n % 2 == 0 && plan.can_extend_all => d.extend_all(),
            _ => {
                let one = |name: &String| if contains(&read().enable, name) { d.enable(std::slice::from_ref(name)) } else { 0 };
                wanted.iter().map(one).fold(0, |all, code| if all == 0 { code } else { all })
            }
        };
        // one that comes back while the others turn on is still off, and has to be asked for too
        let another = |p: &RestorePlan| p.enable.iter().any(|name| !contains(&wanted, name));
        plan = wait_for(time, read, &|p| p.ready() || another(p), requests.answered(code));
    }
    plan
}

fn restore_primary(d: &dyn Displays, time: &dyn Time, read: &dyn Fn() -> RestorePlan, mut plan: RestorePlan) -> RestorePlan {
    let until = time.now() + STEP;
    let mut requests = Requests::new(time, Duration::from_secs(4));
    while plan.ready() && !plan.primary_restored && time.now() < until {
        let Some(mut name) = plan.primary.clone() else { break };
        if requests.made == 1 {
            // the driver may refuse a main screen in another mode: give it its own back first
            if let Some((_, entry)) = plan.active.iter().find(|(n, _)| *n == name) {
                let entry = LayoutEntry { position: None, orientation: None, exact_rate: None, ..entry.clone() };
                let code = d.load_layout(&[(name.clone(), entry)]);
                if code != 0 {
                    log!("Telas: restaurar modo do primário {name} => {code}");
                }
            }
            plan = read();
            match plan.primary.clone().filter(|_| plan.ready() && !plan.primary_restored) {
                Some(n) => name = n,
                None => break,
            }
        }
        let wait = requests.answered(d.set_primary(&name));
        plan = wait_for(time, read, &|p| p.ready() && p.primary_restored, wait);
    }
    plan
}

fn detach_extras(d: &dyn Displays, time: &dyn Time, read: &dyn Fn() -> RestorePlan, mut plan: RestorePlan) -> RestorePlan {
    let until = time.now() + STEP;
    let mut requests = Requests::new(time, Duration::from_secs(4));
    while plan.can_detach() && time.now() < until {
        let mut code = 0;
        if requests.made == 0 {
            code = d.disable(&plan.disable);
        } else {
            for name in plan.disable.clone() {
                let now = read();
                if !now.can_detach() || !contains(&now.disable, &name) {
                    break;
                }
                let answer = d.detach(&name);
                log!("Restore: desconectar {name} por CCD => {answer}");
                code = if code == 0 { answer } else { code };
            }
        }
        plan = wait_for(time, read, &|p| p.ready() && p.disable.is_empty(), requests.answered(code));
    }
    plan
}
