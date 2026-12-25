//! Whole sessions on a pretend PC: into console mode and back, with everything that can go wrong on the way.

mod folder;
mod pc;

use std::panic;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc::{Receiver, channel};
use std::sync::{Arc, Once};
use std::thread::JoinHandle;
use std::time::{Duration, Instant};

use cm_core::audio::Roles;
use cm_core::config::Config;
use cm_core::desktop::{CURTAIN, DISCONNECT, TURN_OFF};
use cm_core::display::Rect;
use cm_core::engine::{self, Handle, Nudge};
use cm_core::game_screen::{apply_mode, ensure_active, wait_ready};
use cm_core::launcher::LauncherId;
use cm_core::session::{Command, Event, Part, Phase, Problem};
use folder::Folder;
use pc::*;

const LIMIT: Duration = Duration::from_secs(30);

/// Console Mode's engine on a pretend PC.
struct Console {
    handle: Handle,
    thread: JoinHandle<()>,
    events: Receiver<Event>,
}

impl Console {
    fn on(pc: &Arc<Pc>, folder: &Folder) -> Self {
        Self::with(pc, folder, u32::MAX)
    }

    /// One that isn't started again after an internal error: what is left is what a crash of the whole
    /// program leaves.
    fn mortal(pc: &Arc<Pc>, folder: &Folder) -> Self {
        Self::with(pc, folder, 1)
    }

    fn with(pc: &Arc<Pc>, folder: &Folder, lives: u32) -> Self {
        quiet_traps();
        let (pc, lives) = (pc.clone(), std::sync::atomic::AtomicU32::new(lives));
        let desk = move || {
            assert!(lives.try_update(Ordering::Relaxed, Ordering::Relaxed, |n| n.checked_sub(1)).is_ok(), "{TRAP}: dead");
            Seat::new(pc.clone(), Arc::new(AtomicBool::new(true)))
        };
        let (tell, events) = channel();
        let publish = move |event| drop(tell.send(event));
        let (handle, thread) = engine::start(folder.path().into(), None, desk, publish).unwrap();
        let console = Self { handle, thread, events };
        // the interface asks for nothing before it has heard how the PC was found
        console.hear(|event| matches!(event, Event::View(_)));
        console
    }

    /// The events up to the one that is waited for.
    fn hear(&self, last: impl Fn(&Event) -> bool) -> Vec<Event> {
        let mut heard = Vec::new();
        loop {
            heard.push(self.events.recv_timeout(LIMIT).unwrap_or_else(|_| panic!("nothing more after {heard:?}")));
            if last(&heard[heard.len() - 1]) {
                return heard;
            }
        }
    }

    fn enter(&self, config: Config) -> Phase {
        assert!(self.handle.forward(Command::Start { config: Box::new(config), ask: false }));
        self.settled()
    }

    fn back(&self) -> Phase {
        self.handle.back();
        self.settled()
    }

    fn settled(&self) -> Phase {
        self.handle.settled(LIMIT).phase
    }

    fn quit(self) {
        self.handle.quit();
        self.thread.join().unwrap();
    }
}

/// Keeps the errors made on purpose out of the test's output.
fn quiet_traps() {
    static ONCE: Once = Once::new();
    ONCE.call_once(|| {
        let usual = panic::take_hook();
        panic::set_hook(Box::new(move |info| {
            if !info.payload_as_str().is_some_and(|why| why.starts_with(TRAP)) {
                usual(info);
            }
        }));
    });
}

/// The desktop as someone sees it: a screen that is off has no place and no mode.
fn seen(mut desktop: Desktop) -> Desktop {
    for monitor in desktop.monitors.iter_mut().filter(|m| !m.on) {
        (monitor.mode, monitor.position) = (mode(0, 0, 0), (0, 0));
    }
    desktop
}

/// Nothing of a session is left: neither on the desktop nor in the folder.
#[track_caller]
fn assert_back(pc: &Pc, folder: &Folder, before: &Desktop, what: &str) {
    assert_eq!(seen(pc.desktop()), seen(before.clone()), "{what}: {:#?}", pc.state().calls);
    assert_eq!(folder.leftovers(), [""; 0], "{what}");
    assert!(!pc.state().recovers_at_sign_in, "{what}: nothing is left to do at the next sign-in");
}

// ── the whole way ──────────────────────────────────────────────────────────────────────────────

#[test]
fn a_session_uses_the_tv_and_gives_everything_back() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    assert_eq!(console.enter(config()), Phase::Console);

    let during = pc.desktop();
    let on: Vec<_> = during.monitors.iter().filter(|m| m.on).collect();
    assert_eq!(on.len(), 1, "only the TV is on");
    assert_eq!((on[0].id, on[0].primary, on[0].hdr), (TV, true, Some(true)));
    assert_eq!(on[0].mode, mode(3840, 2160, 120));
    assert_eq!(during.roles.console.as_deref(), Some(TV_SOUND));
    assert_eq!(during.plan, FAST);
    assert_ne!(during.notifications, before.notifications);
    assert_ne!(during.refresh, before.refresh);
    assert!(!during.icons_shown);

    let view = console.handle.view();
    assert_eq!(view.launcher, Some(LauncherId::Custom("1".into())));
    assert_eq!(view.screen.map(|s| s.area), Some(Rect { x: 0, y: 0, width: 3840, height: 2160 }));

    assert_eq!(console.back(), Phase::Desktop);
    assert_back(&pc, &folder, &before, "after the session");
    assert!(!pc.state().running, "the launcher was asked to close");
    console.quit();
}

#[test]
fn going_in_and_out_many_times_changes_nothing() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    for round in 0..25 {
        assert_eq!(console.enter(config()), Phase::Console, "round {round}");
        assert_eq!(console.back(), Phase::Desktop, "round {round}");
        assert_back(&pc, &folder, &before, &format!("round {round}"));
    }
    console.quit();
}

// ── one thing goes wrong, at every point of the way ────────────────────────────────────────────

/// Checks each way of hiding the other screens.
fn in_every_way(check: impl Fn(Config) + Sync) {
    let check = &check;
    std::thread::scope(|scope| {
        for strategy in [DISCONNECT, CURTAIN, TURN_OFF] {
            scope.spawn(move || check(Config { hide_strategy: strategy.into(), ..config() }));
        }
    });
}

/// How many things a whole session asks of the PC.
fn calls_of(config: &Config) -> usize {
    let (pc, folder) = (Pc::real(), Folder::new());
    let console = Console::on(&pc, &folder);
    assert_eq!(console.enter(config.clone()), Phase::Console);
    assert_eq!(console.back(), Phase::Desktop);
    console.quit();
    let calls = pc.state().calls.len();
    assert!(calls > 25, "{calls}");
    calls
}

/// Runs a session in which `surprise` happens at one call after another, and hands over what is left.
fn at_every_call(
    config: &Config,
    start: impl Fn(&Arc<Pc>, &Folder) -> Console + Sync,
    surprise: impl Fn(&Arc<Pc>, &Handle) -> Surprise + Sync,
    check: impl Fn(&str, &Arc<Pc>, &Folder, &Desktop, Console) + Sync,
) {
    let run = |at| {
        let (pc, folder) = (Pc::real(), Folder::new());
        let before = pc.desktop();
        let console = start(&pc, &folder);
        pc.state().surprise = Some((at, surprise(&pc, &console.handle)));
        if console.enter(config.clone()) == Phase::Console {
            console.back();
        }
        check(&format!("{} at {at}", config.hide_strategy), &pc, &folder, &before, console);
    };
    let run = &run;
    std::thread::scope(|scope| {
        for at in 0..calls_of(config) {
            scope.spawn(move || run(at));
        }
    });
}

#[test]
fn an_internal_error_anywhere_brings_the_desktop_back() {
    in_every_way(|config| {
        at_every_call(
            &config,
            Console::on,
            |_, _| Surprise::Panic,
            |what, pc, folder, before, console| {
                console.hear(|event| matches!(event, Event::NotStarted(Problem::Failed(_))));
                assert_back(pc, folder, before, what);
                // and the engine that took over works
                assert_eq!(console.enter(config.clone()), Phase::Console, "{what}");
                assert_eq!(console.back(), Phase::Desktop, "{what}");
                assert_back(pc, folder, before, what);
                console.quit();
            },
        );
    });
}

#[test]
fn a_crash_anywhere_is_repaired_by_the_next_start() {
    in_every_way(|config| {
        at_every_call(
            &config,
            Console::mortal,
            |_, _| Surprise::Panic,
            |what, pc, folder, before, console| {
                console.thread.join().unwrap();
                assert!(seen(pc.desktop()) == seen(before.clone()) || pc.state().recovers_at_sign_in, "{what}: the next sign-in helps");
                let next = Console::on(pc, folder);
                next.handle.recover(true);
                assert_eq!(next.settled(), Phase::Desktop, "{what}");
                assert_back(pc, folder, before, what);
                next.quit();
            },
        );
    });
}

#[test]
fn going_back_during_any_step_of_the_way_in_ends_on_the_desktop() {
    in_every_way(|config| {
        at_every_call(
            &config,
            Console::on,
            |_, handle| {
                let handle = handle.clone();
                Surprise::Event(Box::new(move || handle.back()))
            },
            |what, pc, folder, before, console| {
                assert_eq!(console.settled(), Phase::Desktop, "{what}");
                assert_back(pc, folder, before, what);
                console.quit();
            },
        );
    });
}

#[test]
fn whatever_windows_refuses_there_is_a_way_back() {
    in_every_way(|config| {
        at_every_call(
            &config,
            Console::on,
            |_, _| Surprise::Refusal,
            |what, pc, folder, before, console| {
                // one more try by hand finishes what didn't work the first time
                console.handle.recover(false);
                assert_eq!(console.settled(), Phase::Desktop, "{what}");
                if console.handle.view().pending == [Part::Hdr] {
                    // a TV that is off can't change its HDR; the next session on it does
                    console.events.try_iter().for_each(drop);
                    assert_eq!(console.enter(config.clone()), Phase::Console, "{what}");
                    assert!(!console.events.try_iter().any(|e| matches!(e, Event::Skipped(_))), "{what}: HDR is used again");
                    assert_eq!(console.back(), Phase::Desktop, "{what}");
                }
                assert_back(pc, folder, before, what);
                console.quit();
            },
        );
    });
}

#[test]
fn a_locked_pc_is_left_alone_and_put_back_after_unlocking() {
    in_every_way(|config| {
        at_every_call(
            &config,
            Console::on,
            |pc, handle| {
                let (pc, handle) = (pc.clone(), handle.clone());
                Surprise::Event(Box::new(move || {
                    pc.at_the_pc.store(false, Ordering::Release);
                    handle.call_off();
                }))
            },
            |what, pc, folder, before, console| {
                let while_locked = pc.state().calls.len();
                std::thread::sleep(Duration::from_millis(300));
                assert_eq!(pc.state().calls.len(), while_locked, "{what}: a locked PC is left alone");
                pc.at_the_pc.store(true, Ordering::Release);
                console.handle.nudge(Nudge::Back);
                std::thread::sleep(Duration::from_millis(50));
                if console.settled() == Phase::Console {
                    assert_eq!(console.back(), Phase::Desktop, "{what}");
                }
                assert_eq!(console.settled(), Phase::Desktop, "{what}");
                assert_back(pc, folder, before, what);
                console.quit();
            },
        );
    });
}

#[test]
fn closing_windows_puts_the_desktop_back_and_leaves_the_programs_to_windows() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    console.handle.close();
    assert!(!console.handle.is_away(), "nothing to wait for on the desktop");
    assert_eq!(console.enter(config()), Phase::Console);
    assert!(pc.state().recovers_at_sign_in, "in case the PC is switched off instead");
    assert!(console.handle.is_away());
    console.handle.close();
    assert!(console.handle.is_away(), "from the first moment on");
    assert_eq!(console.settled(), Phase::Desktop);
    assert!(!console.handle.is_away());
    assert_back(&pc, &folder, &before, "Windows closes");
    assert!(pc.state().running, "Windows closes the launcher itself");
    console.quit();
}

#[test]
fn the_emergency_key_works_from_everywhere() {
    let (pc, folder, before, _) = crashed_in_a_session();
    let console = Console::on(&pc, &folder);
    console.handle.rescue();
    assert_eq!(console.settled(), Phase::Desktop, "after a crash");
    assert_back(&pc, &folder, &before, "after a crash");
    let calls = pc.state().calls.len();
    console.handle.rescue();
    assert_eq!(console.settled(), Phase::Desktop);
    assert_eq!(pc.state().calls.len(), calls, "nothing to do on the desktop");
    // even before the engine has got to a start
    assert!(console.handle.forward(Command::Start { config: Box::new(config()), ask: false }));
    console.handle.rescue();
    assert_eq!(console.settled(), Phase::Desktop);
    assert_back(&pc, &folder, &before, "a start that was called off");
    console.quit();
}

// ── screens and outputs that take their time, or go away ───────────────────────────────────────

#[test]
fn the_sound_of_a_screen_that_was_off_is_waited_for() {
    let (pc, folder) = (Pc::real(), Folder::new());
    pc.state().desktop.roles = Roles::all(DESK_SOUND);
    pc.state().sound_delay = Duration::from_millis(500);
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    assert_eq!(console.enter(config()), Phase::Console);
    assert_eq!(console.back(), Phase::Desktop);
    assert_back(&pc, &folder, &before, "a late output");
    console.quit();
}

/// Goes back while the headset, which was the output before, has switched itself off.
fn back_without_the_headset(pc: &Arc<Pc>, folder: &Folder) -> (Console, Desktop) {
    pc.state().desktop.roles = Roles::all(HEADSET);
    let before = pc.desktop();
    let console = Console::on(pc, folder);
    assert_eq!(console.enter(config()), Phase::Console);
    pc.state().gone.insert(HEADSET);
    assert_eq!(console.back(), Phase::Desktop, "a headset that is off holds nobody up");
    assert_eq!(pc.desktop().roles, Roles::all(SPEAKERS));
    (console, before)
}

#[test]
fn an_output_that_was_away_is_chosen_again_when_it_is_back() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let (console, before) = back_without_the_headset(&pc, &folder);
    // nothing else is waiting for it, not even the next session
    assert_eq!(console.enter(config()), Phase::Console);
    assert_eq!(console.back(), Phase::Desktop);

    pc.state().gone.clear();
    console.handle.nudge(Nudge::Sound);
    console.quit();
    assert_back(&pc, &folder, &before, "the headset is back");
}

#[test]
fn an_output_chosen_meanwhile_stays() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let (console, _) = back_without_the_headset(&pc, &folder);
    pc.state().desktop.roles = Roles::all(DESK_SOUND);
    pc.state().gone.clear();
    console.handle.nudge(Nudge::Sound);
    console.quit();
    assert_eq!(pc.desktop().roles, Roles::all(DESK_SOUND));
    assert_eq!(folder.leftovers(), [""; 0]);
}

#[test]
fn a_monitor_that_comes_back_later_ends_the_way_back() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    assert_eq!(console.enter(config()), Phase::Console);
    pc.unplug(DESK);
    assert_eq!(console.back(), Phase::Recovery);
    let on: Vec<_> = pc.desktop().monitors.into_iter().filter(|m| m.on).map(|m| m.id).collect();
    assert!(on.contains(&TV), "the TV stays on until everything else is back");
    assert!(console.handle.view().unfinished.is_some());

    // something else changes: nothing to do yet
    console.handle.nudge(Nudge::Displays);
    std::thread::sleep(Duration::from_millis(100));
    assert_eq!(console.settled(), Phase::Recovery);

    pc.plug(DESK, false);
    console.handle.nudge(Nudge::Displays);
    console.hear(|event| matches!(event, Event::Back(left) if left.is_empty()));
    assert_back(&pc, &folder, &before, "the monitor is back");
    console.quit();
}

#[test]
fn a_tv_unplugged_at_any_moment_leaves_the_desk_as_it_was() {
    in_every_way(|config| {
        at_every_call(
            &config,
            Console::on,
            |pc, _| {
                let pc = pc.clone();
                Surprise::Event(Box::new(move || pc.unplug(TV)))
            },
            |what, pc, folder, before, console| {
                // HDR can only be given back to a TV that is there
                pc.plug(TV, true);
                console.handle.recover(false);
                assert_eq!(console.settled(), Phase::Desktop, "{what}");
                let mut now = pc.desktop();
                let tv = now.monitors.iter_mut().find(|m| m.id == TV).unwrap();
                (tv.on, tv.primary) = (false, false);
                assert_eq!(seen(now), seen(before.clone()), "{what}: {:#?}", pc.state().calls);
                assert_eq!(folder.leftovers(), [""; 0], "{what}");
                console.quit();
            },
        );
    });
}

// ── how long it takes ──────────────────────────────────────────────────────────────────────────

/// Turns the TV on and makes it the game screen, on a PC whose clock moves only while someone waits.
fn tv_on(pc: &Pc) -> Option<Duration> {
    let started = pc.clock();
    if !ensure_active(pc, TV, pc).unwrap() {
        return None;
    }
    wait_ready(pc, TV, true, &[], pc).unwrap()?;
    apply_mode(pc, TV, &mode(3840, 2160, 120), false, None, pc).unwrap()?;
    Some(pc.clock() - started)
}

#[test]
fn a_screen_that_is_quick_costs_no_time() {
    assert_eq!(tv_on(&Pc::pretend()), Some(Duration::ZERO));
}

#[test]
fn a_slow_tv_is_noticed_soon_after_it_is_on() {
    for seconds in [1, 4, 7, 10] {
        let (pc, delay) = (Pc::pretend(), Duration::from_secs(seconds));
        pc.state().delay = delay;
        let took = tv_on(&pc).unwrap();
        assert!(took >= delay && took <= delay + Duration::from_millis(250), "{seconds} s: {took:?}");
    }
}

#[test]
fn a_tv_that_never_turns_on_is_given_up() {
    let pc = Pc::pretend();
    pc.state().delay = Duration::MAX / 2;
    assert_eq!(tv_on(&pc), None);
    assert!((11..=13).contains(&pc.clock().as_secs()), "{:?}", pc.clock());
    assert!(pc.count("enable") <= 5, "{:?}", pc.state().calls);
}

#[test]
fn a_driver_that_refuses_at_first_is_asked_again_soon() {
    let pc = Pc::pretend();
    pc.state().surprise = Some((0, Surprise::Refusal));
    assert!(tv_on(&pc).unwrap() < Duration::from_millis(600));
}

// ── many hands at once ─────────────────────────────────────────────────────────────────────────

#[test]
fn requests_from_everywhere_never_leave_anything_behind() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    let started = Instant::now();
    std::thread::scope(|scope| {
        for hand in 1..=6u64 {
            let (handle, pc) = (console.handle.clone(), pc.clone());
            scope.spawn(move || {
                let mut dice = hand.wrapping_mul(0x9E37_79B9_7F4A_7C15);
                let mut through = (0, Instant::now());
                for step in 0.. {
                    let launched = pc.state().launched;
                    if step >= 400 && launched >= 3 || started.elapsed() > Duration::from_secs(60) {
                        break;
                    }
                    // A quarter of a second after a session got through, the next one is let through, however
                    // long the disk takes to record it. Otherwise none ever would be on a slow PC.
                    if launched != through.0 {
                        through = (launched, Instant::now());
                    }
                    let calm = through.1.elapsed() > Duration::from_millis(250) && handle.view().phase != Phase::Console;
                    // xorshift: the same order every time, as far as the threads allow
                    dice ^= dice << 13;
                    dice ^= dice >> 7;
                    dice ^= dice << 17;
                    match dice % 24 {
                        12..=15 | 23.. if calm => {}
                        0..=11 => drop(handle.forward(Command::Start { config: Box::new(config()), ask: false })),
                        12..=14 => handle.back(),
                        15 => handle.call_off(),
                        16..=19 => handle.nudge(if dice & 64 == 0 { Nudge::Displays } else { Nudge::Sound }),
                        20..=22 => handle.send(Command::Output(HEADSET.into())),
                        _ => {
                            pc.at_the_pc.store(false, Ordering::Release);
                            std::thread::sleep(Duration::from_millis(2));
                            pc.at_the_pc.store(true, Ordering::Release);
                            handle.nudge(Nudge::Back);
                        }
                    }
                    std::thread::sleep(Duration::from_micros(dice % 16_000));
                }
            });
        }
    });
    console.settled();
    console.handle.nudge(Nudge::Back);
    assert_eq!(console.back(), Phase::Desktop);
    assert!(pc.state().launched >= 3, "only {} sessions got as far as the launcher", pc.state().launched);
    // a choice made on the desktop is one for good
    pc.state().desktop.roles = before.roles.clone();
    assert_back(&pc, &folder, &before, "after all of it");
    console.quit();
}

// ── the record of a session ────────────────────────────────────────────────────────────────────

/// The record on disk in the middle of a session, and the PC as a crash leaves it then.
fn crashed_in_a_session() -> (Arc<Pc>, Folder, Desktop, Vec<u8>) {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::mortal(&pc, &folder);
    assert_eq!(console.enter(config()), Phase::Console);
    let next = pc.state().calls.len();
    pc.state().surprise = Some((next, Surprise::Panic));
    console.handle.back();
    console.thread.join().unwrap();
    let record = std::fs::read(folder.path().join("session.json")).unwrap();
    (pc, folder, before, record)
}

#[test]
fn a_crash_while_repairing_a_crash_is_repaired_too() {
    for at in 0..60 {
        let (pc, folder, before, _) = crashed_in_a_session();
        let second = Console::mortal(&pc, &folder);
        let next = pc.state().calls.len() + at;
        pc.state().surprise = Some((next, Surprise::Panic));
        second.handle.recover(true);
        second.settled();
        if pc.state().surprise.is_some() {
            // it got to its end
            assert_back(&pc, &folder, &before, "without a crash");
            assert!(at > 10, "only {at} calls");
            return second.quit();
        }
        second.thread.join().unwrap();
        let third = Console::on(&pc, &folder);
        third.handle.recover(true);
        assert_eq!(third.settled(), Phase::Desktop, "at {at}");
        assert_back(&pc, &folder, &before, &format!("at {at}"));
        third.quit();
    }
    panic!("a repair has more steps than expected");
}

#[test]
fn a_pc_that_crashes_every_time_is_not_changed_again_and_again() {
    let (pc, folder, before, _) = crashed_in_a_session();
    for _ in 0..2 {
        let console = Console::mortal(&pc, &folder);
        let next = pc.state().calls.len() + 3;
        pc.state().surprise = Some((next, Surprise::Panic));
        console.handle.recover(true);
        console.thread.join().unwrap();
    }
    let console = Console::on(&pc, &folder);
    let calls = pc.state().calls.len();
    console.handle.recover(true);
    assert_eq!(console.settled(), Phase::Recovery, "twice is enough without being asked");
    assert_eq!(pc.state().calls.len(), calls, "and nothing is touched");
    console.handle.recover(false);
    assert_eq!(console.settled(), Phase::Desktop);
    assert_back(&pc, &folder, &before, "asked by hand");
    console.quit();
}

#[test]
fn a_damaged_record_is_never_taken_for_no_record() {
    let (_, _, _, record) = crashed_in_a_session();
    let cuts = (0..record.len()).step_by(97).map(|cut| record[..cut].to_vec());
    for damaged in cuts.chain([vec![0; record.len()], b"{}".into(), b"null".into(), b"[1]".into()]) {
        let (pc, folder) = (Pc::real(), Folder::new());
        std::fs::write(folder.path().join("session.json"), &damaged).unwrap();
        let console = Console::on(&pc, &folder);
        let view = console.handle.view();
        assert_eq!(view.phase, Phase::Recovery, "{} bytes", damaged.len());
        assert!(view.unfinished.is_some_and(|u| !u.readable));

        assert_eq!(console.enter(config()), Phase::Recovery, "nothing starts before it is dealt with");
        console.handle.recover(true);
        assert_eq!(console.settled(), Phase::Recovery);
        let changes = pc.state().calls.iter().filter(|call| !call.starts_with("cl")).count();
        assert_eq!(changes, 0, "a record that can't be trusted changes nothing: {:?}", pc.state().calls);

        console.handle.send(Command::KeepDesktop);
        console.hear(|event| matches!(event, Event::View(view) if view.phase == Phase::Desktop));
        let kept: Vec<_> = folder.leftovers();
        assert_eq!(kept, ["recovery-20261224200000"], "moved aside, not deleted");
        assert_eq!(std::fs::read(folder.path().join(&kept[0]).join("session.json")).unwrap(), damaged);
        assert_eq!(console.enter(config()), Phase::Console);
        assert_eq!(console.back(), Phase::Desktop);
        console.quit();
    }
}

#[test]
fn a_record_that_cannot_be_written_stops_the_start_before_anything_changes() {
    let (pc, folder) = (Pc::real(), Folder::new());
    let before = pc.desktop();
    let console = Console::on(&pc, &folder);
    // a folder where the record should be: no write can replace it
    std::fs::create_dir_all(folder.path().join("session.json").join("x")).unwrap();
    console.handle.forward(Command::Start { config: Box::new(config()), ask: false });
    let heard = console.hear(|event| matches!(event, Event::NotStarted(_)));
    assert!(matches!(heard.last(), Some(Event::NotStarted(Problem::RestoreFirst | Problem::RecordNotSaved(_)))), "{heard:?}");
    assert_eq!(pc.desktop(), before);
    console.quit();
}
