//! Trying a mode or HDR on a screen: it stays only when someone says they can see it.

use std::path::{Path, PathBuf};

use super::Engine;
use crate::borrowed::write_hdr;
use crate::desk::Desk;
use crate::display::{Mode, Rect, Screen, same};
use crate::display_trial::{Decision, Reading, Trial, TrialPort};
use crate::game_screen::{ModeChange, apply_mode, unique, verified_bounds};
use crate::log;
use crate::session::{Asked, Event, Phase, Problem, picture_key};
use crate::storage;

/// The trial's hands: one screen, and during a desktop trial the checkpoint a crash is undone from.
struct Port<'a, D: Desk> {
    engine: &'a mut Engine<D>,
    id: String,
    path: String,
    file: Option<PathBuf>,
    ask: bool,
}

impl<D: Desk> Port<'_, D> {
    /// Changes go only to the very same screen, not to whichever has its number now.
    fn target(&self) -> Result<Screen, String> {
        let screens = self.engine.desk.displays().screens();
        unique(&screens, &self.id)
            .filter(|s| s.is_running() && same(&s.stable_id(), &self.id) && same(&s.device_path, &self.path))
            .cloned()
            .ok_or_else(|| "a tela mudou".into())
    }
}

impl<D: Desk> TrialPort for Port<'_, D> {
    fn read(&mut self) -> Option<Reading> {
        self.engine.reading(&self.id)
    }

    fn apply(&mut self, mode: Option<&Mode>, hdr: Option<bool>, persist: bool) -> Result<(), String> {
        if let Some(mode) = mode {
            self.target()?;
            apply_mode(self.engine.desk.displays(), &self.id, mode, persist, Some(&self.path), &self.engine.time_to_the_end())
                .ok()
                .flatten()
                .ok_or_else(|| format!("o modo {} não foi aplicado", mode.key()))?;
        }
        if let Some(on) = hdr {
            let screen = self.target()?;
            let displays = self.engine.desk.displays();
            if self.engine.active.is_some() {
                self.engine.hdr.set(displays, &screen, on, &self.engine.time_to_the_end())?;
            } else {
                write_hdr(displays, &screen, on, &self.engine.time_to_the_end())?;
            }
        }
        Ok(())
    }

    fn confirm(&mut self, bounds: Rect) -> bool {
        !self.ask || self.engine.ask(bounds, Asked::Picture)
    }

    fn cancelled(&self) -> bool {
        self.engine.go_on().is_err()
    }

    fn persistent(&self) -> bool {
        self.file.is_some()
    }

    fn save(&mut self, trial: &Trial, first: bool) -> Result<(), String> {
        let Some(file) = &self.file else { return Ok(()) };
        // 1.x reads this file with .NET's own names
        let json = storage::pascal_keys(serde_json::to_value(trial).map_err(|e| e.to_string())?).to_string();
        if first { storage::write_new(file, json.as_bytes(), true) } else { storage::write(file, json.as_bytes(), true) }
            .map_err(|e| e.to_string())
    }

    fn clear(&mut self) -> Result<(), String> {
        self.file.as_deref().map_or(Ok(()), |f| storage::remove(f).map_err(|e| e.to_string()))
    }
}

fn read_trial(file: &Path) -> Result<Trial, String> {
    let text = storage::read_text(file, storage::STATE_LIMIT).map_err(|e| e.to_string())?;
    let value = serde_json::from_str(&text).map_err(|e| e.to_string())?;
    serde_json::from_value(storage::camel_keys(value)).map_err(|e| e.to_string())
}

impl<D: Desk> Engine<D> {
    pub(super) fn reading(&self, id: &str) -> Option<Reading> {
        let displays = self.desk.displays();
        let screens = displays.screens();
        let screen = unique(&screens, id).filter(|s| s.is_running())?;
        Some(Reading {
            id: screen.stable_id(),
            path: screen.device_path.clone(),
            mode: screen.mode()?,
            hdr: self.hdr_of(&screen.name, &screen.device_path),
            bounds: verified_bounds(screen, |n| displays.bounds(n)),
        })
    }

    pub(super) fn try_on_request(&mut self, screen: &str, mode: Option<Mode>, hdr: Option<bool>) {
        let possible = matches!(self.view.phase, Phase::Desktop | Phase::Console)
            && self.desk.may_control()
            && (self.active.is_some() || self.desk.claim());
        if !possible {
            return self.refuse(Problem::NotNow);
        }
        let decision = self.try_picture(screen, mode, hdr);
        if self.active.is_none() {
            self.desk.release();
        }
        self.tell(Event::PictureTried(decision));
        match (self.active.is_some(), decision) {
            (true, Decision::Pending) => self.go_back(),
            (false, Decision::Pending) => {
                self.move_to(Phase::Restoring);
                self.move_to(Phase::Recovery);
            }
            _ => {}
        }
    }

    /// During a session, a picture that was confirmed on this screen before isn't asked about again.
    pub(super) fn try_picture(&mut self, screen: &str, mode: Option<Mode>, hdr: Option<bool>) -> Decision {
        let file = self.active.is_none().then(|| self.trial_file());
        if file.as_ref().is_some_and(|f| f.exists()) {
            return Decision::Pending;
        }
        let Some(before) = self.reading(screen) else { return Decision::Failed };
        let trial = match Trial::plan(&before, mode, hdr) {
            Ok(trial) => trial,
            Err(e) => {
                log!("Teste de tela: {e}");
                return Decision::Failed;
            }
        };
        let displays = self.desk.displays();
        let name = unique(&displays.screens(), &before.id).map(|s| s.name.clone()).unwrap_or_default();
        // without a way back the test doesn't begin
        if trial.before_mode.is_some_and(|m| displays.change_mode(&name, &m, ModeChange::Test, Some(&before.path)) != 0) {
            log!("Teste de tela: o modo atual não pode ser reaplicado");
            return Decision::Failed;
        }
        let after = picture_key(&before.id, &mode.unwrap_or(before.mode), hdr.or(before.hdr));
        let ask = file.is_some() || !self.pictures.contains(&after);
        let decision = trial.run(&mut Port { engine: self, id: before.id.clone(), path: before.path.clone(), file, ask });
        log!("evento=teste_tela resultado={decision:?} sessao={}", self.active.is_some());
        if decision == Decision::Accepted && ask {
            // the picture from before was just as visible: going back to it needs no question either
            for key in [after, picture_key(&before.id, &before.mode, before.hdr)] {
                if self.pictures.contains(&key) {
                    continue;
                }
                self.pictures.push(key.clone());
                self.tell(Event::PictureConfirmed(key));
            }
        }
        if let Some(now) = self.active.is_some().then(|| self.reading(screen)).flatten() {
            if let (Some(active), Some(area)) = (&mut self.active, now.bounds) {
                active.area = Some(area);
            }
            if let Some(screen) = &mut self.view.screen {
                (screen.mode, screen.hdr) = (Some(now.mode), now.hdr);
                if let Some(area) = now.bounds {
                    screen.area = area;
                }
            }
            self.show();
        }
        decision
    }

    /// Undoes a test that a crash cut short.
    pub(super) fn undo_trial(&mut self) -> Result<(), String> {
        let file = self.trial_file();
        if !file.exists() {
            return Ok(());
        }
        let trial = read_trial(&file)?;
        let mut port = Port { engine: self, id: trial.id.clone(), path: trial.path.clone(), file: Some(file.clone()), ask: false };
        if !trial.recover(&mut port)? {
            return Err("a tela do teste não está disponível".into());
        }
        storage::remove(&file).map_err(|e| e.to_string())
    }
}
