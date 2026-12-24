//! Which window is the game's, when our own closes over it.

use cm_core::games::{WindowIdentity, resume_target};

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
