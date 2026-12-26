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
