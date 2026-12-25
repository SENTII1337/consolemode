//! While a session runs: follows the launcher, the sound, the game and the game screen. It looks when
//! Windows announces something, and besides that a few times a minute.

use std::time::Duration;

use super::{Engine, Nudge, change_sound};
use crate::audio::{Roles, WatchStep, apply_roles};
use crate::config::Config;
use crate::desk::Desk;
use crate::desktop::{CURTAIN, TURN_OFF};
use crate::game_screen::{unique, verified_bounds};
use crate::games::find_profile;
use crate::launcher::{Change, LauncherId, STEADY};
use crate::log;
use crate::pointer::{BETWEEN, PARKS, XBOX_DELAY, bottom_right, is_due};
use crate::session::{Event, Part, Phase, Problem};

/// How long the launcher may take to get to the game screen before it is accepted where it is.
const MOVING: Duration = Duration::from_secs(12);
/// A window that comes to the front may still be opening, and the one before it still closing.
const SETTLING: Duration = Duration::from_millis(600);
/// Something that is due but can't be done yet must not make the engine run in circles.
const AT_LEAST: Duration = Duration::from_millis(50);
/// In console mode with nothing open.
const IDLE: Duration = Duration::from_secs(30);

impl<D: Desk> Engine<D> {
    /// When to look again. None: only when something happens.
    pub(super) fn next_look(&self) -> Option<Duration> {
        let now = self.desk.clock();
        let retry = self.retry_game.map(|(at, _)| at.saturating_sub(now));
        // Windows announces unlocking; this is the safety net in case that is missed
        if self.resume.is_some() {
            return Some(Duration::from_secs(5));
        }
        let Some(active) = self.active.as_ref().filter(|_| self.view.phase == Phase::Console) else { return retry };
        // Nothing is looked at for another account, so what is due stays due.
        if !self.desk.may_control() {
            return Some(Duration::from_secs(5));
        }
        let launcher = active.open.as_ref().map(|o| if o.placed { o.presence.poll_after() } else { Duration::from_millis(1500) });
        let sound = active.sound.as_ref().map(|sound| sound.due_in(now));
        let twice = self.look_twice.map(|at| at.saturating_sub(now));
        let park = active.parked.filter(|_| active.parks < PARKS).map(|at| (at + BETWEEN).saturating_sub(now));
        let steady = if active.game.is_none() && active.open.is_none() { IDLE } else { STEADY };
        [launcher, sound, twice, park, retry, Some(steady)].into_iter().flatten().min().map(|time| time.max(AT_LEAST))
    }

    /// Windows announced a change, or this account got the PC back.
    pub(super) fn look_again(&mut self) {
        let nudges = std::mem::take(&mut self.shared.lock().nudges);
        if nudges.contains(&Nudge::Sound) {
            self.settle_sound();
        }
        if nudges.contains(&Nudge::Displays) && self.view.phase == Phase::Recovery && self.resume.is_none() {
            let absent = self.absent_screens();
            let before = std::mem::replace(&mut self.absent, absent);
            if before.iter().any(|screen| !self.absent.contains(screen)) {
                log!("Recuperação: uma tela que faltava voltou");
                self.go_back();
            }
        }
        if self.view.phase == Phase::Console && self.desk.may_control() {
            let now = self.desk.clock();
            if nudges.contains(&Nudge::Programs) {
                self.look_twice = Some(now + SETTLING);
            }
            if nudges.contains(&Nudge::Sound)
                && let Some(sound) = self.active.as_mut().and_then(|a| a.sound.as_mut())
            {
                sound.device_changed(now);
            }
            if nudges.iter().any(|n| matches!(n, Nudge::Displays | Nudge::Back)) {
                self.check_screen();
            }
        }
        self.watch();
    }

    pub(super) fn watch(&mut self) {
        if !self.desk.may_control() {
            return;
        }
        if let Some(automatic) = self.resume.take() {
            self.shared.lock().back = true;
            if self.active.is_some() {
                self.leave();
            } else {
                self.recover(automatic);
            }
            return self.shared.finish(|r| r.back = false);
        }
        if self.retry_game.is_some_and(|(at, _)| self.desk.clock() >= at) {
            self.settle_rdr2();
        }
        if self.look_twice.is_some_and(|at| self.desk.clock() >= at) {
            self.look_twice = None;
        }
        if self.view.phase != Phase::Console {
            return;
        }
        self.tick_sound();
        if !self.follow_launcher() {
            return;
        }
        self.follow_game();
        self.park_pointer();
        self.show();
    }

    // ── the launcher ───────────────────────────────────────────────────────────────────────────

    /// False: the session is over.
    fn follow_launcher(&mut self) -> bool {
        let now = self.desk.clock();
        let steam = self.is_big_picture() && self.active.as_ref().is_some_and(|a| a.config.steam_launcher_mouse);
        let steam = if steam { self.desk.steam_pointer() } else { None };
        let Some(active) = self.active.as_mut() else { return false };
        let area = active.area;
        let Some(open) = active.open.as_mut() else { return true };
        let look = open.running.look(now);
        if !open.placed
            && let (Some(window), Some(area)) = (look.window, area)
        {
            open.placed = open.running.place(window, area);
            if !open.placed && now.saturating_sub(*open.asked.get_or_insert(now)) >= MOVING {
                log!("Sessão: a janela do launcher não chegou à tela de jogo; acompanhando onde está");
                open.placed = true;
            }
            if open.placed && open.running.needs_focus() {
                self.desk.bring_forward(window);
            }
        }
        self.view.pointer = open.running.pointer().or(steam);
        match open.presence.note(look, now) {
            Change::None => true,
            Change::Appeared => {
                (self.view.opening, self.view.overdue) = (false, false);
                true
            }
            Change::Overdue => {
                self.view.overdue = true;
                log!("Sessão: o launcher demora mais que o normal");
                true
            }
            change => self.launcher_ended(change == Change::Lost),
        }
    }

    fn launcher_ended(&mut self, lost: bool) -> bool {
        log!("Sessão: launcher encerrado (antes da janela={lost})");
        // nothing was ever shown: the menu offers trying again, another launcher, or the desktop
        if lost || self.view.menu {
            self.back_to_menu(lost);
            return true;
        }
        self.tell(Event::LauncherClosed { lost });
        self.go_back();
        false
    }

    /// Steam and others move the pointer to the middle while their window opens, so it is parked twice.
    fn park_pointer(&mut self) {
        let now = self.desk.clock();
        let xbox = self.view.launcher == Some(LauncherId::Xbox);
        let Some(active) = self.active.as_mut() else { return };
        let ready = active.open.as_ref().is_some_and(|o| o.presence.appeared() && (!xbox || now.saturating_sub(o.since) >= XBOX_DELAY));
        if !is_due(active.config.park_pointer, active.parks, ready, active.parked.map(|t| now.saturating_sub(t))) {
            return;
        }
        // a late jump after the screen went away would only be in the way
        let Some(area) = active.area else {
            active.parks = PARKS;
            return;
        };
        let to = bottom_right((area.x, area.y, area.x + area.width as i32, area.y + area.height as i32));
        let moved = self.desk.move_pointer(to);
        log!("Ponteiro: {} {},{}", if moved { "estacionado em" } else { "não foi possível mover para" }, to.0, to.1);
        active.parks += 1;
        active.parked = Some(now);
        active.moved |= moved;
    }

    // ── the sound ──────────────────────────────────────────────────────────────────────────────

    pub(super) fn tick_sound(&mut self) {
        let now = self.desk.clock();
        let Some(active) = self.active.as_mut() else { return };
        let Some(sound) = active.sound.as_mut().filter(|w| w.due(now)) else { return };
        let found = match sound.step(now, self.desk.audio().inventory().as_ref()) {
            WatchStep::Waiting => None,
            WatchStep::Found(output) => Some(output),
            WatchStep::Switch(output) => {
                let result = change_sound(&mut active.journal, self.record.path(), self.desk.audio(), &Roles::all(&output.endpoint));
                sound.done(now, result.is_ok());
                match result {
                    Ok(()) => Some(output),
                    Err(e) => {
                        log!("Áudio: não foi possível trocar a saída ({e})");
                        None
                    }
                }
            }
        };
        let waiting = found.is_none();
        if let Some(output) = found {
            active.sound = None;
            self.view.output = Some(output.id);
            self.remember_sound();
        }
        self.view.waiting_for_sound = waiting;
    }

    /// What Windows uses now belongs to the session: the way back may change it.
    pub(super) fn remember_sound(&mut self) {
        let Some(roles) = self.desk.audio().roles() else { return };
        let Some(active) = self.active.as_mut() else { return };
        let journal = &mut active.journal;
        if journal.pending_audio.is_some() || journal.session_audio.as_ref() == Some(&roles) {
            return;
        }
        journal.session_audio = Some(roles);
        if let Err(e) = journal.write(self.record.path()) {
            log!("Diário de áudio: falha ao registrar a saída ({e})");
        }
    }

    /// A choice made by hand, or by a game's own settings, ends the automatic one.
    pub(super) fn use_output(&mut self, endpoint: &str) {
        let result = if !self.desk.may_control() { Err("o PC está bloqueado".into()) } else { self.set_output(endpoint) };
        if let Err(e) = result {
            log!("Áudio: {e}");
            self.tell(Event::Skipped(Part::Sound));
        }
    }

    pub(super) fn set_output(&mut self, endpoint: &str) -> Result<(), String> {
        let audio = self.desk.audio();
        let Some(active) = self.active.as_mut() else { return apply_roles(audio, &Roles::all(endpoint)) };
        if !active.may_change_sound() {
            return Err("as saídas de antes da sessão não são conhecidas".into());
        }
        let id = audio
            .inventory()
            .and_then(|i| i.by_endpoint(endpoint).filter(|o| o.active).map(|o| o.id.clone()))
            .ok_or("a saída escolhida não está disponível")?;
        change_sound(&mut active.journal, self.record.path(), audio, &Roles::all(endpoint))?;
        active.sound = None;
        (self.view.output, self.view.waiting_for_sound) = (Some(id), false);
        self.show();
        Ok(())
    }

    // ── the game screen ────────────────────────────────────────────────────────────────────────

    /// A TV that is switched off may leave the desktop for a while. The session stays, because many of them
    /// do that only for a moment, but whatever hides the other screens goes, so that something is visible.
    fn check_screen(&mut self) {
        let displays = self.desk.displays();
        let screens = displays.screens();
        let Some(active) = self.active.as_mut() else { return };
        let power = |on: bool| {
            if active.config.hide_strategy == TURN_OFF {
                for id in &active.config.hide_monitors {
                    if let Some(s) = unique(&screens, id).filter(|s| s.active && !s.primary) {
                        displays.set_power(&s.name, on);
                    }
                }
            }
        };
        let Some(screen) = unique(&screens, &active.focus).filter(|s| s.is_running()).cloned() else {
            if self.view.screen_lost {
                return;
            }
            log!("Telas: a tela de jogo saiu da mesa; as outras voltam a aparecer");
            power(true);
            active.area = None;
            if !active.curtains.is_empty() {
                self.desk.close_curtains();
            }
            active.curtains.clear();
            self.view.screen_lost = true;
            return self.show();
        };
        // Windows is still moving things, and says so again when it is done
        let Some(area) = verified_bounds(&screen, |n| displays.bounds(n)) else { return };
        if self.view.screen_lost {
            log!("Telas: a tela de jogo voltou");
            power(false);
        }
        let covers = active.config.hide_strategy == CURTAIN && !active.config.hide_monitors.is_empty() && screen.primary;
        let ready = crate::game_screen::ReadyScreen { screens, screen, bounds: area };
        self.note_screen(&ready);
        // also after a game changed the mode: the other screens may have moved
        if covers && let Err(e) = self.cover(&ready) {
            log!("Telas: {e:?}");
            self.tell(Event::Skipped(Part::Curtains));
        }
    }

    // ── settings changed on the way ────────────────────────────────────────────────────────────

    pub(super) fn take_settings(&mut self, config: Config) {
        self.pictures.extend(config.confirmed_pictures.iter().cloned());
        if let Some(active) = self.active.as_mut() {
            let changed = find_profile(&config.game_profiles, &active.game)
                .filter(|p| find_profile(&active.config.game_profiles, &active.game) != Some(*p))
                .cloned();
            // saved while its game runs: closing the game undoes these too
            if let (Some(profile), Some(before)) = (&changed, active.baseline.as_mut()) {
                before.track(profile);
            }
            let now = &mut active.config;
            now.steam_launcher_mouse = config.steam_launcher_mouse;
            now.close_steam_on_restore = config.close_steam_on_restore;
            now.library = config.library.clone();
            now.game_profiles = config.game_profiles.clone();
            now.rtss_path = config.rtss_path.clone();
            if let Some(game) = &mut self.view.game {
                game.has_profile = find_profile(&config.game_profiles, &game.key).is_some_and(|p| !p.is_empty());
            }
            if !config.library.history_enabled {
                self.clock = Default::default();
            }
            self.show();
        }
        self.settings = config;
    }

    pub(super) fn refuse(&self, problem: Problem) {
        log!("Sessão: pedido recusado: {problem:?}");
        self.tell(Event::Refused(problem));
    }
}
