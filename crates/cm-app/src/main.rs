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
mod sound;
mod texts;
mod ui;

use std::{
    process::ExitCode,
    sync::{Arc, mpsc::sync_channel},
    thread::JoinHandle,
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
    log_file, registration, rtss, session,
    shell::Shell,
    system, update, wake,
};
use futures::{
    StreamExt,
    channel::mpsc::{UnboundedReceiver, UnboundedSender, unbounded},
};
use gpui::{App, AppContext, QuitMode};

use crate::{
    input::Controllers,
    model::{Model, Parts},
    pc::{Pc, Real},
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
    let command = control::from_arguments(arguments.iter().map(String::as_str));
    if let Ok(program) = std::env::current_exe() {
        update::finish(&program, &arguments);
    }
    // The signals come first, so nothing that is asked for while the app opens gets lost.
    let Some(signals) = Signals::open() else {
        system::complain("Console Mode: Windows does not say which account this is.");
        return ExitCode::FAILURE;
    };
    let Some(instance) = only_instance() else {
        signals.send(command);
        return ExitCode::SUCCESS;
    };
    let code = match prepare(command, &signals) {
        Ok(ready) => ready.run(signals),
        Err(problem) => {
            log!("Início: {problem}");
            system::complain(&format!("Console Mode: {problem}"));
            ExitCode::FAILURE
        }
    };
    drop(instance);
    code
}

/// Everything that has to be there before the interface.
struct Ready {
    parts: Parts,
    engine: JoinHandle<()>,
    start: Start,
    messages: (UnboundedSender<Message>, UnboundedReceiver<Message>),
}

fn prepare(command: control::Command, signals: &Signals) -> Result<Ready, String> {
    let folders = Folders::prepare().map_err(|problem| problem.to_string())?;
    log_file::start(&folders.data);
    log!(
        "Console Mode {VERSION} ({}) iniciado: {command:?}, {}",
        if cfg!(debug_assertions) { "debug" } else { "release" },
        system::windows_version()
    );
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
    let shell = {
        let tell = tell(&sender);
        Arc::new(Shell::start(ICON, move |event| tell(Message::Shell(event)))?)
    };
    let (handle, engine) = {
        let (data, tools, shell, tell) = (folders.data.clone(), desk::tools(&folders.data), shell.clone(), tell(&sender));
        let desk_data = data.clone();
        let desk = move || WindowsDesk::new(desk_data, tools, shell, rtss::Overlay::default());
        engine::start(data, folders::documents(), desk, move |event| tell(Message::Engine(event))).map_err(|problem| problem.to_string())?
    };
    let controllers = {
        let tell = tell(&sender);
        Controllers::start(move |input| tell(Message::Input(input))).inspect_err(|problem| log!("Controle: não iniciado ({problem})")).ok()
    };
    handle.send(cm_core::session::Command::Settings(Box::new(loaded.config.clone())));

    let program = folders.program.clone();
    let asked = signals.take().unwrap_or(command).max(command);
    Ok(Ready {
        start: Start { command: asked, with_windows: asked == control::Command::Tray },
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
    fn run(self, signals: Signals) -> ExitCode {
        let Self { parts, engine, start, messages: (sender, mut messages) } = self;
        let control = listen(signals, parts.engine.clone(), sender.clone());
        if control.is_none() {
            log!("Controle: comandos externos indisponíveis");
        }
        let sound = {
            let sender = sender.clone();
            AudioEvents::listen(move || drop(sender.unbounded_send(Message::Sound)))
        };
        gpui_platform::application().with_quit_mode(QuitMode::Explicit).run(move |cx: &mut App| {
            cm_ui::theme::load_fonts(cx);
            let model = cx.new(|_| Model::new(parts));
            model.read(cx).choose_language();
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
