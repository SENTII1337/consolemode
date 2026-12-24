//! Sound outputs: which one a session uses, who changed each Windows role last, and when a TV's
//! output shows up late. Pure rules: the Core Audio calls are `cm_platform::audio`.

use std::time::Duration;

use serde::{Deserialize, Serialize};

use crate::display::same;

/// Windows' three default outputs, by endpoint id. None: unknown, or "leave this one alone".
#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Roles {
    pub console: Option<String>,
    pub multimedia: Option<String>,
    pub communications: Option<String>,
}

pub const ROLE_COUNT: usize = 3;

fn met(target: Option<&str>, current: Option<&str>) -> bool {
    target.is_none_or(|t| current.is_some_and(|c| same(t, c)))
}

fn text(id: &Option<String>) -> Option<&str> {
    id.as_deref().filter(|s| !s.trim().is_empty())
}

impl Roles {
    pub fn all(id: &str) -> Self {
        Self { console: Some(id.into()), multimedia: Some(id.into()), communications: Some(id.into()) }
    }

    pub fn get(&self, role: usize) -> Option<&str> {
        text(match role {
            0 => &self.console,
            1 => &self.multimedia,
            _ => &self.communications,
        })
    }

    fn build(mut role: impl FnMut(usize) -> Option<String>) -> Self {
        Self { console: role(0), multimedia: role(1), communications: role(2) }
    }

    pub fn is_empty(&self) -> bool {
        (0..ROLE_COUNT).all(|r| self.get(r).is_none())
    }
    pub fn is_complete(&self) -> bool {
        (0..ROLE_COUNT).all(|r| self.get(r).is_some())
    }

    /// What to put back. A role the user moved to another connected output during the session is left
    /// alone; one that Windows moved because an output went away is restored.
    pub fn restore_targets(&self, session: Option<&Roles>, current: Option<&Inventory>, pending: Option<&Roles>) -> Roles {
        let (Some(session), Some(now)) = (session, current) else { return self.clone() };
        Self::build(|r| {
            let original = self.get(r)?;
            let deliberate = match (session.get(r), now.roles.get(r)) {
                (Some(expected), Some(actual)) => {
                    !same(expected, actual)
                        && !same(original, actual)
                        && !pending.and_then(|p| p.get(r)).is_some_and(|p| same(p, actual))
                        && now.is_active(expected)
                        && now.is_active(actual)
                }
                _ => false,
            };
            (!deliberate).then(|| original.to_string())
        })
    }

    /// Only the roles there is a way back for.
    pub fn restrict_to(&self, backup: &Roles) -> Roles {
        self.filter(|r, _| backup.get(r).is_some())
    }

    pub fn filter(&self, keep: impl Fn(usize, &str) -> bool) -> Roles {
        Self::build(|r| self.get(r).filter(|id| keep(r, id)).map(str::to_string))
    }

    /// Takes over the roles this app asked for and Windows confirmed. A different output seen during a
    /// failed switch may be the user's own choice, so it isn't claimed.
    pub fn with_confirmed(&self, requested: &Roles, observed: &Roles) -> Result<Roles, String> {
        for r in 0..ROLE_COUNT {
            if requested.get(r).is_some() && observed.get(r).is_none() {
                return Err("não foi possível verificar a troca anterior".into());
            }
        }
        Ok(Self::build(|r| match requested.get(r) {
            Some(wanted) if met(Some(wanted), observed.get(r)) => Some(wanted.to_string()),
            _ => self.get(r).map(str::to_string),
        }))
    }
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Endpoint {
    pub id: String,
    pub name: String,
    pub adapter: String,
    pub active: bool,
}

/// One output as the pickers show it. `id` is the friendly id kept in the settings: it survives the
/// endpoint ids Windows recreates with every driver update.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Output {
    pub id: String,
    pub name: String,
    pub endpoint: String,
    pub is_default: bool,
    pub active: bool,
}

/// The outputs of the PC at one moment.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Inventory {
    pub outputs: Vec<Output>,
    pub roles: Roles,
    /// Every connected endpoint, also the ones the pickers group under one name.
    active: Vec<String>,
}

impl Inventory {
    pub fn new(roles: Roles, endpoints: Vec<Endpoint>) -> Self {
        let mut outputs: Vec<Output> = Vec::new();
        let mut active = Vec::new();
        for e in endpoints {
            if e.active {
                active.push(e.id.clone());
            }
            let output = Output {
                id: friendly_id(&e.adapter, &e.name),
                name: display_name(&e.name, &e.adapter),
                is_default: roles.get(0).is_some_and(|d| same(d, &e.id)),
                endpoint: e.id,
                active: e.active,
            };
            match outputs.iter_mut().find(|o| same(&o.id, &output.id)) {
                Some(known) if known.is_default || (!output.is_default && (known.active || !output.active)) => {}
                Some(known) => *known = output,
                None => outputs.push(output),
            }
        }
        outputs.sort_by(|a, b| b.active.cmp(&a.active).then_with(|| a.name.to_lowercase().cmp(&b.name.to_lowercase())));
        Self { outputs, roles, active }
    }

    pub fn is_active(&self, endpoint: &str) -> bool {
        self.active.iter().any(|a| same(a, endpoint))
    }
    pub fn find(&self, friendly_id: &str) -> Option<&Output> {
        self.outputs.iter().find(|o| same(&o.id, friendly_id))
    }
    pub fn by_endpoint(&self, endpoint: &str) -> Option<&Output> {
        self.outputs.iter().find(|o| same(&o.endpoint, endpoint))
    }
    pub fn default_output(&self) -> Option<&Output> {
        self.outputs.iter().find(|o| o.is_default)
    }
}

const SEPARATOR: &str = r"\Device\";
const SUFFIX: &str = r"\Render";

pub fn friendly_id(adapter: &str, name: &str) -> String {
    format!("{adapter}{SEPARATOR}{name}{SUFFIX}")
}

/// "LG TV (NVIDIA High Definition Audio)".
pub fn display_name(name: &str, adapter: &str) -> String {
    if name.trim().is_empty() {
        adapter.to_string()
    } else if !adapter.trim().is_empty() && adapter != name {
        format!("{name} ({adapter})")
    } else {
        name.to_string()
    }
}

/// The name for a saved output that may not be connected now, without showing its raw id.
pub fn saved_name(outputs: &[Output], id: &str, previous: &str) -> String {
    if id.trim().is_empty() {
        return String::new();
    }
    if let Some(known) = outputs.iter().find(|o| same(&o.id, id)) {
        return known.name.clone();
    }
    match id.strip_suffix(SUFFIX).and_then(|s| s.split_once(SEPARATOR)).filter(|(_, n)| !n.is_empty()) {
        Some((adapter, name)) => display_name(name, adapter),
        None if previous.trim().is_empty() => id.to_string(),
        None => previous.to_string(),
    }
}

/// Whether an output is the sound of a given screen ("LG TV" and "LG TV (NVIDIA …)").
pub fn belongs_to_screen(output: &str, screen: &str) -> bool {
    let (output, screen) = (output.trim().to_lowercase(), screen.trim().to_lowercase());
    if screen.chars().count() < 3 || ["generic", "genérico", "pnp"].iter().any(|g| screen.contains(g)) {
        return false;
    }
    output == screen || output.starts_with(&format!("{screen} ("))
}

/// A controller's own speaker. It often appears before the TV's sound and is never picked on its own.
pub fn is_controller_output(name: &str) -> bool {
    let n = name.to_lowercase();
    ["dualsense", "dualshock", "wireless controller"].iter().any(|c| n.contains(c)) || (n.contains("xbox") && n.contains("controller"))
}

/// Waits for the session's output: a chosen one that is still off, or whatever new output the console
/// screen brings. A TV may announce its sound many seconds after its picture.
pub struct AudioWatch {
    target: Option<String>,
    hint: String,
    screen: String,
    started: Duration,
    initial: Vec<String>,
    next: Duration,
    failures: u32,
    complete: bool,
}

/// After this long, automatic mode also accepts the console screen's output if it was there all along.
pub const FALLBACK_AFTER: Duration = Duration::from_secs(10);

/// What one look at the outputs decided.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum WatchStep {
    Waiting,
    /// Switch to this output, then call [`AudioWatch::done`].
    Switch(Output),
    /// The right output is already the default.
    Found(Output),
}

impl AudioWatch {
    /// None when there is nothing to wait for. `before`: the outputs right before the session; without
    /// a reading, a new output can't be told from an old one.
    pub fn new(before: Option<&Inventory>, auto: bool, target: &str, hint: &str, screen: &str, now: Duration) -> Option<Self> {
        let before = before?;
        if !auto && target.trim().is_empty() {
            return None;
        }
        Some(Self {
            target: (!auto).then(|| target.to_string()),
            hint: hint.into(),
            screen: screen.into(),
            started: now,
            next: now,
            initial: before.outputs.iter().filter(|o| o.active).map(|o| o.id.clone()).collect(),
            failures: 0,
            complete: false,
        })
    }

    pub fn complete(&self) -> bool {
        self.complete
    }
    pub fn due(&self, now: Duration) -> bool {
        !self.complete && now >= self.next
    }
    /// How long until the next look is due.
    pub fn due_in(&self, now: Duration) -> Duration {
        self.next.saturating_sub(now)
    }

    /// Looks again right away: Windows announced an audio device change.
    pub fn device_changed(&mut self, now: Duration) {
        if self.failures < 3 {
            self.next = self.next.min(now);
        }
    }

    pub fn step(&mut self, now: Duration, current: Option<&Inventory>) -> WatchStep {
        if !self.due(now) {
            return WatchStep::Waiting;
        }
        let fallback = now.saturating_sub(self.started) >= FALLBACK_AFTER;
        self.next = now + Duration::from_secs(if fallback { 8 } else { 3 });
        let Some(current) = current else { return WatchStep::Waiting };
        let output = match &self.target {
            Some(id) => current.find(id).filter(|o| o.active),
            None => self.pick(current, fallback),
        };
        match output {
            None => WatchStep::Waiting,
            Some(o) if self.target.is_none() && o.is_default => {
                self.complete = true;
                WatchStep::Found(o.clone())
            }
            Some(o) => WatchStep::Switch(o.clone()),
        }
    }

    /// Whether the switch worked. After three failures the watch backs off instead of insisting.
    pub fn done(&mut self, now: Duration, switched: bool) {
        if switched {
            self.complete = true;
            return;
        }
        self.failures += 1;
        if self.failures >= 3 {
            self.next = now + Duration::from_secs(30);
        }
    }

    fn pick<'a>(&self, current: &'a Inventory, fallback: bool) -> Option<&'a Output> {
        let usable = || current.outputs.iter().filter(|o| o.active && !is_controller_output(&o.name));
        let known = |o: &Output| self.initial.iter().any(|i| same(i, &o.id));
        let mut best: Option<(u32, &Output)> = None;
        for output in usable().filter(|o| !known(o)) {
            let score = score(&output.name, &self.hint, &self.screen);
            if best.is_none_or(|(s, _)| score > s) {
                best = Some((score, output));
            }
        }
        best.map(|(_, o)| o).or_else(|| usable().find(|o| fallback && known(o) && belongs_to_screen(&o.name, &self.screen)))
    }
}

fn score(name: &str, hint: &str, screen: &str) -> u32 {
    let name = name.to_lowercase();
    let words = |s: &str, weight: u32| {
        s.to_lowercase().split([' ', '/', '\\']).filter(|w| w.chars().count() >= 3 && name.contains(w)).count() as u32 * weight
    };
    let screen_like = ["hdmi", "display", "high definition audio", "sscr", "tv"].iter().any(|w| name.contains(w));
    words(hint, 8) + words(screen, 5) + screen_like as u32
}

/// What the rules need from Windows' audio.
pub trait AudioPort {
    /// None when Windows doesn't answer, which is different from "no outputs".
    fn inventory(&self) -> Option<Inventory>;
    fn roles(&self) -> Option<Roles>;
    fn set_role(&self, role: usize, endpoint: &str) -> Result<(), String>;
    /// Turns on an output disabled in Windows' settings.
    fn enable(&self, endpoint: &str) -> Result<(), String>;
}

/// Sets each requested role that differs and checks Windows' answer.
pub fn apply_roles(port: &dyn AudioPort, targets: &Roles) -> Result<(), String> {
    if targets.is_empty() {
        return Ok(());
    }
    let before = port.roles().ok_or("saídas de áudio atuais desconhecidas")?;
    let (mut errors, mut changed) = (Vec::new(), false);
    for r in 0..ROLE_COUNT {
        let Some(target) = targets.get(r).filter(|t| !met(Some(t), before.get(r))) else { continue };
        changed = true;
        if let Err(e) = port.set_role(r, target) {
            errors.push(e);
        }
    }
    if !errors.is_empty() {
        return Err(format!("falha ao definir saídas de áudio: {}", errors.join("; ")));
    }
    if !changed {
        return Ok(());
    }
    let after = port.roles().ok_or("o Windows não confirmou as saídas de áudio")?;
    if (0..ROLE_COUNT).all(|r| met(targets.get(r), after.get(r))) {
        Ok(())
    } else {
        Err("o Windows não confirmou todas as saídas de áudio".into())
    }
}
