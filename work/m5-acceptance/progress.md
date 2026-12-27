# Progress

## 2026-12-26 - Planned 8 tasks

Planned `work/m5-acceptance/goal.md` into eight tasks against its seven *Done when* items, in the order
goal.md's *Approach* asks for: the evidence record first (T1), so the gaps are named before anything is built;
then `ui-frame-load` (T2) and its place in the bench suites and the nightly rows (T3); the end-to-end drive by
widget ID (T4, T5); the mod end to end (T6); the accounting and the game's gate (T7); and the held run on the
owner's PC last and blocked (T8).

Why eight and not fewer: six of the seven *Done when* items need a proof of their own that no other item's work
produces, the record has to come first to be of any use, and the held timings must sit in one task that is
blocked from the start (goal.md, *Performance*). T4 and T5 are one piece of behavior - one script driving the
samples by widget ID - split where the tools stop reading and start changing the run, because driving seven
tools and adding the CI step is more than one session.

### What the repository already has, read this session

- `src/Economicon.Cli/PresentationAcceptance.cs`: the `presentation-acceptance` suite from `m4-frame-bench`,
  with the 10 % / 25 % regression rule, the `--nightly` policy (GPU times reported and unjudged, every row
  against the runner's own baseline) and a required inventory that refuses a partial pass. Its
  `TheDrawnInventory` holds the eight M4 scenes and **no UI scene** - that is T3's work.
- `src/Economicon.Cli/PresentationSuite.*.cs`: the UI scenes the M5 children registered (`drawn-table-load`,
  `layout-load`, `widgets-load`, `typing-load`, `theme-switch`, `chart-load`, `bind-load`) and
  `PresentationSuite.FrameLoad.cs`, which is M4's combined `frame-load` and not this goal's `ui-frame-load`.
  `HeaviestSimulation` already turns beside an acceptance scene.
- `benchmarks/runner-baselines.jsonl` holds eight rows, all M4's; `benchmarks/baselines.jsonl` holds none for
  the acceptance scenes planned for the owner's PC (`CommittedBaselinesTests` asserts that).
- `.github/workflows/nightly.yml` already runs `bench presentation-acceptance --nightly` on the three systems
  against the runner baselines, and records them on a `record-presentation-baselines` dispatch.
- `.github/sample-screen-control.ps1` drives the sample screen's five inputs by widget ID over the control API
  in the check job on all three systems; `samples/SampleScene.Run/SampleSceneRun.cs:1259` registers
  `ScreenControl.MethodsFor` over the developer tools' own tree, so the tools are already reachable by widget
  ID - what is missing is a run that drives each of them.
- `work/m3-acceptance/acceptance.md` with `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs` is the
  milestone-record mechanism T1 reuses.
- No file under `src/` names `TestMod`, which T6's architecture test is to keep true.
- Every other M5 child is merged: its goal folder and summary are on `main` at `b0755bcc`, and each child's
  only unfinished task is its own held measurement on the owner's PC.

### Decisions recorded at planning time

- Chose the record-file-read-by-a-test form for the evidence table over a prose summary alone: the repo
  already accepts a milestone that way (`m3-acceptance`) and a prose table cannot go red when a proof it names
  leaves the repository. Recorded fully in T1's first acceptance criterion.
- The nightly runner baselines for the new UI rows need a dispatch only the owner can run; logged as
  assumption A1 in questions.md rather than parked, since it weakens no check and loosens no budget.

## 2026-12-26 - T1: the milestone's acceptance record, read by a test

`work/m5-acceptance/acceptance.md` opens the record with a row for each of the eleven *Done when* items of
`work/m5-game-ui-tools/goal.md`, each naming the test classes, CI jobs and repository files that prove it or
the gap that does not, and the task of this goal that answers it. Under it, *Mods* and *Visibility* account for
all fifteen M5 children one row each: how that child's mod reaches a run with the tests it is accepted on, and
the `econ` command its JSON surface is read through with the tests of that surface. Every verdict reads `open`:
T1 fills the rows in, the task beside each row answers it, and T7 answers whatever is left.

`tests/Economicon.Quality.Tests/M5AcceptanceRecordTests.cs` reads the record (16 tests). It fails when an epic
item has no row or the rows fall out of the epic's order, when a row names a test class, CI job or repository
file that has left the repository, when a row rests a `met` verdict on a gap, when a row points at a task this
goal does not have, when a child is missing from *Mods* or *Visibility* or falls out of the epic's Breakdown
order, when a child's mod reaches a run some other way than as a pack or through the public module API, when a
child is read through a command `econ` does not have or one that asks for no JSON, and when either table names
a test the repository no longer declares or the full check does not run.

The record-agnostic half of `AcceptanceRecordTests` moved to `AcceptanceProofs`, which both records now read
the repository through (test class and test method declarations, the workflows' jobs, the binary's verbs, a
goal's planned tasks, whether the full check runs a test). Both classes take it by `using static`, so no call
site changed. One fix came with the move: the lookup now reads every file of a partial class
(`Name.cs` and `Name.<part>.cs`), not only `Name.cs`. Without it the record could not name a test of
`GameHostTests`, whose 32 files declare it, and `DeclaresTheTest` would have called a test that exists missing.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 211.8s** (build 3.5s, tests (fast) 202.8s,
guard scan 5.5s). `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~AcceptanceRecord"`:
42 passed, 0 failed (26 of M3's, 16 of M5's). The new tests were held to going red: with four breakages planted
at once in the record - the last item's row deleted, `test:InfoCommandTests` renamed to a class that is not
there, item 2 called `met` over its two gaps, and `m5-charts` cut from *Mods* - the class failed exactly four
tests and passed the other twelve, one failure per breakage.

**Looked at, not only tested.** `dotnet run --project src/Economicon.Cli -- info --json` prints
`Economicon.Core`, `Economicon.Sim`, `Economicon.Platform`, `Economicon.UI`, `Economicon.Host`,
`Economicon.Audio` and `econ`, each with its tier and whether it is presentation, and names neither
`Economicon.DevTools` nor any declared public API file. That is the item 10 gap below, read off the binary
rather than off a test.

### Decision: how the evidence table is produced (T1, 2026-12-26)
**Options:**
- *A record file in the goal folder that a test reads* (what `work/m3-acceptance/acceptance.md` and
  `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs` already do for M3). The table is the record; the
  summary quotes it. A proof that leaves the repository turns the test red, so the record cannot quietly go
  stale, and a gap is a first-class cell rather than a missing sentence. Costs a parser for the file's tables.
- *A prose table in summary.md alone.* Nothing to build. Nothing holds it either: a row naming a test class
  that was later renamed reads as evidence forever, and nothing can tell an item nobody accounted for from an
  item that passed. The epic's own item asks for "a table in the summary", which this record feeds.
- *A table generated from the tests themselves* (attributes or a naming convention mapping tests to items).
  No hand-written names to go stale. But the mapping would have to live in the tests of thirteen projects, an
  epic item that nothing proves yet could have no row at all, and the three proofs that are not tests (CI
  jobs, scripts, another repository's run) have nowhere to go.

**Sources:** `work/m3-acceptance/acceptance.md` and `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs`
in this repository, read this session: the mechanism has already carried one milestone's acceptance, including
the two kinds of proof that are not tests.

**Chosen:** the record file read by a test. It is the only one of the three that goes red when a proof leaves
the repository, it holds gaps and non-test proofs, and the repo has accepted a milestone this way before.

**To change it later:** deleting the record and its test class, and writing the table into summary.md by hand.
Nothing else reads the record, so the cost is the table itself, not the goal's work.

### The gaps the record found, and the task that closes each

| Item | The gap | Closed by |
|------|---------|-----------|
| 1 | No test runs an `econ` verb that neither draws nor reads a layout and shows that neither `Economicon.UI` nor `Economicon.DevTools` was loaded. `SdlStaysUnloadedTests` proves only that SDL stays out, and asserts that `econ content validate` does load `Economicon.UI`. | T7 |
| 2 | The presentation suite holds no `ui-frame-load` scene at all; `PresentationSuite.FrameLoad.cs` is M4's combined `frame-load`. | T2, with its place in the suites and the nightly rows in T3 |
| 2 | The frame times, the hitch count and the first baseline are held for a quiet window on the owner's PC. | T8 (blocked from the start) |
| 6 | No one run drives the sample screen and every developer tool by widget ID through the control API. `.github/sample-screen-control.ps1` drives the screen's five inputs; no run reaches the tools. | T4, with the three-system CI step in T5 |
| 7 | No one run drives every tool of the epic's list by widget ID. Each tool has tests of its own in `tests/Economicon.DevTools.Tests`; nothing drives the seven together. | T5 |
| 9 | No one run proves `TestMod.Presentation`'s six pieces working together; each piece has a test of its own. | T6 |
| 10 | `econ info --json` names no developer tools assembly and no declared public API file. | T3 |
| 11 | No run of `tradegame-game` against this milestone's `main` has been read. | T7 |

### Where the other M5 children reached `main`

Each child's own last commit (`docs: finish <child>`, which adds its `summary.md`) and the commit on `main`'s
first-parent history that first carried it. `main` takes a goal's branch through a pull request rather than a
merge commit of its own, so several children arrived on one commit.

| Child | Its last commit | First on `main` at |
|-------|-----------------|--------------------|
| `m5-table-spike` | `81ae28f6` 2026-12-22 | `81ae28f6` |
| `m5-layout-tree` | `e2b8e536` 2026-12-22 | `905a7827` |
| `m5-widgets` | `edbba1ff` 2026-12-23 | `aa30be6c` |
| `m5-data-binding` | `69cbe8a6` 2026-12-23 | `74c5a96f` |
| `m5-keyboard-text-entry` | `7b8f06f3` 2026-12-23 | `c1f9368c` |
| `m5-charts` | `304b5763` 2026-12-23 | `304b5763` |
| `m5-themes-text` | `cbef1941` 2026-12-24 | `383fdd29` |
| `m5-ui-control` | `f880c45e` 2026-12-24 | `f880c45e` |
| `m5-layout-files` | `94538383` 2026-12-24 | `043d1575` |
| `m5-devtools-console` | `42767eea` 2026-12-25 | `e0d4fa0f` |
| `m5-inspector-profiler` | `fde4cf8a` 2026-12-25 | `3df6b8e5` |
| `m5-mod-dev-mode` | `b34bb52a` 2026-12-25 | `3df6b8e5` |
| `m5-sample-screen` | `6eadfa56` 2026-12-25 | `3df6b8e5` |
| `m5-replay-scrubber` | `675ad410` 2026-12-26 | `eb705202` |

### The checks before this goal's work, on this PC

At `68a79145`, the branch tip holding nothing but the plan:

- `pwsh -NoProfile -File scripts/check.ps1 -Whole`: **GREEN in 200.3s** (build 62.1s, tests (fast) 133.5s,
  guard scan 4.7s). The 3 s fast-test limit went unjudged: other programs used 64 % of this PC.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: build 106.4s, tests (all) 841.6s, guard scan 7.0s,
  **955.1s in all**, red over two tests. One was this session's own doing: `PublicApiTests` builds the
  repository again inside the run, and it picked up the two new test files mid-run, before their two analyzer
  errors (CA1826 and MA0006) were fixed. The other is below. T7 takes the clean full-check time after the
  goal's work, as its own acceptance asks.

### Follow-ups (not tasks)

- `ClicksWhileThePlotsPollTests.AClickOnTheProfiler_WithAQueryStillInFlight_WaitsForTheChannelRatherThanBeingTurnedAway`
  failed in the full run above ("the run answered nothing in a thousand frames", with the query still waiting)
  and passes in 2 s on its own, seven of seven, so it is load-sensitive rather than broken. It is a fast-tier
  test of `m5-inspector-profiler`, not of this goal, and nothing this goal builds reaches it. If it reddens
  this goal's pull request on CI it becomes a task then, because the epic's first item asks for CI green.
- The record's *Visibility* table names no total-and-paging test for the `econ bench --json` rows: that report
  prints one object per scene and pages nothing. The epic's Visibility item asks only for the fields, so this
  is not a gap; it is why those rows carry one kind of test where the control API rows carry three.

## 2026-12-26 - T2: the interface frame-load scene, and its frame proven functionally

`econ`'s new `UiFrameLoad` scene composes the sample screen the way the epic's `ui-frame-load` shape gives it:
the sample's own 10,000-row table bound to a running simulation's publications, scrolling by a row a frame and
re-sorted once a second, a line chart taking a point a publication, the strip of tabs and the chart's note on
screen and the developer tools closed. Three slow tests in
`tests/Economicon.Cli.Rendering.Tests/UiFrameLoadTests.cs` run a 200-frame window of it after an 8-frame warm-up
and prove the frame thread allocates exactly 0 bytes over it, that no frame lays out or draws more rows than
the table's box shows plus two, and that one JSON object says what the screen held.

- `src/Economicon.Cli/UiFrameLoad.cs`, `.Setup.cs`, `.Report.cs`: the scene. `Full()` builds it at 2560x1440,
  `Start()` opens the sample's packs beside the binary, plays its world on a simulation thread, opens the
  screen, warms the glyph atlas, rests the pointer on the chart until its note is open, sorts by every column
  once so the sort's key arrays are grown off the measured path, and waits for the first publication of each
  of the three views. `Frame()` then does one frame: drive the table, take the publication, draw, count.
- The widgets are found by kind (`engine:table`, `engine:line-chart`, `engine:tabs`) and the note by whose
  widget it belongs to, so no sample content ID is written into engine code and a pack that renames them still
  works.
- `BytesTheLoadingThreadsAllocated` reports the host's loading threads plus the glyph-upload thread beside the
  frame figure, judged by no rule, as the acceptance asks. Over a 200-frame window it was ~1,461,840 bytes.

### Decision: compose the sample screen rather than write a scene from scratch (T2, 2026-12-26)

**Options:**

- *Compose the sample screen.* `samples/SampleScreen.Presentation` already holds the whole shape the epic
  names in one screen read out of a content pack: the 10,000-row table bound to published rows, the chart
  taking a point a publication, the tabs, both tooltips, the developer tools behind a key. `M4`'s `FrameLoad`
  set the precedent by composing `SampleScene.Presentation` from the CLI rather than rebuilding a scene, and
  the project reference that does it also puts the sample's pack and font beside `econ`, which the scene needs
  anyway.
- *Assemble the pieces of `DrawnTableLoad`, `ChartLoad` and `BindLoad` into a new scene.* Those three scenes
  each build their widget tree in C# over a synthetic row source. Put together they would be a fourth table,
  chart and binding, none of which any game or mod loads, and the shape would then be proven over code written
  for the proof rather than over the screen a pack declares.

**Sources:** the scenes themselves (`src/Economicon.Cli/DrawnTableLoad.cs`, `ChartLoad.cs`, `BindLoad.cs`,
`FrameLoad.cs`) and the sample (`samples/SampleScreen.Presentation/ScreenView.cs`,
`samples/SampleScreen.Run/SampleScreenRun.cs`), read this session; the shape in
`work/m5-game-ui-tools/goal.md`.

**Chosen:** compose the sample. What the scene reuses: the sample's `ScreenView` (its tree, its bindings, its
three publication views and its frame), its content pack, font, look and text size, and its draw-list sizing;
the host, world, publication and frame shape of `BindLoad`; the frame-thread allocation measurement of
`FrameLoad`. What it adds is only the load itself: the per-frame scroll, the once-a-second re-sort, the
pointer resting on the chart, the counts and the report. The scene therefore measures the screen a pack
declares, through the path a game's own interface takes, which is what the epic's item asks the load to stand
for.

### What moved into the presentation assembly, and why

`SampleScreenRun` held the screen's pack-facing numbers and its draw-list sizing as private members of a
program `econ` cannot reach: the screen ID a run opens, the text size, the font and look IDs, and the arithmetic
that sizes one frame's quads, runs and glyphs off the tree. All of it describes the sample's screen rather than
its window, so it moved to `SampleScreen.Presentation`: the four IDs and numbers onto `SampleScreenPacks`, and
the sizing into a new `ScreenView.ADrawList` (`ScreenView.DrawList.cs`). `SampleScreenRun` now calls it and
keeps nothing of its own, so there is one home for the numbers and the sample program and the scene cannot
drift apart. Chose moving them over copying them into the CLI: a second copy would have to be found and changed
whenever a pack adds a widget kind, which is exactly what the sizing is written to avoid.

### Notes for review

- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt : changed (the declared public API)` - the seven
  members above are new public surface of the sample's presentation assembly, which `econ` now references; the
  file lists only those seven lines and nothing was removed or re-sorted.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 243.3s** (build 6.0s, tests (fast) 228.8s, guard scan
  8.5s; the 3 s fast-test limit went unjudged, other programs used 35 % of this PC).
- `dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~UiFrameLoadTests"`: 3 passed,
  0 failed. The three are
  `Frame_WhileTheScreenScrollsSortsAndTakesPublications_AllocatesNothingOnTheFrameThread`,
  `Counts_OverAFunctionalWindowOfTheScene_LayOutNoMoreRowsThanTheTablesBoxShowsPlusTwo` and
  `Report_AfterFramesOfTheScene_SaysWhatTheScreenShowedWithoutAWindow`. All three are `[Category("Slow")]`:
  the scene opens packs, starts a simulation and draws hundreds of frames.
- What was looked at, not only the tests: the scene's own JSON report, on this PC's RTX 3090 over direct3d12,
  after 424 frames -
  `{"backend":"direct3d12","screen":"samplescreen:main","widgets":16,"widthInPixels":2560,"heightInPixels":1440,`
  `"requestedRate":40,"publicationTick":13,"linesTick":13,"chartTick":13,"tableRows":10000,"visibleRows":15,`
  `"sortedColumn":2,"sortedDirection":"Ascending","scrollOffset":23688,"chartSeries":2,"chartPoints":24,`
  `"tabs":2,"tabChosen":0,"noteOpen":true,"chartPointsDrawn":24,"developerToolsOpen":false,"frames":424,`
  `"framesWithNewRows":424,"publicationsShown":9,"rowsLaidOut":15,"widgetsLaidOutAgain":2,`
  `"glyphRunsRebuilt":59,"viewModelChangesApplied":10000,"sortsRun":3,...}`. Every part of the shape is in
  there: 10,000 rows bound to tick 13's publication, 15 visible and 15 laid out, the chart holding a point a
  publication, two tabs, the note open and the tools closed.

## 2026-12-26 - T3: every interface scene in the acceptance inventory and the nightly rows

The sample screen's scene from T2 is now a row of the presentation suite, `presentation:ui-frame-load`, and
the acceptance inventory grew from eight drawn scenes to sixteen: the eight it held, then the interface's own
drawn shapes - the layout frame, the drawn table, the widgets, the typing, the theme switch, the chart and the
binding frame - and the whole interface frame last. Every one of them is measured beside the heaviest world,
held to the epic's 6.9 ms and 13.9 ms and to whatever stricter figure its own scene states, judged against the
baseline the machine stored for it by the 10 % and 25 % shares, and refused outright when a line would leave
it out.

- `src/Economicon.Cli/PresentationSuite.UiFrameLoad.cs`: the row. `UiFrameLoad.Full` over the interface
  scenes' own window (60 warm-up, 1,001 measured frames), the epic's frame as its budget, its counts, its one
  JSON object, its faults and its shape on the row, and its frames' bytes split the way `frame-load`'s are:
  the loading and glyph threads report theirs and no rule judges them, the frame thread is held to zero.
- `src/Economicon.Cli/UiFrameLoad.cs`: `FrameTick` binds the scene's frame to a `FramePass`, so the row is
  timed on the intervals between its frames' completions - or, under `--nightly`, on the CPU frame with those
  intervals reported beside it - and a hitch inside the frame is captured with the host's own stages in it.
  The scene now keeps the host's frame report rather than only the number of the last frame drawn, because
  that report is what the pass reads its evidence off.
- `src/Economicon.Cli/PresentationAcceptance.cs`: the eight new names in `TheDrawnInventory`. Of the two
  scenes that have both a frame row and a tick row - layout and binding - the frame row is the one in the
  inventory: the acceptance is about what a game's frame costs, and the tick rows keep their own commands,
  budgets and baselines under their own suite.
- `tests/Economicon.Cli.Tests/NightlyInterfaceRowTests.cs`: what a nightly pass makes of each of the eight
  rows, without drawing a frame - the policy is read off the row and the judge, over measurements written out
  in the test, because a real pass of sixteen full-size drawn scenes is a nightly and not a fast test.
- `tests/Economicon.Quality.Tests/CiWorkflowTests.cs`: the nightly job measures every interface scene, read
  off `.github/workflows/nightly.yml` beside the acceptance's own required inventory.
- `tests/Economicon.Cli.Rendering.Tests/UiFrameLoadScenarioTests.cs`: one real measured pass of the row over a
  short window, at the scene's own 2560x1440 - the scene refuses a small window, because its screen is the
  sample's own and in a small one the chart it rests its pointer on is covered by its neighbour.

### The nightly window and the job limit the enlarged inventory needs

The window does not move: **512 measured frames a scene**, flat, as `PresentationAcceptance.NightlyFrames` has
it. `benchmarks/runner-baselines.jsonl` already holds 21 entries recorded under `512 measured frames`, and the
window is part of the identity a baseline is stored under, so a shorter one would make every one of those
entries non-comparable and ask the owner for a fresh recording dispatch of the whole inventory. Re-recording a
baseline is his decision and this goal's *Scope* rules out loosening a number to pass.

The limits do move, because the inventory doubled. The evidence is the only llvmpipe measurement that exists:
one nightly pass of the eight scenes at 512 frames took **59 minutes on Linux** and **50 seconds on the Mac**
(work/m4-frame-bench/progress.md, T9, run 51411780019), and on Linux almost all of it is the four heaviest
scenes' GPU-inclusive interval times their frames - `frame-load` alone is 1.575 s x 1,024 frames = 27 minutes.
The eight interface scenes draw the same 2,560 by 1,440 target with far fewer primitives than
`sprites-load`'s 100,000, so a pass of them is expected in tens of minutes rather than hours; what no
measurement yet says is how llvmpipe fills a screen of widgets and glyphs.

So the judging run's step goes from 120 to **180 minutes** and its job from 150 to **210**, about three times
the 59 minutes measured, and the recording dispatch's step from 330 to **345** and its job from 350 to
**355**: five passes of the enlarged inventory is 5 x 59 = 295 minutes of measured Linux work before the
interface scenes are counted at all, and a hosted job may run for six hours and no longer, so 355 is the most
that still leaves the artifacts their upload. **The risk, stated rather than hidden:** if the interface scenes
cost Linux more than about an hour between them, one recording dispatch will not fit inside six hours there and
the owner's dispatch will time out on Linux with Windows and the Mac recorded. The cheapest fix then is to
record the rows that have no baseline alone, which needs `econ bench --record` to measure less than the whole
inventory - an engine change, and his to approve. Listed as a follow-up rather than taken now, because the
cost is unmeasured and the change would weaken the rule that an acceptance run measures the whole inventory.

### Notes for review, and why

- `.github/workflows/nightly.yml : changed (CI)`, and the two lines it reports as removed: both are the
  `timeout-minutes` expressions above, raised because the inventory this job measures doubled. Nothing else in
  the file moved, and no step was removed or allowed to fail.
- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt : changed` is T2's note, carried along unchanged.

### What the zero-byte rule of each row rests on

Seven of the eight interface rows are held to zero bytes by the bench itself. The theme switch is the
exception, and not a new one: the frames that start a switch and put its glyph set in use allocate a little on
the frame thread by design, a pass's bytes are judged as one sum, so that row says its frames may allocate and
the scene counts the two kinds of frame apart and faults on the first byte of a frame that is not a switch
(`ThemeSwitchLoad.Faults`, from work/m5-themes-text). The row carries those faults into the acceptance, so a
leak on its ordinary frames still fails it; the test for that is the scene's own, in its own goal.
`Judgement_OfTheNightlyThemeSwitchRow_LeavesTheZeroByteRuleToTheSceneThatCountsSwitchFramesApart` pins the
arrangement so nobody quietly drops the faults from the row and leaves its frames judged by nothing.

Four scene rows - the binding frame and tick, the typing and the theme switch, and the new interface frame -
answered their faults with `load!.Faults()` and threw before a pass had run. They now answer `[]`, as their
`Produced` already answered "no pass": a row that has measured nothing has found nothing wrong, and that is
what lets the nightly policy be read off a row without drawing sixteen full-size scenes.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 224.9s** (build 10.2s, tests (fast) 207.8s, guard scan
  6.8s; the 3 s fast-test limit went unjudged, other programs used 22 % of this PC).
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~NightlyInterfaceRowTests"`: 40 passed,
  0 failed - five claims over the eight rows (in the required inventory; a median at the nightly share passes
  and the nanosecond past it fails; a second a frame GPU-inclusive and a second's slowest CPU frame pass while
  the row's own budgets are reported unjudged; a byte on the frame thread fails; no runner baseline fails
  saying so and saying nothing else), plus the theme switch's own.
- `dotnet test tests/Economicon.Quality.Tests --filter "...M5AcceptanceRecordTests|...CiWorkflowTests"`:
  41 passed, 0 failed, among them
  `NightlyWorkflow_MeasuresEveryInterfaceSceneTheMilestoneBuilt`.
- `dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~UiFrameLoadScenarioTests"`:
  1 passed - 28 full-size frames measured through the row's own wiring, timed on frame completions, **0 bytes
  on the frame thread**, 4 sorts, every frame binding rows, 15 of 10,000 rows laid out and the note open.
- What was looked at, not only the tests. `dotnet econ.dll bench presentation --only
  presentation:ui-frame-load --json` on this PC (RTX 3090, direct3d12), 1,061 frames in 1.8 s:
  `"medianNanoseconds":148900, "percentile99Nanoseconds":251600, "maximumNanoseconds":814100, "hitches":0,`
  `"allocatedBytes":0, "bytesAllowed":0` with
  `"counts":{"framesRun":1061,"framesWithNewRows":1061,"glyphRunsRebuilt":60,"publicationsShown":6,`
  `"rowsLaidOut":15,"sortsRun":8,"tableRows":10000,"viewModelChangesApplied":10000,"visibleRows":15,`
  `"widgetsLaidOutAgain":2}`. The frame is 0.149 ms against the epic's 6.9 ms, no frame over 0.82 ms against
  13.9 ms, no hitch and not a byte. **The run exits 1, on one failure and only one: this machine has no
  baseline for the row yet** - which is what every new scene's first run says, and what T8 records once the
  owner lifts the pause on heavy performance runs. Its times are not that recording: they are a 1,061-frame
  run on a PC with other work on it, where a baseline is the median of five runs on a quiet one.
- And a pass that would leave an interface scene out: `econ bench presentation-acceptance --only
  presentation-acceptance:ui-frame-load --json` exits 2 and names all fifteen other scenes, the seven new
  interface ones among them, with "A pass that measures fewer of them is not an acceptance run. Nothing was
  measured."

### Follow-ups (not tasks)

- The acceptance record's row 10 (*Visibility*) is *Checked by* T3 and its bench half is now answered - the
  new scene's JSON fields are in `test:UiFrameLoadScenarioTests` and `test:NightlyInterfaceRowTests`, which
  the row now names. Its remaining gap is the other half, `econ info` naming no developer tools assembly and
  no declared public API file, which is no part of T3's acceptance; T7 answers every row still open.
- Row 2's gap "the presentation suite holds no ui-frame-load scene" is closed and removed from the record. The
  row stays open on its other gap: the frame times and the first baseline are held for a quiet window on the
  owner's PC (T8).
- If the Linux recording dispatch runs out of its six hours, recording only the rows a runner has no baseline
  for is the change to ask the owner for (see the window section above).

## 2026-12-26, T4: One driven run of both samples, and the four tools that read a run

`.github/ui-acceptance.ps1` drives one run of each sample through the control API by widget ID and keeps every
request, reply and tree on disk, and `tests/Economicon.Quality.Tests/UiAcceptanceTests.cs` runs it against the
builds of both samples on this machine.

- **The sample screen**, held at a tick: a click on `samplescreen:step`, a press of the table's reading column
  header, the focus moved on, the keyboard given to the table and an arrow key inside it, and text typed into
  `samplescreen:note`. Each answer names the frame it was applied at and the tree read after it comes from a
  later frame; the tick either side says the held run ran none of its own for them.
- **The sample scene with the tools opened by the key their own pack binds** (`--open-the-tools` presses it
  before any client reaches the run, and the tools answer a read only while they are open, so a tree at all is
  that key having landed): the console, the inspector, the plots and the profiler view, each driven by widget
  ID and read back off the tools' own tree.
- The script names each tool it drove and holds the list of them, so one left undriven is a failure with a
  name rather than a silence; the three tools that change the run are T5's.

### Decision: how the one CI test that drives the screens and the tools is built (T4, 2026-12-26)

**Options:**

- *One PowerShell script under `.github/`, run by a slow NUnit test and by CI.* This is how every other driven
  run of a sample in this repository is built - `.github/sample-control.ps1`, `sample-screen-control.ps1`,
  `idle-control.ps1`, `sample-reload.ps1`, each with its own test in `tests/Economicon.Quality.Tests` and its
  own step in `ci.yml`. The run is one documented command a person can paste, the client is the shipped
  `econ call` rather than a test harness, and what it kept downloads from CI as artifacts a human or an agent
  reads. Against it: PowerShell is not checked by the compiler, so the test has to cover the ways the script
  could go green having driven nothing.
- *An NUnit test driving both samples in process*, as `tests/SampleScene.Control.Tests` does with
  `ControlledRun`. Typed and refactorable, and it is where the per-tool cases of this task went. Against it:
  it is not a command the owner or an agent can run, the client is `ControlClient` and not the one that ships,
  and nothing of the run is left on disk for a failure on another machine to be read from - which is most of
  what the acceptance is for, since the item has to hold on three systems the owner does not have in front of
  him.
- *An `econ` verb of its own.* Rejected without measurement: the acceptance drives two game programs, which an
  engine verb has no business starting, and it would be a public surface built for one test.

**Sources:** the four existing control scripts and their tests, read in this session;
`tests/Economicon.Quality.Tests/SampleScreenControlTests.cs` for the shape of the test over a script;
`.github/workflows/ci.yml:237-280` for how such a step is run.

**Chosen:** the script, with the per-tool behaviour that needs a typed assertion kept as in-process cases
beside it (`ConsoleOverTheSampleTests`, `PlottedOverTheSampleTests`). The script is the acceptance - one run,
one log, artifacts on three systems - and the in-process cases are where a tool's own answer is pinned.
`UiAcceptanceTests` covers the two ways the script could lie: a run that never served (both samples replaced
by a stand-in that exits 3) and a run whose replies hold a refusal or a frame of zero.

### What the proof found broken, and fixed

- **A plot added in the tools took the whole run down.** `DevelopmentToolsOverTheScene` gave the tools a
  `UiDrawList` with room for quads and glyphs and none at all for lines, so the first chart a developer added
  threw `ArgumentException` out of `LineChartWidget.ThrowIfTheListHasNoRoom` on the next frame and the process
  left with an unhandled exception. The list now has room for one line a plot the tools' pack declares, each
  of the samples a plot reads of its series (`ToolsScreen.MostPlots`, `StateQueries.SamplesAPlotReads`). This
  breaks the epic's item 7 - the plots doing their own work driven by widget ID - in the one program that
  composes the tools, so it is fixed here rather than listed.
  `PlottedOverTheSampleTests.APlotAddedByWidgetId_DrawsItsSeriesOverTheSceneAndLeavesTheRunDrawing` fails when
  the room is taken away again.
- **The console ran one hard-written line and nothing of the run.** It now also runs the methods of the run's
  own control API that a frame can answer, through the very code a client over the socket reaches
  (`HostControl.TheMethodsAFrameAnswers`). Why only those, and what it would take to run the whole registry,
  is questions.md A4.

### Notes for review, and why

- `.github/ui-acceptance.ps1 : changed (CI)` is this task's own new script: the driven run the milestone's
  end-to-end item is accepted on. Nothing was removed from any workflow; `ci.yml` is T5's.
- The two `nightly.yml` lines and `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt` are T2's and
  T3's notes, carried along unchanged.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 279.0s** (build 36.8s, tests (fast) 236.2s, guard scan
  6.1s; the 3 s fast-test limit went unjudged, other programs used 42 % of this PC).
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~UiAcceptanceTests"`: 3 passed,
  0 failed in 25 s - the driven run of both samples holds and keeps every reply and tree, it names what it
  drove on each tool of the list, and two stand-ins that serve nothing make it exit 1 with both streams kept.
- `dotnet test tests/SampleScene.Control.Tests`: 37 passed, 0 failed, the five new cases among them.
- What was looked at, not only the tests. The script run by hand on this PC (RTX 3090, direct3d12):

      screen  1920x1080 screen samplescreen:main, 16 widgets, 3882 frames on direct3d12
      tools   2560x1440, the tools drew 62 shapes and 906 characters over 8 figures
      the sample screen: a button, a table header, the focus, an arrow key and typed text
      the console: 'recolour', the command the sample's module registered, and 'world:tick', a method of
        this run's own control API
      the inspector: the store 'sample:things' (sample:things: 0 to 1 of 2, next none), the world's listing
        paged forward and back, and 'def/sample:thing-001' with the pack of every field
      the plots: 'engine:publications.rows' drawn as 1 series of 6 points
      the profiler view: 5 systems under 4 modules with their tick times, and 4 passes of the frame with theirs

  and it left 10 files in the folder it was given: a report, every reply, every tree and both streams for each
  of the two runs, 16 requests and 7 trees for the screen and 49 requests and 19 trees for the tools. The
  console's transcript read `> recolour` with the sample's answer and then `> world:tick` with
  `{"tick":6,"framesDrawn":333,...}`, which is the JSON the same method answers a client.

### Follow-ups (not tasks)

- A console over a driven host that runs the whole registry needs the asynchronous console of questions.md A4.
- `sample:things` is the sample scene's only table store and holds two rows, so the inspector's paging is
  driven on the world's own listing (204 entries) rather than on a store's rows. A sample world with a store
  of more than a page would let both be one step.

## 2026-12-26, T5: The three tools that change the run, and the driven run on all three systems in CI

`.github/ui-acceptance.ps1` now reaches every tool of the epic's list. Two tools joined the run it already
drove, and the one whose world is a recording got a run of its own.

- **The time controls**, on the tools' own panel: the run is held (`Tick 6, held at speed 3 (20 ticks a
  second)`), stepped exactly one tick, put on speed 5 and let go again, each read back off
  `economicon.devtools:time-state`. The hold is what makes the step below mean something, and the going-on is
  what the four reading tools are driven over, as a developer's run is.
- **The tunables panel**, behind it: `sample:scene-east-span` named and set to 1 by widget ID. The panel
  answers `sample:scene-east-span will be 1 from the next tick.`, the world still reads 8 while it is held,
  and the one tick the panel's Step button runs leaves it at 1 at that tick. The world's own value is read
  through the engine's `engine:tunables` store over `world:query`, never off the panel's listing, which says
  what the run was last told to set (questions.md A6).
- **The replay scrubber**, over a third run started with `--scrub` into its own run folder, which records 32
  ticks of itself before it serves anything: the recording opened by name, the playback taken to tick 31 and
  back to tick 2 with the state hash read at each, nothing on either of the playback's stop lines, the two
  hashes different, and tick 32 refused with the engine's own sentence (questions.md A5).
- **Tool by tool, the widgets each was driven on.** The summary now lists every tool of the list with the
  widget IDs this run drives it by and fails when one of them was never named in a request, rather than only
  when a tool said nothing. `UiAcceptanceJobTests` pins the CI step and `M5AcceptanceRecordTests`
  row 7, now `met`, names the script and the job.

### Decision: where the time controls and the tunables panel are driven in the run (T5, 2026-12-26)

**Options:** *after the four reading tools*, which is where they were first written, and *before them*.
The first does not work and the run says why: the inspector and the plots poll the run's single state-query
slot on every frame once they are open, so `world:query` for the tunable's value comes back
`A state query is already queued. Read its answer before asking another.` three times over. Measured here,
not reasoned about: the first run of the finished script failed on exactly that.

**Sources:** the run's own refusals, kept in `ui-windows-x64-tools.replies.json` of that failed pass;
`src/DrivenHost/HostControl.TheStateOf`, which answers `world:query` out of the same `DrivenTicks` queue the
tools' own asks go through.

**Chosen:** before them, with the run let go again from `economicon.devtools:resume` at the end of the block,
so each reading tool is still driven over a running world. The plots drew 7 points instead of 6, which is the
one tick the step added.

### Notes for review, and why

- `.github/workflows/ci.yml : changed (CI)` is this task's own step and the upload beside it: the driven run
  on every machine that renders the samples, which is the three systems the item is accepted on, with every
  reply, tree and stream of all three runs uploaded as `ui-acceptance-<system>-<arch>`. Nothing was removed.
- `.github/ui-acceptance.ps1 : changed (CI)` is T4's script, extended here. The two `nightly.yml` lines and
  `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt` are T2's and T3's notes, carried along unchanged.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 228.4s** (build 5.0s, tests (fast) 208.1s, guard scan
  15.3s; the 3 s fast-test limit went unjudged, other programs used 50 % of this PC).
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~UiAcceptanceTests"`: 3 passed,
  0 failed in 58 s - the driven run of all three holds, keeps 7, 26 and 12 trees and 16, 72 and 33 requests,
  names what it drove on each of the seven tools, and leaves the playback at tick 2 of 31 with nothing
  stopped. Red first: the same three cases against T4's script had no `scrubber` files to read and none of
  the three new names in the log.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~UiAcceptanceJobTests|FullyQualifiedName~M5AcceptanceRecordTests"`:
  20 passed, 0 failed in 2 m 11 s.
- **A tool left undriven is a failure with a name.** A copy of the script with one more time-control widget in
  the list and nothing driving it exits 1 with `the time controls was never driven on
  economicon.devtools:speed-1, which is 1 of the 5 widget(s) this run drives it by.`
- What was looked at, not only the tests. The script run by hand on this PC (RTX 3090, direct3d12) printed

      the tunables panel: 'sample:scene-east-span' set to 1 by widget ID, which the world took at tick 7
        and not while it was held at tick 6
      the time controls: the run held at tick 6, stepped to tick 7, put on speed 5 and let go
        (Tick 7, running at speed 5 (80 ticks a second))
      the replay scrubber: the recording of this run's own 32 ticks opened by name, jumped to tick 31
        (a50c4ff6aa38997e) and back to tick 2 (eaac28d045aef3c3) with nothing stopped, and tick 32 refused
        by name

  and left 15 files. The tools run's three state queries read `tick 6 [[8]]`, `tick 6 [[8]]` and
  `tick 7 [[1]]`: the set landed at the tick after it and at no earlier one. The scrubbing run's report says
  the playback stands at tick 2 of 31 of its own run folder, jumping false, stopped and refused null.

### Follow-ups (not tasks)

- The inspector and the plots hold the run's one state-query slot while they are open, so nothing else can
  ask the run for state over the control API once a developer has a page or a chart up. It is why this run
  reads the tunable before opening them. A second slot, or a query that waits its turn rather than being
  refused, would let an agent read state beside a developer's own panels.

## 2026-12-26, T6: The mod's six pieces in one run

One test now holds every piece of `testmods/TestMod.Presentation` at once, in a game composed the way a
game's own program composes one, with both of its screens read and driven by widget ID and nothing of it
needing a window: `ModsPiecesInOneRunTests.TheModsPieces_InOneRun_WorkTogetherAndAreDrivenByWidgetId`, over
the fixture `ModsPiecesInOneRun`.

- **The run.** A host over the mod's own world (`FloorModule` and `StockroomModule`), held at tick 0 before
  anything subscribes, the mod's view model subscribed to the publication its simulation side registers, its
  screen opened out of its own pack and styled by its own theme, then three ticks stepped so the floor has
  published. The engine's development tools open over that same run with the mod's panel in them. One set of
  control methods serves both trees, answering whichever screen is on top, as a developer's run does.
- **What the one run proves that the per-piece tests do not.** Each piece had a test of its own over a rig of
  its own: the view model over a bare world (`WarmthTableTests`), the widget kind over a bare tree
  (`WarmthBarTests`), the kind named by ID from the pack with no view model registered at all
  (`ModWidgetLayoutTests`), the panel over a host of counted ticks (`ModInTheToolsTests`), a style class over
  a theme a test wrote on the spot (`WarmthBarTests`), and the drawn scene with no game near it
  (`TestModPresentationBenchTests`). None of them loaded the mod's two packs in one load order beside the
  tools' own, none bound the pack's own screen to the registered view model, and none reached two screens
  through one control surface. Building it found exactly that: the mod's screen pack named no view model and
  its pack carried no theme at all, so two of the six pieces had nothing in the repository to work *together*
  with.
- **What the pack gained.** `testpack-mod-screens` now names the view model the mod registers
  (`testmod:floor-view`), binds a label to the tick that view model was filled from and a table to its rows,
  one row a floor cell, and carries `defs/theme.json`: a theme of the mod's own, one style for the mod's own
  widget kind and one class (`stove`) over it, which the bar on the screen names.
- **The piece that is in the test but not in the same game.** The drawn scene is measured by `econ bench`,
  which owns a window, a GPU device and a world of its own, and SDL allows one application a process, so it
  is run after the game above has closed rather than beside it. It is the same test and the same process; it
  is not the same host. Nothing else of the six is outside the one game.

### Decision: how the one run proves the mod's drawn scene without claiming a speed (T6, 2026-12-26)

**Options:** *judge the row against a baseline*, which is what `econ bench` does for a scene it has history
for. A baseline is the median of five recorded runs and each run is a new process
(`BaselineRecording.RunsOfABaseline`), so a test would have to spend six passes of 10,752 frames at 2560x1440
to make one, and CI draws in software, where a pass is far slower than the second it takes here. *Read the
report without one*, which is what this test does: the row carries the mod's own scene name, the budget the
mod declares, the identity its baseline would be stored under, zero allocated bytes and what its frames drew,
and the one line the report holds against it is that this machine has recorded no baseline — the line every
engine scene gets on a fresh machine, and the thing T8 records on the owner's own quiet PC.

**Sources:** `src/Economicon.Cli/ScenarioJudgement.Baselines.cs` (`WhyThereIsNoBaseline`: a missing baseline
is a failure whatever the times), `src/Economicon.Cli/BaselineRecording.cs` (five runs make a baseline),
`src/Economicon.Cli/BenchCommand.cs` (`OnlyTheBaselineIsMissing` is what `--record` stores on). Measured
here: one pass of the mod's scene on this PC takes about a second with the clock standing still; the record
path wrote nothing after one pass, as the five-run rule says it would not.

**Chosen:** read the report without a baseline, and assert that the only line against the row is the missing
one. It costs one pass instead of six, it claims nothing about the speed of a test machine (the pass reads a
clock that stands still, as the engine's own drawn scenes are measured here), and the owner's own numbers
stay the only ones anything is judged on.

### Notes for review, and why

- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt : changed (the declared public API)` adds
  `FloorScreens.Readings`: the one run reads the mod's view model to know which published tick its screen is
  showing, and a game's own program holds that view model the same way. Nothing was removed.
- The four `.github/` lines and `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt` are T2's, T3's,
  T4's and T5's notes, carried along unchanged.
- `ModWidgetLayoutTests` was changed, not weakened: its four screen-opening cases now pass the bindings of
  the mod's own view model and its load attaches the theme library's stage, because the pack they read now
  declares a screen over that view model and a theme beside it. Every assertion they made still stands.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 343.5s** (build 41.7s, tests (fast) 296.0s, guard
  scan 5.8s; the 3 s fast-test limit went unjudged, other programs used 46 % of this PC).
- `dotnet test tests/TestMod.Presentation.Tests`: 68 passed, 0 failed in 5 s, the new end-to-end case among
  them. Red first, four ways: the fixture's screen would not open at all while the pack named no view model;
  the floor published nothing until the run was held before the subscribe; the bench row was unknown until
  the suite was handed a host; and with `"styleClass": "stove"` taken off the bar the run fills it in
  `#3a4e6c`, the style under the class, and never in the class's own `#e04b2b` — which is the two style-class
  assertions failing and nothing else.
- `dotnet test tests/Economicon.Quality.Tests --filter "EngineSourcesNameNoModTests|M5AcceptanceRecordTests|TestPackNamesTests"`:
  29 passed, 0 failed.
- `dotnet test tests/Economicon.Cli.Tests --filter "ContentValidateLayoutPackTests|ServedScreenTests|TestModPresentationBenchTests"`:
  24 passed, 0 failed - the mod's packs still stop `econ content validate` at the def type the mod's own
  assembly declares, which is what a verb that runs no game can read of them.
- What was looked at, not only the tests. The run's own control answers, printed by the test:

      {"id":"testmod.floor:taken-at","kind":"engine:text","text":"3", ...}
      {"id":"testmod.floor:cells","kind":"engine:table", ...,"state":{"rowCount":40}}
      {"id":"testmod.floor:bar","kind":"testmod:warmth-bar", ...,"state":{"warmth":0,"warmest":20}}

  the label showing the tick the mod's view model was filled from, a row for every cell of the store the
  mod's module publishes, and the bar of the mod's own kind full at the warmth its own def type carries. The
  frame's draw list came out in `#2c2c2c`, `#202020`, `#3a3a3a` and `#e04b2b`: the track the mod's own style
  gave its kind and the fill its style class gives it, and no `#3a4e6c`. The bench row reported
  `testmod:floor-frame on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors measured
  under direct3d12, 2560x1440, 2 frames in flight, host clock over the whole tick`, 10,240 measured frames,
  each drawing all 40 cells of the mod's floor, and 0 allocated bytes.
- Row 9 of `acceptance.md` is now `met`: its gap is closed and the new test is named in the row and in the
  *Mods* table's `m5-acceptance` line.

### Follow-ups (not tasks)

- The one run is of the slow tier, because `econ bench` draws 10,752 frames in it. The five pieces in the
  game itself need no device of their own and would hold in the fast tier; splitting the run would cost the
  "one run" the item is written as.
- `AClockThatStandsStill` was lifted out of `GameOnTheModsFloor`, where it was a private nested class, so
  both fixtures of this project share one. `Economicon.Cli.Tests` has its own `StandingClock`, which no test
  project outside the CLI's own can reach.

## 2026-12-26, T7: Every row of the record answered, and the game's gate accounted for

The acceptance record now carries a verdict on all eleven items the M5 epic is accepted on: **ten met, one
open** - the 144 fps run of the full-size table, held from the start for a quiet window on the owner's PC
(T8). The two gaps T1 left for this task are closed in code, not in prose, and the record's own test holds
both halves of the first acceptance item: every row has a verdict, and no row called met names a gap.

- `tests/Economicon.Quality.Tests/HeadlessRunLoadsNoPresentationTests.cs`: the gap of item 1. `econ run` over
  a two-tick world, out of a load context of its own (`EconOfItsOwn`), loads `Economicon.Core` and
  `Economicon.Sim` and loads neither `Economicon.UI` nor `Economicon.DevTools`. `PresentationArchitectureTests`
  reads project references, which says what a verb *can* reach; this reads what one did, which is the only
  thing that shows the loader pulled neither in on the way. The reading was checked by naming
  `Economicon.Platform` - which econ does load - in place of the UI: the test goes red, so it is not vacuous.
- `src/Economicon.Cli/EngineDescription.cs`, `EngineAssembly.cs`, `Economicon.Cli.csproj`: the gap of item 10.
  `econ info --json` now names `Economicon.DevTools` beside `Economicon.UI` as a presentation assembly with no
  tier, anchored on `ScrubbedPlayback` (a value with no code of its own, so naming the tools opens no window),
  and every library's line carries `"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]`. econ's
  own line carries none: nothing compiles against a program. See A7 for why the field holds names.
- `tests/Economicon.Quality.Tests/DeclaredApiFilesEconNamesTests.cs`: what keeps those names true - each one
  is a file beside `src/<assembly>`, and the program's project has no such file to declare.
- `work/m5-acceptance/acceptance.md`: the verdicts, the proofs that replaced the two gaps, and a result
  section that states the three things a reader should know about the evidence rather than leaving them to be
  found (the Mac leg is the nightly or dispatched one; row 1's CI half is this goal's own pull request; row 11
  was read from the game's run of this morning).
- `work/m5-acceptance/summary.md`: the owner layer and the Details table the epic's list is answered in, item
  by item, with the held item's command and budget written out.

### The game's own gate, read from the run itself

| What | Read from the run |
|------|-------------------|
| Repository | `tgg12321/tradegame-game` |
| Run | `51951166843`, started 2026-12-26T12:59:43Z by the daily `schedule` |
| Command | `pwsh -NoProfile -File scripts/check.ps1 -Full` |
| Result | success - `GREEN in 39.8s` (build 27.7s, tests (all) 11.8s, guard scan 0.2s) |
| Engine it tested | `ce2d5504e42ec7740a29939e5f2969eefc1182a1`, checked out as `main` |
| The game it tested | `ea0ed96478c8bc4966e527e95ff1d03827cc3dd7`, `main`, checked out clean and not written to |

The engine reference is read from the run and not from the game's pinned version: its first step is
`if [ "schedule" = "schedule" ]; then ref=main; ... else ref="$(tr -d '[:space:]' < tradegame-game/engine-version.txt)"`,
so a scheduled run asks for `main` and the run's own log then prints
`engine: ce2d5504... (asked for main)`. No step of the job writes a file of the game's repository: it checks
out `main`, installs the SDK and runs the gate.

`ce2d5504` was `main`'s tip about four hours before `m5-replay-scrubber` reached it at `eb705202`, so this run
holds thirteen of the milestone's fourteen other children. `gh workflow run` is outside what an agent may do,
so a run against a `main` holding every child could not be started from here; the schedule reads it again at
13:00 UTC daily. What the engine's declared public API did in those four hours:
`git diff --stat ce2d5504 eb705202 -- '*PublicAPI*'` is 88 insertions and 4 deletions over four files, and the
four removed lines are two declarations replaced by wider ones - `ConsoleEntry`'s constructor and
deconstructor, and `DeveloperConsole`'s constructor, each gaining one optional member. A game compiles against
that unless it deconstructs `ConsoleEntry` positionally into three. Recorded as A8, headed for owner review.

### The three machines the last item rests on

The `check` workflow's three legs, by the names GitHub gives them (run 52014847220 on `main`, and
`.github/ci-machines.ps1` for the Mac's line):

- `check (windows-latest, windows-x64, Engine, true, .github/gate-rest.slnf)`
- `check (ubuntu-latest, linux-x64, Engine, true, .github/gate-rest.slnf)`
- `check (macos-latest, macos-arm64, All, true, .github/macos-gate.slnf)`

The first two run on every pull request, beside `check (ubuntu-24.04-arm, linux-arm64, ...)`; the Mac joins on
the nightly schedule (07:40 UTC) and on a `workflow_dispatch`, which is how a branch is given a Mac check
before it merges (owner, 2026-12-23). The driven run of every screen and tool, and the five capture and five
comparison steps, run on exactly the three legs whose `captures` is true, which are those three systems.

### What the full gate found broken, and the fix

The first clean full run of this branch was **red over one test**, and it is this goal's own:
`UiFrameLoadScenarioTests.UiFrameLoadRow_OverAShortWindow_MeasuresDrawnFramesThatAllocateNothingOnTheFrameThread`
failed with the scene's own fault, "No frame of the pass bound rows the simulation had published". The run's
`.trx` says exactly why: over the 28 frames it ran, `publicationsShown=0`
and `bindingChanges=0`, beside `framesWithNewRows=28` and `rowsRebuilt=84` - the screen was bound and
drawing, and no publication arrived while the window was open.

The scene's simulation runs at 40 ticks a second (`UiFrameLoad.SceneRate`, the fastest a session has), one
tick per 25 ms, and the test's window was 4 + 24 frames - about 25 ms of this machine's frames, so whether a
tick fell inside it was a coin toss. The scene's rule is right for the row it measures (1,001 frames is
seconds, which is tens of ticks); the test's window was the wrong size for it. It is now 4 + 192 frames, a
multiple of the sorting interval so the sort count still holds, which is the same order as the window
`UiFrameLoadTests` already uses for the same reason (200 measured frames, "long enough that a sorting frame
falls inside the window"). Three runs after the change: 13, 13 and 14 publications, where the failing run had
0 and a passing one had 2. The test still takes a second on this machine.

No budget, rule or assertion was loosened: the window grew, and the scene's fault rule and every count the
test holds are unchanged.

### Notes for review, and why

- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:39` and `tests/Economicon.Quality.Tests/EconProcessTests.cs:56`
  `: skips or retries a test` - neither skips nor retries anything: both lines are the expected `econ info
  --json` output, which now carries `"publicApi"` and the tools' assembly, and the scan reads the literal.
- `tests : test removed or renamed: InfoJson_ParsedBack_NamesEconomiconUiAsAPresentationAssemblyWithNoSimTier`
  - renamed to `InfoJson_ParsedBack_NamesThatAssemblyAsAPresentationOneWithNoSimTier` and given three cases,
  because the same reading now has to hold for the development tools as well as the interface and the host.
- `.github/workflows/ci.yml : changed (CI)`, with its three removed lines - the `native-aot` job's three
  `grep -F` lines for the tier lines of the native binary's `econ info --json`, rewritten because those lines
  now carry the declared API files, with a fourth added for `Economicon.DevTools`. Nothing else in the job
  moved; the byte-for-byte `cmp` of the JIT and native outputs is untouched and is what holds the new field
  to being identical in both builds.
- The nightly and ui-acceptance notes are T3's and T4's, carried along unchanged.

### Follow-ups (not tasks)

- `econ info --json` names the files a library declares its public API in, not their contents (A7). A shipped
  build still cannot show the surface itself; embedding each declaration as a resource would, at 139 KB on
  `Economicon.UI` alone, which is why it was not done here.
- The three-system reading of rows 4, 6 and 7 is complete on the nightly run or a dispatch, because no pull
  request and no push to `main` runs the Mac (owner, 2026-12-23). Worth a dispatch of the `check` workflow on
  this branch before merging if the owner wants the Mac leg read before the merge rather than after.
- Row 11 rests on the game's run of this morning, four hours short of the last child (A8). The next scheduled
  run of that repository reads it over the whole milestone.
- `SweepCommandTests.SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing`
  allocated 8,984 bytes inside `PublicApiGateTests`' nested gate in one full run of three, and nothing in the
  other two or on its own (98 ms). One warm-up world may not be enough warm-up when the machine is running
  two gates at once and tiered compilation promotes a method mid-count. It is an allocation reading of
  `m2-sweeps`, not of this goal, and nothing this goal builds reaches the sweep path; if it reddens this
  goal's pull request on CI it becomes a task then, as T1's own load-sensitive follow-up does.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 1,557.5s** (build 88.4s, tests (all) 1,460.0s,
  guard scan 9.2s), on this PC while it was busy with other work.
- **The full check before and after this goal.** Before, at `68a79145` (the branch tip holding nothing but the
  plan): **955.1s**, red over two tests (T1's entry: one of them this session's own doing, the other the
  load-sensitive `ClicksWhileThePlotsPoll` follow-up). After, at this task's tip: **1,557.5s**, green. The
  goal added sixteen acceptance scenes' worth of judging to the nightly rows, one driven run of every screen
  and tool, the mod's one run and this task's two readings, so the gate costs about ten minutes more and is
  green where it was red.
- Three full runs were needed to get there, and the two red ones are worth reading as they stand: the first
  (1,008.8s) found the `ui-frame-load` window above, which is fixed; the second (1,680.8s) was red over
  `PublicApiGateTests.Check_AfterEveryPublicApiChangeIsReverted_IsGreen`, whose nested gate failed on
  `SweepCommandTests.SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing`
  (8,984 bytes where it allows none). That test passes on its own in 98 ms, is green in the run above, and is
  a gate running inside a gate on a machine already running both: nothing this goal built reaches the sweep
  path. Listed as a follow-up of the same kind as T1's, not a task.
- `pwsh -NoProfile -File scripts/check.ps1` (fast): GREEN in 192.4s at the commit that changed `econ info`.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~M5AcceptanceRecordTests"`: 17 of 17,
  over the answered record.
- The new readings, each run on its own: `HeadlessRunLoadsNoPresentationTests` (1 of 1, and red when
  `Economicon.Platform` is named in place of the UI, which is the proof it reads anything),
  `DeclaredApiFilesEconNamesTests` (2 of 2), `InfoCommandTests` (12 of 12),
  `UiFrameLoadScenarioTests` (1 of 1, three times, 13 to 14 publications a pass).

### What was looked at, not only tested

- `dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll info --json`: the assemblies list now reads
  `Economicon.Core`, `Economicon.Sim`, `Economicon.Platform`, `Economicon.UI`, `Economicon.DevTools`,
  `Economicon.Host`, `Economicon.Audio`, `econ` - the tools beside the interface, every library with
  `"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]`, and the program with none.
- `dotnet ... econ.dll run <two-tick scenario> --runs tmp/t7/runs --threads 1 --json`: `"pass":true`,
  `"ticksRun":2`, no error - the verb the first row's reading now holds, run by hand before it was a test.
- `gh run view --job=160623200763 -R tgg12321/tradegame-game --log`: the game's gate read from the run
  itself, which is where every line of the table above comes from.

## Adversary round 1 (2026-12-27)

**Verdict: FIX FIRST**, at `1b6f7bfa`, with the fast check green in the adversary's own worktree (372.8s) and
the full check green here (**1,387.0s**: build 88.9s, tests (all) 1,290.8s, guard scan 7.3s) at the same tip.

**Findings**

1. *Owner text, fixed in this session.* `summary.md`'s *Before you merge* named only the held speed run and
   left out the second thing only the owner can close: the eight new nightly interface rows have no runner
   baseline, so the scheduled nightly goes red the night after the merge until he dispatches the
   record-taking job once and commits `benchmarks/runner-baselines.jsonl`. questions.md A1 chose that landing
   *on the condition* that the summary say so, and T3's fifth acceptance item asks for it; both were unmet
   with T3 marked passing. The bullet is now there, with the warning progress.md (T3) already carried: the
   Linux leg of that one dispatch may time out with only Windows and the Mac recorded. The owner line about
   the three systems now says the Mac leg is read the night after the merge, which is what
   `.github/ci-machines.ps1` does (owner, 2026-12-22/23) and what acceptance.md already said.
2. *Untested behavior, now T9.* "The view scrolling continuously" is the one element of the shape goal.md
   gives `ui-frame-load` that neither a test nor `Faults()` guards. The adversary replaced
   `table.ScrollOffset = (int)(_frame % rows) * table.RowHeight;` with `_ = rows;` in its own worktree: all
   four `UiFrameLoad` tests stayed green, `Faults()` stayed empty, and the scene reported `"scrollOffset":0`
   where an unmutated pass reports 10,920 to 59,360 - while rows rebuilt per pass fell from 616/702 to
   600/315, a materially lighter frame. A scene that silently stopped scrolling would still read as the
   epic's shape in the record, the summary and the owner's held 144 fps run. Done when item 1 of this goal
   rests on that shape, so it is a task, not a follow-up.

**Probes that held** (the adversary's, one line each): six simultaneous mutations of `acceptance.md` (a
vanished test class, an `open` row flipped to met over its gap, a deleted row, a dropped file reference, a
child cut from *Mods*, a renamed mod proof method) failed exactly six distinct tests of
`M5AcceptanceRecordTests` with no cross-talk; narrowing the driven-run step to one machine and narrowing the
nightly bench line each reddened the workflow tests that exist to catch it; `.github/ui-acceptance.ps1` names
all seven tools with their widget IDs, collects failures and exits 1 naming each, including a tool that drove
nothing; `ui-frame-load` at ten times the tested window (60 warm-up + 10,240 measured frames, Debug, busy
machine) held 0 bytes on the frame thread, 0 hitches, p99 2.49 ms; `rowsLaidOut`, `glyphRunsRebuilt` and
`viewModelChangesApplied` are per-frame maxima, so the "visible rows + 2" rule is per frame and not an
average; `EngineSourcesNameNoModTests` cannot pass by searching nothing; `ModsPiecesInOneRunTests` really
drives all six mod pieces in one process; the cited `tradegame-game` run is green and schedule-triggered.
All nine "Notes for review" lines were read and each has an honest reason here; none hides a failure or
loosens a budget.

### Follow-ups the round added (not tasks)

- `RowsBeyondTheBox` (the "+2") is only ever compared against itself: both tests take the allowance from the
  constant, so raising it would loosen the count rule with nothing going red. The scroll is row-aligned, so
  the edge rows are never reached in practice (`rowsLaidOut == visibleRows == 15` on every observed run).
- `econ info --json` gives every library the same `publicApi` pair, and `DeclaredApiFilesEconNamesTests`
  assumes the project folder is the assembly name - friction the day an engine library declares its API
  elsewhere.
- Recording baselines for only the rows a runner lacks (the fix if the one dispatch times out) needs
  `--record` to narrow a pass, which `PresentationAcceptance.ScenesItWouldMiss` deliberately refuses; that
  refusal is where such a change would have to start.
- T1's gap table credits item 10's `econ info` gap to T3; it was closed in T7. Bookkeeping only.

## 2026-12-27, T9: The scene fails when its view stops scrolling

Round 1's second finding, in full: of the seven elements of the shape goal.md gives `ui-frame-load`, "the view
scrolling continuously" was the only one neither `Faults()` nor a test held. The adversary replaced
`src/Economicon.Cli/UiFrameLoad.cs:270`'s `table.ScrollOffset = (int)(_frame % rows) * table.RowHeight;` with
`_ = rows;`: all four `UiFrameLoad` tests stayed green, `Faults()` stayed empty and the scene reported
`"scrollOffset":0`, while the rows it rebuilt per pass fell from 616/702 to 600/315 - a materially lighter
frame, read as the epic's shape by the record, the summary and the owner's held run.

**The fix.** `CountWhatTheFrameDid` now compares the table's scroll offset with where the frame before it left
the view and counts the frames that moved it (`_framesThatScrolled`, zeroed with the rest of the pass's counts
by `Restart`). The count is reported three ways - `Counts()["framesThatScrolled"]`, the row's one JSON object
(`"framesThatScrolled"`) and a fault - and the fault is the strict form of the scene's own shape: a pass of
more than one frame whose view moved on fewer than every frame past its first fails, naming both numbers. The
drive sets a distinct offset every frame (a row's height, wrapping after 9,986 frames, which is past the
measured window), and the layout's clamp at the top of the cycle shortens that step by less than a row, so a
frame that did not move the view is a fault and not a legitimate pass. Observed: 195 of 196, 415 of 416 and 623
of 624 frames on three different windows of the scene.

**Why the strict form over "never scrolled at all".** The looser rule the task names would pass a scene that
scrolled for a while and then stopped, which is the same silence the finding is about, and the evidence above
says the strict rule has no legitimate exception on this scene. Chose the strict rule over the zero rule: it
costs nothing and catches a stop as well as a standstill.

**The other six elements were already held**, which is why only this one became a task: the ten thousand rows
bound to a publication (`Faults()`: "No frame of the pass bound rows the simulation had published", and
`counts["tableRows"]`), the once-a-second re-sort (`Faults()`: "No frame of the pass sorted the table again",
and both tests' `sortsRun`), the chart taking a point a publication (`Faults()`: "The chart held no point",
and `chartPoints`), the tabs on screen (`Report_...SaysWhatTheScreenShowedWithoutAWindow` asserts two), the
chart's note open (`Faults()`: "The note about the chart was not open", and the same test) and no developer
tool anywhere (`developerToolsOpen` in two tests, and nothing composes a tool in this scene at all).

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1` (fast): **GREEN in 427.8s** (build 82.9s, fast tests 329.5s, guard
  scan 15.2s), 16 of 40 test projects. No new "Notes for review" line: the change touches no setting, workflow,
  golden or declared API file.
- `dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~UiFrameLoad"`: 5 of 5.
- The mutation, run here as round 1 ran it: with `_ = rows;` in place of the scroll, **three** tests go red -
  the new `Counts_OverAFunctionalWindowOfTheScene_SayEveryFramePastTheFirstScrolledTheView` (0 of 415 frames),
  `UiFrameLoadRow_OverAShortWindow_MeasuresDrawnFramesThatAllocateNothingOnTheFrameThread` (0 of 195, and the
  JSON's `framesThatScrolled` and `scrollOffset` both 0) and
  `Frame_WhileTheScreenScrollsSortsAndTakesPublications_AllocatesNothingOnTheFrameThread` over `Faults()`,
  each naming "The view scrolled on 0 of the pass's N frames past its first." Restoring the line makes all
  five green again.
- The frame thread still allocates nothing: the two allocation tests above are the ones that assert it, and
  the counting is two field writes on the frame.

### What was looked at, not only tested

- The row's own JSON, as `econ bench` prints it (`LastTickJson`), read from a measured pass of the scenario:
  `"frames":196,"framesWithNewRows":196,"publicationsShown":8,"framesThatScrolled":195,"rowsLaidOut":15` with
  `"scrollOffset":10920` - the proof a run is read from now carries the scrolling too.
- `econ bench presentation --only presentation:ui-frame-load --json` was **not** run: a timed pass of this row
  on the owner's PC is held by the 2026-12-22 pause (goal.md, *Performance*), and the Debug build refuses to
  measure at all. The functional reading above is the same object that row prints.

### Follow-ups noticed (not tasks)

- `_scrollOffsetShown` is the only pass count `Restart` deliberately keeps rather than zeroes, because the
  view really is where the setup frames left it; the first frame past a restart is skipped instead. A seventh
  reset there would be wrong, which is worth knowing before anyone tidies that method.

## Adversary round 2 (2026-12-27)

**Verdict: SHIP**, at `40fd2e00` (the code under review is `5c84bd7a`; `40fd2e00` only rewrites status.md),
with the fast check green in the adversary's own worktree (840.6s: build 444.9s, fast tests 360.4s, guard scan
35.1s - its 3s fast-test limit was not judged because other programs held 85 % of the PC) and
`dotnet test tests/Economicon.Cli.Rendering.Tests -c Release --filter TestCategory=Slow` 44 of 44 in 1m26s.
Round 2 confirmed round 1's two findings only, as the skill requires; it swept nothing new.

**Round 1 finding 2 (the scene's scrolling) - fixed and guarded.** Round 1's exact mutation (`_ = rows;` in
place of `table.ScrollOffset = (int)(_frame % rows) * table.RowHeight;`) now reddens the three tests
progress.md's T9 entry names, with the numbers it predicted; restoring the line greens all five. The fix is
not self-confirming: the adversary added two mutations of its own and both are caught - scrolling on alternate
frames only (97 of 195, 207 of 415, 311 of 623) and scrolling that stops after 100 frames (100 of 195, 415 and
623). It also confirmed `Restart` plus the deliberately kept `_scrollOffsetShown` leave no counting hole (the
`_frame > 1` guard skips exactly the frame the fault's `_frame - 1` denominator excludes), and that the count
is read after `NextFrame`, so it is the table's post-layout offset past its own `Math.Clamp` and not an echo
of the drive - a view clamped flat would fail too. The frame thread still allocates nothing and the other six
shape elements are unchanged.

**Round 1 finding 1 (the owner text) - recorded, the file deliberately absent.** summary.md does not exist at
this tip (`8574788d` withdrew it until the fix landed, as round 1 expected); the fixed text with all three
*Before you merge* bullets is at `8574788d^`, and A1's condition with T3's fifth item are recorded. The
rewritten summary below carries those three bullets.

**status.md** holds the owner layer: three lines, a 38-character present-tense *Now*, no identifiers, paths,
ids or jargon.

**The diff since round 1** (`1b6f7bfa..HEAD`, nine files) weakens no check: no test removed, skipped or
loosened, no budget raised, no suppression, and no golden, workflow, declared-API or quality setting touched.
The new test carries `[Category("Slow")]` like all four of its siblings, so the full check runs it on CI.
plan.json only adds T9. The nine "Notes for review" lines are the same nine round 1 read and accepted; the T9
commit added none.

### What round 2 raised, and what became of it

- *Fixed in this session (owner text, no further review).* status.md's *Now* had dropped the owner's one
  remaining action; the final line says the speed run is still open.
- *Follow-up (not a task).* Deleting only the new fault block while keeping the counter leaves all five tests
  green: the fault's wording is pinned by nothing, though the behavior itself stays caught by the two count
  assertions. Coverage of the message, not of the scene.
- *Follow-up (not a task).* The guard pins the scene's drive and the table's post-layout offset, so a
  regression inside `TableWidget` that moved the offset but stopped re-laying rows would still read as a
  scrolling pass: `rowsLaidOut` is a per-frame maximum, not a per-frame floor.
- *Already held, not a finding.* The row could not be timed on this PC (the 2026-12-22 pause, and a Debug
  build refuses to measure), so the frame-time cost of the fix's two field writes per frame rests on the
  allocation tests and inspection. That timing is T8, blocked with the owner.
- Round 1's four follow-ups are untouched and stay follow-ups.

## 2026-12-27 - Finish: the full check, and the goal handed over

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `40fd2e00`: **GREEN in 1,503.9s** (build 141.7s, tests
(all) 1,346.5s, guard scan 15.6s). Run locally because this goal changed a presentation bench scene (workflow
doc, *Review once per goal*), and CI draws in software.

The first attempt was **RED in 3,306.9s**, on contention alone: it was started beside the adversary's own full
build of its worktree, and its build step took 615s against 141.7s on the re-run. Fifteen failures were
`dotnet build` timeouts at the 6-minute limit (`BaseBuildCacheTests`, `PassBaselineTests`,
`ReleaseBuildOfEconTests`) plus `Check_AfterEveryPublicApiChangeIsReverted_IsGreen` at its 15-minute limit,
and two were frame-timing captures that said so themselves - one capture exited 1 after 26,821 frames still
waiting for tick 120, the other reported "the chart lost points to frames that began late" (232 line segments
against 240). Nothing in the T9 diff reaches any of those paths, and the re-run on a quieter machine is green.
Worth knowing: a full check started beside another full build on this PC is not a reading of the branch.

The thirteen "Notes for review" lines are the same set T2 to T7 recorded, each with its reason above; the T9
commit added none. summary.md carries them, the two adversary rounds, the eight assumptions and the seven
decision records, and the three items still open (the held timing run, the nightly runner baselines and the
Mac leg).

## 2026-12-27 - T8: the UI inventory measured on the owner's PC, and its first baselines

`econ bench presentation-acceptance --json` (Release `econ.exe`) **exits 0** with every row passing and every row
holding a baseline. AMD Ryzen 9 9950X3D, Windows 11, Direct3D 12 at 2560x1440, on processors 16-31, in a quiet
window at about 03:05 with the other agents paused. The baselines were recorded over five runs each in quiet
windows earlier the same night (`benchmarks/README.md`). `ui-frame-load` reads a 99th percentile of 0.238 ms
against 6.9 ms, a longest frame of 0.748 ms against 13.9 ms and no hitch, over 10,240 measured frames. No row
missed its budget and no budget was changed.

Times are in milliseconds. The bytes are the whole pass on the tick's thread and in the process; a scene whose
work allocates by design (loading textures or fonts, switching themes) is judged by its own rule.

| scene | median | 99th | longest | hitches | bytes, tick thread | bytes, process |
|---|---|---|---|---|---|---|
| `heaviest-world` | 0.035 | 0.088 | 0.836 | 0 | 0 | 0 |
| `sprites-load` | 2.012 | 2.840 | 3.142 | 0 | 0 | 0 |
| `art-load` | 2.049 | 2.822 | 3.290 | 0 | 0 | 0 |
| `mesh-load` | 0.986 | 1.248 | 1.287 | 0 | 0 | 0 |
| `mesh-upload` | 0.952 | 1.213 | 1.256 | 0 | 0 | 0 |
| `text-load` | 1.014 | 1.713 | 2.683 | 0 | 0 | 0 |
| `text-load-refill` | 0.754 | 1.377 | 2.857 | 0 | 0 | 1472812232 |
| `frame-load` | 3.532 | 4.372 | 6.352 | 0 | 0 | 431732496 |
| `layout-load-frame` | 0.050 | 0.192 | 0.738 | 0 | 0 | 0 |
| `drawn-table-load` | 0.137 | 0.372 | 0.946 | 0 | 0 | 0 |
| `widgets-load` | 0.825 | 1.358 | 2.225 | 0 | 0 | 0 |
| `typing-load` | 0.799 | 1.322 | 2.616 | 0 | 0 | 0 |
| `theme-switch` | 0.141 | 0.380 | 1.979 | 0 | 55016 | 459456 |
| `chart-load` | 0.739 | 1.213 | 2.376 | 0 | 0 | 0 |
| `bind-load` | 0.116 | 0.276 | 0.770 | 0 | 0 | 0 |
| `ui-frame-load` | 0.128 | 0.238 | 0.748 | 0 | 0 | 0 |
