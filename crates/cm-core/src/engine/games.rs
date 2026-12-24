//! A game's own settings while it runs, and how long it was played.

use std::time::{SystemTime, UNIX_EPOCH};

use super::Engine;
use crate::borrowed::write_hdr;
use crate::desk::Desk;
use crate::display::Mode;
use crate::display_trial::Decision;
use crate::game_screen::{apply_mode, unique};
use crate::games::{
    Applied, Baseline, GameKey, GameProfile, HISTORY_LIMIT, PlayRecord, find_profile, hold_for_restart, read_history, write_history,
};
use crate::log;
use crate::session::{Event, Part, PlayedGame};

pub const HISTORY_FILE: &str = "library-history.json";

impl<D: Desk> Engine<D> {
    pub(super) fn follow_game(&mut self) {
        let Some(active) = &self.active else { return };
        let open = active.open.as_ref();
        let program = open.and_then(|o| o.running.game_program()).map(|image| GameKey::program(&image));
        let current = GameKey::resolve(&active.game, self.desk.steam_game(), program);
        let waiting = hold_for_restart(&active.game, current.as_ref(), open.is_some_and(|o| o.presence.is_missing()));
        self.observe_play(current.as_ref().filter(|_| !waiting));
        if let Some(current) = current.filter(|_| !waiting) {
            self.change_game(current);
        }
    }

    pub(super) fn change_game(&mut self, game: GameKey) {
        let Some(active) = self.active.as_mut() else { return };
        if active.game == game {
            return;
        }
        if !active.game.is_none() {
            self.end_game();
        }
        let Some(active) = self.active.as_mut() else { return };
        active.game = game.clone();
        self.view.game = (!game.is_none()).then(|| PlayedGame { name: self.name_of(&game), has_profile: false, key: game.clone() });
        if !game.is_none() {
            self.begin_game();
        }
        self.show();
    }

    fn name_of(&self, game: &GameKey) -> Option<String> {
        match game {
            GameKey::Steam(app) => self.desk.game_name(*app),
            GameKey::Program(_) => self.active.as_ref()?.open.as_ref()?.running.program_name(),
            GameKey::None => None,
        }
    }

    fn begin_game(&mut self) {
        let Some(active) = &self.active else { return };
        let (game, focus, limited) = (active.game.clone(), active.focus.clone(), active.limited);
        let profile = find_profile(&active.config.game_profiles, &game).filter(|p| !p.is_empty()).cloned();
        let screen = self.reading(&focus);
        let mut before = Baseline {
            mode: screen.as_ref().map(|s| s.mode),
            hdr: screen.and_then(|s| s.hdr),
            fps_limit: self.view.fps_limit as i32,
            limiter_used: limited,
            audio: self.desk.audio().roles(),
            applied: Applied::default(),
        };
        if let Some(profile) = profile {
            log!("Perfil por jogo: aplicando o perfil salvo");
            if let Some(shown) = &mut self.view.game {
                shown.has_profile = true;
            }
            self.apply_profile(&profile, &focus, &mut before);
        }
        if let Some(active) = self.active.as_mut() {
            active.baseline = Some(before);
        }
    }

    fn apply_profile(&mut self, profile: &GameProfile, focus: &str, before: &mut Baseline) {
        let fields = before.track(profile);
        if fields.mode.is_some() || fields.hdr.is_some() {
            let decision = self.try_picture(focus, fields.mode, fields.hdr);
            // the driver may round a rate: closing the game compares with what it really set
            let accepted = decision == Decision::Accepted;
            before.applied.mode = fields.mode.filter(|_| accepted).and_then(|_| self.reading(focus)).map(|r| r.mode);
            before.applied.hdr = fields.hdr.filter(|_| accepted);
            if !matches!(decision, Decision::Accepted | Decision::Unchanged) {
                self.tell(Event::PictureTried(decision));
            }
            if self.go_on().is_err() {
                return;
            }
        }
        if let Some(fps) = fields.fps_limit.filter(|fps| before.needs_limit(*fps))
            && let Err(e) = self.set_limit(fps.max(0) as u32, true)
        {
            log!("Perfil por jogo: limite de quadros: {e}");
            self.tell(Event::Skipped(Part::FrameLimit));
        }
        if let Some(id) = &fields.output {
            let endpoint = self.desk.audio().inventory().and_then(|i| i.find(id).filter(|o| o.active).map(|o| o.endpoint.clone()));
            if let Err(e) = endpoint.ok_or_else(|| "a saída não está disponível".to_string()).and_then(|e| self.set_output(&e)) {
                log!("Perfil por jogo: áudio: {e}");
                self.tell(Event::Skipped(Part::Sound));
            }
        }
    }

    /// Only what the profile set and nobody changed since goes back to the session's own values.
    fn end_game(&mut self) {
        let Some(active) = self.active.as_mut() else { return };
        let Some(before) = active.baseline.take() else { return };
        if before.applied == Applied::default() {
            return;
        }
        log!("Perfil por jogo: jogo encerrado, voltando às configurações anteriores");
        let focus = active.focus.clone();
        let screen = self.reading(&focus);
        let ours = before.still_owned(
            screen.as_ref().map(|s| &s.mode),
            screen.as_ref().and_then(|s| s.hdr),
            self.view.fps_limit as i32,
            self.view.output.as_deref(),
        );
        if ours.mode.is_some()
            && let Some(mode) = before.mode
            && let Err(e) = self.picture_back(&focus, Some(mode), None)
        {
            log!("Perfil por jogo: resolução: {e}");
        }
        if ours.hdr.is_some()
            && let Some(on) = before.hdr
            && let Err(e) = self.picture_back(&focus, None, Some(on))
        {
            log!("Perfil por jogo: HDR: {e}");
        }
        if ours.fps_limit.is_some() && self.limit.pending() {
            // the game may have been the first to touch RTSS: then its own limit comes back, not "none"
            let result = if before.limiter_used { self.set_limit(before.fps_limit.max(0) as u32, true) } else { self.drop_limit() };
            if let Err(e) = result {
                log!("Perfil por jogo: limite de quadros: {e}");
            }
        }
        if ours.output.is_some()
            && let Some(roles) = &before.audio
            && let Err(e) = self.sound_back(roles)
        {
            log!("Perfil por jogo: áudio: {e}");
        }
    }

    fn drop_limit(&mut self) -> Result<(), String> {
        let Some(active) = self.active.as_mut() else { return Ok(()) };
        self.limit.restore(&*self.desk.limiter(&active.config).ok_or("RTSS ou o seu auxiliar não está disponível")?)?;
        (active.limited, self.view.fps_limit) = (false, 0);
        Ok(())
    }

    fn sound_back(&mut self, before: &crate::audio::Roles) -> Result<(), String> {
        let Some(active) = self.active.as_mut() else { return Ok(()) };
        let audio = self.desk.audio();
        let targets = before.restore_targets(
            active.journal.session_audio.as_ref(),
            audio.inventory().as_ref(),
            active.journal.pending_audio.as_ref(),
        );
        if !targets.is_empty() {
            super::change_sound(&mut active.journal, self.record.path(), audio, &targets)?;
        }
        self.view.output = audio.inventory().and_then(|i| i.default_output().map(|o| o.id.clone()));
        Ok(())
    }

    fn picture_back(&mut self, focus: &str, mode: Option<Mode>, hdr: Option<bool>) -> Result<(), String> {
        let displays = self.desk.displays();
        let screen = unique(&displays.screens(), focus).filter(|s| s.is_running()).cloned().ok_or("tela de jogo indisponível")?;
        if let Some(mode) = mode {
            apply_mode(displays, focus, &mode, false, Some(&screen.device_path), &self.time_to_the_end())
                .ok()
                .flatten()
                .ok_or("o modo não foi aplicado")?;
        }
        if let Some(on) = hdr {
            if self.hdr.pending() {
                self.hdr.set(displays, &screen, on, &self.time_to_the_end())?;
            } else {
                write_hdr(displays, &screen, on, &self.time_to_the_end())?;
            }
        }
        if let Some(now) = self.reading(focus) {
            if let (Some(active), Some(area)) = (self.active.as_mut(), now.bounds) {
                active.area = Some(area);
            }
            if let Some(shown) = &mut self.view.screen {
                (shown.mode, shown.hdr, shown.area) = (Some(now.mode), now.hdr, now.bounds.unwrap_or(shown.area));
            }
        }
        Ok(())
    }

    // ── play time ──────────────────────────────────────────────────────────────────────────────

    /// None: it isn't known right now what runs, so this stretch isn't counted.
    fn observe_play(&mut self, game: Option<&GameKey>) {
        if !self.active.as_ref().is_some_and(|a| a.config.library.history_enabled) {
            return;
        }
        // Steam's last word may outlive Steam itself
        let game = game.filter(|g| !matches!(g, GameKey::Steam(app) if !self.desk.confirms_game(*app)));
        let sample = self.desk.hardware().unwrap_or_default();
        let name = game.and_then(|g| self.name_of(g));
        let utc = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| d.as_secs() as i64);
        if let Some(done) = self.clock.observe(game, self.desk.clock().as_millis() as u64, utc, || name, sample.cpu_usage, sample.gpu_usage)
        {
            self.keep_play(done);
        }
    }

    pub(super) fn finish_play(&mut self) {
        if let Some(done) = self.clock.finish() {
            self.keep_play(done);
        }
    }

    fn keep_play(&self, record: PlayRecord) {
        let path = self.data.join(HISTORY_FILE);
        let result = read_history(&path).and_then(|mut all| {
            all.insert(0, record);
            all.truncate(HISTORY_LIMIT);
            write_history(&path, &all)
        });
        match result {
            Ok(()) => self.tell(Event::HistoryChanged),
            Err(e) => log!("evento=historico gravação={e}"),
        }
    }
}
