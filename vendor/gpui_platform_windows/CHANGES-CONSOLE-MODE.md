# gpui_platform_windows: Console Mode changes

Copy of [`gpui_platform_windows` 0.3.0](https://crates.io/crates/gpui_platform_windows/0.3.0)
(Apache-2.0, see `LICENSE-APACHE`), used through `[patch.crates-io]` in the workspace
`Cargo.toml`. Every other GPUI crate comes unmodified from crates.io.

## What changed

**Frames on demand instead of on every vsync.** The published crate's `VSyncProvider` thread
invalidates every window on every vsync, so an idle window still wakes the UI thread 60 to 240
times a second. GPUI core already supports demand-driven platforms (`PlatformWindow::frame_waker`
and `schedule_frame`, used on macOS). This copy implements them on Windows:

- `window.rs`: each window has `frame_demand`; `frame_waker()` and `schedule_frame()` set it and
  wake the vsync thread.
- `platform.rs`: while a window wants a frame, and for `DEMAND_LINGER` after the last request, the
  thread behaves as published. Otherwise it parks until woken, with `IDLE_HEARTBEAT` as a safety net.
- `events.rs`: a draw deferred because another draw was running asks for a frame again.
- `vsync.rs`: the thread handle, `wake_vsync()` and the two constants.

The approach comes from Console Mode 2.0 by lippdev (`vendor/gpui_windows`), ported to 0.3.0.

**A lost graphics device is asked for again.** When the device couldn't be made again after a few tries,
the published crate panics on the vsync thread, and every window stays frozen. In `platform.rs` the
thread now waits and tries again.

**Windows closing doesn't end the process at once.** On `WM_ENDSESSION` the published crate calls
`std::process::exit`, in the middle of what other threads are doing. Console Mode still has to give the
screens back then. In `platform.rs`, `handle_end_session` now lets `Application::run` return instead.

## Updating GPUI

When the GPUI version moves, copy the new crate over this folder, re-apply the changes above
(search for "Console Mode") and check whether the published crate already draws on demand.
