# Progress

## Planned 9 tasks (2026-12-09)

Planned from `goal.md` (approved 2026-12-09), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 4.7, 5,
9, 10, 11 and 12, the `m4-platform-2d` epic's *Breakdown*, and the code this goal builds on: `App` and
`PlatformException` on `origin/goal/m4-gpu-spike`, `Allocation.Measure` in `src/Economicon.Testing`,
`EngineSuite`, `BenchCommand` and `EngineAssembly`/`EngineDescription` in `src/Economicon.Cli`, and the
architecture and quality tests in `tests/Economicon.Quality.Tests`.

**Why nine tasks and not six to eight** (plan-goal step 3 asks for the reason): the goal has eleven *Done
when* items and its own seven-step *Approach*, and three of those items wait on other goals' work, so they
cannot be folded into the tasks that precede them (T7, T8, T9). goal.md's *Risks and unknowns* also asks for
the split outright - "Context size. Plan each research step and its implementation as separate tasks" - which
makes the research task (T1) one of its own. The remaining five tasks are the goal's *Approach* steps 2 to 5
as vertical slices: window and pump, keyboard and mouse, gamepads, visibility, then the bench suite with the
shared pieces.

**The order.** The four day-one unknowns go first, in T1: how an injected event enters the pump, how a hidden
window and injected events behave under each build server's video driver, which thread may call SDL's video
and event functions on each OS, and whether the SDL bindings allocate on the frame path. Each could stop the
goal (goal.md *Risks and unknowns*), and T1 needs no code and no package, so it is the one task that can be
worked before `m4-gpu-spike` reaches `main`. The allocation test is written before the pump code in T2, as
*Done when* requires. Every later task extends that one test rather than adding its own.

**What waits, and on what** (goal.md *Approach* 0; blocked reasons are not owner questions):
- T2 to T6: `waits on m4-gpu-spike reaching main`. `main` has no `src/Economicon.Platform` today
  (`git ls-tree origin/main src/`), while the spike's branch has `App.cs`, `PlatformException.cs` and the
  project's public API files, and all eleven of its tasks pass. A session that picks one of these merges
  `origin/main` first and clears `blocked_by` once the project is there.
- T7: `waits on m3-content-packs and m3-defs-binding reaching main` - packs and the layered lookup, then the
  def registry with binding and the pack, file and line errors.
- T8: `waits on m3-inheritance-patching reaching main` - adding, patching and removing a def across packs in
  load order is what a data mod rebinding needs, and the M3 epic puts it in a different child than T7's.
- T9: `waits on m2-commands-events and m2-play-sessions reaching main` - command types with the queue by
  target tick, then the loopback transport and the one-player session.

**Shared with `m4-render-core`** (goal.md *Dependencies*): the presentation bench suite, keeping SDL unloaded
for verbs that do not render, `econ info`'s presentation listing and the architecture test are all in T6, so
one merge of `origin/main` settles whether this lane builds them or reuses what landed. `m4-render-core` has
no branch yet, so this lane expects to build them.

**Gates** are not a task: `finish-goal` runs the full check locally once, confirms CI on the goal branch (the
three OS jobs, the NativeAOT job, the hash comparison once `m1-ci-hash-compare` has added it) and the check
in `../tradegame-game`.

**Owner and open files the tasks expect**, each to be changed as narrowly as possible with a one-line reason
in progress.md when it happens: `src/Economicon.Platform/PublicAPI.Unshipped.txt` (T2 to T5, T7, T9),
`benchmarks/baselines.jsonl` (T6, the `input-frame` baseline for the owner's PC), the architecture test's
list of projects (T6, which also changes `m4-gpu-spike`'s line forbidding `Economicon.Cli` a reference to
`Economicon.Platform`, because the CLI now runs the presentation suite), and `Economicon.slnx` plus a new
test project's settings if T2 adds one. No process file is needed by any task.

Assumptions recorded at planning: `questions.md`, A1 and A2. No owner question is parked.

## 2026-12-09: T1, the four day-one unknowns

Research only: nothing under `src/`, `tests/` or `quality/` changed, no package was added, and no CI workflow
was touched. What was read and run, all in this session:

- **SDL's own headers and sources at the revision the package ships.** `App.SdlVersion` reports
  `SDL-3.5.0-ea7a2da` (`work/m4-gpu-spike/progress.md`, T2), so every file was fetched at that commit, not at
  `main`: `include/SDL3/SDL_events.h`, `SDL_video.h`, `SDL_joystick.h`, `SDL_gamepad.h`, `SDL_keyboard.h`,
  `SDL_mouse.h`, `SDL_hints.h`, `SDL_init.h`, `SDL_assert.h`, and `src/SDL.c`, `src/events/SDL_events.c`,
  `src/events/SDL_keyboard.c`, `src/events/SDL_mouse.c`, `src/joystick/SDL_joystick.c`,
  `src/joystick/SDL_gamepad.c`, `src/joystick/virtual/SDL_virtualjoystick.c`, `src/video/SDL_video.c`,
  `src/video/offscreen/SDL_offscreenvideo.c`, `SDL_offscreenwindow.c`, `SDL_offscreenevents.c`,
  `src/video/dummy/SDL_nullvideo.c`, `include/build_config/SDL_build_config_windows.h` and
  `SDL_build_config_macos.h`, from `https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/<path>`, into
  `tmp/t1/sdl/` (read, nothing built or run). Line numbers below are of those files.
- **The three native libraries the package ships**, as they sit in the package cache for
  `ppy.SDL3-CS` 2026.1002.1 (`win-x64/native/SDL3.dll`, `linux-x64/native/libSDL3.so`,
  `osx-arm64/native/libSDL3.dylib`), searched for the symbols and driver names the records below rely on.
- **The managed bindings of that same version**, read by reflection out of
  `lib/net8.0/SDL3-CS.dll` (`tmp/t1/sigs`): every signature quoted below is that assembly's, not a guess.
- **Three throwaway experiments on this PC** (`tmp/t1/`, not committed, as `m4-gpu-spike`'s A3 asks):
  `probe` (SDL on a worker thread: a hidden window, pushed events, a virtual gamepad, allocation and frame
  time), `sigs` (the signature dump) and `nunitthreads` (which thread NUnit gives a non-parallelizable
  fixture). Native Claude connectors were checked first (owner's global rule): none covers SDL, NuGet or the
  build-server images, so the sources are SDL's own files and the shipped binaries.

### Decision: how an injected event enters the pump (T1, 2026-12-09)
**Options:**
- (a) **`SDL_PushEvent` for keyboard, mouse, wheel, window focus and close; SDL's virtual joystick for
  gamepads.** Fidelity is exact for the first group, because SDL's own backends post those events with
  `SDL_PushEvent` itself and nothing else: `SDL_keyboard.c:651` for a key, `SDL_mouse.c:353`, `:388`, `:868`
  for motion, buttons and the wheel, `SDL_joystick.c:2915` for a joystick button, `SDL_gamepad.c:435`, `:459`
  for a gamepad's. So a pushed event is not "like" a real one; it enters the queue through the same function
  call, is copied into the same entry (`SDL_AddEvent`, `SDL_events.c:1071`) and passes the same event filter
  ("Events pushed onto the queue with SDL_PushEvent() get passed through the event filter", `SDL_events.h:1463`).
  Pushing is documented safe "from any thread" (`SDL_events.h:1475`), which is what the cross-thread *Done
  when* item needs. The one gap is also documented: "Pushing device input events onto the queue doesn't modify
  the state of the device within SDL" (`SDL_events.h:1459`). That costs this goal nothing for keys and the
  mouse, because the input state is built from events only (goal.md *Approach* already rejects reading SDL's
  state arrays), but it does cost it for pads: a pushed `SDL_EVENT_GAMEPAD_ADDED` names a device SDL does not
  have, so it has no name, no buttons and no axes. Measured: `SDL_OpenGamepad` on a pushed id fails with
  "Couldn't find mapping for device (9999)". So pads use `SDL_AttachVirtualJoystick` (`SDL_joystick.h:554`),
  which creates a device SDL really has; `SDL_SetJoystickVirtualButton` and `SDL_SetJoystickVirtualAxis` then
  move it, and SDL's own update turns that into real gamepad events through
  `SDL_SendJoystickButton`/`SDL_SendJoystickAxis` (`SDL_virtualjoystick.c:727-745`). Measured: the pad is
  added with the name given to it ("Economicon probe pad"), a button press arrives as one
  `SDL_EVENT_GAMEPAD_BUTTON_DOWN`, an axis set to 16384 arrives as `SDL_EVENT_GAMEPAD_AXIS_MOTION` with that
  value, detaching gives `SDL_EVENT_GAMEPAD_REMOVED`, re-attaching is added again with a new id, and two pads
  get different ids.
- (b) **SDL's virtual devices for everything.** SDL has no virtual keyboard or mouse device: the only virtual
  device in the library is the joystick one (`SDL_JOYSTICK_VIRTUAL`; there is no `SDL_AttachVirtualKeyboard`
  anywhere in the headers read). Keys and the mouse would have to go through the OS (`SendInput`, XTest), which
  needs a focused window, is a different code path per system, and a build server has no display at all.
- (c) **A seam of ours above SDL**: the pump reads from our own queue that either SDL or a test fills. Cheap to
  build and it reaches every event kind, but it is exactly the injection the goal's risks warn about
  ("Injection that skips the real path would make the next-frame tests prove nothing"): the test would exercise
  our queue, not SDL's, and a mistake in the SDL-to-state translation would never be seen.
**Sources:** the files and line numbers above; the experiment `tmp/t1/probe` on this PC (Release), whose output
is quoted under *Evidence*.
**Chosen:** (a). It is the only option whose events go through SDL's own queue, its filter and its state
machine, and the only one that works with no display. Two consequences T2 to T4 carry:
- **The injection API is two-shaped.** Keys, the mouse, the wheel, window focus and the close request are
  pushed events; a gamepad is attached as a virtual device and then moved. Both are hidden behind one public
  injection type, so a caller (another child's tests, later the control API) does not see the difference.
- **`SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS` must be "1" before the joystick subsystem starts.** Without
  it, `SDL_PrivateJoystickShouldIgnoreEvent` (`SDL_joystick.c:2506-2517`) drops every pad *press* while the
  process has windows but no keyboard focus, and keeps releases; a hidden window never has focus, so no pad
  press would ever be seen on a build server. Measured both ways in the same probe: with the hint unset the
  press never reaches `SDL_GetJoystickButton`, and setting it after `SDL_InitSubSystem` does not help either,
  because the joystick subsystem reads it through a hint callback registered at its own start
  (`SDL_joystick.c:889`); set before init, the press arrives.
**The "absent until the pump runs" test** (T3's, extended in T4): inject a key down, read the current frame's
input state and every field of it is unchanged; run the pump once and the key reads pressed in the state it
produced. The same shape for a click and for a pad button. It is a real test of the real path because the
event sits in SDL's queue the whole time: `SDL_PollEvent` is the only thing that takes it out
(`SDL_PeepEventsInternal` with `SDL_GETEVENT`, `SDL_events.c:1177`), and the state has no other way in.
**Which kinds each option reaches:** (a) reaches all of them - key down and up with the repeat flag, mouse
motion with position and relative movement, mouse buttons, the wheel, window focus lost and gained, the close
request, a pad added and removed, pad buttons and pad axes (all measured). (b) reaches pads only. (c) reaches
all of them and proves none of them.
**Proved by:** T2 (window and close events, and the first "absent until the pump" test), T3 (keys, mouse,
wheel, focus), T4 (pads, several pads, removal and re-adding).

### Decision: how a hidden window and injected events run on the build servers (T1, 2026-12-09)
**Options:**
- (a) **SDL's `offscreen` video driver, asked for by `SDL_HINT_VIDEO_DRIVER`.** It is chosen only when the hint
  names it (`SDL_offscreenvideo.c:54-70`), needs no display, and its window is pure bookkeeping:
  `OFFSCREEN_CreateWindow` allocates a struct and returns (`SDL_offscreenwindow.c:32-68`), and
  `OFFSCREEN_SetWindowSize` answers with `SDL_EVENT_WINDOW_RESIZED` (`SDL_offscreenwindow.c:84`), so resize
  works and reports back. `OFFSCREEN_PumpEvents` does nothing at all (`SDL_offscreenevents.c:33`): the only
  events a frame can see are the ones injected, which is exactly what a test wants. It has no main-thread
  check. Its display is a made-up 1024x768 mode (`SDL_offscreenvideo.c:126-133`), and because the driver has no
  `GetWindowSizeInPixels` and no `GetWindowContentScale`, SDL falls back to logical size times the mode's pixel
  density (`SDL_video.c:3347-3363`), both of which `SDL_FinalizeDisplayMode` and `SDL_AddVideoDisplay` force to
  1.0 when they are unset (`SDL_video.c:832`, `:890`). So on a build server the display scale reads exactly 1
  and pixel size equals logical size - the *Done when* item's "within one pixel" holds trivially there and is
  exercised for real only on the owner's PC.
- (b) **SDL's `dummy` driver.** Also needs no display and also runs off the main thread. `m4-gpu-spike` ruled
  it out for drawing (Vulkan fails with it), which does not apply here because this goal creates no GPU device.
  Measured on this PC: every check in the probe passes under `dummy` too. Kept as the fallback, not the
  default, because `offscreen` is the driver the sibling lane and `App` already use, and one driver across both
  lanes is one behaviour to reason about.
- (c) **The system's video driver on each server.** Already measured by `m4-gpu-spike` and it fails: run
  48288290683 gave "No available video device" on both Linux x64 and macOS ARM64 (Linux has no display; Cocoa's
  `Cocoa_CreateDevice` returns NULL off the main thread, `src/video/cocoa/SDL_cocoavideo.m:63`). Windows alone
  works. Measured here on this PC for completeness: under the real `windows` driver a hidden window passes every
  probe check on a worker thread, which is what the owner's PC will use.
- (d) **An extra tool on the Linux server (Xvfb).** goal.md puts any package or tool beyond `ppy.SDL3-CS` under
  *Owner decides*, and (a) needs none.
**What each system can do, and on what evidence:**

| System | A window with no display | Pushed events delivered the same way | A virtual gamepad |
|--------|--------------------------|--------------------------------------|-------------------|
| Windows x64 | yes. Measured here under `offscreen`, `dummy` and the real `windows` driver | yes, measured: every kind arrives exactly once | yes, measured: attach, name, button, axis, detach, re-attach, two pads |
| Linux x64 | yes, through `offscreen` (the shipped `libSDL3.so` carries the driver; the system driver fails for want of a display, `m4-gpu-spike` run 48288290683). Expected, T2 proves it | yes: `SDL_PushEvent` and the queue are in `src/events/`, with no platform code on that path, and the shipped `libSDL3.so` exports `SDL_PushEvent` | yes, expected: `libSDL3.so` exports `SDL_AttachVirtualJoystick` and `SDL_SetJoystickVirtualButton`, and `SDL_virtualjoystick.c` is pure software with no platform code |
| macOS ARM64 | yes, through `offscreen`, **and off the process main thread**: `m4-gpu-spike` run 48296989254 shows SDL's video subsystem starting on an NUnit worker thread there and failing only later, at GPU device creation, which this goal does not do | yes, same reason as Linux; the shipped `libSDL3.dylib` exports `SDL_PushEvent` | yes, expected: the `dylib` exports both functions and `SDL_build_config_macos.h:160` sets `SDL_JOYSTICK_VIRTUAL 1` |

**Sources:** the files above; `work/m4-gpu-spike/progress.md` (T2 and T4, runs 48288290683, 48290413136,
48292095742, 48296989254); the shipped `SDL3.dll`, `libSDL3.so` and `libSDL3.dylib` searched for
`SDL_AttachVirtualJoystick`, `SDL_SetJoystickVirtualButton`, `SDL_PushEvent` and the `offscreen` driver name,
all four found in all three; `SDL_build_config_windows.h:229,261-262` and `SDL_build_config_macos.h:160,189-190`
(`SDL_JOYSTICK_VIRTUAL`, `SDL_VIDEO_DRIVER_DUMMY`, `SDL_VIDEO_DRIVER_OFFSCREEN` all 1); the probe output below.
**Chosen:** (a), with (b) as the documented fallback if one server surprises us. The window tests ask for
`offscreen` through the hint, create the window with `SDL_WINDOW_HIDDEN`, and are not skipped or made
conditional anywhere.
**What T2 checks on its first push:** on each of the three systems, that the current video driver is the one
asked for, that a hidden window is created, resized and read back, that its pixel size equals logical size
times display scale within one pixel, that an injected close request is reported, that close frees the window
and another can be made, and that an injected key, click and pad button each land in the first frame begun
after them. If a server cannot attach a virtual pad, that is recorded with the run and only parked as a
question if it would leave a check unrun (goal.md *Risks and unknowns*).
**Proved by:** T2 (the window and the first three-system push), T3 and T4 (keys, mouse, pads on all three).

### Decision: which thread may call SDL's video and event functions, and how tests satisfy it (T1, 2026-12-09)
**What the rule actually is.** Every window and event function carries "\threadsafety This function should
only be called on the main thread" (`SDL_video.h`, on `SDL_CreateWindow`, `SDL_SetWindowSize`,
`SDL_DestroyWindow`, `SDL_GetWindowSizeInPixels`, `SDL_GetWindowDisplayScale`, `SDL_ShowWindow`,
`SDL_SetWindowTitle`; `SDL_events.h:1184` on `SDL_PumpEvents`, `:1387`, `:1411`, `:1441` on the poll and wait
functions). But SDL defines "the main thread" as the thread that started video, not the process's entry
thread: `SDL_IsMainThread` returns `SDL_GetCurrentThreadID() == SDL_VideoThreadID` whenever video is up
(`SDL.c:282-294`), and the init path says so in its own comment - "We initialize video on the main thread. On
Apple platforms this is a requirement. On other platforms, this is the definition."
(`SDL.c:418-423`). The Apple line is backed only by `SDL_assert`, which an optimized SDL build compiles out
(`SDL_assert.h:96-105`: level 2 under `_DEBUG`/`DEBUG`/unoptimized GCC, level 1 otherwise, and `SDL_assert` is
off at level 1), so what remains on macOS is the platform's own rule: AppKit, which the Cocoa driver uses and
the `offscreen` driver does not touch at all. `SDL_PushEvent` is the exception to all of this and is safe from
any thread (`SDL_events.h:1475`).
**Options for the tests:**
- (a) **The `App` is owned by the thread that creates it**, and every window, pump and input call must come
  from that thread; the window and input fixtures are `[NonParallelizable]`, as `m4-gpu-spike`'s `AppTests`
  already is, so they all share one thread. Measured (`tmp/t1/nunitthreads`, NUnit 5.0.0 with
  `[assembly: Parallelizable(ParallelScope.Fixtures)]`, the repo's own setting in `quality/TestAssemblyInfo.cs`):
  two `[NonParallelizable]` fixtures ran their `OneTimeSetUp`, both tests and their `OneTimeTearDown` all on
  thread 32, while two ordinary fixtures ran on threads 17 and 23. So one thread serves every fixture that
  touches SDL, in order, and SDL can be started and shut down on it per fixture
  (`SDL_VideoThreadID` is set at init and cleared at quit, `SDL.c:421`, `:675`). Measured in the probe that a
  worker thread which starts video is accepted as SDL's main thread (`SDL_IsMainThread()` true) and that
  everything this goal needs works there, under all three drivers.
- (b) **A thread of `App`'s own**: the constructor starts a long-lived thread, starts SDL there, and every call
  is marshalled onto it. It would make the rule impossible to break, but each frame's pump would then cross
  threads, which puts a hand-off in the way of the 0-bytes and 0.1 ms frame budget, and it hides from
  `m4-game-host` the one fact that matters to it (on macOS a real window belongs to the process main thread).
- (c) **`SDL_RunOnMainThread`** (`SDL_init.h:344-367`): "If this is called on the main thread, the callback is
  executed immediately. Otherwise, the callback is queued and executed on the main thread during event
  processing." In a test process nothing pumps events on the entry thread, so a queued callback would never
  run. Unusable here.
**Sources:** the SDL files and line numbers above; the experiments `tmp/t1/nunitthreads` and `tmp/t1/probe`;
`quality/TestAssemblyInfo.cs`; `work/m4-gpu-spike/progress.md` (T4's macOS result) and its
`tests/Economicon.Platform.Tests/AppTests.cs` for the fixture pattern.
**Chosen:** (a). `App` records the managed thread that created it and every window, pump and input call checks
it, throwing with a message naming both threads when it is wrong; the window and input fixtures are
`[NonParallelizable]`. That is the mechanism T2 builds, and it is why no test is skipped on any system: with
`offscreen` there is nothing on the thread for the platform to object to, which is what the macOS run in
`m4-gpu-spike` already showed.
**What `m4-game-host` has to do with it:** the frame loop must own the thread that creates the `App` and must
call the pump from it; on macOS, with a real (Cocoa) window, that thread must be the process's entry thread,
so the host cannot put the pump on a worker. The thread check makes a host that gets this wrong fail loudly
instead of behaving differently on one system.
**Proved by:** T2 (the thread check and its test, and the three-system run with none skipped).

### Decision: what the bindings allocate on the frame path (T1, 2026-12-09)
Read out of `ppy.SDL3-CS` 2026.1002.1's own `SDL3-CS.dll` by reflection, and then measured on this PC.
**Signatures that allocate nothing** (pointer or blittable throughout; the caller owns the memory):
`void SDL_PumpEvents()`, `SDLBool SDL_PollEvent(SDL_Event*)`, `SDLBool SDL_PushEvent(SDL_Event*)`,
`int SDL_PeepEvents(SDL_Event*, int, SDL_EventAction, uint, uint)`,
`SDLBool SDL_GetWindowSize(SDL_Window*, int*, int*)`, `SDL_GetWindowSizeInPixels(SDL_Window*, int*, int*)`,
`float SDL_GetWindowDisplayScale(SDL_Window*)`, `SDL_WindowFlags SDL_GetWindowFlags(SDL_Window*)`,
`SDL_WindowID SDL_GetWindowID(SDL_Window*)`, `SDLBool SDL_GetGamepadButton(SDL_Gamepad*, SDL_GamepadButton)`,
`short SDL_GetGamepadAxis(SDL_Gamepad*, SDL_GamepadAxis)`, `SDL_JoystickID SDL_GetGamepadID(SDL_Gamepad*)`,
`SDL_Gamepad* SDL_GetGamepadFromID(SDL_JoystickID)`, `SDL_JoystickID* SDL_GetGamepads(int*)`,
`SDLBool SDL_SetJoystickVirtualButton(SDL_Joystick*, int, SDLBool)`,
`SDLBool SDL_SetJoystickVirtualAxis(SDL_Joystick*, int, short)`, `void SDL_SetEventEnabled(uint, SDLBool)`.
`SDL_Event` is a 128-byte blittable struct and `SDLBool` a one-byte struct over a `byte`, so one `SDL_Event`
on the stack serves every poll and every push. Measured: `SDL_GetGamepadButton` plus `SDL_GetGamepadAxis`
together, 0.0 bytes a call over 1,000 calls; `SDL_GetGamepads(int*)`, 0.0 bytes a call.
**Signatures that allocate, one managed string a call:** `string SDL_GetGamepadName(SDL_Gamepad*)` (64 bytes
measured), `string SDL_GetGamepadNameForID(SDL_JoystickID)`, `string SDL_GetJoystickName(SDL_Joystick*)`,
`string SDL_GetScancodeName(SDL_Scancode)` (24 bytes), `string SDL_GetError()` (88 to 104 bytes, the length of
whatever text SDL left there) and `string SDL_GetCurrentVideoDriver()`.
**Overloads that allocate where a pointer one does not:** `SDLArray<SDL_JoystickID> SDL_GetGamepads()`
(32 bytes a call measured) against `SDL_GetGamepads(int*)` at 0; `int SDL_PeepEvents(SDL_Event[], ...)` against
the pointer form. Each has a zero-allocation twin, so the rule is simply to take the pointer one.
**So the frame path must avoid:** every `string`-returning function, both allocating overloads, and
`SDL_GetError` - which means the pump reads SDL's error text only on a failure, never per frame. **Read once
per device, not per frame:** a pad's name, on the `SDL_EVENT_GAMEPAD_ADDED` event, stored with the pad's entry;
a key's or button's name, only when a binding def is loaded (T7) or the input state is written as JSON (T5),
both on demand.
**Measured frame** (`tmp/t1/probe`, Release, this PC, with the owner's machine in normal use, offscreen
driver, a hidden window and one attached virtual gamepad; each frame injects 36 events - 8 key downs and 8 ups,
8 mouse motions, a button down and up, a wheel, focus lost and gained, and a pad button down and up - before
the timed span, then the timed span is `SDL_PumpEvents` plus draining every event into a small state struct):
over 2,000 frames, **0 bytes allocated in total, 0 generation-0 collections**, 59,856 events counted, median
**0.0013 ms**, 99th percentile 0.0017 ms, maximum 0.0157 ms. The same under the `dummy` and the real `windows`
driver (median 0.0012 ms both). That is the pump and the drain only, not yet our input-state bookkeeping, and
it is about 1/75th of the 0.1 ms budget, so T2's and T6's numbers have room for the state update and for action
resolution.
**Cross-thread** (same probe): 20,000 key events pushed from a second thread while the first pumped and polled
arrived exactly 20,000 times - none lost, none twice.
**Sources:** `lib/net8.0/SDL3-CS.dll` of `ppy.SDL3-CS` 2026.1002.1, read by reflection (`tmp/t1/sigs`);
`SDL_events.h:1459`, `:1463`, `:1475`; `SDL_events.c:1071-1124` (the queue's free list: SDL reuses its own
entries, and native allocation is outside what `Allocation.Measure` counts anyway); the probe runs above.
**Proved by:** T2's allocation test, written before the pump code, extended by T3, T4 and T7 rather than
duplicated; T6's `input-frame` scenario and its baseline.

### What this task did not settle
- Linux x64 and macOS ARM64 are reasoned from SDL's sources, the shipped binaries and `m4-gpu-spike`'s runs on
  those same servers, not measured here: this PC is Windows and goal.md keeps builds and measurements native.
  T2's first push measures all three, and its progress entry records what each did.
- Whether a virtual pad can be attached on the Linux and macOS servers (expected, from the exported symbols and
  the driver being pure software). T4 measures it.
- `App` as `m4-gpu-spike` ships it always creates a GPU device, and on the Linux server no device can be
  created at all while on the macOS server none can be created off the process main thread
  (`work/m4-gpu-spike/progress.md`, T4). A window-and-input test needs video and events but no GPU device, so
  T2 has to be able to create an `App` without one. That is an implementation choice inside the names the spike
  shipped (goal.md *Decisions already made*), and T2 makes it with a one-line reason in this file when it
  changes `src/Economicon.Platform/PublicAPI.Unshipped.txt`.
- One set of a virtual axis was seen to produce more than one `SDL_EVENT_GAMEPAD_AXIS_MOTION` for that axis in
  a single update. T4's tests assert the axis value in the input state, not a count of events.

### Evidence
- Fast check at the start of the session: `GREEN in 9.2s` (build 2.7 s, fast tests 6.0 s, guard scan 0.4 s),
  and green again at the end; nothing under `src/`, `tests/` or `quality/` was touched, so no test ran red or
  green for this task - it adds no behaviour.
- CI at the start: run 48348688499 on the planning commit, queued, no failed job on the branch.
- `tmp/t1/probe` (Release, this PC), `offscreen`: all 22 checks passed, including the hidden window created,
  resized and read back (320x180 then 640x360, pixel size 640x360, display scale 1), the resize event, every
  injected event kind arriving exactly once, the repeat flag surviving a push, a pushed `GAMEPAD_ADDED` failing
  to open, a virtual pad added with its name and moved by button and axis, removal, re-adding with a new id,
  two pads told apart, 0 bytes a frame, the median frame time, the 20,000 cross-thread events, and a second
  window created after the first was destroyed. The same program under `dummy` and under the real `windows`
  driver: all checks passed.
- `tmp/t1/nunitthreads`: `Passed! - Failed: 0, Passed: 6`, with the thread report quoted above.
- `tmp/t1/sigs`: the signature and layout dumps quoted above.

### Follow-ups noticed
- `SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS` is a behaviour a game may want either way (a pad acting while
  the window is not focused). This goal sets it so the hidden-window tests can see a press at all; whether a
  shipped game sets it is the host's business and belongs to `m4-game-host` or later, not here.
- `App.SdlVersion`, `App.GpuBackend` and `App.GpuDevice` each hold or return a managed string, which is
  correct for a report read once but is a trap if anything ever reads them per frame. Nothing does.

## 2026-12-09: no task is workable after T1

T1 passes. Every other task is blocked and none can be started:

- T2 to T6 wait on `m4-gpu-spike` reaching `main`. Checked again at the end of this session:
  `git ls-tree origin/main src/` still has no `src/Economicon.Platform`, so there is no `App`, no project and
  no `ppy.SDL3-CS` line to build on. The spike's branch has all eleven tasks passing, so the wait should be
  short; the session that picks T2 merges `origin/main` first and clears `blocked_by`.
- T7 waits on `m3-content-packs` and `m3-defs-binding`, T8 on `m3-inheritance-patching`, T9 on
  `m2-commands-events` and `m2-play-sessions` (questions.md, A2).

No owner question is parked: these are waits on sibling goals, not decisions (goal.md *Approach* 0). The
autopilot should be restarted on this goal once `m4-gpu-spike` is merged.
