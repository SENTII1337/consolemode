//! A session from the desktop to console mode and back: what is happening, what can be asked for, and why
//! something didn't work. [`crate::engine`] does the work.

use crate::config::Config;
use crate::display::{Mode, Rect};
use crate::display_trial::Decision;
use crate::games::GameKey;
use crate::launcher::{LaunchError, LauncherId};
use crate::launcher_pointer::PointerTarget;
use crate::rtss_overlay::FpsOverlayLayout;
use crate::tv::{TvControl, TvError};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Phase {
    #[default]
    Desktop,
    Entering,
    Console,
    Restoring,
    /// A saved desktop is still waiting to be put back. Nothing new starts until it is, or until the user
    /// decides to keep things as they are.
    Recovery,
}

impl Phase {
    pub fn can_become(self, next: Phase) -> bool {
        use Phase::*;
        matches!(
            (self, next),
            (Desktop, Entering | Restoring | Recovery)
                | (Entering, Console | Restoring | Desktop)
                | (Console, Restoring)
                | (Restoring, Desktop | Recovery)
                | (Recovery, Restoring | Desktop)
        )
    }

    pub fn is_changing(self) -> bool {
        matches!(self, Phase::Entering | Phase::Restoring)
    }
}

/// What the engine is doing, for the progress line.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Step {
    Checking,
    SavingDesktop,
    TurningOnTv,
    Screens,
    Picture,
    Sound,
    Extras,
    OpeningLauncher,
    ClosingLauncher,
    RestoringScreens,
    RestoringSound,
    RestoringRest,
}

/// One thing a session changes and puts back.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Part {
    Screens,
    Sound,
    Icons,
    Pointer,
    Hdr,
    RefreshRate,
    FrameLimit,
    PowerPlan,
    Notifications,
    Curtains,
    Launcher,
    Television,
    /// The picture settings a game keeps in a file of its own.
    GameSettings,
    /// A test of a screen mode that was cut short.
    PictureTest,
    /// The record of the session itself.
    Record,
}

/// Why console mode didn't start or a request couldn't be done. The interface has a sentence for each one
/// and, where there is something to do about it, the button for it.
#[derive(Clone, Debug, PartialEq)]
pub enum Problem {
    /// The PC is locked, or another account is using it.
    NotAtThePc,
    /// Another account's session is using the screens.
    ScreensInUse,
    /// The last desktop has to be restored, or let go, first.
    RestoreFirst,
    NoScreenChosen,
    ScreenMissing,
    ScreenDidNotTurnOn,
    ModeRefused(Mode),
    /// Nobody said they could see the game screen.
    NotConfirmed,
    /// Windows' own picture of the desktop is incomplete, so there would be no way back.
    DesktopUnreadable,
    RecordNotSaved(String),
    CurtainsRefused,
    Television(TvError),
    Launcher(LauncherId, LaunchError),
    CalledOff,
    /// The request makes no sense any more, such as a change to a session that just ended.
    NotNow,
    Failed(String),
}

/// The engine waits for an answer, given on the screen the question is about.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Question {
    pub id: u64,
    pub seconds: u32,
    pub area: Rect,
    pub asked: Asked,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Asked {
    /// First time with this combination of screens: can you see this one?
    Setup,
    /// A new mode or HDR: keep it?
    Picture,
}

#[derive(Clone, Debug, PartialEq)]
pub struct GameScreen {
    pub id: String,
    pub title: String,
    pub area: Rect,
    pub mode: Option<Mode>,
    pub hdr: Option<bool>,
}

#[derive(Clone, Debug, PartialEq)]
pub struct PlayedGame {
    pub key: GameKey,
    pub name: Option<String>,
    /// Its own settings are in effect.
    pub has_profile: bool,
}

/// The record of a session that didn't get to its end.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Unfinished {
    /// ISO 8601; empty when unknown.
    pub started_at: String,
    pub readable: bool,
}

/// Everything the interface shows about the session. A new one is sent whenever something in it changes.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct View {
    pub phase: Phase,
    pub step: Option<Step>,
    pub question: Option<Question>,
    /// The open launcher. None during a session: Console Mode's own menu is in front.
    pub launcher: Option<LauncherId>,
    /// It was started, but isn't on screen yet.
    pub opening: bool,
    /// It takes longer than launchers usually do.
    pub overdue: bool,
    /// Closing the launcher comes back to Console Mode's menu, not to the desktop.
    pub menu: bool,
    pub screen: Option<GameScreen>,
    /// The game screen is off or unplugged right now.
    pub screen_lost: bool,
    /// Friendly id of the output the session switched to.
    pub output: Option<String>,
    pub waiting_for_sound: bool,
    /// The limit this session set in RTSS; 0 for none.
    pub fps_limit: u32,
    pub game: Option<PlayedGame>,
    /// Where the controller works as a mouse.
    pub pointer: Option<PointerTarget>,
    /// Things other than the screens that couldn't be put back yet.
    pub pending: Vec<Part>,
    pub unfinished: Option<Unfinished>,
}

impl View {
    pub fn in_session(&self) -> bool {
        self.phase == Phase::Console
    }
}

#[derive(Clone, Debug)]
pub enum Event {
    View(Box<View>),
    /// Console mode didn't start. The desktop is back, unless the phase says Recovery.
    NotStarted(Problem),
    /// A request during the session failed; the session goes on.
    Refused(Problem),
    /// One extra of the session didn't work, and the session goes on without it.
    Skipped(Part),
    /// Someone confirmed seeing the game screen with this setup ([`Config::setup_key`]).
    SetupConfirmed(String),
    /// The same for one picture on one screen ([`picture_key`]).
    PictureConfirmed(String),
    PictureTried(Decision),
    /// The launcher was closed. `lost`: it never got as far as showing a window.
    LauncherClosed {
        lost: bool,
    },
    /// The TV answered at a new address: these are its settings now.
    TelevisionMoved(Box<TvControl>),
    HistoryChanged,
    /// Back on the desktop. The list names what couldn't be put back.
    Back(Vec<Part>),
}

/// Names one picture on one screen, for not asking about the same one twice.
pub fn picture_key(screen: &str, mode: &Mode, hdr: Option<bool>) -> String {
    format!("{}|{}|{}", screen.to_lowercase(), mode.key(), if hdr == Some(true) { "hdr" } else { "sdr" })
}

#[derive(Debug)]
pub enum Command {
    /// `ask`: these screens were never used together before, so someone has to say they see the picture.
    Start {
        config: Box<Config>,
        ask: bool,
    },
    /// From Console Mode's menu inside a session: opens the launcher this config names.
    Launch(Box<Config>),
    /// Tries a mode or HDR and keeps it only when someone says so. Outside a session it stays on the desktop.
    Try {
        screen: String,
        mode: Option<Mode>,
        hdr: Option<bool>,
    },
    Stop,
    /// Finishes what an earlier session left undone. Automatic attempts are counted and limited.
    Recover {
        automatic: bool,
    },
    /// Gives up the saved desktop: things stay as they are now, and its record is moved aside.
    KeepDesktop,
    /// Turns on every connected screen, side by side.
    TurnOnScreens,
    /// Endpoint id of an output: for the rest of the session, or for good outside one.
    Output(String),
    Limit(u32),
    Counter(String, FpsOverlayLayout),
    /// The settings changed. A running session takes over what can change on the way.
    Settings(Box<Config>),
    /// JoyChromium was opened over the game: it leaves full screen with the session.
    BrowserOpened,
    /// Something about the PC changed; see [`crate::engine::Nudge`].
    Look,
    Quit,
}
