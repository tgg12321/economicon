# Progress: m5-sample-screen

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main`. Every screen here is a layout file in the sample's pack; read
  `work/m5-layout-files/summary.md`, `work/m5-charts/summary.md` and `work/m5-ui-control/summary.md` first.
- Other goals change the samples, the host and the control service at the same time: `m7-idle-game`, `window-settings`,
  `engine-audio`, `crash-reports`, `m5-devtools-console`. Keep edits to shared files small and commit them on their own.
- Every `dotnet build` and `dotnet test` you run takes `-m:8`: each one otherwise starts a helper per processor and six agents
  together run this PC out of memory (owner, 2026-12-24).
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. No two tasks may depend on each other in a circle. A task that proves too big stays open with a progress entry
  that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24 - Planned 10 tasks

The goal's eight *Done when* items became ten tasks. **Why ten and not eight** (plan-goal, step 3): four items
each need a proof of their own across Windows, Linux and macOS (the size references, the modded references,
the five injected inputs, the native publication), and item 1 names six widget groups that each need their
own layout data, binding, module-side synthetic data and test. Eight tasks would have put two CI matrices or
three widget groups in one session. T5 (two criteria) and T3 (three) are small and sit next to the tasks in
their own area, so a session may pair either with its neighbour (workflow doc, *Spend context on the task*).

**Order** follows goal.md's *Approach*: the program and an empty screen from a pack (T1), one widget group per
task through the control API (T2-T5), then the sizes and the references (T6, T7), then the data mod (T8), then
the native build (T10). T9 (input on the next frame) depends only on the button and the table, so it can be
taken as soon as T3 and T4 pass rather than waiting for the references.

**What is already there, and what this goal adds.** Everything under *Dependencies* is on `main`. The engine
has every widget kind this screen needs (`src/Economicon.UI`: tabs, list, table, line and bar charts, button,
checkbox, tooltip, text and number fields), screens as pack data opened by `pack:name`
(`ScreenLibrary.Load.cs`), bindings to published view models, the six `ui:*` control methods, and the
reference-picture machinery the scene sample uses (`.github/sample-capture.ps1`,
`.github/sample-comparison.ps1`, `econ compare-pictures`, `.github/sample-references/`). What is missing is a
game-shaped program that puts a real screen in a real window: `work/m5-ui-control/questions.md` A11 says the
engine's own check screen is laid out and served but never drawn, and "a window waits on the sample screen".
So the tasks are mostly the sample's own pack data, its tier L module and its program, not engine work.

**Engine gaps go in the engine** (goal.md, *Approach*). A task that finds a missing engine piece adds it to
`Economicon.UI`, `Economicon.Host` or the renderer with its own test there, never a workaround in the sample,
and lists the addition in its progress entry. That is the one way a task here touches `src/`.

**Risks, and why neither needs a spike.** Text rasterizing differently per system is already answered by the
scene sample, whose committed references are exact-pixel per system and include drawn glyphs
(`work/m4-sample-ci/summary.md`); this goal reuses that comparison and tolerance unchanged, and T7's first
criterion forbids raising it. Software rendering being slow in CI is handled inside T7, whose first criterion
measures the screen's capture time and records which cases get a full-resolution render.

**Settings, CI and golden files these tasks will change**, each with its reason at the time (workflow doc,
*Settings and test changes are yours*): `Economicon.slnx` and every `.github/*.slnf` (T1, the new projects);
`PublicAPI.Unshipped.txt` of any engine project a gap is filled in; `.github/workflows/ci.yml` and the capture
and comparison helpers beside it (T7, T8, T9, T10); and new committed reference pictures with their provenance
(T7, T8). No task needs a process file.

**Two assumptions were taken at planning**, both marked for owner review in questions.md: the screen is a new
program beside the scene sample rather than a second mode of it (A1), and its reference pictures are kept the
way the scene sample's are (A2). No question is parked: nothing here is a creative choice or a guardrail.

**Outcome 8** (the full gate, CI on three systems and `tradegame-game`'s gate) is confirmed once, at the end,
by `finish-goal`; no task re-runs gates. T1 keeps the solution and its filters whole so the gate stays green
from the first commit.

## 2026-12-25 - T1: the sample screen's program opens an empty screen from its own pack

**What changed.** Three new projects and one new test project, all in `Economicon.slnx` and in every
`.github/*.slnf` (the test project in `gate-rest` and `macos-gate` alone, as `GateSolutionTests` requires):

- `samples/SampleScreenPack/` (tier L) - the sample screen's base pack. It holds the screen as layout data
  (`pack/defs/screens.json`: the screen `samplescreen:main` and the one container `samplescreen:body`, written
  in 1920x1080 logical units) and the simulation side that publishes what the screen will show: a bounded set
  of 16 lines, each with its own number and a fixed-point reading that is a function of the tick, published as
  `samplescreen:lines`. The pack ships the repository's one font at `fonts/samplescreen/syncopate.ttf` with its
  licence and notice.
- `samples/SampleScreen.Presentation/` - the reader's side: the published row type, its writer, and `ScreenView`,
  which opens the screen out of the loaded library, lays it out each frame and writes it to a draw list.
- `samples/SampleScreen.Run/` - the program: its command line, its report, the composition (pack, world,
  session, host, view) and `DrawnScreen`, the one frame of interface that gives the view's list to the renderer.
- `tests/SampleScreen.Run.Tests/` - the command line, the report and every failure the program can reach
  without a GPU.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 146.5s` (build, fast tests, guard scan).
The task's own tests: `SampleScreenArgumentsTests` (13), `SampleScreenReportTests` (5),
`SampleScreenFailureTests` (4), `SampleScreenWithoutSdlTests` (1) - 23 passed in
`tests/SampleScreen.Run.Tests`; `SampleScreenContentTests` (9) and `SampleScreenRendererBuildTests` (1) in
`tests/Economicon.Quality.Tests`, with `PresentationArchitectureTests` (71 with the rest of its class) green.

**Looked at, not only tested** (CLAUDE.md, *Agents must be able to see everything*):
- `dotnet SampleScreen.Run.dll --capture screen.png --size 320x192 --tick 2 --frames 3` exits 0 and writes
  `{"contentRoot": ".../samples/SampleScreenPack/pack", "packs": ["samplescreen"], "screen":
  "samplescreen:main", "widgets": 2, "publicationTick": 2, "gpuBackend": "direct3d12", "host": {...}}` with the
  host's whole frame report nested, including `render.frameTimeMilliseconds` 0.492 on an RTX 3090, and the
  report written again beside the picture.
- `econ content validate samples/SampleScreenPack/pack` exits 0 and prints
  `1 screen / samplescreen:main at samplescreen defs/screens.json:7`, with every field of the widget and its
  line. With `engine:column` replaced by a kind nothing registers it exits 1 with
  `checks samplescreen/defs/screens.json:15:13: unknown-widget-kind: ...` naming the registered kinds.

**Decisions.** All routine, one line each:
- *The sample screen's interface code reaches no renderer at all, rather than merely not calling one.*
  `Economicon.UI` references `Economicon.Render` (a draw list's quad carries an `Rgba`), so the reference would
  arrive through it. `samples/SampleScreen.Presentation` sets `DisableTransitiveProjectReferences`, so the
  renderer is not there to call: the view writes a draw list and `SampleScreen.Run`, which keeps the renderer
  reference, gives that list to it. Chose this over a banned-API list because it is a property of the one
  project rather than a rule the whole repository is held to, and because it makes a renderer call a compile
  error (`SampleScreenRendererBuildTests`) rather than an analyzer finding.
- *A new pack family (`samplescreen`) rather than more packs under `sample`.* Chose it over extending the scene
  sample's `sample` pack so a failure in either sample points at exactly one of them (goal.md A1 already split
  the programs).
- *The program's own module declares the engine's screen and widget def types* (`ScreenDefsModule`,
  `ScreenDefs`), as `Economicon.Cli` does for itself: a presentation assembly holds no static field of its own
  and a serializer context is made of them. `SampleScreen.Run` therefore joins
  `AssembliesThatReadADefTypeOfTheirOwn` in `PresentationArchitectureTests`.
- *`--show` and not `--window` is what opens a window a person can see.* A windowed run is hidden and
  unfocusable unless the line asks for it, because the owner plays on the machine agents work on; that is also
  what lets the hidden-window case exit 0 on its own while the owner's own run draws until he closes it.
- *The screen is written in 1920x1080 logical units.* Every size T6 names is a whole scale of it.

**Notes for review the change added**, each with its reason:
- `.github/gate-cli.slnf`, `.github/gate-rest.slnf`, `.github/gate-values.slnf`, `.github/macos-gate.slnf`:
  the four new projects, which `GateSolutionTests` requires of every project of the solution.
- `samples/SampleScreen.Presentation/PublicAPI.*.txt` and `samples/SampleScreen.Run/PublicAPI.*.txt`: the
  declared public API of two new projects. The program's are empty on purpose: it is a composition, so anything
  that leaks out of it fails the build.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the new list of renderer projects is
  written one name a line because the guard scan reads a bracket followed by the word `Platform` as a test
  marked for one operating system. The scan's note was a false positive, not a test marked anything.

**Follow-ups noticed** (not tasks: no *Done when* item is unmet without them):
- A run reaches the tick it was asked for by drawing frames until the simulation gets there on the real clock,
  so `--tick 2` drew 1190 frames in about half a second and `frames` in the report is the frames drawn rather
  than the frames asked for. The scene sample stops its simulation on the asked tick with a clock of its own
  (`samples/SampleScene.Run/CaptureClock.cs`); T7 needs that for a picture to be the same every run, and is
  where it belongs. `--frames` is documented as the fewest frames a run draws.
- Nothing rasterizes glyphs off the frame thread yet (the empty screen shows no text).
  `samples/SampleScene.Run/SceneLoadingThread.cs` is the shape that will be needed from T2 on.
- The screen is laid out at `UiScale.One` and ignores the display scale the frame carries. T6 is where the
  scale comes in.
- A frame of this screen has no allocation test yet; goal.md's zero-allocation item is T4's, where the table
  gives it something to measure.
