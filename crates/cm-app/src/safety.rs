//! What brings the desktop back doesn't go through the interface, which may be busy or stuck just then.
//! The tray's thread and the sound's tell the engine themselves, and the interface hears it as well.

use std::sync::{Arc, OnceLock};

use cm_core::engine::{Handle, Nudge};
use cm_platform::shell::ShellEvent;

/// The way to the engine, for threads that are there before it is.
#[derive(Clone, Default)]
pub struct Safety(Arc<OnceLock<Handle>>);

impl Safety {
    pub fn connect(&self, engine: Handle) {
        let _ = self.0.set(engine);
    }

    /// False: this was only for the engine.
    pub fn shell(&self, event: ShellEvent) -> bool {
        let Some(engine) = self.0.get() else { return true };
        match event {
            ShellEvent::ProgramsChanged => {
                engine.nudge(Nudge::Programs);
                return false;
            }
            ShellEvent::Emergency | ShellEvent::CurtainEscape => engine.rescue(),
            ShellEvent::SigningOut => engine.close(),
            ShellEvent::DisplaysChanged | ShellEvent::Resumed => engine.nudge(Nudge::Displays),
            ShellEvent::Interactive(true) => engine.nudge(Nudge::Back),
            // A start that is under way can't be finished by a sleeping PC, or by another account.
            ShellEvent::Interactive(false) | ShellEvent::Suspending => engine.call_off(),
            _ => {}
        }
        true
    }

    pub fn sound_changed(&self) {
        if let Some(engine) = self.0.get() {
            engine.nudge(Nudge::Sound);
        }
    }

    pub fn is_away(&self) -> bool {
        self.0.get().is_some_and(Handle::is_away)
    }
}
