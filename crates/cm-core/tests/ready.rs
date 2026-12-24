//! Turning the console screen on and making it the main one, on screens that answer late, change their
//! numbers on the way, or never answer.

use std::cell::{Cell, RefCell};
use std::time::Duration;

use cm_core::display::{LayoutEntry, Mode, Rect, Screen, same};
use cm_core::game_screen::{
    Displays, Hdr, ModeChange, ReadyScreen, apply_mode, curtain_bounds, ensure_active, hidden_screens, unique, verified_bounds, wait_ready,
};
use cm_core::waiting::{Cancelled, Time};

/// Time that passes only while somebody waits.
#[derive(Default)]
struct Clock {
    now: Cell<Duration>,
    called_off_at: Option<Duration>,
}

impl Clock {
    fn ms(&self) -> u64 {
        self.now.get().as_millis() as u64
    }
}

impl Time for Clock {
    fn now(&self) -> Duration {
        self.now.get()
    }
    fn wait(&self, at_most: Duration) -> Result<(), Cancelled> {
        assert!(!at_most.is_zero(), "a wait of nothing would never end");
        self.now.set(self.now.get() + at_most);
        if self.called_off_at.is_some_and(|at| self.now.get() >= at) { Err(Cancelled) } else { Ok(()) }
    }
}

type Desktop<'a> = Box<dyn Fn(u64, &[String]) -> Vec<Screen> + 'a>;

/// Screens that follow a script: what they show depends on the time and on what was asked so far.
struct Script<'a> {
    clock: &'a Clock,
    show: Desktop<'a>,
    asked: RefCell<Vec<String>>,
    answer: i32,
}

impl<'a> Script<'a> {
    fn new(clock: &'a Clock, show: impl Fn(u64, &[String]) -> Vec<Screen> + 'a) -> Self {
        Self { clock, show: Box::new(show), asked: RefCell::default(), answer: 0 }
    }
    fn ask(&self, what: String) -> i32 {
        self.asked.borrow_mut().push(what);
        self.answer
    }
    fn asked(&self) -> Vec<String> {
        self.asked.borrow().clone()
    }
}

impl Displays for Script<'_> {
    fn screens(&self) -> Vec<Screen> {
        (self.show)(self.clock.ms(), &self.asked.borrow())
    }
    fn bounds(&self, name: &str) -> Option<Rect> {
        let screens = self.screens();
        let layout = screens.iter().find(|s| same(&s.name, name))?.layout.as_ref()?;
        let (x, y) = layout.position?;
        Some(Rect { x, y, width: layout.width, height: layout.height })
    }
    fn enable(&self, names: &[String]) -> i32 {
        self.ask(format!("enable {}", names.join(",")))
    }
    fn disable(&self, _: &[String]) -> i32 {
        panic!("nothing is switched off here")
    }
    fn detach(&self, _: &str) -> i32 {
        panic!("nothing is switched off here")
    }
    fn extend_all(&self) -> i32 {
        self.ask("extend".into())
    }
    fn set_primary(&self, name: &str) -> i32 {
        self.ask(format!("main {name}"))
    }
    fn set_positions(&self, _: &[(String, (i32, i32))]) -> i32 {
        panic!("nothing is moved here")
    }
    fn change_mode(&self, name: &str, mode: &Mode, change: ModeChange, _: Option<&str>) -> i32 {
        self.ask(format!("{change:?} {name} {}", mode.key()))
    }
    fn load_layout(&self, _: &[(String, LayoutEntry)]) -> i32 {
        panic!("nothing is moved here")
    }
    fn set_power(&self, _: &str, _: bool) -> bool {
        false
    }
    fn hdr(&self, _: &str, _: &str) -> Hdr {
        Hdr::Unknown
    }
    fn set_hdr(&self, _: &str, _: &str, _: bool) -> i32 {
        1
    }
}

const UHD: Mode = Mode { width: 3840, height: 2160, frequency: 120, exact_rate: None };

fn on(name: &str, id: &str) -> Screen {
    Screen {
        name: name.into(),
        monitor_id: id.into(),
        device_path: format!("path-{id}"),
        active: true,
        layout: Some(LayoutEntry {
            name: name.into(),
            width: UHD.width,
            height: UHD.height,
            frequency: UHD.frequency,
            position: Some((0, 0)),
            ..LayoutEntry::default()
        }),
        ..Screen::default()
    }
}

fn main(name: &str, id: &str) -> Screen {
    Screen { primary: true, ..on(name, id) }
}

fn off(name: &str, id: &str) -> Screen {
    Screen { active: false, layout: None, ..on(name, id) }
}

/// On, says Windows, and yet without a mode.
fn half_on(name: &str, id: &str) -> Screen {
    Screen { layout: None, ..on(name, id) }
}

// ── turning it on ──────────────────────────────────────────────────────────────────────────────

#[test]
fn a_tv_that_wakes_late_under_another_number_is_turned_on_at_once_when_it_shows() {
    let clock = Clock::default();
    let d = Script::new(&clock, |ms, asked| match ms {
        ..4800 => vec![main("A", "desk")],
        _ if asked.is_empty() => vec![main("B", "desk"), off("A", "tv")],
        _ => vec![main("B", "desk"), on("A", "tv")],
    });
    assert_eq!(ensure_active(&d, "tv", &clock), Ok(true));
    assert_eq!(d.asked(), ["enable A"]);
    assert!((4800..5100).contains(&clock.ms()), "{} ms", clock.ms());
}

#[test]
fn extending_the_desktop_is_the_last_resort_and_never_wakes_a_spare_screen() {
    for (spare_is_off, extended) in [(true, false), (false, true)] {
        let clock = Clock::default();
        let spare = if spare_is_off { off("C", "spare") } else { on("C", "spare") };
        let d = Script::new(&clock, |_, _| vec![main("A", "desk"), off("B", "tv"), spare.clone()]);
        assert_eq!(ensure_active(&d, "tv", &clock), Ok(false));
        assert_eq!(d.asked().contains(&"extend".to_string()), extended);
        assert!(d.asked().iter().all(|a| a == "enable B" || a == "extend"), "{:?}", d.asked());
        assert!((2..=5).contains(&d.asked().len()), "{:?}", d.asked());
        assert!((11_000..13_000).contains(&clock.ms()), "{} ms", clock.ms());
    }
}

#[test]
fn nothing_is_turned_on_while_it_is_not_clear_which_screen_is_meant() {
    let clock = Clock::default();
    let d = Script::new(&clock, |ms, _| if ms < 2000 { vec![] } else { vec![off("A", "tv"), off("B", "tv")] });
    assert_eq!(ensure_active(&d, "tv", &clock), Ok(false));
    assert!(d.asked().is_empty());
}

#[test]
fn going_back_is_noticed_while_the_screen_is_waited_for() {
    let clock = Clock { called_off_at: Some(Duration::from_millis(700)), ..Clock::default() };
    let d = Script::new(&clock, |_, _| vec![main("A", "desk"), off("B", "tv")]);
    assert_eq!(ensure_active(&d, "tv", &clock), Err(Cancelled));
    assert!(clock.ms() < 1000);
}

// ── the main screen ────────────────────────────────────────────────────────────────────────────

fn wait(d: &Script, clock: &Clock, make_primary: bool, leaving: &[&str]) -> Option<ReadyScreen> {
    let leaving: Vec<String> = leaving.iter().map(|s| s.to_string()).collect();
    wait_ready(d, "tv", make_primary, &leaving, clock).unwrap()
}

#[test]
fn a_tv_that_is_ready_needs_no_request_and_no_wait() {
    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| vec![main("A", "tv")]);
    let ready = wait(&d, &clock, true, &[]).unwrap();
    assert_eq!((ready.screen.name.as_str(), ready.bounds), ("A", Rect { x: 0, y: 0, width: 3840, height: 2160 }));
    assert!(d.asked().is_empty() && clock.ms() == 0);
}

#[test]
fn a_screen_just_switched_off_may_linger_for_half_a_second_and_no_longer() {
    for (gone_at, waited) in [(0, 0..=0), (200, 200..=400), (5000, 500..=750)] {
        let clock = Clock::default();
        let d = Script::new(&clock, |ms, _| {
            let desk = if ms < gone_at { on("A", "desk") } else { off("A", "desk") };
            vec![main("B", "tv"), desk, on("C", "other")]
        });
        assert!(wait(&d, &clock, false, &["DESK"]).is_some());
        assert!(waited.contains(&clock.ms()), "gone at {gone_at}: {} ms", clock.ms());
    }
}

#[test]
fn the_second_request_follows_the_tv_to_its_new_number() {
    let clock = Clock::default();
    let d = Script::new(&clock, |ms, asked| match (ms, asked.len()) {
        (..500, _) => vec![on("A", "tv"), main("B", "desk")],
        (_, ..2) => vec![on("B", "tv"), main("A", "desk")],
        _ => vec![main("B", "tv"), on("A", "desk")],
    });
    assert_eq!(wait(&d, &clock, true, &[]).unwrap().screen.name, "B");
    assert_eq!(d.asked(), ["main A", "main B"]);
    assert!((2000..2600).contains(&clock.ms()), "{} ms", clock.ms());
}

#[test]
fn a_mere_check_asks_for_nothing() {
    let clock = Clock::default();
    let d = Script::new(&clock, |ms, _| if ms < 1000 { vec![on("A", "tv")] } else { vec![main("A", "tv")] });
    assert!(wait(&d, &clock, false, &[]).is_some());
    assert!(d.asked().is_empty());
}

#[test]
fn an_unclear_missing_or_half_awake_tv_never_becomes_the_main_screen() {
    let scenes: [Vec<Screen>; 7] = [
        vec![],
        vec![on("A", "desk")],
        vec![off("A", "tv")],
        vec![on("A", "tv"), on("B", "TV")],
        vec![on("A", "tv"), on("A", "desk")],
        vec![main("A", "tv"), main("B", "desk")],
        vec![half_on("A", "tv")],
    ];
    for scene in scenes {
        let clock = Clock::default();
        let d = Script::new(&clock, |_, _| scene.clone());
        assert!(wait(&d, &clock, true, &[]).is_none(), "{scene:?}");
        assert!(d.asked().is_empty(), "{scene:?}");
        assert_eq!(clock.ms(), 5000);
    }
}

#[test]
fn a_driver_that_agrees_and_does_nothing_is_given_up_on() {
    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| vec![on("A", "tv"), main("B", "desk")]);
    assert!(wait(&d, &clock, true, &[]).is_none());
    assert_eq!(d.asked().len(), 3);
    assert!(clock.ms() <= 6000);
}

#[test]
fn a_place_on_the_desktop_counts_only_when_both_answers_agree() {
    let tv = main("A", "tv");
    let whole = Rect { x: 0, y: 0, width: 3840, height: 2160 };
    assert_eq!(verified_bounds(&tv, |_| Some(whole)), Some(whole));
    for other in [Rect { width: 1920, height: 1080, ..whole }, Rect { x: 1, ..whole }, Rect { y: -1, ..whole }, Rect { height: 0, ..whole }]
    {
        assert_eq!(verified_bounds(&tv, |_| Some(other)), None);
    }
    assert_eq!(verified_bounds(&tv, |_| None), None);
    for gone in [off("A", "tv"), half_on("A", "tv")] {
        assert_eq!(verified_bounds(&gone, |_| panic!("not worth asking")), None);
    }
}

#[test]
fn a_mirrored_or_doubled_screen_stands_for_none() {
    let name = |screens: &[Screen], id: &str| unique(screens, id).map(|s| s.name.clone());
    assert_eq!(name(&[on("A", "tv"), on("B", "desk")], "TV").as_deref(), Some("A"));
    assert_eq!(name(&[on("A", "tv"), on("A", "desk")], "tv"), None);
    assert_eq!(name(&[on("A", "tv"), on("B", "tv")], "tv"), None);
    assert_eq!(name(&[on("A", "tv")], ""), None);
    assert_eq!(name(&[on("", "tv")], "tv"), None);
}

// ── its mode ───────────────────────────────────────────────────────────────────────────────────

fn at(name: &str, id: &str, frequency: u32) -> Screen {
    let mut screen = on(name, id);
    screen.layout.as_mut().unwrap().frequency = frequency;
    screen
}

#[test]
fn a_mode_is_tested_then_set_then_seen() {
    let clock = Clock::default();
    let d = Script::new(&clock, |ms, asked| match asked.len() {
        ..2 => vec![at("A", "tv", 60)],
        _ if ms < 300 => vec![], // the picture goes while the driver negotiates
        _ => vec![at("B", "tv", 119)],
    });
    let done = apply_mode(&d, "tv", &UHD, false, None, &clock).unwrap();
    assert_eq!(done.map(|s| s.name).as_deref(), Some("B"));
    assert_eq!(d.asked(), ["Test A 3840x2160@120", "Temporary A 3840x2160@120"]);
}

#[test]
fn a_mode_there_already_is_not_set_again() {
    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| vec![at("A", "tv", 120)]);
    assert!(apply_mode(&d, "tv", &UHD, true, None, &clock).unwrap().is_some());
    assert!(d.asked().is_empty() && clock.ms() == 0);
}

#[test]
fn a_mode_the_driver_refuses_changes_nothing() {
    let clock = Clock::default();
    let d = Script { answer: -2, ..Script::new(&clock, |_, _| vec![at("A", "tv", 60)]) };
    assert!(apply_mode(&d, "tv", &UHD, false, None, &clock).unwrap().is_none());
    assert_eq!(d.asked(), ["Test A 3840x2160@120"]);
}

#[test]
fn a_mode_never_goes_to_the_screen_that_took_the_place_of_the_other() {
    // the same id at another connector: not the device the change was meant for
    let clock = Clock::default();
    let d = Script::new(&clock, |_, asked| {
        let path = if asked.is_empty() { "first" } else { "second" };
        vec![Screen { device_path: path.into(), ..at("A", "tv", 60) }]
    });
    assert!(apply_mode(&d, "tv", &UHD, false, None, &clock).unwrap().is_none());
    assert_eq!(d.asked(), ["Test A 3840x2160@120"], "only the harmless question");

    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| vec![at("A", "tv", 60)]);
    assert!(apply_mode(&d, "tv", &UHD, false, Some("elsewhere"), &clock).unwrap().is_none());
    assert!(d.asked().is_empty());
}

#[test]
fn a_mode_that_never_shows_is_asked_for_three_times_at_most() {
    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| vec![at("A", "tv", 60)]);
    assert!(apply_mode(&d, "tv", &UHD, true, None, &clock).unwrap().is_none());
    assert_eq!(d.asked().iter().filter(|a| a.starts_with("Persistent")).count(), 3);
    assert!((2000..4000).contains(&clock.ms()), "{} ms", clock.ms());
}

// ── the other screens ──────────────────────────────────────────────────────────────────────────

fn beside(name: &str, id: &str, x: i32) -> Screen {
    let mut screen = on(name, id);
    screen.layout.as_mut().unwrap().position = Some((x, 0));
    screen
}

#[test]
fn only_screens_that_are_surely_meant_are_covered() {
    let screens = vec![main("A", "tv"), beside("B", "desk", 3840), off("C", "off"), beside("D", "other", -3840)];
    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| screens.clone());
    let ready = wait(&d, &clock, false, &[]).unwrap();
    let hide = |ids: &[&str]| ids.iter().map(|s| s.to_string()).collect::<Vec<_>>();
    let hidden = |ids: &[&str]| hidden_screens(&hide(ids), &ready).iter().map(|s| s.name.clone()).collect::<Vec<_>>();
    assert_eq!(hidden(&["desk", "DESK", "off", "tv", "gone"]), ["B"]);
    // a bare display number may mean another screen by now
    assert!(hidden(&["B"]).is_empty());
    let places = |ids: &[&str]| curtain_bounds(&d, &hide(ids), &ready).map(|b| b.iter().map(|r| r.x).collect::<Vec<_>>());
    assert_eq!(places(&["desk", "other"]), Some(vec![3840, -3840]));
    assert_eq!(places(&[]), Some(vec![]));
}

#[test]
fn a_curtain_never_covers_the_console_screen() {
    let clock = Clock::default();
    let d = Script::new(&clock, |_, _| vec![main("A", "tv"), beside("B", "desk", 3839)]);
    let ready = wait(&d, &clock, false, &[]).unwrap();
    assert_eq!(curtain_bounds(&d, &["desk".to_string()], &ready), None);
}
