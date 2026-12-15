# Performance verification

## Scope

This optimization reuses controller buffers, shares display mode enumeration within a refresh,
and defers optional startup work. The navigation (30 ms), shortcut hold (100 ms) and controller
mouse (8 ms) intervals are unchanged. Display recovery and launcher readiness still run before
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
