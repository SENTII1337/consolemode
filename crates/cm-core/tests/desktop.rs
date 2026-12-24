//! The desktop before a session, how it is written down, and what may be done to bring it back.

use cm_core::desktop::{RestoreContext, RestorePlan, SavedDesktop, TURN_OFF, capture};
use cm_core::display::{LayoutEntry, Rate, Screen, format_layout, parse_layout};

fn desk() -> LayoutEntry {
    LayoutEntry {
        name: "A".into(),
        monitor_id: "desk".into(),
        serial: "123".into(),
        bits_per_pixel: 32,
        width: 3840,
        height: 2160,
        frequency: 120,
        orientation: Some(0),
        position: Some((0, 0)),
        ..LayoutEntry::default()
    }
}

/// The TV was connected and off.
fn tv() -> LayoutEntry {
    LayoutEntry { name: "B".into(), monitor_id: "tv".into(), serial: "456".into(), ..LayoutEntry::default() }
}

/// What a session really reads back: the entries through the file.
fn saved(entries: &[LayoutEntry]) -> Vec<LayoutEntry> {
    parse_layout(&format_layout(entries)).unwrap()
}

fn on(name: &str, id: &str) -> Screen {
    Screen {
        name: name.into(),
        monitor_id: id.into(),
        active: true,
        layout: Some(LayoutEntry { name: name.into(), monitor_id: id.into(), ..desk() }),
        ..Screen::default()
    }
}

fn main(name: &str, id: &str) -> Screen {
    Screen { primary: true, ..on(name, id) }
}

fn off(name: &str, id: &str) -> Screen {
    Screen { active: false, layout: None, ..on(name, id) }
}

/// The main screen "desk" with its layout changed.
fn changed(change: impl FnOnce(&mut LayoutEntry)) -> Screen {
    let mut screen = main("A", "desk");
    change(screen.layout.as_mut().unwrap());
    screen
}

fn context() -> RestoreContext {
    RestoreContext {
        original_primary: "A".into(),
        focus_monitor: "B".into(),
        focus_was_inactive: true,
        hide_strategy: TURN_OFF.into(),
        hide_monitors: vec!["A".into()],
    }
}

fn plan(screens: &[Screen]) -> RestorePlan {
    RestorePlan::create(&saved(&[desk(), tv()]), &context(), screens)
}

// ── the way back ───────────────────────────────────────────────────────────────────────────────

#[test]
fn a_desktop_as_it_was_needs_nothing_whatever_number_its_screen_has_now() {
    assert!(plan(&[main("A", "desk"), off("B", "tv")]).complete());
    let renumbered = plan(&[main("D", "desk")]);
    assert!(renumbered.complete());
    assert_eq!(renumbered.primary.as_deref(), Some("D"));
}

#[test]
fn turning_everything_on_is_only_for_when_that_is_the_whole_job() {
    let can = |screens: &[Screen]| plan(screens).can_extend_all;
    assert!(can(&[off("A", "desk"), main("B", "tv")]));
    // a spare screen, or the TV that was off, would come on too
    assert!(!can(&[off("A", "desk"), main("B", "tv"), off("C", "spare")]));
    assert!(!can(&[off("A", "desk"), off("B", "tv"), main("C", "spare")]));
    assert!(!can(&[main("A", "desk"), main("B", "tv")]));
    assert!(!can(&[off("A", "unrelated"), main("B", "tv")]));

    let two = saved(&[desk(), LayoutEntry { name: "C".into(), monitor_id: "second".into(), ..desk() }]);
    let context = RestoreContext { original_primary: "A".into(), ..RestoreContext::default() };
    let can = |screens: &[Screen]| RestorePlan::create(&two, &context, screens).can_extend_all;
    let (first, second, tv) = (off("D", "desk"), off("A", "second"), main("B", "tv"));
    assert!(can(&[first.clone(), second.clone(), tv.clone()]));
    assert!(!can(&[first.clone(), tv.clone()]));
    assert!(!can(&[first, second, tv, on("A", "clone")]));
}

#[test]
fn the_tv_goes_off_only_once_the_desk_is_back_and_main_again() {
    let before = plan(&[off("A", "desk"), main("B", "tv")]);
    assert_eq!(before.enable, ["A"]);
    assert!(!before.can_detach());
    // Windows swapped the numbers on the way
    let swapped = plan(&[main("A", "tv"), on("B", "desk")]);
    assert_eq!((swapped.primary.as_deref(), &swapped.power_on[..]), (Some("B"), &["B".to_string()][..]));
    assert!(swapped.ready() && !swapped.can_detach());
    let back = plan(&[on("A", "tv"), main("B", "desk")]);
    assert_eq!(back.disable, ["A"]);
    assert!(back.can_detach() && !back.complete());
    assert!(plan(&[off("A", "tv"), main("B", "desk")]).complete());
}

#[test]
fn another_screen_under_a_saved_number_is_never_touched() {
    for screens in [&[main("B", "desk")][..], &[main("A", "desk"), on("B", "other")]] {
        let plan = plan(screens);
        assert!(plan.complete() && plan.disable.is_empty(), "{plan:?}");
    }
    let replaced = plan(&[main("A", "other"), on("B", "tv")]);
    assert_eq!(replaced.missing, ["A"]);
    assert!(!replaced.ready() && !replaced.can_detach() && !replaced.complete());
    assert!(replaced.active.is_empty() && replaced.power_on.is_empty());
}

#[test]
fn two_screens_that_look_the_same_stop_everything() {
    assert!(!plan(&[main("A", "desk"), on("B", "tv"), on("C", "desk")]).ready());
    assert!(!plan(&[main("A", "desk"), on("B", "tv"), on("B", "other")]).ready());
    let late = RestorePlan::create(
        &saved(&[desk()]),
        &RestoreContext { focus_was_inactive: true, focus_monitor: "tv".into(), ..RestoreContext::default() },
        &[main("A", "desk"), on("B", "tv"), on("C", "TV")],
    );
    assert_eq!(late.missing, ["tv"]);
    assert!(!late.can_detach());
}

#[test]
fn size_rate_rotation_and_place_are_all_part_of_the_desktop() {
    let check = |screen: Screen| {
        let plan = plan(&[screen]);
        assert_eq!(plan.complete(), plan.wrong_modes.is_empty() && plan.misplaced.is_empty());
        (plan.wrong_modes.is_empty(), plan.misplaced.is_empty())
    };
    assert_eq!(check(changed(|_| {})), (true, true));
    // a driver may round 119.88 down
    assert_eq!(check(changed(|l| l.frequency = 119)), (true, true));
    assert_eq!(check(changed(|l| l.frequency = 60)), (false, true));
    assert_eq!(check(changed(|l| l.width = 1920)), (false, true));
    assert_eq!(check(changed(|l| l.orientation = Some(2))), (false, true));
    assert_eq!(check(changed(|l| l.position = Some((-1920, 0)))), (true, false));
}

#[test]
fn an_exact_rate_is_checked_as_the_driver_measures_it() {
    let film = Rate { numerator: 60000, denominator: 1001 };
    let exact = saved(&[LayoutEntry { frequency: 60, exact_rate: Some(film), ..desk() }]);
    let with = |rate: Option<Rate>| {
        let screen = changed(|l| (l.frequency, l.exact_rate) = (60, rate));
        RestorePlan::create(&exact, &RestoreContext { original_primary: "A".into(), ..RestoreContext::default() }, &[screen])
    };
    assert!(with(Some(film)).complete());
    assert!(with(Some(Rate { numerator: 5994, denominator: 100 })).complete());
    assert!(!with(None).complete());
    let sixty = with(Some(Rate { numerator: 60, denominator: 1 }));
    assert!(sixty.wrong_modes.is_empty());
    assert_eq!(sixty.wrong_rates, [("desk".to_string(), exact[0].mode())]);
}

#[test]
fn screens_without_a_registry_key_are_followed_by_their_connector() {
    let keyless = |name: &str, path: &str| Screen { device_path: path.into(), monitor_id: String::new(), ..on(name, "") };
    let primary = |s: Screen| Screen { primary: true, ..s };
    let tv_off = Screen { active: false, layout: None, ..keyless("B", "tvPath") };
    let before = capture(&[primary(keyless("A", "deskPath")), tv_off], "tvPath", &[], "").unwrap();
    let entries = before.entries().unwrap();
    let context = RestoreContext { original_primary: "A".into(), ..RestoreContext::default() };
    let plan = |screens: &[Screen]| RestorePlan::create(&entries, &context, screens);

    let swapped = plan(&[keyless("A", "tvPath"), primary(keyless("B", "DESKPATH"))]);
    assert_eq!((swapped.primary.as_deref(), &swapped.disable[..]), (Some("B"), &["A".to_string()][..]));
    assert!(swapped.can_detach());
    let replaced = plan(&[primary(keyless("A", "deskPath")), keyless("B", "sparePath")]);
    assert!(replaced.complete() && replaced.disable.is_empty());
    let absent = plan(&[primary(keyless("A", "otherPath")), keyless("B", "tvPath")]);
    assert_eq!(absent.missing, ["A"]);
    assert!(!absent.can_detach() && !absent.complete());
}

#[test]
fn a_tv_that_was_not_there_before_is_switched_off_only_by_its_own_id() {
    let screens = [on("B", "tv"), main("A", "desk")];
    let with = |focus: &str| {
        let context = RestoreContext { focus_was_inactive: true, focus_monitor: focus.into(), ..RestoreContext::default() };
        RestorePlan::create(&saved(&[desk()]), &context, &screens).disable
    };
    assert_eq!(with("tv"), ["B"]);
    assert!(with("B").is_empty(), "a display number says nothing about which screen it is");
}

// ── writing it down ────────────────────────────────────────────────────────────────────────────

#[test]
fn a_contradictory_desktop_is_not_recorded() {
    let record = |screens: &[Screen]| capture(screens, "tv", &[], "");
    assert!(record(&[main("A", "desk"), on("B", "tv")]).is_some());
    assert!(record(&[main("A", "desk"), on("A", "tv")]).is_none(), "one name twice");
    assert!(record(&[main("A", "desk"), main("B", "tv")]).is_none(), "two main screens");
    assert!(record(&[main("A", "desk"), on("B", "tv"), on("C", "TV")]).is_none(), "one identity twice");
    assert!(record(&[on("A", "desk")]).is_none(), "no main screen");
    assert!(record(&[]).is_none());
    assert!(record(&[main("A", "desk"), Screen { layout: None, ..on("B", "tv") }]).is_none(), "on, and yet without a mode");
}

#[test]
fn a_tv_that_takes_over_the_main_number_while_waking_changes_nothing_in_the_record() {
    let before = capture(&[main("A", "desk")], "tv", &["desk".into()], TURN_OFF).unwrap();
    assert_eq!(before.context, RestoreContext { focus_monitor: "tv".into(), ..context() });
    let entries = before.entries().unwrap();
    let plan = |screens: &[Screen]| RestorePlan::create(&entries, &before.context, screens);
    let awake = plan(&[main("A", "tv"), on("B", "desk")]);
    assert_eq!(
        (awake.primary.as_deref(), &awake.power_on[..], &awake.disable[..]),
        (Some("B"), &["B".to_string()][..], &["A".to_string()][..])
    );
    assert!(!awake.can_detach());
    assert!(plan(&[main("B", "desk"), on("A", "tv")]).can_detach());
    assert!(plan(&[main("B", "desk")]).complete());
}

#[test]
fn a_tv_that_was_already_on_stays_on() {
    for was_on in [true, false] {
        let tv = if was_on { on("B", "tv") } else { off("B", "tv") };
        let before = capture(&[main("A", "desk"), tv], "tv", &[], "").unwrap();
        assert_eq!((before.context.focus_monitor.as_str(), before.context.focus_was_inactive), ("B", !was_on));
        let plan = RestorePlan::create(&before.entries().unwrap(), &before.context, &[main("B", "desk"), on("A", "tv")]);
        assert_eq!((plan.can_detach(), plan.complete()), (!was_on, was_on));
    }
}

#[test]
fn a_damaged_or_incomplete_record_is_never_used() {
    let good = SavedDesktop { layout: format_layout(&[desk(), tv()]), count: 2, context: context() };
    assert_eq!(good.entries().map(|e| e.len()), Some(2));
    let with = |change: &dyn Fn(&mut SavedDesktop)| {
        let mut saved = good.clone();
        change(&mut saved);
        saved.entries()
    };
    assert_eq!(with(&|s| s.count = 3), None);
    assert_eq!(with(&|s| s.context.original_primary = String::new()), None);
    assert_eq!(with(&|s| s.context.original_primary = "B".into()), None, "the main screen was on");
    assert_eq!(with(&|s| s.context.hide_monitors.push(" ".into())), None);
    assert_eq!(with(&|s| s.layout.truncate(s.layout.len() / 2)), None);

    let first = "[Monitor0]\nName=A\nWidth=3840\nHeight=2160\n";
    assert!(parse_layout(first).is_some());
    for rest in [
        "[Monitor0]\nName=B\nWidth=0\nHeight=0",
        "[Monitor1]\nName=a\nWidth=0\nHeight=0",
        "[Monitor1]\nWidth=0\nHeight=0",
        "[Monitor1]",
        "[Monitor]",
        "[Monitor1]garbage",
        "WIDTH=0\nHeight=0",
        "Name=B",
        "DisplayFrequency=oops",
        "PositionX=1024",
        "PositionX=0\nPositionY=bad",
        "BitsPerPixel=-1",
        "DisplayOrientation=9",
        "RateNumerator=60000",
        "DisplayFrequency=60\nRateNumerator=60000\nRateDenominator=0",
        "DisplayFrequency=60\nRateNumerator=60000\nRateDenominator=500",
        "just text",
    ] {
        assert_eq!(parse_layout(&format!("{first}{rest}")), None, "{rest}");
    }
    assert_eq!(parse_layout("[Monitor0]\nName=A\nWidth=0\nHeight=0"), None, "no screen was on");
}

#[test]
fn records_of_older_versions_still_work() {
    let old = parse_layout("[Monitor0]\r\nName=A\r\nWidth=3840\r\nHeight=2160").unwrap();
    let turned = changed(|l| l.orientation = Some(2));
    let moved = changed(|l| l.position = Some((500, 500)));
    for screen in [turned, moved] {
        assert!(RestorePlan::create(&old, &RestoreContext::default(), &[screen]).complete());
    }

    // The shape of a real 1.5 backup: a portrait side monitor and a TV that was off.
    let original = r"[Monitor0]
Name=\\.\DISPLAY1
MonitorID=MONITOR\TCL1003\{4d36e96e-e325-11ce-bfc1-08002be10318}\0003
SerialNumber=
BitsPerPixel=32
Width=1920
Height=1080
DisplayFlags=0
DisplayFrequency=240
DisplayOrientation=0
PositionX=0
PositionY=0
[Monitor1]
Name=\\.\DISPLAY2
MonitorID=MONITOR\HWP3318\{4d36e96e-e325-11ce-bfc1-08002be10318}\0005
SerialNumber=SN00000001
BitsPerPixel=32
Width=1080
Height=1920
DisplayFlags=0
DisplayFrequency=60
DisplayOrientation=1
PositionX=1920
PositionY=-301
[Monitor2]
Name=\\.\DISPLAY3
MonitorID=MONITOR\GSM0001\{4d36e96e-e325-11ce-bfc1-08002be10318}\0002
SerialNumber=
BitsPerPixel=0
Width=0
Height=0
DisplayFlags=0
DisplayFrequency=0
DisplayOrientation=0
PositionX=0
PositionY=0
"
    .replace('\n', "\r\n");
    assert_eq!(format_layout(&parse_layout(&original).unwrap()), original);
}
