//! The way in.

use std::time::Duration;

use super::{Active, Engine, Open};
use crate::audio::AudioWatch;
use crate::config::Config;
use crate::desk::Desk;
use crate::desktop::{self, CURTAIN, DISCONNECT};
use crate::display::Rate;
use crate::game_screen::{Hdr, ReadyScreen, apply_mode, curtain_bounds, ensure_active, hidden_screens, mode_reached, unique, wait_ready};
use crate::games::{GameKey, find_profile};
use crate::journal::{Journal, Leftover};
use crate::launcher::{LauncherId, Presence};
use crate::log;
use crate::mode_cache;
use crate::rdr2::Rdr2Error;
use crate::session::{Asked, Event, GameScreen, Part, Phase, Problem, Step};

const RDR2_ON_STEAM: u32 = 1_174_180;

impl<D: Desk> Engine<D> {
    pub(super) fn enter(&mut self, mut config: Config, ask: bool) {
        match self.view.phase {
            Phase::Desktop => {}
            Phase::Recovery => return self.tell(Event::NotStarted(Problem::RestoreFirst)),
            _ => return,
        }
        config.refresh_selected_app();
        self.pictures.extend(config.confirmed_pictures.iter().cloned());
        self.settings = config.clone();
        self.move_to(Phase::Entering);
        match self.open_session(config, ask) {
            Ok(()) => self.move_to(Phase::Console),
            Err(problem) => {
                log!("Início: {problem:?}");
                if self.active.is_some() {
                    self.leave();
                } else {
                    self.desk.release();
                    let next = if self.unfinished().is_some() { Phase::Recovery } else { Phase::Desktop };
                    if next == Phase::Recovery {
                        self.move_to(Phase::Restoring);
                    }
                    self.move_to(next);
                }
                self.tell(Event::NotStarted(problem));
            }
        }
    }

    fn open_session(&mut self, mut config: Config, ask: bool) -> Result<(), Problem> {
        self.at(Step::Checking);
        self.go_on()?;
        if !matches!(self.record.read(), Leftover::None) || self.trial_file().exists() {
            return Err(Problem::RestoreFirst);
        }
        if !self.desk.claim() {
            return Err(Problem::ScreensInUse);
        }
        let launcher = config.launcher();
        self.desk.require(&launcher, &config).map_err(|e| Problem::Launcher(launcher.clone(), e))?;
        let screens = self.desk.displays().screens();
        config.adopt_stable_ids(&screens);
        let focus = config.focus_monitor.clone();
        if focus.trim().is_empty() {
            return Err(Problem::NoScreenChosen);
        }
        // a sleeping TV may not even be listed until it is woken
        let was_on = unique(&screens, &focus).is_some_and(|s| s.is_running());
        if unique(&screens, &focus).is_none() && !config.tv.is_enabled() {
            return Err(Problem::ScreenMissing);
        }

        self.at(Step::SavingDesktop);
        let saved = desktop::capture(&screens, &focus, &config.hide_monitors, &config.hide_strategy)
            .filter(|s| s.entries().is_some())
            .ok_or(Problem::DesktopUnreadable)?;
        self.desk.leave_icons();
        let icons = config.restore_desktop_icons.then(|| self.desk.icons()).flatten();
        let hide_icons = config.hide_desktop_icons && self.desk.icons_showing() == Some(true);
        let pointer = config.park_pointer.then(|| self.desk.pointer()).flatten();
        let sound = self.desk.audio().inventory();
        let journal = Journal {
            started_at: self.desk.stamp(),
            fullscreen_mode: launcher.legacy_mode().into(),
            displays: Some(saved),
            big_picture_launched: Some(false),
            backup_audio_defaults: sound.as_ref().map(|s| s.roles.clone()),
            desktop_icons: icons,
            desktop_icons_hidden: hide_icons,
            pointer_x: pointer.map(|p| p.0),
            pointer_y: pointer.map(|p| p.1),
            ..Journal::default()
        };
        self.go_on()?;
        journal.write(self.record.path()).map_err(|e| Problem::RecordNotSaved(e.to_string()))?;
        self.desk.recover_at_sign_in(true);
        log!("Início: launcher={}, esconder={}, estratégia={}", launcher.key(), config.hide_monitors.len(), config.hide_strategy);
        self.active = Some(Active::new(config.clone(), journal, focus.clone()));
        // from here on every problem leads to the way back

        self.give_back_loans();
        self.turn_on_tv(&mut config, &focus)?;
        if hide_icons && let Err(e) = self.desk.show_icons(false) {
            log!("Ícones da área de trabalho: {e}");
        }

        self.at(Step::Screens);
        self.go_on()?;
        if !unique(&self.desk.displays().screens(), &focus).is_some_and(|s| s.is_running()) {
            let on = ensure_active(self.desk.displays(), &focus, &self.time()).map_err(|_| self.stopped())?;
            if !on {
                return Err(if unique(&self.desk.displays().screens(), &focus).is_none() {
                    Problem::ScreenMissing
                } else {
                    Problem::ScreenDidNotTurnOn
                });
            }
        }
        let mut ready = self.ready(true, &[])?;
        if !was_on {
            self.remember_modes(&ready);
        }
        ready = self.hide_others(&config, ready)?;
        self.set_picture(&config, &mut ready)?;

        self.at(Step::Sound);
        self.go_on()?;
        let now = self.desk.clock();
        if let Some(active) = self.active.as_mut().filter(|a| a.may_change_sound()) {
            active.sound = AudioWatch::new(
                sound.as_ref(),
                config.audio_auto_switch,
                &config.audio_device_id,
                &config.audio_device_name,
                &ready.screen.title(),
                now,
            );
        }
        self.tick_sound();
        // Windows may have moved the sound by itself while the TV was waking up
        if self.active.as_ref().is_some_and(|a| a.journal.session_audio.is_none() && a.may_change_sound()) {
            self.remember_sound();
        }

        let covers = config.hide_strategy == CURTAIN && !config.hide_monitors.is_empty();
        if ask || covers {
            ready = self.ready(false, &[])?;
            self.check_mode(&config, &ready)?;
            if covers {
                self.cover(&ready)?;
            }
            self.go_on()?;
            if ask {
                if !self.ask(ready.bounds, Asked::Setup) {
                    return Err(self.go_on().err().unwrap_or(Problem::NotConfirmed));
                }
                self.tell(Event::SetupConfirmed(config.setup_key()));
            }
        }

        self.at(Step::Extras);
        self.go_on()?;
        if config.fps_limit > 0
            && let Err(e) = self.set_limit(config.fps_limit as u32, false)
        {
            self.skip(Part::FrameLimit, &e);
        }
        if let Some(plan) = config.session_power_plan.as_deref().filter(|p| !p.is_empty())
            && !self.power.pending()
            && let Err(e) = self.power.begin(self.desk.power_plans(), plan)
        {
            self.skip(Part::PowerPlan, &e);
        }
        self.desk.show_counter(&config, &config.fps_overlay, &config.fps_overlay_layout);
        if config.focus_mode_enabled
            && !self.quiet.pending()
            && let Err(e) = self.quiet.begin(self.desk.notifications())
        {
            self.skip(Part::Notifications, &e);
        }
        ready = self.ready(false, &[])?;
        self.check_mode(&config, &ready)?;
        self.prepare_rdr2(&config, &ready);

        self.go_on()?;
        if launcher == LauncherId::Menu {
            log!("Início: menu do Console Mode na tela de jogo; aguardando a escolha do launcher");
            self.view.menu = true;
        } else {
            self.open_launcher(launcher)?;
        }
        if let Some(proof) = self.active.as_mut().and_then(|a| a.proof.as_mut()) {
            proof.arm(&ready.screen);
        }
        Ok(())
    }

    /// The game screen, confirmed. Everything after a change of screens starts from a fresh one.
    pub(super) fn ready(&mut self, make_primary: bool, leaving: &[String]) -> Result<ReadyScreen, Problem> {
        let Some(focus) = self.active.as_ref().map(|a| a.focus.clone()) else { return Err(Problem::NotNow) };
        let ready = wait_ready(self.desk.displays(), &focus, make_primary, leaving, &self.time()).map_err(|_| self.stopped())?;
        let Some(ready) = ready else {
            log!("Telas: a tela de jogo não ficou pronta");
            return Err(Problem::ScreenDidNotTurnOn);
        };
        self.note_screen(&ready);
        Ok(ready)
    }

    pub(super) fn note_screen(&mut self, ready: &ReadyScreen) {
        if let Some(active) = &mut self.active {
            active.area = Some(ready.bounds);
        }
        let s = &ready.screen;
        self.view.screen = Some(GameScreen {
            id: s.stable_id(),
            title: s.title(),
            area: ready.bounds,
            mode: s.mode(),
            hdr: self.hdr_of(&s.name, &s.device_path),
        });
        self.view.screen_lost = false;
        self.show();
    }

    pub(super) fn hdr_of(&self, name: &str, path: &str) -> Option<bool> {
        match self.desk.displays().hdr(name, path) {
            Hdr::On => Some(true),
            Hdr::Off => Some(false),
            _ => None,
        }
    }

    fn skip(&self, part: Part, why: &str) {
        log!("Início: {part:?} não aplicado: {why}");
        self.tell(Event::Skipped(part));
    }

    /// What an earlier session couldn't put back, such as HDR on a TV that was unplugged. A setting that
    /// is still borrowed isn't borrowed again: its first value would be lost.
    fn give_back_loans(&mut self) {
        let results = [
            ("HDR", self.hdr.pending().then(|| self.hdr.restore(self.desk.displays(), &self.time_to_the_end()))),
            ("VRR", self.vrr.pending().then(|| self.vrr.restore(self.desk.variable_refresh()))),
            ("plano de energia", self.power.pending().then(|| self.power.restore(self.desk.power_plans()))),
            ("notificações", self.quiet.pending().then(|| self.quiet.restore(self.desk.notifications()))),
        ];
        for (what, result) in results {
            if let Some(Err(e)) = result {
                log!("Início: {what} de uma sessão anterior continua pendente: {e}");
            }
        }
    }

    fn turn_on_tv(&mut self, config: &mut Config, focus: &str) -> Result<(), Problem> {
        if !config.tv.is_enabled() {
            return Ok(());
        }
        self.at(Step::TurningOnTv);
        self.go_on()?;
        match self.desk.turn_on_tv(&config.tv, focus, self.shared.called_off.clone()) {
            Ok(on) => {
                if let Some(tv) = on.settings {
                    self.tell(Event::TelevisionMoved(Box::new(tv.clone())));
                    config.tv = tv;
                }
                if let Some(active) = &mut self.active {
                    (active.tv, active.proof) = (Some(config.tv.clone()), on.proof);
                }
            }
            // a Samsung is only used when it is sure to be on the right input; others may be on already
            Err(e) if config.tv.provider == crate::tv::SAMSUNG => {
                self.go_on()?;
                return Err(Problem::Television(e));
            }
            Err(e) => {
                self.go_on()?;
                self.skip(Part::Television, &e.describe());
            }
        }
        Ok(())
    }

    fn remember_modes(&self, ready: &ReadyScreen) {
        let Some(key) = ready.screen.mode_cache_key() else { return };
        if let Err(e) = mode_cache::remember(&self.data.join(mode_cache::FILE), &key, &self.desk.modes(&ready.screen.name)) {
            log!("Modos: não foi possível guardar a lista ({e})");
        }
    }

    fn hide_others(&mut self, config: &Config, ready: ReadyScreen) -> Result<ReadyScreen, Problem> {
        let others: Vec<String> = hidden_screens(&config.hide_monitors, &ready).iter().map(|s| s.name.clone()).collect();
        if others.is_empty() || config.hide_strategy == CURTAIN {
            return Ok(ready);
        }
        self.go_on()?;
        if config.hide_strategy == DISCONNECT {
            let displays = self.desk.displays();
            if displays.disable(&others) != 0 {
                for name in &others {
                    displays.detach(name);
                }
            }
            return self.ready(true, &config.hide_monitors);
        }
        for name in &others {
            if !self.desk.displays().set_power(name, false) {
                log!("Telas: {name} não responde ao comando de desligar");
            }
        }
        // some leave the desktop when they go dark, and the others move
        self.pause(Duration::from_millis(400)).map_err(|_| self.stopped())?;
        self.ready(true, &[])
    }

    fn set_picture(&mut self, config: &Config, ready: &mut ReadyScreen) -> Result<(), Problem> {
        self.at(Step::Picture);
        self.go_on()?;
        let focus = ready.screen.stable_id();
        if let Some(mode) = config.mode_for(&focus) {
            let applied = apply_mode(self.desk.displays(), &focus, &mode, false, Some(&ready.screen.device_path), &self.time())
                .map_err(|_| self.stopped())?;
            if applied.is_none() {
                return Err(Problem::ModeRefused(mode));
            }
            *ready = self.ready(true, &[])?;
        }
        self.go_on()?;
        if config.hdr_enable {
            // a loan of this screen that is still open goes on, with its first value
            match self.hdr.set(self.desk.displays(), &ready.screen, true, &self.time()) {
                Ok(()) => {
                    if let Some(screen) = &mut self.view.screen {
                        screen.hdr = Some(true);
                    }
                }
                Err(e) => self.skip(Part::Hdr, &e),
            }
        }
        if config.vrr_enable
            && !self.vrr.pending()
            && let Err(e) = self.vrr.enable(self.desk.variable_refresh())
        {
            self.skip(Part::RefreshRate, &e);
        }
        Ok(())
    }

    fn check_mode(&self, config: &Config, ready: &ReadyScreen) -> Result<(), Problem> {
        match config.mode_for(&ready.screen.stable_id()) {
            Some(mode) if !mode_reached(&ready.screen, &mode) => Err(Problem::ModeRefused(mode)),
            _ => Ok(()),
        }
    }

    /// Only once mode and HDR have settled: an earlier position may be where the TV is now.
    pub(super) fn cover(&mut self, ready: &ReadyScreen) -> Result<(), Problem> {
        let Some(active) = self.active.as_mut() else { return Err(Problem::NotNow) };
        let areas = curtain_bounds(self.desk.displays(), &active.config.hide_monitors, ready).ok_or(Problem::CurtainsRefused)?;
        if areas == active.curtains {
            return Ok(());
        }
        if areas.is_empty() {
            self.desk.close_curtains();
        } else if !self.desk.show_curtains(&areas) {
            active.curtains.clear();
            return Err(Problem::CurtainsRefused);
        }
        active.curtains = areas;
        Ok(())
    }

    pub(super) fn set_limit(&mut self, fps: u32, keep_theirs: bool) -> Result<(), String> {
        let Some(active) = self.active.as_mut() else { return Err("sem sessão".into()) };
        let rtss = self.desk.limiter(&active.config).ok_or("RTSS ou o seu auxiliar não está disponível")?;
        let ours = self.limit.set(&*rtss, fps, keep_theirs, &self.desk.stamp())?;
        active.limited = ours;
        self.view.fps_limit = if ours { fps } else { 0 };
        self.show();
        Ok(())
    }

    /// Red Dead Redemption 2 keeps its own resolution, so it would open in the desktop's.
    fn prepare_rdr2(&mut self, config: &Config, ready: &ReadyScreen) {
        self.retry_game = None;
        let profile = find_profile(&config.game_profiles, &GameKey::Steam(RDR2_ON_STEAM))
            .and_then(|p| p.mode)
            .filter(|m| m.width > 0 && m.height > 0);
        let Some(mode) = profile.or(ready.screen.mode()) else { return };
        let rate = mode.exact_rate.unwrap_or(Rate { numerator: mode.frequency, denominator: 1 });
        match self.rdr2.prepare(mode.width, mode.height, rate, &|| self.desk.is_running("RDR2")) {
            Ok(changed) => {
                if changed {
                    log!("RDR2: vídeo ajustado à tela de jogo");
                }
            }
            Err(Rdr2Error::Missing) => {}
            Err(e) => log!("RDR2: {e:?}"),
        }
    }

    pub(super) fn open_launcher(&mut self, launcher: LauncherId) -> Result<(), Problem> {
        self.at(Step::OpeningLauncher);
        let Some(active) = self.active.as_mut() else { return Err(Problem::NotNow) };
        let running = self.desk.launch(&launcher, &active.config).map_err(|e| Problem::Launcher(launcher.clone(), e))?;
        let now = self.desk.clock();
        (active.parks, active.parked) = (0, None);
        active.open =
            running.map(|running| Open { presence: Presence::new(running.rule(), now), running, since: now, asked: None, placed: false });
        if launcher == LauncherId::BigPicture && active.journal.big_picture_launched != Some(true) {
            active.journal.big_picture_launched = Some(true);
            if let Err(e) = active.journal.write(self.record.path()) {
                log!("Diário da sessão: não foi possível registrar a abertura do Steam ({e})");
            }
        }
        self.view.pointer = active.open.as_ref().and_then(|o| o.running.pointer());
        (self.view.launcher, self.view.opening, self.view.overdue) = (Some(launcher), true, false);
        self.show();
        Ok(())
    }

    /// The menu of a session that started without a launcher, or whose launcher was closed.
    pub(super) fn launch_from_menu(&mut self, mut config: Config) {
        config.refresh_selected_app();
        let launcher = config.launcher();
        let free = self.view.phase == Phase::Console && self.view.menu && self.active.as_ref().is_some_and(|a| a.open.is_none());
        let result = if !free || launcher == LauncherId::Menu {
            Err(Problem::NotNow)
        } else {
            self.desk
                .require(&launcher, &config)
                .map_err(|e| Problem::Launcher(launcher.clone(), e))
                .and_then(|()| self.ready(true, &[]))
                .and_then(|_| {
                    if let Some(active) = &mut self.active {
                        active.config = Config { fullscreen_mode: active.config.fullscreen_mode.clone(), ..config };
                    }
                    self.open_launcher(launcher)
                })
        };
        self.view.step = None;
        self.show();
        if let Err(problem) = result {
            self.refuse(problem);
        }
    }
}
