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
