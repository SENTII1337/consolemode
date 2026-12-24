//! Trying a display change that may leave the user without a picture: it goes live, asks "can you see
//! this?" and goes back on its own when nobody answers. A checkpoint on disk undoes it even after a crash.

use serde::{Deserialize, Serialize};

use crate::display::{Mode, Rect, same};
use crate::log;

/// How long the question waits before the previous picture comes back.
pub const CONFIRM_SECONDS: u32 = 15;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Decision {
    /// The request is what the screen already shows.
    Unchanged,
    Accepted,
    Reverted,
    /// It didn't work and the previous state is back.
    Failed,
    /// The way back couldn't be confirmed; the checkpoint stays for recovery.
    Pending,
}

/// What a screen shows right now.
#[derive(Clone, Debug, PartialEq)]
pub struct Reading {
    pub id: String,
    pub path: String,
    pub mode: Mode,
    pub hdr: Option<bool>,
    pub bounds: Option<Rect>,
}

/// One proposed change with the state it goes back to. Unchanged parts are None.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct Trial {
    pub id: String,
    pub path: String,
    pub before_mode: Option<Mode>,
    pub before_hdr: Option<bool>,
    pub proposed_mode: Option<Mode>,
    pub proposed_hdr: Option<bool>,
    /// The mode was confirmed and is being saved: undoing it must also undo the saved one.
    pub persisting: bool,
}

/// Where the trial reads, changes and asks. The checkpoint calls are no-ops for a temporary change.
pub trait TrialPort {
    fn read(&mut self) -> Option<Reading>;
    fn apply(&mut self, mode: Option<&Mode>, hdr: Option<bool>, persist: bool) -> Result<(), String>;
    /// Asks on the screen itself. False: declined, timed out or cancelled.
    fn confirm(&mut self, bounds: Rect) -> bool;
    fn cancelled(&self) -> bool;
    /// Whether an accepted mode is also saved for the desktop.
    fn persistent(&self) -> bool;
    fn save(&mut self, trial: &Trial, first: bool) -> Result<(), String>;
    fn clear(&mut self) -> Result<(), String>;
}

impl Trial {
    pub fn plan(before: &Reading, mode: Option<Mode>, hdr: Option<bool>) -> Result<Self, String> {
        let sized = before.mode.width > 0 && before.mode.height > 0 && before.mode.frequency > 0;
        if before.id.trim().is_empty()
            || before.path.trim().is_empty()
            || !sized
            || !before.mode.is_valid()
            || mode.is_some_and(|m| !m.is_valid())
            || (hdr.is_some() && before.hdr.is_none())
        {
            return Err("estado da tela indisponível".into());
        }
        let mode = mode.filter(|m| !m.fits(&before.mode, false));
        let hdr = hdr.filter(|h| Some(*h) != before.hdr);
        Ok(Self {
            id: before.id.clone(),
            path: before.path.clone(),
            before_mode: mode.map(|_| before.mode),
            before_hdr: hdr.and(before.hdr),
            proposed_mode: mode,
            proposed_hdr: hdr,
            persisting: false,
        })
    }

    pub fn is_empty(&self) -> bool {
        self.proposed_mode.is_none() && self.proposed_hdr.is_none()
    }

    fn same_screen(&self, now: &Reading) -> bool {
        same(&self.id, &now.id) && same(&self.path, &now.path)
    }

    fn verified(&self, now: Option<&Reading>) -> bool {
        now.is_some_and(|n| {
            self.same_screen(n)
                && self.proposed_mode.is_none_or(|m| m.fits(&n.mode, true))
                && self.proposed_hdr.is_none_or(|h| n.hdr == Some(h))
        })
    }

    pub fn run(mut self, port: &mut dyn TrialPort) -> Decision {
        if self.is_empty() {
            return Decision::Unchanged;
        }
        let (mut saved, mut attempted, mut seen, mut declined) = (false, false, false, false);
        let mut forward = |this: &mut Self| -> Result<bool, String> {
            if port.cancelled() {
                return Err("cancelado".into());
            }
            if port.persistent() {
                port.save(this, true)?;
                saved = true;
            }
            let now = port.read().filter(|n| this.same_screen(n)).ok_or("tela alterada antes do teste")?;
            if this.before_mode.is_some_and(|m| !m.fits(&now.mode, false)) || (this.before_hdr.is_some() && now.hdr != this.before_hdr) {
                return Err("tela alterada antes do teste".into());
            }
            attempted = true;
            port.apply(this.proposed_mode.as_ref(), this.proposed_hdr, false)?;
            let shown = port.read();
            let bounds = shown.as_ref().and_then(|s| s.bounds).filter(|b| b.width > 0 && b.height > 0);
            let Some(bounds) = bounds.filter(|_| this.verified(shown.as_ref())) else {
                return Err("modo da tela não confirmado pelo Windows".into());
            };
            seen = true;
            if port.cancelled() || !port.confirm(bounds) {
                declined = true;
                return Ok(false);
            }
            if port.cancelled() || !this.verified(port.read().as_ref()) {
                return Err("tela alterada durante a confirmação".into());
            }
            if port.persistent() && this.proposed_mode.is_some() {
                // a crash between saving the mode and dropping the checkpoint must undo both
                this.persisting = true;
                port.save(this, false)?;
                port.apply(this.proposed_mode.as_ref(), None, true)?;
                if !this.verified(port.read().as_ref()) {
                    return Err("não foi possível salvar o modo".into());
                }
            }
            if port.persistent() {
                port.clear()?;
            }
            Ok(true)
        };
        match forward(&mut self) {
            Ok(true) => return Decision::Accepted,
            Ok(false) => {}
            Err(e) => log!("Teste de tela: {e}"),
        }
        let undone = !attempted
            || self.roll_back(port, !seen, self.persisting).unwrap_or_else(|e| {
                log!("Teste de tela: {e}");
                false
            });
        if !undone {
            return Decision::Pending;
        }
        if saved && let Err(e) = port.clear() {
            log!("Teste de tela: {e}");
            return Decision::Pending;
        }
        if declined || port.cancelled() { Decision::Reverted } else { Decision::Failed }
    }

    /// Goes back to the previous state. Once the user has seen the proposal, another mode they picked
    /// meanwhile (not ours) is left alone. False when the screen isn't there to be checked.
    fn roll_back(&self, port: &mut dyn TrialPort, force: bool, persist: bool) -> Result<bool, String> {
        let Some(now) = port.read().filter(|n| self.same_screen(n)) else { return Ok(false) };
        if self.before_hdr.is_some() && now.hdr.is_none() {
            return Ok(false);
        }
        let mode = self
            .before_mode
            .filter(|b| (persist || !b.fits(&now.mode, false)) && (force || self.proposed_mode.is_some_and(|p| p.fits(&now.mode, true))));
        let hdr = self.before_hdr.filter(|h| now.hdr != Some(*h));
        if mode.is_none() && hdr.is_none() {
            return Ok(true);
        }
        port.apply(mode.as_ref(), hdr, persist)?;
        let after = port.read().filter(|n| self.same_screen(n));
        Ok(after.is_some_and(|n| mode.is_none_or(|m| m.fits(&n.mode, true)) && hdr.is_none_or(|h| n.hdr == Some(h))))
    }

    /// Whether a checkpoint read from disk makes sense.
    fn is_sound(&self) -> bool {
        !self.id.trim().is_empty()
            && !self.path.trim().is_empty()
            && self.proposed_mode.is_some() == self.before_mode.is_some()
            && self.proposed_hdr.is_some() == self.before_hdr.is_some()
            && (self.proposed_hdr.is_none() || self.proposed_hdr != self.before_hdr)
            && (self.proposed_mode.is_some() || (!self.persisting && self.proposed_hdr.is_some()))
            && match (self.before_mode, self.proposed_mode) {
                (Some(b), Some(p)) => b.width > 0 && b.height > 0 && b.frequency > 0 && b.is_valid() && p.is_valid() && !p.fits(&b, false),
                _ => true,
            }
    }

    /// Undoes a trial a crash left behind. True when the previous state is confirmed and the checkpoint can go.
    pub fn recover(&self, port: &mut dyn TrialPort) -> Result<bool, String> {
        if !self.is_sound() {
            return Err("cópia de teste de vídeo inválida".into());
        }
        self.roll_back(port, false, self.persisting)
    }
}
