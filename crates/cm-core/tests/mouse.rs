//! The controller as a mouse, played back stick by stick.

use std::time::Duration;

use cm_core::controller_mouse::{Button, Feel, MouseEvent, PadMouse};
use cm_core::pads::Pad;
use cm_core::shortcuts::{A, B, START};

const FEEL: Feel = Feel { screen: 1080, speed: 1., swap_confirm: false };
const LEFT_DOWN: MouseEvent = MouseEvent::Press(Button::Left, true);
const LEFT_UP: MouseEvent = MouseEvent::Press(Button::Left, false);

fn pad(id: u32, buttons: u16) -> Pad {
    Pad { id, buttons, ..Pad::default() }
}

fn tilted(left: (f32, f32), right: (f32, f32)) -> Pad {
    Pad { id: 1, left, right, ..Pad::default() }
}

/// A mouse and its clock: a look every 8 ms.
struct Hand {
    mouse: PadMouse,
    now: Duration,
    feel: Feel,
}

impl Hand {
    fn new(feel: Feel) -> Self {
        Self { mouse: PadMouse::default(), now: Duration::ZERO, feel }
    }

    /// With pads that were seen at rest.
    fn ready() -> Self {
        let mut hand = Self::new(FEEL);
        assert_eq!(hand.look(&[pad(1, 0), pad(2, 0)]), []);
        hand
    }

    fn look(&mut self, pads: &[Pad]) -> Vec<MouseEvent> {
        self.now += Duration::from_millis(8);
        let mut events = Vec::new();
        self.mouse.update(pads, self.now, &self.feel, |event| events.push(event));
        events
    }

    /// Where a second of this takes the pointer, and how far it turns the wheel.
    fn second(&mut self, pad: &Pad) -> ((i32, i32), (i32, i32)) {
        let (mut at, mut wheel) = ((0, 0), (0, 0));
        for _ in 0..125 {
            for event in self.look(std::slice::from_ref(pad)) {
                match event {
                    MouseEvent::Move(dx, dy) => at = (at.0 + dx, at.1 + dy),
                    MouseEvent::Wheel { notches, sideways: false } => wheel.1 += notches,
                    MouseEvent::Wheel { notches, sideways: true } => wheel.0 += notches,
                    MouseEvent::Press(..) => panic!("no button was pressed"),
                }
            }
        }
        (at, wheel)
    }
}

#[test]
fn the_first_press_is_already_a_click() {
    let mut hand = Hand::ready();
    assert_eq!(hand.look(&[pad(1, A)]), [LEFT_DOWN]);
    assert_eq!(hand.look(&[pad(1, A)]), []);
    assert_eq!(hand.look(&[pad(1, 0)]), [LEFT_UP]);
    assert_eq!(hand.look(&[pad(1, B)]), [MouseEvent::Press(Button::Right, true)]);
    assert_eq!(hand.look(&[pad(1, 0)]), [MouseEvent::Press(Button::Right, false)]);
}

#[test]
fn a_button_that_was_down_before_is_not_a_click() {
    let mut hand = Hand::new(FEEL);
    assert_eq!(hand.look(&[pad(1, A)]), []);
    assert_eq!(hand.look(&[pad(1, A)]), []);
    assert_eq!(hand.look(&[pad(1, 0)]), []);
    assert_eq!(hand.look(&[pad(1, A)]), [LEFT_DOWN]);
}

#[test]
fn a_pad_that_is_lost_in_the_middle_of_a_drag_lets_go() {
    let mut hand = Hand::ready();
    assert_eq!(hand.look(&[pad(1, A)]), [LEFT_DOWN]);
    assert_eq!(hand.look(&[]), [LEFT_UP]);
    assert_eq!(hand.look(&[]), []);
    // it is back, with the button still down, and so is the one that mirrors it
    assert_eq!(hand.look(&[pad(3, A), pad(4, A)]), []);
    assert_eq!(hand.look(&[pad(3, 0), pad(4, 0)]), []);
    assert_eq!(hand.look(&[pad(3, A), pad(4, A)]), [LEFT_DOWN]);
}

#[test]
fn leaving_the_mouse_lets_go_of_its_button_once() {
    let mut hand = Hand::ready();
    hand.look(&[pad(1, A)]);
    let mut events = Vec::new();
    hand.mouse.stop(|event| events.push(event));
    hand.mouse.stop(|event| events.push(event));
    assert_eq!(events, [LEFT_UP]);
    assert_eq!(hand.look(&[pad(1, A)]), [], "still the same press");
}

#[test]
fn only_one_pad_clicks() {
    let mut hand = Hand::ready();
    assert_eq!(hand.look(&[pad(1, A), pad(2, A)]), [LEFT_DOWN]);
    assert_eq!(hand.look(&[pad(1, A), pad(2, 0)]), []);
    assert_eq!(hand.look(&[pad(1, 0), pad(2, A)]), [LEFT_UP]);
}

#[test]
fn a_worn_pad_on_the_table_does_not_hold_up_the_other_one() {
    let mut hand = Hand::new(FEEL);
    let worn = Pad { id: 7, left: (0.3, 0.), ..Pad::default() };
    assert_eq!(hand.look(&[worn.clone(), pad(1, 0)]), []);
    assert_eq!(hand.look(&[worn, pad(1, A)]), [LEFT_DOWN]);
}

#[test]
fn the_buttons_can_be_swapped() {
    let mut hand = Hand::new(Feel { swap_confirm: true, ..FEEL });
    hand.look(&[pad(1, 0)]);
    assert_eq!(hand.look(&[pad(1, B)]), [LEFT_DOWN]);
    assert_eq!(hand.look(&[pad(1, START)]), [LEFT_UP], "other buttons are none of the mouse's");
}

#[test]
fn a_stick_that_rests_off_centre_does_not_move() {
    for left in [(0., 0.), (0.1, 0.1), (0.17, 0.)] {
        assert_eq!(Hand::ready().second(&tilted(left, (0., 0.29))), ((0, 0), (0, 0)), "{left:?}");
    }
}

#[test]
fn a_slight_tilt_moves_slowly_and_never_stalls() {
    let slight = Hand::ready().second(&tilted((0.25, 0.), (0., 0.))).0.0;
    let half = Hand::ready().second(&tilted((0.5, 0.), (0., 0.))).0.0;
    let full = Hand::ready().second(&tilted((1., 0.), (0., 0.))).0.0;
    assert!(slight > 0 && slight < half && half < full / 3, "{slight} {half} {full}");
}

#[test]
fn up_and_right_are_up_and_right_and_as_far_on_a_4k_tv() {
    let (x, y) = Hand::ready().second(&tilted((0.7, 0.7), (0., 0.))).0;
    assert!(x > 0 && y == -x, "{x} {y}");
    let mut large = Hand::new(Feel { screen: 2160, ..FEEL });
    large.look(&[pad(1, 0)]);
    let (far, _) = large.second(&tilted((0.7, 0.7), (0., 0.))).0;
    assert!((far - 2 * x).abs() <= 2, "{x} {far}");
}

#[test]
fn the_wheel_turns_at_once_and_then_by_the_tilt() {
    let mut hand = Hand::ready();
    assert_eq!(hand.look(&[tilted((0., 0.), (0., 0.6))]), [MouseEvent::Wheel { notches: 1, sideways: false }]);
    assert_eq!(hand.look(&[tilted((0., 0.), (0., 0.1))]), []);
    assert_eq!(hand.look(&[tilted((0., 0.), (0., -0.9))]), [MouseEvent::Wheel { notches: -1, sideways: false }]);
    let (_, (sideways, up)) = Hand::ready().second(&tilted((0., 0.), (-1., 0.)));
    assert!((-18..=-15).contains(&sideways) && up == 0, "{sideways} {up}");
}

#[test]
fn a_pause_does_not_throw_the_pointer() {
    let mut hand = Hand::ready();
    let push = tilted((1., 0.), (0., 0.));
    hand.look(std::slice::from_ref(&push));
    hand.now += Duration::from_secs(3600);
    let events = hand.look(&[push]);
    assert!(matches!(events[..], [MouseEvent::Move(1..=60, 0)]), "{events:?}");
}
