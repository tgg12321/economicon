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

## 2026-12-09: T2, the window, the frame pump, injected window events and the allocation test

`m4-gpu-spike` is on `main` and merged here (`git ls-tree origin/main src/Economicon.Platform/` has `App.cs`),
so `blocked_by` was cleared on T2 to T6 before this session. What this task added: an `App` that starts SDL
without a GPU device and can be told which video driver to use, a `Window`, an `EventPump` that produces one
`InputState` a frame, and `InjectedInput` for window events, with a test project of their own that needs no
GPU device and so runs on all three build servers.

### Decision: the public API's shape and names for the window, the pump and the frame's input state (T2, 2026-12-09)
**Options:**
- (a) **Four small types, each with one job: `Window`, `EventPump`, `InputState`, `InjectedInput`, all hanging
  off the one `App`.** The pump keeps one `InputState` and rewrites it every frame, and `EventPump.Input`
  hands that same instance back. The repo's own precedent for a resource created through the App is a
  constructor that takes it (`new OffscreenTarget(app, width, height)`,
  `src/Economicon.Render/OffscreenTarget.cs:30`), so `new Window(app, title, width, height)` follows what is
  already there rather than adding an `app.CreateWindow` style beside it. Costs: a reader has to know
  `EventPump.Input` is one state rewritten, not a state per frame (it is said in the summary on the
  property), and a caller who keeps a reference across frames reads the later frame.
- (b) **One type that is pump and state at once** (`InputPump.IsKeyHeld(...)`, `InputPump.NextFrame()`). One
  type fewer, and no way to hold a stale state. But T5 has to write "the frame's input state" as JSON and
  `m4-render-core`'s frame report has to carry it, and goal.md speaks of "that frame's input state"
  throughout: a state that is not a thing of its own cannot be handed to either. Rejected.
- (c) **A state per frame, returned from the pump** (`InputState state = pump.NextFrame()`). The nicest to
  reason about - a frame's state can never change under the reader - and it is what the first draft did. It
  allocated 24 bytes a frame, which the allocation test caught (below); 24 bytes a frame is 3.5 KB a second at
  144 fps, a collection every few minutes, and design section 9 allows none. Rejected on that measurement.
**Sources:** `src/Economicon.Render/OffscreenTarget.cs:30-42` and `src/Economicon.Render/TexturedQuad.cs:35`
(the constructor-takes-the-App pattern the spike shipped); `src/Economicon.Testing/Allocation.cs:24-47` (what
the allocation helper counts); the red and green runs of the allocation test quoted under *The allocation test
came first*; `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:48-54` with
`PresentationAssembly.cs:13-25` (the test that already holds a presentation assembly's declared public API to
naming no SDL type - it passes, so no SDL type is in any new signature).
**Chosen:** (a). Names: `Window` (`Width`, `Height`, `WidthInPixels`, `HeightInPixels`, `DisplayScale`,
`Visible`, `Focusable`, `Resize`, `Dispose`), `EventPump` (`Input`, `NextFrame`), `InputState`
(`WindowCloseRequested`, `WindowFocused`; keys, mouse and pads join it in T3 and T4), `InjectedInput`
(`RequestClose`, `LoseFocus`, `GainFocus`; the rest in T3 and T4). No SDL type appears in any of them: the
window's handle and id are internal, and the event a frame drains never leaves the assembly.
**What a close request and focus look like in the state:** the close request is true in the frame that read it
and false in the next frame with nothing waiting, because a request is an event and not a condition; focus is
a condition and carries over until a focus event changes it. A host that means to quit remembers the request
itself - one line - and that is cheaper than the engine guessing when to forget it.
**One window:** window events are applied whichever window they name, because a goal with one window at a time
(goal.md *Out*) has nothing to tell apart. A second window would make the pump filter by
`SDL_WindowEvent.windowID`, which `InjectedInput` already fills.

### Decision: the window's logical size, its size in pixels and its display scale (T2, 2026-12-09)
**Options:**
- (a) **Report all three, logical units as the size a caller gives and reads back.** `SDL_GetWindowSize`,
  `SDL_GetWindowSizeInPixels` and `SDL_GetWindowDisplayScale` are three calls that allocate nothing (T1's
  signature record), so three properties cost a frame nothing, and each has a reader: a game lays its interface
  out in logical units, `m4-render-core`'s swapchain and every pixel it draws want the pixel size, and the
  scale is what tells a view how large to draw text. `Resize` takes logical units, the same units the
  constructor does, so a caller never mixes the two.
- (b) **Report pixels only**, and let a caller multiply. Smaller, and it is what a renderer wants - but then a
  window created at 640 by 360 on a display scaled to 150% reads back 960 by 540, which no caller asked for,
  and the *Done when* item's "the pixel size equals the logical size times the display scale" could not be
  stated at all. Rejected.
**Sources:** the signatures and their zero-allocation measurements in T1's bindings record above;
`tmp/t1/sdl/SDL_video.c:3347-3363` (SDL falls back to logical size times the display mode's pixel density where
a driver reports neither, which is what the offscreen driver does) and `:832`, `:890` (both forced to 1.0 when
a driver leaves them unset); the runs below.
**Chosen:** (a).
**Measured.** Offscreen driver, this PC: a 320 by 180 window reads 320x180 logical, 320x180 pixels, display
scale 1 - so on every build server the "within one pixel" relation holds trivially, exactly as T1 predicted.
On the owner's PC through the system's own driver (`SDL_VIDEO_DRIVER=windows`): a 640 by 360 window read
640x360 logical, 640x360 pixels, display scale 1, and after a resize 960x540 logical and 960x540 pixels. His
display runs at 100%, so the scale is 1 there too and a scale other than 1 is still unexercised anywhere; that
is a follow-up below, not something this goal can measure without changing his display settings.

### Decision: how the test fixtures satisfy SDL's thread rule (T2, 2026-12-09)
T1 chose "the `App` is owned by the thread that creates it, and the fixtures are `[NonParallelizable]`"; this
task built the mechanism and found what it costs a fixture.
**Options:**
- (a) **Each fixture creates and disposes its own `App` in `[OneTimeSetUp]`/`[OneTimeTearDown]`, and every
  fixture that touches SDL is `[NonParallelizable]`.** T1 measured that NUnit runs every non-parallelizable
  fixture on one worker thread, in order, with that fixture's set-up and tear-down on the same thread, so the
  App is created and used on one thread throughout and SDL is started and shut down once per fixture. Costs
  nothing worth counting now that no GPU device is created: the whole project's 32 tests run in 2 s, and an
  `App` without a device is created in about 30 ms against the 0.3 to 17 s a device took
  (`work/m4-gpu-spike/progress.md`, T2).
- (b) **One `App` for the whole assembly**, in a `[SetUpFixture]`. Fewer SDL starts, but then no test can
  check what happens when SDL cannot start, or when a driver is named, because a driver is chosen when the
  video subsystem starts; `AppVideoDriverTests` needs an App of its own per case.
**Sources:** T1's `tmp/t1/nunitthreads` result quoted above; `quality/TestAssemblyInfo.cs` (the repo runs
fixtures in parallel by default); `tests/Economicon.Platform.Tests/AppTests.cs:11-18` (the fixture pattern the
spike shipped, followed here); `src/Economicon.Testing/Allocation.cs:68-80` (the allocation helper refuses a
fixture NUnit may run beside others, so `[NonParallelizable]` is required there anyway); the runs below.
**Chosen:** (a). Five fixtures, each `[NonParallelizable]` with an App of its own. The mechanism is
`App.RequireOwningThread`, which every window, pump and injection-setup call passes through: it compares
`Environment.CurrentManagedThreadId` against the thread the App was created on and throws naming both. The
check is an integer comparison, so a frame that pumps pays nothing for it, and `WindowThreadTests` shows a
create, a size read and a resize from another thread all failing.
**Why the tests needed a project of their own:** the macOS build server creates no GPU device off a program's
main thread, so its gate runs a solution filter that leaves out every test project that needs one
(`.github/macos-gate.slnf`, `tests/Economicon.Quality.Tests/GateSolutionTests.cs:18-32`), and
`tests/Economicon.Platform.Tests` is one of them. Window and input tests have to run on all three servers with
none skipped, so they went into `tests/Economicon.Platform.WindowAndInput.Tests`, which creates no device and
is in the macOS filter; it also has `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>`, which
`Allocation.Measure` requires of its host. See questions.md A3.

### Decision: how the visible window is shown without taking the keyboard (T2, 2026-12-09)
**Options:**
- (a) **Create the window unfocusable** (`SDL_WINDOW_NOT_FOCUSABLE`, a `focusable` parameter on `Window`) and
  set `SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN` to 0 in the test. Measured on the owner's PC under the system's own
  driver: the window opened, was resized and closed, and the pump never saw a focus event - the keyboard stayed
  where it was. It is also a real capability a host needs, not a test fixture: a window shown beside another
  application is exactly what it is for.
- (b) **The hint alone.** It is what the system's driver reads when it shows a window, but it is global state
  with no owner, and a shipped game cannot ask for a window that never takes focus without it. Kept as well
  as (a), not instead of it.
- (c) **Run the visible window as an `[Explicit]` test** the owner runs by name, as goal.md's *How the owner
  will check it* suggests. Measured and rejected: `scripts/check.ps1` reads the TRX and counts any outcome that
  is not Passed or Failed as a problem (`scripts/check.ps1:119`), and an `[Explicit]` test is reported
  `NotExecuted`, so the gate went red - `AWindowShownOnScreen_OpensResizesAndClosesWithoutTakingTheKeyboard:
  NotExecuted (tests must pass, not be skipped or inconclusive)`. The same applies to `[Ignore]` and
  `[Platform]`.
**Sources:** `tmp/t1/sdl/SDL_video.c:3462-3468` (where a driver has no `ShowWindow` of its own, SDL gives the
shown window the mouse and keyboard focus itself, whatever its flags say - which is the offscreen driver's
case and so every build server's); `:2226` and `:2366` (`SDL_WINDOW_NOT_FOCUSABLE` is a creation flag);
`scripts/check.ps1:112-121` (what the gate does with a test that did not run); the three runs quoted under
*Evidence*.
**Chosen:** (a) and (b), in one test that runs everywhere and skips nothing. The test asks for a visible,
unfocusable window and then asserts whether the keyboard was taken **against what the driver in use can do**:
under the offscreen driver SDL takes it (there is no window manager to ask), under a real driver it must not.
So the build servers assert offscreen's documented behaviour and the owner's PC asserts the thing that matters
to him, with no branch in the test body and nothing skipped. The owner's run names the driver in SDL's own
environment variable: `SDL_VIDEO_DRIVER=windows dotnet test tests/Economicon.Platform.WindowAndInput.Tests
--filter "FullyQualifiedName~AWindowShownOnScreen"`.
**Why `App` took a `videoDriver` parameter:** the App the spike shipped always asks for `cocoa,offscreen`,
which draws nowhere; a window a person looks at needs the system's driver. The parameter is tested on all
three servers against `dummy`, a driver every system has and that is not the App's own default
(`AppVideoDriverTests`), so the non-default path is not left to the owner's PC alone.

### The allocation test came first
Written before the pump, against the API as designed, and red twice: first because no `EventPump` existed, then
- with the simplest pump that compiles, one `InputState` per frame - with a number:

```
Assert.That(allocated, Is.Zero)
  Expected: 0
  But was:  24576
```

24,576 bytes over 1,024 measured frames is 24 bytes a frame, the one input state that draft made per frame.
The pump now keeps one state and rewrites it, and the same test reads **0 bytes** over 64 warm-up and 1,024
measured frames with a hidden window and nothing waiting. A second test injects three window events a frame
into the same 1,024 frames and also reads **0 bytes**, with the last frame's state asserted so that a run which
drained nothing cannot pass. Both are fast-tier (36 ms together).

### Evidence
- Fast check: `GREEN in 84.4s` (build 28.0 s, fast tests 50.7 s, guard scan 5.4 s) at the end of the session,
  and green at every commit before it. The whole new test project: `Passed! - Failed: 0, Passed: 32,
  Skipped: 0, Total: 32, Duration: 2 s`, slow tests included.
- The tests that prove each acceptance item: `WindowTests` (created with a title and a size, hidden,
  resized and read back, pixel size against logical size times display scale, display scale above zero,
  disposed and another made, argument checks), `WindowThreadTests` (create, read and resize from another
  thread), `AppWithoutAGpuDeviceTests` (SDL's video subsystem up with no GPU backend or device),
  `AppVideoDriverTests` (a named driver, and one SDL does not have), `InjectedWindowEventTests` (each of the
  close request, focus lost and focus gained absent from every input state until the pump runs and present in
  the first one after; the close request gone in the next frame; focus held; injection from another thread),
  `EventPumpAllocationTests` (0 bytes with nothing waiting and with events waiting),
  `VisibleWindowTests` (the window on screen).
- Looked at, not only tested: the visible-window run on this PC through the system's own driver put a real
  window up, and the test printed what it read - `video driver: windows, 2787321 frames in 0.5 s, keyboard
  focus: False`, `640x360 logical, 640x360 pixels, display scale 1`, `resized: 960x540 logical, 960x540
  pixels`. The same test under the offscreen driver printed `video driver: offscreen, 3285424 frames in 0.5 s,
  keyboard focus: True`. The frame counts are the empty pump run uncapped: about 0.18 microseconds a frame
  against the 0.1 ms budget, before the state update T3 and T4 add.
- CI on the goal branch: see the run recorded at the end of this entry.

### What the build servers found that this PC could not (T2, 2026-12-09)
The first full CI run of the task, 48381462346, was red on macOS ARM64 and told us something no Windows run
could: **every window creation failed there** with `SDL could not create a 320 by 180 window titled
"Economicon allocation test": Could not initialize OpenGL / GLES library`, and because the first fixture's
set-up threw, its tear-down never disposed its `App`, so every later fixture failed with "SDL is already
running in this process".

The cause is in SDL, not in the test: a window created with no graphics flag is given its platform's default
graphics context, and on macOS that is OpenGL whenever the video driver can make a GL context
(`tmp/t1/sdl/SDL_video.c:290-296`, applied at `:2513`). The offscreen driver can, through EGL - but the macOS
build server has no OpenGL or EGL library to load, so `SDL_GL_LoadLibrary` failed and took the window with it.
On Windows and Linux `SDL_DefaultGraphicsBackends` returns nothing, which is why this PC never saw it.

The fix says outright what the engine wants: the window is created with `SDL_CreateWindowWithProperties` and
`SDL_PROP_WINDOW_CREATE_EXTERNAL_GRAPHICS_CONTEXT_BOOLEAN` set (`SDL_video.c:2417`, `:2513`), which is the
truth of it - the engine draws through SDL's GPU device and never wants a context of SDL's own making. The
property is read only for that decision and for a field on the window, nothing else
(`grep external_graphics_context` over SDL's video sources). Creating the window through properties also puts
the title, size, hidden and focusable in one place instead of a flag word.

Measured again on this PC after the change: the hidden-window tests and both allocation tests unchanged (0
bytes), and the window on screen through the system's own driver still opens, resizes, closes and never takes
the keyboard - `video driver: windows, 235450 frames in 0.5 s, keyboard focus: False`, `640x360 logical,
640x360 pixels, display scale 1`, `resized: 960x540 logical, 960x540 pixels`. The frame count fell from
2,787,321 to 235,450 for the same half second, which is 2.1 microseconds a frame: a real window with no
graphics context of SDL's making keeps asking to be painted, and every pump answers. Still about a fiftieth of
the 0.1 ms budget, and `m4-render-core` will satisfy those paint requests by drawing.

The Windows x64 job of the same run was red for something this task did not touch:
`ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame: System.TimeoutException : git
add --all was stopped after 00:01:00`, the hosted-runner starvation `.github/workflows/ci.yml` already warns
about for tests that start their own builds. Linux x64 and the NativeAOT job were green.

**The run after the fix, 48384756340:** Linux x64 **green**, Windows x64 **green** (so the Windows red above
was indeed that flake), NativeAOT **green**. The macOS ARM64 job never started: it sat queued for 22 minutes
(19:20:44 to 19:43:00) and the hosted queue cancelled it, which `docs/agents/workflow.md` says is not a failed
job to act on, and `compare-trails` then failed for want of its trail. 

**The run that settles it, 48389449907** (the same code, pushed again so the macOS runner got another slot):
**all three OS jobs green** - Windows x64, Linux x64 and macOS ARM64 - and the NativeAOT job green. macOS read
`[ok] tests (all) 403.9s`, `GREEN in 444.5s`, with no problem line: the gate reports any test that is not
Passed or Failed (`scripts/check.ps1:112-121`), so none of the window, pump, injection or allocation tests was
skipped there. That server is also the one that failed inside those very tests before the fix, which is the
proof it runs them.

### Reasons for the two "Notes for review" lines this task added
- `.github/macos-gate.slnf`: the new test project creates no GPU device, so the macOS gate must check it;
  without the line the window and input tests would not run there at all.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares the window, the pump, the frame's input state
  and injection, and changes `App`'s constructor and the two GPU properties (now nullable, because an App
  without a device has no backend and no device name).

### Follow-ups noticed
- A display scale other than 1 is exercised nowhere: the build servers' offscreen driver forces 1, and the
  owner's display runs at 100%. The relation between logical size, pixel size and scale is asserted on both,
  but a scaled display would be the real test; whoever has one runs the visible-window test there.
- `Economicon.Render`'s `TexturedQuad` now reads the backend through `App.DeviceBackend`, which throws where
  there is no device, rather than through the public `GpuBackend`, which is nullable. Nothing else in the
  engine reads it.
- A second window would need the pump to filter window events by window id; `InjectedInput` already fills it.

## Merge hygiene (orchestrator note, 2026-12-10T12:56Z)

Three lanes merge into main in parallel. Put any new benchmark scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` partial, and keep edits to shared lists (engine suite scenario list, PublicAPI files, baselines.jsonl, .github/macos-gate.slnf) to appended lines.

## 2026-12-10: T3, keys and the mouse in the frame's input state

Done. The pump now drains key and mouse events into the frame's state: keys held, pressed and released;
the mouse's position, its movement, its buttons held, pressed and released, and the wheel. Injection covers a
key down, up and the system's own repeat, mouse movement, a button down and up, and wheel motion.
`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 41.1s` (build, fast tests, guard scan), with the two
"Notes for review" lines T2 already explained.

### Decision: key identity - physical key, layout key, or both (T3, 2026-12-10)
**Options:**
- (a) **The physical key alone, as a `Key` enum mirroring the USB keyboard usage page.** SDL's own guidance
  splits keyboard use four ways and puts a game's controls squarely in the first: "Many games just want to
  treat a keyboard not as a way to input text, but just as a joystick that has a *lot* of buttons... you want
  the *physical* location of a key, regardless of what symbol is printed on the key. After all, on a French
  keyboard, instead of 'WASD', you'd press 'ZQSD', and on a Hiragana keyboard 'てちとし'. Same locations on
  the keyboard, totally different symbols. For these, you want SDL_Scancodes" (BestKeyboardPractices, read
  this session). That is exactly what a binding stored in pack data has to survive: the player who switches
  layout, or plays the same install on a second keyboard, keeps their controls where their fingers are. The
  same document names the two things this goal does *not* need: the symbol on a key ("press I for inventory",
  its `SDL_Keycode`) and text entry, which it says must never be built from key events at all
  ("Unicode is hard!... you should *not* be using key press events"); text entry is M5's and out of scope here.
  The cost is that showing a player the symbol their own keyboard prints needs a second step, which the same
  document gives: `SDL_GetKeyFromScancode` then `SDL_GetKeyName`, both read on demand and never per frame.
- (b) **Both identities in the state**, every event recorded under its physical key and its layout key.
  Twice the sets to clear and fill each frame, twice the width in the JSON T5 writes, and a binding def would
  have to say which of the two it means - a modder-facing choice (goal.md: "The binding def is modder-facing.
  Its shape is costly to change once mods ship it; keep it small"). Nothing in the goal reads the layout key:
  the one *Done when* item about names is T7's "a binding def with an unknown key or button name", which
  names the engine's own key names, not a layout's. Rejected as the larger, costlier shape for a reader that
  does not exist.
- (c) **The layout key alone.** A binding saved as "W" would move to another physical key the moment the
  player switched layout, and on a French keyboard the player's own saved controls would land under their
  right hand. Rejected: it is the failure the SDL document opens with.
**Sources:** `https://raw.githubusercontent.com/libsdl-org/sdlwiki/main/SDL3/BestKeyboardPractices.md`
(SDL3's "Best keyboard practices", fetched this session); `SDL_scancode.h` (fetched this session): "An SDL
scancode is the physical representation of a key on the keyboard, independent of language and keyboard
mapping... The values in this enumeration are based on the USB usage page standard", and
`SDL_SCANCODE_COUNT = 512`; `SDL_events.h` (`tmp/t1/sdl`), `SDL_KeyboardEvent` carrying `scancode` ("SDL
physical key code") and `key` ("SDL virtual key code") side by side, so either is free to read from the event;
`SDL_keyboard.h:210-231`, `:333` for the on-demand name path.
**Chosen:** (a). `Key` (`src/Economicon.Platform/Key.cs`) names every key of the USB keyboard usage page -
`Key.Unknown` plus scancodes 4 to 231 - with each member's value equal to the scancode, so no translation
table exists to go wrong. The members are the engine's own words (`Key.Digit1`, `Key.Keypad1`,
`Key.LeftControl`, `Key.NonUsBackslash`), which is also what T7's binding defs will parse, and no SDL type
appears in the public API.
**Where the mirror stops, and why there:** at `Key.RightGui` (231), the end of the usage page. Everything SDL
numbers above it is SDL's own addition - media transport, browser buttons, a phone's call keys
(`SDL_SCANCODE_MEDIA_PLAY` 262 through `SDL_SCANCODE_ENDCALL` 290) - which goal.md puts out of scope and no
game binds. The whole page is mirrored rather than a hand-picked part of it, including the keys only a
Japanese, Korean or Brazilian keyboard has (`International1` to `Language9`): any cut inside the page would
leave some player's real key unbindable, and each key costs one line of data. A key outside the page is in no
set at all - held, pressed and released all read false - which `KeySet.IsAKey` is the single place deciding
(`PressKey_ForAKeyTheEngineDoesNotName_ChangesNoKeyInTheState`).

### Decision: mouse coordinates and how the display scale applies (T3, 2026-12-10)
**Options:**
- (a) **The window's own units, as the system reports them.** SDL's high-DPI document states the rule for
  every interface it offers: "Interfaces provided by SDL uses the platform's native coordinates unless
  otherwise specified", and the mouse events say "X coordinate, relative to window" - the same space
  `SDL_GetWindowSize` reports, which `Window.Width` already hands over. So the position needs no conversion
  at all, and a caller laying an interface out in logical units compares the two directly.
- (b) **Pixels, converted in the pump.** The same document forbids the obvious conversion: "Do not attempt to
  calculate the pixel size manually by using the value returned by `SDL_GetWindowPixelDensity()` and
  multiplying it by the window dimensions. Doing so can result in subtle rounding errors, as SDL's video
  backends use platform-specific calculations"; there is no per-event pixel coordinate to read instead, so the
  pump would do exactly the multiplication the document warns against, every event, and hand a caller numbers
  that do not line up with `Window.WidthInPixels`. Rejected.
**How the scale applies, exactly.** The factor between a mouse position and a pixel is the window's *pixel
density* (`WidthInPixels / Width`), not its display scale. The document separates them: for a 3840x2160
monitor at 200%, a macOS window with the high-density flag has pixel density 2.0 and display scale 2.0, while
the same window on Windows has pixel density **1.0** and display scale 2.0 - "The Windows and Android
coordinate system always deals in physical device pixels... The macOS and iOS coordinate system always deals
in window coordinates". So a caller wanting the mouse in pixels multiplies by `WidthInPixels / Width`, which
is said on `InputState.MouseX`; the display scale `Window.DisplayScale` already reports is for how large to
draw, not for where the mouse is. No new member is needed for either.
**Position comes from motion events only**, as it does inside SDL: a button and a wheel event carry a position
too, but SDL fills those from the last motion it saw, so a frame that saw no motion has no new position to
take. The position therefore carries over between frames (it is where the pointer still is) while the movement
and the wheel belong to their frame alone and read zero in the next.
**Sources:** `https://raw.githubusercontent.com/libsdl-org/SDL/main/docs/README-highdpi.md` (fetched this
session, quoted above, with its macOS/Windows table); `SDL_events.h` (`tmp/t1/sdl`), `SDL_MouseMotionEvent`
(`x`, `y` "relative to window", `xrel`, `yrel` "relative motion"), `SDL_MouseButtonEvent` and
`SDL_MouseWheelEvent`; `SDL_mouse.c:789-793` (`tmp/t1/sdl`), where SDL computes `xrel` for absolute motion as
`x - mouse->last_x` - which is why `InjectedInput.MoveMouse` takes the movement as its own argument instead of
working it out: the two differ when something clamped the pointer at the window's edge
(`ConstrainMousePosition`, `SDL_mouse.c:715-727`).
**Chosen:** (a), in floats, as `MouseX`, `MouseY`, `MouseMovementX`, `MouseMovementY`, `WheelX`, `WheelY`.
Separate numbers rather than a vector type: presentation is free to use floats (goal.md *Decisions already
made*), and plain numbers keep T5's JSON and the public API free of a type nobody asked for yet.

### Decision: the layout that holds keys and buttons at zero bytes a frame (T3, 2026-12-10)
**Options:**
- (a) **One bit a key, in a four-word set (`KeySet`), and one bit a button in a `uint`.** Three sets of 32
  bytes for the keyboard and three numbers for the mouse, all created once with the state and never again, so
  a frame allocates nothing and touches 96 bytes rather than scattered memory. Clearing what belongs to one
  frame is `Array.Clear` over four words, and the focus-loss rule ("every held key reads released") is four
  `|=` and a clear - the same shape as the mouse's `_buttonsReleased |= _buttonsHeld`, so keyboard and mouse
  read alike.
- (b) **`bool[232]` a set.** Simpler indexing with no bit arithmetic, and the clearing cost is still nothing
  against the budget (two 232-byte clears a frame). But the sets grow to 1,392 bytes from 96, and the
  focus-loss rule becomes a 232-step loop where the bit set does it in four steps - and the mouse would still
  want a mask, so the two halves of one state would be written two different ways.
**Measured** (this PC, Release, the owner's machine in normal use): the allocation test over 1,024 frames with
a burst of 14 injected events a frame reads **exactly 0 bytes**
(`NextFrame_WithKeysMouseAndWheelWaitingEveryFrame_AllocatesNothing`). The same burst through the public API
in a scratch Release program over 4,096 frames: **0 bytes, 0 generation-0 collections**, median **0.0008 ms** a
frame, 99th percentile 0.0012 ms, maximum 0.0104 ms under the system's own `windows` driver, and median
0.0010 ms, maximum 0.0063 ms under `offscreen`. That is about 1/100th of the 0.1 ms the epic allows a frame,
with T4's pads and T7's action resolution still to come.
**Chosen:** (a). `KeySet` is `internal`, so no bit layout appears in the public API and it can change without
a declared-API change.

### What the look through the public API showed (T3, 2026-12-10)
A scratch Release program (`tmp/t3/look`, not committed) drives the engine through its public API with the
system's real `windows` video driver and a hidden 640x360 window, injects the burst above, and prints the
state each frame. It read:

```
SDL 3.5.0 (SDL-3.5.0-ea7a2da), video driver asked for: windows
window 640x360 logical, 640x360 pixels, display scale 1
before the pump: keys held [] pressed [] released []
the frame after the burst: keys held [W] pressed [W,Space,LeftShift] released [Space,LeftShift]
the frame after the burst: mouse 64,28 moved 8,4 buttons [Left] wheel 0,2 focused True closeRequested False
the next quiet frame: keys held [W] pressed [] released []
the next quiet frame: mouse 64,28 moved 0,0 buttons [Left] wheel 0,0 focused True closeRequested False
after losing the keyboard: keys held [] pressed [] released [W]
after losing the keyboard: mouse 64,28 moved 0,0 buttons [] wheel 0,0 focused False closeRequested False
```

Every rule of the goal item is visible in those lines: the burst is absent until the pump runs; `W` is pressed
once and then only held; `Space` pushed and let go inside the frame is pressed and released and never held;
the repeat of `W` is no second press; three motions add up to a movement of 8 by 4 and leave the pointer where
it ended; the movement and the wheel are zero in the quiet frame while the position stays; and losing the
keyboard reads `W` and the held button as released. The same run under `offscreen` printed the same state.

### Evidence
- `scripts/check.ps1`: `GREEN in 41.1s`.
- `KeyboardInputTests`, 18 tests (the cross-thread one below among them): the next-frame rule for a key ("absent from every input state until the
  pump runs"), press, hold, release, a press and release inside one frame, the system's key repeat (both in a
  later frame and in the same frame as the press), two keys told apart, five keys across the page each holding
  alone, a key the engine does not name changing nothing, focus loss releasing every held key, and a key
  injected between two frames landing in the first frame after it and never later.
- `MouseInputTests`, 21 tests: the same next-frame rule for movement, a click and the wheel; position and
  movement; several motions in one frame adding up; movement zero in a quiet frame while the position stays;
  button press, hold, release and a click inside one frame; each of the five named buttons alone; a button the
  engine does not name; wheel notches adding up and clearing; focus loss releasing a held button; and a click
  injected between two frames.
- `PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame`: a thread of its own
  presses and releases all 213 named keys while the pump runs; each key is counted pressed exactly once and
  released exactly once, so nothing was lost and nothing seen twice. **Proved it can fail**: with
  `_keysPressed.Clear()` taken out of `BeginFrame`, it reports 999 presses a key and stops at its frame cap
  ("Expected: less than 1000, But was: 1000"). The cap is why that mutation fails the test rather than
  hanging it.
- `EventPumpAllocationTests`, 3 tests, the new one with keys, a key repeat, three mouse motions, two buttons
  and two wheel notches a frame: 0 bytes over 1,024 measured frames.
- The red runs: 15 of 17 keyboard tests failed on their assertions before the pump translated key events
  (`WasKeyPressed(Key.W)` "Expected: True But was: False"), and 14 of 21 mouse tests before it translated
  mouse events (`MouseX` "Expected: 120, But was: 0"). One of those reds was a real finding rather than
  missing behavior: `IsKeyHeld` threw `IndexOutOfRangeException` for a key outside the page, which is why the
  range rule lives in `KeySet` and the read side answers false instead of throwing on a frame path.

### Reason for the "Notes for review" line this task added
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares `Key` and `MouseButton`, the frame's key and
  mouse reads, and the key, mouse and wheel injection. (The `.github/macos-gate.slnf` note is T2's.)

### Follow-ups noticed
- The mouse's position is not reported in pixels by the engine; the conversion is one multiplication a caller
  makes, said on `InputState.MouseX`. If `m4-render-core` or the UI wants it often, a `MouseXInPixels` pair or
  a `Window.PixelDensity` would be the place, and `SDL_GetWindowPixelDensity` is the call for it.
- Nothing yet reads a key's or button's printed symbol. The path is `SDL_GetKeyFromScancode` then
  `SDL_GetKeyName`, on demand and never per frame; whichever goal shows a player their bindings builds it.
- `InputState` ignores which mouse or keyboard an event came from (`which`), so two keyboards on one PC are
  one keyboard to the engine. That is what a game wants; a local-multiplayer goal that wants otherwise would
  key the sets by device.

## 2026-12-10: T4, gamepads come and go, with their buttons and axes

The frame's input state now carries the machine's gamepads: `InputState.GamepadCount`, `GamepadAt(int)` and
`FindGamepad(GamepadId)` hand back a `Gamepad` with its id, the name its device reports, whether it is still
plugged in, whether it arrived this frame, its buttons held, pressed and released, and its six axes. A pad is
injected as an `InjectedDevice` (`PressButton`, `ReleaseButton`, `MoveAxis`, `Unplug`), and a device the engine
does not read is plugged in with `asGamepad: false`. `App` starts SDL's gamepad subsystem only when it is asked
to, and the pump takes the structured log a host hands it.

### Decision: the id a gamepad keeps across being pulled out and plugged in again (T4, 2026-12-10)
**Options:**
- (a) **SDL's own instance id, and a re-added pad is a new pad.** SDL hands every device an id from one
  process-wide counter that only ever counts up: `SDL_GetNextObjectID` is `SDL_AtomicIncRef(&last_id) + 1`,
  and it skips 0 if it ever wraps (`src/SDL_utils.c:136-145`); the virtual-device driver takes its id from
  that same call (`SDL_virtualjoystick.c:313`), as every driver does. So an id is never given to a second
  device, and a pad plugged back in arrives under a new one. Measured in T1's probe and again by
  `AddGamepad_AfterTheSameDeviceWasUnplugged_ArrivesAgainUnderANewId`: the second id differs from the first,
  and the state carries nothing under the first any more.
- (b) **An id of the engine's own, kept across removal by matching the device** (its name, or SDL's GUID).
  SDL's GUID for a device with no USB vendor id holds only the first nine characters of its name plus a
  checksum SDL is allowed to ignore when it matches (`SDL_joystick.c:3152-3193`,
  `SDL_PrivateMatchGamepadMappingForGUID` called with `match_crc` false, `SDL_gamepad.c:1462-1473`), so two
  pads of the same model would be one device to such a scheme - and two pads of the same model is exactly the
  case a seat-per-pad game has to get right. It would also have to decide how long a pulled-out pad's id is
  held, which is a game's question (which seat a player keeps), not the engine's.
**Sources:** the files and lines above, read at the revision the package ships (`tmp/t1/sdl`, fetched in T1
from `https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/`, plus `src/SDL_utils.c` fetched this session
into `tmp/t4/sdl`); the tests named above and T1's probe run.
**Chosen:** (a), as `GamepadId`, a `readonly struct` over the number. A host that wants a player to keep a seat
across a cable being pulled out builds that on top, where it can ask the player; the engine states the plain
fact that this is a different device arriving. Each frame's state carries a pad pulled out for exactly one
frame, disconnected with everything released, so a host sees it go once.

### Decision: the axis range, and where a dead zone goes (T4, 2026-12-10)
**Options:**
- (a) **-1 to 1 for a stick, 0 to 1 for a trigger, in floats, with no dead zone anywhere in the engine.** The
  engine divides what the system reports (a whole number of 32767ths) by its full travel and clamps the
  negative end, so a stick's extremes read exactly -1 and 1. Nothing is taken out: a frame reports where the
  stick stood. goal.md *Moddability* asks for engine numbers a game or mod would tune to be passed in by
  whoever builds the host; with no dead zone in the engine there is no number to pass, and the host (or a
  tunable in a pack, once M3's are here) owns the one it wants. A dead zone is also not one number: a radial
  dead zone on a stick pair, a per-axis one, and a trigger's threshold are different shapes, and which feels
  right is a game-design question (goal.md *Out*: "Choosing which key does what in any game").
- (b) **A dead zone in the engine, with a default.** Every game would then live with the engine's shape of
  dead zone and could only change its size. Worse, the frame's state would no longer say where the stick
  stood: a host drawing a stick's position, or a replay, would have the engine's filtered number and no way
  back to the real one. SDL itself says the filtering belongs above the device layer: a stick's values "are
  centered within ~8000 of zero, though advanced UI will allow users to set or autodetect the dead zone, which
  varies between gamepads" (`SDL_gamepad.h:209-216`), and it offers no dead-zone call of its own.
- (c) **The system's own whole numbers (-32768 to 32767) on the public API.** It is what SDL gives and costs
  nothing to pass on, but it puts SDL's units in the engine's API (goal.md *Decisions already made*: no SDL
  type or convention shows in it) and hands every caller the same division to write.
**Sources:** `SDL_gamepad.h:209-216` (the ranges SDL reports and whose job the dead zone is: "Trigger axis
values range from 0 (released) to SDL_JOYSTICK_AXIS_MAX... Note that this is not the same range that will be
reported by the lower-level SDL_GetJoystickAxis"); `SDL_gamepad.c:1717-1734` (a trigger output runs from 0 to
the axis maximum, a stick's over the whole range);
measured here: `MoveAxis_InTheFirstFrameAfterIt_StandsWhereItWasMoved` over six axes and seven values.
**Chosen:** (a). `Gamepad.Axis` returns a float and says on itself that no dead zone was taken out. Floats are
allowed here: presentation carries no sim tier (goal.md *Decisions already made*).
**What this cost to get right.** A trigger of an *injected* pad first read 0.5 where 0 was injected
("Expected: 0.0f +/- 3.05185094E-05f, But was: 0.499984741f"), because SDL's mapping puts a device axis's whole
travel onto a trigger's 0 to 1, and a virtual device's axis rests at its minimum. `InjectedDevice.MoveAxis`
now moves a trigger to the other end of the device's travel, so whatever is injected is what the frame reports
for every axis, and a trigger nobody touched reads 0 (seen in the run under *Evidence*).

### Decision: how an injected gamepad is made, and the one thing it cannot show (T4, 2026-12-10)
**Options:** T1 settled this - SDL's virtual joystick (`SDL_AttachVirtualJoystick`), because a pushed
`SDL_EVENT_GAMEPAD_ADDED` names a device SDL does not have, so it has no name, no buttons and no axes. What T4
had to settle was the shape and the two things that follow from it.
- (a) **One virtual device per injected pad, declared with every button and axis the engine names, in the
  system's own order.** SDL writes the pad's mapping from what the device declares, walking the buttons in
  their own numeric order and giving each the next free number on the device (`SDL_virtualjoystick.c:793-962`,
  `VIRTUAL_JoystickGetGamepadMapping`), so with all fifteen buttons and all six axes declared a button's
  number on the device *is* the button. The engine's own code then gets exercised end to end: the device is
  really there, the pump opens it, SDL translates its joystick events into gamepad events through the mapping,
  and the state is built from those - the translation is the part a mistake would hide in.
- (b) **Push `SDL_EVENT_GAMEPAD_BUTTON_DOWN` and friends straight onto the queue**, as the keyboard and mouse
  do. It is a real path for those two (SDL's own backends push exactly those events), and it would reach one
  case (a) cannot. But it would skip SDL's joystick-to-gamepad mapping, which is the one piece of translation
  a pad has and the one worth testing; goal.md's risks call that "injection that skips the real path".
**Sources:** `SDL_virtualjoystick.c:160-196` (the device's name is copied with `SDL_strdup`, so the bytes only
have to outlive the call), `:793-962` (the mapping it writes), `:799` (a device whose type is not
`SDL_JOYSTICK_TYPE_GAMEPAD` gets no mapping at all); `SDL_joystick.c:2960-2990` (only a device the app holds
open is read, which is why the pump opens each pad and `InjectedDevice` holds the device open);
`SDL_joystick.h:542` ("safe to call this function from any thread"); the tests named under *Evidence*.
**Chosen:** (a), as a public `InjectedDevice(App app, string name, bool asGamepad = true)`. It hangs off the
`App` rather than off `InjectedInput` because a gamepad belongs to the process, not to a window - the same
reason `Window` and `EventPump` hang off the App - and because `asGamepad: false` is how a device the engine
ignores is plugged in.
**The one thing it cannot show.** A virtual device reports its *state* at each of the system's updates, so a
button pressed and released between two updates cancels out and the system sends nothing: a pad press and
release inside one frame cannot be injected at all. The behaviour itself is the mouse button's, proved there
(`PressAndReleaseMouseButton_InsideOneFrame_...`) and built the same way in `Gamepad`. A test for it was
written, seen to fail for that reason, and taken out rather than left to prove nothing.

### Decision: where a pad's name is read, and which name it is (T4, 2026-12-10)
**Options:**
- (a) **The device's own name, read once on the frame the pad arrives**
  (`SDL_GetJoystickName(SDL_GetGamepadJoystick(handle))`), kept on the `Gamepad` and never read again. T1
  measured a name at 64 bytes a call, which is why nothing reads one per frame; the allocation test below is
  what holds that.
- (b) **The name of the mapping SDL found for the pad** (`SDL_GetGamepadName`), the call most SDL programs
  show. Measured and rejected: two injected pads named "Economicon test pad one" and "Economicon test pad two"
  both read back as "Economicon test pad" - an earlier test's pad - because SDL caches mappings by a GUID that
  holds only the first nine characters of a name (`SDL_joystick.c:3182-3191`) and matches it with the
  checksum ignored (`SDL_gamepad.c:1462-1473`). For real hardware the two usually agree, since a mapping whose
  name is `*` falls back to the device's name (`SDL_gamepad.c:3890-3895`); for an injected pad they do not,
  and injection that cannot tell two pads apart is injection that proves nothing.
- (c) **Read the name on demand instead of keeping it.** It would cost a managed string on whatever frame a
  host asked, which is the trap the frame budget exists to stop.
**Sources:** the lines above; `work/m4-platform-input/progress.md` T1 (the 64-byte measurement); the failing
and then passing `PressButton_WithTwoPadsPluggedIn_HoldsItOnThatPadAlone`.
**Chosen:** (a). A device with no name at all reads "unnamed", as `App` already does for a GPU device.

### What else this task settled
- **The pump's log.** `EventPump(App app, JsonLinesLogger? log = null)`: a host hands the pump a logger and the
  pump says what it had to ignore. T5 fills it with the window and device events of each frame. This is why
  `Economicon.Platform` now has a project reference to `Economicon.Core`, which is the allowed direction (the
  rule is that nothing headless references presentation); `PresentationArchitectureTests` is the test that
  holds it and was updated to expect `Economicon.Core` among what a presentation test project reaches.
- **A device the engine does not read.** Every device arrives as a joystick first and SDL sends a second event
  only for the ones it has a gamepad mapping for (`SDL_joystick.c:2601-2650`), so the pump answers
  `SDL_EVENT_JOYSTICK_ADDED` by asking `SDL_IsGamepad`: a device with no mapping is logged once, as it
  arrives, and carried in no input state. The mapping is written before the event is handed over, so that
  answer is final. The same line is written if a pad SDL does say is a gamepad will not open, which would
  otherwise be a silent hole.
- **Focus loss and pads.** Losing the keyboard releases every held key and mouse button (goal.md names those
  two) and leaves pads alone, because `SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS` is on and pad events keep
  arriving while the window is unfocused - a hidden window never has focus, so without the hint no press
  would ever be seen on a build server (T1). A game that wants a pad to stop while it is not the front window
  is `m4-game-host`'s business, as T1's follow-up says.
- **How many pads.** No fixed limit: the array of pads starts at four and doubles if more arrive, which only
  happens when a device does, never in a frame that is only reading input. A pad pulled out leaves its object
  behind to be used again, so after the first of each, arriving and going cost nothing either.

### Evidence
- Fast check: `GREEN in 31.6s` (build 21.1 s, fast tests 8.6 s, guard scan 1.9 s). The whole window-and-input
  project: `Passed! - Failed: 0, Passed: 102, Skipped: 0, Total: 102, Duration: 3 s`.
- `GamepadInputTests`, 28 tests: a pad arriving with its id and name and in no state until the pump runs; a
  pad pulled out reading disconnected with its buttons released and its axes at zero, and gone the frame
  after; the same device arriving again under a new id; two pads told apart by id and by name; a button
  pressed, held, released, and in no state until the pump runs; each of five named buttons alone; a button and
  an axis the engine does not name; six axes over seven values; an axis in no state until the pump runs; a
  button injected between two frames landing in the first frame after it and never later; and a device that is
  no gamepad said once and carried in no state.
- **Proved the ignored-device test can fail**: with the condition in `IgnoreTheDeviceIfItIsNoGamepad` turned
  around, it reports "one line for the device, in the frame it arrived / Expected: property Length equal to 1 /
  But was: 0".
- The three red runs that were findings rather than missing behaviour, all three in the first run of the new
  tests: the trigger range (above), the pad name (above), and the press-and-release-in-one-frame case a
  virtual device cannot send (above).
- **Allocation, this PC, Debug, fast tier**: `NextFrame_WithEveryEventKindWaitingEveryFrame_AllocatesNothing`
  reads **exactly 0 bytes** over 1,024 measured frames after 64 warm-up frames, with a connected injected
  gamepad and, every frame, 6 key events, a key repeat, 3 mouse motions, 3 mouse buttons, 2 wheel notches,
  focus gained, a pad button going down or coming up, and two pad axes moving. A pad arriving is not in that
  burst: reading a device's name is one managed string, and a device arrives once rather than every frame. The
  other two allocation tests (an empty frame, a frame of window events) also read 0 bytes.
- **The gamepad subsystem costs 1,193.9 ms to start on this PC** with no pad plugged in, against 0.6 ms for
  the video subsystem (`tmp/t4/initcost`, Release, measured this session; `SDL_QuitSubSystem` 3.8 ms). That
  measurement is why `App` reads gamepads only when asked (questions.md, A7).
- **Looked at it, not only at the tests** (`tmp/t4/look`, Release, not committed): a program that plugs in a
  pad and a wheel through the public API and prints each frame's state. Two devices arrive and one pad shows
  up (`id 3 "Economicon look pad" connected=True added=True`); a button, the d-pad, a stick and a trigger move
  (`held: South, DpadLeft`, `leftX -0.750`, `rightTrigger 1.000`); the button is let go
  (`released: South`, `held: DpadLeft`); a second pad arrives beside the first (`id 5 "Second look pad"`); the
  first is pulled out and reads `connected=False`, `released: DpadLeft`, `leftX 0.000`; and the frame after
  that carries only the second pad, which has kept its place. The log held exactly one line:
  `{"world":1,"tick":0,"system":"","entity":"","level":"warn","category":"economicon.platform.input","message":"Ignoring the device Economicon look wheel (id 4): it is no gamepad"}`.
  A trigger nobody touched reads 0.000, which is what confirmed the trigger conversion above.

### CI on the three systems (run 48565138866, the commit that finished T4)
- **Windows x64: green. Linux x64: green** - `[ok  ] tests (all) 498.3s`, `GREEN in 576.0s`, which is the full
  gate including every gamepad test, none skipped (the gate counts a test that did not run as a failure). That
  settles the risk goal.md names under *Virtual gamepads* for the Linux build server: a pretend pad can be
  plugged in there, its buttons and sticks move, and it can be pulled out, exactly as on this PC. **The
  NativeAOT job is green too**, so the gamepad code is in the build games ship as, with trim warnings as
  errors.
- **macOS ARM64: the job never ran.** "The job was not acquired by Runner of type hosted even after multiple
  attempts", under GitHub's own notice that "jobs targeting macOS arm64 runners may experience longer queue
  times". That is the hosted queue, not a test: nothing of this task's ran there to pass or fail, and the
  hash-trail comparison then failed only because it was one trail short of four. The same run's macOS job was
  green on T3's commit (run 48556251418), so the system itself is fine. The next push re-runs all three, and
  the macOS evidence for the gamepad tests is recorded with it.
- Not from this task, and still open for the goal's *Gates* item: `check (windows-latest)` is failing on `main`
  itself (run 48549559950), and one earlier run of this branch lost the NativeAOT job to
  `apt-get install mesa-vulkan-drivers` answering "no installation candidate" (run 48556251418), which the run
  above shows was passing weather - that step installed cleanly this time.

### Reasons for the lines this task added under "Notes for review"
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares `Gamepad`, `GamepadId`, `GamepadButton`,
  `GamepadAxis` and `InjectedDevice`, the frame's three gamepad reads, and `App`'s and `EventPump`'s new
  parameters. (The `.github/macos-gate.slnf` note is T2's.)
- `tests/Economicon.Platform.WindowAndInput.Tests/EventPumpAllocationTests.cs`:
  `NextFrame_WithKeysMouseAndWheelWaitingEveryFrame_AllocatesNothing` was extended with a connected pad and
  renamed `NextFrame_WithEveryEventKindWaitingEveryFrame_AllocatesNothing`, which is what it now measures;
  the tests rule asks for an existing test to be extended before a near-duplicate is added.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: one expected set gained
  `Economicon.Core`, because `Economicon.Platform` now reaches it for the log. The rule the test exists for -
  nothing headless reaches presentation - is unchanged and still green.

### Follow-ups noticed
- A pad's buttons and axes beyond the fifteen and six a standard pad has (the paddles, a touchpad button, the
  share button) are in no set and read zero. Whichever goal wants an Elite or DualSense Edge paddle adds
  members to `GamepadButton` and widens the mask `InjectedDevice` declares; nothing else changes.
- Nothing reads a pad's player number (`SDL_GetGamepadPlayerIndex`) or its kind
  (`SDL_GetGamepadType`, which is what a host needs to show the right button symbols). Both are read once per
  device, beside the name, whenever a goal shows a player their pad.
- A pad pressed and released inside one frame cannot be injected (see the decision record). If a later goal
  needs that proved, the way is a pushed `SDL_EVENT_GAMEPAD_BUTTON_DOWN` for a pad that is really open, which
  is the event SDL's own translation pushes.
- `App`'s `readGamepads` being off by default (questions.md, A7) means a host that forgets it sees no pad.
  `InjectedDevice` refuses to plug a device in under such an App, which catches it in tests; a host reading a
  real pad has nothing that catches it yet. `m4-game-host` turning it on, and `econ`'s own report naming it,
  would close that.

## 2026-12-10: T5, the input state as JSON, and window, device, key and mouse events in the log

`origin/main` was already merged (nothing new on it since T4), so `blocked_by` stayed null.

What was added: `InputStateJson` writes a frame's state as one compact line of JSON on demand;
`InputState.Frame` says which frame a state is of; the window's and the gamepads' events are in the
structured log with that frame number, and every key and mouse event is too, at the level below debug, which
a host turns on by making its log at that level.

### Decision: how a frame's input state is written as JSON (T5, 2026-12-10)
**Options:**
- (a) **By hand with `Utf8JsonWriter`**, as `MetricJson` and `FieldImageJson` already do. Microsoft's own
  page calls it "a high-performance API for forward-only, non-cached writing of UTF-8 encoded JSON text", and
  says indentation happens only when `JsonWriterOptions` asks for it, so the default output is the compact
  one this wants. The state has no shape a serializer could walk anyway: its keys are a bitset
  (`KeySet`), its pads an array with a count, and the whole thing is one object the pump rewrites.
- (b) **Source-generated `System.Text.Json`**: a `partial class ... : JsonSerializerContext` with a
  `[JsonSerializable]` attribute per type. It is the AOT-safe way to reach `JsonSerializer` - the same page
  says reflection-based serialization "can break Native AOT apps" and is disabled by default under
  `PublishTrimmed` - but it needs a record per part of the state, built fresh on every call, which is
  allocation on a path a running game asks for, and it moves the shape from one readable method into
  attributes.
**Sources:** `https://learn.microsoft.com/en-us/dotnet/api/system.text.json.utf8jsonwriter` and
`https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation`, both
read this session; `src/Economicon.Core/MetricJson.cs:10` and `FieldImageJson.cs:51` for the shape the
engine's reports already have.
**Chosen:** (a), as `InputStateJson.Write(InputState state, Stream output)` - the signature the two reports
above use, so a frame report or the control API embeds it the same way. The line carries the frame number,
the window (focused, close requested), the keys as three arrays of names, the mouse (place, movement, wheel
and three arrays of button names) and each pad with its id, name, whether it is connected, whether it arrived
this frame, three arrays of button names and its six sticks and triggers by name. Names rather than numbers,
because an agent reads this instead of looking at a window.

### Decision: which level each kind of input line carries (T5, 2026-12-10)
**Options:**
- (a) **Window and device events at information, key and mouse events at trace.** Microsoft describes
  information as logs that "track the general flow of the application" and "should have long-term value",
  and trace as "the most detailed messages", "disabled by default and should never be enabled in a production
  environment". A window created or resized, the keyboard coming and going, and a pad plugged in or pulled
  out are a run's general flow; a line per key and per mouse motion is the other thing exactly.
- (b) **Key and mouse events at debug.** Microsoft calls debug "for debugging and development" and does not
  call it off by default; the logging guide only warns to "use with caution in production due to the high
  volume". A host running at debug for its own work would then get a line for every mouse motion.
- (c) **A switch of the engine's own** beside the log's level. Two switches for one thing, and a host could
  set them against each other.
**Sources:** `https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.logging.loglevel` and
`https://learn.microsoft.com/en-us/dotnet/core/extensions/logging#log-level`, both read this session;
`src/Economicon.Core/JsonLinesLog.cs:60` (the log takes its minimum level when it is made) and
`JsonLinesLogger.cs:31` (`IsEnabled`).
**Chosen:** (a). Nothing new turns verbose input logging on: whoever builds the host makes the log at the
lowest level, as `JsonLinesLog(output, world, LogLevel.Trace)`. The level is read once in the pump's
constructor (`InputState._verbose`), so a frame that is not writing those lines does not even reach for a
key's name, and the allocation test holds 0 bytes with them off and on.

### Decision: how a log line names a key, a button and a place (T5, 2026-12-10)
**Options:**
- (a) **Names from a table built once per `App`** (`InputNames`), and places as whole logical units. A log
  line holds integers and strings alone - `LogValue` takes a `long` or a `string` and nothing else, which
  `tests/Economicon.Quality.Tests/TypedLogCallTests.cs` proves by building a fixture that fails with
  "cannot convert from 'double' to 'Economicon.Core.LogValue'" - and asking an enum value for its name
  allocates a string every call, which a frame may not do. The table covers every number the system can
  report, not only the ones the engine names, so a media key still says which it was.
- (b) **The number alone** (the scancode, the button number). Nothing to build, and nothing readable: an
  agent reading a log of scancodes has to translate them itself, against the visibility rule.
- (c) **Let a line hold a `float`**, by adding a conversion to `LogValue`. Refused outright: `Economicon.Core`
  is a tier L assembly, where ECON0100 allows a `float` or a `double` only "in an explicit conversion
  operator to one, for display" (`src/Economicon.Analyzers/FloatingPointInTierLAnalyzer.cs:28`), and
  loosening that rule to make a log line prettier is the owner's call, not a task's.
**Sources:** the two files above; `src/Economicon.Core/LogValue.cs:22-28`;
`tmp/t1/sdl/SDL_mouse.c:1088-1092` (the whole notches a wheel event carries beside the exact amount).
**Chosen:** (a). A place in the window is rounded to whole logical units for the line, and the wheel's line
carries the whole notches SDL itself counted (`integer_x`, `integer_y`), so nothing is invented. The exact
numbers are in the frame's state and in its JSON, which the line's own comment says. `InputNames` hangs off
the `App` rather than being static, because a presentation assembly holds no static field of its own
(`PresentationArchitectureTests.PresentationAssembly_HasNoStaticFieldOfItsOwn`, which caught this when the
tables were first written static), and it is built on the first line or state that wants a name, so a run
that neither logs nor serializes input never pays for it.

### What else this task settled
- **Where the frame number lives.** `App.Frame`, internal, advanced by the pump at the start of every
  `NextFrame`; `InputState.Frame` is the public read. It is the App's rather than the pump's because the
  window is created before the first frame and its own line carries a frame number too: a window made before
  the loop says "in frame 0", and the first frame the pump runs is 1.
- **Which window lines come from where.** The window says only that it was created, from its constructor,
  with a logger a host hands it. Everything that becomes of it afterwards - resized, rescaled, focused,
  unfocused, asked to close - is an SDL event the pump drains, so those lines come from the input state and
  carry the frame they landed in. A real `Window.Resize` on this PC does produce `SDL_EVENT_WINDOW_RESIZED`
  under the offscreen video driver, which the look run below shows, so nothing had to be injected for it.
- **The display scale is read back, not carried.** `SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED` carries no
  numbers, so the line reads the scale from the window the event names
  (`SDL_GetWindowFromID` then `SDL_GetWindowDisplayScale`) and writes it as a whole percent. Injection for it
  is `InjectedInput.ChangeDisplayScale()`, which pushes the event the system pushes and nothing else: no
  display is pretended to have changed.
- **The wheel's whole notches.** `InjectedInput.ScrollWheel` now fills `integer_x` and `integer_y` as well as
  the exact amount, which is what SDL's own backends do (`SDL_mouse.c:1088-1092`). A real mouse carries the
  leftover fraction into its next event through state in SDL's mouse; injection does not, and says so, since
  injection is used from any thread and keeps no state.
- **`InputState` split into three files.** The guard scan's 400-line limit was crossed, so the file is now
  `InputState.cs` (the frame's own state and the events that write it), `InputState.Gamepads.cs` (the pads,
  which are the one part of the state that answers events by opening and closing a device) and
  `InputState.Lines.cs` (every log line's text and level). Nothing moved between responsibilities.

### Evidence
- Fast check: `GREEN in 17.6s` (build 5.8 s, fast tests 9.7 s, guard scan 2.1 s). The whole
  window-and-input project: `Passed! - Failed: 0, Passed: 135, Skipped: 0, Total: 135, Duration: 6 s`.
- `InputStateJsonTests`, 10 tests: the frame number; the window focused and asked to close; the keys held,
  pressed and released by name, and all three empty when no key was touched; the mouse's place, movement,
  wheel and three button sets; a pad's id, name, connected, arrived, buttons and axes; a pad still plugged in
  on a frame with no pad event; the line being compact (no line ending, no space after a name); and
  `NextFrame_WithEventsWaitingEveryFrame_WritesNoJsonUntilItIsAsked`, which measures 0 bytes over 64 frames
  of events and more than 0 for the same frames with a `Write` - a frame that serialized could not read 0.
- `InputLogTests`, 12 tests: the window created with its size and frame; resized with its new size; the
  display scale with its percent; the keyboard gained and lost; asked to close; a pad plugged in with its
  name and a pad pulled out; the level of those lines being information; and no key, mouse, click or wheel
  line at all at that level.
- `VerboseInputLogTests`, 8 tests: a key down, a key up and a system repeat said to be a repeat; the mouse's
  place; a button down and up with the place; the wheel's notches; and every one of those lines at trace.
- **Allocation, this PC, Debug, fast tier.** `EventPumpAllocationTests` now runs twice, once with the log at
  information (**verbose input logging off**) and once at trace (**on**). All four tests read **exactly
  0 bytes** at both levels, over 1,024 measured frames after 64 warm-up frames: an empty frame; a frame of
  window events; a frame with the display scale changing; and
  `NextFrame_WithEveryEventKindWaitingEveryFrame_AllocatesNothing`, which carries a connected injected
  gamepad and, every frame, 6 key events, a key repeat, 3 mouse motions, 3 mouse buttons, 2 wheel notches,
  focus gained, a pad button and two pad axes. So the two numbers the task asks for are **0 bytes a frame
  with verbose input logging off and 0 bytes a frame with it on**. The log's lines go to `Stream.Null` there,
  because what is measured is the thread that logs: the lines are copied into the log's own pre-allocated
  buffers and a thread of the log's writes them.
- **Proved the tests can fail**, by mutation, each run this session: with `WindowResized` given
  `resized->data2, resized->data1`, the resize test reports `Expected: some item equal to "Window resized to
  640 by 360, in frame 27" / But was: < "Window resized to 360 by 640, in frame 27" >`. With the key-down
  line's level changed from the verbose one to information,
  `PressKey_WithTheLogAtItsLowestLevel_IsLoggedBelowDebug` reports `Expected: all items equal to "trace" /
  But was: < "info" >`, and with `_verbose` forced true as well, `PressKey_AtTheDefaultLevel_IsInNoLine`
  reports `Expected: <empty> / But was: < "Key W went down, in frame 18" >`. That last pair is the one thing
  the mutations taught: a key line is kept out of a host's log twice over, once by `_verbose` (the method is
  not called at all) and once by the line's own level (`JsonLinesLogger.Write` writes nothing below the log's
  minimum), so only breaking both lets one through. `_verbose` alone is the speed of it; the level alone is
  what a host chooses.
- **Two findings the first run turned up**, both fixed rather than worked around: the wheel's line read
  `0, 0` because an injected wheel event left SDL's whole-notch fields unset (above), and T4's
  `AddGamepad_WhichTheSystemHasAMappingFor_IsSaidNothingAbout` failed because a pad plugged in now writes a
  line, which is what this task asks for - it is renamed `..._IsNotSaidToBeIgnored` and asserts what it was
  written to catch, that a real pad draws no "Ignoring the device" line.
- **Looked at it, not only at the tests** (`tmp/t5/look`, Release, not committed): a program that plugs in a
  pad and a wheel, runs six frames of real events through the public API, and prints each frame's JSON beside
  the log. At the default level the log held exactly the window and device lines - `Window "Economicon T5
  look" created, 320 by 180, in frame 0`, `Gamepad 3 "Economicon look pad" was plugged in, in frame 1`,
  `Ignoring the device Economicon look wheel (id 4) in frame 1: it is no gamepad`, `Window gained the
  keyboard, in frame 2`, `Window resized to 640 by 360, in frame 4`, `Window display scale is now 100%, in
  frame 4`, `Window lost the keyboard, in frame 5`, `Window was asked to close, in frame 5`, `Gamepad 3 was
  pulled out, in frame 6` - and not one key or mouse line. Run again at the lowest level, the same frames
  added `Key W went down, in frame 2`, `Key LeftShift went down, in frame 2`, `Mouse moved to 48, 24, in
  frame 2`, `Mouse button Left went down at 48, 24, in frame 2`, `Wheel turned 0, 2 notches, in frame 2`,
  `Key W came up, in frame 3` and `Mouse button Left came up at 48, 24, in frame 3`. The frame of play's
  state read back as one line:
  `{"frame":2,"window":{"focused":true,"closeRequested":false},"keys":{"held":["W","LeftShift"],"pressed":["W","LeftShift"],"released":[]},"mouse":{"x":48.5,"y":24.25,"movementX":4,"movementY":2,"wheelX":0,"wheelY":2,"held":["Left"],"pressed":["Left"],"released":[]},"gamepads":[{"id":3,"name":"Economicon look pad","connected":true,"added":false,"buttons":{"held":["South"],"pressed":["South"],"released":[]},"axes":{"leftX":-0.7499924,"leftY":0,"rightX":0,"rightY":0,"leftTrigger":0,"rightTrigger":1}}]}`,
  which is where the exact place `48.5, 24.25` is, against the `48, 24` the line rounds to.

### Reasons for the lines this task added under "Notes for review"
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares `InputStateJson` and its `Write`,
  `InputState.Frame`, `InjectedInput.ChangeDisplayScale`, and the window's new `log` parameter.
  (The `.github/macos-gate.slnf` note is T2's.)
- `tests/Economicon.Platform.WindowAndInput.Tests/GamepadInputTests.cs`:
  `AddGamepad_WhichTheSystemHasAMappingFor_IsSaidNothingAbout` is renamed `..._IsNotSaidToBeIgnored` and
  asserts no "Ignoring the device" line rather than no line at all, because this task makes a pad plugged in
  write a line. What it was written to catch is unchanged.
- `tests/Economicon.Platform.WindowAndInput.Tests/EventPumpAllocationTests.cs`: the fixture now takes a log
  level and runs twice, with verbose input logging off and on, which is what the task asks the allocation
  test to show.

### Follow-ups noticed
- A log line cannot hold a fraction, so the mouse's line rounds to whole logical units and the display
  scale's to a whole percent. Whichever goal wants exact numbers in a line is the one to take the ECON0100
  question to the owner, or to add an integer-and-scale pair to `LogValue`.
- Gamepad buttons and axes are in no verbose line: the goal asks for key and mouse events there, and a stick
  reports several times a frame, so a line per axis motion would be the noisiest thing in the log. A goal
  debugging a pad adds them the same way the keys are.
- The window lines name no window, because the engine opens one at a time. A goal that opens two would put
  the window's id on each line, which every window event already carries.
- `InputStateJson` writes the keys by walking every key the engine names (231 of them) and asking each set.
  It is on demand, not per frame, so it has never shown up in a measurement; a state asked for every frame by
  a frame report would want `KeySet` to walk its own words instead.

## 2026-12-10: T6, the presentation bench suite, SDL kept out of other verbs, and the architecture test

Merged `origin/main` first (32 commits, `694ddbf`), as T2's note asks, and looked there for
`m4-render-core`'s versions of the four pieces this task shares with it: `main` holds
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` and `PresentationAssembly.cs` from
`m4-gpu-spike`, and nothing of a presentation bench suite, of keeping SDL unloaded, or of `econ info`'s
presentation listing (`git ls-tree -r origin/main src/Economicon.Cli tests/Economicon.Cli.Tests`, and
`git grep -il presentation origin/main -- src tests`, which names only the analyzer, the architecture test and
its helper). So this lane builds the suite, the listing and the SDL rule, and extends the architecture test
that is already there rather than writing a second one.

### Decision: what the presentation suite is called (T6, 2026-12-10)
**Options:**
- (a) **`presentation`.** The word the design doc and this goal use for everything that is not the
  simulation: `docs/design/2026-12-04-engine-design.md` section 5 splits the engine into simulation tiers and
  presentation, and goal.md calls it "the presentation suite" in *Scope*, *Visibility* and *Agents decide*.
  It is also the word the pieces already on `main` use for exactly this set of assemblies
  (`PresentationArchitectureTests.PresentationAssemblies`, which lists `Economicon.Platform` and
  `Economicon.Render`), and `m4-render-core` will put its own frame scenarios in the same suite.
- (b) **`platform`.** The assembly this task's one scenario lives in. It names the suite after a project
  rather than after what the scenarios measure, and `m4-render-core`'s drawing scenarios are not
  `Economicon.Platform`'s, so the suite would be misnamed as soon as the other lane lands.
- (c) **`frame`.** What a scenario of it measures (a frame, where the engine suite measures a tick). It reads
  well on its own but says nothing about why these scenarios are apart from the engine's, which is that they
  need a window and SDL, and `econ bench frame` invites a frame scenario that has nothing to do with
  presentation.
**Sources:** `docs/design/2026-12-04-engine-design.md` section 5 (the simulation and presentation split);
`work/m4-platform-input/goal.md`, *Scope* and *Agents decide*;
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:16` on `origin/main`; the `pack:name` rule
every scenario name is held to (`src/Economicon.Core/BenchmarkScenario.cs:31`, which rejects anything
`NamespacedId` rejects).
**Chosen:** (a) `presentation`, so the scenario is `presentation:input-frame`. It is the word the design, the
goal and the test already on `main` use for this set of assemblies, and it is the one suite name that still
fits when the drawing lane adds its own scenarios.

### Decision: the shape of the `input-frame` scenario (T6, 2026-12-10)
**Options:**
- (a) **A hidden window, one injected gamepad plugged in before the pass, and a burst of 34 injected events
  of every kind a frame of play reaches, pushed between frames.** The burst is the one the allocation test
  already runs with, grown past the 32 the goal asks for: the window's four (focus gained, display scale
  changed, close requested, focus lost), 14 key events including a system repeat and keys pressed and
  released inside the one frame, 6 mouse motions, 3 mouse buttons, 2 wheel notches, and the pad's button and
  four axes. A gamepad arriving or leaving is not in it: a pad arrives once and reading its name is the one
  managed string a device costs, so a pad plugged in every frame would allocate and would measure a device's
  arrival rather than a frame of play
  (`tests/Economicon.Platform.WindowAndInput.Tests/EventPumpAllocationTests.cs:57`).
- (b) **Several frames' worth of events pushed once before the pass.** Rejected on what the pump is: one
  frame drains everything waiting (`src/Economicon.Platform/EventPump.cs`), so the first frame would eat the
  whole queue and every frame after it would measure an empty pump.
- (c) **A thread injecting while the pump runs.** It is what the goal's own next-frame item does for
  correctness, but as a measurement it gives each frame whatever happened to be waiting, so the burst is no
  longer the same frame to frame and the median says less; the injecting thread's own bytes would also have
  to be counted (`BenchmarkScenario.AllocatedOnOtherThreads`).
**Sources:** `src/Economicon.Platform/EventPump.cs` (a frame drains every pending event);
`tests/Economicon.Platform.WindowAndInput.Tests/EventPumpAllocationTests.cs` (the burst, the pad plugged in
before the measured frames, and why a device's name is read once); goal.md, *Performance* (at least a hidden
window, one connected injected gamepad and at least 32 injected events of every kind a frame, injected outside
the timed span); the measurements under *Evidence* below.
**Chosen:** (a), with 64 warm-up and 1,024 measured frames, the counts the allocation test runs, so the
scenario and the test measure the same frames. The burst is injected through
`BenchmarkScenario.BeforeEachTick`, which this task adds: it runs before every warm-up and measured frame,
outside the two clock readings the frame is timed by and inside the byte count, so the time is the pump and
the input state alone and nothing the frame's thread does may allocate. Without it the only way to keep
injection out of the measured span was (c).

### Decision: how `econ` keeps SDL unloaded for verbs that do not render (T6, 2026-12-10)
**Options:**
- (a) **Make a suite only once the command line has named it, and anchor the presentation assembly on a type
  whose own code calls nothing** (`BenchSuites.Bench`, `EngineAssembly.OfPresentationHolding(typeof(Key))`).
  The runtime loads a managed assembly when its metadata is first wanted and binds a native library only when
  a function of it is first called, so naming `Economicon.Platform` in `econ info` loads that assembly and
  nothing else; SDL comes in when a frame scenario's load starts, which is where an App starts SDL and opens
  the window. Measured below: `econ info --json` and `econ bench engine` leave the process with no SDL module
  and no SDL assembly loaded.
- (b) **A second program for presentation benchmarks** (`econ-present bench`, as `Economicon.RenderSmoke` is
  its own program). It keeps econ itself free of the reference, but it splits one verb in two for a reader and
  for the owner's own check, and goal.md's T6 note says the suite lives beside `EngineSuite` in
  `src/Economicon.Cli` and that econ gains the reference.
- (c) **Load the suite by name through reflection** so the compiler never sees presentation from econ.
  Refused: principle 8 keeps the engine AOT-compatible and reflection-based code out
  (`.claude/rules/code-quality.md`, goal.md *Decisions already made*), and it would hide the dependency from
  the architecture test that is meant to see it.
**Sources:** `src/Economicon.Cli/BenchCommand.cs` (the verb reads the suite from the command line before
anything is measured); `src/Economicon.Cli/EngineDescription.cs` and `EngineAssembly.Holding`, which reach an
assembly through a type it defines; the experiment in `tmp/t6` (not committed), which printed the process's
SDL modules and assemblies at four points and is what the test now asserts:
`at the start: modules [] assemblies [...]`,
`after info --json: modules [] assemblies [..., Economicon.Platform]`,
`after bench engine: modules [] assemblies [..., Economicon.Platform]`,
`after one input frame: modules [SDL3-CS.dll, SDL3.DLL] assemblies [..., Economicon.Platform, SDL3-CS]`.
**Chosen:** (a). `BenchSuites.Bench` matches the suite name before it makes either suite and reports an
unknown suite itself, so the message names both of the engine's suites; `econ info` anchors on the `Key`
enumeration rather than on the `App`, because reading `App.SdlVersion` would load the native library to ask
it. The mutation proving the test sees it: with the anchor changed to `App.SdlVersion`,
`SdlStaysUnloadedTests` reports `econ info --json loaded SDL / Expected: <empty> / But was: < "SDL3-CS.dll",
"SDL3.DLL", "SDL3-CS" >`.

### Decision: how the test reads what SDL the process has loaded (T6, 2026-12-10)
**Options:**
- (a) **The process's own loaded native modules, and the managed binding assembly beside them.**
  `Process.GetCurrentProcess().Modules` is implemented on Windows and on Linux (`ProcessManager.NonApple.cs`
  parses the process's `/proc` mappings), but on macOS it answers with the executable alone - the runtime's
  own comment is "We don't have a good way of getting all of the modules of the particular process" - so
  there the modules say nothing and the loaded assembly is what says SDL came in. Nothing of SDL can run
  without the binding assembly, so the pair holds on all three systems this goal's CI runs.
- (b) **A `DllImportResolver` on `Economicon.Platform`**, counting the native loads the bindings ask for.
  Tried in `tmp/t6` and dropped on the measurement: the resolver was never called, because SDL's
  `DllImport`s are in the `SDL3-CS` assembly and not in `Economicon.Platform`, and a resolver is set per
  assembly (the probe printed `after app: loads []` while the modules already held `SDL3.DLL`).
- (c) **Ask SDL** (`SDL_WasInit`). Refused: asking is itself the first call into the native library, so the
  test would load the very thing it is checking is not loaded.
**Sources:** `https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/Process.cs`
(the `Modules` getter, which carries no platform attribute and delegates to `ProcessManager.GetModules`);
`https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/ProcessManager.NonApple.cs`
(`GetModules` on Linux returns `Interop.procfs.ParseMapsModules`);
`https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/ProcessManager.OSX.cs`
(`GetModules(int processId) => GetModulesBsd(processId)`) and
`https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/ProcessManager.BSD.cs`
(`GetModulesBsd`, a collection of one - the executable's path - with that comment); the probe in `tmp/t6`.
**Chosen:** (a). The test reads both at four points in one process, because what it reads is of the process:
SDL loaded by an earlier verb would still be there for the next one.

### Decision: how `econ info --json` marks a presentation assembly (T6, 2026-12-10)
**Options:**
- (a) **A field on the assembly's own line, left out where it is false**:
  `{"name":"Economicon.Platform","tier":null,"presentation":true}`. Every assembly stays one object in the
  one array a reader already knows, the tier is there beside it (null, as a presentation assembly carries
  none), and because the field is written only when true, every line a headless assembly wrote before this
  task is byte for byte what it was - which the NativeAOT job depends on: it greps
  `{"name":"Economicon.Core","tier":"L"}` out of the native binary's output and compares the whole line
  between the two builds (`.github/workflows/ci.yml:131`).
- (b) **A second array**, `"presentationAssemblies":[...]`. A reader then has two places to look for an
  assembly and the engine's own list is no longer the list of what econ carries; the tier field would have to
  be repeated in it or left out of it.
- (c) **A tier of its own**, say `"tier":"presentation"`. Refused: the tier is the determinism stamp the build
  puts on a simulation assembly (`SimAssemblyAttribute`), and a presentation assembly carries none - saying
  "presentation" there would make the one field answer two questions and would break the greps above.
**Sources:** `src/Economicon.Cli/EngineDescription.cs` and `EngineAssembly.cs`;
`.github/workflows/ci.yml:124-134` (the greps and the byte comparison of `info --json` between the JIT and
NativeAOT builds); `src/Economicon.Cli/ContentReport.cs:33` (the `JsonIgnore` condition this follows,
already used where a field is only sometimes worth a line).
**Chosen:** (a). `econ info --json` now reads
`"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"Economicon.Platform","tier":null,"presentation":true},{"name":"econ","tier":null}]`.

### What T6 built
- `src/Economicon.Cli/PresentationSuite.cs` and `InputFrameLoad.cs`: the suite `presentation` and its one
  scenario `presentation:input-frame`, which opens a hidden window (320 by 180, the offscreen video driver,
  no GPU device), plugs an injected gamepad in before the pass and pumps 512 warm-up and 1,024 measured
  frames, with the burst of 34 events injected before each of them through `BeforeEachTick`.
- `src/Economicon.Core/BenchmarkScenario.cs` and `src/Economicon.Cli/ScenarioMeasurement.cs`:
  `BeforeEachTick`, what a scenario puts in place before each tick, run outside the two clock readings the
  tick is timed by and inside its byte count.
- `src/Economicon.Cli/BenchSuites.cs`: which of the engine's two suites a command line asked for, read before
  either is made, with the unknown-suite message naming both. `BenchCommand` keeps the pass itself, and its
  `OfTheEnginesSuite` is gone (the file was at its 400-line limit).
- `src/Economicon.Cli/EngineAssembly.cs` and `EngineDescription.cs`: `econ info --json` names
  `Economicon.Platform` as a presentation assembly with no tier, anchored on the `Key` enumeration.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the tier rule, the line for econ, and
  the benchmark program's; `ProjectReferences.DirectlyFrom` beside `ReachedFrom`.
- `tests/Economicon.Quality.Tests/SdlStaysUnloadedTests.cs`: what the process has loaded, read at four
  points.

### Evidence
- **Fast check:** `GREEN in 23.1s` (build 8.6 s, fast tests 12.0 s, guard scan 2.5 s).
- **Full check on this branch:** `pwsh -NoProfile -File scripts/check.ps1 -Full` is `GREEN in 368.4s`
  (build 30.5 s, all tests 334.8 s, guard scan 3.1 s). The same command at this task's starting commit
  (`694ddbf`, the merge of `origin/main`) is `GREEN in 541.7s` (build 43.0 s, all tests 490.9 s): the gate is
  dominated by what else the machine is doing - four other lanes were building and measuring throughout both
  runs - so the honest number for what this task costs the gate is its own tests, measured directly in
  Release: `PresentationSuiteTests` (5 tests, 3 of them slow) takes 2 s and `SdlStaysUnloadedTests` 1 s, so
  about 3 s of a six-minute full gate. No fast test was added that takes more than the tier's 1 s.
- **Tests, 23 of them new or changed:** `PresentationSuiteTests` (the suite's scenario list; the engine
  suite naming none of it; the epic's budget and no byte allowed; `econ bench presentation --json` reporting
  the four numbers against a stored baseline; and one real pass, which reads 0 bytes and the last frame's
  input state), `ScenarioMeasurementTests.Of_AScenarioWithWorkBeforeEachTick_RunsItBeforeEveryTickAndTimesNoneOfIt`,
  `PresentationArchitectureTests` (the tier rule over every project that stamps one - `Economicon.Content`,
  `Economicon.Core`, `Economicon.Sim`, `TestMod` - econ's own reference, and the benchmark program reaching
  presentation only through econ), `SdlStaysUnloadedTests`, and the lines of `InfoCommandTests` and
  `EconProcessTests` that read the assemblies econ names.
- **Proved the tests can fail**, by mutation, each run this session:
  - `econ info` anchored on `App.SdlVersion` instead of the `Key` enumeration:
    `SdlStaysUnloadedTests` reports `econ info --json loaded SDL / Expected: <empty> / But was: < "SDL3-CS.dll",
    "SDL3.DLL", "SDL3-CS" >`, and the same test's line for the presentation assembly reads
    `{"name":"3.5.0 (SDL-3.5.0-ea7a2da)","tier":null,"presentation":true}`.
  - The frame scenario put in the engine suite: `Scenarios_OfTheEnginesSuite_NameNoPresentationScenario`
    reports `Expected: no item String starting with "presentation:" / But was: < "engine:diag-load", ...,
    "presentation:input-frame", ... >`.
  - A reference to `Economicon.Platform` added by hand to `src/Economicon.Sim/Economicon.Sim.csproj` (the
    architecture test shown able to fail, as the task asks): `SimTierProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother`
    reports it for `Economicon.Sim` and for `TestMod`, which reaches it through `Economicon.Sim`:
    `Expected: <empty> / But was: < "Economicon.Platform" >`. The reference was reverted at once with
    `git checkout -- src/Economicon.Sim/Economicon.Sim.csproj` and never committed.
- **The measurements on the owner's PC** (AMD Ryzen 9 9950X3D, x64, windows, the agent job's 16 of 32
  processors, mask 0xFFFF0000), Release, with four other lanes working the machine throughout:
  `dotnet build -c Release src/Economicon.Cli` then
  `./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --json`, seven passes before the
  budget was set: medians 2,600 to 4,400 ns, 99th percentiles 4,200 to 10,900 ns, slowest frames 4,900 to
  29,800 ns, **0 bytes a frame and 0 hitches in every one**.
  - **The 64-frame warm-up was too short.** With it, every pass read a maximum of 708,200 to 953,200 ns
    against a median of 2,600: something of SDL's or the runtime's is paid once between the 64th and the
    512th frame. With 512 warm-up frames the same passes read maximums of 4,900 to 13,200 ns, so the warm-up
    is 512 and the measured frames stay 1,024.
  - **The budget**, tightened from the epic's provisional median of 0.1 ms and never loosened: median
    0.02 ms (4.5 times the slowest median measured), 99th percentile 0.05 ms (4.5 times the worst measured),
    maximum 6.9 ms - one frame at 144 fps. The maximum keeps the frame rather than the microseconds, because
    over the task's runs it read anywhere from 4,900 ns to 1,714,400 ns by how loaded the machine was: a
    maximum in microseconds would fail on the load of the moment and not on a slower pump.
  - **The baseline for this PC**, `benchmarks/baselines.jsonl` (an open file; the reason is this line): five
    `--record` runs, as the verb asks, gave `presentation:input-frame` a baseline of median 4,400 ns, 99th
    percentile 7,800 ns, maximum 47,300 ns. It was recorded while the other lanes worked the machine, which
    is how every baseline of this PC has been recorded so far (`m3-defs-database` recorded two of its own
    this afternoon); the baseline is information and fails no run.
  - **The owner's own command**, `dotnet run -c Release --project src/Economicon.Cli -- bench presentation --json`:
    **exit 0**, `presentation:input-frame` passing with median 4,100 ns, 99th percentile 9,900 ns, maximum
    1,067,300 ns, 0 hitches, **0 bytes**, judged against the baseline above (the report's lines about it:
    `the median of 4,300 ns is -2.3 % against its baseline of 4,400 ns` and, on a noisier pass,
    `the 99th percentile of 11,500 ns is +47.4 % against its baseline of 7,800 ns, more than the 25 %
    tolerance`, which is information and not a failure).
- **Looked at it, not only at the tests.** `econ info --json` on this PC reads
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"Economicon.Platform","tier":null,"presentation":true},{"name":"econ","tier":null}],"jobThreads":15}`.
  `econ bench nosuchsuite` reads `Unknown suite 'nosuchsuite'. Suites: engine, presentation` and exits 2.
  `econ bench presentation` prints the scenario's line and, under it, the frames of the pass and the last
  frame's input state, which is where the burst can be read back:
  `produced 1536 frames, {"frame":1537,"window":{"focused":false,"closeRequested":true},"keys":{"held":[],"pressed":["A","D","Q","S","W","Space","LeftShift"],"released":["A","D","Q","S","W","Space","LeftShift"]},"mouse":{"x":64,"y":28,"movementX":24,"movementY":6,"wheelX":0,"wheelY":2,"held":[],"pressed":["Left","Right"],"released":["Left","Right"]},"gamepads":[{"id":3,"name":"Economicon input-frame pad","connected":true,"added":false,"buttons":{"held":[],"pressed":[],"released":["South"]},"axes":{"leftX":1,"leftY":-1,"rightX":1,"rightY":0,"leftTrigger":0,"rightTrigger":1}}]}`
  - every kind of the burst is in it: the window lost the keyboard and was asked to close, seven keys were
  pressed and released in the one frame, the mouse is where its six motions left it with two wheel notches
  and both buttons clicked, and the pad's stick is right over with its trigger down.
- **CI on the branch:** the NativeAOT job of the push before this one is green
  (`gh run view 48582244503`: `native-aot: completed success`), which is the one that publishes econ with
  NativeAOT - now with `Economicon.Platform` and the SDL bindings in it, trim and AOT warnings as errors -
  and compares its `info --json` byte for byte with the regular build's.

### Reasons for the lines this task added under "Notes for review"
- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:29` and
  `tests/Economicon.Quality.Tests/EconProcessTests.cs:36`: the one line each test compares `econ info --json`
  against now holds the presentation assembly, which is what this task adds to that output. (The guard scan
  reads a changed string as "skips or retries a test"; nothing is skipped or retried.)
- `tests : test removed or renamed: Bench_ASuiteNothingBelongsTo_NamesTheEnginesSuiteAsTheOneTheVerbRuns`:
  renamed to `..._NamesBothSuitesTheVerbRuns` and its expectation widened to `Suites: engine, presentation`,
  because the verb now knows two suites. What it was written to catch is unchanged.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `BenchmarkScenario.BeforeEachTick`, which a
  scenario needs to put a frame's events in place outside the time the frame is measured by.
- `benchmarks/baselines.jsonl`: the `presentation:input-frame` baseline for the owner's PC, which the task
  asks for (above).
- (`.github/macos-gate.slnf` and `src/Economicon.Platform/PublicAPI.Unshipped.txt` are T2's to T5's notes.)

### Follow-ups noticed
- **What is paid once between the 64th and the 512th frame** is not identified, only warmed up: the cost is
  0.7 to 0.95 ms, once per process, and whatever it is (SDL's first device scan, a page fault storm, the
  runtime's) a game pays it in its first second. A goal that cares about the first frames a player sees
  should find it rather than warm it away.
- The suite holds one scenario. `m4-render-core` adds the drawing ones beside it, and `m4-game-host`'s frame
  loop would be the scenario that measures a frame with drawing and input together.
- `econ bench presentation` opens its window with the offscreen video driver, because that is the App's
  default. A scenario measuring what a player's window costs would ask for the system's own driver.
- `PresentationSuite.Scenarios()` is public and makes a new scenario object each call, as `EngineSuite`'s
  does; a caller that calls it twice gets two scenarios sharing one load. Nothing in the repo does.

## 2026-12-10: T7, binding defs in packs and the action state of a frame

`origin/main` was already merged at the start of this session (`git rev-list --left-right --count
origin/main...HEAD` reads `0 36`), and `src/Economicon.Content` is there with the packs, the def registry and
the binder, so `blocked_by` was cleared on the previous commit and the task was worked. What M3 shipped is
what the epic expected: `PackSet.Open`, `DefTypeRegistry.Add<TDef>`, `DefSet`, `ContentLoad.Of` with stages,
and `ContentError` with the pack, file, line and column.

### Decision: the shape of the binding def, which a mod writes and which is costly to change (T7, 2026-12-10)
**Options:**
- (a) **Three fields, all required: `action`, `device`, `input`.** Every binding has one shape, so whatever
  shows or edits bindings reads three fields that are always there, and a player's rebinding changes one
  value. M3's binder reports a field a def leaves out by itself (`ContentErrorKind.MissingField`, with the
  def's line), so "a binding that names no input" needs no code of ours and cannot be forgotten. The device
  is needed because the names collide across devices: `Key.Left` and `MouseButton.Left` are both "Left".
- (b) **One field per kind** (`key`, `mouseButton`, `gamepadButton`, `gamepadAxis`), each optional. The field
  name is the kind, so a typo in it is M3's `unknown-field` error for free, and each kind gets its own
  namespace of names. Against it: nothing but `action` could be required, so "exactly one of the four" would
  be a rule of our own with its own error, a def could name two inputs at once, and a mod rebinding from a
  key to a pad button would have to remove one field and add another rather than change one value.
- (c) **One path string**, as Unity's Input System does it: `"<Gamepad>/leftStick/x"`,
  `"<Keyboard>/space"`, one `path` property, "Each path consists of one or more components separated by a
  forward slash" and "All fields are case-insensitive". It is the most compact, and the least checkable: the
  pack, file and line we can report is the whole string's, not the device's or the control's, and a modder
  has to learn a small syntax (`<layoutName>{usageName}controlName#(displayName)`) instead of writing values
  in named fields.
**Sources:** read this session -
`docs.unity3d.com/Packages/com.unity.inputsystem@1.8/manual/Controls.html` and the same manual's
`ActionBindings.html` (the path syntax and case-insensitivity above; "You can add multiple bindings to an
action, which is generally useful for supporting multiple types of input device");
`docs.godotengine.org/en/stable/tutorials/inputs/inputevent.html` and the class pages `class_inputmap`,
`class_inputeventkey`, `class_inputeventmousebutton`, `class_inputeventjoypadbutton` and
`class_inputeventjoypadmotion`, where an action maps to **structured event objects** rather than a path -
"Input actions are a grouping of zero or more InputEvents into a commonly understood title", "This way, you
can define multiple keys for the same action (e.g. the keyboard escape key and the start button on a
gamepad)" - a joypad button and a joypad axis are different classes (`button_index` of `JoyButton` against
`axis` of `JoyAxis`), and a key carries `keycode` ("Latin label printed on the key in the current keyboard
layout") and `physical_keycode` ("the physical location of a key on the 101/102-key US QWERTY keyboard ...
meant for game input, such as WASD movement") with the note "Event mappings should have only one of the
keycode, physical_keycode or unicode set". In the repo: `src/Economicon.Content/DefTypeRegistry.cs:103-112`
(a field must be `required` or nullable, so an optional field reads as null), `BoundDef.WhereOf`
(`src/Economicon.Content/BoundDef.cs:45`), `src/Economicon.Content/ContentErrorKind.cs:28` (`MissingField`).
**Chosen:** (a). The two engines that do this both keep the device and the control apart - Godot in the event
class, Unity in the first component of its path - so the split is prior art either way, and with it as two
named fields every fault points at the value that is wrong. A gamepad's buttons and its sticks share one set
of names: no name is in both (`InputBindingTests.GamepadButtonsAndAxes_ShareNoName_SoOneFieldOfADefNamesEither`
holds it), so one `input` field names either and the engine knows from the name which it got, as Godot knows
from the class. Rejected (b) mainly on the mod case T8 will write, where changing one value is a patch and
swapping two fields is not; rejected (c) because this engine's promise is that a bad pack says the pack, the
file and the line of the value (design section 7), and a path string has one place for three mistakes.

### Decision: how a key, a button, a stick and a trigger are named in data (T7, 2026-12-10)
**Options:**
- (a) **The name the frame's input state already writes for it** - `W`, `LeftShift`, `Left`, `South`,
  `LeftX` - matched exactly. One vocabulary across the engine: an agent reads a frame's JSON
  (`InputStateJson`, T5), sees `"pressed":["A","D","Q","S","W","Space","LeftShift"]`, and writes those very
  strings into a binding def. The names come from the enum members, which is where `InputNames` reads them
  (T5's decision), so there is no second table to drift.
- (b) **Lower-case with hyphens** (`left-shift`, `dpad-up`, `left-x`), which looks more like the rest of
  content data, where IDs are `pack:name` in lower case. It would need either a second naming of every key
  and button, or a conversion both ways, and a modder copying a name out of the frame's JSON would have to
  translate it by hand.
- (c) **Case-insensitive matching** of either, as Unity does ("All fields are case-insensitive"). Kinder to
  write and worse to read back: two packs would spell the same key two ways, and a diff of two players'
  bindings would show differences that are not ones.
**Sources:** `src/Economicon.Platform/InputNames.cs` (the names, read from `Enum.GetName`);
work/m4-platform-input/progress.md, T5 (why the names are built once per `App`); the Unity Controls page
above (case-insensitive paths); the run under *Evidence* below, where the same names appear in the frame's
JSON and in the pack.
**Chosen:** (a), compared with `StringComparer.Ordinal`. The engine names an input once and everything -
the log line, the frame's JSON, a binding def and the error message about a name nobody has - uses that one
spelling. `Unknown`, the member each enum uses for "the system reported something we do not name", is in no
table, so no pack can bind it.

### Decision: how an action ID is carried (T7, 2026-12-10)
**Options:**
- (a) **A `NamespacedId` field on the def**, bound by M3's own converter. The `pack:name` rule is checked
  where every other reference in content is checked, so a malformed action ID is `wrong-field-type` on the
  action's own line with no code of ours, and a mod's actions are in the mod's pack by construction.
- (b) **A plain `string` field** we parse ourselves after binding. Then the rule would be checked in two
  places and the error would be ours to report, for a field that is exactly what `NamespacedId` is for.
- (c) **A dense integer assigned at load**, as the moddability rule says IDs resolve to. Nothing a def file
  could write, and a frame does not need it: the number of actions a game binds is tens, and an action is
  looked up by its ID once a frame at most, not per entity.
**Sources:** `src/Economicon.Core/NamespacedId.cs:38-60` (the rule and the key), `:94` (ordinal compare is
the engine's one order for IDs), `src/Economicon.Content/NamespacedIdJsonConverter.cs:9-13` ("The binder has
already checked the `pack:name` rule and reported the pack, file and line of any text that breaks it");
`.claude/rules/moddability.md` (stable namespaced identity); the test
`Load_ABindingWhoseActionIsNotNamedPackThenName_FailsOnTheLineOfTheAction`, which shows the fault arriving
from the binding stage without a line of ours.
**Chosen:** (a). `InputBindingDef.Action` is a `NamespacedId`, and `InputBindings.Action(NamespacedId)` is
how a host or a mod reads it. The dense integers of (c) stay available later if a frame ever reads hundreds
of actions: the table already holds them as indices, and `ActionAt` exposes the order.

### Decision: how the bound actions are resolved each frame at zero bytes (T7, 2026-12-10)
**Options:**
- (a) **Arrays built when the content loads, rewritten in place every frame, and a binary search by action
  ID.** Three arrays: the actions sorted by ID, one slot of state per action, and the bindings in the order
  the packs declared them, each holding its action's index. A frame walks the bindings once, writes into the
  slot each names, and then closes every slot; nothing is made. Looking an action up is `Array.BinarySearch`
  over `NamespacedId`, whose `CompareTo` is `string.CompareOrdinal` and allocates nothing: six comparisons
  for fifty actions.
- (b) **A `Dictionary<NamespacedId, int>` from action to slot.** Also zero bytes a frame (`GetHashCode` is
  the ID's own 64-bit key, which is the same number in every process), and a shade faster on a big table.
  Against it: the sorted array is needed anyway, because whatever shows a frame's actions must walk them in
  an order that is the same on every machine (the visibility rule; `ActionAt`), so a dictionary beside it
  would be a second index of the same thing.
- (c) **Resolve on demand**, in `Action(id)`, reading the input state only for the action asked about. No
  per-frame loop at all, but then "pressed this frame" could not be worked out: it needs what the action was
  on the frame before, which only something that runs every frame can keep. A host that read one action
  twice would also pay twice.
**Sources:** `src/Economicon.Core/NamespacedId.cs:76-94` (ordinal equality and compare) and `:88-90` (the
runtime salts its string hash per process, which is why the key exists); T1's measurements of what the frame
path may call (progress.md, T1); the numbers under *Evidence*: the allocation test reads **0 bytes** over
1,024 frames with the bindings resolved every frame, with verbose input logging off and on, and
`econ bench presentation --json` reads 0 bytes a frame with 15 bindings resolved inside the measured frame.
**Chosen:** (a). The per-frame loop is also what makes a press and a release that happen inside one frame
both visible, as they are for a key itself (T3).

### Decision: where the binding def's serialization metadata lives (T7, 2026-12-10)
M3's registry takes a def type with the source-generated metadata of the assembly that declares it
(`DefTypeRegistry.Add<TDef>(NamespacedId, IJsonTypeInfoResolver)`), and that metadata is a
`JsonSerializerContext`. **Measured here:** a `JsonSerializerContext` compiles to five static fields whose
names the architecture test counts - `s_defaultOptions`, the backing field of `Default` and one `PropName_`
field per property (`tmp/t7/CrossApp`, read with the same `PEReader` pass
`tests/Economicon.Quality.Tests/PresentationAssembly.cs:28-40` uses). A presentation assembly holds no static
field of its own (`PresentationArchitectureTests.PresentationAssembly_HasNoStaticFieldOfItsOwn`, which
already shaped T5's `InputNames`), so the context cannot live in `Economicon.Platform`.
**Options:**
- (a) **The def record is the engine's, public in `Economicon.Platform`; the one `[JsonSerializable]`
  attribute is written by whoever loads the content.** Measured here that this works across assemblies: with
  the record in one assembly and `[JsonSerializable(typeof(BindingDef))]` on a context in another, the def
  deserializes and its fields come back `required=True nullable=False set=True`, which is what M3's binder
  reads (`tmp/t7/CrossApp`, output in *Evidence*). It is one attribute line per host - the same line a mod
  writes for its own def types, and the same line `src/Economicon.Cli/ContentReadDefs.cs:15-19` already
  writes for the bench's def types.
- (b) **Put the def type in `Economicon.Content`** with its context. Content carries no such rule, but input
  bindings are presentation (design section 10), and `Economicon.Content` is a tier L assembly that ships no
  def type of its own on purpose: "The engine's own def types, a sample pack's and a mod's all arrive through
  `Add<TDef>` and there is no other way in" (`DefTypeRegistry.cs:9-12`). A keyboard in the deterministic
  content assembly is the wrong way round.
- (c) **Loosen the no-statics test** to allow a generated serializer context. Not a task's call: weakening a
  check to get green is the owner's (docs/agents/workflow.md), and the rule is load-bearing - one `App`, no
  process-wide state of our own (principle 4).
**Chosen:** (a). `InputBindingDef` is public in `Economicon.Platform`, `InputBindings.DefType` is the type ID
the engine names (`engine:input-binding`, in the engine's own reserved pack ID,
`PackManifest.ReservedId` is `engine`), and the host writes
`registry.Add<InputBindingDef>(InputBindings.DefType, ItsOwnDefs.Default)`. Two hosts do it already: the
bench scenario (`src/Economicon.Cli/InputFrameDefs.cs`) and the tests
(`tests/Economicon.Platform.WindowAndInput.Tests/BindingDefs.cs`). If the owner would rather the engine
carried it, (b) is the fallback and would move three files.

### What else this task settled
- **A loading stage of its own.** `InputBindings.Load` matches `ContentCheck`, so a host attaches it as a
  stage: `ContentLoad.Of(packs, registry, values, bindings.Load)`. The stage runs only when reading,
  ordering, binding and the rules all found nothing, and a fault it reports leaves the table empty, as
  `ContentLoad` leaves `Defs` empty. `ContentStage.Checks` was added to `Economicon.Content` for it (M3 left
  the slot: `ContentLoad`'s own summary calls them "whatever checks the caller attaches"), so a fault reads
  `stage: "checks"` rather than claiming to come from binding. The fault's kind is the existing
  `wrong-field-type`: a name no input is called is a value the field cannot mean, and a presentation concept
  has no business adding a kind to Content's vocabulary.
- **An axis never makes an action held.** A stick or trigger reads through `ActionState.Value` alone. How far
  one must move to count is a dead zone by another name, and T4 left dead zones to the host; Godot makes the
  same split but keeps the number in content (`InputMap.add_action(action, deadzone: float = 0.2)`,
  `action_set_deadzone`), which is a tunable this engine will have once M3's are here (a follow-up below).
  A key or button bound to an action reads `Value` 1 while held, so a host can treat a key and a trigger the
  same way.
- **Several bindings on one action**, as both engines allow. The action is on while any of them is down; it
  is *pressed* only if it was off the frame before (so a second key going down while the first is held
  presses nothing), and *released* only if nothing else bound to it is still down. A press and a release
  inside one frame are both read, as they are for a key. Three tests hold these, and the two that matter
  were seen to fail: with `Pressed = _anyPressed` and `Released = _anyReleased`,
  `Action_BoundToTwoKeysWithTheSecondGoingDown_WasNotPressedAgain` and
  `Action_BoundToTwoKeysWithOneOfThemStillHeld_WasNotReleased` both fail.
- **Every pad feeds a gamepad binding.** A binding on `gamepad` reads every pad of the frame, so any pad
  works a one-player game's actions and a pad pulled out releases what it held. Which player holds which pad
  is the host's business and belongs to `m4-game-host`.
- **Active actions in the frame's JSON.** `InputStateJson.Write(state, bindings, output)` adds
  `"actions"` with each action's id, held, pressed, released and value, and leaves out the ones that
  are off and at zero, so the line stays short however many a game binds (goal.md, *Visibility*). The
  overload without bindings writes no `actions` member at all.
- **The scenario's pack.** `input-frame` loads 15 bindings over 14 actions from a pack of its own written
  under the machine's temporary folder in the scenario's start, as `ContentReadLoad` writes its 20,000-def
  pack, so the scenario measures the path a player's bindings take rather than a table built in code. The
  pack is not one of the test packs under `testmods/packs`, which no file the engine ships may name
  (`TestPackNamesTests`).

### Evidence
- **Fast check:** `GREEN in 51.0s` (build 36.7 s, fast tests 11.6 s, guard scan 2.6 s) on the commit that
  added the bench scenario's bindings, and green at every step before it.
- **Tests, 24 new:** `InputBindingTests` (11: a binding of each of the four kinds, an action nothing binds,
  the four kinds loading as four actions in ID order, a press and release inside one frame, a release in its
  own frame, the two multi-binding rules, and that no gamepad name is both a button and an axis),
  `InputBindingFaultTests` (7: a key, a gamepad control and a device the engine does not name, an action
  that is not `pack:name`, a def that names no input at all, a refused load leaving no binding, and a def of
  another type beside a binding),
  `EventPumpAllocationTests.NextFrame_WithTheBoundActionsResolvedEveryFrame_AllocatesNothing`
  (2 fixtures), `InputStateJsonTests` (2: the active actions in the line, and no `actions` member without
  bindings), and two lines added to `PresentationSuiteTests.InputFrame_OnePass_...`.
- **Zero bytes:** `NextFrame_WithTheBoundActionsResolvedEveryFrame_AllocatesNothing` reads **0 bytes** over
  1,024 frames after 64 warm-up frames, with a 36-event burst injected before each frame and five bindings
  resolved in it, in both fixtures (verbose input logging off and on). The same frames end with the actions
  the burst worked: `walk` held and not pressed again, `select` held, `fire` released, `steer-x` at 1.
- **The scenario on this PC** (AMD Ryzen 9 9950X3D, x64, windows, the agent job's 16 of 32 processors),
  Release, `econ bench presentation --json`, four passes with the bindings resolved inside every measured
  frame: medians **2,700 to 4,200 ns**, 99th percentiles 4,300 to 6,900 ns, slowest frames 6,700 to
  26,700 ns, **0 hitches and 0 bytes a frame** in every pass, exit 0. Against the baseline T6 recorded for
  this PC (median 4,400 ns, 99th 7,800 ns, maximum 47,300 ns) the report reads
  `the median of 2700 ns is -38.6 % against its baseline of 4400 ns` and
  `the 99th percentile of 4500 ns is -42.3 %`, and on the slowest pass -4.5 % and -11.5 %: resolving 15
  bindings costs less than the machine's own noise, so **the baseline was not re-recorded** and the budget
  (median 0.02 ms) is untouched, with the frame still some 1 in 1,600 of a 144 fps frame.
- **Release runs of everything this task touches:** `Economicon.Platform.WindowAndInput.Tests` 157 passed,
  `Economicon.Content.Tests` 902 passed, `PresentationSuiteTests` 5 passed (3 of them slow, 2 s).
- **The cross-assembly experiment** (`tmp/t7/CrossApp`, under this repo's own build settings):
  `round-tripped: BindingDef { Action = sample:build, Device = keyboard, Input = B }`,
  `properties: action required=True nullable=False set=True, device required=True ..., input required=True ...`,
  and six static fields in the assembly holding the context, five of them the generator's.
- **Looked at it, not only at the tests.** `econ bench presentation` on this PC reports the frame's own JSON
  with the actions in it (the pack's 14, all of them active in that frame, so none was left out):
  `"actions":[{"id":"bench-input:back","held":false,"pressed":true,"released":true,"value":0},
  {"id":"bench-input:fire","held":false,"pressed":false,"released":true,"value":0},
  {"id":"bench-input:look-x","held":false,"pressed":false,"released":false,"value":1},
  {"id":"bench-input:steer-x",...,"value":1},{"id":"bench-input:steer-y",...,"value":-1},
  {"id":"bench-input:throttle",...,"value":1},
  {"id":"bench-input:walk","held":false,"pressed":true,"released":true,"value":0}, ...]` - the keys of moving
  about were pressed and let go in the frame the window lost the keyboard, the pad's button went up, and its
  two sticks and trigger read where they were pushed. Nothing is held, because the burst ends by losing the
  keyboard.
- **CI on the branch:** run 48601238023, on this task's last commit, is green in every job -
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and
  `compare-trails` - so the binding tests run on all three systems and `Economicon.Platform`'s new reference
  to `Economicon.Content` publishes under NativeAOT with trim warnings as errors.
- **A fault as a modder sees it**, from `Load_ABindingNamingAKeyTheEngineDoesNotHave_...`:
  `input-test/defs/bindings.json:7:12: wrong-field-type: 'Wwww' is not a key the engine names. An input is
  named as the frame's input state names it in its JSON, such as 'A'.`

### Reasons for the lines this task added under "Notes for review"
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `ContentStage.Checks`, the stage a check the
  caller attached reports under, which M3 left unnamed.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares `InputBindingDef`, `InputBindings`,
  `ActionState` and the `InputStateJson.Write` overload that carries the actions.
- (Every other line of the scan is T2's to T6's, with their reasons in those entries.)
- Not a scan line but worth the review: `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`'s
  `ProjectReferences_ReachedFromATestProject_...` now expects `Economicon.Content` among what
  `Economicon.Render.Tests` reaches, because `Economicon.Platform` loads its binding defs through it. The
  rules the test exists for - nothing headless and no tier L or A assembly reaches presentation - are
  unchanged and still green.

### Follow-ups noticed
- **A dead zone as a tunable.** The engine takes no dead zone and a host passes none yet, because there is
  nothing to pass it in. Godot keeps one per action in its input map; once M3's tunables are here, a game
  could declare its own in a pack and the host would read it, with no change to the binding def.
- **A binding for a stick's direction.** `steer-x` reads -1 to 1, so "walk forward on the left stick up"
  needs the host to compare. Godot has `get_vector` and `get_axis` over two actions for this; whether this
  engine wants the same is a `m4-game-host` or M5 question, and would be a reader over two actions rather
  than a change to the def.
- **Modifier keys.** A binding cannot say "Shift and S": Godot carries modifiers on the key event, Unity has
  "One Modifier" and "Two Modifiers" composites. Nothing in this goal needs it, and it would be an added
  field on the def rather than a change to one.
- **`InputBindings` keeps its four name tables after the load.** A few hundred strings, built once and only
  read while content loads. A host that loaded content once and never again would be holding them for
  nothing.

## 2026-12-11, T9: bound actions reach the sim as commands through the loopback session

A key a pack binds now reaches the world. `ActionCommands` (new, in `Economicon.Platform`) holds a game's or
a mod's map from an action ID to a command type and the payload one carries, and once a frame it submits one
command for each mapped action that frame pressed. It reaches the sim through a delegate the host wires to
its session's own `Submit`, so presentation still names no part of the sim: `Economicon.Platform` references
`Economicon.Core` and `Economicon.Content` and nothing else.

### Decision: where the glue from a bound action to a command lives, and how a game or a mod maps one (T9, 2026-12-11)
**Options:**
- (a) **In `Economicon.Platform`, behind a submission the host hands in.** The engine ships the map
  (action ID to command type and payload writer) and the once-a-frame walk of it; where a command goes is a
  delegate of two arguments - the command type and the payload bytes - which is exactly what
  `PlaySession.Submit` takes after the player slot (`src/Economicon.Session/PlaySession.cs:142`). Presentation
  then reaches no project that writes or orders sim state, and a game or a mod reaches the glue through the
  public API, which is what the moddability rule asks of a feature. Prior art for the split: Unity NetCode for
  Entities has the client gather input into a command buffer in its own system group - "The client is
  responsible for polling the input source and adding `ICommand` to the buffer for the entities it controls",
  and "The systems responsible for writing to the command buffers must all run inside the
  GhostInputSystemGroup" - while the simulation side "must rely only on the commands present in the
  `ICommandData` buffer", and "The server should only receive commands from the clients. It should never
  overwrite or change the input received by the client." Factorio names the same funnel: clients "only receive
  and send the player input (called _Input Actions_)" and the game state is simulated "based on the actions
  received from the server", with "_Input Actions_ are never ignored, they are only delayed."
- (b) **In the host that owns both sides** (`Economicon.Cli` today, `m4-game-host` later). Nothing new is
  public and the dependency rule is kept by construction, but then the engine ships no path from a key to a
  command: every game and every mod would write the walk itself, and a mod cannot reach a host's internals.
  A feature a mod cannot reach is unfinished (`.claude/rules/moddability.md`).
- (c) **In a new project above both**, referencing `Economicon.Platform` and `Economicon.Session`. Correct
  layering and no delegate, but that project is `m4-game-host`'s to create (goal.md, *Out*), and it would hold
  one type and force every game that wants input-to-command glue to take the session's assembly even when it
  plays no session.
**Sources:** Unity NetCode for Entities, "Command stream"
(https://docs.unity3d.com/Packages/com.unity.netcode@1.3/manual/command-stream.html, read this session);
Factorio Friday Facts #302 "The multiplayer megapacket" (https://www.factorio.com/blog/post/fff-302) and #76
"MP inside out" (https://www.factorio.com/blog/post/fff-76), both read this session;
`src/Economicon.Session/PlaySession.cs:128-176` (what `Submit` takes and what it refuses) and
`src/Economicon.Cli/OnePlayerSession.cs` (how a one-player loopback session is built), read this session.
**Chosen:** (a). The map is `ActionCommands.Add(action, commandType, payload)`; the payload is a
`CommandPayloadWriter`, one delegate handed a `ByteWriter` that the glue clears before each call, so a mod
writes its own command's bytes through the `Write` its `[ByteFormat]` payload type was generated with and
reaches whatever else the payload needs through its own closure. The seam is `CommandSubmission`, and an
architecture test holds that what it takes is what `PlaySession.Submit` takes after the player slot, so the
glue can give the session a command and nothing else.

### What else this task settled
- **Pressed, never held.** A command is an order given once, so `SubmitWhatWasPressed` reads
  `ActionState.WasPressed`. Holding the key gives no second command, and a key pressed and let go inside one
  frame still gives one. Both were seen to fail: with `IsHeld` in place of `WasPressed`,
  `SubmitWhatWasPressed_WithTheBoundKeyHeldForAnotherFrame_SubmitsNoSecondCommand`,
  `SubmitWhatWasPressed_WithTheKeyPressedAndLetGoInsideOneFrame_SubmitsOneCommand` and
  `HoldingTheBoundKey_SubmitsNoMoreCommands_AndTheLaneStaysWhereTheFirstTickLeftIt` all fail.
- **One command for one action.** Mapping an action a second time is refused with both command types in the
  message, rather than quietly submitting two commands for one key.
- **An action no pack bound may still be mapped.** Which key gives a command is the pack's business; a pack
  that binds nothing to the action simply never presses it, so nothing is submitted and nothing is wrong.
- **The payload limit is passed in**, as the session's own is: `ActionCommands` takes the byte limit its
  buffer has room for from the start, so a frame never grows it.

### Evidence
- **Fast check:** `GREEN in 38.6s` (build 19.3 s, fast tests 16.8 s, guard scan 2.4 s), and green at the
  commit before the architecture and allocation tests too.
- **Tests, 11 new:** `ActionCommandTests` (7: one command of the action's type for a press, no second while
  held, one for a press and release inside a frame, nothing with nothing pressed, only the pressed action's
  command of two mapped, nothing for an action no pack bound, and a second map of one action refused),
  `ActionsReachTheSimTests` (3: the stand-in mod's command applied at the tick it targeted, holding the key
  changing nothing after it, and the frame read back as JSON with the mod's action pressed),
  `PresentationArchitectureTests.PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState` (2 cases) and
  `TheSubmissionABoundActionsCommandCrosses_TakesWhatTheSessionsOwnSubmitTakes`, and
  `EventPumpAllocationTests.NextFrame_WithABoundActionsCommandSubmittedEveryFrame_AllocatesNothing`
  (2 fixtures).
- **Zero bytes:** `NextFrame_WithABoundActionsCommandSubmittedEveryFrame_AllocatesNothing` reads **0 bytes**
  over 1,024 frames after 64 warm-up frames, in both fixtures (verbose input logging off and on), with the
  36-event burst injected before each frame, five bindings resolved in it and **one command submitted in
  every one of the 1,088 frames** (the count is asserted, so the measured frames really submitted).
- **The run, read back** (`ActionsReachTheSimTests`, through the frame's own JSON and the session's command
  log): the frame the key went down in reads
  `{"frame":3,"window":{"focused":false,"closeRequested":false},"keys":{"held":["Space"],"pressed":["Space"],"released":[]},...,"actions":[{"id":"testmod:dispatch-crates","held":true,"pressed":true,"released":false,"value":1}]}`;
  the session's command log reads `tick 0 slot 0 sequence 0 testmod:dispatch crates 3 down lane 2`; and the
  mod's own store reads `lane 2 holds 3 crates`. So: the action pressed is `testmod:dispatch-crates`, the
  command submitted is the mod's `testmod:dispatch` with a payload of 3 crates down lane 2, it applied at
  tick 0 (the turn delay of one tick from a world that had run none), and the value it changed is lane 2 of
  the mod's desk, from 0 to 3. Three more frames with the key still held and three more ticks leave it at 3
  and the log at one command.
- **The architecture test shown able to fail:** with
  `<ProjectReference Include="../Economicon.Session/Economicon.Session.csproj" />` added to
  `src/Economicon.Platform/Economicon.Platform.csproj`,
  `PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState` fails for both presentation assemblies:
  `Expected: <empty>  But was: < "Economicon.Net", "Economicon.Persistence", "Economicon.Session", "Economicon.Sim" >`.
  The reference was reverted with `git checkout --`.
- **What this task looked at, not only the tests:** the frame JSON above, read out of the test run, is the
  same line `econ bench presentation` prints for a frame; it names the mod's action as pressed in the frame
  the key went down in, and the command log beside it names the command that frame gave.
- **Release runs of what this task touches:** `Economicon.Platform.WindowAndInput.Tests` 166 fast tests
  passed (12 of them the allocation fixtures), `Economicon.Quality.Tests` architecture tests 22 passed.

### Reasons for the lines this task added under "Notes for review"
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares `ActionCommands`, `CommandSubmission` and
  `CommandPayloadWriter`, the glue from a bound action to a command and the seam it crosses.
- (Every other line of the scan is T2's to T7's, with their reasons in those entries. The two project
  references this task added to `tests/Economicon.Platform.WindowAndInput.Tests` - `Economicon.Session` and
  the stand-in mod - draw no scan line: a test project may name both sides of the seam, which is what
  `ActionsReachTheSimTests` is for, and no project under `src/` does.)

### Follow-ups noticed
- **The glue is not in the `input-frame` bench scenario.** The scenario has no world and no session, so the
  per-frame cost of submitting is held by the allocation test rather than by a measured median. Whoever
  builds `m4-game-host`'s frame loop has both sides and could measure the whole frame there.
- **A command for an action going off.** Only a press gives a command. A game wanting "on release" (letting
  go of a charge) would need a second map, which would be one more call beside `Add` rather than a change to
  it.
- **No log line per command submitted.** An agent sees the action in the frame's JSON and the command in the
  session's log, which is both ends of the path; a line naming the key, the action and the command type in
  one place would save joining them by eye.

## 2026-12-12, T8: a data mod rebinds a key, adds a pad button and takes a binding away

The last *Done when* item of this goal, now that `m3-inheritance-patching` is on `main`. Two packs are
committed under `testmods/packs`, both plain test data with test action IDs and no code:
`testmods/packs/testpack-bindings-base` (pack ID `testpack.bindings`) stands in for a game's own bindings,
and `testmods/packs/testpack-rebinding-mod` (pack ID `testpack.rebind`) stands in for a player's rebinding
mod. The mod's manifest depends on `testpack.bindings`, so it loads after it whatever order the folders are
handed in. Both load through the one path any pack goes through (`PackSet.Open`, then `ContentLoad.Of` with
`InputBindings.Load` as its check stage), which is also the path the engine's own content will take: no
second entry point for the pack standing in for the game.

Each change in the mod's `defs/bindings.json` uses one of M3's operations on the engine's
`engine:input-binding` def type:

| What the mod does | Operation | The def entry |
|---|---|---|
| Moves walking from `W` to `K` | `patch` | `testpack.bindings:walk-on-a-key`, with `input` the only field written |
| Binds its own crouching to pad `South` | `add` | `testpack.rebind:crouch-on-a-pad-button`, a new ID in the mod's own pack |
| Unbinds selecting | `remove` | `testpack.bindings:select-on-a-mouse-button`, with an empty body |

`testpack.bindings:fire-on-a-key` (`Space`) is left untouched, which is what shows a patch is not a whole
replacement: after the mod, the bound actions are exactly `testpack.bindings:fire`,
`testpack.bindings:walk` and `testpack.rebind:crouch`, and `testpack.bindings:select` is bound by nothing.

### What else this task settled
- **The test packs are committed, not written at run time.** `Economicon.Content.Tests` already copies
  `testmods/packs/**` beside its output and reads it from `AppContext.BaseDirectory`; the platform test
  project now does the same, so a run reads the same bytes on every machine and a modder can open the files.
  The copy line names the whole folder, so no project file names a pack.
- **One load path for both kinds of test pack.** `BindingPack.LoadInto` became a shared static
  `BindingPack.Load(bindings, params string[] folders)` with a one-line instance wrapper, so the packs written
  to a temporary folder by T7's tests and the committed packs here go through the same registry and the same
  `ContentLoad.Of` call, instead of a second copy of that setup.
- **The committed-pack load order test lists the two new packs.** `CommittedPackTests` asserts the place and
  the reason of every committed pack that means to load; the two new ones sit there (`testpack.bindings` by
  the ID tie-break, `testpack.rebind` after the dependency it names). That is the test doing its job, not a
  loosened expectation: its own doc comment says a pack committed later belongs in the list.
- **`TestPackNamesTests` covers them.** Both folder names and both pack IDs are in the list it scans for, so
  the test that no file under `src/` names a test pack now also guards these two.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 40.7s` (build 20.4s, fast tests 17.9s, guard scan
  2.4s), with no "Notes for review" line this task added.
- `ModRebindingTests` (new, 6 tests, 124 ms):
  `Action_FromThePackStandingInForAGameAlone_FollowsTheBindingsThatPackDeclares` (the base pack alone: `W`
  walks, the left button selects, crouching is unknown),
  `Action_WithTheModLoadedAfterIt_IsOffOnTheKeyTheGamesPackBoundAndOnOnTheModsKey` (`W` does nothing, `K`
  walks and reads pressed in the first frame after the event),
  `Action_TheModBoundToAGamepadButton_IsOnWhileThatButtonIsDownAndOffOtherwise` (the injected pad's `South`),
  `Action_TheModTookItsOnlyBindingAway_ReadsOffWhateverIsPressed` (the left button is held in that frame and
  selecting still reads off, at value 0),
  `Load_TheModAfterThePackStandingInForAGame_LeavesTheBindingsTheModDidNotName` (`Space` still fires, and the
  bound actions are exactly the three above), and
  `Json_OfAFrameWithTheModLoaded_NamesTheActionsTheModBoundAndNotTheOneItTookAway`.
- `TestPackNamesTests` 2 passed; `CommittedPackTests` passes with the two new packs in the load order.
- **No engine file names either pack**: `NoFileTheEngineShips_NamesATestPack` passes, and a search of `src/`
  for both folder names and both pack IDs (case-insensitive, outside `bin/` and `obj/`) returns nothing.
- **What this task looked at, not only the tests:** the frame's own JSON, the surface this goal's
  *Visibility* section names, read out of the run of the test above with the mod's key, the removed binding's
  mouse button and the added pad button all down:
  `{"frame":19,...,"keys":{"held":["K"],"pressed":["K"],"released":[]},"mouse":{...,"held":["Left"],"pressed":["Left"],...},"gamepads":[...,{"id":4,"name":"Economicon rebinding test pad","connected":true,...,"buttons":{"held":["South"],"pressed":["South"],"released":[]},...}],"actions":[{"id":"testpack.bindings:walk","held":true,"pressed":true,"released":false,"value":1},{"id":"testpack.rebind:crouch","held":true,"pressed":true,"released":false,"value":1}]}`.
  Walking is on the mod's key, the mod's own crouching is on the pad button, and selecting is absent although
  the mouse button it used to be on is held - the three changes, visible in one line with no window.
- `econ content ids`/`econ content def` over the two packs exits 0 and reports `defsChecked: false`: the
  `econ` binary hands in no def types until the mod loader exists (M6), so the verb cannot name the layered
  binding defs yet. Logged as a follow-up below rather than changed here, because handing the engine's own
  def types to every verb would change what three committed CLI tests specify.

### Reasons for the lines this task added under "Notes for review"
- None. The scan's lines are all T2's to T7's, with their reasons in those entries. The `Content Include`
  line this task added to `tests/Economicon.Platform.WindowAndInput.Tests` and the two list entries in
  `tests/Economicon.Quality.Tests` draw no line: they are test-project files, and no project under `src/`
  changed.

### Follow-ups noticed
- **`econ content` cannot check the engine's own def types.** `Program.Main` hands in no `DefTypeRegistry`,
  so `econ content validate|ids|def` over a pack of binding defs reports `defsChecked: false` and `econ
  content def --id` exits 4. The engine's binary knows `engine:input-binding` at compile time and could
  declare it, which would let an agent read a player's rebinding straight from the CLI; three CLI tests
  specify today's "nothing said what fields a def has" answer, so it is a small task of its own (likely
  M6's, where the mod loader brings the registry anyway).
- **Two pads stay plugged in across the fixture.** `InjectedDevice` lives until the `App` is disposed, so a
  later test in the fixture sees the earlier test's pad as well as its own. Harmless (the buttons are
  released and the actions read from whichever pad has the button down), but a fixture that unplugs its pad
  would read more plainly.

## Adversary round 1 (2026-12-12, branch head 91e5ab3)

**Verdict: FIX FIRST.** Two findings, one of them a real bug this goal introduced. The review's own probes
held everywhere else: five mutations of the pump, the binding resolver and the command glue each failed tests;
`presentation:input-frame` measured 2,500 ns median / 4,100 ns p99 / 0 bytes (43 % under the committed
baseline), and still 0 bytes at 8x the events, 20x the bindings and four pads (15,800 ns median); injection
goes through `SDL_PushEvent` and SDL's own queue, so the next-frame and cross-thread tests prove the real path;
a second pack patched, added and removed bindings with no source change, and a bad patch failed naming pack,
file and line; `econ info --json` lists `Economicon.Platform` with no tier; all seven guard-scan notes have a
reason here, with no suppression, skipped test, loosened budget or re-recorded baseline.

### Gates, measured here at 91e5ab3
- `pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: **`GREEN in 821.6s`** (build 35.4s, tests
  783.3s, guard scan 2.9s), with the seven notes above. The adversary's own `RED in 796.9s` was its worktree
  running a third simultaneous gate; both failures were `PassBaselinesTests` hitting finding 1, and four
  re-runs of them on a quieter machine passed. The full gate before this goal was `GREEN in 368.4s` (T6):
  the goal roughly doubled it, nearly all of it the window and input tests' own run.
- `../tradegame-game` built against this worktree (`EngineRoot` pointed here, the engine's own `check.ps1
  -Full`): **`GREEN in 10.4s`**, and `git status` in that repo is clean - no file there changed.

### Finding 1 (bug, becomes T10): econ's build carries 80 MB of phone SDL and trips Windows' path limit
T6 gave `Economicon.Cli` a `ProjectReference` to `Economicon.Platform` so the CLI can run the presentation
suite. That copies every SDL3 runtime the package ships into every econ build: output grew from 4 MB to 84 MB,
80 MB of it `runtimes/` (android-arm 10 MB, android-arm64 13 MB, android-x64 12 MB, android-x86 10 MB, ios
6 MB, then the three desktop systems), for an engine goal.md calls PC-only. Measured here: 84 MB, and the
longest relative path is 128 characters
(`src/Economicon.Cli/bin/Release/net10.0/runtimes/ios/native/SDL3.xcframework/ios-arm64_x86_64-simulator/SDL3.framework/Info.plist`),
up from 111 before this goal. `git config --get core.longpaths` is unset on this PC, so a prefix over
132 characters now breaks: `BaseBuildCache`'s throwaway worktrees sit at a 141-character prefix in the test
(141+128 = 269 > 260) and ~229 characters in production, so a longer user name or a redirected `TEMP` reaches
the same cliff in `econ bench --against`. Two consequences, both reproduced by the adversary A/B against the
merge-base `fa419d4`: `git worktree remove --force` fails with "Filename too long", and because
`BaseBuildCache.Remove` runs in a `finally` and throws, that message **replaces** the real reason (the cache's
own 2-minute build timeout, or the "has no econ.dll" race it documents) and the throwaway worktree is left
behind in the shared git dir. The goal's own use reaches this: the `input-frame` baseline comparison is a
*Done when* item, and this is what turned the adversary's gate red.

### Finding 2 (recorded, re-checked at T10's head): the windows CI job times out, on this branch and on main
`Done when` *Gates* asks for green CI on the branch; run 48947328182 at 91e5ab3 is `failure`: `native-aot`,
`check (ubuntu-latest)` and `check (macos-latest)` all succeeded, `check (windows-latest)` failed and
`compare-trails` then failed for the missing fourth trail. Both windows failures are timeouts in quality
tests that shell out to `dotnet build`
(`Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted` at the 5-minute
`check.ps1` limit, `Build_OfATypedLogCallWithAValueThatIsNeitherIntegerNorString_...` at the 1-minute build
limit), not window or input tests, and none were skipped. The same timeouts fail on `main`: run 48945247634 at
the merge-base `fa419d4` and run 48920359056 both die in that fixture, so this is the hosted windows runner
being slower than those fixture timeouts, not something this goal broke. `gh run rerun` is outside what an
agent may run, so T10's commit triggers the next run; if windows times out there too, that is parked as a
question for the owner (a CI system where a check cannot run is his call, goal.md *Owner decides*) rather than
quietly closed on a four-commit-old CI record.

### Follow-ups from round 1 (not tasks)
- **`InputBindings.Resolve` is not idempotent within a frame.** A second call in the same frame advances
  `_heldLastFrame` and loses the press. The goal builds one call per frame (`m4-game-host` owns the loop), so
  nothing reaches it; a guard or a test is worth having when a renderer also wants to resolve.
- **A press and release inside one frame cannot be injected on a gamepad** (virtual joysticks report state at
  each system update), recorded under T4; keyboard and mouse cover that shape.
- **Each host must declare its own `[JsonSerializable(typeof(InputBindingDef))]` context** for the AOT build; a
  game repo meets this as soon as it copies a binding pack.
- **`econ content ids|def` still reports `defsChecked: false`** (T8's follow-up): loaded binding defs are
  visible through `econ bench presentation --json`, not yet through `econ content`.

## 2026-12-12 - T10: desktop-only SDL runtimes, and a cleanup that no longer hides the real failure

Adversary round 1, finding 1. Two changes: SDL's phone and tablet native builds stay out of every build these
settings reach, and `BaseBuildCache` stops replacing a failure with whatever its cleanup had to say.

### Decision: how the non-desktop SDL3 runtime assets are kept out of every build (T10, 2026-12-12)
**Options:**
- `ExcludeAssets="runtime;native"` on the `PackageReference`. NuGet's asset granularity is by *group*, not by
  runtime identifier: `runtime` is "contents of the `lib` and `runtimes` folder" and `native` is "contents of
  the `native` folder", with no per-identifier form. It would take the desktop SDL out with the phones and
  nothing could load SDL at all. Rejected.
- A `RuntimeIdentifier`/`RuntimeIdentifiers` on each project. The identifier makes the build resolve one
  system's assets, so the phones never arrive - but it makes `econ` system-specific (a different build per
  system, a flat `SDL3.dll` instead of `runtimes/`), which is not what `econ` is today, and it would have to
  be repeated in every test project that reaches `Economicon.Platform`, each of which is identifier-agnostic.
  Rejected: a build setting per project, for every project, to undo one package's breadth.
- **Chosen:** a target in `quality/Economicon.props` that runs after `ResolvePackageAssets` and removes the
  non-desktop items from `@(RuntimeTargetsCopyLocalItems)`.

**Sources** (opened this session): the NuGet documentation on native files in packages
(https://learn.microsoft.com/nuget/create-packages/native-files-in-net-packages) and on package references
(https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files) for what the asset
groups are; the installed SDK's own targets for where the assets go, under
`<dotnet>/sdk/10.0.405/Sdks/Microsoft.NET.Sdk/targets/`:
`Microsoft.PackageDependencyResolution.targets:307` (`ResolvePackageAssets` emits `RuntimeTargets` as
`RuntimeTargetsCopyLocalItems`) and `:519-531` (that list becomes `_ResolvedCopyLocalBuildAssets` and then
`ReferenceCopyLocalPaths`, the build's output), `Microsoft.NET.Publish.targets:678`
(`_ResolvedCopyLocalPublishAssets` is taken from the same build list, so publish inherits the filter) and
`:1356` (`GenerateDepsFile` is given `ResolvedRuntimeTargetsFiles="@(RuntimeTargetsCopyLocalItems)"`, so the
`deps.json` a run resolves by stops listing them too). `ppy.SDL3-CS` 2026.1002.1 itself carries no
`build/*.props` or `*.targets`, so nothing in the package can be configured: the consumer is the only place.

**Chosen:** one list, read by all three of build output, publish and `deps.json`, filtered in the one props
file every engine project, test project and game repo already imports - so it holds for `dotnet publish` and
for a game repo's own build without either naming a setting. A build that *does* name a runtime identifier
resolves its one system's assets into other lists (`NativeCopyLocalItems`, `RuntimeCopyLocalItems`) and is
untouched, which is what makes it safe to put in shared settings. The filter names what the engine does not
run on (`android|ios|tvos|maccatalyst|browser|wasi`) rather than what it does, because `runtimes/` also holds
assets under base identifiers a desktop build needs (`unix`, `any`), and a package version that adds another
phone system is excluded without the list changing.

### What it measures (owner's PC, Ryzen 9 9950X3D, inside the agent job)
- `dotnet build src/Economicon.Cli -c Release`, output folder: **84 MB before, 35 MB after**. `runtimes/` was
  80 MB of the 84 and is now 9 desktop folders (linux-arm, linux-arm64, linux-x64, linux-x86, osx-arm64,
  osx-x64, win-arm64, win-x64, win-x86); android-arm, android-arm64, android-x64, android-x86 and ios are
  gone. 15.01 s before, 16.23 s after - the build costs nothing either way.
- Longest output path, relative to the repo root: **128 before, 97 after** (the iOS framework's `Info.plist`
  under `runtimes/ios/native/SDL3.xcframework/ios-arm64_x86_64-simulator/SDL3.framework/`, against
  `Microsoft.Extensions.DependencyInjection.Abstractions.dll`). The longest path SDL now contributes is 79,
  `runtimes/osx-arm64/native/libSDL3.dylib`.
- SDL still loads from what is left: `econ bench presentation --json`, run from that Release build, took
  1.587 s and reported `"passed":1,"failed":0`, `presentation:input-frame` median 2,100 ns against a 4,400 ns
  baseline (-52.3 %), p99 3,400 ns against 7,800 (-56.4 %), max 4,100 ns, 0 hitches, `allocatedBytes: 0`, and
  `"produced":"1536 frames,..."` with a window, keys, mouse and the gamepad - so the native library came out
  of `runtimes/win-x64`. That is what I looked at for this task, besides the tests.
- `work/bench-ab`'s base-build path on this PC, with `TEMP` at `C:\Users\Trenton\AppData\Local\Temp`: a kept
  build sits at `<temp>/economicon-base-builds/<40-character sha>/` (99 characters) and its longest file
  reaches **158 of the 260 Windows allows (61 %)**; the throwaway worktree a build runs in sits at
  `<temp>/economicon-base-builds/building-<32 characters>` (100) and the longest path inside it is its own
  build output at **197 (76 %)**, or a checked-out source file at 205 (79 %). Before this change the same
  worktree reached 237 (91 %), and the test folder's longer prefix put it at 269 - over the limit, which is how
  the adversary's gate went red.

### Tests
- `DesktopOnlySdlRuntimesTests` (new, slow tier) builds `src/Economicon.Cli` in Release into a scratch folder
  and asserts no runtime folder outside win/linux/osx, all three desktop systems present, and no path over 120
  characters counted from the repo root. It builds to a scratch folder rather than into `bin/Release` because
  an incremental build there would still be carrying whatever an earlier build left; every path is measured as
  the one it would have had in the normal folder. With the props target removed it fails:

  ```
    Failed EconsReleaseBuild_CarriesNoNativeBuildForAPhoneOrATablet
       econ ships a native build for a system the engine does not run on, of android-arm, android-arm64,
       android-x64, android-x86, ios, linux-arm, ... win-x86
      Expected: <empty>
      But was:  < "android-arm", "android-arm64", "android-x64", "android-x86", "ios" >
    Failed EconsReleaseBuild_HasNoPathThatWouldCrowdTheWindowsLimit
       src/Economicon.Cli/bin/Release/net10.0/runtimes/ios/native/SDL3.xcframework/...../Info.plist
      Expected: less than 120
      But was:  128
  Failed!  - Failed: 2, Passed: 1, Skipped: 0, Total: 3
  ```
- A checkout that built before this change keeps the old `runtimes/` folders until its `bin/` is cleaned (the
  SDK copies assets in, it never deletes ones it no longer copies). Found here: `Economicon.RenderSmoke`'s
  Release output still held all 14. Nothing to fix in the code; worth knowing when a path length is measured in
  a long-lived checkout.

### The cleanup that replaced the real failure
`BaseBuildCache.Build` cleaned its throwaway worktree up in a `finally` that **threw**, so when a build failed
*and* the removal then failed, the caller was told the folder could not be deleted and never learned why there
was no build - and the worktree was left registered in the git dir every worktree of the repository shares.
Now the removal answers why the worktree is still there instead of throwing (`WhyTheWorktreeIsStillThere`),
and that answer is raised only on the path where nothing else failed. The analyzers forbid the old shape
outright (MA0072, CA2219: do not throw from a `finally`), which is the same finding from the other side; the
structure is a `catch`/`throw;` that cleans up and lets the original failure past, with the check on the
normal path.

Removal also runs `git -c core.longpaths=true worktree remove --force`. On Windows git refuses a path over 260
characters unless told to use the long form, and the repository's own setting is not enough: `core.longpaths`
is unset on the owner's PC. git ignores configuration it does not know, so one command line serves every
system.

`Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree` drives the race the cache documents
from the losing side: another run already holds the folder for this commit, the rename finds the name taken,
and what is there has no `econ.dll`. The test asserts the caller is told exactly that, that no worktree of
this cache folder is left registered, and that the cache folder holds nothing but the other run's build. Shown
able to fail against the old structure, with the removal made to fail the way a long path makes it fail (an
extra argument git rejects):

```
  Failed Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree [17 s]
  1)   Assert.That(failed.Message, Is.EqualTo($"The build kept at '{alreadyThere}' has no econ.dll."))
  Expected: "The build kept at '...\Temp\econom..."
  But was:  "The throwaway worktree at '...\Temp\econom..."
  2)   Assert.That(worktreesAfter, Does.Not.Contain(Path.GetFileName(_folder)))
  Expected: not String containing "b0a1c665527746f2bf3ca662a43be3ad"
  3)   The throwaway worktree the failed build ran in is still in the cache folder.
  Expected is <System.String[1]>, actual is <System.String[2]>
  Extra:    < "...\economicon-base-build-tests\3026757...\building-a5ed64af3bca484b8c01353f53c71faa" >
```

### Notes for review added by this change
- `quality/Economicon.props : changed (quality settings)` - the target that keeps the phone and tablet native
  builds out of every build; it is the narrowest place that covers the engine, the tests, a game repo and
  `dotnet publish` at once (decision record above).

### The full gate
`pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 622.4s (build 56.9s, tests (all) 562.7s, guard scan
2.7s), so the slow tier - the new Release build test, the window, input and bench tests - passes with the
exclusion in place. The notes it lists are the ones already on the branch plus the props line reasoned above;
the cache fix added none.

### The hosted Windows run, round 1's finding 2 (parked as Q1)
Confirmed at this branch's head and on `main`, so it is not this goal's. Run 48954372212 (606c973):
`check (windows-latest)` is `RED in 1,566.8s` with four `System.TimeoutException`s - the nested gate run
stopped after `00:05:00` and three fixture builds after `00:01:00` - and `compare-trails` then fails only
because the Windows trail never arrives. Run 48952030135 at `main`'s head (bbc30f8c) is the same shape:
`RED in 1,381.8s`, one timeout, `compare-trails` red behind it; every run on `main` since 2026-12-11 22:52 is
red the same way. Which tests run out of time varies per run (two, a different pair, at 91e5ab3), and this
goal's change did not move the suite: 1,559.2s before T10, 1,566.8s after. Linux, macOS, native-aot and the
local full gate are green. Raising `FixtureProject.BuildTimeout` or `RepoCopy.CheckTimeout` is loosening a
check, so it is Q1 for the owner rather than an assumption.

### Follow-ups
- `src/Economicon.RenderSmoke/bin/Release/net10.0/runtimes/` still holds the 14 runtime folders a build
  before this change left there; the SDK never deletes assets it no longer copies, so a long-lived checkout
  keeps them until its `bin/` is cleaned. Nothing reads them and a clean build is correct; not worth a task.
- `-c core.longpaths=true` on the removal carries no test of its own: a path over 260 characters that git
  fails on while the build before it succeeds cannot be created portably (the window is a few characters wide
  and machine-dependent). What is tested is that paths stay short and that a failed cleanup no longer hides
  the failure that mattered.

## Adversary round 2 (2026-12-12, branch head 08561f2)

**Verdict: SHIP.** Round 2 re-checked round 1's two findings only, as the skill's "one round per session, two
rounds at most" rule asks. Both are closed; no new finding. Nine notes, all non-blocking, below.

### Gates, measured here at 08561f2
- `pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: **`GREEN in 687.0s`** (build 35.4s, tests
  648.6s, guard scan 2.9s), with nine notes for review. Down from 821.6s at round 1's head, which is T10's
  80 MB of phone SDL no longer being copied into every build. The full gate before this goal was
  `GREEN in 368.4s` (T6).
- The adversary did not re-run the gate (a second simultaneous gate is what flaked round 1's own run); it
  re-checked the notes and ran targeted builds, publishes and filtered test runs instead, all green.

### Round 1 finding 1 (the bug that became T10): closed
Re-measured in the adversary's own worktree: `dotnet build src/Economicon.Cli -c Release` is 35 MB (from 84 MB)
with the nine desktop `runtimes/` folders and no `android-*`, `ios` or `tvos`; the longest path from the repo
root is 104 characters (from 128), against the test's 120 cap. `dotnet publish` with no runtime identifier is
the same 35 MB and `econ.deps.json` names no phone runtime, so publish and the deps file inherit the filter -
the claim T10's decision record makes. `dotnet publish -r win-x64 --self-contained false` still ships
`SDL3.dll`, so a build that names a runtime identifier is untouched. A project other than the CLI
(`tests/Economicon.Platform.Tests`) gets the filter too, and `../tradegame-game`'s `Directory.Build.props`
imports the same props file, so a game repo's own build gets it without naming a setting.

Both halves were mutation-tested. Deleting the `EconomiconDesktopOnlyNativeAssets` target fails
`EconsReleaseBuild_CarriesNoNativeBuildForAPhoneOrATablet` (naming all five phone folders) and
`EconsReleaseBuild_HasNoPathThatWouldCrowdTheWindowsLimit` (128 against the 120 cap). Dropping the failure-path
cleanup from `BaseBuildCache.Remove`'s `catch` fails
`Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree` on both leftover-worktree asserts. The
old throw-from-`finally` shape can no longer be written at all: re-creating it does not compile (MA0054,
MA0072, CA2219). `BaseBuildCacheTests` - the suite that turned round 1's gate red - passes all 8 in 4m48s,
building real throwaway worktrees at a 139-character prefix (139 + 104 = 243 of Windows' 260).

Nothing round 1 held is broken: 175 window-and-input tests and 14 platform tests pass;
`econ bench presentation --json` from the repo root is `passed:1 failed:0` with `presentation:input-frame` at
2,500 ns median, 4,200 ns p99, 6,900 ns max and `allocatedBytes: 0`, 43.2 % under the committed 4,400 ns
baseline, so SDL loads from the one desktop runtime that is left; `econ info --json` still lists
`Economicon.Platform` with no tier and `presentation: true`.

### Round 1 finding 2 (the CI timeouts): closed as correctly parked, and Q1's evidence widened
The adversary agrees Q1 is the owner's call, not an agent decision and not a task: raising
`FixtureProject.BuildTimeout` or `RepoCopy.CheckTimeout` is loosening a check, which goal.md *Owner decides*
and the workflow doc both reserve for him. It re-read the evidence at HEAD and found it accurate: at 08561f2
(run 48957727046) `check (windows-latest)` is `RED in 1,015.4s` and every failure is a
`System.TimeoutException` in an `Economicon.Quality.Tests` fixture that shells out; no window, input or bench
test failed and none was skipped; `native-aot` is green. `main`'s runs 48952030135 (1 timeout) and 48920359056
(3 timeouts) die the same way, so the branch's 2 to 4 sit inside `main`'s own range.

**New at 08561f2, after the adversary's report: `check (ubuntu-latest)` timed out too**, once, in the same
class: `HashTrail_WrittenByTwoProcesses_IsTheSameBytes: System.TimeoutException : dotnet ... econ.dll
hash-trail engine --out ... was stopped after 00:00:30`, `RED in 1,395.7s`. That is a third shell-out clock
(`Command.RunAsync`'s own 30-second default, `tests/Economicon.Quality.Tests/Command.cs`), not the two Q1
names. Evidence that it is the same clock and not a defect this goal introduced: ubuntu is green on `main`
(runs 48952030135, 48945247634, 48920359056) **and** green at the two previous heads of this branch
(48954372212 at 606c973, 48947328182 at 91e5ab3), and 08561f2 differs from 1bc7bdf only in `status.md`'s three
lines of text - no code, no test, no setting. The same suite is green locally in the full gate above.
Q1's *Context* is updated with it, because the owner's answer should cover the third constant, not only the
two. `gh run rerun` is outside what an agent may run, so the finish commit's run is the re-check; its result
is in the summary.

### Round 2's notes (follow-ups, not tasks)
- **The masking half of `BaseBuildCache.Remove` has no test that forces it.** With the mask written as
  `throw new InvalidOperationException(why, problem)` all 8 cache tests still pass: the suite only reaches the
  mask when git's own removal fails, which no test forces. The analyzers (MA0054) and the `core.longpaths`
  fix make the shape that caused the bug unwritable and a recurrence unlikely; a test that makes git's removal
  fail would close it, and cannot be written portably (round 1's note on the 260-character window).
- **On the failure path the removal's own reason is now discarded silently.** A worktree that really cannot be
  removed stays registered in the shared git dir with nothing said anywhere - no log line, no aggregate. The
  original failure is what the caller needs and now gets; a line naming the leftover would help an agent.
- **`CheckedOut`'s `git worktree add` does not pass `-c core.longpaths=true`**, only the removal does. A
  long-path checkout would fail with git's own message rather than a clear one.
- **`DesktopOnlySdlRuntimesTests` adds a `dotnet build` of econ (2-minute timeout) to the slow tier**, on the
  hosted runners where 1-minute fixture builds already time out. It passed in both runs since T10, but it is
  new flake surface on the Windows job - worth knowing when the owner answers Q1.
- **This goal added two test projects to the fast tier**, so the margin those shell-out constants have on a
  hosted runner is smaller than before, even though the failures predate the goal.
- **`econ bench`'s baseline path is resolved against the current folder.** Running `econ.exe bench
  presentation --json` from inside `bin/Release/net10.0` reports the baseline missing and `failed:1`; the
  owner's documented command, from the repo root, passes. Pre-existing, not this goal's.
- **The base-build cache's leftovers accumulate across sessions.** The shared git dir holds four `building-*`
  registrations from runs at other shas under `%TEMP%`; the adversary pruned the one its own mutation run
  left. Nothing for this goal to fix.
- Round 1's four follow-ups still read as follow-ups after round 2: `InputBindings.Resolve` is documented as a
  once-a-frame call and nothing in the repo calls it twice; the gamepad press-and-release-inside-one-frame
  limit is SDL's virtual device, not ours; the per-host `[JsonSerializable(typeof(InputBindingDef))]` context
  bites only a game repo copying a binding pack; `econ content`'s `defsChecked: false` leaves binding defs
  visible through `econ bench presentation --json`.
- All nine guard-scan notes have a reason here (lines ~546, ~727, ~929, ~1371-1382, ~1635 and T10's record);
  `^quality/` is `open` in `quality/protected-paths.txt`; `benchmarks/baselines.jsonl` is one added line, not
  a re-record; the goal's diff touches no process file.

### Disagreements with the adversary
None. Both rounds' findings are accepted as recorded: finding 1 became T10, finding 2 is Q1, and every note
above is a follow-up by the workflow doc's rule (*Keep the goal the size it was approved at*) - none of them
is a *Done when* item that is unmet, and none is reached by the goal's own use.
