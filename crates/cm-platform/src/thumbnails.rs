//! Live pictures of other windows inside one of ours, drawn by Windows itself as in Alt + Tab: nothing is
//! copied into this program. They always lie on top of what the window draws.

use std::collections::HashMap;

use cm_core::display::Rect;
use windows::Win32::Foundation::{HWND, RECT};
use windows::Win32::Graphics::Dwm::*;

/// The pictures shown in one window, by the window they show.
pub struct Thumbnails {
    window: isize,
    shown: HashMap<isize, isize>,
}

impl Thumbnails {
    pub fn new(window: isize) -> Self {
        Self { window, shown: HashMap::new() }
    }

    /// Shows `source` as large as fits in the middle of `area` (pixels inside our window). False when
    /// Windows has no picture of it.
    pub fn place(&mut self, source: isize, area: Rect) -> bool {
        // SAFETY: window handles that are gone are only an error. Each thumbnail is unregistered once.
        unsafe {
            let thumbnail = match self.shown.get(&source) {
                Some(thumbnail) => *thumbnail,
                None => {
                    let Ok(new) = DwmRegisterThumbnail(HWND(self.window as *mut _), HWND(source as *mut _)) else { return false };
                    self.shown.insert(source, new);
                    new
                }
            };
            let size = DwmQueryThumbnailSourceSize(thumbnail).unwrap_or_default();
            if size.cx <= 0 || size.cy <= 0 {
                return false;
            }
            let scale = (area.width as f32 / size.cx as f32).min(area.height as f32 / size.cy as f32);
            let (width, height) = ((size.cx as f32 * scale) as i32, (size.cy as f32 * scale) as i32);
            let (left, top) = (area.x + (area.width as i32 - width) / 2, area.y + (area.height as i32 - height) / 2);
            DwmUpdateThumbnailProperties(
                thumbnail,
                &DWM_THUMBNAIL_PROPERTIES {
                    dwFlags: DWM_TNP_RECTDESTINATION | DWM_TNP_VISIBLE,
                    rcDestination: RECT { left, top, right: left + width, bottom: top + height },
                    fVisible: true.into(),
                    ..Default::default()
                },
            )
            .is_ok()
        }
    }

    /// Removes the pictures of every other window.
    pub fn keep(&mut self, sources: &[isize]) {
        self.shown.retain(|source, thumbnail| {
            let keep = sources.contains(source);
            if !keep {
                // SAFETY: registered by `place`, and forgotten here.
                let _ = unsafe { DwmUnregisterThumbnail(*thumbnail) };
            }
            keep
        });
    }
}

impl Drop for Thumbnails {
    fn drop(&mut self) {
        self.keep(&[]);
    }
}
