//! The way back. Every step runs on its own, so one that fails never keeps the others from running, and
//! the saved desktop stays on disk until it is confirmed to be there again.

use std::sync::atomic::Ordering;
use std::time::Duration;

use super::{Active, Engine, Nudge, Waiting};
use crate::audio::{Roles, apply_roles};
use crate::desk::Desk;
use crate::desktop::{self, RestorePlan, SavedDesktop};
use crate::journal::{Journal, Leftover};
use crate::launcher::{BIG_PICTURE, LauncherId};
use crate::log;
use crate::pointer::should_return;
use crate::session::{Event, Part, Phase, Problem, Step};
use crate::steam::{PutAway, put_away};
use crate::storage;
use crate::tv::SAMSUNG;
use crate::waiting::Looks;

const RDR2: &str = "RDR2";
const RDR2_RETRY: Duration = Duration::from_secs(2);
const SOUND_COMES_BACK: Duration = Duration::from_secs(3);

#[derive(Default)]
struct Outcome {
    failed: Vec<Part>,
    /// The PC was locked or taken by another account in the middle.
    cut: bool,
}

impl<D: Desk> Engine<D> {
    /// Ends the session, or finishes what an earlier one left behind.
    pub(super) fn go_back(&mut self) {
        // set here too: the launcher closing also leads here, and nothing new may start meanwhile
        self.shared.lock().back = true;
        if self.active.is_some() {
            self.leave();
        } else {
            self.recover(false);
        }
        self.shared.finish(|r| r.back = false);
    }

    fn step(&mut self, outcome: &mut Outcome, part: Part, work: impl FnOnce(&mut Self) -> Result<(), String>) -> bool {
        if !self.desk.may_control() {
            outcome.cut = true;
            return false;
        }
        let Err(why) = work(self) else { return true };
        log!("Restauração: {part:?}: {why}");
        if !outcome.failed.contains(&part) {
            outcome.failed.push(part);
        }
        false
    }

    pub(super) fn leave(&mut self) {
        let Some(mut active) = self.active.take() else { return };
        if !self.desk.may_control() {
            self.active = Some(active);
            // the session simply goes on; a start or a way back that was cut continues when the PC is back
            if self.view.phase == Phase::Console {
                return self.tell(Event::Refused(Problem::NotAtThePc));
            }
            return self.wait_for_the_pc(false);
        }
        log!("Restauração: iniciada");
        self.move_to(Phase::Restoring);
        let mut outcome = Outcome::default();
        self.at(Step::ClosingLauncher);
        self.step(&mut outcome, Part::Record, |e| {
            e.finish_play();
            Ok(())
        });
        self.step(&mut outcome, Part::FrameLimit, |e| {
            e.desk.clear_counter();
            Ok(())
        });
        self.step(&mut outcome, Part::GameSettings, |e| {
            e.settle_rdr2();
            Ok(())
        });
        if !self.shared.closing.load(Ordering::Acquire) {
            self.step(&mut outcome, Part::Launcher, |e| {
                e.close_launcher(&mut active);
                Ok(())
            });
        }

        let mut journal = std::mem::take(&mut active.journal);
        let back = self.put_back(&mut journal, active.moved, &mut outcome);
        active.journal = journal;
        if outcome.cut {
            self.active = Some(active);
            return self.wait_for_the_pc(false);
        }
        if back && let Some(tv) = active.tv.as_ref().filter(|t| t.provider != SAMSUNG && t.has_restore_step()) {
            self.step(&mut outcome, Part::Television, |e| e.desk.tv_to_desktop(tv).map_err(|e| e.describe()));
        }
        self.quiet_off(&mut outcome);
        self.rest_samsung(&active, &mut outcome);
        self.arrive(outcome);
    }

    fn close_launcher(&mut self, active: &mut Active) {
        if let Some(open) = active.open.take() {
            open.running.leave();
        }
        let ours = active.journal.big_picture_launched == Some(true);
        match put_away(ours, active.config.close_steam_on_restore, self.desk.steam_is_running(), self.desk.steam_game()) {
            PutAway::CloseToTray => self.desk.close_steam_to_tray(),
            PutAway::GameRunning(app) => log!("Steam: a janela continua aberta, o jogo {app} está em execução"),
            _ => {}
        }
        if std::mem::take(&mut active.browser) {
            self.desk.browser_to_window();
        }
    }

    /// Everything a session changes, in the order that is safe for the screens. True: the saved desktop is
    /// confirmed to be back.
    fn put_back(&mut self, journal: &mut Journal, pointer_moved: bool, outcome: &mut Outcome) -> bool {
        self.at(Step::RestoringScreens);
        self.step(outcome, Part::Curtains, |e| {
            e.desk.close_curtains();
            Ok(())
        });
        self.step(outcome, Part::Hdr, Self::hdr_back);
        self.step(outcome, Part::RefreshRate, |e| if e.vrr.pending() { e.vrr.restore(e.desk.variable_refresh()) } else { Ok(()) });
        // decided while the session's outputs are still there: once an HDMI output is gone, Windows moves the
        // sound by itself, and what the user chose can't be told apart any more
        self.step(outcome, Part::Sound, |e| e.choose_sound(journal));
        let screens = self.step(outcome, Part::Screens, |e| e.restore_screens(journal));

        self.at(Step::RestoringRest);
        // an output that isn't there yet gets its time below, when everything else is done
        let outputs = self.old_sound(journal);
        let sound = self.desk.may_control() && apply_roles(self.desk.audio(), &outputs).is_ok();
        let icons = !journal.desktop_icons_hidden || self.step(outcome, Part::Icons, |e| e.desk.show_icons(true));
        if screens && let Some(icons) = journal.desktop_icons.clone().filter(|i| !i.is_empty()) {
            self.desk.move_icons_back(icons);
        }
        if screens
            && pointer_moved
            && let Some(at) = journal.pointer()
        {
            self.step(outcome, Part::Pointer, |e| {
                if should_return(Some(at), 1, e.desk.is_on_screen(at)) && e.desk.move_pointer(at) {
                    log!("Ponteiro: de volta a {},{}", at.0, at.1);
                }
                Ok(())
            });
        }
        self.settle_loans(outcome);
        let sound = sound || {
            self.at(Step::RestoringSound);
            self.step(outcome, Part::Sound, |e| e.await_sound(&outputs))
        };
        if screens && icons && sound {
            self.step(outcome, Part::Record, |e| e.record.finish().map_err(|e| e.to_string()));
        } else {
            log!("Restauração: diário mantido, a mesa não foi confirmada");
        }
        screens
    }

    fn hdr_back(&mut self) -> Result<(), String> {
        if self.hdr.pending() { self.hdr.restore(self.desk.displays(), &self.time_to_the_end()) } else { Ok(()) }
    }

    fn settle_loans(&mut self, outcome: &mut Outcome) {
        self.step(outcome, Part::FrameLimit, |e| {
            if !e.limit.pending() {
                return Ok(());
            }
            let config = e.active.as_ref().map_or_else(|| e.settings.clone(), |a| a.config.clone());
            e.limit.restore(&*e.desk.limiter(&config).ok_or("RTSS ou o seu auxiliar não está disponível")?)
        });
        self.step(outcome, Part::PowerPlan, |e| if e.power.pending() { e.power.restore(e.desk.power_plans()) } else { Ok(()) });
    }

    fn quiet_off(&mut self, outcome: &mut Outcome) {
        self.step(outcome, Part::Notifications, |e| if e.quiet.pending() { e.quiet.restore(e.desk.notifications()) } else { Ok(()) });
    }

    fn choose_sound(&mut self, journal: &mut Journal) -> Result<(), String> {
        // the record of an earlier attempt already says which roles are still ours to change
        let Some(before) = journal.audio_restore_targets.clone().or_else(|| journal.backup_audio_defaults.clone()) else { return Ok(()) };
        let Some(session) = &journal.session_audio else { return Ok(()) };
        let targets = before.restore_targets(Some(session), self.desk.audio().inventory().as_ref(), journal.pending_audio.as_ref());
        if targets == before {
            return Ok(());
        }
        log!("evento=audio acao=preservar_escolha_externa");
        journal.audio_restore_targets = Some(targets);
        journal.write(self.record.path()).map_err(|e| e.to_string())
    }

    /// The sound of a screen that was off comes back after its picture, at times seconds later.
    fn await_sound(&self, targets: &Roles) -> Result<(), String> {
        let audio = self.desk.audio();
        let time = Waiting::new(&self.shared, Nudge::Sound, None::<&D>);
        let mut looks = Looks::new(&time, SOUND_COMES_BACK);
        loop {
            let result = apply_roles(audio, targets);
            if result.is_ok() || looks.again() != Ok(true) {
                let now = audio.inventory().filter(|_| result.is_err());
                let away = now.map(|now| targets.filter(|_, id| !now.is_active(id))).unwrap_or_default();
                if away.is_empty() {
                    return result;
                }
                log!("Áudio: a saída de antes não está conectada; será escolhida quando voltar");
                apply_roles(audio, &targets.filter(|role, _| away.get(role).is_none()))?;
                return self.late.keep(away, audio.roles().unwrap_or_default());
            }
        }
    }

    /// An output that was away may be back.
    pub(super) fn settle_sound(&self) {
        if self.view.phase == Phase::Desktop
            && self.desk.may_control()
            && self.late.pending()
            && let Err(e) = self.late.settle(self.desk.audio())
        {
            log!("Áudio: a saída de antes continua pendente ({e})");
        }
    }

    fn old_sound(&self, journal: &Journal) -> Roles {
        let audio = self.desk.audio();
        let targets = journal.audio_restore_targets.clone().or_else(|| journal.backup_audio_defaults.clone()).or_else(|| {
            // before 1.7.4 one output stood for all three roles
            let id = journal.backup_audio_id.as_deref()?;
            audio.inventory()?.find(id).map(|o| Roles::all(&o.endpoint))
        });
        targets.unwrap_or_default()
    }

    fn restore_screens(&mut self, journal: &Journal) -> Result<(), String> {
        let saved = journal.displays.clone().or_else(|| self.old_backup()).ok_or("a cópia da mesa não está disponível")?;
        let entries = saved.entries().ok_or("a cópia da mesa está incompleta")?;
        let report = desktop::restore(self.desk.displays(), &entries, &saved.context, &self.time_to_the_end());
        for issue in &report.issues {
            log!("Restauração das telas: {issue}");
        }
        if report.complete && report.issues.is_empty() { Ok(()) } else { Err("a mesa não voltou por completo".into()) }
    }

    /// Up to 1.7.3 the saved desktop was in two files of its own.
    fn old_backup(&self) -> Option<SavedDesktop> {
        let read = |name: &str| storage::read_text(&self.data.join(name), storage::STATE_LIMIT).ok();
        SavedDesktop::from_parts(read("backup_monitores.cfg")?, serde_json::from_str(&read("backup_monitores_meta.json")?).ok()?)
    }

    /// A Samsung goes to sleep only when this session woke it and the desktop is provably on another screen.
    fn rest_samsung(&mut self, active: &Active, outcome: &mut Outcome) {
        let Some(tv) = active.tv.as_ref().filter(|t| t.provider == SAMSUNG && t.has_restore_step()) else { return };
        let safe = outcome.failed.is_empty()
            && !outcome.cut
            && self.pending().iter().all(|p| *p == Part::GameSettings)
            && matches!(self.record.read(), Leftover::None);
        let proof = active.proof.as_ref().filter(|p| safe && p.still_valid(tv) && p.desktop_is_back(&self.desk.displays().screens()));
        let Some(proof) = proof else { return log!("evento=tv acao=manter_ligada motivo=mesa_nao_confirmada") };
        self.step(outcome, Part::Television, |e| match e.desk.tv_to_standby(tv, proof) {
            Ok(true) => Ok(()),
            Ok(false) => {
                log!("evento=tv acao=manter_ligada motivo=identidade");
                Ok(())
            }
            Err(e) => Err(e.describe()),
        });
    }

    /// Finishes what an earlier session left undone, also after a crash or a power cut.
    pub(super) fn recover(&mut self, automatic: bool) {
        if self.active.is_some() {
            return self.leave();
        }
        if !matches!(self.view.phase, Phase::Desktop | Phase::Recovery) || !self.has_leftovers() {
            return;
        }
        if !self.desk.may_control() {
            return self.wait_for_the_pc(automatic);
        }
        if !self.desk.claim() {
            return self.tell(Event::Refused(Problem::ScreensInUse));
        }
        self.move_to(Phase::Restoring);
        let mut outcome = Outcome::default();
        match self.record.read() {
            Leftover::Session(journal) => match if automatic { self.record.begin_automatic(*journal) } else { Some(*journal) } {
                Some(mut journal) => self.recover_session(&mut journal, automatic, &mut outcome),
                None => {
                    log!("Recuperação: as tentativas automáticas acabaram; a cópia continua guardada");
                    outcome.failed.push(Part::Screens);
                }
            },
            Leftover::Unreadable(why) => {
                log!("Recuperação: {why}. A cópia foi preservada");
                outcome.failed.push(Part::Record);
                self.recover_loans(automatic, &mut outcome);
            }
            Leftover::None => {
                self.step(&mut outcome, Part::PictureTest, Self::undo_trial);
                self.recover_loans(automatic, &mut outcome);
            }
        }
        if outcome.cut {
            self.desk.release();
            return self.wait_for_the_pc(automatic);
        }
        self.arrive(outcome);
    }

    fn recover_session(&mut self, journal: &mut Journal, automatic: bool, outcome: &mut Outcome) {
        log!("Recuperação: sessão de {}, automática={automatic}, tentativas={}", journal.started_at, journal.recovery_attempts);
        // a later try by hand must not close a Big Picture opened since
        if journal.fullscreen_mode == BIG_PICTURE && journal.close_steam_on_recovery(automatic) {
            self.desk.close_big_picture();
        }
        self.desk.clear_counter();
        self.settle_rdr2();
        self.put_back(journal, journal.pointer().is_some(), outcome);
        self.quiet_off(outcome);
    }

    /// Settings that are given back on their own, whatever happens to the screens.
    fn recover_loans(&mut self, automatic: bool, outcome: &mut Outcome) {
        self.quiet_off(outcome);
        self.settle_rdr2();
        self.step(outcome, Part::Hdr, Self::hdr_back);
        self.step(outcome, Part::RefreshRate, |e| if e.vrr.pending() { e.vrr.restore(e.desk.variable_refresh()) } else { Ok(()) });
        self.settle_loans(outcome);
        if !automatic {
            self.desk.close_curtains();
            self.desk.clear_counter();
        }
    }

    fn arrive(&mut self, outcome: Outcome) {
        self.resume = None;
        self.absent = self.absent_screens();
        self.desk.release();
        self.move_to(if self.unfinished().is_some() { Phase::Recovery } else { Phase::Desktop });
        self.settle_sound();
        log!("Restauração: concluída, pendências={:?}", outcome.failed);
        self.tell(Event::Back(outcome.failed));
    }

    /// Screens the saved desktop needs and Windows doesn't list.
    pub(super) fn absent_screens(&self) -> Vec<String> {
        let Leftover::Session(journal) = self.record.read() else { return Vec::new() };
        let Some(saved) = journal.displays.or_else(|| self.old_backup()) else { return Vec::new() };
        let plan = saved.entries().map(|entries| RestorePlan::create(&entries, &saved.context, &self.desk.displays().screens()));
        plan.map(|plan| plan.missing).unwrap_or_default()
    }

    fn wait_for_the_pc(&mut self, automatic: bool) {
        log!("Restauração: em espera até esta conta voltar ao PC");
        self.resume = Some(automatic);
        if self.view.phase == Phase::Entering {
            self.move_to(Phase::Restoring);
        }
        self.move_to(Phase::Recovery);
    }

    /// The user decided to keep the desktop as it is now. The record is moved aside, never deleted.
    pub(super) fn keep_desktop(&mut self) {
        if self.view.phase != Phase::Recovery {
            return;
        }
        let stamp: String = self.desk.stamp().chars().filter(|c| c.is_ascii_digit()).take(14).collect();
        let trial = self.trial_file();
        let moved = self.record.archive(&stamp).and_then(|folder| {
            if !trial.exists() {
                return Ok(());
            }
            let folder = folder.unwrap_or_else(|| self.data.join(format!("recovery-{stamp}")));
            std::fs::create_dir_all(&folder)?;
            std::fs::rename(&trial, folder.join(trial.file_name().unwrap_or_default()))
        });
        if let Err(e) = moved {
            log!("Recuperação: não foi possível arquivar a cópia ({e})");
            return self.tell(Event::Refused(Problem::RecordNotSaved(e.to_string())));
        }
        log!("Recuperação: o usuário manteve a mesa atual; a cópia foi arquivada");
        (self.active, self.resume) = (None, None);
        self.desk.close_curtains();
        self.desk.release();
        self.move_to(Phase::Desktop);
    }

    /// Red Dead Redemption 2 writes its settings when it closes, so they are given back only after that.
    pub(super) fn settle_rdr2(&mut self) {
        if !self.rdr2.pending() {
            self.retry_game = None;
            return;
        }
        let now = self.desk.clock();
        match self.rdr2.restore(&|| self.desk.is_running(RDR2)) {
            Ok(true) => {
                self.retry_game = None;
                log!("RDR2: vídeo original de volta");
            }
            Ok(false) => self.retry_game = Some((now + RDR2_RETRY, RDR2_RETRY)),
            Err(e) => {
                let pause = self.retry_game.map_or(RDR2_RETRY, |(_, last)| (last * 2).min(Duration::from_secs(60)));
                if self.retry_game.is_none() {
                    log!("RDR2: {e:?}");
                }
                self.retry_game = Some((now + pause, pause));
            }
        }
    }

    /// The launcher ended while Console Mode's own menu was the starting point: back to that menu.
    pub(super) fn back_to_menu(&mut self, lost: bool) {
        let Some(active) = self.active.as_mut() else { return };
        active.open = None;
        if active.game.is_program() {
            self.change_game(crate::games::GameKey::None);
        }
        self.view.menu = true;
        (self.view.launcher, self.view.opening, self.view.overdue, self.view.pointer) = (None, false, false, None);
        self.show();
        self.tell(Event::LauncherClosed { lost });
        log!("Sessão: de volta ao menu do Console Mode (launcher perdido={lost})");
    }

    pub(super) fn is_big_picture(&self) -> bool {
        self.view.launcher == Some(LauncherId::BigPicture)
    }
}
