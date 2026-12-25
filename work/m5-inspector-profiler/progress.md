# Progress: m5-inspector-profiler

## Orchestrator note (2026-12-24): how to work here
- `m5-charts` is on `main`; read `work/m5-charts/summary.md`. `m5-devtools-console` is not there yet (its branch is
  `goal/m5-devtools-console`, worktree `economicon--m5-devtools-console`): read its goal.md, plan.json and progress.md to
  plan against what it is building, but build nothing on its branch. Tasks that need it are blocked with
  "waits on `m5-devtools-console` reaching main". Do the metric down-sampling and anything else that needs only `main` first.
- Other goals change the samples, the host and the control service at the same time: `m7-idle-game`, `crash-reports`,
  `m4-frame-bench`, `m5-devtools-console`, `m5-sample-screen`. Keep edits to shared files small and commit them on their own.
- Tests run online on Windows, Linux and macOS too: a lock on an open file refuses nothing outside Windows, and a timing
  that compares two runs takes them by turns, never one whole run after the other.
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

## 2026-12-24 (planning): Planned 10 tasks

**Why ten and not eight.** The goal carries five pieces of behaviour that each stand on their own - the
down-sampled metric storage and its answers (T1, T2), the tick-boundary query channel (T3), the inspector with
module-registered views (T4, T5), the plots (T6), and the profiler view with hitch capture (T7, T8) - plus the
integration proof the *Done when* asks for as one run (T9) and the held measurement goal.md requires as the
last task (T10). Folding any pair would put six or more acceptance criteria in one session.

**Order.** T1, T2 and T3 need only `main` and come first, as goal.md's *Approach* asks: the down-sampling is
headless, and the query channel lives in `Economicon.Host` (questions.md, A1), which is on `main` too. T4
onward are screens in the `economicon.devtools` pack, so they need `Economicon.DevTools`.

**`m5-devtools-console` is not on `main` yet.** Its branch had 7 of 10 tasks passing on 2026-12-25 and it
creates `Economicon.DevTools`, `ToolsScreen` (the screen, theme and view model of the `economicon.devtools`
pack) and `DevelopmentTools` (the key that opens them). No task here is pre-blocked: a session that reaches
T4 merges `origin/main` first, and only if `src/Economicon.DevTools` is still missing sets that task's
`blocked_by` to "waits on `m5-devtools-console` reaching main" and takes the next unblocked task. T1 to T3
are enough work to be going on with.

**What the plan was written against** (read in this session, so a task need not read it again):
- Metric storage: `src/Economicon.Core/MetricSeries.cs` (a per-series `long[]` ring),
  `MetricSampler.cs` (one shared tick ring, one slot per sample, series in creation order), `MetricJson.cs`,
  and the readers that must keep their values: `src/Economicon.Cli/RunMetrics.cs`,
  `src/Economicon.Cli/MetricRange.cs`, `src/Economicon.Cli/RunReport.cs:176` (the report's `metrics` array).
- The series answer: `src/Economicon.Sim/WorldStateJson.Series.cs`, documented in
  `docs/formats/state-query.md` (*The answers*, the `series` row and the paragraph on live series).
- The def answer and its provenance: `src/Economicon.Sim/WorldStateJson.Content.cs:17`
  (`world.Defs.FieldsOf(slot)`), `src/Economicon.Content/PrintedDefField.cs:27` (`Where.Pack`),
  `src/Economicon.Cli/ContentCommand.Def.cs:108` (how `econ content def` prints the pack per field).
- The boundary pattern T3 follows: `src/Economicon.Host/GameHost.Steps.cs`,
  `src/Economicon.Host/SimulationDriver.Steps.cs` (queue, answer at the boundary, read once, no wait).
- System timing, which is always on: `src/Economicon.Sim/World.cs:295` (`GetSystemTime`),
  `src/Economicon.Sim/WorldSystemTimes.cs`, with the module per system at `RunReport.cs:156`
  (`world.GetModule(order)`).
- Frame passes: `src/Economicon.Render/FrameReport.cs:87` and `PassReport.cs` hold counts per pass and no
  time, which is why T7 opens with a decision on where a pass's time comes from.
- Zones and hitch capture as they exist: `src/Economicon.Core/Profiler.cs`, `ZoneRing.cs`, and
  `src/Economicon.Cli/HitchCapture.cs` (internal to the CLI today; T8 needs it where the tools reach it).
- The charts the plots stand on: `work/m5-charts/summary.md` and `src/Economicon.UI/ChartSeries.cs`,
  `LineChartWidget.cs` (a ring of up to 100,000 points, reduced to two a pixel column).
- The mod proofs: `testmods/TestMod/StockroomModule.cs:111` (its store and `testmod:crates-delivered`),
  `testmods/TestMod.Presentation/ScreenModule.cs` (how a mod adds screens and widget kinds).

**Three assumptions** are in questions.md, two marked for owner review: where the tick-boundary query
mechanism lives (A1), what a module registers when it registers an inspector view (A2), and that the two
missing answers go into the state query rather than a tools-only path (A3). The merge factor, the level
count, the page sizes, how a series is chosen for a plot and where a frame pass's time comes from are each
the first acceptance criterion of the task that needs them, to be decided with evidence there (goal.md,
*Agents decide*).
