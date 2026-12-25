//! Windows waits for something, so that no thread of this program has to: a handle is watched by a thread
//! of the system's pool, which calls back when it is signalled.

use std::ffi::c_void;

use windows::Win32::Foundation::{HANDLE, INVALID_HANDLE_VALUE};
use windows::Win32::System::Threading::{INFINITE, RegisterWaitForSingleObject, UnregisterWaitEx, WT_EXECUTEDEFAULT, WT_EXECUTEONLYONCE};

type Tell = Box<dyn Fn() + Send + Sync>;

/// A wait that goes on until this is dropped. When that returns, nothing calls back any more.
pub(crate) struct Notice {
    wait: HANDLE,
    /// Owned by this. A raw pointer, because the callback reads it meanwhile.
    tell: *mut Tell,
}

unsafe extern "system" fn signalled(tell: *mut c_void, _: bool) {
    // SAFETY: the pointer of a `Notice`, which waits for this callback before it frees it. Shared use only.
    unsafe { (*tell.cast::<Tell>())() };
}

impl Notice {
    /// `tell` runs on a thread of Windows and must return at once. `once`: for a handle that stays signalled,
    /// like that of a program that has ended.
    ///
    /// # Safety
    /// `handle` must be open until this is dropped, and allow waiting.
    pub unsafe fn new(handle: HANDLE, once: bool, tell: impl Fn() + Send + Sync + 'static) -> Option<Self> {
        let tell: *mut Tell = Box::into_raw(Box::new(Box::new(tell)));
        let (mut wait, flags) = (HANDLE::default(), if once { WT_EXECUTEONLYONCE } else { WT_EXECUTEDEFAULT });
        // SAFETY: `tell` stays valid until `drop` has waited for the last callback.
        unsafe {
            if RegisterWaitForSingleObject(&mut wait, handle, Some(signalled), Some(tell.cast()), INFINITE, flags).is_err() {
                drop(Box::from_raw(tell));
                return None;
            }
        }
        Some(Self { wait, tell })
    }
}

impl Drop for Notice {
    fn drop(&mut self) {
        // SAFETY: with INVALID_HANDLE_VALUE this returns only when no callback runs any more, so nothing uses
        // `tell` after it. If Windows refuses, the little it holds is left alone rather than freed too early.
        unsafe {
            if UnregisterWaitEx(self.wait, Some(INVALID_HANDLE_VALUE)).is_ok() {
                drop(Box::from_raw(self.tell));
            }
        }
    }
}
