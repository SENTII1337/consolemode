//! Console Mode: turns a Windows PC and the screen you choose into a console, and back.
//!
//! This file only starts things and joins them together. The interface runs on the main thread, the
//! session on the engine's, and the tray, the controllers and the pipe each on their own; all of them
//! talk to `ui::windows` through one channel.
#![cfg_attr(not(feature = "preview"), windows_subsystem = "windows")]

mod extras;
mod i18n;
mod input;
mod model;
mod pc;
#[cfg(feature = "preview")]
mod preview;
mod safety;
mod sound;
mod texts;
mod ui;

use std::{
    process::ExitCode,
    sync::{Arc, mpsc::sync_channel},
    thread::{JoinHandle, sleep},
    time::Duration,
};

use cm_core::{
    config::ConfigStore,
    control::{self, Request, Status},
    engine::{self, Handle},
    log,
    session::Phase,
};
use cm_platform::{
    audio::AudioEvents,
    control::{Control, Signals, only_instance},
    desk::{self, WindowsDesk},
    folders::{self, Folders},
    guard, log_file, registration, rtss,
    session::{self, SingleInstance},
    shell::{Reactions, Shell},
    system, update, wake,
};
use futures::{
    StreamExt,
    channel::mpsc::{UnboundedReceiver, UnboundedSender, unbounded},
};
use gpui::{App, AppContext, QuitMode, WindowingRequest};

use crate::{
    input::Controllers,
    model::{Model, Parts},
    pc::{Pc, Real},
    safety::Safety,
    sound::Sounds,
    ui::windows::{Message, Start, Windows},
};

pub const VERSION: &str = env!("CARGO_PKG_VERSION");

static ICON: &[u8] = include_bytes!("../assets/icon.ico");

fn main() -> ExitCode {
    let arguments: Vec<String> = std::env::args().skip(1).collect();
    #[cfg(feature = "preview")]
    if arguments.first().is_some_and(|argument| argument == preview::ARGUMENT) {
        return preview::run(&arguments[1..]);
    }
    // Started as an administrator for one device, and gone again.
    if let [first, id, ..] = arguments.as_slice()
        && first == wake::ARGUMENT
    {
        return ExitCode::from(wake::allow_here(id).clamp(0, 255) as u8);
    }
    let takes_over = arguments.first().is_some_and(|argument| argument == guard::ARGUMENT);
    if takes_over && !guard::stand_by() {
        return ExitCode::SUCCESS;
    }
    let recovers = takes_over || arguments.iter().any(|argument| argument == control::RECOVERY_ARGUMENT);
    let command = if takes_over { control::Command::Tray } else { control::from_arguments(arguments.iter().map(String::as_str)) };
    if let Ok(program) = std::env::current_exe() {
        update::finish(&program, &arguments);
    }
    // The signals come first, so nothing that is asked for while the app opens gets lost.
    let Some(signals) = Signals::open() else {
        system::complain("Console Mode: Windows does not say which account this is.");
        return ExitCode::FAILURE;
    };
    let Some(instance) = (if takes_over { instance_after_another() } else { only_instance() }) else {
        signals.send(command);
        return ExitCode::SUCCESS;
    };

    let code = match prepare(command, recovers, &signals) {
        Ok(ready) => ready.run(),
        Err(problem) => {
            log!("Início: {problem}");
            system::complain(&format!("Console Mode: {problem}"));
            ExitCode::FAILURE
        }
    };
    // Someone may have started the app again while it was still putting the desktop back. That start handed
    // its request to this one, which can't do anything with it any more.
    let late = signals.take().filter(|command| *command != control::Command::Stop && !session::is_closing());
    drop(instance);
    if let Some(command) = late {
        log!("Início: pedido durante o encerramento, abrindo de novo ({command:?})");
        let again = std::env::current_exe().and_then(|program| std::process::Command::new(program).args(command.argument()).spawn());
        if let Err(problem) = again {
            log!("Início: não foi possível abrir de novo ({problem})");
        }
    }
    code
}

/// The name of a program that has just died stays taken for a moment, until Windows has cleared it away.
fn instance_after_another() -> Option<SingleInstance> {
    for _ in 0..100 {
        if let Some(instance) = only_instance() {
            return Some(instance);
        }
        sleep(Duration::from_millis(100));
    }
    None
}

/// Everything that has to be there before the interface.
struct Ready {
    safety: Safety,
    parts: Parts,
    engine: JoinHandle<()>,
    start: Start,
    messages: (UnboundedSender<Message>, UnboundedReceiver<Message>),
}

fn prepare(command: control::Command, recovers: bool, signals: &Signals) -> Result<Ready, String> {
    let folders = Folders::prepare().map_err(|problem| problem.to_string())?;
    log_file::start(&folders.data);
    log!(
        "Console Mode {VERSION} ({}) iniciado: {command:?}, {}",
        if cfg!(debug_assertions) { "debug" } else { "release" },
        system::windows_version()
    );
    if recovers {
        log!("Início: a última sessão não terminou; a mesa volta agora");
    }
    note_panics();
    #[cfg(rtss_cli)]
    if let Err(problem) = rtss::unpack_cli(include_bytes!(env!("RTSS_CLI")), &desk::tools(&folders.data)) {
        log!("RTSS: rtss-cli não gravado ({problem})");
    }
    // Windows reads this from the registry of the account, so it follows the program when it moves.
    registration::register_address(&folders.program);

    let mut store = ConfigStore::new(folders.file("config.json"));
    let loaded = store.load();
    if let Some(warning) = &loaded.warning {
        log!("Configurações: não lidas ({warning:?})");
    }

    let (sender, messages) = unbounded();
    let tell = |sender: &UnboundedSender<Message>| {
        let sender = sender.clone();
        move |message: Message| drop(sender.unbounded_send(message))
    };
    let safety = Safety::default();
    let shell = {
        let (tell, notices, screens) = (tell(&sender), safety.clone(), safety.clone());
        let notify = move |event| {
            if notices.shell(event) {
                tell(Message::Shell(event));
            }
        };
        Arc::new(Shell::start(ICON, Reactions { notify: Box::new(notify), is_away: Box::new(move || screens.is_away()) })?)
    };
    let (handle, engine) = {
        let (data, tools, shell, tell) = (folders.data.clone(), desk::tools(&folders.data), shell.clone(), tell(&sender));
        let desk_data = data.clone();
        let desk = move || WindowsDesk::new(desk_data.clone(), tools.clone(), shell.clone(), rtss::Overlay::default());
        engine::start(data, folders::documents(), desk, move |event| tell(Message::Engine(event))).map_err(|problem| problem.to_string())?
    };
    safety.connect(handle.clone());
    let controllers = {
        let tell = tell(&sender);
        Controllers::start(move |input| tell(Message::Input(input))).inspect_err(|problem| log!("Controle: não iniciado ({problem})")).ok()
    };
    handle.send(cm_core::session::Command::Settings(Box::new(loaded.config.clone())));

    let program = folders.program.clone();
    let asked = signals.take().unwrap_or(command).max(command);
    let tray = asked == control::Command::Tray;
    Ok(Ready {
        start: Start { command: asked, with_windows: tray && !recovers, recovers: tray && recovers },
        safety,
        parts: Parts {
            pc: Pc::Real(Arc::new(Real { folders, program })),
            engine: handle,
            sounds: Sounds::start(),
            controllers,
            shell: Some(shell),
            config: loaded.config,
            warning: loaded.warning,
            store,
        },
        engine,
        messages: (sender, messages),
    })
}

impl Ready {
    fn run(self) -> ExitCode {
        let Self { safety, parts, engine, start, messages: (sender, mut messages) } = self;
        let control = Signals::open().and_then(|signals| listen(signals, parts.engine.clone(), sender.clone()));
        if control.is_none() {
            log!("Controle: comandos externos indisponíveis");
        }
        let sound = {
            let sender = sender.clone();
            AudioEvents::listen(move || {
                safety.sound_changed();
                let _ = sender.unbounded_send(Message::Sound);
            })
        };
        let last_word = parts.engine.clone();
        // The graphics card is taken when the first window needs it (see `ui::graphics`).
        let application = gpui_platform::application().with_quit_mode(QuitMode::Explicit).with_windowing(WindowingRequest::Headless);
        application.run(move |cx: &mut App| {
            cm_ui::theme::load_fonts(cx);
            let model = cx.new(|_| Model::new(parts));
            model.read(cx).choose_language();
            // Also when Windows ends the interface, and not the user.
            let settings = model.clone();
            cx.on_app_quit(move |cx| {
                settings.update(cx, |model, _| {
                    model.save_now();
                    model.hide_pointer(false);
                });
                async {}
            })
            .detach();
            let windows = cx.new(|cx| Windows::new(model, start, cx));
            cx.spawn(async move |cx| {
                while let Some(message) = messages.next().await {
                    windows.update(cx, |windows, cx| windows.heard(message, cx));
                }
            })
            .detach();
        });
        drop((control, sound));
        // The desktop comes back before the program is gone.
        last_word.quit();
        if engine.join().is_err() {
            log!("Sessão: a thread do motor terminou com erro");
        }
        log!("Console Mode encerrado");
        ExitCode::SUCCESS
    }
}

fn listen(signals: Signals, engine: Handle, sender: UnboundedSender<Message>) -> Option<Control> {
    let commands = sender.clone();
    Control::listen(
        signals,
        move |command| drop(commands.unbounded_send(Message::Command(command))),
        move |request| {
            let interactive = session::is_interactive();
            let asked = match request {
                Some(Request::Do(command)) if interactive => Some(command),
                _ => None,
            };
            let (done, answer) = sync_channel(1);
            let _ = sender.unbounded_send(Message::Pipe(asked, done));
            let mode = answer.recv_timeout(Duration::from_secs(5)).unwrap_or_default();
            // Whoever asked wants to know how it ended, not that it began.
            let view = if asked.is_some() { engine.settled(Duration::from_secs(90)) } else { engine.view() };
            let status = Status {
                active: view.phase == Phase::Console,
                starting: view.phase == Phase::Entering,
                restoring: view.phase == Phase::Restoring,
                restore_pending: view.phase == Phase::Recovery || !view.pending.is_empty(),
                mode,
                interactive,
            };
            control::answer(request, &status, VERSION)
        },
    )
}

/// Without a console, a panic would leave no trace.
fn note_panics() {
    let before = std::panic::take_hook();
    std::panic::set_hook(Box::new(move |panic| {
        log!("Falha interna: {panic}");
        before(panic);
    }));
}
