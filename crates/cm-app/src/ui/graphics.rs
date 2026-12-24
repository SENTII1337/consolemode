//! The graphics card is held only while there is a window. In the tray and behind a game, this program has
//! no device on it, no thread that follows its frames, and none of the memory both need.

use std::time::Duration;

use cm_core::log;
use futures::FutureExt;
use gpui::{App, Context, GraphicalEnvironment, Task, WindowingRequest};

use super::windows::Windows;

/// A window that closes is often followed by another one, or opened again.
const REST: Duration = Duration::from_secs(5);

/// The way back to it, when the last window has closed.
#[derive(Default)]
pub struct Graphics(Option<Task<()>>);

/// Takes the graphics card if it isn't there yet. The windows notice when that fails.
pub fn wake(cx: &App) {
    if cx.graphical_environment().is_some() {
        return;
    }
    // On Windows the answer is there at once.
    if let Some(Err(problem)) = cx.request_windowing(WindowingRequest::Windowed(GraphicalEnvironment::detect())).now_or_never() {
        log!("Janelas: placa gráfica indisponível ({problem:#})");
    }
}

impl Graphics {
    /// Something that opens a window is on its way. Without a window soon, the card is let go again.
    pub fn get_ready(&mut self, cx: &mut Context<Windows>) {
        if cx.graphical_environment().is_none() {
            self.0 = None;
            wake(cx);
            self.arrange(false, cx);
        }
    }

    /// Called after every change of the windows.
    pub fn arrange(&mut self, open: bool, cx: &mut Context<Windows>) {
        if open {
            self.0 = None;
        } else if self.0.is_none() && cx.graphical_environment().is_some() {
            self.0 = Some(cx.spawn(async move |this, cx| {
                cx.background_executor().timer(REST).await;
                let _ = this.update(cx, |windows, cx| {
                    windows.graphics.0 = None;
                    if let Some(Err(problem)) = cx.request_windowing(WindowingRequest::Headless).now_or_never() {
                        log!("Janelas: placa gráfica não liberada ({problem:#})");
                    }
                });
            }));
        }
    }
}
