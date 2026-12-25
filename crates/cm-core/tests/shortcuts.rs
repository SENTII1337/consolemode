//! Which combinations may be a shortcut, what they are called, and recording one from a pad.

use cm_core::config::Config;
use cm_core::shortcuts::{
    A, B, BACK, Capture, CaptureError, DPAD_RIGHT, DPAD_UP, GUIDE, LB, SLOTS, START, Slot, X, Y, check_capture, find_conflict, format,
    is_acceptable, masks, overlaps, presets, sanitize, suggested,
};

const UNSET: [u16; 4] = [0; 4];

fn with(slot: Slot, mask: u16) -> [u16; 4] {
    let mut all = UNSET;
    all[slot.index()] = mask;
    all
}

#[test]
fn what_is_suggested_works_together_and_can_be_picked() {
    let all = SLOTS.map(suggested);
    for slot in SLOTS {
        assert!(is_acceptable(suggested(slot)), "{slot:?}");
        assert_eq!(find_conflict(slot, suggested(slot), &all), None, "{slot:?}");
        let list = presets(slot);
        assert_eq!(list[0], suggested(slot));
        assert!(list.iter().all(|m| is_acceptable(*m)));
        assert_eq!(list.iter().collect::<std::collections::BTreeSet<_>>().len(), list.len());
    }
}

#[test]
fn a_shortcut_is_a_combination_or_the_guide_button() {
    for good in [GUIDE, BACK | Y, START | BACK | A, GUIDE | A] {
        assert!(is_acceptable(good), "{good:#x}");
    }
    // alone in every game, also moved by a stick, or not reported by every pad
    for bad in [0, A, START, DPAD_UP | DPAD_RIGHT, A | LB] {
        assert!(!is_acceptable(bad), "{bad:#x}");
    }
}

#[test]
fn two_shortcuts_collide_when_one_is_held_on_the_way_to_the_other() {
    let exit = with(Slot::Exit, START | BACK);
    assert_eq!(find_conflict(Slot::Menu, START | BACK | Y, &exit), Some(Slot::Exit));
    assert_eq!(find_conflict(Slot::Home, START | BACK, &exit), Some(Slot::Exit));
    assert_eq!(find_conflict(Slot::Menu, BACK | Y, &exit), None, "one button in common is fine");
    assert_eq!(find_conflict(Slot::Exit, START | BACK, &exit), None, "not with itself");
    assert_eq!(find_conflict(Slot::Home, GUIDE, &UNSET), None);
    assert!(!overlaps(0, 0));
}

#[test]
fn combinations_are_named_as_on_the_pad_in_use() {
    for (mask, xbox, playstation) in
        [(BACK | Y, "Select + Y", "Create + △"), (START | BACK, "Select + Start", "Create + Options"), (GUIDE, "Xbox", "PS"), (0, "", "")]
    {
        assert_eq!((format(mask, false).as_str(), format(mask, true).as_str()), (xbox, playstation));
    }
}

#[test]
fn saved_shortcuts_are_cleaned_when_they_are_read() {
    assert_eq!([-1, 70_000, 0x0001, 0x8021].map(sanitize), [0, 0, 0, 0x8020]);
    let mut config = Config::default();
    config.set_shortcut(Slot::Home, A);
    config.set_shortcut(Slot::Menu, BACK | Y);
    config.set_shortcut(Slot::Exit, BACK | Y | START);
    config.set_shortcut(Slot::TaskView, BACK | X);
    assert_eq!(masks(&config), [0, BACK | Y, 0, BACK | X], "a lone button and one that another contains are dropped");
}

#[test]
fn old_settings_bring_no_shortcut_that_acts_until_the_user_picks_one() {
    let old: Config = serde_json::from_str(r#"{"homeButtonLaunch":true}"#).unwrap();
    // Task View changes nothing, so it is there from the start
    assert_eq!(masks(&old), with(Slot::TaskView, suggested(Slot::TaskView)));
}

// ── recording ──────────────────────────────────────────────────────────────────────────────────

#[test]
fn a_combination_counts_once_the_pad_is_let_go() {
    let mut capture = Capture::new();
    for buttons in [0, BACK, BACK | Y, Y] {
        assert_eq!(capture.feed(&[(1, buttons)]), None);
        assert_eq!(capture.current_held(), buttons);
    }
    assert_eq!(capture.feed(&[(1, 0)]), Some(BACK | Y));
    assert_eq!(capture.feed(&[(1, 0)]), None, "only once");
}

#[test]
fn buttons_that_were_never_down_together_are_no_combination() {
    let mut capture = Capture::new();
    for buttons in [0, BACK | Y, Y, Y | A] {
        capture.feed(&[(1, buttons)]);
    }
    assert_eq!(capture.feed(&[(1, 0)]), Some(BACK | Y));
}

#[test]
fn the_button_that_started_the_recording_does_not_count() {
    let mut capture = Capture::new();
    for buttons in [A, A, 0, 0, Y | B] {
        assert_eq!(capture.feed(&[(1, buttons)]), None);
    }
    assert_eq!(capture.feed(&[(1, 0)]), Some(Y | B));
}

#[test]
fn directions_are_not_recorded() {
    let mut capture = Capture::new();
    for buttons in [0, DPAD_UP | DPAD_RIGHT, 0] {
        assert_eq!(capture.feed(&[(1, buttons)]), None);
        assert_eq!(capture.current_held(), 0);
    }
}

#[test]
fn two_pads_are_never_mixed() {
    let mut capture = Capture::new();
    capture.feed(&[(1, 0), (2, 0)]);
    assert_eq!(capture.feed(&[(1, BACK), (2, Y)]), None);
    assert_eq!(capture.current_held(), BACK);
    assert_eq!(capture.feed(&[(1, 0), (2, Y)]), Some(BACK));
    assert_eq!(capture.feed(&[(1, 0), (2, Y)]), None);
    assert_eq!(capture.current_held(), Y);
    assert_eq!(capture.feed(&[(1, 0), (2, 0)]), Some(Y));
}

#[test]
fn a_pad_lying_on_its_buttons_does_not_block_the_other_one() {
    let mut capture = Capture::new();
    capture.feed(&[(1, BACK), (2, 0)]);
    capture.feed(&[(1, BACK), (2, Y)]);
    assert_eq!(capture.current_held(), Y);
    assert_eq!(capture.feed(&[(1, BACK), (2, 0)]), Some(Y));
}

#[test]
fn a_pad_that_disconnects_ends_its_recording_without_the_others_buttons() {
    let mut capture = Capture::new();
    capture.feed(&[(1, 0), (2, 0)]);
    capture.feed(&[(1, BACK), (2, 0)]);
    assert_eq!(capture.feed(&[(2, Y)]), Some(BACK));
    assert_eq!(capture.feed(&[(2, Y)]), None);
    assert_eq!(capture.feed(&[(2, 0)]), Some(Y));
}

#[test]
fn a_slow_copy_of_the_pad_does_not_hide_the_whole_combination() {
    // Programs that turn a PlayStation pad into an Xbox one leave both: the copy may be a step behind.
    for (part, whole) in [(Y, BACK | Y), (X, BACK | X), (START, START | BACK)] {
        let mut capture = Capture::new();
        capture.feed(&[(1, 0), (2, 0)]);
        capture.feed(&[(1, part), (2, 0)]);
        capture.feed(&[(1, part), (2, whole)]);
        assert_eq!(capture.current_held(), whole);
        assert_eq!(capture.feed(&[(1, 0), (2, 0)]), Some(whole));
    }
}

#[test]
fn a_recorded_combination_is_checked_before_it_is_saved() {
    let current = with(Slot::Exit, START | BACK);
    assert_eq!(check_capture(Slot::Menu, BACK | Y, &current), Ok(BACK | Y));
    assert_eq!(check_capture(Slot::Menu, B, &current), Err(CaptureError::Cancelled));
    assert_eq!(check_capture(Slot::Menu, A, &current), Err(CaptureError::NotAllowed));
    assert_eq!(check_capture(Slot::Menu, START | BACK | X, &current), Err(CaptureError::InUse(Slot::Exit)));
}
