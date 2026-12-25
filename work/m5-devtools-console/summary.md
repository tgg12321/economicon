# In-game console, tuning and speed

## For the owner
**What changed for you:**
- Press F1 in a game and developer tools open over it
- Type commands, change tuned numbers, pause or speed up time
- Mods can restyle every part of them

**Before you merge:**
- Run the sample with a window, press F1, type a command and change the number
- Timing on your PC is still waiting on you lifting the pause on heavy runs
- Eleven decisions are listed below for you to reverse if you want

## Details

### What was built

`Economicon.DevTools` is a new assembly a game's own program adds: a development build composes it, a release
build loads neither it nor its key. Pressing the key its pack binds (F1 by default) opens one view over the
running screen with three tools on it, and closes it again with the screen underneath drawing as it was.

- **The console** runs the control API's methods and the console commands modules register through `IModule`
  in one ordered registry, so the in-game console and a control client run the same entries - `TestMod`'s own
  command included, with no engine file naming the mod. A line is `<name> <value> <value>`; 64 lines of
  history are kept; a prefix completes over whole names. An unknown name, a missing or malformed value and a
  command that throws each answer a reason and the console goes on taking lines.
- **The tunables panel** lists every tunable the running world registered with its type, range and value,
  submits a change as the world's own `engine:set-tunable` command (applied at the next tick, in the command
  log, replaying to the same hash), and refuses an out-of-range value or an unregistered tunable with the
  reason.
- **The time controls** hold, go on, step one tick and run at speeds 1 to 5 (5, 10, 20, 40 and 80 ticks a
  second) through the game host's own controls, and work while the run is held. A click leaves the frame
  thread at once: the control is queued and the run's answer is read on a later frame, with the strip saying
  it is waiting until the boundary arrives.
- **The screens and the theme are an engine data pack**, `packs/economicon.devtools`, loaded through the same
  path as any mod: no engine file builds one of those screens in code, every widget carries the ID its layout
  def gives it, and a data-only test pack restyles the theme and changes a widget of a screen.
- **The sample program the owner runs** composes the tools in a development build and none of them in a
  release build, registers a tunable of its own (`sample:scene-east-span`, whole, 1 to 16, 8), and hands the
  keyboard and the pointer to the tools while they are open.
- **Zero bytes a frame**, closed and open with the console running a command every frame, and 0.004 ms median
  for the tools' own frame step over 5,000 open frames.

### How to see it working

```
# with a window: press F1, type a command, change the number
dotnet run --project samples/SampleScene.Run -c Release -- --window --size 900x700

# headless, as an agent reads it: the report names the tools' widgets and the run's own tunable
dotnet run --project samples/SampleScene.Run -c Release -- --capture tmp/tools.png --open-the-tools --seed 1 --tick 5 --size 900x700

# the pack's screens, theme and key binding, by ID, with the pack they came from
dotnet run --project src/Economicon.Cli -- content validate --json

pwsh -NoProfile -File scripts/check.ps1
```

### The adversary's verdict

**Round 1 (at `5282a100`): FIX FIRST**, four findings, all accepted, each turned into a task: the time
controls waited on the frame thread (T11), the held-run guard against a speed change had no test that could
fail (T12), the real-pointer path of the RUN and SET buttons was untested (T13), and the owner could not
perform his own check of the tunables because the sample's world registered none (T14).

**Round 2 (at `94bb62eb`): SHIP, no findings.** Every one of the four fixes holds and each revert probe fails
as it should: restoring the old spin fails the step test at 49.17 ms against the 13.9 ms budget; deleting the
held-run guard fails the new over-a-real-clock test; deleting the field read fails exactly the three
real-pointer tests; and three separate reverts of T14 each fail their own test. It found no process file
touched, no test removed, skipped or loosened, no suppression, no raised budget and no re-recorded baseline.

**Disagreements: none.** One of its notes was fixed here without another review: T11's claim that the
hold-and-go-on frame test caught the old 20.99 ms stall did not reproduce - with the spin restored that test
passes, because in its harness a hold click lands in the driver's between-tick wait. The step test is what
guards the budget; the T11 entry now says so, and retargeting that test is a follow-up.

### Assumptions, for the owner to reverse (questions.md)

- **A1** (Owner review): where the tools live - a separate `Economicon.DevTools` the game's program adds, the
  only shape under which a release build loads neither the assembly nor the key.
- **A2** (Owner review): the registry is built headless with the control API's methods moved onto it, the only
  shape under which the control API runs a module's console command.
- **A3**: a line is `<name> <value> <value>` with quotes, 64 lines of history, prefix completion over the
  whole name.
- **A4** (Owner review): a mod writes a console command exactly the way the engine writes one (the same kind
  for both), so a console and a control client cannot drift.
- **A5**: the three tools are one screen, `economicon.devtools:tools`, with one layout file each under it.
- **A6** (Owner review): the tools reach a world's console and tunables through two calls the game hands in.
- **A7** (Owner review): a widget can be told its text as characters, and the console's transcript uses that;
  the mechanism already existed inside the UI assembly and making it public was one line.
- **A8** (Owner review): while the tools are open they hold every key and the pointer, and nothing while
  closed.
- **A9**: the sample's panel lists and sets its own world's tunable, read once while the world is being built
  (rewritten by T14 from the constant it first chose).
- **A10**: one time control outstanding at a time, with the strip saying in words that the run has not
  answered yet, so a run serving a control client keeps its own answers.
- **A11**: the sample's panel is tested at the seam the tools hand it rather than through a new command-line
  switch; the wiring step a test could not see was removed instead of tested.

### Decision records (progress.md)

- **T1**: the declarations live in `Economicon.Core` and the registry in `Economicon.Session`, against two
  other homes, with what moving it would cost.
- **T1**: a registration declares a console command; running it came in T2.
- **T2**: how a typed line is written, how much history a session keeps and how a prefix completes, with
  sources and an allocation measurement.
- **T2**: where the code a console entry runs lives, now that the registry must run one.
- **T4**: the speeds 1 to 5 are 5, 10, 20, 40 and 80 ticks a second, in the tools' code, with the host itself
  taking any rate from 1 to 1000. Speed 3 is the host's own default.
- **T5**: one screen with one layout file a tool, because widgets under one holder are laid out in the order
  they were declared and a pack's files are read in no order a layout should depend on.
- **T6**: a development build is one whose own program builds a `DevelopmentTools` (the switch itself belongs
  to a later goal); the default key is F1, in the same place on every layout and not a character key. Either
  is one patched line in a pack.
- **T7**: text that changes every frame reaches a widget as characters, the option this engine was already
  built for.
- **T8**: a data-only pack patches one existing widget and one existing style rather than replacing files.
- **T10**: `DevelopmentTools` owns the tools' layout and input once a real game draws them.
- **T10**: a release build is proved to carry none of the tools by a test project that *is* the release build.
- **T11**: one control outstanding at a time (A10).
- **T14**: the panel's listing is read from the world as it is built, over a constant and over a live
  per-frame read (A9); the panel is tested at its seam (A11).

### Notes for review, with their reasons

`check.ps1` lists 14 note lines, each with its reason in progress.md:

- `samples/SampleScene.Run/SampleScene.Run.csproj` x4 (`<Compile Remove="DevelopmentToolsOverTheScene.cs" />`,
  `SampleTunables.cs`, `ToolsDefs.cs`, `ToolsDefsModule.cs`): each file reaches the tools, so a release build
  of the sample leaves it out - that is what the release-build *Done when* item asks for.
- `.github/gate-cli.slnf`, `gate-rest.slnf`, `gate-values.slnf`, `macos-gate.slnf` (CI): the new
  `Economicon.DevTools` project and its tests had to be added to every gate filter, which T2's acceptance
  requires.
- Six declared public API files (`Economicon.Core`, `Economicon.DevTools` shipped and unshipped,
  `Economicon.Session`, `Economicon.Sim`, `Economicon.UI`): the goal adds a public assembly and the registry,
  tunables and text-as-characters surface it needs. No symbol was renamed or removed; the public API gate test
  passes with every change reverted.
- Two legitimate test changes, each with its reason: `Economicon.Quality.Tests`' sample-scene content test now
  counts the two packs a development build of the sample adds and asserts they are last in the load order; and
  the time-control tests take the run's answer where a frame takes it, which is what T11's queueing changed.

### Still open

- **T9, the timing baseline on the owner's PC, is deliberately not run.** goal.md's *Performance* section holds
  every timing and baseline until the owner lifts his 2026-12-22 pause on heavy performance runs, and says the
  goal may merge without them. Scenario: the tools open over `table-load` with the console running one command
  per frame, in Release on a quiet PC. Budget: 99th percentile at most 6.9 ms, no frame over 13.9 ms, 0 bytes
  a frame; the same scene with the tools closed adding at most 0.05 ms to its median.
- **Nothing is parked for the owner:** questions.md holds eleven assumptions and no open question.

### Follow-ups (one line each, none blocking)

- Container widgets (`Row`, `Column`, `Scroll`) never paint their style's background, so the tools' panel is
  transparent and its entry fields are hard to see on a dark scene. A UI change, not a tools change, and the
  first thing the owner will notice.
- Three fast-tier assertions are wall-clock limits a loaded PC breaks (`Economicon.Cli.Rendering.Tests`' SDL
  `App` lifetime, and the two content fuzz per-case limits). They predate this goal and stopped two full-gate
  runs here; worth a goal with #87.
- `econ call` checks a name against its own static list, so a mod's console command runs from the in-game
  console and the control server but cannot be listed or called from the CLI.
- No shipped program serves the tools' widget tree over the `ui:*` control methods, so an agent drives them
  only through the test harness; and no automated run of the sample clicks SET end to end.
- `TimeControls` and `DrivenTicks` each keep their own "is it held" mirror, so in a control run the tools and
  the control API can disagree until the next click.
- A speed clicked while a control is outstanding is dropped with no sign in the strip, and a step clicked while
  a hold is outstanding replaces the waiting line with "hold it first".
- The sample's panel lists the value last submitted rather than what the world holds, so a set from the
  control API leaves its line stale.
- `HoldAndGoOn_...LeaveEveryFrameTheyLandInInsideTheBudget` does not catch the stall it was written for;
  retarget or drop it (the step test guards the budget).
- The sample's panel allocates per click (an ID to text a row, an interpolated answer); click-time only, but
  it is the path a modder's panel will copy.
- The speed ladder lives in the tools' code, so a pack cannot change what speed 5 means.

### The checks

- **Fast gate: GREEN in 198.9 s** (build 110.0 s, fast tests 79.4 s, guard scan 8.5 s) at `94bb62eb`; the
  adversary's own run in its worktree was GREEN in 166.0 s.
- **Full gate: red twice locally, each time on a different pre-existing test whose assertion is a wall-clock
  limit, never on anything this goal wrote** - the public-API gate's nested run hitting the known SDL `App`
  race (all 4 pass alone, 4 m 20 s) and two content fuzz per-case limits in an assembly this goal does not
  touch (5 pass alone, 1 m 37 s). Each red passed in the other run. The owner games on this PC and the gate
  runs below normal priority; CI runs the full gate on three systems on this pull request, with nothing else
  on them.
- **`tradegame-game`'s gate: GREEN in 11.7 s** against this worktree's engine (byte-identical `Economicon.Core.dll`),
  with no file in that repo changed.
