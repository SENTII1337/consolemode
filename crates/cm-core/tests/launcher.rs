//! When a launcher counts as open, closed or lost, and how the program it started is found.

use std::cell::RefCell;
use std::rc::Rc;
use std::time::Duration;

use cm_core::launcher::{Change, ExitRule, Look, Presence, ProcessSource, ProgramWatch, STEADY, Store, WatchedProcess};

fn ms(time: u64) -> Duration {
    Duration::from_millis(time)
}

fn window() -> Look {
    Look { running: true, window: Some(1), put_away: false }
}

/// Steam goes on running without Big Picture.
fn hidden() -> Look {
    Look { running: true, window: None, put_away: false }
}

fn up(rule: ExitRule) -> Presence {
    let mut presence = Presence::new(rule, ms(0));
    assert_eq!(presence.note(window(), ms(1000)), Change::Appeared);
    presence
}

#[test]
fn big_picture_is_closed_after_two_looks_without_it() {
    let mut presence = up(ExitRule::Window);
    assert_eq!(presence.poll_after(), STEADY);
    assert_eq!(presence.note(hidden(), ms(9000)), Change::None);
    assert_eq!(presence.poll_after(), ms(1000), "now it is worth looking again soon");
    assert_eq!(presence.note(hidden(), ms(10_000)), Change::Ended);
}

#[test]
fn notices_that_come_together_are_one_look() {
    // Steam makes its window anew: it is gone for a moment, and Windows announces that several times.
    let mut presence = up(ExitRule::Window);
    for now in [9000, 9010, 9200, 9600] {
        assert_eq!(presence.note(hidden(), ms(now)), Change::None, "at {now}");
    }
    assert_eq!(presence.note(window(), ms(9700)), Change::None);
    assert_eq!(presence.note(hidden(), ms(9900)), Change::None, "it starts from the beginning");
    assert_eq!(presence.note(hidden(), ms(10_900)), Change::Ended);
}

#[test]
fn a_program_may_restart_within_a_few_seconds() {
    let mut presence = up(ExitRule::Process);
    let gone = Look::default();
    assert_eq!(presence.note(gone, ms(5000)), Change::None);
    assert!(presence.is_missing());
    assert_eq!(presence.note(gone, ms(12_000)), Change::None);
    assert_eq!(presence.note(window(), ms(12_500)), Change::None);
    assert!(!presence.is_missing());
    assert_eq!(presence.note(gone, ms(20_000)), Change::None);
    assert_eq!(presence.note(gone, ms(28_000)), Change::Ended);
}

#[test]
fn a_launcher_that_never_shows_up_is_overdue_or_lost() {
    let mut steam = Presence::new(ExitRule::Window, ms(0));
    for now in (0..90_000).step_by(1500) {
        assert_eq!(steam.note(Look::default(), ms(now)), Change::None, "at {now}: updates take long");
    }
    assert_eq!(steam.note(Look::default(), ms(90_000)), Change::Lost);

    let mut slow = Presence::new(ExitRule::Window, ms(0));
    assert_eq!(slow.note(hidden(), ms(90_000)), Change::Overdue);
    assert_eq!(slow.note(hidden(), ms(95_000)), Change::None, "said once");
    assert_eq!(slow.note(window(), ms(200_000)), Change::Appeared);
}

#[test]
fn a_launcher_that_windows_says_nothing_about_stays_open() {
    let mut presence = up(ExitRule::Unknown);
    for now in (2000..600_000).step_by(8000) {
        assert_eq!(presence.note(Look::default(), ms(now)), Change::None);
    }
    assert_eq!(presence.poll_after(), STEADY);
}

#[test]
fn a_store_is_known_by_its_folder_as_well_as_its_name() {
    let folder = std::path::Path::new(r"C:\Program Files\Rockstar Games\Launcher");
    assert!(Store::Rockstar.owns_image(folder, r"c:\program files\rockstar games\launcher\LAUNCHER.EXE"));
    assert!(!Store::Rockstar.owns_image(folder, r"C:\Games\Something\Launcher.exe"));
    assert!(!Store::Rockstar.owns_image(folder, r"C:\Program Files\Rockstar Games\Launcher2\Launcher.exe"));
    assert!(!Store::Rockstar.owns_image(folder, r"C:\Program Files\Rockstar Games\Launcher\Redistributables\setup.exe"));
}

// ── a pretend list of processes ────────────────────────────────────────────────────────────────

#[derive(Clone)]
struct Fake {
    id: u32,
    parent: u32,
    created: u64,
    image: String,
    running: Rc<RefCell<bool>>,
}

#[derive(Clone, Default)]
struct Pc(Rc<RefCell<Vec<Fake>>>);

impl Pc {
    fn start(&self, id: u32, parent: u32, created: u64, image: &str) -> Fake {
        let fake = Fake { id, parent, created, image: image.into(), running: Rc::new(RefCell::new(true)) };
        self.0.borrow_mut().push(fake.clone());
        fake
    }

    fn end(&self, id: u32) {
        self.0.borrow_mut().retain(|p| {
            if p.id == id {
                p.running.replace(false);
            }
            p.id != id
        });
    }
}

impl WatchedProcess for Fake {
    fn id(&self) -> u32 {
        self.id
    }
    fn created(&self) -> u64 {
        self.created
    }
    fn image(&self) -> String {
        self.image.clone()
    }
    fn running(&self) -> bool {
        *self.running.borrow()
    }
}

impl Fake {
    fn name(&self) -> &str {
        self.image.rsplit('\\').next().unwrap().trim_end_matches(".exe")
    }
}

impl ProcessSource for Pc {
    type Process = Fake;
    fn ids(&self, name: &str) -> Vec<u32> {
        self.0.borrow().iter().filter(|p| p.name().eq_ignore_ascii_case(name)).map(|p| p.id).collect()
    }
    fn open(&self, id: u32) -> Option<Fake> {
        self.0.borrow().iter().find(|p| p.id == id).cloned()
    }
    fn tree(&self) -> Vec<(u32, u32, String)> {
        self.0.borrow().iter().map(|p| (p.id, p.parent, format!("{}.exe", p.name()))).collect()
    }
}

#[test]
fn a_started_program_is_followed_and_a_reused_id_is_not() {
    let pc = Pc::default();
    let mut watch = ProgramWatch::new(pc.clone(), 100, Some(r"C:\Games\game.exe".into()), Vec::new());
    assert!(!watch.observe("game", Some(7)));
    pc.start(7, 1, 101, r"C:\Games\game.exe");
    assert!(watch.observe("game", Some(7)));
    assert_eq!(watch.current().unwrap().id(), 7);
    pc.end(7);
    pc.start(7, 1, 500, r"C:\Windows\notepad.exe");
    assert!(!watch.observe("game", Some(7)), "another program has the id now");
}

#[test]
fn a_stub_hands_over_to_the_program_it_started() {
    let pc = Pc::default();
    let mut watch = ProgramWatch::new(pc.clone(), 100, Some(r"C:\Games\start.exe".into()), Vec::new());
    pc.start(7, 1, 101, r"C:\Games\start.exe");
    pc.start(8, 7, 102, r"C:\Games\bin\real.exe");
    pc.end(7);
    assert!(!watch.observe("start", Some(7)));
    assert_eq!(watch.follow(7, "start", ms(0)).as_deref(), Some("real"));
    assert!(watch.observe("real", None));
    pc.end(8);
    assert!(!watch.observe("real", None));
}

#[test]
fn a_game_is_named_only_when_that_is_certain() {
    let game = r"C:\GOG\Game\bin\game.exe";
    let pc = Pc::default();
    let mut watch = ProgramWatch::new(pc.clone(), 100, None, vec![game.into()]);
    pc.start(7, 1, 101, r"C:\Elsewhere\game.exe");
    assert!(!watch.observe("GalaxyClient", None), "the same name somewhere else is another program");
    pc.start(8, 1, 102, game);
    assert!(watch.observe("GalaxyClient", None));
    assert_eq!(watch.game_image(false).as_deref(), Some(game));
}
