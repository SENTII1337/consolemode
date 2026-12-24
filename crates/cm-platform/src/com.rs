//! COM for the current thread.

use windows::Win32::System::Com::{COINIT_APARTMENTTHREADED, COINIT_MULTITHREADED, CoInitializeEx, CoUninitialize};
use windows::core::Result;

/// COM entered on this thread; leaves it when dropped. Not `Send`: it belongs to its thread.
pub struct Apartment {
    entered: bool,
    _thread: std::marker::PhantomData<*const ()>,
}

impl Apartment {
    pub fn enter() -> Self {
        Self::with(false)
    }

    /// For shell objects, which want a single-threaded apartment.
    pub fn single() -> Self {
        Self::with(true)
    }

    fn with(single: bool) -> Self {
        // SAFETY: balanced by CoUninitialize in `drop`, and only when it succeeded. A thread already in
        // the other mode keeps its own: the call fails and nothing is undone later.
        let entered = unsafe { CoInitializeEx(None, if single { COINIT_APARTMENTTHREADED } else { COINIT_MULTITHREADED }) }.is_ok();
        Self { entered, _thread: std::marker::PhantomData }
    }
}

impl Drop for Apartment {
    fn drop(&mut self) {
        if self.entered {
            // SAFETY: matches the successful CoInitializeEx of this thread.
            unsafe { CoUninitialize() }
        }
    }
}

/// Runs `work` inside COM.
pub fn run<T>(work: impl FnOnce() -> Result<T>) -> Result<T> {
    let _com = Apartment::enter();
    work()
}
