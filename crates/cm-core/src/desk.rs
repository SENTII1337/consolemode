//! What a session needs from the PC it runs on. `cm-platform` has the real one. The design preview uses a
//! pretend one, so the whole app can be seen working without touching a screen, a sound or a setting.

use std::sync::Arc;
use std::sync::atomic::AtomicBool;
use std::time::Duration;

use crate::audio::AudioPort;
use crate::borrowed::{FrameLimiter, PowerPlans, TextSetting};
use crate::config::Config;
use crate::desktop_icons::DesktopIcon;
use crate::display::{Mode, Rect};
use crate::game_screen::Displays;
use crate::launcher::{ExitRule, LaunchError, LauncherId, Look};
use crate::launcher_pointer::PointerTarget;
use crate::rtss_overlay::{FpsOverlayLayout, HardwareSample};
use crate::samsung::WakeProof;
use crate::tv::{TurnedOn, TvControl, TvError};

pub trait Desk {
    /// Whether this account is the one at the PC, with the PC unlocked. Asked before every change.
    fn may_control(&self) -> bool;
    /// Takes the screens for this account, and has someone watch over them until they are released. False:
    /// another account's session has them.
    fn claim(&mut self) -> bool;
    fn release(&mut self);
    /// Whether the app starts by itself the next time this account signs in, to put the desktop back after a
    /// power cut. On as long as there is a desktop to put back.
    fn recover_at_sign_in(&self, on: bool);
    /// Time since the program started. It doesn't jump when the clock is changed.
    fn clock(&self) -> Duration;
    /// Local date and time, ISO 8601.
    fn stamp(&self) -> String;

    fn displays(&self) -> &dyn Displays;
    /// The modes a screen that is on offers now.
    fn modes(&self, name: &str) -> Vec<Mode>;
    fn audio(&self) -> &dyn AudioPort;
    fn variable_refresh(&self) -> &dyn TextSetting;
    fn power_plans(&self) -> &dyn PowerPlans;
    fn notifications(&self) -> &dyn TextSetting;

    /// RTSS and the helper that changes its limit. None when either is missing.
    fn limiter(&mut self, config: &Config) -> Option<Arc<dyn FrameLimiter>>;
    fn show_counter(&mut self, config: &Config, style: &str, layout: &FpsOverlayLayout);
    fn clear_counter(&mut self);
    /// What the counter measured last.
    fn hardware(&self) -> Option<HardwareSample>;

    /// Covers these areas with black. False when one of them couldn't be; then none is.
    fn show_curtains(&self, areas: &[Rect]) -> bool;
    fn close_curtains(&self);

    fn icons(&self) -> Option<Vec<DesktopIcon>>;
    fn icons_showing(&self) -> Option<bool>;
    fn show_icons(&self, show: bool) -> Result<(), String>;
    /// Puts icons back in the background, once the desktop has settled.
    fn move_icons_back(&mut self, icons: Vec<DesktopIcon>);
    /// Stops that: a new session begins.
    fn leave_icons(&mut self);

    fn pointer(&self) -> Option<(i32, i32)>;
    fn move_pointer(&self, to: (i32, i32)) -> bool;
    fn is_on_screen(&self, at: (i32, i32)) -> bool;

    /// `screen`: stable id of the game screen the TV should show.
    fn turn_on_tv(&self, tv: &TvControl, screen: &str, called_off: Arc<AtomicBool>) -> Result<TurnedOn, TvError>;
    fn tv_to_desktop(&self, tv: &TvControl) -> Result<(), TvError>;
    /// Only for the TV this session woke. False: something no longer matches, and it stays on.
    fn tv_to_standby(&self, tv: &TvControl, proof: &WakeProof) -> Result<bool, TvError>;

    /// Whether the launcher could be opened. Asked before anything changes.
    fn require(&self, launcher: &LauncherId, config: &Config) -> Result<(), LaunchError>;
    /// None: Console Mode's own menu, which opens nothing.
    fn launch(&mut self, launcher: &LauncherId, config: &Config) -> Result<Option<Box<dyn Launched>>, LaunchError>;
    fn bring_forward(&self, window: isize) -> bool;
    fn is_running(&self, program: &str) -> bool;

    fn steam_is_running(&self) -> bool;
    fn close_big_picture(&self);
    fn close_steam_to_tray(&self);
    /// The game Steam says is running; 0 for none, None when it doesn't say.
    fn steam_game(&self) -> Option<u32>;
    /// Steam itself is alive and calls that game running, which its last word alone doesn't prove.
    fn confirms_game(&self, app: u32) -> bool;
    fn game_name(&self, app: u32) -> Option<String>;
    /// The desktop launcher of the game Steam is starting, when it is one that needs a mouse.
    fn steam_pointer(&mut self) -> Option<PointerTarget>;
    /// JoyChromium leaves full screen and keeps its tabs.
    fn browser_to_window(&self);
}

/// A launcher this session opened.
pub trait Launched {
    fn rule(&self) -> ExitRule;
    fn look(&mut self, now: Duration) -> Look;
    /// Puts its window on the game screen.
    fn place(&self, window: isize, area: Rect) -> bool;
    /// Whether the window has to be brought forward too. Full-screen launchers do that themselves.
    fn needs_focus(&self) -> bool;
    /// Path of the game itself, when it is certain enough for its own settings and play time.
    fn game_program(&self) -> Option<String>;
    fn program_name(&self) -> Option<String>;
    fn pointer(&self) -> Option<PointerTarget>;
    /// Closes what the session opened, politely.
    fn leave(&self);
}
