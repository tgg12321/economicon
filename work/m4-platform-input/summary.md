# A window, keyboard, mouse and gamepad

## For the owner
**What changed for you:**
- A window that opens, resizes and closes on Windows, Linux and Mac
- Every key, click and gamepad button is ready for the very next picture
- Players and mods can change which key or button does what
**Before you merge:**
- One question waits on you about checks that run out of time on shared machines
- The Windows automated run stays red until you answer, so hold the merge
- You can watch a real window open, resize and close; the details below say how

## Details

**Status: needs owner.** Everything the goal asked for is built, tested and green on this PC, and the
adversary's second round says SHIP. The one *Done when* item left open is *Gates*' "CI on the goal branch is
green": the hosted Windows job is red, and has been red on `main` since before this goal, purely on
`System.TimeoutException`s in quality tests that shell out to `git`, `dotnet build` or `check.ps1`. Fixing it
means raising a timeout, which is loosening a check and so the owner's call (goal.md *Owner decides*). That is
Q1 in questions.md; nothing else blocks.

### What was built

`Economicon.Platform` grew the whole input half of the platform layer, all of it hanging off the one `App`
instance and all of it in the declared public API, with no SDL type in it:

- **The window.** `Window` (title, size, hidden or shown, `Resize`, `WidthInPixels`/`HeightInPixels`,
  `DisplayScale`, `Dispose`) with close-request and focus reporting. Hidden-window tests run on all three CI
  systems through SDL's `offscreen` video driver, none skipped; the same test with the system's own driver
  puts a real window on screen.
- **The event pump and the frame's input state.** `EventPump.NextFrame()` drains every pending SDL event into
  one `InputState`: keys held/pressed/released, the mouse's place, movement, buttons and wheel, and each
  connected gamepad's buttons and axes. A press and release inside one frame are both seen; OS key-repeat is
  not a new press; losing focus releases every held key and button.
- **Gamepads coming and going**, with an id and a name, several told apart, a device SDL does not map logged
  once and ignored.
- **Test injection** (`InjectedInput` for keys, mouse, wheel, focus and close; `InjectedDevice` for a pad),
  every injected event going in through `SDL_PushEvent` and SDL's own queue, so it takes the same path a real
  event does. A test shows each kind absent from every input state until the pump runs and present in the
  first one after, and injection from another thread lands in exactly one frame.
- **Bindings as pack data.** `InputBindingDef` (`engine:input-binding`) maps a key, mouse button, gamepad
  button or gamepad axis to an action ID; `InputBindings.Action(id)` reads the frame's `ActionState`. A bad
  name, action ID or missing field fails the load naming pack, file and line. A test data mod rebinds an
  action, binds a new one to a pad button and removes a binding, with no engine or source change.
- **Bound actions as commands.** `ActionCommands.Add(action, commandType, payload)` is the game's or mod's
  one-line map; a press submits exactly one command to the session for a scheduled tick, holding submits no
  more, and the effect shows in the world at that tick through M2's loopback session. Presentation still
  writes no sim state, which the architecture test holds.
- **Visibility.** `InputStateJson.Write` serializes a frame (window, keys, mouse, pads, actions) on demand;
  window and gamepad events are ordinary log lines with the frame number, key and mouse events sit below debug
  and are off by default; `econ info --json` lists `Economicon.Platform` with no tier and `presentation: true`.
- **Performance.** `econ bench presentation` with the `presentation:input-frame` scenario and its baseline for
  this PC. SDL stays unloaded for verbs that do not render.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench presentation --json
dotnet run -c Release --project src/Economicon.Cli -- info --json
```

A real window on screen (run from the repo root; without the driver named it goes through `offscreen` and puts
nothing anywhere):

```
$env:SDL_VIDEO_DRIVER='windows'; dotnet test tests/Economicon.Platform.WindowAndInput.Tests `
  --filter "FullyQualifiedName~AWindowShownOnScreen"
```

It opens a 640x360 window, resizes it to 960x540 and closes it inside a couple of seconds, and never takes the
keyboard, so it is safe to run while playing.

### Numbers

- `presentation:input-frame`: **2,500 ns median, 4,200 ns p99, 6,900 ns max, 0 bytes a frame** - 43 % under the
  committed 4,400 ns baseline for this PC, against a 0.1 ms (100,000 ns) budget. Still 0 bytes at eight times
  the events, twenty times the bindings and four pads (15,800 ns median). The budget was not loosened and the
  baseline is one added line, not a re-record.
- The visible-window run on this PC: `video driver: windows`, `640x360 logical, 640x360 pixels, display
  scale 1`, resized to `960x540 logical, 960x540 pixels`, keyboard focus `False`.
- The full gate here: **`GREEN in 687.0s`** (build 35.4s, tests 648.6s, guard scan 2.9s). It was 368.4s before
  the goal; nearly all the growth is the window and input tests' own run. `../tradegame-game` built against
  this worktree: `GREEN in 10.4s`, with no file in that repo changed.
- `econ`'s Release output went from 84 MB to **35 MB** (T10), and its longest path from the repo root from 128
  to 104 characters.

### Adversary verdict

**Round 2 (branch head 08561f2): SHIP**, no new findings, no disagreements. Round 1 (head 91e5ab3) was
FIX FIRST with two findings: a bug that became T10 (80 MB of phone and tablet SDL copied into every `econ`
build, which pushed the base-build cache's worktree paths past Windows' 260-character limit, and a cleanup
failure that replaced the real failure), and the Windows CI timeouts, now Q1. Round 2 re-measured both as
closed: build output, `dotnet publish` with and without a runtime identifier, a second project and the game
repo's import chain all carry only desktop SDL; deleting the exclusion or the cleanup fails the new tests; the
old throw-from-`finally` shape no longer even compiles; and the 8 base-build-cache tests that turned round 1's
gate red all pass. Both rounds are recorded in progress.md as `Adversary round 1` and `Adversary round 2`.

### Assumptions made (reverse any of them)

- A1: Most tasks were marked as waiting for the graphics groundwork rather than discovered blocked.
- A2: Which other goals the last three tasks waited for.
- A3: The window and input tests live in a test project of their own.
- A4: The window-on-screen test runs everywhere and asserts what the driver in use allows.
- A5: Controls follow where a key sits, not the letter printed on it.
- A6: The mouse is reported in the window's own units, not in pixels.
- A7: The engine looks for gamepads only when whoever builds the game asks it to.
- A8: The frame's state is written as JSON by hand, in the shape the engine's reports use.
- A9: Window and gamepad events are ordinary log lines; key and mouse events sit below debug.
- A10: A saved binding says what it acts on, which device it is on and which control.
- A11: A control is written by the name the engine already shows for it.
- A12: A stick or trigger reports how far it is pushed and never counts as held down.
- A13: Two keys can do the same thing, and the second one does not start it again.
- A14: A key gives a command through a line the game wires, not through the engine knowing the game.
- A15: A press gives one order; holding the key gives no more.

### Decision records in progress.md

- How an injected event enters the pump: pushed through SDL's own queue, so injection takes the real path.
- How hidden windows and injected events run on CI: SDL's `offscreen` driver, nothing skipped or conditional.
- Which thread may call SDL's video and event functions: the App records its creating thread and every call
  checks it, throwing and naming both threads; the fixtures are non-parallelizable.
- What the bindings allocate on the frame path: nothing, once the event struct is read without marshalling.
- The public API's shape and names: `Window`, `EventPump`, `InputState`, `InjectedInput`.
- Logical size, pixel size and display scale: the engine reports logical units and the scale beside them.
- How the fixtures satisfy SDL's thread rule: five non-parallelizable fixtures, each with its own App.
- How the visible window avoids taking the keyboard: shown but unfocusable, asserted against what the driver
  in use can do.
- Key identity: the physical key (USB usage page scancodes), each member's value equal to its scancode.
- Mouse coordinates: logical units as floats, with separate numbers rather than a vector type.
- The layout that holds keys and buttons at zero bytes: an internal bitset, so no layout is in the public API.
- A gamepad's id across being unplugged: a new id each time it arrives; seat-keeping is a host's business.
- The axis range and the dead zone: a raw float, with no dead zone taken out; a host passes one later.
- How an injected gamepad is made: SDL's virtual device, hanging off the App; a press and release inside one
  frame cannot be injected on a pad.
- Where a pad's name is read: once at connect, SDL's own name, "unnamed" when it has none.
- How a frame's state is written as JSON: one line a frame report or the control API embeds as it is.
- Which level each input line carries: window and pad events ordinary, key and mouse below debug.
- How a log line names a key, a button and a place: the engine's own one spelling, places rounded for the line.
- The presentation suite's name: `presentation`, so the scenario is `presentation:input-frame`.
- The `input-frame` scenario's shape: 64 warm-up and 1,024 measured frames, a 32-event burst injected outside
  the timed span, a hidden window and one injected pad.
- How `econ` keeps SDL unloaded for verbs that do not render: the suite name is matched before a suite is
  made, and `info` anchors on an enumeration rather than the App.
- How the test reads what SDL the process has loaded: the process's loaded native modules, at four points.
- How `econ info --json` marks a presentation assembly: `"presentation": true` with a null tier.
- The binding def's shape: device and control as two named fields, so a fault points at the wrong value.
- How inputs are named in data: the engine's one spelling, compared ordinally.
- How an action ID is carried: a `NamespacedId` on the def, read back by that id.
- How bound actions are resolved each frame at zero bytes: one pass over the bindings, which is also what makes
  a press and release inside one frame both visible.
- Where the binding def's serialization metadata lives: the type is the engine's, the context is each host's.
- Where the action-to-command glue lives: `ActionCommands` in presentation, with the payload as a delegate
  over a byte writer, so a mod writes its own command's bytes.
- How non-desktop SDL runtimes are kept out of every build: one shared props target filtering the resolved
  runtime assets, so build, publish and the deps file all inherit it.

### Notes for review from the full gate (nine, all reasoned in progress.md)

- `.github/macos-gate.slnf` (CI): the new test project creates no GPU device, so the macOS gate must list it
  or the window and input tests would not run there at all.
- `quality/Economicon.props` (quality settings): T10's target that filters the non-desktop SDL runtimes.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: declares the window, pump, input state, injection,
  gamepads, the binding def and the action state.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `BenchmarkScenario.BeforeEachTick`, which a scenario
  needs to put a frame's events in place outside the measured span.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `ContentStage.Checks`, the stage a caller's check
  reports under, which M3 left unnamed.
- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:29` and `tests/Economicon.Quality.Tests/EconProcessTests.cs:36`
  ("skips or retries a test"): the single line each compares `econ info --json` against now holds the
  presentation assembly. Nothing is skipped or retried; the scan reads a changed string that way.
- `test removed or renamed: Bench_ASuiteNothingBelongsTo_NamesTheEnginesSuiteAsTheOneTheVerbRuns`: renamed to
  `..._NamesBothSuitesTheVerbRuns` and widened to `Suites: engine, presentation`, because the verb now knows
  two suites. What it was written to catch is unchanged.
- `benchmarks/baselines.jsonl`: one added line, the `presentation:input-frame` baseline for this PC. Not a
  re-record of an existing one.

No suppression, no skipped or inconclusive test, no loosened budget and no re-recorded baseline anywhere in the
goal, and the diff touches no process file.

### Questions still parked

- **Q1 (T10):** what to do about the automated runs timing out. The hosted Windows job is red only on
  `System.TimeoutException`s in quality tests that shell out (`FixtureProject.BuildTimeout` 1 min,
  `RepoCopy.CheckTimeout` 5 min, and `Command.RunAsync`'s own 30 s default); `main` is red the same way at the
  merge-base, so it predates the goal. The recommendation is to give those checks more time on CI. Raising a
  timeout is loosening a check, so it is the owner's.

### Follow-ups (not tasks)

From the tasks: a display scale other than 1 is exercised nowhere; the mouse is not reported in pixels (one
multiplication a caller makes); nothing reads a key's printed symbol yet; two keyboards read as one; a pad's
buttons beyond the standard fifteen read zero; nothing reads a pad's player number or kind; a log line cannot
hold a fraction, so places round; gamepad axes have no verbose line; what is paid once between the 64th and
512th frame is warmed away rather than identified; a dead zone and a stick-direction reader want M3's
tunables; a binding cannot say "Shift and S"; the glue is not in the bench scenario; no log line per command
submitted; `econ content` reports `defsChecked: false` for binding defs, so they are visible through
`econ bench presentation --json` instead.

From the adversary: `InputBindings.Resolve` is not idempotent within a frame (one call a frame is all the repo
makes); a press and release inside one frame cannot be injected on a pad; each host must declare its own
`[JsonSerializable(typeof(InputBindingDef))]` context for the AOT build; the masking half of
`BaseBuildCache.Remove` has no test that forces it and the removal's own reason is now discarded silently;
`CheckedOut`'s `git worktree add` does not pass `-c core.longpaths=true`; the new desktop-only-runtimes test
adds a 2-minute `dotnet build` to the slow tier, which is new flake surface on the hosted Windows job;
`econ bench`'s baseline path resolves against the current folder, so running it from `bin/` reports the
baseline missing; stale `runtimes/` folders left by builds before T10 stay until `bin/` is cleaned; the base
build cache's throwaway worktree registrations accumulate across sessions.

### Checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/m4-platform-input`: **`GREEN in 687.0s`** (build
  35.4s, tests 648.6s, guard scan 2.9s, nine notes). Fast check after the last docs commit: `GREEN in 71.1s`.
- `../tradegame-game` against this worktree: `GREEN in 10.4s`, no file in that repo changed.
- CI at `db8abbb` (run 48960638293): `check (ubuntu-latest)` **success**, `check (macos-latest)` **success**,
  `native-aot` **success**, `check (windows-latest)` **failure** - four `System.TimeoutException`s, all
  `git add --all was stopped after 00:01:00` in the quality-test fixtures, no window, input or bench test
  failing and none skipped - and `compare-trails` failure only because the Windows trail never arrives. That
  is Q1. One run earlier (`08561f2`, run 48957727046) `check (ubuntu-latest)` also timed out once, on
  `HashTrail_WrittenByTwoProcesses_IsTheSameBytes` at the 30-second shell-out default; it is green again at
  `db8abbb` with the same code, and green on `main`, so that one was the same clock flaking rather than a
  defect. Q1's context carries it, so an answer can cover all three constants.
