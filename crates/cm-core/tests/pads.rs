//! What the controllers do, played back button by button.

use std::time::Duration;

use cm_core::pads::{Action, GuideAction, GuideGesture, Holds, Navigator, Pace, Pad, Purpose};
use cm_core::shortcuts::{A, B, BACK, DPAD_DOWN, GUIDE, START, Slot, X, Y};

const PANEL: u16 = BACK | Y;

fn ms(time: u64) -> Duration {
    Duration::from_millis(time)
}

fn pad(id: u32, buttons: u16) -> Pad {
    Pad { id, buttons, ..Pad::default() }
}

fn holds() -> Holds {
    let mut holds = Holds::default();
    holds.configure(Slot::Menu, PANEL, false);
    holds.update(&[pad(1, 0)], ms(0));
    holds
}

/// Presses and lets go of the Guide button at these times, and looks every 40 ms, as during a game.
fn guide(presses: &[(u64, u64)], until: u64) -> Vec<(u64, GuideAction)> {
    let mut gesture = GuideGesture::default();
    (0..until)
        .step_by(40)
        .filter_map(|now| {
            let down = presses.iter().any(|(from, to)| (*from..*to).contains(&now));
            gesture.update(&[pad(1, if down { GUIDE } else { 0 })], ms(now)).map(|action| (now, action))
        })
        .collect()
}

#[test]
fn a_shortcut_fires_once_after_its_whole_hold() {
    let mut holds = holds();
    assert!(holds.update(&[pad(1, PANEL)], ms(100)).is_empty());
    assert!(!holds.is_coming(ms(500)));
    assert!(holds.is_coming(ms(700)));
    assert!(holds.update(&[pad(1, PANEL)], ms(1050)).is_empty());
    assert_eq!(holds.update(&[pad(1, PANEL)], ms(1100)), [Slot::Menu]);
    assert!(!holds.is_coming(ms(1100)));
    assert!(holds.update(&[pad(1, PANEL)], ms(3000)).is_empty(), "still the same hold");
    holds.update(&[pad(1, 0)], ms(3100));
    holds.update(&[pad(1, PANEL)], ms(3200));
    assert_eq!(holds.update(&[pad(1, PANEL)], ms(4200)), [Slot::Menu]);
}

#[test]
fn a_shortcut_needs_exactly_its_buttons_on_one_pad() {
    let mut shared = holds();
    shared.update(&[pad(1, 0), pad(2, 0)], ms(0));
    for now in (100..3000).step_by(100) {
        assert!(shared.update(&[pad(1, BACK), pad(2, Y)], ms(now)).is_empty(), "two pads don't share a shortcut");
    }
    let mut more = holds();
    for now in (100..3000).step_by(100) {
        assert!(more.update(&[pad(1, PANEL | A)], ms(now)).is_empty(), "another button makes it something else");
    }
}

#[test]
fn what_was_held_before_never_becomes_a_shortcut() {
    let mut fresh = Holds::default();
    fresh.configure(Slot::Menu, PANEL, false);
    for now in (0..3000).step_by(100) {
        assert!(fresh.update(&[pad(1, PANEL)], ms(now)).is_empty(), "held since before the program started");
    }
    let mut woken = holds();
    woken.update(&[pad(1, PANEL)], ms(100));
    woken.reset();
    for now in (200..3000).step_by(100) {
        assert!(woken.update(&[pad(1, PANEL)], ms(now)).is_empty(), "held since before the PC slept");
    }
}

#[test]
fn either_button_may_come_first_and_the_hold_counts_from_the_second() {
    for first in [BACK, Y] {
        let mut holds = holds();
        for (buttons, now) in [(first, 1), (PANEL, 1500), (0, 2499), (PANEL, 2600), (PANEL, 3599)] {
            assert!(holds.update(&[pad(1, buttons)], ms(now)).is_empty(), "{now}");
        }
        assert_eq!(holds.update(&[pad(1, PANEL)], ms(3600)), [Slot::Menu]);
        // letting go of one button only is not letting go
        for (buttons, now) in [(first, 8100), (PANEL, 8200), (PANEL, 9300)] {
            assert!(holds.update(&[pad(1, buttons)], ms(now)).is_empty(), "{now}");
        }
    }
}

#[test]
fn a_second_pad_neither_helps_nor_disturbs() {
    let mut holds = holds();
    holds.update(&[pad(1, 0), pad(2, 0)], ms(0));
    holds.update(&[pad(1, PANEL), pad(2, 0)], ms(100));
    assert_eq!(holds.update(&[pad(1, PANEL), pad(2, PANEL)], ms(1100)), [Slot::Menu]);
    // the copy Steam makes of the same pad lets go later: no second panel
    for (first, copy, now) in [(0, PANEL, 1200), (0, PANEL, 3000), (0, 0, 3100), (PANEL, PANEL, 3200)] {
        assert!(holds.update(&[pad(1, first), pad(2, copy)], ms(now)).is_empty(), "{now}");
    }
    assert_eq!(holds.update(&[pad(1, PANEL), pad(2, PANEL)], ms(4200)), [Slot::Menu]);
}

#[test]
fn a_new_setting_does_not_start_the_other_shortcuts_again() {
    let mut holds = holds();
    holds.update(&[pad(1, PANEL)], ms(100));
    holds.configure(Slot::TaskView, GUIDE, false);
    holds.configure(Slot::Menu, PANEL, false);
    assert_eq!(holds.update(&[pad(1, PANEL)], ms(1100)), [Slot::Menu]);
    // turned off and on again while held: it has to be pressed anew
    holds.configure(Slot::Menu, 0, false);
    holds.configure(Slot::Menu, PANEL, false);
    assert!(holds.update(&[pad(1, PANEL)], ms(2000)).is_empty() && holds.update(&[pad(1, PANEL)], ms(4000)).is_empty());
    holds.configure(Slot::Menu, 0, false);
    holds.configure(Slot::TaskView, A, false);
    assert!(!holds.is_active(), "a lone button is no shortcut");
}

#[test]
fn a_pad_that_goes_takes_its_hold_with_it() {
    let mut holds = holds();
    holds.update(&[pad(1, PANEL)], ms(100));
    holds.update(&[], ms(600));
    assert!(holds.update(&[pad(1, PANEL)], ms(1200)).is_empty());
    assert!(holds.update(&[pad(1, PANEL)], ms(5000)).is_empty(), "it came back with the buttons down");
}

#[test]
fn the_guide_button_tells_its_gestures_apart_at_the_pace_of_a_game() {
    assert_eq!(guide(&[(400, 480)], 3000).iter().map(|(_, action)| *action).collect::<Vec<_>>(), [GuideAction::Steam]);
    assert_eq!(guide(&[(400, 480), (680, 760)], 3000).iter().map(|(_, a)| *a).collect::<Vec<_>>(), [GuideAction::ShowConsoleMode]);
    let held = guide(&[(400, 7000)], 9000);
    assert_eq!(held.len(), 1);
    assert_eq!(held[0].1, GuideAction::Panel);
    assert!((5400..5500).contains(&held[0].0), "{held:?}");
    assert!(guide(&[(400, 1400)], 3000).is_empty(), "longer than a press and shorter than the hold: a change of mind");
}

#[test]
fn a_gesture_belongs_to_the_pad_that_began_it() {
    let mut gesture = GuideGesture::default();
    let mut at = |first: u16, second: u16, now: u64| gesture.update(&[pad(1, first), pad(2, second)], ms(now));
    assert_eq!([at(0, 0, 0), at(GUIDE, 0, 10), at(0, 0, 50)], [None; 3]);
    assert_eq!([at(0, GUIDE, 200), at(0, 0, 250)], [None; 2], "another pad doesn't make it a double press");
    assert_eq!(at(0, 0, 401), Some(GuideAction::Steam));
}

#[test]
fn another_button_or_a_lost_pad_ends_a_gesture() {
    let play = |steps: &[(Option<u16>, u64)]| {
        let mut gesture = GuideGesture::default();
        gesture.update(&[pad(1, 0)], ms(0));
        steps
            .iter()
            .filter_map(|(b, now)| gesture.update(&b.map(|b| pad(1, b)).into_iter().collect::<Vec<_>>(), ms(*now)))
            .collect::<Vec<_>>()
    };
    // Guide + A is a picture taken in Steam, not a press of Guide
    assert!(play(&[(Some(GUIDE), 10), (Some(0), 50), (Some(GUIDE | A), 100), (Some(GUIDE), 1000), (Some(GUIDE), 7000)]).is_empty());
    assert!(
        play(&[(Some(GUIDE), 10), (None, 100), (Some(GUIDE), 200), (Some(GUIDE), 6000)]).is_empty(),
        "it came back with the button down"
    );
    assert_eq!(play(&[(Some(GUIDE), 10), (Some(0), 50), (Some(GUIDE), 100), (Some(GUIDE), 5099)]), []);
    assert_eq!(
        play(&[(Some(GUIDE), 10), (Some(0), 50), (Some(GUIDE), 100), (Some(GUIDE), 5100), (Some(0), 5200)]),
        [GuideAction::Panel],
        "the second press held"
    );
}

#[test]
fn a_gesture_that_is_called_off_leaves_nothing_behind() {
    let mut gesture = GuideGesture::default();
    for (buttons, now) in [(0, 0), (GUIDE, 10), (0, 50)] {
        gesture.update(&[pad(1, buttons)], ms(now));
    }
    gesture.reset();
    for (buttons, now) in [(GUIDE, 200), (0, 250), (0, 1000)] {
        assert_eq!(gesture.update(&[pad(1, buttons)], ms(now)), None);
    }
}

#[test]
fn a_mirrored_pad_makes_no_second_gesture() {
    let mut gesture = GuideGesture::default();
    let mut seen = Vec::new();
    for now in (0..3000).step_by(40) {
        // Steam Input repeats what the first pad does a moment later.
        let (first, copy) = ((400..500).contains(&now), (440..540).contains(&now));
        let pads = [pad(1, if first { GUIDE } else { 0 }), pad(2, if copy { GUIDE } else { 0 })];
        seen.extend(gesture.update(&pads, ms(now)));
    }
    assert_eq!(seen, [GuideAction::Steam]);
}

#[test]
fn the_panel_gets_ready_while_the_guide_button_is_still_held() {
    let mut gesture = GuideGesture::default();
    gesture.update(&[pad(1, 0)], ms(0));
    gesture.update(&[pad(1, GUIDE)], ms(100));
    assert!(!gesture.is_coming(ms(1000)));
    assert!(gesture.is_coming(ms(2700)));
}

#[test]
fn a_held_direction_repeats_and_a_window_that_opens_ignores_what_is_down() {
    let mut navigator = Navigator::new(&[], false);
    assert!(navigator.update(&[pad(1, A)], ms(0)).is_empty(), "down since before the window");
    navigator.update(&[pad(1, 0)], ms(20));
    assert_eq!(navigator.update(&[pad(1, A)], ms(40)), [Action::Confirm]);
    navigator.update(&[pad(1, 0)], ms(60));
    let moves: usize = (100..1100).step_by(10).map(|now| navigator.update(&[pad(1, DPAD_DOWN)], ms(now)).len()).sum();
    assert_eq!(moves, 6, "once, and after 400 ms again every 120 ms");
}

#[test]
fn a_button_of_a_shortcut_acts_when_it_is_let_go() {
    let mut navigator = Navigator::new(&[PANEL], false);
    navigator.update(&[pad(1, 0)], ms(0));
    assert!(navigator.update(&[pad(1, Y)], ms(10)).is_empty());
    assert_eq!(navigator.update(&[pad(1, 0)], ms(90)), [Action::Alt]);
    navigator.update(&[pad(1, PANEL)], ms(200));
    assert!(navigator.update(&[pad(1, 0)], ms(1300)).is_empty(), "it was the shortcut");
}

#[test]
fn a_shortcut_never_also_acts_in_the_window() {
    for face in [A, B, X, Y] {
        let both = face | BACK;
        let mut navigator = Navigator::new(&[both], false);
        let mut quiet = |steps: &[u16]| steps.iter().all(|b| navigator.update(&[pad(1, *b)], ms(0)).is_empty());
        assert!(quiet(&[both, face, 0]), "down since before the window");
        assert!(quiet(&[face, both, face, 0]), "the face button first");
        assert!(quiet(&[BACK, both, BACK, 0]), "Select first");
        assert!(quiet(&[face]));
        assert_eq!(navigator.update(&[pad(1, 0)], ms(0)).len(), 1, "a press of its own still counts");
    }
    // Select on another pad makes no shortcut, and buttons without one act at once
    let mut navigator = Navigator::new(&[PANEL], false);
    navigator.update(&[pad(1, 0), pad(2, 0)], ms(0));
    navigator.update(&[pad(1, Y), pad(2, BACK)], ms(10));
    assert_eq!(navigator.update(&[pad(1, 0), pad(2, BACK)], ms(20)), [Action::Alt]);
    assert_eq!(navigator.update(&[pad(1, A), pad(2, 0)], ms(30)), [Action::Confirm]);
}

#[test]
fn after_a_dialog_nothing_counts_until_the_buttons_are_up() {
    let mut navigator = Navigator::new(&[], true);
    navigator.update(&[pad(1, 0)], ms(0));
    navigator.wait_for_neutral();
    for buttons in [A, B, 0] {
        assert!(navigator.update(&[pad(1, buttons)], ms(10)).is_empty());
    }
    navigator.update(&[pad(1, 0)], ms(20));
    assert_eq!(navigator.update(&[pad(1, A)], ms(30)), [Action::Back], "confirm and back are swapped");
    // a pad that just came may report anything at first
    navigator.update(&[pad(1, 0)], ms(40));
    assert!(navigator.update(&[pad(1, 0), pad(2, B)], ms(50)).is_empty());
}

#[test]
fn a_loose_stick_does_not_slip_sideways_in_a_list() {
    let mut navigator = Navigator::new(&[], false);
    navigator.update(&[pad(1, 0)], ms(0));
    let mut leaning = pad(1, 0);
    leaning.left = (0.6, -0.9);
    assert_eq!(navigator.update(&[leaning.clone()], ms(10)), [Action::Down]);
    navigator.update(&[pad(1, 0)], ms(20));
    leaning.left = (0.6, -0.2);
    assert_eq!(navigator.update(&[leaning], ms(30)), [Action::Right]);
}

#[test]
fn playing_does_not_make_the_pads_be_read_more_often() {
    let mut pace = Pace::default();
    let shortcuts = [0, PANEL, 0, START | BACK];
    let mut playing = pad(1, A | X);
    (playing.left, playing.triggers) = ((1., 0.4), (0., 1.));
    for now in (0..60_000).step_by(100) {
        assert_eq!(pace.next(Purpose::Holds, &shortcuts, std::slice::from_ref(&playing), ms(now)), Pace::HOLDS);
        assert_eq!(pace.next(Purpose::Taps, &shortcuts, std::slice::from_ref(&playing), ms(now)), Pace::TAPS);
    }
    // Y alone is part of every game. Select and Guide are not.
    assert_eq!(pace.next(Purpose::Holds, &shortcuts, &[pad(1, Y)], ms(60_000)), Pace::HOLDS);
    assert_eq!(pace.next(Purpose::Holds, &shortcuts, &[pad(1, BACK)], ms(60_100)), Pace::STEADY);
    assert_eq!(pace.next(Purpose::Holds, &shortcuts, &[pad(1, 0)], ms(60_300)), Pace::STEADY, "it may come again");
    assert_eq!(pace.next(Purpose::Holds, &shortcuts, &[pad(1, 0)], ms(60_700)), Pace::HOLDS);
    assert_eq!(pace.next(Purpose::Taps, &shortcuts, &[pad(1, GUIDE)], ms(61_000)), Pace::STEADY);
}

#[test]
fn a_window_answers_at_once_and_rests_when_left_alone() {
    let mut pace = Pace::default();
    assert_eq!(pace.next(Purpose::Window, &[], &[pad(1, B)], ms(0)), Pace::CLOSE);
    assert_eq!(pace.next(Purpose::Window, &[], &[pad(1, 0)], ms(400)), Pace::CLOSE);
    assert_eq!(pace.next(Purpose::Window, &[], &[pad(1, 0)], ms(1000)), Pace::STEADY);
    assert_eq!(pace.next(Purpose::Window, &[], &[pad(1, 0)], ms(11_000)), 2 * Pace::STEADY);
    let mut pointing = pad(1, 0);
    pointing.left = (0.15, 0.);
    assert_eq!(pace.next(Purpose::Pointer, &[], &[pointing], ms(12_000)), Pace::CLOSE, "a slow pointer moves smoothly too");
    assert_eq!(pace.next(Purpose::Arrivals, &[], &[pad(1, B)], ms(12_100)), Pace::ARRIVALS);
}
