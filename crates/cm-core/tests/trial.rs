//! Trying a picture that may turn out black: it stays only when someone confirms it, and a crash at any
//! point leaves enough behind to undo it.

use cm_core::display::{Mode, Rect};
use cm_core::display_trial::{Decision, Reading, Trial, TrialPort};

fn mode(frequency: u32) -> Mode {
    Mode { width: 1920, height: 1080, frequency, exact_rate: None }
}

fn reading(frequency: u32, hdr: Option<bool>) -> Reading {
    let bounds = Some(Rect { x: 0, y: 0, width: 1920, height: 1080 });
    Reading { id: "stable".into(), path: "path".into(), mode: mode(frequency), hdr, bounds }
}

type Write = (Option<u32>, Option<bool>, bool);
type Written<'a> = Box<dyn FnMut(usize, &mut Option<Reading>) -> Result<(), String> + 'a>;
type Answered<'a> = Box<dyn FnMut(&mut Option<Reading>, &mut bool) -> bool + 'a>;

/// One screen, the file, and someone who answers.
struct Port<'a> {
    now: Option<Reading>,
    writes: Vec<Write>,
    /// Runs after each write, with how many there were.
    after_write: Written<'a>,
    /// Answers the question, and may change the screen or call everything off meanwhile.
    answer: Answered<'a>,
    cancelled: bool,
    persistent: bool,
    file: Option<Trial>,
    /// What was in the file at each write.
    files: Vec<Option<Trial>>,
}

impl<'a> Port<'a> {
    fn new(answer: impl FnMut(&mut Option<Reading>, &mut bool) -> bool + 'a) -> Self {
        Self {
            now: Some(reading(60, Some(false))),
            writes: Vec::new(),
            after_write: Box::new(|_, _| Ok(())),
            answer: Box::new(answer),
            cancelled: false,
            persistent: true,
            file: None,
            files: Vec::new(),
        }
    }
    fn frequency(&self) -> u32 {
        self.now.as_ref().unwrap().mode.frequency
    }
}

impl TrialPort for Port<'_> {
    fn read(&mut self) -> Option<Reading> {
        self.now.clone()
    }
    fn apply(&mut self, mode: Option<&Mode>, hdr: Option<bool>, persist: bool) -> Result<(), String> {
        self.writes.push((mode.map(|m| m.frequency), hdr, persist));
        self.files.push(self.file.clone());
        if let Some(now) = &mut self.now {
            now.mode = mode.copied().unwrap_or(now.mode);
            now.hdr = hdr.or(now.hdr);
        }
        (self.after_write)(self.writes.len(), &mut self.now)
    }
    fn confirm(&mut self, bounds: Rect) -> bool {
        assert_eq!((bounds.width, self.writes.len()), (1920, 1), "asked once the new picture is there");
        (self.answer)(&mut self.now, &mut self.cancelled)
    }
    fn cancelled(&self) -> bool {
        self.cancelled
    }
    fn persistent(&self) -> bool {
        self.persistent
    }
    fn save(&mut self, trial: &Trial, first: bool) -> Result<(), String> {
        if first && self.file.is_some() {
            return Err("there already".into());
        }
        self.file = Some(trial.clone());
        Ok(())
    }
    fn clear(&mut self) -> Result<(), String> {
        self.file = None;
        Ok(())
    }
}

fn to(frequency: u32, hdr: Option<bool>) -> Trial {
    Trial::plan(&reading(60, Some(false)), Some(mode(frequency)), hdr).unwrap()
}

#[test]
fn a_mode_is_saved_only_after_a_yes_and_never_without_a_way_back() {
    let mut port = Port::new(|_, _| true);
    assert_eq!(to(120, Some(true)).run(&mut port), Decision::Accepted);
    assert_eq!(port.writes, [(Some(120), Some(true), false), (Some(120), None, true)]);
    assert!(port.files.iter().all(Option::is_some), "the file was there before every change");
    assert_eq!(port.file, None);
}

#[test]
fn no_answer_or_going_back_brings_the_old_picture_without_saving_it() {
    for call_off in [false, true] {
        let mut port = Port::new(|_, cancelled: &mut bool| {
            *cancelled = call_off;
            call_off
        });
        assert_eq!(to(120, Some(true)).run(&mut port), Decision::Reverted);
        assert_eq!(port.writes, [(Some(120), Some(true), false), (Some(60), Some(false), false)]);
        assert_eq!(port.file, None);
    }
}

#[test]
fn a_change_that_half_worked_is_undone_even_when_the_driver_chose_a_third_mode() {
    let mut port = Port::new(|_, _| panic!("nothing to ask about"));
    port.persistent = false;
    port.after_write = Box::new(|n, now| {
        if n > 1 {
            return Ok(());
        }
        *now = Some(reading(90, Some(false)));
        Err("the driver failed".into())
    });
    assert_eq!(to(120, None).run(&mut port), Decision::Failed);
    assert_eq!(port.frequency(), 60);
}

#[test]
fn a_mode_windows_does_not_confirm_is_never_asked_about() {
    let mut port = Port::new(|_, _| panic!("nothing to ask about"));
    // the driver says yes and stays where it was
    port.after_write = Box::new(|_, now| {
        *now = Some(reading(60, Some(false)));
        Ok(())
    });
    assert_eq!(to(120, None).run(&mut port), Decision::Failed);
    assert_eq!(port.file, None);
}

#[test]
fn another_screen_in_its_place_is_left_alone_and_the_file_waits_for_the_right_one() {
    let mut port = Port::new(|now: &mut Option<Reading>, _| {
        now.as_mut().unwrap().path = "another".into();
        false
    });
    assert_eq!(to(120, Some(true)).run(&mut port), Decision::Pending);
    let file = port.file.clone().unwrap();
    assert_eq!(file.recover(&mut port), Ok(false));
    assert_eq!(port.writes.len(), 1);
    port.now = None;
    assert_eq!(file.recover(&mut port), Ok(false));
    port.now = Some(reading(120, Some(true)));
    assert_eq!(file.recover(&mut port), Ok(true));
    assert_eq!((port.frequency(), port.now.as_ref().unwrap().hdr), (60, Some(false)));
}

#[test]
fn an_unfinished_trial_is_never_written_over() {
    let mut port = Port::new(|_, _| true);
    port.file = Some(to(144, None));
    assert_eq!(to(120, None).run(&mut port), Decision::Failed);
    assert!(port.writes.is_empty());
    assert_eq!(port.file, Some(to(144, None)));
}

#[test]
fn a_mode_the_user_picked_meanwhile_stays() {
    let mut port = Port::new(|now: &mut Option<Reading>, _| {
        *now = Some(reading(144, Some(true)));
        false
    });
    assert_eq!(to(120, Some(true)).run(&mut port), Decision::Reverted);
    assert_eq!(port.frequency(), 144);
    assert_eq!(port.writes.last(), Some(&(None, Some(false), false)));

    let mut port = Port::new(|_, _| true);
    port.now = Some(reading(144, Some(false)));
    let interrupted = Trial { persisting: true, ..to(120, None) };
    assert_eq!(interrupted.recover(&mut port), Ok(true));
    assert!(port.writes.is_empty());
}

#[test]
fn a_crash_while_saving_undoes_the_saved_mode_too() {
    let mut port = Port::new(|_, _| true);
    assert_eq!(to(120, None).run(&mut port), Decision::Accepted);
    let left = port.files[1].clone().unwrap();
    assert!(left.persisting);
    // through the file, as after a restart
    let left: Trial = serde_json::from_str(&serde_json::to_string(&left).unwrap()).unwrap();
    assert_eq!(left.recover(&mut port), Ok(true));
    assert_eq!(port.writes.last(), Some(&(Some(60), None, true)));
}

#[test]
fn a_file_that_makes_no_sense_changes_nothing() {
    let good = to(120, Some(true));
    for bad in [
        Trial::default(),
        Trial { id: String::new(), ..good.clone() },
        Trial { path: " ".into(), ..good.clone() },
        Trial { before_mode: None, ..good.clone() },
        Trial { before_hdr: None, ..good.clone() },
        Trial { before_hdr: Some(true), ..good.clone() },
        Trial { proposed_mode: Some(mode(60)), ..good.clone() },
        Trial { proposed_mode: None, before_mode: None, persisting: true, ..good.clone() },
        Trial { proposed_mode: None, before_mode: None, proposed_hdr: None, before_hdr: None, ..good.clone() },
    ] {
        let mut port = Port::new(|_, _| true);
        port.now = Some(reading(120, Some(true)));
        assert!(bad.recover(&mut port).is_err(), "{bad:?}");
        assert!(port.writes.is_empty());
    }
}

#[test]
fn what_is_there_already_or_impossible_is_not_tried() {
    let before = reading(60, Some(false));
    let same = Trial::plan(&before, Some(mode(60)), Some(false)).unwrap();
    assert!(same.is_empty());
    let mut port = Port::new(|_, _| true);
    assert_eq!(same.run(&mut port), Decision::Unchanged);
    assert!(port.writes.is_empty());

    assert!(Trial::plan(&reading(60, None), None, Some(true)).is_err(), "HDR on a screen that can't say");
    assert!(Trial::plan(&before, Some(Mode::default()), None).is_err());
    assert!(Trial::plan(&Reading { id: String::new(), ..before.clone() }, Some(mode(120)), None).is_err());
    assert!(Trial::plan(&Reading { path: String::new(), ..before }, Some(mode(120)), None).is_err());
}
