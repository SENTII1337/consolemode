//! What a session borrows from Windows and other programs: written down before it is changed, given back
//! exactly, and never taken from a user who chose something else meanwhile.

#[path = "session/folder.rs"]
mod folder;

use std::cell::{Cell, RefCell};
use std::fs;
use std::path::Path;
use std::time::Duration;

use cm_core::audio::{AudioPort, Endpoint, Inventory, Roles};
use cm_core::borrowed::{
    FrameLimiter, HdrSession, LateSound, LimitSession, PowerPlan, PowerPlans, PowerSession, QuietSession, TextSetting, VrrSession,
};
use cm_core::display::{LayoutEntry, Mode, Rect, Screen, same};
use cm_core::game_screen::{Displays, Hdr, ModeChange};
use cm_core::waiting::{Cancelled, Time};
use folder::Folder;

/// Time that passes only while somebody waits.
#[derive(Default)]
struct Clock(Cell<Duration>);

impl Time for Clock {
    fn now(&self) -> Duration {
        self.0.get()
    }
    fn wait(&self, at_most: Duration) -> Result<(), Cancelled> {
        self.0.set(self.0.get() + at_most);
        Ok(())
    }
}

/// One text in Windows, which may refuse, ignore or only half do what it is told.
#[derive(Default)]
struct Setting {
    value: RefCell<Option<String>>,
    writes: Cell<u32>,
    unreadable: Cell<bool>,
    ignores: Cell<bool>,
    fails_before: Cell<bool>,
    fails_after: Cell<bool>,
    /// The file that has to be there before anything changes.
    backup: Option<std::path::PathBuf>,
}

impl Setting {
    fn new(value: Option<&str>, backup: &Path) -> Self {
        Self { value: RefCell::new(value.map(str::to_string)), backup: Some(backup.to_path_buf()), ..Self::default() }
    }
    fn is(&self) -> Option<String> {
        self.value.borrow().clone()
    }
    fn becomes(&self, value: Option<&str>) {
        *self.value.borrow_mut() = value.map(str::to_string);
    }
}

impl TextSetting for Setting {
    fn read(&self) -> Result<Option<String>, String> {
        if self.unreadable.get() { Err("unreadable".into()) } else { Ok(self.is()) }
    }
    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        assert!(self.backup.as_ref().is_none_or(|b| b.exists()), "changed before it was written down");
        assert_eq!(self.is().as_deref(), expected);
        if self.fails_before.get() {
            return Err("refused".into());
        }
        self.writes.set(self.writes.get() + 1);
        if !self.ignores.get() {
            self.becomes(next);
        }
        if self.fails_after.get() { Err("failed on the way".into()) } else { Ok(()) }
    }
}

// ── variable refresh rate ──────────────────────────────────────────────────────────────────────

fn vrr(folder: &Folder) -> (VrrSession, std::path::PathBuf) {
    (VrrSession::new(folder.path()), folder.path().join("vrr_backup.json"))
}

#[test]
fn vrr_goes_back_to_exactly_what_it_was_even_after_a_crash() {
    for (before, enabled) in [
        (None, "VRROptimizeEnable=1;"),
        (Some(""), "VRROptimizeEnable=1;"),
        (Some("Other=4"), "VRROptimizeEnable=1;Other=4"),
        (Some("Other=4; "), "VRROptimizeEnable=1;Other=4; "),
        (Some("Other=1;VRROptimizeEnable=0;Keep=2;"), "Other=1;VRROptimizeEnable=1;Keep=2;"),
        (Some(" vRROptimizeEnable = 0 "), " vRROptimizeEnable = 1 "),
        (Some("OtherVRROptimizeEnable=1;"), "VRROptimizeEnable=1;OtherVRROptimizeEnable=1;"),
    ] {
        let folder = Folder::new();
        let (session, file) = vrr(&folder);
        let setting = Setting::new(before, &file);
        session.enable(&setting).unwrap();
        assert_eq!(setting.is().as_deref(), Some(enabled));
        // another run of the program gives it back
        vrr(&folder).0.restore(&setting).unwrap();
        assert_eq!((setting.is().as_deref(), setting.writes.get()), (before, 2));
        assert!(!session.pending());
    }
}

#[test]
fn vrr_that_is_on_already_is_not_borrowed() {
    let folder = Folder::new();
    let (session, file) = vrr(&folder);
    let setting = Setting::new(Some("Flag=1;VRROptimizeEnable=1;"), &file);
    session.enable(&setting).unwrap();
    session.restore(&setting).unwrap();
    assert_eq!(setting.writes.get(), 0);
    assert!(!session.pending());
}

#[test]
fn what_the_user_changed_next_to_vrr_stays() {
    for (before, during, after) in [
        (None, Some("Other=2;VRROptimizeEnable=1;"), Some("Other=2;")),
        (Some("Other=2"), Some("VRROptimizeEnable=1;New=3;Other=5"), Some("New=3;Other=5")),
        (Some("VRROptimizeEnable=0;"), Some("Test=7;VRROptimizeEnable=1;"), Some("Test=7;VRROptimizeEnable=0;")),
        (None, Some("VRROptimizeEnable=0;"), Some("VRROptimizeEnable=0;")),
        (Some("VRROptimizeEnable=0;"), None, None),
    ] {
        let folder = Folder::new();
        let (session, file) = vrr(&folder);
        let setting = Setting::new(before, &file);
        session.enable(&setting).unwrap();
        setting.becomes(during);
        session.restore(&setting).unwrap();
        assert_eq!(setting.is().as_deref(), after);
        assert!(!session.pending());
    }
}

#[test]
fn a_vrr_setting_nobody_understands_is_left_alone() {
    for text in ["VRROptimizeEnable=10;", "VRROptimizeEnable;", "VRROptimizeEnable=1;VRROptimizeEnable=0;", "VRROptimizeEnable=;"] {
        let folder = Folder::new();
        let (session, file) = vrr(&folder);
        let setting = Setting::new(Some(text), &file);
        assert!(session.enable(&setting).is_err(), "{text}");
        assert!(setting.writes.get() == 0 && !session.pending());
    }
}

#[test]
fn vrr_that_cannot_be_read_or_written_keeps_its_record() {
    let folder = Folder::new();
    let (session, file) = vrr(&folder);
    let setting = Setting::new(Some("Other=9;"), &file);
    setting.unreadable.set(true);
    assert!(session.enable(&setting).is_err() && !session.pending());
    setting.unreadable.set(false);
    session.enable(&setting).unwrap();
    setting.unreadable.set(true);
    assert!(session.restore(&setting).is_err() && session.pending());
    setting.unreadable.set(false);
    setting.ignores.set(true);
    assert!(session.restore(&setting).is_err() && session.pending());
    setting.ignores.set(false);
    session.restore(&setting).unwrap();
    assert_eq!(setting.is().as_deref(), Some("Other=9;"));
}

#[test]
fn a_foreign_or_broken_record_changes_nothing_and_is_kept() {
    let folder = Folder::new();
    let (session, file) = vrr(&folder);
    let setting = Setting::new(Some("VRROptimizeEnable=1;"), &file);
    for text in ["{}", "", r#"{"Owner":"other","State":1}"#, r#"{"Owner":"ConsoleMode.VRR.v1","State":9}"#] {
        fs::write(&file, text).unwrap();
        assert!(session.restore(&setting).is_err() && session.enable(&setting).is_err(), "{text}");
        assert_eq!(fs::read_to_string(&file).unwrap(), text);
    }
    assert_eq!(setting.writes.get(), 0);
}

// ── quiet notifications ────────────────────────────────────────────────────────────────────────

const LOUD: &str = "Microsoft.QuietHoursProfile.Unrestricted";
const PRIORITY: &str = "Microsoft.QuietHoursProfile.PriorityOnly";
const QUIET: &str = "Microsoft.QuietHoursProfile.AlarmsOnly";

fn quiet(folder: &Folder) -> (QuietSession, std::path::PathBuf) {
    (QuietSession::new(folder.path()), folder.path().join("focus_mode_backup.json"))
}

#[test]
fn notifications_are_quiet_during_a_session_and_as_before_afterwards() {
    for original in [LOUD, PRIORITY] {
        let folder = Folder::new();
        let (session, file) = quiet(&folder);
        let setting = Setting::new(Some(original), &file);
        session.begin(&setting).unwrap();
        assert_eq!(setting.is().as_deref(), Some(QUIET));
        quiet(&folder).0.restore(&setting).unwrap();
        assert_eq!(setting.is().as_deref(), Some(original));
        assert!(!session.pending());
    }
}

#[test]
fn a_user_who_was_quiet_already_or_changed_it_meanwhile_decides() {
    let folder = Folder::new();
    let (session, file) = quiet(&folder);
    let setting = Setting::new(Some(QUIET), &file);
    session.begin(&setting).unwrap();
    session.restore(&setting).unwrap();
    assert_eq!((setting.is().as_deref(), setting.writes.get()), (Some(QUIET), 0));

    let setting = Setting::new(Some(PRIORITY), &file);
    session.begin(&setting).unwrap();
    setting.becomes(Some(LOUD));
    session.restore(&setting).unwrap();
    assert_eq!((setting.is().as_deref(), setting.writes.get()), (Some(LOUD), 1));
    assert!(!session.pending());
}

#[test]
fn a_quiet_mode_that_only_half_worked_is_taken_back() {
    let folder = Folder::new();
    let (session, file) = quiet(&folder);
    let setting = Setting::new(Some(LOUD), &file);
    setting.fails_after.set(true);
    assert!(session.begin(&setting).is_err());
    setting.fails_after.set(false);
    session.restore(&setting).unwrap();
    assert_eq!(setting.is().as_deref(), Some(LOUD));

    setting.ignores.set(true);
    assert!(session.begin(&setting).is_err(), "a yes from Windows isn't enough");
    assert!(!session.pending());
}

#[test]
fn a_quiet_mode_that_cannot_be_left_is_tried_again_later() {
    let folder = Folder::new();
    let (session, file) = quiet(&folder);
    let setting = Setting::new(Some(LOUD), &file);
    session.begin(&setting).unwrap();
    setting.fails_before.set(true);
    assert!(session.restore(&setting).is_err() && session.pending());
    setting.fails_before.set(false);
    session.restore(&setting).unwrap();
    assert_eq!(setting.is().as_deref(), Some(LOUD));
}

#[test]
fn an_unknown_quiet_mode_or_a_foreign_record_is_left_alone() {
    let folder = Folder::new();
    let (session, file) = quiet(&folder);
    let setting = Setting::new(Some("Future.Windows.Profile"), &file);
    assert!(session.begin(&setting).is_err() && !session.pending());
    setting.becomes(Some(QUIET));
    for text in [
        "partial JSON",
        r#"{"version":1,"owner":"OtherProgram","originalProfile":"Microsoft.QuietHoursProfile.Unrestricted","appliedProfile":"Microsoft.QuietHoursProfile.AlarmsOnly"}"#,
        r#"{"version":1,"owner":"ConsoleMode.FocusMode","originalProfile":"Anything","appliedProfile":"Microsoft.QuietHoursProfile.AlarmsOnly"}"#,
    ] {
        fs::write(&file, text).unwrap();
        assert!(session.restore(&setting).is_err(), "{text}");
        assert!(session.pending());
    }
    assert_eq!(setting.writes.get(), 0);
    fs::remove_file(&file).unwrap();
    setting.unreadable.set(true);
    session.restore(&setting).unwrap();
}

// ── power plan ─────────────────────────────────────────────────────────────────────────────────

const BALANCED: &str = "381b4222-f694-41f0-9685-ff5bb260df2e";
const FAST: &str = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
const SAVER: &str = "a1841308-3541-4fab-bc81-f71556f20b4a";

struct Plans {
    active: Setting,
    all: RefCell<Vec<&'static str>>,
}

impl TextSetting for Plans {
    fn read(&self) -> Result<Option<String>, String> {
        self.active.read()
    }
    fn replace(&self, expected: Option<&str>, next: Option<&str>) -> Result<(), String> {
        if !next.is_some_and(|n| self.all.borrow().iter().any(|p| same(p, n))) {
            return Err("no such plan".into());
        }
        self.active.replace(expected, next)
    }
}

impl PowerPlans for Plans {
    fn plans(&self) -> Vec<PowerPlan> {
        self.all.borrow().iter().map(|id| PowerPlan { id: id.to_string(), name: "a plan".into() }).collect()
    }
}

fn power(folder: &Folder) -> (PowerSession, Plans) {
    let file = folder.path().join("power-plan.json");
    (
        PowerSession::new(folder.path()),
        Plans { active: Setting::new(Some(BALANCED), &file), all: RefCell::new(vec![BALANCED, FAST, SAVER]) },
    )
}

#[test]
fn a_power_plan_is_borrowed_once_and_given_back_once() {
    let folder = Folder::new();
    let (session, plans) = power(&folder);
    session.begin(&plans, &FAST.to_uppercase()).unwrap();
    assert!(plans.active.is().is_some_and(|p| same(&p, FAST)));
    // the next run finds it still borrowed: the plan from before counts, not the one there is now
    let next = PowerSession::new(folder.path());
    assert!(next.begin(&plans, SAVER).is_err());
    next.restore(&plans).unwrap();
    next.restore(&plans).unwrap();
    assert_eq!((plans.active.is().as_deref(), plans.active.writes.get()), (Some(BALANCED), 2));
    assert!(!session.pending());
}

#[test]
fn a_plan_that_is_active_or_gone_is_not_borrowed() {
    let folder = Folder::new();
    let (session, plans) = power(&folder);
    session.begin(&plans, BALANCED).unwrap();
    assert!(session.begin(&plans, "00000000-0000-0000-0000-000000000000").is_err());
    assert!(!session.pending() && plans.active.writes.get() == 0);
}

#[test]
fn a_plan_the_user_picked_meanwhile_stays() {
    let folder = Folder::new();
    let (session, plans) = power(&folder);
    session.begin(&plans, FAST).unwrap();
    plans.active.becomes(Some(SAVER));
    session.restore(&plans).unwrap();
    assert_eq!(plans.active.is().as_deref(), Some(SAVER));
    assert!(!session.pending());
}

#[test]
fn a_plan_that_was_deleted_meanwhile_keeps_the_record_until_another_is_picked() {
    let folder = Folder::new();
    let (session, plans) = power(&folder);
    session.begin(&plans, FAST).unwrap();
    plans.all.borrow_mut().remove(0);
    assert!(session.restore(&plans).is_err() && session.pending());
    plans.active.becomes(Some(SAVER));
    session.restore(&plans).unwrap();
    assert!(!session.pending());
}

#[test]
fn a_refused_plan_leaves_no_record_that_would_undo_a_later_choice() {
    let folder = Folder::new();
    let (session, plans) = power(&folder);
    plans.active.fails_before.set(true);
    assert!(session.begin(&plans, FAST).is_err() && !session.pending());
    plans.active.fails_before.set(false);
    plans.active.becomes(Some(FAST));
    session.restore(&plans).unwrap();
    assert_eq!(plans.active.is().as_deref(), Some(FAST));
}

#[test]
fn a_plan_nobody_can_confirm_stays_on_record() {
    let folder = Folder::new();
    let (session, plans) = power(&folder);
    session.begin(&plans, FAST).unwrap();
    plans.active.ignores.set(true);
    assert!(session.restore(&plans).is_err() && session.pending());
    plans.active.ignores.set(false);
    session.restore(&plans).unwrap();
    assert_eq!(plans.active.is().as_deref(), Some(BALANCED));

    for text in ["{}".to_string(), r#"{"Original":"","Applied":""}"#.into(), "x".repeat(70 * 1024)] {
        fs::write(folder.path().join("power-plan.json"), &text).unwrap();
        let writes = plans.active.writes.get();
        assert!(session.restore(&plans).is_err() && session.begin(&plans, FAST).is_err());
        assert!(session.pending() && plans.active.writes.get() == writes);
    }
}

// ── frame limit ────────────────────────────────────────────────────────────────────────────────

struct Rtss {
    now: Cell<(u32, bool)>,
    writes: Cell<u32>,
    ignores_limit: Cell<bool>,
    fails: Cell<&'static str>,
    backup: std::path::PathBuf,
}

impl Rtss {
    fn new(folder: &Folder, limit: u32, on: bool) -> Self {
        Self {
            now: Cell::new((limit, on)),
            writes: Cell::new(0),
            ignores_limit: Cell::new(false),
            fails: Cell::new(""),
            backup: folder.path().join("backup_rtss_fps.json"),
        }
    }
    fn write(&self, what: &str, change: impl FnOnce((u32, bool)) -> (u32, bool)) -> Result<(), String> {
        if self.fails.get() == what {
            return Err(what.into());
        }
        assert!(self.backup.exists(), "changed before it was written down");
        self.writes.set(self.writes.get() + 1);
        self.now.set(change(self.now.get()));
        Ok(())
    }
}

impl FrameLimiter for Rtss {
    fn read(&self) -> Result<(u32, bool), String> {
        if self.fails.get() == "read" { Err("read".into()) } else { Ok(self.now.get()) }
    }
    fn set_limit(&self, fps: u32) -> Result<(), String> {
        let ignored = self.ignores_limit.get();
        self.write("limit", |(old, on)| (if ignored { old } else { fps }, on))
    }
    fn set_enabled(&self, on: bool) -> Result<(), String> {
        self.write("enable", |(limit, _)| (limit, on))
    }
}

fn limit(folder: &Folder) -> LimitSession {
    LimitSession::new(folder.path())
}

#[test]
fn the_users_own_limit_comes_back_after_any_number_of_changes_and_a_crash() {
    for on in [true, false] {
        let folder = Folder::new();
        let rtss = Rtss::new(&folder, 75, on);
        let session = limit(&folder);
        for (fps, expected) in [(120, (120, true)), (0, (120, false)), (60, (60, true))] {
            assert_eq!(session.set(&rtss, fps, false, "then"), Ok(true));
            assert_eq!(rtss.now.get(), expected);
        }
        limit(&folder).restore(&rtss).unwrap();
        assert_eq!(rtss.now.get(), (75, on));
        assert!(folder.leftovers().is_empty());
    }
}

#[test]
fn a_limit_the_user_set_in_rtss_meanwhile_stays() {
    for (ours, theirs) in [(120, (144, true)), (120, (120, false)), (0, (85, false)), (0, (165, true))] {
        let folder = Folder::new();
        let rtss = Rtss::new(&folder, 75, false);
        limit(&folder).set(&rtss, ours, false, "then").unwrap();
        rtss.now.set(theirs);
        let writes = rtss.writes.get();
        limit(&folder).restore(&rtss).unwrap();
        assert_eq!((rtss.now.get(), rtss.writes.get()), (theirs, writes));
        assert!(folder.leftovers().is_empty());
    }
}

#[test]
fn a_new_wish_from_the_menu_starts_from_what_the_user_set_last() {
    let folder = Folder::new();
    let rtss = Rtss::new(&folder, 75, false);
    let session = limit(&folder);
    session.set(&rtss, 120, false, "then").unwrap();
    rtss.now.set((144, true));
    assert_eq!(session.set(&rtss, 60, false, "later"), Ok(true));
    session.restore(&rtss).unwrap();
    assert_eq!(rtss.now.get(), (144, true));

    // a game's profile gives way instead
    session.set(&rtss, 120, false, "then").unwrap();
    rtss.now.set((90, true));
    let writes = rtss.writes.get();
    assert_eq!(session.set(&rtss, 60, true, "later"), Ok(false));
    session.restore(&rtss).unwrap();
    assert_eq!((rtss.now.get(), rtss.writes.get()), ((90, true), writes));
}

#[test]
fn a_limit_that_stopped_half_way_does_not_become_the_users_own() {
    let folder = Folder::new();
    let rtss = Rtss::new(&folder, 75, false);
    let session = limit(&folder);
    rtss.fails.set("enable");
    assert!(session.set(&rtss, 120, false, "then").is_err());
    assert_eq!(rtss.now.get().0, 120);
    rtss.fails.set("");
    session.set(&rtss, 60, false, "later").unwrap();
    session.restore(&rtss).unwrap();
    assert_eq!(rtss.now.get(), (75, false));

    rtss.ignores_limit.set(true);
    assert!(session.set(&rtss, 120, false, "then").is_err(), "RTSS said yes and did nothing");
    rtss.ignores_limit.set(false);
    session.restore(&rtss).unwrap();
    assert_eq!(rtss.now.get(), (75, false));
}

#[test]
fn whatever_step_fails_on_the_way_back_the_next_run_can_finish_it() {
    for step in ["read", "limit", "enable"] {
        let folder = Folder::new();
        let rtss = Rtss::new(&folder, 75, false);
        let session = limit(&folder);
        session.set(&rtss, 90, false, "then").unwrap();
        rtss.fails.set(step);
        assert!(session.restore(&rtss).is_err() && session.pending(), "{step}");
        rtss.fails.set("");
        limit(&folder).restore(&rtss).unwrap();
        assert_eq!(rtss.now.get(), (75, false), "{step}");
        assert!(folder.leftovers().is_empty());
    }
}

#[test]
fn a_limit_nobody_can_read_is_not_changed() {
    let folder = Folder::new();
    let rtss = Rtss::new(&folder, 75, false);
    rtss.fails.set("read");
    assert!(limit(&folder).set(&rtss, 25, false, "then").is_err());
    assert!(rtss.writes.get() == 0 && folder.leftovers().is_empty());
}

#[test]
fn damaged_limit_records_change_nothing_and_old_ones_still_work() {
    let folder = Folder::new();
    let rtss = Rtss::new(&folder, 75, false);
    let session = limit(&folder);
    for text in ["{}", r#"{"framerateLimit":75}"#, r#"{"limiterEnabled":true}"#, "invalid", &"x".repeat(70 * 1024)] {
        fs::write(&rtss.backup, text).unwrap();
        assert!(session.restore(&rtss).is_err() && session.set(&rtss, 120, false, "then").is_err());
        assert_eq!((fs::read_to_string(&rtss.backup).unwrap().as_str(), rtss.writes.get()), (text, 0));
    }
    // from before there was a receipt
    fs::write(&rtss.backup, r#"{"framerateLimit":88,"limiterEnabled":true}"#).unwrap();
    session.restore(&rtss).unwrap();
    assert_eq!(rtss.now.get(), (88, true));

    // a receipt that belongs to another record proves nothing
    session.set(&rtss, 120, false, "then").unwrap();
    let (receipt, writes) = (folder.path().join("backup_rtss_fps.json.applied"), rtss.writes.get());
    fs::write(&receipt, r#"{"framerateLimit":30,"limiterEnabled":true,"savedAt":"wrong"}"#).unwrap();
    assert!(session.restore(&rtss).is_err() && session.pending());
    assert_eq!(rtss.writes.get(), writes);
}

// ── HDR ────────────────────────────────────────────────────────────────────────────────────────

struct Tvs {
    screens: RefCell<Vec<Screen>>,
    hdr: Cell<Hdr>,
    /// How many reads after a change still show the old state.
    late: Cell<u32>,
    before: Cell<Hdr>,
    code: Cell<i32>,
    writes: RefCell<Vec<(String, bool)>>,
}

fn screen(name: &str, path: &str) -> Screen {
    let layout = LayoutEntry { width: 3840, height: 2160, ..LayoutEntry::default() };
    Screen { name: name.into(), device_path: path.into(), active: true, layout: Some(layout), ..Screen::default() }
}

impl Tvs {
    fn new(hdr: Hdr) -> Self {
        Self {
            screens: RefCell::new(vec![screen("DISPLAY1", "device-desk"), screen("DISPLAY3", "device-tv")]),
            hdr: Cell::new(hdr),
            late: Cell::new(0),
            before: Cell::new(hdr),
            code: Cell::new(0),
            writes: RefCell::default(),
        }
    }
}

impl Displays for Tvs {
    fn screens(&self) -> Vec<Screen> {
        self.screens.borrow().clone()
    }
    fn hdr(&self, _: &str, _: &str) -> Hdr {
        if self.late.get() > 0 {
            self.late.set(self.late.get() - 1);
            return self.before.get();
        }
        self.hdr.get()
    }
    fn set_hdr(&self, name: &str, path: &str, on: bool) -> i32 {
        self.writes.borrow_mut().push((format!("{name} {path}"), on));
        self.before.set(self.hdr.get());
        self.hdr.set(if on { Hdr::On } else { Hdr::Off });
        self.code.get()
    }
    fn bounds(&self, _: &str) -> Option<Rect> {
        None
    }
    fn enable(&self, _: &[String]) -> i32 {
        panic!("not a matter of HDR")
    }
    fn disable(&self, _: &[String]) -> i32 {
        panic!("not a matter of HDR")
    }
    fn detach(&self, _: &str) -> i32 {
        panic!("not a matter of HDR")
    }
    fn extend_all(&self) -> i32 {
        panic!("not a matter of HDR")
    }
    fn set_primary(&self, _: &str) -> i32 {
        panic!("not a matter of HDR")
    }
    fn set_positions(&self, _: &[(String, (i32, i32))]) -> i32 {
        panic!("not a matter of HDR")
    }
    fn change_mode(&self, _: &str, _: &Mode, _: ModeChange, _: Option<&str>) -> i32 {
        panic!("not a matter of HDR")
    }
    fn load_layout(&self, _: &[(String, LayoutEntry)]) -> i32 {
        panic!("not a matter of HDR")
    }
    fn set_power(&self, _: &str, _: bool) -> bool {
        panic!("not a matter of HDR")
    }
}

#[test]
fn hdr_follows_its_screen_when_windows_renumbers_it() {
    for original in [true, false] {
        let folder = Folder::new();
        let d = Tvs::new(if original { Hdr::On } else { Hdr::Off });
        d.late.set(3);
        HdrSession::new(folder.path()).set(&d, &screen("DISPLAY3", "DEVICE-TV"), !original, &Clock::default()).unwrap();
        *d.screens.borrow_mut() = vec![screen("DISPLAY3", "device-desk"), screen("DISPLAY1", "DEVICE-TV")];
        HdrSession::new(folder.path()).restore(&d, &Clock::default()).unwrap();
        assert_eq!(d.writes.borrow().last(), Some(&("DISPLAY1 DEVICE-TV".to_string(), original)));
        assert!(folder.leftovers().is_empty());
    }
}

#[test]
fn hdr_as_it_was_ends_the_loan() {
    let folder = Folder::new();
    let (d, session, tv) = (Tvs::new(Hdr::Off), HdrSession::new(folder.path()), screen("DISPLAY3", "device-tv"));
    session.set(&d, &tv, false, &Clock::default()).unwrap();
    assert!(!session.pending());
    for on in [true, true, false] {
        session.set(&d, &tv, on, &Clock::default()).unwrap();
        assert_eq!(session.pending(), on);
    }
    assert_eq!(d.writes.borrow().len(), 2);
    // turned on by the user afterwards: not ours to undo
    d.hdr.set(Hdr::On);
    session.restore(&d, &Clock::default()).unwrap();
    assert_eq!(d.hdr.get(), Hdr::On);
}

#[test]
fn hdr_is_never_changed_on_a_screen_that_may_be_another() {
    let folder = Folder::new();
    let (d, session, tv) = (Tvs::new(Hdr::Off), HdrSession::new(folder.path()), screen("DISPLAY3", "device-tv"));
    assert!(session.set(&d, &screen("DISPLAY3", "device-desk"), true, &Clock::default()).is_err());
    for screens in [
        vec![screen("DISPLAY3", "")],
        vec![screen("DISPLAY3", "device-tv"), screen("DISPLAY3", "monitor")],
        vec![screen("DISPLAY3", "device-tv"), screen("DISPLAY4", "device-tv")],
    ] {
        *d.screens.borrow_mut() = screens;
        assert!(session.set(&d, &tv, true, &Clock::default()).is_err());
    }
    assert!(d.writes.borrow().is_empty() && !session.pending());

    let d = Tvs::new(Hdr::Off);
    session.set(&d, &tv, true, &Clock::default()).unwrap();
    *d.screens.borrow_mut() = vec![screen("DISPLAY3", "device-desk")];
    assert!(session.restore(&d, &Clock::default()).is_err() && session.pending(), "the TV is away");
    assert!(session.set(&d, &screen("DISPLAY3", "device-desk"), true, &Clock::default()).is_err());
    *d.screens.borrow_mut() = vec![screen("DISPLAY4", "device-tv")];
    session.restore(&d, &Clock::default()).unwrap();
    assert_eq!((d.hdr.get(), session.pending()), (Hdr::Off, false));
}

#[test]
fn hdr_that_cannot_be_read_or_confirmed_is_not_assumed() {
    let folder = Folder::new();
    let (session, tv) = (HdrSession::new(folder.path()), screen("DISPLAY3", "device-tv"));
    for state in [Hdr::Unknown, Hdr::Unsupported] {
        let d = Tvs::new(state);
        assert!(session.set(&d, &tv, true, &Clock::default()).is_err());
        assert!(d.writes.borrow().is_empty() && !session.pending());
    }
    let d = Tvs::new(Hdr::On);
    d.code.set(31);
    assert!(session.set(&d, &tv, false, &Clock::default()).is_err());
    assert!(session.pending(), "it may have worked all the same");
    d.code.set(0);
    session.restore(&d, &Clock::default()).unwrap();
    assert_eq!(d.hdr.get(), Hdr::On);

    for text in ["{}", r#"{"Owner":"other","DevicePath":"device-tv","Enabled":true}"#] {
        fs::write(folder.path().join("hdr_backup.json"), text).unwrap();
        let d = Tvs::new(Hdr::Off);
        assert!(session.restore(&d, &Clock::default()).is_err() && session.set(&d, &tv, true, &Clock::default()).is_err());
        assert!(d.writes.borrow().is_empty() && session.pending());
    }
}

// ── an output that is away ─────────────────────────────────────────────────────────────────────

struct Sound {
    roles: RefCell<Roles>,
    here: RefCell<Vec<&'static str>>,
}

impl AudioPort for Sound {
    fn inventory(&self) -> Option<Inventory> {
        let endpoint = |id: &&str| Endpoint { id: id.to_string(), name: id.to_string(), adapter: "USB".into(), active: true };
        Some(Inventory::new(self.roles.borrow().clone(), self.here.borrow().iter().map(endpoint).collect()))
    }
    fn roles(&self) -> Option<Roles> {
        Some(self.roles.borrow().clone())
    }
    fn set_role(&self, role: usize, endpoint: &str) -> Result<(), String> {
        let mut roles = self.roles.borrow_mut();
        let slot = match role {
            0 => &mut roles.console,
            1 => &mut roles.multimedia,
            _ => &mut roles.communications,
        };
        *slot = Some(endpoint.into());
        Ok(())
    }
    fn enable(&self, _: &str) -> Result<(), String> {
        panic!("nothing is turned on here")
    }
}

#[test]
fn a_headset_that_comes_back_is_chosen_again_unless_the_user_chose() {
    for chosen in [None, Some("bar")] {
        let folder = Folder::new();
        let late = LateSound::new(folder.path());
        let sound = Sound { roles: RefCell::new(Roles::all("desk")), here: RefCell::new(vec!["desk", "bar"]) };
        late.keep(Roles::all("headset"), Roles::all("desk")).unwrap();
        // an older loan holds the user's choice, a newer one doesn't replace it
        late.keep(Roles::all("tv"), Roles::all("desk")).unwrap();
        late.settle(&sound).unwrap();
        assert!(late.pending(), "still away");
        if let Some(id) = chosen {
            *sound.roles.borrow_mut() = Roles::all(id);
        }
        sound.here.borrow_mut().push("headset");
        LateSound::new(folder.path()).settle(&sound).unwrap();
        assert_eq!(*sound.roles.borrow(), Roles::all(chosen.unwrap_or("headset")));
        assert!(!late.pending());
    }
}
