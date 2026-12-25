//! The counter over a game: when Afterburner's text is looked at.

use std::time::Duration;

use cm_core::rtss_overlay::{RivalPace, RivalText};

const MS: Duration = Duration::from_millis(1);

/// Plays an Afterburner that writes its text at these moments. The number of looks, and the longest time a
/// text stayed on screen.
fn play(updates: &[Duration], end: Duration) -> (usize, Vec<Duration>) {
    let (mut pace, mut now, mut looks) = (RivalPace::default(), Duration::ZERO, 0);
    let (mut next, mut visible) = (updates.iter().copied().peekable(), Vec::new());
    while now < end {
        looks += 1;
        let mut since = None;
        while next.peek().is_some_and(|at| *at <= now) {
            since = since.or(next.next());
        }
        let seen = if since.is_some() { RivalText::Shown } else { RivalText::Empty };
        visible.extend(since.map(|at| now - at));
        now += pace.next(seen, now);
    }
    (looks, visible)
}

#[test]
fn between_even_updates_nobody_looks() {
    // a second apart, now and then a timer tick early or late
    let updates: Vec<Duration> = (1..=60).map(|i| 1000 * MS * i + (i * 7 % 17) * MS).collect();
    let (looks, visible) = play(&updates, 61 * 1000 * MS);
    assert_eq!(visible.len(), 60);
    // the first ones teach the pace; from then on the text is gone again at once
    assert!(visible[3..].iter().all(|v| *v <= RivalPace::WATCH), "{visible:?}");
    // looking all the time would take 15 000
    assert!(looks < 3 * 250 + 60 * 25, "{looks}");
}

#[test]
fn a_pause_never_hides_the_next_updates_from_it() {
    let mut updates: Vec<Duration> = (1..=10).map(|i| 1000 * MS * i).collect();
    updates.extend((90..=100).map(|i| 1000 * MS * i));
    let (_, visible) = play(&updates, 101 * 1000 * MS);
    assert_eq!(visible.len(), 21);
    // the first one after the pause may stay for a tenth of a second, the ones after it don't
    assert!(visible[10] <= RivalPace::AWAY, "{visible:?}");
    assert!(visible[11..].iter().all(|v| *v <= RivalPace::WATCH), "{visible:?}");
}

#[test]
fn without_an_afterburner_it_is_hardly_looked_for() {
    let mut pace = RivalPace::default();
    assert_eq!(pace.next(RivalText::NotThere, 5 * MS), RivalPace::ABSENT);
    // one that shows nothing yet
    assert_eq!(pace.next(RivalText::Empty, 1005 * MS), RivalPace::AWAY);
    // the first text says nothing about a pace
    assert_eq!(pace.next(RivalText::Shown, 1105 * MS), RivalPace::WATCH);
    assert_eq!(pace.next(RivalText::NotThere, 1200 * MS), RivalPace::ABSENT);
}
