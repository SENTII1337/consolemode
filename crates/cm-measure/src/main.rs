//! Measures a build of Console Mode from the outside, the same way for every build:
//!
//! `cm-measure <ConsoleMode.exe> [--label name] [--seconds 30] [--settle 15] [--starts 5] [--session 5] [--out file.jsonl]`
//!
//! It copies the program into an empty folder of its own, so the settings of this PC stay as they are, and
//! refuses to run beside a Console Mode that is already open. Without `--session` nothing changes a screen,
//! the sound or any other setting of Windows. With it, console mode is entered and left that many times on
//! the main screen, with a pretend game that is only a black window.
//!
//! Every result is one line of JSON. Nothing is sent anywhere.

#[cfg(windows)]
mod pretend;
#[cfg(windows)]
mod run;
#[cfg(windows)]
mod sample;

#[cfg(windows)]
fn main() -> std::process::ExitCode {
    let arguments: Vec<String> = std::env::args().skip(1).collect();
    if arguments.first().is_some_and(|argument| argument == pretend::ARGUMENT) {
        pretend::game();
        return std::process::ExitCode::SUCCESS;
    }
    let result = run::Plan::parse(&arguments).and_then(|plan| run::all(&plan));
    if let Err(problem) = &result {
        eprintln!("cm-measure: {problem}");
    }
    if result.is_ok() { std::process::ExitCode::SUCCESS } else { std::process::ExitCode::FAILURE }
}

#[cfg(not(windows))]
fn main() {
    eprintln!("cm-measure measures a Windows program, on Windows.");
}
