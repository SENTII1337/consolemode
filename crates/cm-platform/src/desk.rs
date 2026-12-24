//! The real PC behind a session: connects [`cm_core::desk::Desk`] to Windows.

use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

use cm_core::audio::AudioPort;
use cm_core::borrowed::{FrameLimiter, PowerPlans, TextSetting};
use cm_core::config::Config;
use cm_core::desk::{Desk, Launched};
use cm_core::desktop_icons::{self as icon_rules, DesktopIcon};
use cm_core::display::{Mode, Rect};
use cm_core::game_screen::{Displays, unique};
use cm_core::launcher::{ExitRule, LaunchError, LauncherId, Look};
use cm_core::launcher_pointer::PointerTarget;
use cm_core::log;
use cm_core::rtss_overlay::{FpsOverlayLayout, HardwareSample};
use cm_core::samsung::WakeProof;
use cm_core::tv::{START_APPROVAL, STOP_TIMEOUT, TurnedOn, TvControl, TvError};

use crate::audio::WindowsAudio;
use crate::borrowed_settings::{QuietNotifications, VariableRefresh, WindowsPowerPlans};
use crate::displays::{self, WindowsDisplays};
use crate::guard::Guard;
use crate::launchers::{self, Running};
use crate::rtss::{Counter, Overlay, Rtss};
use crate::session::{self, HardwareLock};
use crate::shell::Shell;
use crate::{desktop_icons, helper_apps, pointer, processes, registration, steam, system, tv, windows_list};

/// Explorer may rearrange the icons for several seconds after a change of screens.
const ICON_PAUSES: [Duration; 3] = [Duration::from_millis(1500), Duration::from_millis(2500), Duration::from_millis(4000)];

/// Lives on the engine's thread: the hardware lock belongs to the thread that took it.
pub struct WindowsDesk {
    data: PathBuf,
    tools: PathBuf,
    started: Instant,
    shell: Arc<Shell>,
    lock: Option<HardwareLock>,
    guard: Option<Guard>,
    rtss: Option<(String, Arc<Rtss>)>,
    overlay: Overlay,
    steam: steam::PointerReader,
    icons: Arc<(AtomicU64, Mutex<()>)>,
    name: Mutex<Option<(u32, Option<String>)>>,
}

impl WindowsDesk {
    /// `tools`: where the helper that changes RTSS' limit is kept. The overlay is shared with the session
    /// panel, which shows the values it measures.
    pub fn new(data: PathBuf, tools: PathBuf, shell: Arc<Shell>, overlay: Overlay) -> Self {
        Self {
            data,
            tools,
            shell,
            overlay,
            started: Instant::now(),
            lock: None,
            guard: None,
            rtss: None,
            steam: steam::PointerReader::default(),
            icons: Arc::default(),
            name: Mutex::default(),
        }
    }

    fn rtss(&mut self, config: &Config) -> Option<Arc<Rtss>> {
        if let Some((_, known)) =
            self.rtss.as_ref().filter(|(chosen, r)| *chosen == config.rtss_path && r.program.is_file() && r.can_limit())
        {
            return Some(known.clone());
        }
        let found = Arc::new(Rtss::find(&config.rtss_path, &self.tools)?);
        self.rtss = Some((config.rtss_path.clone(), found.clone()));
        Some(found)
    }
}

impl Desk for WindowsDesk {
    fn may_control(&self) -> bool {
        session::is_interactive()
    }

    fn claim(&mut self) -> bool {
        if self.lock.is_none() {
            self.lock = HardwareLock::acquire().ok();
            self.guard = self.lock.as_ref().map(|_| Guard::post());
            self.shell.follow_programs(self.lock.is_some());
        }
        self.lock.is_some()
    }

    fn release(&mut self) {
        (self.lock, self.guard) = (None, None);
        self.shell.follow_programs(false);
    }

    fn recover_at_sign_in(&self, on: bool) {
        if let Ok(program) = std::env::current_exe() {
            registration::recover_at_sign_in(&program, on);
        }
    }

    fn clock(&self) -> Duration {
        self.started.elapsed()
    }

    fn stamp(&self) -> String {
        system::stamp()
    }

    fn displays(&self) -> &dyn Displays {
        &WindowsDisplays
    }

    fn modes(&self, name: &str) -> Vec<Mode> {
        displays::supported_modes(name)
    }

    fn audio(&self) -> &dyn AudioPort {
        &WindowsAudio
    }

    fn variable_refresh(&self) -> &dyn TextSetting {
        &VariableRefresh
    }

    fn power_plans(&self) -> &dyn PowerPlans {
        &WindowsPowerPlans
    }

    fn notifications(&self) -> &dyn TextSetting {
        &QuietNotifications
    }

    fn limiter(&mut self, config: &Config) -> Option<Arc<dyn FrameLimiter>> {
        self.rtss(config).filter(|r| r.can_limit()).map(|r| r as Arc<dyn FrameLimiter>)
    }

    fn show_counter(&mut self, config: &Config, style: &str, layout: &FpsOverlayLayout) {
        let Some(rtss) = self.rtss(config) else { return self.overlay.clear() };
        let interval = Duration::from_secs(if config.low_resource_mode { 3 } else { 1 });
        self.overlay.show(rtss, Counter { style: style.into(), layout: layout.clone(), interval });
    }

    fn clear_counter(&mut self) {
        self.overlay.clear();
    }

    fn hardware(&self) -> Option<HardwareSample> {
        self.overlay.sample()
    }

    fn show_curtains(&self, areas: &[Rect]) -> bool {
        self.shell.show_curtains(areas)
    }

    fn close_curtains(&self) {
        self.shell.close_curtains();
    }

    fn icons(&self) -> Option<Vec<DesktopIcon>> {
        desktop_icons::read().inspect_err(|e| log!("Ícones da área de trabalho: {e}")).ok()
    }

    fn icons_showing(&self) -> Option<bool> {
        desktop_icons::showing().inspect_err(|e| log!("Ícones da área de trabalho: {e}")).ok()
    }

    fn show_icons(&self, show: bool) -> Result<(), String> {
        desktop_icons::set_hidden(!show).map(|_| ())
    }

    fn move_icons_back(&mut self, icons: Vec<DesktopIcon>) {
        let state = self.icons.clone();
        let mine = state.0.fetch_add(1, Ordering::AcqRel) + 1;
        let work = move || {
            let mut total = 0;
            for pause in ICON_PAUSES {
                std::thread::sleep(pause);
                // a new session may be recording the desktop: then these icons are its business
                let _held = state.1.lock().unwrap_or_else(|e| e.into_inner());
                if state.0.load(Ordering::Acquire) != mine {
                    return;
                }
                let moved = desktop_icons::read().and_then(|now| {
                    let moves = icon_rules::moves(&icons, &now);
                    if moves.is_empty() { Ok(0) } else { desktop_icons::move_icons(&moves) }
                });
                match moved {
                    Ok(count) => total += count,
                    Err(e) => {
                        log!("Ícones da área de trabalho: {e}");
                        break;
                    }
                }
            }
            log!("Ícones da área de trabalho: {total} reposicionados");
        };
        let _ = std::thread::Builder::new().name("icons".into()).spawn(work);
    }

    fn leave_icons(&mut self) {
        let _held = self.icons.1.lock().unwrap_or_else(|e| e.into_inner());
        self.icons.0.fetch_add(1, Ordering::AcqRel);
    }

    fn pointer(&self) -> Option<(i32, i32)> {
        pointer::position()
    }

    fn move_pointer(&self, to: (i32, i32)) -> bool {
        pointer::move_to(to.0, to.1)
    }

    fn is_on_screen(&self, at: (i32, i32)) -> bool {
        pointer::is_on_screen(at.0, at.1)
    }

    fn turn_on_tv(&self, settings: &TvControl, screen: &str, called_off: Arc<AtomicBool>) -> Result<TurnedOn, TvError> {
        let limit = tv::Limit::new(tv::time_for(settings, false), called_off);
        tv::turn_on(
            &tv::Request {
                tv: settings,
                screen,
                input: &|| hdmi_input(screen),
                approval: START_APPROVAL,
                data: &self.data,
                stage: &|_| {},
            },
            &limit,
        )
    }

    fn tv_to_desktop(&self, settings: &TvControl) -> Result<(), TvError> {
        tv::go_back(settings, &self.data, &tv::Limit::new(STOP_TIMEOUT, Arc::default()))
    }

    fn tv_to_standby(&self, settings: &TvControl, proof: &WakeProof) -> Result<bool, TvError> {
        tv::standby(settings, proof, &self.data, &tv::Limit::new(STOP_TIMEOUT, Arc::default()))
    }

    fn require(&self, launcher: &LauncherId, config: &Config) -> Result<(), LaunchError> {
        launchers::require(launcher, config)
    }

    fn launch(&mut self, launcher: &LauncherId, config: &Config) -> Result<Option<Box<dyn Launched>>, LaunchError> {
        let shell = self.shell.clone();
        let ended = Arc::new(move || shell.programs_changed());
        Ok(launchers::start(launcher, config, ended)?.map(|r| Box::new(r) as Box<dyn Launched>))
    }

    fn bring_forward(&self, window: isize) -> bool {
        windows_list::activate(window)
    }

    fn is_running(&self, program: &str) -> bool {
        processes::is_running(program)
    }

    fn steam_is_running(&self) -> bool {
        steam::is_running()
    }

    fn close_big_picture(&self) {
        steam::close_big_picture(Duration::from_secs(6));
    }

    fn close_steam_to_tray(&self) {
        steam::close_window_to_tray();
    }

    fn steam_game(&self) -> Option<u32> {
        steam::running_game()
    }

    fn confirms_game(&self, app: u32) -> bool {
        steam::confirms_game(app)
    }

    fn game_name(&self, app: u32) -> Option<String> {
        let mut known = self.name.lock().unwrap_or_else(|e| e.into_inner());
        if known.as_ref().is_none_or(|(id, _)| *id != app) {
            *known = Some((app, steam::game_name(app)));
        }
        known.as_ref().and_then(|(_, name)| name.clone())
    }

    fn steam_pointer(&mut self) -> Option<PointerTarget> {
        self.steam.read(self.started.elapsed()).map(PointerTarget::Launcher)
    }

    fn browser_to_window(&self) {
        helper_apps::return_to_window();
    }
}

/// The HDMI input a screen says it is on. It is read anew every time: the TV may still be starting.
pub fn hdmi_input(screen: &str) -> Option<u8> {
    unique(&WindowsDisplays.screens(), screen).and_then(|s| s.hdmi_input)
}

/// Where the helper for RTSS' limit is kept.
pub fn tools(data: &Path) -> PathBuf {
    data.join("tools")
}

impl Launched for Running {
    fn rule(&self) -> ExitRule {
        Running::rule(self)
    }

    fn look(&mut self, now: Duration) -> Look {
        Running::look(self, now)
    }

    fn place(&self, window: isize, area: Rect) -> bool {
        windows_list::is_on(window, area) || {
            Running::place(self, window, area);
            windows_list::is_on(window, area)
        }
    }

    fn needs_focus(&self) -> bool {
        Running::needs_focus(self)
    }

    fn game_program(&self) -> Option<String> {
        Running::game_program(self)
    }

    fn program_name(&self) -> Option<String> {
        Running::program_name(self).map(str::to_string)
    }

    fn pointer(&self) -> Option<PointerTarget> {
        Running::pointer(self)
    }

    fn leave(&self) {
        Running::leave(self);
    }
}
