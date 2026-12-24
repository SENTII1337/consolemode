//! Which window is the game's, when our own closes over it, and the list of games played.

use std::path::PathBuf;

use cm_core::games::{HISTORY_LIMIT, PlayRecord, WindowIdentity, add_to_history, forget_history, read_history, resume_target};

const OURS: u32 = 1;

fn window(handle: isize, process_id: u32, started: u64, process: &str) -> WindowIdentity {
    WindowIdentity { handle, process_id, started, process: process.into() }
}

#[test]
fn the_window_in_front_is_the_one_to_go_back_to() {
    let (game, chat) = (window(10, 20, 100, "OtherGame"), window(11, 21, 200, "Discord"));
    let both = [chat, game.clone()];
    assert_eq!(resume_target(&both, 10, OURS), Some(game));
    assert_eq!(resume_target(&both, 99, OURS), None);
    // a game that runs behind it is no reason to leave it
    let (front, behind) = (window(12, 21, 200, "AnotherGame"), window(13, 22, 300, "RDR2"));
    assert_eq!(resume_target(&[behind, front.clone()], 12, OURS), Some(front));
}

#[test]
fn a_launcher_that_stays_above_its_game_gives_way_to_it() {
    let game = window(11, 21, 200, "RDR2");
    for name in ["Launcher", "LauncherPatcher", "PlayRDR2", "SocialClubHelper"] {
        let launcher = window(10, 20, 100, name);
        assert_eq!(resume_target(&[launcher.clone(), game.clone()], 10, OURS), Some(game.clone()));
        assert_eq!(resume_target(&[launcher], 10, OURS), None, "{name}");
    }
}

#[test]
fn our_window_and_steams_overlay_are_never_a_game() {
    assert_eq!(resume_target(&[window(10, OURS, 100, "ConsoleMode")], 10, OURS), None);
    assert_eq!(resume_target(&[window(10, 20, 100, "gameoverlayui")], 10, OURS), None);
    assert_eq!(resume_target(&[window(10, 20, 100, "GameOverlayUI64")], 10, OURS), None);
}

#[test]
fn numbers_that_windows_used_again_are_not_the_same_window() {
    let saved = window(10, 20, 100, "RDR2");
    assert!(saved.same_window(&window(10, 20, 100, "rdr2")));
    for other in [window(11, 20, 100, "RDR2"), window(10, 21, 100, "RDR2"), window(10, 20, 200, "RDR2"), window(10, 20, 100, "Launcher")] {
        assert!(!saved.same_window(&other), "{other:?}");
    }
    // the game made a new window
    assert!(saved.same_process(&window(11, 20, 100, "rdr2")));
    let others = [window(11, 21, 100, "RDR2"), window(11, 20, 200, "RDR2"), window(11, 20, 100, "Launcher"), window(0, 20, 100, "RDR2")];
    assert!(others.iter().all(|other| !saved.same_process(other)));
    let none = window(0, 0, 0, "");
    assert!(!none.same_window(&none) && !none.same_process(&none));
}

// ── play history ───────────────────────────────────────────────────────────────────────────────

/// A history file of one test, deleted with it.
struct File(PathBuf);

impl File {
    fn new(name: &str) -> Self {
        let path = std::env::temp_dir().join(format!("cm-history-{name}-{}.json", std::process::id()));
        let _ = std::fs::remove_file(&path);
        Self(path)
    }

    fn starts(&self) -> Vec<i64> {
        read_history(&self.0).unwrap().iter().map(|record| record.started_utc).collect()
    }
}

impl Drop for File {
    fn drop(&mut self) {
        let _ = std::fs::remove_file(&self.0);
    }
}

fn played(started_utc: i64) -> PlayRecord {
    PlayRecord { key: "steam:1091500".into(), name: "Gra".into(), started_utc, seconds: 60, cpu_percent: Some(40), gpu_percent: None }
}

#[test]
fn the_newest_game_comes_first_and_the_oldest_leaves() {
    let file = File::new("limit");
    for start in 1..=HISTORY_LIMIT as i64 + 5 {
        add_to_history(&file.0, played(start)).unwrap();
    }
    let starts = file.starts();
    assert_eq!((starts.len(), starts[0], starts.last()), (HISTORY_LIMIT, 105, Some(&6)));
    assert_eq!(read_history(&file.0).unwrap()[0], played(105));
}

#[test]
fn one_record_goes_and_the_rest_stays() {
    let file = File::new("one");
    for start in 1..=3 {
        add_to_history(&file.0, played(start)).unwrap();
    }
    forget_history(&file.0, Some(&played(2))).unwrap();
    assert_eq!(file.starts(), [3, 1]);
    // one that is gone already changes nothing
    forget_history(&file.0, Some(&played(2))).unwrap();
    assert_eq!(file.starts(), [3, 1]);
    forget_history(&file.0, None).unwrap();
    assert!(!file.0.exists());
    assert!(file.starts().is_empty());
}

#[test]
fn a_damaged_history_is_kept_until_someone_clears_it() {
    let file = File::new("damaged");
    std::fs::write(&file.0, "[{\"Key\":").unwrap();
    assert!(read_history(&file.0).is_err());
    assert!(add_to_history(&file.0, played(1)).is_err());
    assert!(forget_history(&file.0, Some(&played(1))).is_err());
    assert_eq!(std::fs::read_to_string(&file.0).unwrap(), "[{\"Key\":");
    forget_history(&file.0, None).unwrap();
    add_to_history(&file.0, played(1)).unwrap();
    assert_eq!(file.starts(), [1]);
}

#[test]
fn a_game_that_ends_while_another_is_deleted_is_not_lost() {
    let file = File::new("both");
    for start in 1..=40 {
        add_to_history(&file.0, played(start)).unwrap();
    }
    std::thread::scope(|scope| {
        scope.spawn(|| (41..=80).for_each(|start| add_to_history(&file.0, played(start)).unwrap()));
        scope.spawn(|| (1..=40).for_each(|start| forget_history(&file.0, Some(&played(start))).unwrap()));
    });
    assert_eq!(file.starts(), (41..=80).rev().collect::<Vec<_>>());
}
