# A window, keyboard, mouse and gamepad: the SDL3 window, the event pump, per-frame input state with test injection, and input bindings as pack data

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown. The epic reserves no choice for this child beyond its guardrails, so *Owner decides* holds only those
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** A window, keyboard, mouse and gamepad
**Summary:** The engine opens a window on Windows, Linux and Mac and reads the keyboard, mouse and gamepad, including pads plugged in or pulled out while it runs. Which key does what is stored as data, so players and mods can change it.
**You'll get:**
- A window that opens, resizes and closes on Windows, Linux and Mac
- Every key press, click or button is ready for the very next picture
- Gamepads that can be plugged in or pulled out while playing
- Players and mods can change which key or button does what

## Why
After `m4-gpu-spike` the engine has the `ppy.SDL3-CS` package, the `App` instance that holds SDL's process-wide
handles, and the smallest `Economicon.Platform`, but no window anyone can use and no input. Design §10 puts the
window and keyboard, mouse and gamepad input in `Economicon.Platform` on SDL3, with input bindings as data in packs
so players and mods rebind. Design §9 requires a click or key press to be visible on the next frame and zero
managed allocations per frame; under §4.2's split that starts here: the first frame begun after an event must
already hold it in its input state. Input reaches the sim only as commands (principle 5, §4.7). `m4-render-core`
draws to this window, and `m4-game-host`, `m4-sample` and the control-API screenshots build on its input state
and injection.

## Dependencies
- **Depends on:** `m4-gpu-spike` on `main` (the package, `App`, the `Economicon.Platform` project and its public
  API files). This goal starts only once it is there.
- **M1 on `main`:** `m1-measurement` (the `Economicon.Testing` allocation helper and `econ bench`) and
  `m1-rng-ids` (`NamespacedId` in `Economicon.Core`, the `pack:name` rule); both already merged. No other M1
  child is needed.
- **Waits on (last tasks only):** M3's packs and defs (binding defs, the rebinding mod); M2's commands and
  loopback session (actions submitted as commands). Blocked reasons use the folder names the M2 and M3 epics
  give those children.
- **Shared with `m4-render-core`:** the presentation `econ bench` suite, keeping SDL unloaded for verbs that do
  not render, `econ info`'s presentation listing and the architecture test; whichever lands first builds them and
  the other reuses them.

## Done when
In this goal a **frame** is one call of the pump that produces one input state; the frame loop itself is
`m4-game-host`'s.
- [ ] **Window.** Through the `App` instance, a public API in `Economicon.Platform` creates a window (title,
      size, hidden or shown), resizes it, reports its size in pixels and its display scale, reports a close
      request, and closes it. Tests on Windows x64, Linux x64 and macOS ARM64 in CI (hidden window, run the way
      the agents choose in *Agents decide*) show: create, resize to a new size and read it back, the pixel size
      equals the logical size times the display scale within one pixel, an injected close request is reported,
      close frees the window and a new window can be made afterwards. On the owner's PC a test opens a visible
      window that does not take focus from another application (he may be playing), resizes it and closes it
      within a few seconds; progress.md records the run and the display scale it read.
- [ ] **Event pump and input state.** Each frame, the pump drains all pending events into that frame's input
      state: keys held, pressed this frame and released this frame; mouse position in the window (in the units
      the decision record names), movement, buttons held, pressed and released, and wheel; for each connected
      gamepad, its buttons (held, pressed, released) and axes. A press and release inside one frame are both
      seen (pressed and released this frame, not held). OS key-repeat events do not count as new presses. When
      the window loses focus every held key and mouse button reads released. A test per item.
- [ ] **Gamepads come and go.** A gamepad added while running appears in the next frame's input state with an
      ID and its name; one removed reads as disconnected in the next frame and its buttons and axes as released
      and zero; a pad removed and added again is reported as added again; several pads are told apart. Devices
      SDL does not recognise as a gamepad are logged once and ignored. Tests through injection on all three CI
      systems.
- [ ] **Test input injection.** A public, declared API injects a key down and up, mouse movement, a mouse
      button down and up, wheel motion, window focus lost and gained, a close request, a gamepad added and
      removed, and gamepad buttons and axes. Each injected event reaches the input state only through the pump,
      the same code path as a real event (the decision record shows how): a test shows an injected event is
      absent from every input state until the pump runs, and present in the first one after. Other children's
      tests and, later, the control API use it.
- [ ] **Next frame.** For a key, a click and a gamepad button, a test injects the event between two frames and
      shows it in the input state of the first frame begun after it, never later. A test injecting from another
      thread while the pump runs shows each event lands in exactly one frame (that one or the next), never lost
      and never seen twice.
- [ ] **Zero allocation and the budget.** The allocation test, written before the pump code, shows with the
      `Economicon.Testing` helper that a frame's pump and input-state update allocate exactly 0 bytes after
      warm-up, with a mixed burst of every injected event kind and a connected gamepad, with verbose input
      logging off and on (the log goes through `JsonLinesLogger`). `econ bench` has the `input-frame` scenario
      in *Performance*, in the presentation suite (named `<suite>:input-frame`; the suite name is the agents'
      choice and is not `engine`); on the owner's PC in Release it exits 0 within its budget at exactly
      0 bytes, with a committed baseline for that PC. The numbers are in progress.md.
- [ ] **Verbs that do not render start no SDL.** A test shows that `econ info --json` and `econ bench engine`
      neither load the SDL native library nor start SDL (the managed `Economicon.Platform` assembly may load
      for its metadata), while the `input-frame` run does both. `econ info --json` lists
      `Economicon.Platform` as a presentation assembly with no sim tier. An architecture test (created here if
      no earlier goal has) shows no headless project (`Economicon.Core`, `Economicon.Sim`, and each later
      headless project as it appears) and no tier L or A assembly references `Economicon.Platform`.
- [ ] **Bindings are pack data** (waits on M3's packs and defs reaching `main`). A binding def maps a key, a
      mouse button, a gamepad button or a gamepad axis to an action ID (a `NamespacedId`, `pack:name`). Each
      frame, bound actions are resolved from the input state (pressed, held, released, axis value) and can be
      read by action ID. A binding def with an unknown key or button name, a bad action ID or a missing field
      fails to load with an error naming the pack, file and line; a test per case. Resolving actions stays
      within the frame's 0 bytes.
- [ ] **A mod can rebind** (waits on M3's packs and defs reaching `main`). With a test data mod loaded after a
      base test pack, a test shows: one action rebound to another key, a new action bound to a gamepad button,
      a binding removed; the action state follows each change. The base pack and the data mod are plain test
      data with test action IDs; no engine file names the mod.
- [ ] **Bound actions reach the sim as commands** (waits on M2's commands and loopback session reaching
      `main`). A game or mod maps an action ID to a command; pressing the bound key submits exactly one such
      command to the session for a scheduled tick (holding it submits no more), and the command's effect
      appears in the world at that tick through M2's loopback session. A test shows it with a test action and a
      test command. The architecture test shows `Economicon.Platform` references no type that writes sim state
      (the world, its stores); the glue reaches the sim only through the session's command submission.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs (with
      the window and input tests running, none skipped), the NativeAOT job (with the window and input code
      included, trim warnings as errors), and the hash comparison once `m1-ci-hash-compare` has added it.

## Scope
**In:**
- In `Economicon.Platform`, with its declared public API: the window (create, resize, close, pixel size,
  display scale, close request); the event pump; the per-frame input state for keyboard, mouse and gamepads
  (added and removed, buttons, axes); test input injection for all three plus focus and close events; the input
  state as JSON (on demand, not per frame).
- Window and gamepad device events in the structured log with the frame number; key and mouse events at a
  verbose level, off by default.
- The presentation suite in `econ bench` with the `input-frame` scenario and its baseline on the owner's PC;
  keeping SDL unloaded for `econ` verbs that do not render; `econ info` listing presentation assemblies with no
  sim tier; the architecture test for the dependency rule (each shared with `m4-render-core`, whichever lands
  first).
- Binding defs in packs keyed by action IDs, per-frame action state, load errors with pack, file and line; the
  test pack and test data mod.
- Submitting bound actions as commands through M2's session.
- Decision records for: how injection enters the pump, how hidden-window tests run on CI runners, key identity
  (physical scancode or layout key), mouse coordinates and scale, gamepad IDs across removal, axis range and
  dead zone, the binding def's shape, where the action-to-command glue lives, and which thread may call the
  pump on each OS.

**Out:**
- Drawing anything, the swapchain, the frame report (`m4-render-core`; this goal provides the input state it
  will include).
- The frame loop and its threads, game speed and pause (`m4-game-host`); the input-response marker
  (`m4-sample`).
- Text entry and IME events, clipboard, key-repeat as text (M5 with its text fields).
- Fullscreen and display-mode switching, more than one window at a time, cursor shapes, relative mouse mode and
  cursor capture.
- Gamepad rumble, haptics, sensors, touch and pen; joysticks SDL does not map as gamepads (logged and ignored).
- Input by widget ID and gamepad navigation in the UI (M5).
- Audio and SDL storage.
- Choosing which key does what in any game: the engine provides the mechanism; the test bindings are test
  data.
- Hot reload of bindings while running (M3's hot reload swaps defs; whether bindings follow is decided when a
  goal asks).
- Any change to `tradegame-game`.

## Decisions already made
- **SDL3 through `ppy.SDL3-CS`** (design §10, §11), added by `m4-gpu-spike`. No other package.
- **Behind an engine interface** (§11): no SDL type appears in `Economicon.Platform`'s declared public API; a
  test checks the public API files name no SDL type.
- **One `App` instance, no statics of our own** (principle 4): windows, the pump and input state hang off the
  `App` instance the spike built. Use the names the spike shipped.
- **Presentation, no sim tier** (§5): floats are allowed (axes, scale); no `EconomiconSimTier`; nothing here is
  hashed.
- **Input reaches the sim only as commands** (principle 5, §4.7); presentation never writes sim state.
- **Every world runs inside a session** (principle 6): commands go through M2's loopback session.
- **Bindings are data in packs keyed by action IDs** (§10), using `NamespacedId` (`pack:name`, from
  `m1-rng-ids`), so players and mods rebind. Which key does what is each game's design.
- **"Visible on the next frame"** (epic): the first frame begun after an event is pumped holds it in its input
  state, so a presentation response can draw it; the sim's effect follows at the tick that applies the command.
- **Presentation scenarios are not in the `engine` suite**, so `econ bench engine` stays free of SDL; scenario
  names follow the existing `pack:name` rule for bench scenarios.
- **The input-frame budget is the epic's**: median ≤ 0.1 ms, 0 bytes per frame (provisional; §9 for input and
  allocation).
- **Code stays AOT-compatible** (principle 8): `IsAotCompatible`, no reflection-based code.
- **Native Windows only** for builds, tests and measurements; Linux and macOS are checked in CI.
- **The owner games on this PC**: window tests use small hidden windows; the visible-window run is brief and
  never takes focus.
- **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*).

## Approach
0. This goal starts once `m4-gpu-spike` is on `main`. A task that needs another goal's work merges
   `origin/main` first; if that work is not on `main` yet, the task is marked blocked with the reason "waits on
   `<child>` reaching main" (not an owner question), using the folder name the M2, M3 or M4 epic gives the child
   that delivers it, and the other tasks go on. The orchestrating session restarts the autopilot when it lands.
1. Allocation test and research first: how SDL3-CS hands over events (marshalling may allocate), how to inject
   so the real path is taken, how hidden windows run on each CI runner, and SDL's thread rules for the pump
   (macOS wants video and events on the main thread; NUnit runs tests on worker threads).
2. The window: create, resize, close, pixel size and display scale, window events logged; hidden-window tests on
   the three CI systems, then the visible run on the owner's PC.
3. Keyboard and mouse state and their injection, with the next-frame, key-repeat and focus-loss tests.
4. Gamepads: added and removed, buttons and axes, injection, several pads.
5. The input state as JSON, verbose input logging, the presentation suite with `input-frame`, SDL kept unloaded
   for verbs that do not render, `econ info`'s presentation listing, the architecture test, and the baseline
   (one lane at a time across all epics records a baseline). Check `main` first for `m4-render-core`'s versions
   of these.
6. Binding defs in packs, per-frame action state and the data mod test (waits on M3's packs and defs reaching
   `main`).
7. Bound actions submitted as commands through the loopback session (waits on M2's commands and loopback
   session reaching `main`).

Rejected: reading SDL's own keyboard and mouse state arrays (injected events would bypass them, and a press
and release inside one frame would be lost); callbacks or events for modders (no hooks; views read the state);
bindings in code (§10 makes them data); putting `input-frame` in the `engine` suite (that run would load SDL).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, exactly 0 bytes per frame after
warm-up.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `input-frame`: event pump and input state, one frame | median ≤ 0.1 ms; 0 bytes per frame; an injected key, click or gamepad button is in the input state of the first frame begun after it | provisional; §9 (input, allocation) |
| regression budget, `input-frame` | fail when median is over baseline by 10 %, or 99th percentile by 25 % | provisional (owner, 2026-12-06, as in M1) |

The scenario's shape is the agents' choice and is recorded: at least a hidden window, one connected injected
gamepad, and each frame a mixed burst of at least 32 injected events of every kind, with action resolution
included once bindings land. The time is CPU time from the start of the pump to the frame's input state being
complete; injecting the burst happens before the timed span, and no GPU work is in it. Provisional budgets
follow the epic's rule: agents may tighten one from their measurements, never loosen it; one that cannot be met
is parked as a question with the measurements while tasks that do not depend on it go on. A budget measured
while other lanes run or while the owner plays is judged as measured: a pass stands; a miss is re-measured on a
quieter PC before it counts. Developer loop: no new limit; each fast test stays within 1 s with small hidden
windows. The summary states the full gate's time before and after.

## Moddability
No mod loader until M6, so a C# mod is handed in in-process. Input bindings are defs in packs: a data mod adds,
patches, replaces or removes a binding of a key, mouse button, gamepad button or gamepad axis to an action ID,
under the same rules as the base pack's. Action IDs are `pack:name`, so a mod names its own actions in its own
pack. A mod's presentation code reads the input state and action state through the same public API the engine
uses; a mod's actions reach the sim only as commands, like the engine's. Engine numbers a game or mod would tune
(axis dead zone, if any) are passed in by whoever builds the host, so they can move into content without a
rewrite. No hooks, callbacks or options for modders. Proof: the *Done when* item "A mod can rebind".

## Visibility
- A frame's input state (keys, mouse, pads, active actions) serializes to compact JSON on demand;
  `m4-render-core`'s frame report and, later, the control API include it.
- Window events (created, resized, display scale changed, focus, close requested) and gamepad added and
  removed are in the structured log with the frame number; key and mouse events at a verbose level, off by
  default. A test reads them back from the JSON lines.
- `econ bench --json` reports `input-frame` with median, 99th percentile, maximum and bytes per frame.
- `econ info --json` lists `Economicon.Platform` as a presentation assembly with no sim tier.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** how injection enters the pump (for example SDL's own
event queue or virtual devices); how hidden-window tests run on CI runners (SDL's offscreen or dummy video
driver); key identity (physical scancode, layout key, or both); mouse coordinates (pixels or logical units) and
how display scale applies; gamepad IDs across removal and re-adding; axis range and dead zone; the shape of the
binding def; where the action-to-command glue lives (within the dependency rule: nothing in the headless stack
references presentation); which thread calls the pump on each OS and how tests satisfy macOS's main-thread rule;
how the visible window avoids taking focus; the presentation suite's name and the `input-frame` shape within
*Performance*; how `econ` keeps SDL unloaded for verbs that do not render and how `econ info` marks presentation
assemblies; public type and member names; exception types; internal layout.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package or tool
beyond `ppy.SDL3-CS` (Xvfb on CI is one); anything that weakens a check, such as a CI system where window or
input tests cannot run at all; any owner-controlled file not granted below; any departure from the design doc
beyond the §3 departure `m4-gpu-spike` parked.

## Owner files this goal may change
- None. Declared public API files, CI workflows, quality settings and bench baselines are open files (change
  them with a one-line reason in progress.md). The `quality/Packages.props` line for `ppy.SDL3-CS` is
  `m4-gpu-spike`'s.

## Risks and unknowns
- **Allocations through the bindings.** SDL3-CS's event handling and string marshalling (device names, key
  names) may allocate. The allocation test comes first; names are read once per device, not per frame.
- **macOS main-thread rule.** SDL wants video and events on the main thread on macOS; NUnit test threads are not
  it. Research before building; `m4-game-host` builds its threads on what is found here.
- **CI runners have no display.** The hidden-window method must work on all three runners; whether SDL's
  offscreen or dummy driver delivers injected keyboard, mouse and gamepad events the same way is checked on day
  one.
- **`econ info` reaches assemblies through anchor types** (`EngineAssembly.Holding`), which loads the managed
  assembly. Listing `Economicon.Platform` must not start SDL or load its native library; the test checks the
  loaded native modules.
- **Injection that skips the real path** would make the next-frame tests prove nothing; the "absent until the
  pump runs" test guards it.
- **Virtual gamepads.** Injected gamepads may depend on SDL's virtual-device support on each OS; if one runner
  cannot add a virtual pad, that is recorded and parked only if it weakens a check.
- **The pieces this goal waits on.** M3's packs and defs and M2's commands and loopback session are being
  built in parallel; their tasks are ordered last and blocked by the rule in *Approach* until they land. If
  what they ship differs from what the epic expects, follow what shipped.
- **Shared pieces with `m4-render-core`** (presentation suite, SDL kept unloaded, presentation listing,
  architecture test): both lanes may start them; merge `origin/main` before building one and reuse what landed.
- **The binding def is modder-facing.** Its shape is costly to change once mods ship it; keep it small and
  record the choice for the owner's review.
- **Context size.** Plan each research step and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `input-frame` listed with its numbers and baseline.
3. Run the visible-window test named in the summary: a window opens, resizes and closes.
4. Read in `work/m4-platform-input/progress.md`: the decision records, the allocation numbers, and the CI runs
   on the three systems.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
