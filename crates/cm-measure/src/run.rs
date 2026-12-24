//! One measured build: its own folder, its starts, its quiet moments and its way into console mode.

use std::fs::{self, OpenOptions};
use std::io::{Read, Write};
use std::path::PathBuf;
use std::process::{Child, Command, Stdio};
use std::thread::sleep;
use std::time::{Duration, Instant};

use cm_core::config::Config;
use cm_core::game_screen::Displays;
use cm_core::launcher::{CustomApp, LauncherId};
use cm_platform::{control, displays::WindowsDisplays, processes, session, system, windows_list};
use serde_json::{Map, Value, json};

use crate::pretend::{self, Games};
use crate::sample::{Observed, between};

const TRAY: &str = "--tray";
/// A program that isn't ready by then never will be.
const PATIENCE: Duration = Duration::from_secs(60);

pub struct Plan {
    program: PathBuf,
    label: String,
    seconds: u64,
    settle: u64,
    starts: usize,
    sessions: usize,
    out: Option<PathBuf>,
}

impl Plan {
    pub fn parse(arguments: &[String]) -> Result<Self, String> {
        let mut plan = Self { program: PathBuf::new(), label: "build".into(), seconds: 30, settle: 15, starts: 5, sessions: 0, out: None };
        let mut words = arguments.iter();
        while let Some(word) = words.next() {
            if !word.starts_with("--") {
                plan.program = word.into();
                continue;
            }
            let value = words.next().ok_or_else(|| format!("{word} needs a value"))?;
            let number = || value.parse::<u64>().map_err(|_| format!("{word} needs a number, not {value}"));
            match word.as_str() {
                "--label" => plan.label = value.clone(),
                "--seconds" => plan.seconds = number()?.max(1),
                "--settle" => plan.settle = number()?,
                "--starts" => plan.starts = number()?.max(1) as usize,
                "--session" => plan.sessions = number()? as usize,
                "--out" => plan.out = Some(value.into()),
                _ => return Err(format!("unknown option {word}")),
            }
        }
        if plan.program.as_os_str().is_empty() {
            return Err("name the ConsoleMode.exe to measure".into());
        }
        Ok(plan)
    }
}

pub fn all(plan: &Plan) -> Result<(), String> {
    // held only for a moment: the measured program needs it itself
    if control::only_instance().is_none() {
        return Err("a Console Mode is already open; close it first".into());
    }
    let place = Place::prepare(plan)?;
    let result = place.measure();
    if result.is_err() {
        place.show_log();
    }
    result
}

/// The measured program and its data, in a folder that goes away afterwards.
struct Place<'a> {
    plan: &'a Plan,
    folder: PathBuf,
    program: PathBuf,
    games: Games,
}

impl Drop for Place<'_> {
    fn drop(&mut self) {
        // Windows lets go of a program's file a moment after the program is gone
        for _ in 0..20 {
            if fs::remove_dir_all(&self.folder).is_ok() {
                return;
            }
            sleep(Duration::from_millis(250));
        }
    }
}

impl<'a> Place<'a> {
    fn prepare(plan: &'a Plan) -> Result<Self, String> {
        let folder = std::env::temp_dir().join(format!("cm-measure-{}", std::process::id()));
        fs::create_dir(&folder).map_err(|e| format!("{}: {e}", folder.display()))?;
        let games = Games::none().ok_or("Windows gives no event for the pretend game")?;
        let place = Self { plan, program: folder.join("ConsoleMode.exe"), folder, games };
        fs::copy(&plan.program, &place.program).map_err(|e| format!("{}: {e}", plan.program.display()))?;
        Ok(place)
    }

    fn data(&self) -> PathBuf {
        self.folder.join("ConsoleMode_Data").join("users").join(session::user_sid().unwrap_or_default())
    }

    /// Settings of someone who has finished the setup, without what depends on the network or on luck.
    fn settings(&self) -> Result<(), String> {
        let mut config = Config {
            setup_wizard_done: true,
            session_menu_tour_done: true,
            shortcuts_onboarding_done: true,
            console_tour_done: true,
            menu_shortcut_offered: true,
            check_updates: false,
            intro_animation: false,
            interface_sounds: false,
            focus_mode_enabled: false,
            ..Config::default()
        };
        if self.plan.sessions > 0 {
            let screens = WindowsDisplays.screens();
            let main = screens.iter().find(|s| s.primary).ok_or("this PC shows no main screen")?;
            let me = std::env::current_exe().map_err(|e| e.to_string())?;
            config.focus_monitor = main.stable_id();
            config.custom_apps = vec![CustomApp {
                id: "1".into(),
                path: me.to_string_lossy().into(),
                arguments: pretend::ARGUMENT.into(),
                name: "Pretend game".into(),
                ..CustomApp::default()
            }];
            config.set_launcher(&LauncherId::Custom("1".into()));
            // nobody is there to say that the picture can be seen
            config.confirmed_setup = config.setup_key();
        }
        let data = self.data();
        fs::create_dir_all(&data).map_err(|e| e.to_string())?;
        fs::write(data.join("config.json"), config.to_json()?).map_err(|e| e.to_string())
    }

    fn show_log(&self) {
        let log = fs::read_to_string(self.data().join("consolemode.log")).unwrap_or_default();
        let lines: Vec<&str> = log.lines().collect();
        eprintln!("the last words of the measured program:\n{}", lines[lines.len().saturating_sub(40)..].join("\n"));
    }

    fn report(&self, what: &str, mut found: Map<String, Value>) -> Result<(), String> {
        let mut line = Map::from_iter([("label".to_string(), json!(self.plan.label)), ("what".to_string(), json!(what))]);
        line.append(&mut found);
        let line = Value::Object(line).to_string();
        println!("{line}");
        let Some(out) = &self.plan.out else { return Ok(()) };
        let file = OpenOptions::new().create(true).append(true).open(out);
        file.and_then(|mut file| writeln!(file, "{line}")).map_err(|e| format!("{}: {e}", out.display()))
    }

    fn measure(&self) -> Result<(), String> {
        self.settings()?;
        let size = fs::metadata(&self.program).map_err(|e| e.to_string())?.len();
        self.report("program", Map::from_iter([("bytes".into(), json!(size)), ("windows".into(), json!(system::windows_version()))]))?;

        for (what, argument) in [("start in the tray", Some(TRAY)), ("start with the window", None)] {
            let times = (0..self.plan.starts).map(|_| Running::start(self, argument).map(|r| r.ready)).collect::<Result<Vec<_>, _>>()?;
            self.report(what, milliseconds(&times))?;
        }
        for (what, argument) in [("idle in the tray", Some(TRAY)), ("idle with the window", None)] {
            let running = Running::start(self, argument)?;
            self.report(what, running.idle()?)?;
        }
        self.windows()?;
        if self.plan.sessions > 0 { self.sessions() } else { Ok(()) }
    }

    /// The window is opened from the tray and closed again, over and over. What stays afterwards?
    fn windows(&self) -> Result<(), String> {
        let running = Running::start(self, Some(TRAY))?;
        let observed = running.observed()?;
        let (mut opened, mut after) = (Vec::new(), Vec::new());
        for _ in 0..self.plan.starts {
            let began = Instant::now();
            ask("show").ok_or("no answer to show")?;
            running.wait_for_window(true)?;
            opened.push(began.elapsed());
            // long enough for its pictures
            sleep(Duration::from_millis(1500));
            running.window().map(windows_list::request_close);
            running.wait_for_window(false)?;
            sleep(Duration::from_millis(500));
            after.push(Value::Object(observed.holds()));
        }
        self.report("window from the tray", milliseconds(&opened))?;
        self.report("held after each window", Map::from_iter([("rounds".into(), after.into())]))?;
        self.report("idle in the tray after windows", running.idle()?)
    }

    /// Into console mode and back, again and again, in one run of the program.
    fn sessions(&self) -> Result<(), String> {
        let running = Running::start(self, Some(TRAY))?;
        let observed = running.observed()?;
        let (mut into, mut back, mut after) = (Vec::new(), Vec::new(), Vec::new());
        for round in 0..self.plan.sessions {
            self.games.allow();
            into.push(running.switch("start", true)?);
            if round == 0 {
                self.report("idle in a game", running.idle()?)?;
                if let Some(helper) = running.helper() {
                    self.report("its helper in a game", helper.holds())?;
                }
            }
            back.push(running.switch("stop", false)?);
            self.games.end();
            sleep(Duration::from_secs(2));
            after.push(Value::Object(observed.holds()));
        }
        self.report("into console mode", milliseconds(&into))?;
        self.report("back to the desktop", milliseconds(&back))?;
        self.report("held after each session", Map::from_iter([("rounds".into(), after.into())]))
    }
}

fn milliseconds(times: &[Duration]) -> Map<String, Value> {
    let mut all: Vec<f64> = times.iter().map(|t| (t.as_secs_f64() * 10_000.).round() / 10.).collect();
    let in_order = json!(all);
    all.sort_by(f64::total_cmp);
    Map::from_iter([("median_ms".into(), json!(all[all.len() / 2])), ("ms".into(), in_order)])
}

/// A started program. It is ended when this goes away, which is safe outside console mode.
struct Running<'a> {
    place: &'a Place<'a>,
    child: Child,
    /// From the start until it answered, and showed its window when it was asked for one.
    ready: Duration,
}

impl Drop for Running<'_> {
    fn drop(&mut self) {
        if ask("status").is_some_and(|answer| answer["active"] == true) {
            ask("stop");
        }
        self.place.games.end();
        let _ = self.child.kill();
        let _ = self.child.wait();
    }
}

impl<'a> Running<'a> {
    fn start(place: &'a Place<'a>, argument: Option<&str>) -> Result<Self, String> {
        let began = Instant::now();
        // what it opens inherits these, and would keep this program's own output open
        let mut command = Command::new(&place.program);
        command.args(argument).stdin(Stdio::null()).stdout(Stdio::null()).stderr(Stdio::null());
        let child = command.spawn().map_err(|e| e.to_string())?;
        let mut running = Self { place, child, ready: Duration::ZERO };
        while !running.is_ready(argument.is_none()) {
            if began.elapsed() > PATIENCE {
                return Err("the program did not get ready".into());
            }
            if let Ok(Some(status)) = running.child.try_wait() {
                return Err(format!("the program ended while starting: {status}"));
            }
            sleep(Duration::from_millis(2));
        }
        running.ready = began.elapsed();
        Ok(running)
    }

    fn window(&self) -> Option<isize> {
        let windows = windows_list::of_processes(&[self.child.id()]);
        windows.first().filter(|w| w.area() >= windows_list::MAIN_WINDOW_AREA).map(|w| w.handle)
    }

    fn wait_for_window(&self, there: bool) -> Result<(), String> {
        let began = Instant::now();
        while self.window().is_some() != there {
            if began.elapsed() > PATIENCE {
                return Err(format!("the window did not {}", if there { "open" } else { "close" }));
            }
            sleep(Duration::from_millis(2));
        }
        Ok(())
    }

    /// The sleeping copy of the program that watches over a session, where there is one.
    fn helper(&self) -> Option<Observed> {
        let ours = processes::tree()
            .into_iter()
            .find(|(_, parent, name)| *parent == self.child.id() && name.eq_ignore_ascii_case("ConsoleMode.exe"))?;
        Observed::open(ours.0)
    }

    fn is_ready(&self, with_window: bool) -> bool {
        // an answer without a mode comes from the pipe alone, before the interface is there
        (!with_window || self.window().is_some())
            && ask("status").is_some_and(|answer| answer["mode"].as_str().is_some_and(|mode| !mode.is_empty()))
    }

    fn observed(&self) -> Result<Observed, String> {
        Observed::open(self.child.id()).ok_or_else(|| "the program can't be looked at".into())
    }

    /// What it costs while nobody does anything.
    fn idle(&self) -> Result<Map<String, Value>, String> {
        let observed = self.observed()?;
        sleep(Duration::from_secs(self.place.plan.settle));
        let before = observed.sample();
        sleep(Duration::from_secs(self.place.plan.seconds));
        let mut found = between(&before, &observed.sample());
        found.append(&mut observed.holds());
        Ok(found)
    }

    fn switch(&self, command: &str, active: bool) -> Result<Duration, String> {
        let began = Instant::now();
        let answer = ask(command).ok_or_else(|| format!("no answer to {command}"))?;
        if answer["ok"] != true || answer["active"] != active {
            return Err(format!("{command}: {answer}"));
        }
        Ok(began.elapsed())
    }
}

/// One question over the program's own pipe, the one scripts use.
fn ask(command: &str) -> Option<Value> {
    let mut pipe = OpenOptions::new().read(true).write(true).open(pipe_name()?).ok()?;
    pipe.write_all(format!("{}\n", json!({ "cmd": command })).as_bytes()).ok()?;
    let mut answer = Vec::new();
    // the other side closes the pipe after its answer, which reads as an error or as the end
    let _ = pipe.read_to_end(&mut answer);
    serde_json::from_slice(&answer).ok()
}

fn pipe_name() -> Option<String> {
    Some(format!(r"\\.\pipe\ConsoleMode.Control.{}", session::suffix()?))
}
