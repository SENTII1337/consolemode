# Performance verification

## Precompiled folder packages and empty controller slots — unreleased, 2026-12-22

Two changes on top of 1.7.5, measured on Windows 11 build 26300 and an i9-11900K. All runs used
throwaway copies with their own data folder and a hidden window. They skipped single-instance
signals, protocol and tray registration, the control pipe and updates. The installed app stayed
open and untouched. No display, audio or controller setting was changed.

### ReadyToRun in the installer and ZIP

`Publish-ConsoleMode.ps1` now passes `PublishReadyToRun=true` for the folder build. The single
portable EXE keeps IL only, because it is compressed and unpacked. The change had to shorten
hidden startup by at least 15% and grow the ZIP by at most 30% to stay.

Both builds came from the same sources with the script's own publish arguments, SDK 9.0.321
and runtime 8.0.34. After one discarded warm-up per build, seven pairs of new processes
alternated the order. Every pair agreed on the direction of each time and memory change below.
Medians and ranges:

| Measurement | IL only | ReadyToRun | Change |
| --- | ---: | ---: | ---: |
| Process creation to end of hidden initialization | 587 ms (576–653) | 464 ms (435–486) | −20.8% |
| First request for Home and its layout | 224 ms (216–265) | 142 ms (139–151) | −36.7% |
| JIT time until the end of initialization | 248 ms (242–265) | 89 ms (88–94) | −64.0% |
| Methods compiled by the JIT until then | 3,284 | 1,224 | −62.7% |
| Private memory before opening Home | 95.9 MiB (94.7–97.1) | 102.3 MiB (101.2–103.2) | +6.7% |
| Private memory after layout | 120.8 MiB (119.3–121.9) | 126.4 MiB (125.1–127.4) | +4.6% |
| Published folder | 173 MB | 222 MB | +28% |
| Portable ZIP | 70.3 MB | 85.3 MB | +21.3% |

Two thirds of the added size is `Microsoft.Windows.SDK.NET.dll`. The 466 file names are the same
in both packages and the embedded WinUI manifest check passed. SDK 8.0.428, the line used by the
release workflow, produced a ZIP of the same size. It was not timed. Inno Setup was not available:
compressing the folders with LZMA suggests an installer of about 58 MB instead of 48 MB.
Visible first frame, cold disk starts and the installed package still need a manual check.

### Empty XInput slots

An empty slot took about 11–13 µs per read on this PC. Guide gestures asked all four slots every
20 ms on the UI thread and the controller mouse every 8 ms. `XInputSlots` now asks an empty slot
once a second and reads a connected pad on every poll. The polling intervals and gesture timing
are unchanged. A newly connected Xbox pad can take up to a second longer to be noticed.

Four hidden processes ran side by side, one per build and mode, with no controller connected.
After eight seconds to settle, each took three 15-second samples. A second round started them in
reverse order. Cycles cover the whole process, including its idle window. The mouse copies could
not send input. Medians and ranges of six samples:

| Million process cycles/s | Every slot, every poll | Empty slots once a second | Change |
| --- | ---: | ---: | ---: |
| Guide gestures, 20 ms | 40.99 (39.54–44.37) | 28.48 (27.79–29.10) | −30.5% |
| Controller mouse, 8 ms | 49.30 (48.35–55.03) | 14.48 (13.91–16.07) | −70.6% |

Median CPU time fell from 1.25% to 0.73% and from 1.25% to 0.31% of one logical core. Those
samples move in steps of 15.6 ms and their ranges are wide, so compare the cycles. Four connected
XInput pads would save nothing. Real pads, reconnection and game FPS were not measured.

## Controller polling and Steam shortcuts — unreleased

Controller ownership indexes the existing sample list instead of boxing an interface
enumerator on each poll. The sign-in reader reuses a projection buffer instead of a
LINQ iterator, array and predicate closure per frame. Steam lookup caches a parsed
shortcut or a missing ID for an immutable VDF snapshot. Executable availability is
resolved separately: a missing EXE can still appear later. File changes reset the lookup.

Compare baseline `a01f910` and the refactored functions on Windows x64, .NET SDK
8.0.428, runtime 8.0.34, Release, with tiered compilation disabled in both variants.
Three pairs of fresh processes alternate which variant runs first. Each process
warms each scenario, then measures seven batches: 100,000 calls for pointer ownership,
50,000 for sign-in gestures and 1,000 for a binary VDF with 20 synthetic shortcuts.
This gives 21 samples per variant and scenario. Input lists and initial buffer
growth precede timing; collections run before each batch, outside the timed interval.

| Operation, two controller samples | Managed B/call before → after | Median ns/call before → after | Observed ns range before / after |
| --- | ---: | ---: | --- |
| Neutral pointer ownership | 80 → 0 | 76.26 → 36.58 | 68.45–93.63 / 35.78–37.34 |
| Owned pointer movement | 80 → 0 | 57.69 → 24.68 | 54.02–88.46 / 23.71–29.35 |
| Sign-in gesture | 528 → 0 | 175.78 → 107.71 | 170.91–229.77 / 104.30–115.60 |

A repeated lookup for a missing ID in the 20-entry VDF used 110,272 managed bytes
per call before, and zero after warming the lookup. The parser's median time was
31.80 µs; the cached lookup alone measured 2.5 ns. A present entry used 110,320 bytes
before and zero when cached. These figures exclude file checks, registry access,
process validation and path resolution. The previous native reader already cached
a successfully resolved profile; the change saves repeated parsing while the
selected ID is missing or its executable remains unavailable.

All six processes produced the same digest (`E8414C0CB7CF1402`) for a seeded trace of
20,000 frames with four sources, reconnects, neutral states, motion and button
combinations. Eleven new regression cases cover allocations, snapshot and ID changes,
reset and a missing executable appearing later. Allocation guards require a zero-byte
steady window across repeated batches to exclude one-time test-host or tiered-JIT
initialization. All 21 standalone batches per scenario reported zero bytes after.

The [measurement summary](benchmarks/controller-polling.json) records the ranges.
These are function measurements, separate from the installed application. Native
HID, Windows input, UI, whole-process CPU/memory and game FPS were not measured.
Polling intervals and gesture timing are unchanged by this refactor.

## Console Mode 1.7.4 — quick settings

Opening the panel used to build every resolution and audio row, then discard
the rows after checking the length of each list. The quick check now stops at
the first usable GDI mode and active audio endpoint. The picker still reads
fresh device data and exact refresh rates. A session checks RTSS once per
refresh on a worker thread. Preview skips this check. Launching the helper
still verifies the file independently.

On Windows x64, compare `82d3193` and `64a5d2c` in four pairs of fresh .NET
8.0.428 Release processes. Alternate which build runs first. Use an isolated
profile, a hidden WinUI host, a simulated session, the same primary screen,
and read-only Windows display and audio queries. The picker returned 117 modes
and four audio outputs on both builds. A stand-in executable represented an
installed RTSS. The file check read the real verified helper without running it.

For each process, warm up five times and time 40 runs of the quick check alone.
Then warm up five openings and time 40 more, from creating the menu view until
both its session values and quick options are ready. Dismiss the view and wait
35 ms between openings, outside the timed interval. The table uses 160 samples
per build and scenario. The 95th percentile uses the nearest rank.

| Measurement | Before | 1.7.4 |
| --- | ---: | ---: |
| Quick check, median / 95th percentile | 35.88 / 52.30 ms | 6.22 / 8.64 ms |
| Hidden menu, median / 95th percentile | 49.62 / 97.57 ms | 30.44 / 52.32 ms |
| Unused picker rows across 160 openings | 19,360 | 0 |
| Full DXGI mode scans across 160 openings | 160 | 0 |
| Helper checks on the UI thread across 160 openings | 637 | 0 |
| Helper checks on a worker across 160 openings | 0 | 160 |

Across each batch of 40 openings, median process CPU time fell from 3.92 to
2.65 seconds. After closing the host and waiting eight seconds, median private
memory was 151.95 and 142.65 MiB respectively. Median working set was 208.45
and 196.75 MiB. Median handle counts were 1,050 and 1,035. Sampling and garbage
collection affect these figures. In particular, private memory grew by a
median of 14.2 and 16.65 MiB during the opening loop itself.

The harness used the same extra binding observer in each process. It also
checked late reads after closing the menu, a missing display, missing audio
restore data, an invalid or replaced helper, the counter without a limiter,
and controller and battery hints in seven languages. All 26 checks passed in
each new process. The measurements exclude shortcut detection, foreground
activation, animation, actual TV switching and game frame time. See the
[hardware checklist](TESTING.md) for the remaining checks.

## Scope

This optimization reuses controller buffers, shares display mode enumeration within a refresh,
and defers optional startup work. The navigation (30 ms), legacy shortcut hold (100 ms), Guide
gesture (20 ms) and controller mouse (8 ms) intervals are unchanged by the performance refactors.
Display recovery and launcher readiness still run before
starting a session.

## Deterministic checks

The launch icon check compared the box filter in `5dbfe58` with the row-based version
in a separate .NET 8.0.428 Release process on Windows x64. With seed 630, all 1,000
random source and target size pairs produced byte-identical BGRA output. For a
256 × 256 source, each of three rounds used ten warm-ups then 50 calls. The table
shows managed bytes per call on the measuring thread. The last column rents the
input to the bitmap copy and copies into a preallocated destination. WinUI bitmap
creation, the first pool rent, native allocations and game frame time are outside it.

| Target pixels | Previous filter | Row filter with new output | Row filter with pooled output |
| --- | ---: | ---: | ---: |
| 73 × 73 | 619,384 | 21,344 | 0 |
| 146 × 146 | 1,281,344 | 85,288 | 0 |

The custom launcher asks Windows for [limited query and synchronization rights](https://learn.microsoft.com/en-us/windows/win32/procthread/process-security-and-access-rights).
The [zero-time process wait](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-waitforsingleobject)
returns immediately. A protected process can still keep the session open by name.

| Path | Previous work | Current work | Evidence |
| --- | --- | --- | --- |
| Custom app during play | Look up processes by name on every tick and again for the main window | Retain a read-only handle for the verified process until it exits. Back off after eight unsuccessful window probes | 10,000 simulated observations of a live instance need one name lookup. A Windows test observes an isolated helper before and after it exits |
| Missing launcher child | Repeat full process tree snapshots while waiting | Up to six attempts, and no new tree searches once the initial 90 s wait expires. A late named app can still be detected | A simulated hour of misses at 1.5 s intervals makes six tree queries. Ambiguous siblings and a reused parent PID are rejected |
| Steam cover collage | Check every installed game's cover before shuffling | Draw distinct IDs at random and stop probing files when the collage is full. Publish one list to WinUI | With 10,000 distinct IDs and every cover available, the test needs 48 cover checks for 48 positions. Missing artwork may require checking every ID. No disk latency was measured |
| Steam game name | Read all of the library index and each manifest into memory | Try the registry and primary manifest first. Limit the library index to 2 MiB, each manifest to 256 KiB and other library entries to 64 | Tests use temporary libraries with Unicode names, invalid UTF-8, unavailable, oversized and truncated files |
| HID shortcut match | Copy each reader's device dictionary per check | Reuse a list of active device states filled under the reader locks | Separate devices cannot complete a chord or hand off a partial hold |
| HID centre button | Allocate usage and button arrays on every input report | Reuse a buffer per reader and copy individual diagnostic snapshots on demand | 10,000 warmed state updates allocated 0 managed bytes. Native parsing and diagnostic snapshots are outside this test |
| Global controller shortcuts | Up to four timers, each reading all four XInput slots every 100 ms | One 100 ms timer and one shared sample per device. The separate HID Home reader only runs for a Guide-only shortcut or explicit capture/diagnostics | With four shortcuts and idle pads, 100 simulated ticks use 400 slot reads instead of 1,600. The warmed sampling loop with HID and XInput allocates 0 bytes in 10,000 ticks |
| Menu navigation | Allocate held state, raw input arrays and scratch sets per sample | Reuse a sampler workspace; replace device arrays when counts change; evict disconnected devices | Windows build and existing mapping/shortcut tests; reconnect checks in TESTING.md |
| Clocks | Refresh the session header once per second and the home clock every 15 s, including in the tray | Schedule the next change of the displayed minute. Pause the home clock and tour on deactivation | A five-minute simulation with a 25 s offset schedules 10 session updates instead of 300. The active home clock needs five updates and the hidden one needs none |
| Sony controller mouse | Copy stick list and button dictionary per sample | Read strongest sticks and button under one lock | Source path review; physical mouse/gesture checks in TESTING.md |
| Paused controller mouse | Wake the worker every 8 ms to check for resume | Wait for a state change without a timer while the menu owns the pad. Keep the 8 ms interval in active use | Sampler tests cover interrupted reads, drag release, a held button on resume and stopping while paused |
| DualSense and DualShock 4 input | Lock and write both dictionaries on each HID report | Compare the four raw axes and button mask per stream. Publish only changed fields. Battery samples still publish independently | After warm-up, 10,000 identical input samples produced zero button or axis updates and zero managed bytes in the comparison loop. Tests cover each axis, button edges and reconnects in five USB and Bluetooth layouts |
| Mouse injection | Allocate one input array per SendInput call | Reuse one array per worker thread | Source path review; native interaction requires manual validation |
| Active display modes | Enumerate for maximum dimensions and again for the picker | Share one raw mode array per monitor per refresh | Both paths use MonitorService.ReadRawModes; explicit refresh clears both caches |
| Desktop backup and readiness | Repeatedly list supported modes and read orientation separately | Capture the current mode including orientation, primary and coordinates together. Enumerate supported modes only for the settings picker | DesktopSnapshot tests cover incomplete inventories, negative offsets and exact mode reuse. Switching latency needs a physical display |
| Primary display ready at start | Request primary twice and wait a fixed 400 ms and 500 ms | Check the selected device, current mode, primary and bounds in one pass. Retry only when needed. Refresh the offline picker for a newly attached TV alone | GameScreenReadiness tests use zero writes and zero delays for an already active 4K primary. A failed primary change is polled for up to five seconds excluding driver time. Actual end-to-end startup time still needs measurement |
| Persisted display modes | Read JSON twice and write once per monitor | Load once, batch changed monitors into one atomic write; unchanged modes do not write | Cache tests cover counts, old JSON shape, missing refresh rate, errors and invalidation during a batch |
| Controller wake query | Start PowerShell during initialization | Query on entry to System → Controller and after enabling; share an in-flight query | Startup/UI smoke checks; adapter enablement remains manual |
| Controller UI in the background | Read batteries every 30 s even when idle in the tray and keep an open controller test sampling at 50 ms | Pause the live test outside the active window. Poll batteries only during a session, in the active window or in the session menu. Refresh controller hints on activation and device events | ControllerActivity tests cover the tray, game, menu preview and test visibility. Low-battery warnings still require a physical pad |
| HID discovery | Three independent enumerations for Sony, Home and battery readers | Share metadata for two seconds and reuse present descriptors for up to one minute. Device changes invalidate immediately. Recheck identity on the read handle | An isolated read-only check on Windows x64 found 22 collections. 10,000 cached reads allocated 0 managed bytes. A scan after 2.2 s reused the same descriptors, explicit invalidation obtained new ones |
| Background art | Read selected background during hidden startup | Load on first visible main UI, share duplicate requests and reject stale mode/path results | Startup/UI smoke checks; rapid image switching checklist |
| Local control | Read settings and poll the UI every 500 ms while waiting | Await the same UI operation as the tray and use the loaded mode | Separate Windows test pipes cover idle clients, eight simultaneous calls and shutdown |
| Playnite while playing | Query the process and look for another window on every hidden tick | Check the window owner every tick and search for replacements on hiding, after 30 seconds or immediately if ownership changes | Two process lookups in a simulated minute with a valid hidden window and 2 s ticks. A visible, valid window needs none |
| Audio while waiting for HDMI | A fixed missing output triggers a full device lookup on every tick, in addition to the initial target and baseline reads | Reuse the pre-wake backup for detection. Check immediately, then no more often than every 3 s for the first 10 s and every 8 s afterwards | With 4 s ticks, a fixed unavailable target requires 9 probes during the first minute and 8 during the second. A successful choice stops the watch |
| Volume keys | Independent worker per press and separate COM activations to set volume and unmute | One on-demand worker coalesces pending requests per endpoint. Volume and mute use the same COM object | With a blocked first write, 75 queued steps and a final mute result in two writes in total. Five read-only Windows samples returned consistent volume and mute. Device writes were simulated |
| Download progress | Post a notification per network read | Post at most one update per percentage point | A simulated response in 10,000 single-byte fragments produces 100 updates, including verification |
| Diagnostics log | Read the entire file into a list and then select the last 50 lines | Read the last 64 KiB with one boundary byte, retaining at most 50 complete lines | File tests cover long UTF-8 lines, rotation and a concurrent reader |
| Window switcher | One task per icon and a full window list after a close request or when checking a foreground game | At most two in-flight icon requests per open menu, cancel pending work on close and recheck a single window for each action | Tests simulate recycled window handles, process IDs and title changes. Shell latency and icon memory require a desktop run |

The switcher rechecks the process and window identity as late as possible.
Windows can recycle window handles, so a separate existence check cannot
guarantee the next call acts on the same window. See [IsWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-iswindow)
and [GetProcessTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocesstimes).
The list reads creation time and the executable path through one limited-access handle.

The allocation figures cover the individual operations shown above. The full controller
poll and the application can still allocate memory.

The allocation tests run in an xUnit collection with parallelization disabled.
One full Debug run had reported 7,592 bytes in the shortcut test. Eight
isolated repetitions and a full retry with the same code measured zero.
The source of the outlier was not established. The test still requires zero
bytes and now checks 2,000 completed holds over 10,000 samples after warmup.

## Display mode preflight on Windows

The verified primary and its bounds are reused at launch. Steam, Playnite
and custom launchers no longer add a fixed 400 ms pause. Simulations of
desktop disconnection observed 0, 250 or 500 ms of settling waits depending
on how soon Windows reported the target outputs inactive. The independent
primary, resolution and confirmation checks still run. DDC/CI retains its
own delay because a panel's power state is separate from the Windows layout.
Restore also checks the actual layout before sleeping. End-to-end startup and
restoration time still need hardware measurements.

The mode picker keys its persistent list by monitor identity. A device path
or a hardware ID with serial number can supply that identity when the driver
key is unavailable. Lists that only have a Windows display number cannot be
attributed safely after renumbering. The next live read repopulates them.
At HDMI wake the app saves numeric modes without formatting any UI labels.

An isolated read-only probe on Windows x64, Release, .NET SDK 8.0.428 compared
`NativeWindows.EnumerateDisplayModes` from `fb8d8cc` with numeric deduplication
and removal of unused strings. The two monitors returned the same 117 and 69
modes, in the same order, including bit depths. Current mode and orientation
also matched. Each of three alternating pairs measured 30 enumerations of
both displays after five warmups. Median managed bytes per batch from
`GC.GetAllocatedBytesForCurrentThread` fell from 2,956,080 to 1,412,640.
The measurement excludes the WinUI picker, native allocations and game FPS.

An isolated Windows x64 Release probe called the same native mode helper
with only the test flag described by [Microsoft for ChangeDisplaySettingsExW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-changedisplaysettingsexw).
It checked the two active displays at their existing 1920 × 1080 modes,
240 Hz and 75 Hz. Both tests returned zero and the subsequent reads matched
the initial resolutions, rates and orientations. No mode was applied.
Switching, HDMI negotiation at 4K, HDR and VRR require separate hardware checks.

On Windows x64, a separate read-only process using the application's PerMonitorV2
manifest compared the CCD position and current display mode with GDI monitor
bounds. Five passes over the two active monitors matched in all ten comparisons.
The tests also simulate a rotated display at negative coordinates, a reused
number, clones, disconnection and a transient disagreement between the two APIs.
No launcher was moved and no hardware layout was changed by this check.

## Low resource mode

The optional setting releases the references to inactive Home images during a
session. Pending cover and icon jobs cannot repopulate them after deactivation.
WinUI and Windows can retain their own caches. Record private bytes, working
set and return-to-Home latency with the same images to measure the actual effect.

The one-minute schedule test counts 20 hardware samples instead of 60 with
zero sampling overhead, starting at second one in both cases. The timer waits
after each sample, so real counts also depend on sampling time. Only styles
showing hardware data start this worker. RTSS renders FPS and frame time itself.
Battery polling switches from 30 to 60 seconds when both menus are inactive
during a session. Opening a menu requests a fresh reading. Connection events
and controller shortcuts stay independent of these timers.

## GPU counter aggregation (unreleased)

A Windows x64 Release probe on .NET SDK 8.0.428 used 200 generated engine
names with distinct PIDs, one adapter and four nodes. One node totaled 50%
usage, the others 5%. After ten warmups, each of three batches aggregated
the same input 100 times. The summed result stayed at 5,000 in every batch.
`GC.GetAllocatedBytesForCurrentThread` measured 23,958,400 bytes per batch
before and 117,600 after switching from regular expressions and string
grouping to numeric keys. This includes constructing a new accumulator per
call. A separate unit test reuses it and checks 10,000 warmed updates.

### Hardware samples on Windows

The read-only probe built `HardwareMonitor` and its dependencies from
`635d0a1` and the working tree with the same Release SDK. Each new process
constructed one detailed monitor, waited one second before each of six
calls to `Sample()`, and discarded the first sample. The four runs used
the original, updated, updated and original implementations, in that order.
The thread allocation counter surrounded each call, excluding console output.

| Detailed sample | Median managed bytes per call | Range over ten warmed calls |
| --- | ---: | ---: |
| Original | 831,560 | 831,560–831,768 |
| Updated | 296 | 296–296 |

Both versions returned CPU and GPU usage and clocks, GPU temperature, VRAM and
RAM on this machine. A separate check returned only RAM, only CPU usage, only
GPU temperature and the three compact fields for their respective layouts.
The first call still allocates the reusable buffers. The number of active GPU
engines varies. These measurements exclude text layout, native allocations,
RTSS rendering and game FPS.

The reader follows the Windows [PDH buffer contract](https://learn.microsoft.com/en-us/windows/win32/api/pdh/nf-pdh-pdhgetformattedcounterarrayw)
and accepts both successful [sample status codes](https://learn.microsoft.com/en-us/windows/win32/perfctrs/checking-pdh-interface-return-values).
Tests cover short buffers, invalid offsets, incomplete strings and every combination
of the seven hardware fields.

## Process checks (unreleased)

The Steam presence check used to query both process names, concatenate the results and
dispose each object. It now checks the second name only when the first is absent.
For an isolated Windows x64 check with .NET SDK 8.0.428, Release, use the test host's
own process name first and an absent name second. Warm up each implementation 12 times,
then alternate three batches of 100 successful checks. Use `Stopwatch` and
`GC.GetAllocatedBytesForCurrentThread` around the synchronous loop.

| 100 checks | Elapsed time in ms | Managed bytes per batch |
| --- | --- | ---: |
| Previous | 462.046, 446.729, 470.014 | 556,800 |
| Current | 235.257, 218.798, 219.784 | 323,200 |

This measures a first-name hit on this machine. A missing first process still requires a
second lookup. In-game FPS and whole-app memory use require separate measurements.

## RTSS polling check (unreleased)

The optional counter now starts alongside launcher preparation. The previous path could spend
1.5 seconds waiting for RTSS and another nine 300 ms intervals waiting for shared memory before
reaching the launcher. These are configured waits, not a measured launch speedup. Applying a
requested global FPS limit still waits for RTSS and saves the original limiter settings first.
The first counter uses a snapshot of its layout. Changing styles or restoring the desktop wakes
pending retries and prevents an old request from writing into the next session.

A Windows x64 Release microbenchmark with .NET SDK 8.0.428 used a synthetic
RTSS v2.14 buffer with eight 4,608-byte slots. Slot zero belonged to
`MSIAfterburner` and contained no text. After 10,000 warm-up calls, each of
three runs of 100,000 calls allocated 4,000,000 bytes for the old owner check
(`SequenceEqual([.. owner, (byte)0])`) and zero bytes for the new poll including
layout validation. Allocation counts use `GC.GetAllocatedBytesForCurrentThread`.
The new poll does more validation per call. This comparison concerns allocations
only. The regression test is `RtssSharedMemoryTests.Warmed_polling_does_not_allocate_per_check`.

The worker now requests 4 ms between checks while Afterburner owns the slot
and 100 ms while it does not, up from 1 ms in both cases. Actual scheduling,
overlay visibility and game FPS need the hardware checks in [TESTING.md](TESTING.md).

## Repeatable process sampling

Run the same Release configuration, controller connection, display topology and foreground
application for both versions. Wait 20 seconds after startup, then take three 10-second samples.
Do not compile, install or run tests concurrently with these samples. For Menu, show the window
and wait another five seconds before sampling. The script does not change application settings.

```powershell
.\build\Measure-ConsoleMode.ps1 -TargetProcessId 1234 -Scenario Tray -Samples 3 -Seconds 10 -OutputPath tray.json
```

Supported labels: Tray, Menu, Game, ControllerMouse. CPU is expressed as a percentage of one
logical core, not the whole machine. Private memory and working set measure the process, not
allocations per input poll. Use a managed/native profiler for allocation rates, native call counts
and menu frame latency. Record first-show and subsequent-show latency separately.

Game foreground, actual controller movement, HDMI/HDR changes and wake from standby require
the physical checks in [TESTING.md](TESTING.md). Unchecked cases must not be reported as passed.

## Local verification: samsung.9

Runtime packages were built from `18fbb25561783af57d644cb5e51c33405a9be211` on Windows x64.
The full suite passed 944 tests; the optional Windows settings helper passed 12 tests with
mocked writes. The Windows build completed with no warnings or errors. Both package variants
passed the embedded WinUI manifest gate.

Portable startup with a covers background and `--tray` recorded zero child PowerShell starts,
zero background loads and no controller diagnostic listing before showing the window. Opening
the window loaded 48 covers. Entering controller settings started one PowerShell query and
the status left its checking state. No adapter enablement was attempted.

The inactive installed app was upgraded from samsung.8 to samsung.9. Its configuration hash,
EnableLUA and Private/Public firewall protection/notification settings were unchanged. The
optional installer helper did not run, no restart was requested, and the protocol registration
was restored to the installed EXE. The existing display-mode cache retained its samsung.8
write timestamp across two samsung.9 launches.

Process measurements below are medians of three 10-second samples on the same PC. The installed
profile used the existing configuration, 20 seconds of startup settling and five seconds after
showing the menu. A second comparison used both portable versions with identical fresh test
settings (background auto, updates and auto-start disabled), 30 seconds of startup settling and
ten seconds after showing the menu. No builds, installations or unit tests ran during sampling.

| Profile | Version | Tray CPU, one core | Menu CPU, one core | Tray private MB | Menu private MB |
| --- | --- | ---: | ---: | ---: | ---: |
| Existing installed settings | samsung.8 | 0.78% | 1.25% | 126.3 | 128.0 |
| Existing installed settings | samsung.9 | 0.62% | 3.59% | 124.4 | 129.6 |
| Identical portable test settings | samsung.8 | 0.78% | 5.00% | 125.0 | 132.3 |
| Identical portable test settings | samsung.9 | 0.31% | 1.41% | 124.1 | 127.9 |

CPU results varied substantially between runs: an additional installed samsung.9 menu sample
had a 2.03% median. The reversal between the installed and portable menu comparisons prevents
a general CPU speedup claim. The allocation and cache-operation tests provide firmer evidence
for the specific changes. Whole-process allocation rate, native-call trace counts, menu frame
latency, game foreground and controller-mouse performance remain unmeasured; no FPS gain is claimed.

After both portable comparisons, the installed samsung.9 was restarted in the tray. Its protocol
registration and unchanged configuration/security settings were checked again.

Package SHA-256:

```text
ee304c0eef3ec145d25ec097c42a1ae4e92eebe65fcdb48f07f8d9e4f35a94d2  ConsoleMode-Portable-x64.exe
136c9c2a19dc73713c5079d760db4a5a3d879cb3bd0f2de00fbd0b7e5fc9f06f  ConsoleMode-Setup-x64.exe
```

## Hidden startup and first Home layout, 2026-12-14

Two isolated Windows x64 Release builds compared commit `8d5a225` with deferred Home creation.
Each had one warm-up, then seven new processes per build, reversing the launch order every round.
Both used the same portable settings, three detected displays, six audio outputs and four launcher
tiles. The instrumented entry point ran the real data initialization, controller warm-up, window
constructor and `InitializeAsync`. It skipped single-instance messaging, protocol and tray registration,
updates and external control services. No user settings, display modes or running installation changed.

| Median | Eager Home | Deferred Home |
| --- | ---: | ---: |
| From entry to window construction completed | 306 ms | 184 ms |
| From entry to initialization completed | 664 ms | 446 ms |
| Private memory before opening Home | 121.38 MiB | 96.04 MiB |
| Working set before opening Home | 180.70 MiB | 143.66 MiB |
| Managed allocations up to that point | 9.14 MiB | 4.05 MiB |
| Process handles before opening Home | 1,239 | 1,142 |
| Additional time to request and lay out Home | 0 ms | 245 ms |
| Private memory after layout | 121.38 MiB | 121.16 MiB |

Memory was sampled 1.5 seconds after initialization and 600 ms after layout. Both builds loaded
one Home instance, reused it on a second request and produced a 1358 × 1080 layout in the hidden
test window. The deferred version shifts work to the first request (231–256 ms in these runs).
The eager version had already built the view when that measurement started. The window stayed
hidden throughout. Visible first-frame latency, full process startup and in-game FPS require
separate measurements.

## Session audio reads, 2026-12-14

The TV watcher and the session picker ask Core Audio for active outputs. The settings page
still includes offline devices. In a read-only Windows x64 check, both paths agreed on all
four active outputs out of six and on the default endpoint. Filtering the list alone made
little difference to timing on this PC.

The volume row now reads the default endpoint directly, including its name, native ID,
level and mute state. With two warm-ups and 15 timed calls per implementation in separate
PowerShell processes, the median fell from 4.306 ms (enumerate active outputs and reopen the
default by ID) to 2.178 ms (one default endpoint). A separate 500-read run matched the
default device on every call. Process handle counts after each 100 reads and a collection
were 524, 524, 524, 524 and 524. This measures the audio read alone. No physical output,
mute or volume changes were performed.

## Device discovery, 2026-12-14

After recovery finishes, one additional worker reads audio, Playnite and RTSS while the
original worker reads displays and migrates monitor references. Both paths finish before
the view model is applied. The comparison used the hidden startup method above, with the
verified RTSS helper included in both builds. Fifteen pairs of new processes were run in
alternating order after one warm-up per build, starting from commit `454175c`.

| Median | Sequential probes | Concurrent probes |
| --- | ---: | ---: |
| Initialization after constructing the window | 274 ms | 223 ms |
| Entry through hidden initialization | 471 ms | 430 ms |
| First deferred Home request and layout | 262 ms | 273 ms |
| Private memory before opening Home | 96.79 MiB | 96.51 MiB |
| Process handles before opening Home | 1,143 | 1,148 |

All runs reported three displays, six audio outputs and four tiles. Measurements cover
one Windows PC. The two startup experiments had different baselines and their timing
deltas should not be added together.

## Combined comparison with 1.7.2, 2026-12-14

The same hidden WinUI harness compared the full 1.7.2 source (`7850f7f`) with the local
1.7.3 candidate. Each x64 Release build used the verified helper, a fresh portable data
folder, Polish settings, sounds off, setup completed and automatic update checks off.
The installed app stayed open. After discarding one warm-up per build, the harness ran
11 pairs of new processes, alternating order. All 11 pairs showed a shorter time to
initialization and lower private memory before opening Home.

| Median | 1.7.2 | 1.7.3 |
| --- | ---: | ---: |
| Process creation to end of hidden initialization | 854 ms | 603 ms |
| WinUI launch callback to end of initialization | 644 ms | 394 ms |
| Private memory before opening Home | 120.52 MiB | 96.05 MiB |
| Working set before opening Home | 180.87 MiB | 144.01 MiB |
| Managed allocations before opening Home | 9.23 MiB | 4.09 MiB |
| Process handles before opening Home | 1,229 | 1,126 |
| First request to obtain Home and complete layout | 0 ms | 231 ms |
| Private memory after layout | 120.57 MiB | 120.94 MiB |
| Working set after layout | 180.95 MiB | 182.02 MiB |

Process time starts at the Windows process creation timestamp. The callback interval uses
a stopwatch. Both end when `InitializeAsync` returns. The test omits the tray icon, protocol
registration, activation handling and external control services. The first Home request
in 1.7.2 reused the page created during startup. The 1.7.3 request built it on demand
in 221–254 ms. After Home opened, memory use was similar. These measurements do not
predict frame rates, visible startup time, or the costs of unpacking the portable executable.

The two settings files had identical hashes. Both builds reported three display entries,
four audio outputs, four launcher tiles and the same RTSS version before and after a refresh.
Separate x86 and x64 checks exercised both eager creation with
a silent intro and deferred creation. The hidden root was arranged at 1280 × 720, 1920 × 1080,
2560 × 1440, 3840 × 2160 and back to 1920 × 1080. The page stayed attached and had nonzero
dimensions. Physical TV readability and DPI changes remain manual checks.

## Repeated settings checks, 2026-12-15

The hidden Windows probe ran 45 rounds per architecture, switching among all seven languages,
alternating layout requests for 1920 × 1080 and 3840 × 2160 and refreshing RTSS on every switch.
Each process completed 315 changes with the original Home instance, four launcher tiles and
the expected localized status for the installed RTSS. Each round included a managed collection.

| Resource | x64 at 7 / 315 changes | x86 at 7 / 315 changes |
| --- | ---: | ---: |
| Handles | 1,265 / 1,269 | 1,256 / 1,253 |
| GDI objects | 73 / 73 | 71 / 71 |
| USER objects | 42 / 43 | 42 / 42 |
| Private memory | 132.00 / 130.83 MiB | 85.57 / 88.60 MiB |

These are observations from two short runs. They do not rule out a leak in a longer session.
The controller allocation test uses the same nonparallel xUnit collection as the other
allocation checks and warms the duplicate comparison branch before counting bytes.

## RTSS contention and unavailable slots, 2026-12-15

A Windows x64 probe invoked the Release assembly on a synthetic RTSS 2.14 byte buffer.
It acquired a slot, held the busy bit for five consecutive writes, verified that each failed
write left the entire buffer unchanged, then released the bit and verified a successful write.
With the earlier 200 sleep calls, the median failed write took 393.87 ms. With a 16 ms elapsed
time budget, the median was 16.60 ms. A scheduler tick can extend the observed wait beyond
the requested budget. Clearing the slot gets a separate 200 ms budget.

After two consecutive failed statistics writes, Console Mode releases the hardware counters.
The next probe uses the initial overlay text. It reopens the counters only after a successful
write. Repeated failures double the wait up to ten seconds. With simulated time and 60 seconds
of failures, the normal mode performed two hardware samples and eight slot probes. Low resource
mode performed two samples and six probes. FPS and frame time are rendered by RTSS itself.
Neither test changed a running RTSS instance or measured game performance.

## Empty display list and startup comparison, 2026-12-15

On this PC, Windows returned success with zero paths for both CCD queries while the
sign-in screen was present. A later read after unlocking returned two active paths.
Four isolated WinUI launches across x86 and x64 then found three displays in total,
including the inactive display. RTSS 7.3.5.28314 was visible before and after a refresh.

To test the transition independently of Windows timing, a second harness supplied
an empty list followed by a desk monitor and a TV. It replaced game launches with a
counter. On both architectures it checked a shortcut alone, a shortcut during window
activation, an unrelated warning, a recovered configuration and a missing saved TV.
Each scenario made one additional display query. Only the first two reached the
launch request, once each. The settings file stayed unchanged. One separate check
of hidden window state failed around the unlock. All four repeats after unlocking
passed. The lock and unlock transition still needs a physical tray test.

The final x64 comparison used the same hidden WinUI procedure as on December 14.
Each version used its own isolated portable folder. After a warm-up per version,
11 alternating pairs of processes saw the same three displays, four launcher tiles
and RTSS. Hidden initialization finished sooner in 1.7.3 in all 11 pairs.

| Median | 1.7.2 | 1.7.3 |
| --- | ---: | ---: |
| Process creation to end of hidden initialization | 1,092 ms | 832 ms |
| WinUI launch callback to end of initialization | 677 ms | 488 ms |
| Private memory before opening Home | 123.87 MiB | 98.85 MiB |
| Working set before opening Home | 185.85 MiB | 149.62 MiB |
| Managed allocations before opening Home | 9.15 MiB | 4.10 MiB |
| Handles before opening Home | 1,244 | 1,152 |
| First request to obtain Home and complete layout | 0 ms | 267 ms |
| Private memory after layout | 123.90 MiB | 123.79 MiB |
| Working set after layout | 185.93 MiB | 187.92 MiB |

The median hidden startup time fell by about 24%. The first request for Home took
260–288 ms on 1.7.3. Once the view existed, the memory difference was small. The two
days had different system loads. Compare versions within each run. These figures
do not measure physical TV switching, frame time or FPS.

## Controller library and session menu, 2026-12-16

> Historical measurements. The December 21 navigation change retired the game grid and its artwork cache. To check the current interface, use the three main tabs, settings search, profile editor and history in [the test checklist](TESTING.md).

The comparisons below are local Windows measurements. Builds used SDK 8.0.428,
Release x64 and self-contained WinUI 3. Windows 11 Pro build 26300 ran on an
i9-11900K with 16 logical processors, RTX 3060 and UHD 750. The initial layout
had two active 1080p displays and a saved offline Samsung. Each startup saw
four launcher tiles. The measurements exclude installer overhead and extraction
of the single EXE.

### Method

- Build each revision in a separate portable directory. In the **test copies only**,
  replace the launch callback with the same measurement code and expose the existing
  method that obtains Home. Start each process with its window hidden. Use the same
  prewritten, version 2 Polish settings with setup and tours complete, default launcher,
  updates, sound and intro disabled. Keep installation data, single-instance
  signals, protocol registration, actual tray icon, control pipe and focus out of
  the test. Retain the real WinUI window, engine, startup recovery check, display
  and audio reads.
- Discard one warm-up per revision and alternate pair order. Each cold application
  start uses a fresh process. Windows file caches remain warm. Measure from process
  creation to completion of `InitializeAsync`. Take process samples 1.5 s later.
  Request a 1920 × 1080 layout, then wait 400 ms and sample again. In the hidden
  default window, Home's scaling host reported 1358 × 1080 design units in both builds.
- Resolve a preview target from the active primary, construct and lay out a new
  session menu and read its HDR and default volume. The combined interval starts
  before target lookup. Initialize XAML bindings explicitly on both sides of each
  comparison. The timing excludes activation, animation, rendering
  and controller focus. Use separate builds to exercise library pages and dialogs.
  Including these checks inside just one launch callback measurably changed JIT and
  memory costs even on runs that skipped the UI checks. Those preliminary pairs
  are excluded.
- Use real Windows input backends. Sample the dispatcher without an action handler,
  a key log or simulated input. Record the intervals between callbacks without
  changing the controller timer. The longer runs also time the work within each
  callback. The navigation section below gives both sampling durations.
- CPU is process time divided by wall time as a percentage of one logical CPU.
  Private bytes and working set are distinct Windows counters. Cumulative managed
  allocation includes temporary objects. It does not show how much memory survived
  a collection. Tables give the median and the observed minimum–maximum. Serial
  windows in the same process are correlated.

### Fresh process and hidden menu, 12 pairs

| Measurement | Before (`84a2f3f`) | Final application code (`1cc7f37`) |
| --- | ---: | ---: |
| Process to ready, ms | 528.4 (520.5–1219.2) | 538.9 (533.5–860.7) |
| Launch callback to ready, ms | 333 (327–1028) | 343 (340–576) |
| Private memory before Home, MiB | 96.50 (94.91–97.34) | 94.95 (93.96–96.88) |
| Working set before Home, MiB | 145.36 (144.81–149.07) | 145.11 (144.43–146.50) |
| Managed allocation before Home, MiB | 4.05 (4.01–4.08) | 3.29 (3.26–3.34) |
| First Home layout, ms | 199.0 (196.0–220.0) | 207.0 (204.0–217.0) |
| Private memory after Home, MiB | 120.60 (119.55–121.91) | 119.66 (118.45–121.70) |
| Working set after Home, MiB | 182.81 (182.45–184.79) | 183.29 (182.59–184.55) |
| Session menu construction, binding and layout, ms | 71.0 (70.0–75.0) | 74.0 (73.0–79.0) |
| Target, bound menu and HDR/volume reads combined, ms | 111.5 (109.0–116.0) | 102.0 (100.0–445.0) |

The final code was slower to reach ready in nine of twelve pairs. Its median
was 10.5 ms higher. The median of the paired differences was +12.7 ms. The two
means were 606 and 566 ms. Slow starts in both builds, including one at 1,219 ms
in the baseline, affected the means. Managed allocation before Home declined by
0.76 MiB. The first Home layout and the first bound menu cost 8 and 3 ms more
at the median. Menu layout was slower in eleven pairs and tied in one.

The combined menu interval was shorter in ten pairs with a median of 102 ms.
One target lookup took 338 ms instead of the usual 2 ms. That run brings the
maximum combined interval to 445 ms and the mean to 133 ms compared with 112 ms
before. All measurements are included. These hidden-window timings cannot
establish a change in time to the first visible frame.

The number of audio outputs changed from six to four near the end. In pair 11
the new build started first, listed six outputs and took 338 ms to find the
target. The baseline then listed four. Both saw four in pair 12. This timing
does not identify the cause. Restricting the comparison to pairs 1–10 with
six outputs on both sides gives medians of 526.5 and 538.9 ms to ready, 71 and
74 ms for menu layout and 111 and 102 ms for the combined interval.

For comparison, another 12 pairs at `a357e20` with the same warm-up and a
smaller launch callback measured 587 and 613 ms to ready. The median difference
was +26.6 ms and the mean difference was +8.8 ms. Menu construction, binding
and layout alone took 81 and 91 ms. Including target lookup and HDR and volume
reads gave 128 and 121 ms. Later changes allowed the restore hint to
wrap to a second line and counted gamepads during enumeration. Neither changes the
background shortcut timer. The comparisons below identify the revision used
in each test. Device reads depend on scheduling and caching.

### Navigation and background work

The short comparison (`84a2f3f` and `4bcdb96`) used two processes per version
and condition. After five seconds to settle, each collected five ten-second
samples. With four default hold shortcuts, CPU medians were 0.39% and 0.55%
and means were 0.50% and 0.52%. With no shortcuts, medians were 0.08% and
0.16%. Ten seconds often produced just zero, one or two steps of 15.625 ms
of CPU time. That motivated a longer comparison at `a357e20`.

For each background condition, run two independent processes per build in
opposite orders (AB then BA). Allow 15 seconds to settle, including the 1.5 s startup
sample delay. Then sample four times per process for 30 seconds each. The four
default hold shortcuts are configured without action handlers. Report raw
[process cycle counts](https://learn.microsoft.com/en-us/windows/win32/api/realtimeapiset/nf-realtimeapiset-queryprocesscycletime)
per second as a separate measure. Processor frequency can vary. Do not convert
cycles to seconds or draw FPS conclusions from these figures.

During part of the first background run of the baseline without shortcuts,
other processes checked packages and launched secondary instances. The counts
refer to the measured process. Other system load was uncontrolled throughout.

#### Hidden process with no shortcuts

| Measurement | Before (`84a2f3f`) | After (`a357e20`) |
| --- | ---: | ---: |
| CPU, % | 0.286 (0.052–0.417) | 0.208 (0.052–0.417) |
| Million process cycles/s | 6.17 (5.99–6.27) | 6.36 (5.93–6.52) |
| Private memory, MiB | 95.47 (94.89–95.58) | 95.20 (93.33–96.15) |
| Working set, MiB | 142.97 (142.79–143.74) | 143.07 (142.59–143.45) |
| Handles | 1161.5 (1155.0–1164.0) | 1155.5 (1149.0–1162.0) |

#### Four shortcut holds

| Measurement | Before (`84a2f3f`) | After (`a357e20`) |
| --- | ---: | ---: |
| CPU, % | 0.391 (0.208–1.042) | 0.417 (0.313–0.521) |
| Million process cycles/s | 15.81 (14.10–16.74) | 16.16 (14.61–17.50) |
| Private memory, MiB | 95.65 (94.83–95.95) | 93.79 (93.38–94.56) |
| Working set, MiB | 144.68 (144.08–144.96) | 145.05 (144.34–145.33) |
| Handles | 1154.0 (1135.0–1161.0) | 1149.5 (1136.0–1155.0) |

Without shortcuts the mean CPU values were 0.273% and 0.228%. With four
holds the median increased by 0.026 percentage points, while the mean fell
from 0.501% to 0.404%. That baseline included a 1.042% interval. Cycle-count
medians increased by 0.19 and 0.35 million per second, respectively. Their
ranges overlap in both conditions. Median private memory fell by 0.27 MiB
and 1.86 MiB. The working set was 0.10 and 0.37 MiB higher. The limited number
of independent processes and CPU time granularity preclude a claim of a
consistent change in idle CPU cost.

#### Controller navigation, short check

| Measurement | Before (`84a2f3f`) | After (`a357e20`) |
| --- | ---: | ---: |
| Reads per 20 s | 656 (655–656) | 655 (655–655) |
| Median navigation interval, ms | 30.44 (30.43–30.56) | 30.50 (30.47–30.54) |
| 95th percentile per run, ms | 31.07 (31.05–31.09) | 31.10 (31.10–31.14) |
| Input CPU, % | 0.78 (0.70–0.94) | 1.25 (0.86–1.33) |
| UI-thread allocation, bytes | 572,328 (571,456–572,328) | 571,456 (571,456–571,456) |

In the short run allow 1.5 s for the controller to settle, then collect for
20 s in each of three independent processes per build. The active CPU median
rose from 0.78% to 1.25%, while an earlier three-pair test at `4bcdb96` went
from 1.09% to 0.78%. Both allocated about 872 bytes per observed read on the UI
thread, including the sampling code. These short runs disagree on the direction of
the CPU change.

#### Longer navigation check on the final application code

The controller now gets the pad count from the same enumeration used for the
read. This removes two calls to the WinRT collection's Count property per WGI
gamepad poll. The nominal 30 ms period and reconnect logic are unchanged.

Use four alternating pairs of fresh processes. Let the input sampler run
for five seconds, then collect for 60 s. In both copies, preallocate storage
for 2,600 timestamps and durations. Measure each successful poll with the
same two Stopwatch reads from just after the active check to completion of
state and repeat processing. No key or button data is recorded. CPU and cycles cover
the whole process. Durations within the callback are wall times, including
any scheduling delays. The values in each column are medians and ranges
across the four processes.

The first attempt at a longer comparison failed after sampling, when the
test harness required a verified primary for an unrelated menu preview. It
had no complete pair. Both fresh copies now write the navigation result and
exit before constructing Home or looking for a display. No screen was selected
as a substitute. The regular launch test still requires a verified target.

| Measurement | Before (`84a2f3f`) | Final application code (`1cc7f37`) |
| --- | ---: | ---: |
| Reads per 60 s | 1969.5 (1967.0–1970.0) | 1970.0 (1969.0–1971.0) |
| Interval within each run, ms | 30.39 (30.36–30.54) | 30.39 (30.36–30.41) |
| 95th percentile of intervals, ms | 31.02 (31.02–31.05) | 31.03 (31.03–31.04) |
| Longest interval per run, ms | 31.46 (31.41–33.56) | 31.36 (31.25–31.73) |
| Poll duration, μs | 131.15 (115.70–133.70) | 131.35 (130.50–132.40) |
| 95th percentile of poll duration, μs | 165.50 (160.60–182.60) | 165.75 (160.80–170.00) |
| Mean poll duration per run, μs | 138.65 (119.48–143.17) | 138.80 (137.07–139.96) |
| CPU, % | 0.872 (0.781–1.016) | 0.990 (0.807–1.068) |
| Million process cycles/s | 30.38 (25.72–31.15) | 30.47 (29.87–30.68) |
| Private memory, MiB | 85.10 (84.50–86.09) | 82.72 (82.53–83.36) |
| UI-thread allocation, bytes | 1,719,252 (1,717,072–1,719,688) | 1,719,688 (1,718,816–1,720,560) |

Both versions reported zero available displays during all eight navigation
runs. This differs from the earlier background and launch conditions. Compare
within a table. The navigation interval medians were 30.386 and 30.389 ms.
The median of the four 95th percentiles differed by about 0.01 ms. Median
time spent in a poll went from 131.15 to 131.35 μs. Process CPU was higher
on the final build in three of the four pairs. Its median rose by 0.117
percentage points and its mean by 0.078. The ranges of CPU and process
cycles overlap. These samples show similar polling intervals with a small
observed increase in process CPU. They do not prove equal CPU cost or measure
button-to-frame latency.

### Repeated opens and closes

Another pair of isolated builds used `84a2f3f` and `eec84ed`. For each row open a
hidden preview once, close it, then create, bind and lay out 40 instances at
1920 × 1080. Wait for Loaded, dismiss and allow 130 ms between cycles. Every ten
cycles run two collections on a worker with 150 ms for UI cleanup after each.
Only this test forces collection. Count live weak references to the dismissed
objects after cycle 40. Compare private memory and process handles after cycles
10 and 40. Each row is one run per revision. The empty window is a control.
For the prompt, skip focus and controller activation. For the hint, skip showing
its window. The animated row calls the normal fade-out method and awaits dismissal.

| Case | Still live before → after | Private memory change, MiB | Handle change |
| --- | ---: | ---: | ---: |
| Empty window with Grid | 0 → 0 | −1.66 → −2.51 | +59 → +64 |
| Session menu | 40 → 0 | +77.05 → +1.16 | +188 → +4 |
| Menu with animated close | 40 → 0 | +80.91 → −2.27 | +254 → +5 |
| Display confirmation | 40 → 0 | +24.88 → −1.79 | +1,190 → +32 |
| Session hint | 40 → 0 | +0.62 → −1.61 | +124 → +66 |

The original menus all raised Closed. Their objects still survived collection.
The new code keeps one empty native window between uses and releases the view,
bindings and input subscriptions on dismissal. The table counts those per-opening
objects. The host is closed with the main window. The change follows the pattern
described in the [WinUI discussion of Window event handlers and x:Bind](https://github.com/microsoft/microsoft-ui-xaml/issues/9960).
In a second check every fourth dismissal closed the native host. All 40 new views
were released and the quick/full command bindings worked after reopening.

For the confirmation, removing the border-only presenter reduced the extra handles
even after the managed objects had been released. Some handle growth remains
with freshly created windows, including the empty control. This check covers a
short workload and cannot rule out all long-session leaks. Ten hidden one-second
confirmations timed out with a negative answer. Ten short hints closed on their
own. The hardware checklist still covers focus, animations, the prompt border,
the controller and an actual desktop restore.

### Local artwork, six pairs of fresh processes

The original baseline had no Library tab. Compare the first complete version
with profiles (`ea73750`) to the final code (`a357e20`), which uses a 12-entry
cache and six reusable slots. Use the same timing code in both copies. Alternate
which version goes first. Wait for the first page to load. Turn to the second
page and back 12 times. For each of the 24 turns, wait until the artwork finishes
loading, then allow an additional 55 ms for layout. Measure the 23 warm turns
without that delay. Compute the memory and allocation change from turns 1 to 24.
Check the page identity and the number of covers outside the timed interval.

| Measurement | Before cache and slot reuse | After |
| --- | ---: | ---: |
| Initial scan, ms | 37.0 (35.0–43.0) | 47.0 (46.0–51.0) |
| Initial scan with covers, ms | 112.0 (102.0–125.0) | 107.5 (100.0–113.0) |
| Warm turn, ms, 138 total per build | 33 (28–56) | 2 (1–5) |
| Additional private memory, MiB | 58.21 (57.05–60.14) | 7.98 (6.61–9.84) |
| Additional managed allocation, bytes | 10,019,904 (9,998,352–10,054,552) | 836,332 (815,896–855,504) |

Both versions saw 15 installed Steam titles, six covers on page one and five on
page two. The scan was 10 ms slower at the median. Initial display data including
covers was available 4.5 ms sooner. Revisiting a page fell from 33 to 2 ms and
the median private memory increase across turns fell from 58.21 to 7.98 MiB.
Missing covers count against the same 12-entry limit. Leaving the library
cleared the slots and cache. No new artwork files were downloaded.

An earlier four-process comparison with `a005127` used an extra visual-tree check
on one side. It found a similar drop in time from 30 to 2 ms. The table above
uses the matched workload. A separate burst of 80 page changes checked for stale
content outside the timed section.

### Coverage limits

In separate hidden layout checks, seven languages ran at eight combinations
of logical size and simulated scale, including 1080p and 4K. The checks compared
commands, artwork and accessible names to each current game. They also covered
search, favorites, game profiles, history, menu rows and preparation.

For each of the 56 layouts, query the first and last focusable elements of
the library and the menu rows. Check all six visible play buttons, the menu
toggle, search and sorting. Check the tray fallback and the available
emergency key separately. At `a357e20` WinUI reported a truncated tray hint
in German, French and Russian in all eight layouts. Allowing the button to
grow and the text to wrap at `0eb73bc` reduced those 24 cases to zero. The
longest labels needed two lines and a 72-unit button. All 336 play-button
checks passed. This exercises the focus tree without activating a window.

The actual displays reported 239.964 and 74.973 Hz. Windows accepted validation
of the current rate, 59.94 Hz and 60 Hz for each at 1920 × 1080. The probe made
no mode, HDR, audio, TV or power-plan changes. Physical 4K/120 Hz, actual DPI
transitions, controller latency and focus over a game still need the hardware
checks in [TESTING.md](TESTING.md). No FPS or frame-time change was measured.
