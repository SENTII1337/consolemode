# Console Mode in Rust

The next version of Console Mode (2.0.0-alpha.1), in Rust with GPUI. It is not released. The version people
use is the C# one in `src/`. Both read the same settings and data, so either can open them.

## Crates

| Crate | What it holds |
| --- | --- |
| `cm-core` | Rules with no Windows in them: settings, the session engine, the recovery journal, shortcuts, TV messages. Its tests run on any system. |
| `cm-platform` | Everything that calls Windows: screens, sound, processes, the tray, the control pipe, the guard process. |
| `cm-ui` | Controls, theme, icons and moving around with a pad or the keyboard. |
| `cm-app` | The program `ConsoleMode.exe`: windows, texts in seven languages, and joining the parts together. |
| `cm-measure` | A tool that measures a build from the outside. It is not shipped. |

`vendor/gpui_platform_windows` is GPUI's Windows backend with a few changes, listed in its
`CHANGES-CONSOLE-MODE.md`.

## Building on Windows

You need Windows 10 or 11 (x64), Rust 1.101 or newer, Visual Studio 2022 with "Desktop development with C++"
and CMake. Visual Studio has CMake as an option of that workload. `winget install Kitware.CMake` works too,
in a new terminal window.

```powershell
cargo build --release -p cm-app --locked
.\target\release\ConsoleMode.exe
```

The first build compiles about 700 crates and takes several minutes. Close Console Mode 1.x first: only one
of them can run at a time, and a second start hands its request to the first.

Checks that CI runs on every pull request:

```powershell
cargo fmt --all -- --check
cargo build -p cm-app --locked
cargo test --workspace --locked
cargo clippy --workspace --all-targets --locked -- -D warnings
```

Without Windows, `cargo test -p cm-core` covers the rules, including whole sessions against a pretend PC.

## Starting it

| Command | What it does |
| --- | --- |
| `ConsoleMode.exe` | Opens the window, or brings the open one to the front |
| `ConsoleMode.exe --tray` | Starts in the tray |
| `ConsoleMode.exe --start` | Enters console mode |
| `ConsoleMode.exe --stop` | Goes back to the desktop |

`--guard`, `--recover` and `--allow-wake` are for the program itself.

## Where the data is

Each Windows account has its own folder:

- the installed app: `%LOCALAPPDATA%\ConsoleMode`,
- a copy started from any other folder, a build of your own included: `ConsoleMode_Data\users\<SID>` beside
  the program. Where Windows can't keep other accounts out of that folder, it is
  `%LOCALAPPDATA%\ConsoleModePortable`.

`config.json` holds the settings and `config.json.bak` the last good copy, which is used when the file is
damaged. `consolemode.log` is the log. During a session `session.json` and a few `*_backup*` files hold what
has to be put back.

## Getting the desktop back

Everything a session changes is written down before it changes, and put back in the same way however the
session ends:

- **Leaving normally**, or closing Windows: the program puts everything back itself.
- **The program crashed or was ended:** a small second `ConsoleMode.exe` waits for that during a session. It
  uses about 3 MB and does nothing else. It starts the program again, which puts the desktop back.
- **The PC lost power:** during a session there is a `ConsoleModeRecovery` entry in the account's startup
  apps. It puts the desktop back after the next sign-in and removes itself.
- **By hand:** Ctrl + Alt + Shift + R works in every program. Settings → System → Advanced can turn all
  screens on. Without either, Win + P chooses the screens in Windows itself.

Automatic recovery is tried a limited number of times, so a PC never gets stuck in a loop. The files stay
until everything is back.

## When something is wrong

| What you see | What to do |
| --- | --- |
| The build stops at `sdl3-sys` with "is `cmake` not installed?" | Install CMake and open a new terminal |
| The build says `link.exe` was not found | Add "Desktop development with C++" in the Visual Studio Installer |
| Nothing opens | Look for the icon in the tray. Then look at the end of `consolemode.log` |
| Two `ConsoleMode.exe` in Task Manager during a session | That is right: the small one is the guard |
| The desktop did not come back | Ctrl + Alt + Shift + R, then open the program: it offers to put the rest back |
| Settings went back to an older state | `config.json` was damaged and the last good copy is in use. The damaged file is kept beside it |

Settings → System → Advanced makes a report for asking for help. Names of accounts, folders and devices are
taken out of it. Nothing is sent by itself.

## Measuring

`cm-measure` runs a build in an empty folder of its own and prints one line of JSON for each result: start
times, wakeups, CPU, memory, handles and threads. With `--session` it also enters and leaves console mode on
the main screen, so save your work first.

```powershell
cargo run --release -p cm-measure -- .\target\release\ConsoleMode.exe --label mine --session 5
```

The workflow "Measure the Rust version" does the same on GitHub's Windows machine for an old and a new
commit. That machine has no graphics card, controller or TV, so use it to compare two builds, not to tell how
fast the program is on a PC. [OPTIMIZATION_REPORT.md](../OPTIMIZATION_REPORT.md) has the results.

What still has to be tried on real hardware is in [docs/TESTING.md](../docs/TESTING.md), under "Versão em Rust".
