//! Runs a session: into console mode, through it, and back. One thread does everything in order. The
//! interface asks through a [`Handle`] and hears back through [`Event`]s.
//!
//! The way in saves the desktop first and changes things only after that. Any failure from then on leads
//! to the way back, which goes through every step even when one fails, and keeps the saved desktop until
//! it is confirmed to be there again.

mod enter;
mod games;
mod leave;
mod picture;
mod watch;

use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc::{Receiver, RecvTimeoutError, SyncSender, TrySendError, sync_channel};
use std::sync::{Arc, Condvar, Mutex, MutexGuard};
use std::time::{Duration, Instant};

use crate::audio::{AudioWatch, Roles};
use crate::borrowed::{HdrSession, LimitSession, PowerSession, QuietSession, VrrSession};
use crate::config::Config;
use crate::desk::{Desk, Launched};
use crate::display::Rect;
use crate::game_screen::Cancelled;
use crate::games::{Baseline, GameKey};
use crate::journal::{Journal, JournalStore, Leftover};
use crate::launcher::Presence;
use crate::log;
use crate::rdr2::Rdr2Sync;
use crate::samsung::WakeProof;
use crate::session::{Asked, Command, Event, Part, Phase, Problem, Question, Step, Unfinished, View};
use crate::tv::TvControl;

/// Something about the PC changed, so the engine should look again.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Nudge {
    Displays,
    Sound,
    /// This account got the PC back.
    Back,
}

#[derive(Default)]
struct Requests {
    view: View,
    /// The interface has heard how the PC was found. It opens nothing before that, so the first view is
    /// sent even though a PC with nothing left over looks exactly like the one assumed until then.
    told: bool,
    /// A start, a launch or a test is waiting or running.
    forward: bool,
    /// The way back is waiting or running. It is never called off.
    back: bool,
    answer: Option<(u64, bool)>,
    nudges: Vec<Nudge>,
}

/// What both sides see. The interface can call off a running start here without waiting for the engine.
#[derive(Default)]
struct Shared {
    requests: Mutex<Requests>,
    changed: Condvar,
    called_off: Arc<AtomicBool>,
}

impl Shared {
    fn lock(&self) -> MutexGuard<'_, Requests> {
        self.requests.lock().unwrap_or_else(|e| e.into_inner())
    }

    fn is_called_off(&self) -> bool {
        self.called_off.load(Ordering::Acquire)
    }

    fn finish(&self, change: impl FnOnce(&mut Requests)) {
        let mut requests = self.lock();
        change(&mut requests);
        if !requests.back {
            self.called_off.store(false, Ordering::Release);
        }
        drop(requests);
        self.changed.notify_all();
    }
}

/// The interface's side.
#[derive(Clone)]
pub struct Handle {
    commands: SyncSender<Command>,
    shared: Arc<Shared>,
}

impl Handle {
    pub fn view(&self) -> View {
        self.shared.lock().view.clone()
    }

    /// Asks for something new. False: a start, a test or the way back is under way, and this one is dropped.
    pub fn forward(&self, command: Command) -> bool {
        let mut requests = self.shared.lock();
        if requests.forward || requests.back {
            return false;
        }
        requests.forward = true;
        self.shared.called_off.store(false, Ordering::Release);
        drop(requests);
        let sent = self.commands.try_send(command).is_ok();
        if !sent {
            self.shared.finish(|r| r.forward = false);
        }
        sent
    }

    /// Back to the desktop. Asking twice is asking once, and a start still under way is called off.
    pub fn back(&self) {
        self.restore(Command::Stop);
    }

    pub fn recover(&self, automatic: bool) {
        self.restore(Command::Recover { automatic });
    }

    fn restore(&self, command: Command) {
        let mut requests = self.shared.lock();
        if requests.back {
            return;
        }
        requests.back = true;
        self.shared.called_off.store(true, Ordering::Release);
        drop(requests);
        self.shared.changed.notify_all();
        if self.commands.try_send(command).is_err() {
            self.shared.finish(|r| r.back = false);
        }
    }

    /// Stops a start that is under way, which then goes back. Used when the PC is locked or goes to sleep.
    pub fn call_off(&self) {
        if self.shared.lock().forward {
            self.shared.called_off.store(true, Ordering::Release);
        }
        self.shared.changed.notify_all();
    }

    /// The answer to one question. An answer to an older question is ignored.
    pub fn answer(&self, question: u64, yes: bool) {
        self.shared.lock().answer = Some((question, yes));
        self.shared.changed.notify_all();
    }

    /// A small change during a session, done in turn.
    pub fn send(&self, command: Command) {
        if let Err(TrySendError::Full(c)) = self.commands.try_send(command) {
            log!("Sessão: fila cheia, pedido ignorado: {c:?}");
        }
    }

    /// Windows repeats its notices many times; only one waits in line.
    pub fn nudge(&self, nudge: Nudge) {
        let mut requests = self.shared.lock();
        let first = requests.nudges.is_empty();
        if !requests.nudges.contains(&nudge) {
            requests.nudges.push(nudge);
        }
        drop(requests);
        if first && self.commands.try_send(Command::Look).is_err() {
            self.shared.lock().nudges.clear();
        }
    }

    /// Waits until nothing is under way any more, for callers that report the outcome.
    pub fn settled(&self, limit: Duration) -> View {
        let until = Instant::now() + limit;
        let mut requests = self.shared.lock();
        while (requests.forward || requests.back) && Instant::now() < until {
            requests = self.shared.changed.wait_timeout(requests, Duration::from_millis(500)).unwrap_or_else(|e| e.into_inner()).0;
        }
        requests.view.clone()
    }
}

/// A handle without an engine behind it, for looking at the interface: every request is ignored.
pub fn idle() -> Handle {
    let (commands, inbox) = sync_channel(64);
    let shared = Arc::new(Shared::default());
    let requests = shared.clone();
    let _ = std::thread::Builder::new().name("no engine".into()).spawn(move || {
        while inbox.recv().is_ok() {
            requests.finish(|r| (r.forward, r.back) = (false, false));
        }
    });
    Handle { commands, shared }
}

/// Starts the engine. `desk` is made on its thread, because some of what it holds belongs to one thread.
pub fn start<D: Desk>(
    data: PathBuf,
    documents: Option<PathBuf>,
    desk: impl FnOnce() -> D + Send + 'static,
    publish: impl Fn(Event) + Send + 'static,
) -> std::io::Result<(Handle, std::thread::JoinHandle<()>)> {
    let (commands, inbox) = sync_channel(64);
    let shared = Arc::new(Shared::default());
    let handle = Handle { commands, shared: shared.clone() };
    let thread = std::thread::Builder::new()
        .name("engine".into())
        .spawn(move || Engine::new(data, documents, desk(), shared, Box::new(publish)).run(&inbox))?;
    Ok((handle, thread))
}

struct Engine<D: Desk> {
    desk: D,
    data: PathBuf,
    shared: Arc<Shared>,
    publish: Box<dyn Fn(Event)>,
    record: JournalStore,
    hdr: HdrSession,
    vrr: VrrSession,
    power: PowerSession,
    quiet: QuietSession,
    limit: LimitSession,
    rdr2: Rdr2Sync,
    view: View,
    active: Option<Active>,
    clock: crate::games::PlayClock,
    questions: u64,
    /// The way back was cut short by a lock or another user, and goes on when this account is back. True: it
    /// was an automatic recovery, whose attempts are counted.
    resume: Option<bool>,
    /// The settings outside a session, for giving back what an earlier one left behind.
    settings: Config,
    /// Pictures someone confirmed seeing before (see [`picture_key`](crate::session::picture_key)).
    pictures: Vec<String>,
    /// When to try again to give a game its own settings back, and the pause after that.
    retry_game: Option<(Duration, Duration)>,
}

/// What this session knows. The parts needed after a crash are in its journal.
struct Active {
    config: Config,
    journal: Journal,
    /// Stable id of the game screen.
    focus: String,
    /// The game screen's place on the desktop, None while unknown.
    area: Option<Rect>,
    sound: Option<AudioWatch>,
    open: Option<Open>,
    tv: Option<TvControl>,
    proof: Option<WakeProof>,
    parks: u32,
    parked: Option<Duration>,
    /// The pointer was moved in this session, so it goes back at the end.
    moved: bool,
    /// Where the black curtains are; empty when there are none.
    curtains: Vec<Rect>,
    browser: bool,
    limited: bool,
    game: GameKey,
    baseline: Option<Baseline>,
}

struct Open {
    running: Box<dyn Launched>,
    presence: Presence,
    since: Duration,
    moves: u32,
    placed: bool,
}

impl Active {
    fn new(config: Config, journal: Journal, focus: String) -> Self {
        Self {
            config,
            journal,
            focus,
            area: None,
            sound: None,
            open: None,
            tv: None,
            proof: None,
            parks: 0,
            parked: None,
            moved: false,
            curtains: Vec::new(),
            browser: false,
            limited: false,
            game: GameKey::None,
            baseline: None,
        }
    }

    /// The sound may be changed only while there is a way back for it.
    fn may_change_sound(&self) -> bool {
        self.journal.backup_audio_defaults.as_ref().is_some_and(|r| r.console.is_some())
    }
}

impl<D: Desk> Engine<D> {
    fn new(data: PathBuf, documents: Option<PathBuf>, desk: D, shared: Arc<Shared>, publish: Box<dyn Fn(Event)>) -> Self {
        let snapshots = ["backup_monitores.cfg", "backup_monitores_meta.json", "backup_audio.txt"].map(|f| data.join(f)).to_vec();
        Self {
            record: JournalStore::new(data.join("session.json"), snapshots),
            hdr: HdrSession::new(&data),
            vrr: VrrSession::new(&data),
            power: PowerSession::new(&data),
            quiet: QuietSession::new(&data),
            limit: LimitSession::new(&data),
            rdr2: Rdr2Sync::new(&documents.unwrap_or_else(|| data.clone()), &data),
            desk,
            data,
            shared,
            publish,
            view: View::default(),
            active: None,
            clock: Default::default(),
            questions: 0,
            resume: None,
            settings: Config::default(),
            pictures: Vec::new(),
            retry_game: None,
        }
    }

    fn run(mut self, inbox: &Receiver<Command>) {
        let unfinished = self.unfinished();
        self.move_to(if unfinished.is_some() { Phase::Recovery } else { Phase::Desktop });
        loop {
            let next = match self.next_look() {
                Some(time) => inbox.recv_timeout(time),
                None => inbox.recv().map_err(|_| RecvTimeoutError::Disconnected),
            };
            match next {
                Ok(Command::Quit) | Err(RecvTimeoutError::Disconnected) => break,
                Ok(command) => self.handle(command),
                Err(RecvTimeoutError::Timeout) => self.watch(),
            }
        }
        if self.active.is_some() && self.desk.may_control() {
            self.go_back();
        }
    }

    fn handle(&mut self, command: Command) {
        match command {
            Command::Start { config, ask } => {
                self.enter(*config, ask);
                self.shared.finish(|r| r.forward = false);
            }
            Command::Launch(config) => {
                self.launch_from_menu(*config);
                self.shared.finish(|r| r.forward = false);
            }
            Command::Try { screen, mode, hdr } => {
                self.try_on_request(&screen, mode, hdr);
                self.shared.finish(|r| r.forward = false);
            }
            // the way back may have run already since this was asked for, because the launcher closed too
            Command::Stop | Command::Recover { .. } if !self.shared.lock().back => {}
            Command::Stop => self.go_back(),
            Command::Recover { automatic } => {
                self.recover(automatic);
                self.shared.finish(|r| r.back = false);
            }
            Command::KeepDesktop => self.keep_desktop(),
            Command::TurnOnScreens => {
                if self.active.is_none() && self.desk.may_control() {
                    let code = self.desk.displays().extend_all();
                    log!("Telas: todas ligadas a pedido (código {code})");
                }
            }
            Command::Output(endpoint) => self.use_output(&endpoint),
            Command::Limit(fps) => {
                if self.active.is_some()
                    && let Err(e) = self.set_limit(fps, false)
                {
                    log!("RTSS: {e}");
                    self.tell(Event::Skipped(Part::FrameLimit));
                }
            }
            Command::Counter(style, layout) => {
                if let Some(active) = &mut self.active {
                    active.config.fps_overlay = style;
                    active.config.fps_overlay_layout = layout;
                    self.desk.show_counter(&active.config, &active.config.fps_overlay, &active.config.fps_overlay_layout);
                }
            }
            Command::Settings(config) => self.take_settings(*config),
            Command::BrowserOpened => {
                if let Some(active) = &mut self.active {
                    active.browser = true;
                }
            }
            Command::Look => self.look_again(),
            Command::Quit => {}
        }
    }

    // ── what the interface sees ────────────────────────────────────────────────────────────────

    fn tell(&self, event: Event) {
        (self.publish)(event);
    }

    fn show(&self) {
        let mut requests = self.shared.lock();
        if requests.told && requests.view == self.view {
            return;
        }
        requests.told = true;
        requests.view = self.view.clone();
        drop(requests);
        self.shared.changed.notify_all();
        self.tell(Event::View(Box::new(self.view.clone())));
    }

    fn move_to(&mut self, next: Phase) {
        let now = self.view.phase;
        if now != next {
            if !now.can_become(next) {
                log!("Sessão: passagem inesperada de {now:?} para {next:?}");
            }
            log!("evento=sessao anterior={now:?} fase={next:?}");
        }
        if matches!(next, Phase::Desktop | Phase::Recovery) {
            self.view = View { unfinished: self.unfinished(), pending: self.pending(), ..View::default() };
        }
        self.view.phase = next;
        self.view.step = None;
        self.show();
    }

    fn at(&mut self, step: Step) {
        self.view.step = Some(step);
        self.show();
    }

    // ── waiting and asking ─────────────────────────────────────────────────────────────────────

    /// Waits, unless the operation is called off or this account loses the PC.
    fn pause(&self, time: Duration) -> Result<(), Cancelled> {
        let until = Instant::now() + time;
        loop {
            if self.shared.is_called_off() || !self.desk.may_control() {
                return Err(Cancelled);
            }
            let left = until.saturating_duration_since(Instant::now());
            if left.is_zero() {
                return Ok(());
            }
            drop(self.shared.changed.wait_timeout(self.shared.lock(), left.min(Duration::from_millis(200))));
        }
    }

    fn go_on(&self) -> Result<(), Problem> {
        self.pause(Duration::ZERO).map_err(|_| self.stopped())
    }

    fn stopped(&self) -> Problem {
        if self.desk.may_control() { Problem::CalledOff } else { Problem::NotAtThePc }
    }

    /// Asks on the screen in question. No answer in time counts as no: whoever can't see it can't answer.
    fn ask(&mut self, area: Rect, asked: Asked) -> bool {
        let seconds = crate::display_trial::CONFIRM_SECONDS;
        self.questions += 1;
        let id = self.questions;
        self.view.question = Some(Question { id, seconds, area, asked });
        self.show();
        let until = Instant::now() + Duration::from_secs(seconds.into());
        let yes = loop {
            if let Some((_, yes)) = self.shared.lock().answer.take_if(|(question, _)| *question == id) {
                break yes;
            }
            if Instant::now() >= until || self.pause(Duration::from_millis(50)).is_err() {
                break false;
            }
        };
        self.view.question = None;
        self.show();
        yes
    }

    // ── what is left from before ───────────────────────────────────────────────────────────────

    fn trial_file(&self) -> PathBuf {
        self.data.join("display-trial.json")
    }

    /// The saved desktop that still has to be put back, if there is one.
    fn unfinished(&self) -> Option<Unfinished> {
        match self.record.read() {
            Leftover::Session(journal) => Some(Unfinished { started_at: journal.started_at, readable: true }),
            Leftover::Unreadable(why) => {
                log!("Recuperação: {why}");
                Some(Unfinished { started_at: String::new(), readable: false })
            }
            Leftover::None => self.trial_file().exists().then(|| Unfinished { started_at: String::new(), readable: true }),
        }
    }

    fn pending(&self) -> Vec<Part> {
        [
            (self.hdr.pending(), Part::Hdr),
            (self.vrr.pending(), Part::RefreshRate),
            (self.limit.pending(), Part::FrameLimit),
            (self.power.pending(), Part::PowerPlan),
            (self.quiet.pending(), Part::Notifications),
            (self.rdr2.pending(), Part::GameSettings),
            (self.trial_file().exists(), Part::PictureTest),
        ]
        .into_iter()
        .filter_map(|(pending, part)| pending.then_some(part))
        .collect()
    }

    fn has_leftovers(&self) -> bool {
        self.view.phase == Phase::Recovery || !self.pending().is_empty()
    }
}

/// Sets the session's outputs, with the intent on record first.
fn change_sound(journal: &mut Journal, path: &std::path::Path, audio: &dyn crate::audio::AudioPort, roles: &Roles) -> Result<(), String> {
    journal.apply_audio(audio, roles, &|j| j.write(path))?;
    // the change itself is done; only its receipt is missing
    if let Err(e) = journal.write(path) {
        log!("Diário de áudio: falha ao registrar a saída ({e})");
    }
    Ok(())
}
