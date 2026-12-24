//! The session menu's guided tour (1.7 SessionMenuTour.cs): which stops it makes. Pure, so it is
//! tested; the menu in cm-app highlights the button of the current stop and puts the texts beside it.
//!
//! 1.7's menu has a different list of options (a separate "Back to PC" and "Exit"), so the
//! stops follow 2.0's buttons: back to the game, windows, screen and sound, volume, FPS, Task View,
//! ControlFS and JoyChromium, and ending the session.

/// The stops of the tour, in the order they come.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Stop {
    /// The first time the menu opens: asks whether to take the tour at all.
    Invite,
    BackToGame,
    Windows,
    /// The game screen and the audio output.
    Display,
    Volume,
    Fps,
    TaskView,
    /// ControlFS and JoyChromium (1.7 had a ControlFS stop that also told about JoyChromium).
    Apps,
    /// "Encerrar sessão" (outside a session: it only closes the menu).
    Exit,
}

/// The stops, with the invite first when the tour is offered rather than asked for.
pub fn stops(invite: bool) -> Vec<Stop> {
    let mut list = Vec::new();
    if invite {
        list.push(Stop::Invite);
    }
    list.extend([Stop::BackToGame, Stop::Windows, Stop::Display, Stop::Volume, Stop::Fps, Stop::TaskView, Stop::Apps, Stop::Exit]);
    list
}

/// "3 of 8": the position among the real stops (the invite doesn't count); None on the invite.
pub fn progress(stops: &[Stop], index: usize) -> Option<(usize, usize)> {
    if index >= stops.len() || stops[index] == Stop::Invite {
        return None;
    }
    let offset = usize::from(stops.first() == Some(&Stop::Invite));
    Some((index - offset + 1, stops.len() - offset))
}
