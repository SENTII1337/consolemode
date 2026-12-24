//! Sound outputs: what the pickers show, what a session waits for, and what it gives back.

use std::cell::RefCell;
use std::time::Duration;

use cm_core::audio::{AudioPort, AudioWatch, Endpoint, Inventory, Roles, WatchStep, apply_roles, friendly_id, saved_name};

fn endpoint(id: &str, name: &str, adapter: &str) -> Endpoint {
    Endpoint { id: id.into(), name: name.into(), adapter: adapter.into(), active: true }
}

fn off(endpoint: Endpoint) -> Endpoint {
    Endpoint { active: false, ..endpoint }
}

fn desk() -> Endpoint {
    endpoint("desk", "Desk", "USB")
}

fn tv() -> Endpoint {
    endpoint("hdmi", "TV QLED", "GPU")
}

fn receiver() -> Endpoint {
    endpoint("bar", "Receiver", "ARC")
}

fn friendly(e: &Endpoint) -> String {
    friendly_id(&e.adapter, &e.name)
}

/// The PC with the desk's output as the default.
fn with(endpoints: &[Endpoint]) -> Inventory {
    Inventory::new(Roles::all("desk"), endpoints.to_vec())
}

fn roles(console: Option<&str>, multimedia: Option<&str>, communications: Option<&str>) -> Roles {
    let own = |id: Option<&str>| id.map(String::from);
    Roles { console: own(console), multimedia: own(multimedia), communications: own(communications) }
}

fn s(seconds: u64) -> Duration {
    Duration::from_secs(seconds)
}

fn automatic(before: &[Endpoint]) -> AudioWatch {
    AudioWatch::new(Some(&with(before)), true, "", "", "TV QLED", s(0)).unwrap()
}

/// The endpoint a step wants to switch to.
fn switch(step: WatchStep) -> Option<String> {
    match step {
        WatchStep::Switch(output) => Some(output.endpoint),
        WatchStep::Waiting => None,
        WatchStep::Found(output) => panic!("already the default: {output:?}"),
    }
}

// ── waiting for the session's output ───────────────────────────────────────────────────────────

#[test]
fn without_a_wish_or_a_first_look_nothing_is_waited_for() {
    assert!(AudioWatch::new(Some(&with(&[desk()])), false, " ", "", "", s(0)).is_none());
    assert!(AudioWatch::new(None, false, &friendly(&tv()), "", "", s(0)).is_none());
    assert!(AudioWatch::new(None, true, "", "", "", s(0)).is_none());
}

#[test]
fn an_output_that_wakes_up_with_the_tv_is_chosen_at_once() {
    let mut watch = automatic(&[desk(), off(tv())]);
    assert_eq!(switch(watch.step(s(0), Some(&with(&[desk(), tv()])))).as_deref(), Some("hdmi"));
    watch.done(s(0), true);
    assert!(watch.complete());
    assert_eq!(watch.step(s(99), Some(&with(&[desk(), tv(), receiver()]))), WatchStep::Waiting);
}

#[test]
fn a_chosen_output_is_found_again_under_a_new_endpoint() {
    let mut watch = AudioWatch::new(Some(&with(&[desk(), tv()])), false, &friendly(&tv()).to_uppercase(), "", "", s(0)).unwrap();
    let after_an_update = Endpoint { id: "new-hdmi".into(), ..tv() };
    assert_eq!(switch(watch.step(s(0), Some(&with(&[desk(), after_an_update])))).as_deref(), Some("new-hdmi"));
}

#[test]
fn a_chosen_output_is_waited_for_and_no_other_is_taken() {
    let mut watch = AudioWatch::new(Some(&with(&[desk()])), false, &friendly(&tv()), "", "", s(0)).unwrap();
    assert_eq!(switch(watch.step(s(0), Some(&with(&[desk(), off(tv()), receiver()])))), None);
    assert!(!watch.due(s(2)));
    assert_eq!(switch(watch.step(s(3), Some(&with(&[tv()])))).as_deref(), Some("hdmi"));
}

#[test]
fn a_controllers_speaker_is_only_used_when_it_was_chosen() {
    for adapter in ["Wireless Controller", "DualSense Wireless Controller", "DUALSHOCK 4", "Xbox Controller", "Xbox One Controller"] {
        let pad = endpoint("pad", "Speakers", adapter);
        let mut watch = automatic(&[desk()]);
        assert_eq!(switch(watch.step(s(0), Some(&with(&[desk(), pad.clone()])))), None, "{adapter}");
        assert_eq!(switch(watch.step(s(3), Some(&with(&[desk(), pad.clone(), tv()])))).as_deref(), Some("hdmi"));
        let mut chosen = AudioWatch::new(Some(&with(&[desk()])), false, &friendly(&pad), "", "", s(0)).unwrap();
        assert_eq!(switch(chosen.step(s(0), Some(&with(&[desk(), pad])))).as_deref(), Some("pad"));
    }
}

#[test]
fn the_tvs_own_output_is_taken_after_ten_seconds_if_nothing_newer_comes() {
    let mut watch = automatic(&[desk(), tv()]);
    assert_eq!(switch(watch.step(s(7), Some(&with(&[desk(), tv()])))), None);
    assert_eq!(switch(watch.step(s(10), Some(&with(&[desk(), tv()])))).as_deref(), Some("hdmi"));

    let mut late = automatic(&[desk(), tv()]);
    assert_eq!(switch(late.step(s(9), Some(&with(&[desk(), tv()])))), None);
    assert_eq!(switch(late.step(s(12), Some(&with(&[tv(), desk(), receiver()])))).as_deref(), Some("bar"));

    let mut unrelated = automatic(&[desk(), receiver()]);
    assert_eq!(switch(unrelated.step(s(60), Some(&with(&[desk(), receiver()])))), None);
}

#[test]
fn of_several_new_outputs_the_last_one_used_wins_and_then_the_tvs() {
    for (hint, expected) in [("Receiver", "bar"), ("", "hdmi")] {
        let mut watch = AudioWatch::new(Some(&with(&[desk()])), true, "", hint, "TV QLED", s(0)).unwrap();
        assert_eq!(switch(watch.step(s(0), Some(&with(&[desk(), tv(), receiver()])))).as_deref(), Some(expected));
    }
}

#[test]
fn an_output_that_is_already_the_default_is_left_alone() {
    let mut watch = automatic(&[desk()]);
    let now = Inventory::new(Roles::all("hdmi"), vec![desk(), tv()]);
    assert!(matches!(watch.step(s(0), Some(&now)), WatchStep::Found(output) if output.endpoint == "hdmi"));
    assert!(watch.complete());
}

#[test]
fn a_switch_that_fails_is_tried_again_and_then_less_often() {
    let mut watch = automatic(&[desk()]);
    assert_eq!(watch.step(s(0), None), WatchStep::Waiting, "Windows didn't answer");
    for now in [3, 6, 9] {
        assert!(switch(watch.step(s(now), Some(&with(&[desk(), tv()])))).is_some());
        watch.done(s(now), false);
    }
    watch.device_changed(s(10));
    assert!(!watch.due(s(38)), "announcements don't speed it up any more");
    assert!(switch(watch.step(s(39), Some(&with(&[desk(), tv()])))).is_some());
}

#[test]
fn an_announcement_is_looked_into_at_once() {
    let mut watch = automatic(&[desk()]);
    assert_eq!(watch.step(s(0), Some(&with(&[desk()]))), WatchStep::Waiting);
    assert_eq!(watch.due_in(s(1)), s(2));
    watch.device_changed(s(1));
    assert!(watch.due(s(1)));
}

#[test]
fn an_output_that_never_comes_costs_little() {
    let mut watch = automatic(&[desk()]);
    let looks = |watch: &mut AudioWatch, from: u64, to: u64| {
        (from..to)
            .filter(|now| {
                let due = watch.due(s(*now));
                watch.step(s(*now), Some(&with(&[desk()])));
                due
            })
            .count()
    };
    assert!(looks(&mut watch, 0, 60) <= 11);
    assert!(looks(&mut watch, 60, 120) <= 8);
}

// ── what is given back ─────────────────────────────────────────────────────────────────────────

#[test]
fn an_output_the_user_chose_during_the_session_stays() {
    let before = roles(Some("speakers"), Some("speakers"), Some("headset"));
    let now = Inventory::new(
        roles(Some("TV"), Some("usb"), Some("tv")),
        vec![endpoint("tv", "HDMI", "Samsung"), endpoint("usb", "Headphones", "USB")],
    );
    let session = Roles::all("tv");
    assert_eq!(before.restore_targets(Some(&session), Some(&now), None), roles(Some("speakers"), None, Some("headset")));
    assert_eq!(before.restore_targets(None, Some(&now), None), before, "a record from before this was kept");
    assert_eq!(before.restore_targets(Some(&session), None, None), before);
}

#[test]
fn an_output_windows_fell_back_to_is_no_choice() {
    let before = roles(Some("speakers"), None, Some("headset"));
    let now = Inventory::new(
        roles(Some("usb"), Some("tv"), None),
        vec![off(endpoint("tv", "HDMI", "Samsung")), endpoint("usb", "Headphones", "USB")],
    );
    assert_eq!(before.restore_targets(Some(&Roles::all("tv")), Some(&now), None), before);
}

#[test]
fn a_switch_that_a_crash_cut_short_is_not_taken_for_a_choice() {
    let now = Inventory::new(
        roles(Some("OTHER"), Some("desk"), Some("manual")),
        vec![desk(), endpoint("other", "Headset", "USB"), endpoint("manual", "External", "USB")],
    );
    let back = Roles::all("pc").restore_targets(Some(&Roles::all("desk")), Some(&now), Some(&Roles::all("other")));
    assert_eq!(back, roles(Some("pc"), Some("pc"), None));
}

#[test]
fn two_outputs_with_one_name_are_still_two() {
    let twins = [endpoint("desk", "Speakers", "USB"), endpoint("other", "Speakers", "USB")];
    let now = Inventory::new(roles(Some("other"), Some("desk"), Some("desk")), twins.to_vec());
    assert_eq!(now.outputs.len(), 1);
    assert_eq!(Roles::all("tv").restore_targets(Some(&Roles::all("desk")), Some(&now), None), roles(None, Some("tv"), Some("tv")));
}

/// Outputs that remember what they were told, and refuse some of it.
struct Port {
    roles: RefCell<[String; 3]>,
    refuses: Option<usize>,
    ignores: bool,
    written: RefCell<Vec<usize>>,
}

impl Port {
    fn new(id: &str) -> Self {
        Self { roles: RefCell::new([id.into(), id.into(), id.into()]), refuses: None, ignores: false, written: RefCell::default() }
    }
}

impl AudioPort for Port {
    fn inventory(&self) -> Option<Inventory> {
        None
    }
    fn roles(&self) -> Option<Roles> {
        let [a, b, c] = &*self.roles.borrow();
        Some(roles(Some(a), Some(b), Some(c)))
    }
    fn set_role(&self, role: usize, endpoint: &str) -> Result<(), String> {
        self.written.borrow_mut().push(role);
        if self.refuses == Some(role) {
            return Err("unplugged".into());
        }
        if !self.ignores {
            self.roles.borrow_mut()[role] = endpoint.into();
        }
        Ok(())
    }
    fn enable(&self, _: &str) -> Result<(), String> {
        Ok(())
    }
}

#[test]
fn only_what_differs_is_written() {
    let port = Port::new("desk");
    apply_roles(&port, &Roles::all("DESK")).unwrap();
    assert!(port.written.borrow().is_empty());
    apply_roles(&port, &roles(None, Some("music"), None)).unwrap();
    assert_eq!(*port.written.borrow(), [1]);
    assert_eq!(*port.roles.borrow(), ["desk", "music", "desk"]);
}

#[test]
fn one_output_that_is_gone_does_not_stop_the_others() {
    let mut port = Port::new("tv");
    port.refuses = Some(0);
    let wanted = roles(Some("desk"), Some("desk"), Some("headset"));
    assert!(apply_roles(&port, &wanted).is_err());
    assert_eq!(*port.roles.borrow(), ["tv", "desk", "headset"]);
    port.refuses = None;
    port.written.borrow_mut().clear();
    apply_roles(&port, &wanted).unwrap();
    assert_eq!(*port.written.borrow(), [0]);
}

#[test]
fn an_answer_without_an_effect_is_no_success() {
    let mut port = Port::new("tv");
    port.ignores = true;
    assert!(apply_roles(&port, &Roles::all("desk")).is_err());
}

// ── the pickers ────────────────────────────────────────────────────────────────────────────────

#[test]
fn one_name_shows_the_default_or_else_a_connected_one() {
    let same = |id: &str| endpoint(id, "Speakers", "USB");
    for reverse in [false, true] {
        for (default, expected) in [("desk", "desk"), ("elsewhere", "desk")] {
            let mut all = vec![same("desk"), off(same("missing"))];
            if reverse {
                all.reverse();
            }
            let now = Inventory::new(Roles::all(default), all);
            assert_eq!(now.outputs.len(), 1);
            assert_eq!((now.outputs[0].endpoint.as_str(), now.outputs[0].active), (expected, true));
            assert_eq!(now.outputs[0].is_default, default == "desk");
        }
    }
}

#[test]
fn connected_outputs_come_first() {
    let now = Inventory::new(
        Roles::all("tv"),
        vec![endpoint("desk", "Speakers", "USB"), endpoint("tv", "HDMI", "GPU"), off(endpoint("missing", "A", "USB"))],
    );
    assert_eq!(now.outputs.iter().map(|o| o.name.as_str()).collect::<Vec<_>>(), ["HDMI (GPU)", "Speakers (USB)", "A (USB)"]);
    assert_eq!(now.default_output().map(|o| o.endpoint.as_str()), Some("tv"));
}

#[test]
fn ids_are_the_ones_1_5_saved_and_names_are_readable_without_the_output() {
    assert_eq!(friendly_id("Realtek(R) Audio", "Speakers"), r"Realtek(R) Audio\Device\Speakers\Render");
    let id = friendly(&tv());
    assert_eq!(saved_name(&[], &id, "TV QLED (GPU) [Disabled]"), "TV QLED (GPU)");
    assert_eq!(saved_name(&with(&[tv()]).outputs, &id.to_lowercase(), "old"), "TV QLED (GPU)");
    assert_eq!(saved_name(&[], "unknown", "Original"), "Original");
    assert_eq!(saved_name(&[], "unknown", ""), "unknown");
    assert_eq!(saved_name(&[], "", "previous"), "");
}
