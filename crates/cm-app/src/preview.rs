//! The interface on a pretend PC, to look at it without touching a real one:
//!
//! `ConsoleMode --preview [language] [page] [width]x[height] [picture.png] [key=value…]`
//!
//! With a picture's name it draws the page, saves it and ends. Keys are fields of the settings file,
//! such as `appearance.theme=light`, except for two: `press=down,confirm` presses the buttons of a
//! pretend controller first, and `after=1200` takes the picture that many milliseconds later.

use std::{cell::RefCell, process::ExitCode, rc::Rc, time::Duration};

use cm_core::{
    audio::{Endpoint, Inventory, Roles},
    borrowed::PowerPlan,
    config::{Config, ConfigStore},
    controller_wake::{WakeDevice, WakeKind},
    display::{Connection, LayoutEntry, Mode, Rate, Rect, Screen},
    engine,
    games::{PlayRecord, WindowIdentity},
    launcher::LauncherId,
    pads::{Action, PadKind},
    samsung::SamsungTv,
    session::{Asked, GameScreen, Part, Phase, Problem, Question, Step, Unfinished, View},
    steam::InstalledGame,
};
use cm_platform::{audio::Volume, windows_list::Switchable};
use cm_ui::kit::Tone;
use gpui::{App, AppContext, Bounds, Entity, QuitMode, TitlebarOptions, Window, WindowBounds, WindowOptions, px, size};

use crate::{
    model::{Look, Model, Parts},
    pc::{Display, Installed, Pc},
    sound::Sounds,
    ui::{
        self, Host,
        confirm::Confirm,
        notice::Notice,
        panel::Panel,
        root::{Root, Tab},
    },
};

pub const ARGUMENT: &str = "--preview";

pub fn run(arguments: &[String]) -> ExitCode {
    let (mut page, mut picture, mut wide, mut high) = ("home".to_owned(), None, 1280., 720.);
    let (mut presses, mut after) = (Vec::new(), 1600);
    let mut settings = serde_json::json!({ "appLanguage": "en-US", "setupWizardDone": true, "focusMonitor": "", "introAnimation": false });
    for argument in arguments {
        if let Some(list) = argument.strip_prefix("press=") {
            presses = list.split(',').filter_map(action).collect();
        } else if let Some(time) = argument.strip_prefix("after=") {
            after = time.parse().unwrap_or(after);
        } else if let Some((key, value)) = argument.split_once('=') {
            let value = serde_json::from_str(value).unwrap_or_else(|_| value.into());
            match key.split_once('.') {
                Some((group, key)) => settings[group][key] = value,
                None => settings[key] = value,
            }
        } else if let Some((width, height)) = argument.split_once('x').and_then(|(w, h)| Some((w.parse().ok()?, h.parse().ok()?))) {
            (wide, high) = (width, height);
        } else if argument.ends_with(".png") {
            picture = Some(argument.clone());
        } else if argument.len() == 5 && argument.as_bytes()[2] == b'-' {
            settings["appLanguage"] = argument.as_str().into();
        } else {
            page = argument.clone();
        }
    }
    let mut config = Config::parse(&settings.to_string()).unwrap_or_default();
    if config.focus_monitor.is_empty() && page != "setup" && page != "empty" {
        config.set_focus_monitor(&displays()[1].screen.stable_id());
        config.hide_monitors = vec![displays()[0].screen.stable_id()];
    }
    // A file of its own for each preview: one left from another would look like someone else's change.
    let file = std::env::temp_dir().join(format!("ConsoleMode-preview-{}.json", std::process::id()));
    let _ = std::fs::remove_file(&file);
    let store = ConfigStore::new(file);
    gpui_platform::application().with_quit_mode(QuitMode::LastWindowClosed).run(move |cx: &mut App| {
        cm_ui::theme::load_fonts(cx);
        let model = cx.new(|_| {
            Model::new(Parts {
                pc: Pc::Pretend,
                engine: engine::idle(),
                sounds: Sounds::silent(),
                controllers: None,
                shell: None,
                config,
                warning: None,
                store,
            })
        });
        model.update(cx, |model, cx| {
            model.choose_language();
            for what in [Look::Displays, Look::Sound, Look::Launchers, Look::Tools, Look::Account] {
                model.look(what, cx);
            }
            model.read_history(cx);
            model.touched(PadKind::Xbox, cx);
            model.visible = true;
            if page == "console" || page.starts_with("panel") {
                model.session = session();
                model.read_windows(cx);
            }
            match page.as_str() {
                "entering" => {
                    model.session = View {
                        phase: Phase::Entering,
                        step: Some(Step::Picture),
                        launcher: Some(LauncherId::BigPicture),
                        ..View::default()
                    }
                }
                "recovery" => {
                    model.session = View {
                        phase: Phase::Recovery,
                        pending: vec![Part::Screens, Part::Sound],
                        unfinished: Some(Unfinished { started_at: "2026-12-24T18:00:00Z".into(), readable: true }),
                        ..View::default()
                    }
                }
                "problem" => model.problem = Some(Problem::ScreenDidNotTurnOn),
                "notice" => model.say(Tone::Good, crate::i18n::t("ConfirmPicture"), cx),
                _ => {}
            }
            model.pass_on(cx);
        });
        let options = WindowOptions {
            window_bounds: Some(WindowBounds::Windowed(Bounds { origin: Default::default(), size: size(px(wide), px(high)) })),
            titlebar: Some(TitlebarOptions { title: Some("Console Mode".into()), appears_transparent: true, traffic_light_position: None }),
            ..Default::default()
        };
        let screen = Rect { x: 0, y: 0, width: 1920, height: 1080 };
        let pad: Rc<RefCell<Option<Press>>> = Rc::default();
        let held = pad.clone();
        let opened: gpui::Task<Result<gpui::AnyWindowHandle, String>> = if let Some(tab) = page.strip_prefix("panel") {
            let steps = match tab {
                "-windows" => 1,
                "-tools" => 2,
                _ => 0,
            };
            cx.open_window(options, move |window, cx| {
                let view = cx.new(|cx| {
                    let mut panel = Panel::new(model, screen, window, cx);
                    for _ in 0..steps {
                        panel.tab(1, window, cx);
                    }
                    panel
                });
                *held.borrow_mut() = Some(presses_on(&view));
                view
            })
            .pipe(cx)
        } else if page == "confirm" {
            cx.open_window(options, move |_, cx| {
                let view = cx.new(|cx| Confirm::new(model, Question { id: 1, seconds: 15, area: screen, asked: Asked::Setup }, cx));
                *held.borrow_mut() = Some(presses_on(&view));
                view
            })
            .pipe(cx)
        } else if page == "notice" {
            cx.open_window(options, move |_, cx| cx.new(|cx| Notice::new(model, screen, cx))).pipe(cx)
        } else {
            cx.open_window(options, move |_, cx| {
                let view = cx.new(|cx| {
                    let mut root = Root::new(model, cx);
                    match page.as_str() {
                        "home" | "console" | "empty" | "entering" | "recovery" | "problem" => root.go(Tab::Home, cx),
                        "setup" => root.open_setup(cx),
                        "intro" => root.show_intro(cx),
                        "search" => root.open_search(cx),
                        "test" => root.test_pads(cx),
                        category => {
                            use crate::ui::settings::{SESSION, SYSTEM};
                            if let Some(category) = SESSION.iter().chain(SYSTEM).find(|known| known.key.eq_ignore_ascii_case(category)) {
                                root.open_category(category.key, cx);
                            }
                        }
                    }
                    root
                });
                *held.borrow_mut() = Some(presses_on(&view));
                view
            })
            .pipe(cx)
        };
        cx.spawn(async move |cx| {
            let window = match opened.await {
                Ok(window) => window,
                Err(problem) => {
                    eprintln!("no window: {problem}");
                    return cx.update(|cx| cx.quit());
                }
            };
            // What a page reads first arrives a moment after it opens.
            if !presses.is_empty() {
                cx.background_executor().timer(Duration::from_millis(900)).await;
            }
            for action in presses {
                let press = pad.borrow().clone();
                let _ = window.update(cx, |_, window, cx| {
                    if let Some(press) = press {
                        press(action, window, cx)
                    }
                });
                cx.background_executor().timer(Duration::from_millis(250)).await;
            }
            let Some(picture) = picture else { return };
            cx.background_executor().timer(Duration::from_millis(after)).await;
            let drawn = window.update(cx, |_, window, _| window.render_to_image());
            match drawn {
                Ok(Ok(image)) => match image.save(&picture) {
                    Ok(()) => println!("saved {picture}"),
                    Err(problem) => eprintln!("not saved: {problem}"),
                },
                Ok(Err(problem)) | Err(problem) => eprintln!("not drawn: {problem}"),
            }
            cx.update(|cx| cx.quit());
        })
        .detach();
    });
    ExitCode::SUCCESS
}

type Press = Rc<dyn Fn(Action, &mut Window, &mut App)>;

/// Sends the presses of the pretend controller where a real one's would go.
fn presses_on<V: Host>(view: &Entity<V>) -> Press {
    let view = view.clone();
    Rc::new(move |action, window, cx| ui::press(&view, action, window, cx))
}

fn action(name: &str) -> Option<Action> {
    Some(match name {
        "confirm" => Action::Confirm,
        "back" => Action::Back,
        "up" => Action::Up,
        "down" => Action::Down,
        "left" => Action::Left,
        "right" => Action::Right,
        "menu" => Action::Menu,
        "option" => Action::Option,
        "alt" => Action::Alt,
        "previous" => Action::PreviousTab,
        "next" => Action::NextTab,
        _ => return None,
    })
}

trait Pipe {
    fn pipe(self, cx: &mut App) -> gpui::Task<Result<gpui::AnyWindowHandle, String>>;
}

/// Forgets which page a window shows, so both kinds go the same way.
impl<V: 'static, E: std::fmt::Display + 'static> Pipe for gpui::Task<Result<gpui::WindowHandle<V>, E>> {
    fn pipe(self, cx: &mut App) -> gpui::Task<Result<gpui::AnyWindowHandle, String>> {
        cx.spawn(async move |_| self.await.map(Into::into).map_err(|problem| format!("{problem:#}")))
    }
}

fn session() -> View {
    let tv = &displays()[1].screen;
    View {
        phase: Phase::Console,
        screen: Some(GameScreen {
            id: tv.stable_id(),
            title: tv.title(),
            area: Rect { x: 0, y: 0, width: 3840, height: 2160 },
            mode: tv.mode(),
            hdr: Some(true),
        }),
        launcher: Some(LauncherId::BigPicture),
        ..View::default()
    }
}

fn mode(width: u32, height: u32, frequency: u32) -> Mode {
    Mode { width, height, frequency, exact_rate: Some(Rate { numerator: frequency * 1000, denominator: 1000 }) }
}

pub fn displays() -> Vec<Display> {
    let screen = |number: u32, id: &str, name: &str, mode: Mode, x: i32, cm: (u32, u32), connection: Connection| {
        let (gdi, path) = (format!(r"\\.\DISPLAY{number}"), format!(r"\\?\DISPLAY#{id}#preview{number}"));
        Screen {
            name: gdi.clone(),
            device_path: path.clone(),
            hardware_id: id.into(),
            monitor_id: format!(r"MONITOR\{id}\preview{number}"),
            serial: format!("PREVIEW{number}"),
            friendly: name.into(),
            number,
            active: true,
            primary: number == 1,
            layout: Some(LayoutEntry {
                name: gdi,
                monitor_id: format!(r"MONITOR\{id}\preview{number}"),
                device_path: path,
                serial: format!("PREVIEW{number}"),
                bits_per_pixel: 32,
                width: mode.width,
                height: mode.height,
                frequency: mode.frequency,
                exact_rate: mode.exact_rate,
                orientation: Some(0),
                position: Some((x, 0)),
            }),
            max_size: (mode.width, mode.height),
            size_cm: Some(cm),
            hdmi_input: (connection == Connection::Hdmi).then_some(1),
            connection,
            saved_only: false,
        }
    };
    vec![
        Display { screen: screen(1, "DEL41D9", "Dell U2723QE", mode(2560, 1440, 144), 0, (60, 34), Connection::DisplayPort), hdr: None },
        Display {
            screen: screen(2, "SAM7346", "Samsung QN90B", mode(3840, 2160, 120), 2560, (144, 81), Connection::Hdmi),
            hdr: Some(true),
        },
    ]
}

pub fn modes(name: &str) -> Vec<Mode> {
    let sizes: &[(u32, u32)] =
        if name.ends_with('2') { &[(3840, 2160), (2560, 1440), (1920, 1080)] } else { &[(2560, 1440), (1920, 1080)] };
    sizes.iter().flat_map(|(width, height)| [144, 120, 60].map(|rate| mode(*width, *height, rate))).collect()
}

pub fn sound() -> Inventory {
    let endpoint =
        |id: &str, name: &str, adapter: &str| Endpoint { id: id.into(), name: name.into(), adapter: adapter.into(), active: true };
    Inventory::new(
        Roles::all("desk"),
        vec![
            endpoint("desk", "Speakers", "Realtek Audio"),
            endpoint("tv", "Samsung QN90B", "NVIDIA High Definition Audio"),
            endpoint("head", "Headphones", "WH-1000XM5"),
        ],
    )
}

pub fn volume() -> Volume {
    Volume { name: "Speakers".into(), endpoint: "desk".into(), percent: Some(40), muted: false }
}

pub fn launchers(config: &Config) -> Vec<Installed> {
    let own = config.custom_apps.iter().map(|app| LauncherId::Custom(app.id.clone()));
    [LauncherId::BigPicture, LauncherId::Playnite, LauncherId::Xbox]
        .into_iter()
        .chain(own)
        .map(|id| Installed { id, program: None })
        .collect()
}

pub fn power_plans() -> Vec<PowerPlan> {
    let plan = |id: &str, name: &str| PowerPlan { id: id.into(), name: name.into() };
    vec![plan("381b4222-f694-41f0-9685-ff5bb260df2e", "Balanced"), plan("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "High performance")]
}

pub fn wake_devices() -> Vec<WakeDevice> {
    vec![WakeDevice { id: "preview".into(), name: "Xbox Wireless Adapter for Windows".into(), kind: WakeKind::XboxAdapter, allowed: false }]
}

pub fn history() -> Vec<PlayRecord> {
    let record = |key: &str, name: &str, ago: i64, seconds: i64| PlayRecord {
        key: key.into(),
        name: name.into(),
        started_utc: 1_797_000_000 - ago,
        seconds,
        cpu_percent: Some(38),
        gpu_percent: Some(81),
    };
    vec![
        record("steam:1091500", "Cyberpunk 2077", 0, 7260),
        record("steam:292030", "The Witcher 3: Wild Hunt", 90_000, 5400),
        record("steam:620", "Portal 2", 260_000, 3100),
    ]
}

pub fn games() -> Vec<InstalledGame> {
    [(1_091_500, "Cyberpunk 2077"), (292_030, "The Witcher 3: Wild Hunt"), (620, "Portal 2")]
        .map(|(app_id, name)| InstalledGame { app_id, name: name.into(), folder: name.into() })
        .to_vec()
}

pub fn windows() -> Vec<Switchable> {
    let window = |handle: isize, title: &str, program: &str| Switchable {
        identity: WindowIdentity { handle, process_id: handle as u32, started: 0, process: program.into() },
        title: title.into(),
        class: "preview".into(),
        program: program.into(),
        image: String::new(),
    };
    vec![window(1, "Steam Big Picture Mode", "Steam"), window(2, "Cyberpunk 2077", "Cyberpunk2077"), window(3, "Discord", "Discord")]
}

pub fn tvs() -> Vec<SamsungTv> {
    vec![SamsungTv {
        host: "192.168.1.40".into(),
        name: "Living room".into(),
        model: "QE55QN90B".into(),
        mac: "00:00:00:00:00:01".into(),
        device_id: "preview".into(),
    }]
}
