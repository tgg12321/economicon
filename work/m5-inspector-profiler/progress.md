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

## 2026-12-25 (T1): A series' older samples merge into three fixed levels

**What changed.** `MetricSampler` now holds four levels of points a series (`src/Economicon.Core/MetricSampler.cs`).
Level 0 is the samples themselves, exactly as before: one a sample, the latest `capacity` of them, read by
`SampleCount`, `GetTick` and `GetValue`, which no caller had to change. Each level above merges ten points of the
level below into one, so a point of level 1 covers ten samples, one of level 2 a hundred and one of level 3 a
thousand, and every level holds `capacity` points. A point keeps the least, the greatest and the sum of what it
covers (`MergedValues`) and the ticks of its first and last sample (`MergedTicks`, one a level, shared by every
series, since all series are sampled at the same ticks). `GetSampleAt(level, series, sample)` answers a point as a
`MergedSample` (first and last tick, least, greatest, average); `SampleCountAt(level)` says how many a level holds.
Merging is incremental: each sample folds into the point level 1 is merging, and every tenth sample closes that
point into the level's ring and folds it into the level above, cascading at every hundredth and thousandth. Nothing
is read twice and nothing is allocated after construction.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 214.0s` (build, fast tests, guard scan), and
`Passed! - Failed: 0, Passed: 53` for `FullyQualifiedName~MetricSampler` three runs in a row. The tests that carry
the acceptance:
- `EndTick_AThousandSamplesAndAMillion_CostASeriesTheSameBytes`: 13,480 bytes both times (counted with
  `Allocation.Measure` over the whole life of a sampler of capacity 64 with one series: the sampler, its meter and
  instrument, and all four levels). The test fails when the two differ, which is what it is for.
- `EndTick_AsManySamplesAsALevelMerges_MergesThemIntoOnePointOverTheirTicks` and
  `EndTick_AHundredSamples_MergesTenPointsOfALevelIntoOneOfTheLevelAbove`: the least, greatest, average and tick
  span of a point of level 1 and of level 2, the second showing an average of 100 samples (50.5 kept as 50) that an
  average of ten averages would not have given.
- `EndTick_MoreMergedPointsThanALevelHolds_KeepsTheLatestOfThem`: a merged level is a ring like level 0.
- `EndTick_AThousandSamplesOfTheGreatestValueALongHolds_MergesThemWithoutOverflowing`.
- `EndTick_TheSameSamplesInTwoSamplers_GiveTheSameMergedPoints`: the same stream merges the same way twice.
- `GetValue_OfASamplerHoldingTheLatestTickAlone_GivesEachTicksOwnSampleWhileLevelsMerge`: the sample a run report
  reads as each tick closes (`Economicon.Cli/RunMetrics.cs`) is untouched by merging.
- `AddRecordAndSample_AfterWarmUp_AllocateNothing` and
  `AddRecordAndEndTick_OfASamplerThatPublishesEveryTenTicksAfterWarmUp_AllocateNothing` (both already there): their
  measured runs include samples that close a point of level 1, of level 2 and of level 3, and both still count 0
  bytes, so merging allocates nothing per tick.
- `Run_WithTheScenarioTheModShips_ListsTheModsMetricSeries` (`Economicon.Cli.Tests`) still gets the mod's exact
  `last`, `least` and `greatest` out of a report, over a run far longer than its one-sample finest level.

**Looked at, not only tested.** `econ diag --json` wrote `metrics.json` with the same 103 series, 10 ticks and the
same values as before (merged levels are not in that file: it writes the samples, and T2 adds the answer that
reaches the levels). `econ run scenarios/core-load.json --json` passed over 200 ticks - 20 points of level 1 and 2
of level 2 closed during it - and its report's `metrics` array still held `engine:commands.applied`,
`engine:commands.rejected` and `engine:events.published` with `last`, `least` and `greatest` of 0.

### Decision: how old samples are merged - the factor, the levels and what a point keeps (T1, 2026-12-25)
**Options:**
- *A level merges a fixed number of the level below, keeping least, greatest and the sum* - what time-series
  databases do. Netdata's database engine keeps three tiers by default (up to five), each deriving its granularity
  by multiplying the tier below it by 60, and a higher tier's point holds "the sum of the aggregated original
  values, the count of them, the minimum, the maximum", so the average is not stored but derived from sum and
  count at query time. Its own table puts a tier 1 or 2 point at 16 bytes in memory against 4 for tier 0, for 60
  collections. RRDtool's archives are the same shape declared by hand: `RRA:CF:xff:steps:rows`, where the
  consolidation function is one of `AVERAGE`, `MIN`, `MAX` or `LAST`, `steps` is how many samples fold into one
  point and `rows` how many points the archive keeps, and the file is allocated at its final size at creation, so
  it never grows. Thanos downsamples raw blocks to 5m and then 1h, each chunk holding `count`, `sum`, `min`, `max`
  and `counter`, and says plainly that "the initial goal of downsampling is not saving disk or object storage
  space" - it adds blocks rather than replacing them.
- *Keep an average a point and merge averages upward.* Half the memory of a sum, but a point of level 2 would be an
  average of ten averages: with whole numbers each average is truncated, so the error compounds a level at a time
  and a point no longer says what the samples said. Netdata and Thanos both store the sum instead for this reason.
- *Keep the samples and drop the oldest* (what the ring did before this task). Exact, but the memory of a series is
  the number of samples it holds, so a million ticks either costs a million samples or sees only the latest few.
**Sources** (opened in this session): Netdata's database engine and database configuration pages
(https://learn.netdata.cloud/docs/architecture/database-engine,
https://learn.netdata.cloud/docs/netdata-agent/configuration/database,
https://learn.netdata.cloud/docs/netdata-agent/database); RRDtool's `rrdcreate` manual
(https://man.archlinux.org/man/rrdcreate.1.en, https://manpages.debian.org/jessie/rrdtool/rrdcreate.1.en.html);
Thanos' compactor page (https://thanos.io/tip/components/compact.md/). Measured here: 13,480 bytes for one series
and its sampler after 1,000 samples and after 1,000,000.
**Chosen:** the fixed factor with least, greatest and sum kept, as Netdata and RRDtool do, with a factor of ten and
three levels above the samples, each level holding as many points as the finest. Ten and not 60: a tick is not a
second, so nothing here is owed to the calendar, and a factor of ten keeps each step's loss of detail to ten times
while reaching back more than a thousand times the samples the finest level holds (a sampler of 1,024 samples
reaches past 1,100,000 ticks), which is what the goal asks a million ticks to fit in. Three levels and not five:
the fourth and fifth would cost memory for detail past a million ticks that no screen in this goal plots. The
average is derived from the sum on reading, never stored, so merging a level into the one above is the samples
merged again and not averages of averages.

### Decision: a merged sum is an Int128, not a long (T1, 2026-12-25)
**Options:**
- *A long sum, checked, so an overflow fails rather than wraps.* It is what the goal's acceptance asks for in
  words, and it costs 8 bytes a point. Built that way first, it turned the repo red:
  `IdleGame.Tests/WorkshopAllocationTests.Tick_WithEveryUpgradeOwned_AllocatesNothing` sets the game's coins to
  `long.MaxValue / 2` and publishes them on a gauge, so the second sample of the first point overflowed the sum and
  the sampler threw. A sample is any long a gauge was recorded at; a series that refuses a value the engine's own
  idle game reaches is wrong for an input this repo already has.
- *An Int128 sum* (already how the CLI compares timings exactly, `src/Economicon.Cli/MeasuredPair.cs:26`). 16 bytes
  a point, and a thousand samples of `long.MaxValue` sum to under 2^73, so no merge of three levels can overflow
  one. The average of values that each fit in a long fits in a long too, so the answer is still a long.
**Sources:** the failing test above, and the arithmetic bound (2^63 x 10^3 < 2^127).
**Chosen:** the Int128 sum, still `checked`. Whole numbers only and no wrapping, as the acceptance asks, and the
failure it asks for cannot be reached by any stream of longs, which is better than failing on a legal one. It costs
8 bytes a point more: 13,480 bytes for a series of capacity 64 against 11,920 with a long sum, both fixed for the
length of the run.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: three members and one type were added
to the declared API of `Economicon.Core` (`MergedSample`, `MetricSampler.LevelCount`, `SampleCountAt`,
`GetSampleAt`), which is how a reader - the inspector's plots in T2 and T6, and any game screen - reaches the merged
levels. Nothing was removed or renamed.

**Follow-ups (not tasks).**
- A series created after sampling began reads the merged points closed before it existed as zeros, exactly as it
  already read the samples before it as zeros (`EndTick_SeriesMadeAfterSamplingBegan_HasZeroForTheTicksBeforeIt`).
  A reader that wanted to tell "no data" from "zero" would need a point to say how many samples it covers.
- A sampler whose capacity is under ten (every scenario run uses one of a single sample) holds merged levels whose
  points cover ten samples or more, so between its one sample and its first merged point there is a gap of ticks
  nothing holds. Nothing reads those levels there, and T2's answer says which ticks each point covers, so a gap is
  visible rather than wrong.

## T2, 2026-12-25: a series answer reaches the merged levels

A state query of a metric series now answers from the whole series and not from its finest level alone. The
sampler grew the walk a reader pages over (`src/Economicon.Core/MetricSampler.History.cs`): `HistoryLength`
and `GetHistoryAt` give one run of samples, oldest first, made of the merged points of each level that are
older than everything the level below still holds, then the samples themselves. `MergedSample.IsOfOneTick`
says which kind a point is, and the answer writes a sample of one tick as the `tick` and `value` it already
wrote and a merged one as `firstTick`, `lastTick`, `least`, `greatest` and `average`
(`src/Economicon.Sim/WorldStateJson.Series.cs`). `total` and `next` count every one of them, so paging over a
series walks it from its oldest merged point to its latest sample.

`MetricSampler.cs` passed the repo's 400-line limit when the walk went in, so the walk is a partial in
`MetricSampler.History.cs` beside it, as `WorldStateJson.Series.cs` is to `WorldStateJson.cs`.

**Evidence.** `GREEN in 220.8s` (build, fast tests, guard scan) with the answer in, and the served test green
after it. The tests that would fail if this broke:

- `GetHistoryAt_OfASeriesWhoseOlderSamplesHaveMerged_WalksTheMergedPointsBeforeTheSamples`
  (`Economicon.Core.Tests`): 25 samples in a sampler of 4 give the two merged points of ticks 1-10 and 11-20
  with their least, greatest and average, then the four samples held, and nothing twice.
- `GetHistoryAt_AfterAMillionSamples_ReachesBackToTheFirstTickTheSeriesWasSampledAt` and
  `..._EndsAtTheLatestTickSampled`: after 1,000,000 samples in a sampler of 1,024 the oldest sample of the
  answer spans ticks 1 to 1,000 and the newest is tick 1,000,000 alone - goal.md's *Done when* item that a
  series read after a million ticks still reaches the first tick it was sampled at.
- `HistoryLength_OfASamplerThatHasSampledNothing_IsZero`,
  `HistoryLength_OfASeriesWithNoMergedPointOlderThanItsSamples_IsItsSampleCount`,
  `GetHistoryAt_OfASeriesOfOneSample_GivesThatSampleAlone` and
  `GetHistoryAt_NoSuchSeriesOrSample_ThrowsNamingIt`: no samples, one sample, samples only in the finest
  level, and a refusal that names the part that was wrong.
- `Write_AMetricSeriesWhoseOlderSamplesHaveMerged_WritesTheMergedPointsBeforeTheSamples`,
  `Write_APageOfAMetricSeriesWhoseOlderSamplesHaveMerged_CountsTheMergedPointsInTheTotal` and
  `Write_AMetricSeriesWithNoSamples_WritesAnEmptyPageAndNoNext` (`Economicon.Sim.Tests`): the exact bytes of a
  full answer, of a two-sample page with its `next`, and of an empty one, which is bounded as every other.
- `Query_OfAMetricSeriesPastTheFinestLevel_AnswersItsMergedPointsBeforeItsSamples`
  (`Economicon.Cli.Tests`): the control API's `world:query` reads the merged point of ticks 10 to 19 and the
  sample of tick 24 out of a served world run to tick 25.
- Unchanged and still green: `Write_AMetricSeries_WritesItsSamplesWithTheTicksTheyAreOf` and the culture
  cases (a series whose samples are all it has reads exactly as before),
  `Write_APageStartingPastTheLastSample_IsRefusedNamingIt`, the snapshot's refusal
  (`Economicon.Persistence.Tests`) and `econ inspect`'s (`Economicon.Cli.Tests`).

**Looked at, not only tested.** Served `scenarios/core-load.json`, ran it to tick 2500 and asked
`world:query` for `metric/engine:events.published`: `total` 2, the merged point of ticks 1000-1999 and the
sample of tick 2499. Run on to 2507 it answered `total` 3 - the point of ticks 1000-1999, the point of ticks
2490-2499 and the sample of tick 2506 - and `--limit 2` then `--from 2` paged over exactly those three, the
first page saying `next` 2 and the second `next` null. A sampler of one sample reaching back 1,500 ticks is
the merging doing what the goal asked.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt` changed again: `MetricSampler.HistoryLength`,
`MetricSampler.GetHistoryAt` and `MergedSample.IsOfOneTick` were added, which is how a reader - the answer
here, and the plots of T6 - walks a series end to end. Nothing was removed or renamed.
`docs/formats/state-query.md` changed because this task changes a documented answer: the `series` row of the
answer table and the series paragraph now describe the merged samples, the gap the spans make visible and how
far back the answer reaches; its bounds and refusals are described as they were.

### Decision: which points of which levels one series answer reads (T2, 2026-12-25)
Recorded as an assumption in questions.md (A4), with the measurement from the served run above: every point
of every level would count the same tick several times in `total` and draw it several times in a plot, so the
answer reads only the points older than everything the level below reaches, and says with each sample's span
which ticks it covers. A5 records why `econ inspect` still refuses a series: a snapshot holds no sampler, and
both readers write through the one `WorldStateJson.Write`.

**Follow-ups (not tasks).**
- A run's own sampler keeps the latest tick alone (`src/Economicon.Cli/ScenarioRun.cs:24`), so a series query
  of a served world answers at most four samples and leaves wide gaps between them. The plots of T6 want a
  world whose sampler holds more; whether a served run should hold more is for that task, not this one.
- A merged point whose span ends at the latest tick sampled is left out of the answer until the run moves
  past it (questions.md, A4). With a sampler of ten samples or more it is left out only for the tick the
  point closed on; with one, for the whole tick that closed it.

## T3, 2026-12-25: the game host answers a state query at a tick boundary

A tool can now ask a running game host what state its world holds, and the host answers it where nothing
else is touching the stores. `SessionPort` takes one more binding from a game's composition code
(`writeState`): the engine's own `WorldStateJson.Write` bound to that session's world. `GameHost` gained
`QueueStateQuery(query, page)` and `TryReadStateQuery(out tick, out answer)`, the pair the queued step and
the state hash already have, and `StartSimulation` gained `stateAnswerBytes` for the one buffer every answer
is written into. The slot itself is `src/Economicon.Host/SimulationDriver.Queries.cs`: four states, so the
frame thread never reads a buffer the simulation thread is writing and never overwrites a query whose answer
it has not read. The driver answers it in the same place it takes the state hash, before it runs a tick, so
every answer is of one boundary.

`HostFrameReport.StateAnswerTick` says which boundary the answer a tool is showing came from. It is not a
per-frame number: it stays until another answer is read, because a tool goes on showing one page while the
simulation runs on.

A controlled run answers `world:query` with the same argument names and the same answer shape a served world
gives (`src/DrivenHost/HostControl.cs`, `DrivenTicks.StateAnswer`), so the client that ships reaches a
window with no catalogue of its own, and the sample and the smoke program bind the writer. The engine's
decimal-number printer moved from `src/Economicon.Cli` to `src/DrivenHost` for that: a host answering a
query of a Fixed64 column has to print it, and the CLI already compiles that folder, so the three programs
share one printer rather than three copies. The argument reading went into `src/DrivenHost/AskedState.cs`
beside it: `HostControl.cs` passed the repo's 400-line limit when it went in, as `MetricSampler` did in T1.

**Evidence.** `GREEN in 157.8s` (build, fast tests, guard scan). The tests that would fail if this broke:

- `StateQueryAnswersTheBoundaryItWasAskedAtWithoutAdvancing` (`Economicon.Host.Tests`): a run stepped to
  tick 3 answers the ID table at tick 3, running no tick for it, read once.
- `StateQueryIsAnsweredAtEverySpeedAndWhilePaused(0, 10, 20, 40)`: a query is answered at every speed the
  host runs at and while paused, and the answer is of the boundary the run reached.
- `StateIsReadBetweenTicksOnTheSimulationThreadAlone`: the world's state reader ran on the thread that runs
  the ticks, not the thread that drives frames, and not while a tick was in progress. This is the test that
  fails if the read ever moves onto the frame path.
- `FramesGoOnWithTheAnswerTheyHaveWhileATickIsHeld`: with the simulation held inside a tick, four more
  frames are drawn, the queued query stays unanswered, and the frame report still names the earlier
  boundary; when the tick closes the answer is of the new one.
- `SecondStateQueryBeforeTheFirstIsAnsweredIsRefusedWithTheReason`: the second is refused by name, the
  first is answered once and not dropped, and the slot is free afterwards.
- `StateAnswerLargerThanTheBufferIsRefusedWithTheLimit`: a host started with a 64-byte answer buffer refuses
  the answer naming the limit, twice, instead of handing over a part of it.
- `StateQueryOfWhatTheWorldDoesNotHoldIsRefusedWithoutFaultingTheSimulation`: a client's own bad query is
  refused in the engine's words and the run is still there to be stepped.
- `AskingAndReadingAStateQueryEveryFrameAllocatesNothingOnTheFrameThread`: 64 measured rounds of queue,
  answer, read and frame allocate 0 bytes on the frame thread, and each answer costs the simulation thread
  451 bytes (under the kibibyte the test allows).
- `MethodsFor_Query_AnswersAPageOfTheStateAtTheBoundaryTheRunIsHeldAt` and the two refusal cases
  (`Economicon.RenderSmoke.Tests`): the control methods a hosted run answers now include `world:query`.
- `ControlledRun_AskedForAPageOfItsState_AnswersItAtTheTickItIsHeldAt` (`SampleScene.Control.Tests`, slow):
  the sample's own executable, driven by the client that ships, answers the ID table and one Fixed64 value
  of a figure at the tick it is held at. Run here: `Passed! 1` in 1 s.

**Looked at, not only tested.** Started the sample with `--control` at tick 25 and asked it through
`econ call`: `world:pause` answered tick 26, then at that boundary `world:query --query ids --limit 4` gave
four of its five stores with `next` 4, `--query sample:scene-east/0#1/0` gave `3.1250000000` as a Fixed64
field, `--query 0#1` gave all four components of that figure, and `--query metric/engine:events.published`
gave nine points - a merged point of ticks 0 to 9 followed by the samples of ticks 18 to 25, which is T1 and
T2's merging read through a running game host. Asking with the wrong argument name is where the argument
names came from: the shipped client refused `--state`, because its catalogue of `world:query` already names
`query`, `from` and `limit` for a served world, so the host answers to those.

**Notes for review.**
- `src/Economicon.Host/PublicAPI.Unshipped.txt` changed: the two new host methods, `StartSimulation`'s new
  optional argument, `DefaultStateAnswerBytes`, `HostFrameReport.StateAnswerTick`, the `WriteState` delegate
  and `SessionPort`'s new optional argument - which is how a game, a tool or a mod's screen asks a running
  world what it holds. Nothing was removed or renamed.
- Three project files gained one `Compile` item each
  (`src/Economicon.Cli`, `src/Economicon.RenderSmoke`, `samples/SampleScene.Run`): the decimal-number printer
  moved into `src/DrivenHost`, which those three already link file by file, so one printer serves the CLI and
  both host programs instead of a copy per program.
- `docs/formats/state-query.md` changed because this task adds a reader the document lists: the *Where it is
  used* section now says a running game host answers a query through `world:query`, at a boundary, with one
  query outstanding at a time and the two refusals.

**Follow-ups (not tasks).**
- A host answers one query at a time (questions.md, A6). A tools panel that wanted an entity and a plot
  refreshed in one frame asks for them over two frames instead; nothing in this goal needs more.
- Writing an answer costs the simulation thread a few hundred bytes a query, which the repo already accepts
  for a query path (A7). Making it zero needs a writer-taking overload of the engine's query API.
- `DrivenTicks.StateAnswer` turns the answer into a string for the control serve, as every other control
  answer does. A tool inside the host reads the span and needs no string.

## T4, 2026-12-25: merged `main`, and the three screen tasks are blocked on the tools pack

T4 is the first task that needs a screen, so this session did what the plan's order asks of it: merged
`origin/main` into the goal branch first, then looked for `src/Economicon.DevTools`. It is still not there, so
T4, T6 and T7 - each of which builds a screen in the `economicon.devtools` pack - are blocked with
"waits on `m5-devtools-console` reaching main". T5, T8 and T9 wait on those three through their `depends`,
and T10 waits on the owner. No task of this goal is workable until the tools pack reaches `main`.

**What the merge brought in.** `origin/main` at `85c77e04`: the crash reports goal (`Economicon.Reports`,
`econ report`, the sample's crash guard) and `m5-charts` (the chart widgets `Economicon.UI` now holds, which
T6's plots will draw with). `m5-charts` reaching main is the one dependency of this goal that is now met; the
other, `m5-devtools-console`, is still on its own branch, in final review (its status.md on that branch, read
here without building on it: "Fixing 4 problems the final review found", 2026-12-25T05:00Z).

**Four conflicts, all from two goals adding an optional argument to the same host entry points.**
- `GameHost.StartSimulation`: main added `Reports.CrashGuard? guard = null`, this branch added
  `int stateAnswerBytes = DefaultStateAnswerBytes` (T3). Both are kept, main's order first and this goal's
  argument appended last, so nothing on main has to change: every caller of either passes it by name.
- `SimulationDriver`'s constructor: both arguments kept, in the same way.
- `SampleScene.Run`'s `SessionPort`: main wraps `session.TryAdvance` in the crash guard's `Instead`, this
  branch binds `writeState`. The resolved call passes the guarded `advance` and keeps `writeState`, so the
  sample both saves the way back from a crash and answers a state query.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: the one `StartSimulation` line, written with both arguments.

**Evidence.** `GREEN in 138.0s` (build, fast tests, guard scan) after the merge, with every T1 to T3 test and
main's own still passing; `dotnet build Economicon.slnx` has 0 errors. The merge is one commit, `8034a2a4`,
pushed.

**Notes for review.** Every line under "Notes for review" that this session's check printed and the earlier
ones did not came in with `origin/main`, not from any edit here: the suppression in
`src/Economicon.Reports/ModsInTheStack.cs:70`, the explicit struct layout in
`tests/Economicon.Quality.Tests/ProgramsLeftRunning.cs:124`, `IsAotCompatible` in
`tests/Economicon.Reports.Tests`, the four `.slnf` files and the `Economicon.Reports`, `Economicon.Session`
and `Economicon.Sim` public API files. They have their reasons in the `crash-reports` and `m5-charts`
progress files. This session changed only the four conflicted files, and of those only
`src/Economicon.Host/PublicAPI.Unshipped.txt` is a notable one: it carries T3's host members as it did
before, now on one line with main's crash guard argument beside this goal's answer-buffer argument.

**What unblocks this goal.** `m5-devtools-console` merging to `main`. The next session here merges
`origin/main` again, clears the three `blocked_by` lines if `src/Economicon.DevTools` has arrived, and takes
T4. Nothing else is needed from the owner.

**Follow-up noticed (not a task, and not this goal's code).** `ProgramsLeftRunningTests`, which came in with
`origin/main`, failed once here on a busy PC: `WaitAsync_OnAProgramThatEndedButLeftAnotherHoldingItsOutput_`
`StopsTheOneItLeft` read `holding.pid` and got "the process cannot access the file because it is being used by
another process" (`tests/Economicon.Quality.Tests/ProgramsLeftRunningTests.cs:117`). The fixture already
renames the file into place rather than writing it where the reader looks
(`ProgramsLeftRunningTests.cs:190-192`), so nothing is read half-written; a scanner holding the freshly
renamed file is what is left. The class passed on its own (`Passed! 3` in 1 s) and the whole fast check was
green twice afterwards (`GREEN in 313.1s`). It belongs to the goal that wrote it, not to this one.

## 2026-12-25 - Orchestrator: the developer tools are in this branch

`goal/m5-devtools-console` is reviewed, its full gate is green and it is on its way to `main`, so it is merged here already and
T4, T6 and T7 no longer wait. The state query's constructor and parameters are declared beside the console's; `AskedState` and
`DecimalNumberPrinter` are linked into the test project that compiles the sample's sources. The merge took `DrivenTicks.cs` past
400 lines, so its screenshot half moved unchanged to `DrivenTicks.Screenshots.cs`, linked wherever the first file is.

## T4, 2026-12-25: the tools' inspector browses stores, entities and defs of a running world

The tools' pack gained a fourth panel. It asks the running game for state the one way a game or a mod can
(`GameHost.QueueStateQuery`, T3), shows what the answer holds, and says which tick boundary that answer came
from. What it shows: the ID table of everything the world holds, a page of one store's rows behind their own
row numbers, one entity in every component it is in, and one def's fields each with the pack its value was
written in. Every one of them is reached by a click on a widget the pack declares, with a state query typed
into the panel's one field, so the whole inspector is driven by widget ID without graphics.

**What went in.** `src/Economicon.DevTools/StateQueries.cs` is the seam over the host: one query outstanding,
queued and left, the answer copied out on a later frame, and every way an asking can fail answered rather
than thrown - a text that names no state, a store the world does not hold, an answer past the bytes the tools
hold, and a game whose composition code bound no writer. `Inspector.cs` turns an answer into the listings,
keyed on the answer's own `shape`. `ToolsView.Inspector.cs` holds the bound values and the four commands,
because a screen is written against one view model and the tools share theirs.
`packs/economicon.devtools/defs/inspector.json` is the panel.

A def answer now carries the pack each field's value came from (questions.md, A3): `DefDatabase` keeps each
def's own place and the positions its load bound - two references a slot, no copy - and `PackOfField` reads
the pack off them, falling back to the def's own pack for a value it took from a parent def, as `econ content
def` does. `docs/formats/state-query.md` says so.

**Evidence.** `GREEN in 230.9s` (build, fast tests, guard scan). The tests that fail if this breaks:

- `Write_OfADefAModPatched_SaysThePackEachFieldsValueCameFrom` (`Economicon.Sim.Tests`): a def one pack
  declared and a mod patched answers `count` from the mod's pack and `label` from the pack that declared it.
- `Inspector_AskedForAStore_ShowsThePagesRowsBehindTheirRowNumbersWithTheTotalAndTheNextPage`: sixteen rows
  behind the line of column types, the first row's own value, and the page line with the total and the next.
- `Inspector_PagingAMillionRowStore_LaysOutAndDrawsNoRowOutsideThePage`: the rows widget lays out the page's
  sixteen lines and no more, forward and back walk the pages, and the frame a page deep in the store arrived
  on laid out the inspector's own widgets and rebuilt that many glyph runs - not one per row.
- `Inspector_AskedForAnEntity_ShowsEveryComponentItIsInWithTheirValues` and
  `Inspector_AskedForADefAModPatched_ShowsEachFieldWithThePackItsValueCameFrom`.
- `Inspector_OverAGameThatAnswersNoQuery_ShowsNothingAndSaysWhy`: a host whose session bound no state writer
  leaves the inspector showing nothing. This is the test that fails if anything here ever reads a store
  itself rather than through a boundary answer.
- `Inspector_AskedForAStoreTheWorldDoesNotHold_SaysWhatItHoldsAndGoesOnAnswering`,
  `Inspector_AskedForATextThatNamesNoState_SaysWhyWithoutAskingTheRun`,
  `Inspector_WhileTheQueryFieldIsEmpty_AsksNothingAndLeavesWhatItShows`.
- `AFrameOfTheTools_WithThemOpenAndOneConsoleLineRunPerFrame_AllocatesNothing` still passes with the
  inspector in the screen: a frame it answered nothing in writes nothing.

**Looked at, not only tested.** Served the sample base pack and asked it through `econ call world:query
--query def/sample:thing-001`: all sixteen fields came back with `"pack":"sample"`. Took a snapshot and ran
`econ inspect <snapshot> def/sample:thing-001 --pack ... --limit 6`, whose text says
`0 path count kind whole value 1 pack sample`, so an agent reads the pack in both forms. Then drove the
inspector itself and printed what its widgets show: the ID table naming the world's three stores and its
defs, rows 16 to 31 of the million-row store after one click forward, `testinspect:coin long = 7` for the one
entity, and a def of the tools' own pack whose patched field reads
`text text Console, restyled by a mod [testpack.devtools-restyle]` beside six fields reading
`[economicon.devtools]`.

### Decision: how the inspector shows a store's rows (T4, 2026-12-25)
**Options:** a table widget (`engine:table`) bound to rows, which lays out only the rows its area shows
(`src/Economicon.UI/TableWidget.cs:9-10`, and `tests/Economicon.UI.Tests/ScrolledTableTests.cs:55-66` holds
it to that); or a text listing of the page, as the tunables panel and the console transcript already are. A
table's columns are fixed at compile time by its row struct, whose fields must each be `long` or `Fixed64`
(`src/Economicon.Analyzers/ViewModelMembers.cs:199-236`), and the inspector must show any store of any
module or mod: any number of columns, of whole numbers, exact fractions, content references and entity IDs.
**Sources:** the two files above, read in this session, and the generator's own refusals.
**Chosen:** the text listing. It fits every store shape, it is the same text an agent reads, and the page is
the whole of what is laid out, so nothing outside it is laid out or drawn. A table of a fixed shape would
either fit one store or need a row struct per store.

### Decision: how much of an answer one page of the inspector shows (T4, 2026-12-25)
**Options:** the host's own default page (`StateLimits`), which a host sizes for a tool reading over a
socket; or a page the panel shows at a glance. **Chosen:** sixteen rows, fields or components
(`StateQueries.RowsAPage`), which fills the panel's listing at the size the tools are drawn at and keeps an
answer a few hundred bytes. Whoever wants more of a store at once reads the same query through `econ inspect`
or the control API, which take their own limit. Goal.md leaves page sizes to agents.

**Also changed, with reasons.**
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt`: `StateQueries` and its members, and `ToolsScreen`'s
  constructor takes it. That is how a game's program hands the tools their way into its world; nothing was
  removed.
- `tests/Economicon.Cli.Tests/InspectDefJson.verified.txt` and `ServedDefJson.verified.txt`: both record the
  intended format change, the `pack` on each field of a def answer.
- The tools' four panels sit side by side under the time strip (`tools.json`), because a column of four
  outgrew the window a game runs at and left the console's own buttons out of reach. The panel is 1500 by
  712; the tests' window grew with it.
- `tests/Economicon.DevTools.Tests` gained copies of `RegisteringModule` and `ContextSystem`, as
  `Economicon.Persistence.Tests` holds copies: a test project cannot reference another, and the world the
  inspector looks at is built in the tests that are about it.

**Follow-ups (not tasks).**
- The inspector shows a metric series in its rows listing, as the text of the answer: T6's plots are what
  reads a series properly.
- A def whose value came from a parent def reads as the child's own pack, which is what `econ content def`
  says too. Saying "from its parent" would need the load's own positions, not the database's.

## 2026-12-25, T5: a module registers an inspector view, and the tools and an agent read it

**What this is.** A module says `builder.AddInspectorView(id, title, writes)` in `Economicon.Sim`, with no
reference to any screen, and that listing shows up in the tools' inspector, in `econ call world:query` and in
`econ inspect` alike. Two queries read it: `views`, every view the world's modules registered with the title
of each, and `view/pack:name`, one view's rows, paged and bounded as every other answer is. The rows are
written by the module that registered the view, between two ticks, through T3's channel: nothing here reads
a store on the frame thread.

**What went in.** `InspectorRows` is what a view writes into (a label and a value a row, only the page's rows
kept, at most 4096 rows); `InspectorRowWriter` is the delegate; `InspectorView` is the declaration;
`WorldInspectorViews` holds a world's own in ordinal ID order and fails the load naming both modules when two
claim one ID, as `WorldConsoleCommands` does for a console command. `World.InspectorViewCount`,
`GetInspectorView` and `ModuleOfInspectorView` read them back. `WorldStateJson.Views.cs` answers the two
shapes, with the boundary for a view's own code: whatever a mod's view throws becomes the answer's refusal,
naming the view and its module, and the run goes on.

The engine's own view is the tunables listing (`engine:tunables`, every tunable with what it is set to and the
range it was registered with), registered by `WorldTunables` into the same list a module's view goes into,
under the module the tunables store is already registered under. Chose that listing over any other engine
state: the store holds the values alone, so a reader of the store sees numbers with no names, no types and no
bounds, and this is the one place the three are read together. It exists only in a world whose packs
registered a tunable, as the store does.

Chose two shapes (`views`, `view/pack:name`) over one: the word alone and the word with an ID cannot both be
one shape, and `ids` and `def/pack:name` already read that way. The view's ID shares a namespace with the
store IDs, as `def/` and `metric/` do, so `engine:tunables` names a store and `view/engine:tunables` the view.

`TestMod`'s `CatalogueModule` registers `testmod:catalogue`, one row per widget it lists with that widget's
batch, what the base pack's thing it is made in counts and how many batches are on order. No engine file names
it: the DevTools tests and a scenario file list the module, as a game's composition code would.

The tools gained two listings (`inspector-views`, `inspector-view-rows`) and a `Views` button, declared in
`packs/economicon.devtools/defs/tools.json` and laid out in `defs/inspector.json`, so `econ content validate`
checks them without a game behind them.

**Evidence.** `GREEN in 138.8s` (build, fast tests, guard scan). The tests that fail if this breaks:

- `GetInspectorView_OfViewsTwoModulesRegistered_ListsThemInTheirOwnIdOrder` and
  `Build_WithTwoModulesRegisteringOneInspectorViewId_FailsTheLoadNamingBoth` (`Economicon.Sim.Tests`): the
  order never depends on the order a host handed the modules in, and one ID claimed twice fails the load
  naming both modules.
- `Write_OfEveryInspectorView_ListsEachWithItsTitle` and `Write_OfAnInspectorView_WritesTheRowsItsModuleWrote`:
  the two answers, whole, against their text.
- `Write_OfAnInspectorViewFromTheRowAnAnswerNamesNext_ReadsEachRowExactlyOnce`: one page after another reads
  each row once.
- `Write_OfAnInspectorViewWhoseModuleThrows_IsRefusedNamingTheViewAndTheModule` and
  `Add_PastTheMostRowsAViewMayWrite_IsRefusedNamingTheBound`: a broken mod and a runaway loop are refusals,
  not the run's end.
- `Write_OfAnInspectorViewTheWorldDoesNotHold_IsRefusedNamingWhatItHolds`,
  `Write_OfAnInspectorViewOfAWorldWithNone_IsRefusedSayingNoModuleRegisteredOne` and
  `Watch_OfAnInspectorView_SaysItIsNoStoreOfAWorld`.
- `Inspector_AskedWhichViewsTheWorldHas_NamesTheEnginesAndAModsAlike`,
  `Inspector_AskedForAModsOwnView_ShowsTheRowsTheModWrote`,
  `Inspector_AskedForTheEnginesTunablesView_ShowsEachTunableWithItsRangeAndValue` and
  `Inspector_AskedForAViewTheWorldDoesNotHold_SaysWhatItHoldsAndGoesOnAnswering`
  (`Economicon.DevTools.Tests`): the panel, driven by widget ID with no graphics.
- `Inspector_WithAViewsRowsOnShow_AllocatesNothingPerWarmedFrame`: 0 bytes over 200 frames with a mod's view
  on show, after 40 warm-up frames.
- `Query_OfTheViewsOfTheRunningWorld_ListsTheEnginesAndTheModsAlike`,
  `Query_OfAModsOwnView_AnswersTheRowsTheModWrote`,
  `Query_OfAViewTheRunningWorldDoesNotHold_IsRefusedWithWhatItHolds` and
  `Call_WithNoMethod_SaysTheQueryItReadsCanNameTheViewsOrOneOfThem` (`Economicon.Cli.Tests`): the same two
  answers over a served world's control API, and the forms in the listing an agent reads them off.
- `ReasonItIsNotAQuery_*` for `views` and `view/pack:name`, and the round trip of both
  (`Economicon.Core.Tests`).

**Looked at, not only tested.** `econ help --json` lists `views` and `view/pack:name` under `stateQuery`.
Served `scenarios/autosave-load.json` and called `world:query`: `views` answered
`{"view":"engine:tunables","title":"Tunables, with what each is set to"}`, `view/engine:tunables` answered the
row `engine:autosave-fill-step` with `7 of 1 to 1000000 (whole-number)`, and `view/testmod:nothing` was
refused with `this world has no inspector view 'testmod:nothing'. It has: engine:tunables.` and the serve went
on answering. `econ content validate packs/economicon.devtools --json` reads `"ok":true` with the three new
bindings declared.

### Decision: what a module hands the engine as an inspector view's rows (T5, 2026-12-25)
**Options:** a label and a value in text a row, added to a sink the engine hands in; a typed row struct per
view, as the engine's table widget needs, whose fields must each be a whole number or an exact fraction
(`src/Economicon.Analyzers/ViewModelMembers.cs:199-236`), which no listing of names and ranges fits and which
A8 already refused for a store's rows; or the same label and value as spans, so a module formats into its own
buffer and allocates nothing.
**Sources:** the analyzer file above and A8, both read in this session; and an experiment run here - taking
spans built green, then `TestMod_ReferencesTheEngineAssembliesAModSeesAndNoOther`
(`tests/Economicon.Cli.Tests/TestModTests.cs:91`) failed with `Extra (1): < "System.Memory" >`, because the
implicit conversion from a string to a span lives there. Taking strings put that reference set back as it was.
**Chosen:** a label and a value in text, bounded at 4096 rows a view. A view is asked for when a developer
looks or an agent calls, never in a tick or on a frame, so a string a row costs nothing that matters, while
spans would have put a framework assembly into every mod's reference set for no gain the budgets ask for.
`Inspector_WithAViewsRowsOnShow_AllocatesNothingPerWarmedFrame` holds the frame at 0 bytes either way.

**Also changed, with reasons.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: the two new query shapes (`Views`, `View`) and their forms,
  which is how a reader writes the query; nothing was removed.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `InspectorRows`, `InspectorRowWriter`, `InspectorView`,
  `ModuleBuilder.AddInspectorView`, the world's three readers and the engine view's two names - the public
  path a module registers a view through; nothing was removed.
- `src/Economicon.Sim/WorldStateJson.cs` grew past the 400-line limit, so the entity and component writers
  moved into `WorldStateJson.Entities.cs` beside the existing `.Content.cs` and `.Series.cs` partials, and
  `Write` dispatches on the shape in one switch rather than six ifs (it was past the 50-line limit).
  `WorldTunables.cs` the same: its view writer is `WorldTunables.Inspector.cs`.
- `tests/Economicon.DevTools.Tests` now references `testmods/TestMod`, as the CLI tests do, because the
  acceptance is that a mod's own view appears in the inspector and no engine file may name the mod.
- `TheInspectorsOwnWidgets` in `InspectorTests` is 8 and not 6: the inspector has two listings more, and the
  bound is the inspector's own widget count, which is what says a frame laid out no widget per row.

**Follow-ups (not tasks).**
- A view's ID shares a namespace with store IDs, so `views` lists `engine:tunables` while typing that name
  alone opens the tunables store. `def/` and `metric/` already read that way; a reader who wants the view
  types `view/` before it.
- The profiler view (T7) and the plots (T6) are their own panels, not inspector views: a view is a listing of
  rows, and neither is.

## 2026-12-25, T6: plots of any metric series, several at once, filling as the run ticks on

**What this is.** The tools gained a plots panel: a field holding a `pack:name`, a Plot button and a Stop
button, and a grid of thirty-two line charts, each drawing one metric series of the running world. Every point
in them came out of a `metric/pack:name` state query answered at a tick boundary, so a plot shows exactly what
`econ inspect` answers for the same series. The inspector gained the listing a reader picks a series out of.

**What went in.**

- `metrics`, a new state query shape: the word on its own, as `views` and `ids` are, answering
  `{"samples":n,"metrics":[{"series":"pack:name"}]}` - every series the world's modules registered, in the
  order the instruments were created, with the history length said once because the sampler holds the same
  ticks for every series. `WorldStateJson.Write`'s switch moved into `WrittenOfNoOneStore` (it was past the
  50-line limit with a seventh shape in it).
- A chart series written in a layout file may leave its `binding` out: it then follows no view model property
  and holds whatever the game filled it with (A12). The load still checks every binding a file does write.
- `MetricPlots` holds the thirty-two plots and polls them in turn over the one state channel a host answers
  on: one query is outstanding at a time, so each frame the plots own the channel on asks one plot and the
  next plot is asked after it. A plot walks the whole history its series holds, a page of 128 samples at a
  time, then follows the newest page, appending through `ChartSeries.AppendIfNewer` so a page read again over
  a run that has not ticked appends nothing and no plot ever holds one tick twice.
- The inspector and the plots take turns in `ToolsView.ReadWhatTheStateChannelAnswered`: the inspector's click
  is remembered and asked first on the next frame nothing is outstanding, and a plot is asked only when no
  click is waiting. Before this the inspector asked the moment it was clicked, which with the plots polling
  would have been refused on nearly every frame ("the run has not answered the last query yet").
- The tools' panel grew from 1500 to 2120 logical pixels wide for the plots column beside the inspector, and
  the inspector's own listings were rebalanced to fit its seventh (the metric listing) in the same 680.

**Evidence.** `GREEN` on the fast check (build, fast tests, guard scan). The tests that fail if this breaks:

- `Write_EveryMetricSeriesOfAWorld_ListsThemWithHowLongAHistoryEachHolds` and
  `Write_ACallersOwnLimitOnTheMetricSeriesListing_WritesThatManyAndTheOneToAskNextFor`
  (`Economicon.Sim.Tests`): the whole answer against its text, and the paging.
- `ReasonItIsNotAQuery_*` for `metrics` and the round trip of it (`Economicon.Core.Tests`).
- `Build_ASeriesWrittenWithNoBinding_FollowsNoPropertyAndHoldsWhatTheGameFilledItWith`
  (`Economicon.UI.Tests`): a refresh in which every property moved appends nothing to such a series.
- `Plots_AskedToPlotASeriesTheWorldHolds_GainPointsAsTheRunTicksOn`,
  `Plots_WithEveryPlotTheScreenHoldsOnASeriesOfItsOwn_AllOfThemGainPoints` (thirty-two plots over one world,
  every one of them gaining points),
  `Plots_ReadingTheSamePageOverARunThatHasNotTicked_HoldNoTickTwice`,
  `Plots_OfASeriesWhoseOlderSamplesHaveMerged_DrawTheLeastAndGreatestOfEveryMergedPoint` (the plot reaches
  back into the merged point, holds its least and its greatest, and no point it holds is outside the range its
  value axis is laid out over),
  `Plots_AskedToStopPlottingASeries_LeaveItsChartEmptyAndFreeThePlotForAnother`,
  `Plots_AskedToPlotAModsOwnSeries_DrawItAsTheyDrawTheEnginesOwn`,
  `Plots_OfASeriesTheWorldDoesNotHold_LeaveTheRunAnsweringAndTheOtherPlotsFilling` and the three refusals
  (`Economicon.DevTools.Tests`): all driven by widget ID with no graphics.
- `Plots_WithEveryPlotOnShow_AllocatesNothingPerWarmedFrame`: 0 bytes over 200 frames with all thirty-two
  plots polling the run, after 40 warm-up frames. This is what holds the answer to a `Utf8JsonReader` over the
  bytes the channel holds and the query to one read once when the plot was added: parsing the answer into a
  `JsonDocument`, or building `metric/pack:name` from its text per frame, allocates.
- `Inspector_AskedWhichMetricsTheWorldHolds_NamesEveryRegisteredSeries` and
  `APlotAddedByWidgetId_ShowsTheSeriesChosenAndIsReadOffTheTreeAsItsOwnWidget`: the listing, and an agent
  reading a plot off the widget tree as JSON with its series count.

**Looked at, not only tested.** `econ content validate packs/economicon.devtools --json` reads `"ok":true`
with the thirty-two plot charts, the field and the two buttons declared, and with the new `plots`,
`plots-answer` and `inspector-metrics` bindings checked against the view model. The widget tree an agent reads
over the control API carries each plot as `engine:line-chart` with `"series":1` under its own
`economicon.devtools:plot-<n>` ID, and `economicon.devtools:plots-plotted` names which series each plot draws.

### Decision: how a plot's series is chosen, and how many plots a screen holds (T6, 2026-12-25)
**Options:** a series is chosen by typing its `pack:name` into one field, as the inspector's one field reaches
every store, entity and def; or a list widget of every series with a click per row, which the UI has no list
widget for and which would need a widget per series on a frame (the inspector's own rule is a frame lays out
its listings and never a widget per row, T4); or a plot per series, opened for all of them at once, which over
a world of hundreds of series is hundreds of charts.
**Sources:** the inspector's own entry field and listing widgets
(`packs/economicon.devtools/defs/inspector.json`), read in this session, and the frame-cost rule those were
built to (`work/m5-inspector-profiler/progress.md`, T4); the goal's own performance table, which names
"32 plots" as the shape the budget is written for; `ChartLoad` (`src/Economicon.Cli/ChartLoad.cs:230-246`),
the engine's own charts bench, which runs sixteen series on one chart.
**Chosen:** one field and two buttons, and thirty-two plots. The field is the same way in the inspector
already has, and the metric listing beside it is where the names come from, so nothing has to be clicked that
cannot be typed; the two together are five widgets whatever the world holds. Thirty-two is the number the
goal's budget is written for and twice what the engine's own charts bench draws at once; a pack that declares
fewer plot widgets has fewer, and adding past what it declared is refused saying so.

### Decision: how often a plot reads its series, and how much of it at a time (T6, 2026-12-25)
**Options:** every plot asks every frame, which a host refuses - it answers one query at a time (A6); each plot
asks in turn, one query a frame, walking the history a page at a time and then following its newest page; or
one query that answers every series at once, which would mean a new answer shape and, at thirty-two series
over a thousand-sample history, far past the 64 KB a host writes an answer into.
**Sources:** `GameHost.DefaultStateAnswerBytes` (`src/Economicon.Host/GameHost.Simulation.cs:15`), 64 KB, and
A6, both read in this session; and an experiment run here - a page of 128 merged samples comes to about 13 KB
of JSON, and thirty-two plots polling in turn over 200 warmed frames allocate 0 bytes
(`Plots_WithEveryPlotOnShow_AllocatesNothingPerWarmedFrame`).
**Chosen:** one plot a frame, in turn, 128 samples a page. It needs no new answer shape - a plot reads exactly
what `econ inspect metric/pack:name` reads - it stays inside the host's own answer buffer by a factor of five,
and every plot is read again every thirty-two answers however many are open, which at 144 frames a second is
well under a second. A plot's ring holds 8192 points, which is twice the history of a sampler of a thousand
samples, so nothing of such a history is dropped before it is drawn.

**Also changed, with reasons.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: `StateQueryShape.Metrics` and `StateQuery.MetricsForm`, the
  new shape and the text a reader writes it as. The shape was appended to the enum rather than put beside
  `Views`, so no existing value was renumbered; nothing was removed.
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `SeriesDef.Binding` reads `string?` and not `string!` - a
  series may now be written with none (A12). Nothing was removed.
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt`: `StateQueries.SamplesAPlotReads` and
  `ToolsScreen.MostPlots`, which are what a game or a test reads to know how much a plot asks for at a time
  and how many plots the screen holds. Nothing was removed.
- `docs/formats/state-query.md`: the `metrics` form, its answer and its refusal, beside the ten already there.
- `tests/Economicon.DevTools.Tests/ToolsOverTheControlApi.cs`: `PanelWidth` is 2140 and not 1520, because the
  tools' own panel is 2120 wide now that the plots sit beside the inspector.
- `Inspector` keeps its own last query and page rather than reading them off `StateQueries`: the plots ask the
  same channel between two clicks, so what the channel last carried is no answer to which page the inspector
  is showing. `Inspector.Ask` now records what a click wants and `AskWhatWasClicked` asks it on the next frame
  the channel is free; `ReadWhatTheInspectorWasAnswered` split into the read and `ShowWhatTheInspectorMoved`,
  so a click refused on the spot still says why on the frame it was clicked.

- `src/Economicon.Core/StateQuery.cs` and `src/Economicon.DevTools/MetricPlots.cs` each grew past the 400-line
  limit, so the shape readers moved into `StateQuery.Shapes.cs` and the answer reading into
  `MetricPlots.Answers.cs`, beside the files they were already partial siblings of in spirit.

**Follow-ups (not tasks).**
- A plot's chart has no label of its own: which series each plot draws is read off the listing beside the
  grid, by the plot's number. A title per chart would need a text widget per plot in the pack.
- A series a plot is drawing is still asked for even while the run is held, which costs one answer a frame
  for nothing. The plots could stand down while the time controls say the run is paused.
- The plots and the inspector share one channel, so a plot's poll and a developer's click take turns. A host
  that answered more than one query at a time would let both run without waiting.

## 2026-12-25, T7: the systems by module and the frame's passes, each with its times, in a profiler view

**What this is.** The tools gained a profiler panel: a Systems button with Back and Forward beside it, the
world's systems under the module that brought each with their latest, middle and worst tick, and under them
the passes of the frame being drawn with what recording each cost the frame thread. The systems came out of
`systems`, a new state query answered at a tick boundary, so the panel shows exactly what
`econ call world:query --query systems` answers; the frame's passes come off the host's own report, which
carries them on every frame with nothing switched on.

**What went in.**

- `PassReport.CpuTimeToRecord`: what beginning a pass, recording its draws and ending it cost the frame
  thread, filled by the renderer on every frame and printed in `FrameReport.ToJson` as
  `cpuTimeToRecordMilliseconds`. The renderer already read the clock three times a pass for the fence trace;
  the pass loop now carries the reading that ends one pass into the next, so every pass is timed in full for
  one extra clock reading a frame (the decision record below).
- `systems`, a new state query shape: the word on its own, as `ids`, `views` and `metrics` are, answering
  `{"total":n,"from":k,"ticksTimed":t,"modules":[{"module":"pack:name","systems":[{"system","phase","order",
  "latestNanoseconds","medianNanoseconds","worstNanoseconds"}]}]}`. The modules come in the order their first
  system runs and each module's systems in run order, worked out by walking the run order and never by
  grouping through a dictionary, so one world answers in one order on every machine. The times are the ones
  every world already keeps for every system of every tick (`World.GetSystemTime`): nothing is switched on and
  no clock is read to answer.
- `HostFrameReport.Passes`, the frame's passes with their times as a game or the tools read them, and
  `host:frame`, a control method answering the whole host frame report as JSON, so an agent reads the frame's
  passes as numbers rather than off a widget's text.
- `ProfilerPanel` in the tools: the systems listing, built when an answer arrives, and the frame's passes,
  written into a buffer of its own every frame and told to their widget as characters, exactly as the
  console's transcript is. It takes its turn on the one state channel after the inspector's click and before a
  plot's poll, so no tool loses a click to another being answered.
- The tools' panel grew from 2120 to 2540 logical pixels for the profiler column beside the plots, which
  leaves it inside the 2560 of a window at the size a game runs at.

**Evidence.** `GREEN` on the fast check (build, fast tests, guard scan), 208.4 s. The tests that fail if this
breaks:

- `EndFrame_AfterAFrameOfSprites_ReportsWhatEachPassCostTheFrameThreadToRecord` and the pass times in
  `ToJson_OfAFrameReport_...` (`Economicon.Render.Tests`): every pass timed, the drawing pass over zero, the
  passes inside the frame's own CPU time, and the JSON carrying each.
- `Write_EverySystemOfAWorld_GroupsThemUnderTheModuleThatBroughtEach`,
  `Write_EverySystemOfAWorld_SaysWhatItsLatestMiddleAndWorstTickCost`,
  `Write_ASystemWhoseTicksCostDifferentAmounts_SaysTheLatestTheMiddleAndTheLongestOfThem` (three ticks of 1,
  2 and 3 steps, so an answer that read one tick for all three numbers cannot pass - checked by breaking the
  middle to the first reading, which turns it red) and
  `Write_ACallersOwnLimitOnTheSystemListing_WritesThatManyAndTheOneToAskNextFor` (`Economicon.Sim.Tests`).
- `ReasonItIsNotAQuery_*` for `systems` and the round trip of it (`Economicon.Core.Tests`).
- `MethodsFor_Frame_AnswersEachPassOfTheFrameTheHostLastSubmittedWithWhatItCost` and the method list
  (`Economicon.RenderSmoke.Tests`): the control method, over a real host that drew a frame.
- `ProfilerTests` (`Economicon.DevTools.Tests`), all driven by widget ID with no graphics: the grouping, a
  mod's system under the mod (`testmod:cataloguing` under `testmod:catalogue`), each line's phase and three
  times, paging forward and back over a world of 203 systems, the frame's four passes in the order the frame
  runs them, and the panel read off the widget tree.
- `Profiler_WithTheSystemsOfTwoHundredOnShow_AllocatesNothingPerWarmedFrame`: 0 bytes over 200 frames after
  40 warm-up frames, with the systems of a 203-system world on show and the frame's passes rewritten every
  frame.

**Looked at, not only tested.** `econ serve scenarios/idle-mod.json` stepped and then asked
`econ call world:query --query systems`: the answer carries `engine:commands` with `engine:apply-commands`
under it and `idle:game` with its six systems, each with its own phase, order and three times (the mod's
`idle:trading` at 3,531,600 ns on the first tick and `idle:upgrading` at 5,100 ns on the sixth), and
`--from 1 --limit 2` answers two systems of one module with `next: 3`. `econ content validate
packs/economicon.devtools --json` reads `"ok":true` with the profiler's eleven new defs among its 118.

### Decision: where a frame pass's time comes from (T7, 2026-12-25)
**Options:**
- **The CPU time the pass cost the frame thread**, from the timestamps the renderer's pass loop already takes:
  always on, no device feature needed, and it answers "where did this frame's CPU go", which is the question a
  profiler screen beside the systems' tick times is read for. It says nothing about what the GPU then did with
  those commands.
- **GPU time per pass, from the backend's timestamp queries.** SDL's GPU API grew `SDL_GPUTimestampInfo` in
  3.6.0 - a timestamp buffer with a start and an end offset per render pass, with `SDL_GetGPUTimestampFrequency`
  beside it and the warning that a reader "must be prepared to handle the case where the timestamp queries
  return 0". The engine pins `ppy.SDL3-CS` 2026.1002.1, whose managed binding holds no such symbol (searched
  the assembly's strings in this session: no `Timestamp` entry point and no occlusion query either), so this
  would mean a package bump, a GPU buffer, a readback a frame or more later, and a path that answers 0 on
  hardware that does not support it. The goal's own scope puts GPU timing beyond what the frame report has
  out of this goal.
- **Profiler zones around each pass** (`Economicon.Core.Profiler`, which the host already opens its three
  frame stages in): no new field on the report, but a zone records nothing until a capture is switched on, so
  the time would not be "always on" as the task asks, and reading it back means walking a ring of records by
  name on the frame thread.

**Sources:** https://wiki.libsdl.org/SDL3/CategoryGPU and https://wiki.libsdl.org/SDL3/SDL_GPUTimestampInfo,
read in this session; the engine's pinned binding `ppy.SDL3-CS` 2026.1002.1 searched for those symbols in this
session (none); `src/Economicon.Render/Renderer.Frames.cs:272-307`, which already times the beginning and the
drawing of every pass for the fence trace; `src/Economicon.Host/FrameZones.cs` and
`src/Economicon.Core/Profiler.cs` for what a zone costs when nothing is capturing; and the measurement below.

**Measured:** one `Stopwatch.GetTimestamp()` costs 21.1 ns at the median on the owner's PC (17.7 ns at best,
232.5 ns at worst over 200 rounds of 100,000 readings each, Release, while the gate was running beside it;
the clock's frequency is 10 MHz). The pass loop read the clock 12 times a frame before this change (three a
pass over four passes) and reads it 13 times now: carrying the reading that ends one pass into the next
leaves one extra reading a frame, about 21 ns against a 6,900,000 ns frame, which is 0.0003% of the budget.
A scratch program under `tmp/` ran the measurement and was deleted after it.

**Chosen:** the CPU time the pass cost the frame thread, from the loop's own timestamps. It is the only one of
the three that is always on without a device feature or a capture switch, it costs the frame one clock reading
a frame, and it answers the question the screen is for. GPU time per pass stays a follow-up for when the
engine takes an SDL that has it: the field is named `CpuTimeToRecord`, so a GPU time can be added beside it
without any reader having to guess which one it was reading.

**Also changed, with reasons.**
- `src/Economicon.Render/PublicAPI.Unshipped.txt`: `PassReport.CpuTimeToRecord`, the pass's own time. Nothing
  was removed; the record's positional constructor is unchanged, so every existing caller still compiles.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: `StateQueryShape.Systems` and `StateQuery.SystemsForm`,
  appended to the enum rather than put beside `Views`, so no existing value was renumbered.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: `HostFrameReport.Passes`, which is how a game or the tools
  read the frame's passes without the renderer's report.
- `tests/Economicon.DevTools.Tests/ToolsOverTheControlApi.cs`: `PanelWidth` is 2560 and not 2140, because the
  tools' own panel is 2540 wide now that the profiler sits beside the plots.
- `docs/formats/state-query.md`: the `systems` form, its answer, its refusal and what the three times mean,
  beside the twelve already there.
- `StateQueries` gained an internal `Frames`, the host's own frame report, because it is the tools' one handle
  on the host they are open over: a game composes the tools with these queries and with nothing else of its run.

**Follow-ups (not tasks).**
- A pass's GPU time is not in the report. SDL 3.6.0 has the per-pass timestamps for it; the engine's pinned
  binding does not, and the goal puts GPU timing out of scope.
- The profiler's systems listing refreshes on a click rather than following the run (A14). A poll of its own,
  taking turns with the plots, would show the times moving.
- A world's `TimedTickCapacity` is what the three times are over, and a scenario run sets it to 1, where the
  middle and the worst are the latest. A host that wanted a longer window would raise it at world build.

## 2026-12-25, T8: a frame over its budget keeps the zones it was in, and a shipped build keeps none

**What this is.** A development build now watches its own frames. A frame whose own CPU work goes over the
budget keeps the profiler zones it was in, and the tools' profiler lists them under the frame's passes: the
frame, what it cost, what it waited for the GPU, and each zone with where in the frame it fell and what it
took. The same hitches come back as JSON from `econ call host:frame`, so an agent reads what the panel shows.
A build with zones switched off opens no zone and carries none of the names, and shows system timing alone.

**What went in.**

- `EconomiconZones` in `quality/Economicon.props`, on by default, defining `ECONOMICON_ZONES`. The host's
  three frame zones and the names it opens them under (`FrameZones`, now internal) live behind that symbol,
  in `GameHost.Zones.cs`, which is the one place the frame path opens a zone. A game's own zones go out of
  its shipped build under the same symbol. (A15, A16.)
- `CapturedHitches`, `Hitch` and `HitchZone` in `Economicon.Host`, armed by
  `GameHost.CaptureHitchesOver(budget)`: 16 frames held in full, 64 zones each, every array taken once when
  the capture is armed. A frame under the budget costs one comparison and allocates nothing. The hitch holds
  the frame's own work with the block on a frame in flight taken out, and reports that block beside it
  (A17).
- `HostFrameReport.Hitches` and `"hitches"` in `HostFrameReport.ToJson`, so `host:frame` - the control method
  the host already answers - carries them with no new method to find.
- `ProfilerPanel` gained the hitch state line and the listing, built only when a hitch is captured or the
  count over the budget moves. `ToolsScreen.Refresh` reads them first, before the answers, because reading
  the answers is also what writes what the profiler shows into its values.
- The sample arms a capture at 13.9 ms where zones are compiled in, which is the "no frame over" half of the
  goal's budget: a developer running it gets hitch capture with no switch to find.

**Evidence.** `GREEN` on the fast check (build, fast tests, guard scan), 112.7 s. The slow tests this task
added, run here: `ZonesCompiledOutTests` (2 cases, 36 s) and `SampleSceneControlTests` (11 tests, 40 s). The
tests that fail if this breaks:

- `Build_OfTheHost_HoldsTheFramesZoneNamesOnlyWhereZonesAreCompiledIn` (`Economicon.Quality.Tests`, slow):
  builds `Economicon.Host` twice, once with `EconomiconZones=false`, into an artifacts path of its own, and
  reads the built assembly's bytes for `frame:pump`, `frame:views` and `frame:submit`. They are in the one
  build and in neither place of the other.
- `NextFrame_OverTheHitchBudget_KeepsTheZonesTheFrameWasIn`,
  `NextFrame_UnderTheHitchBudget_CapturesNothing`,
  `NextFrame_PastTheHitchesKeptInFull_CountsTheRestAndHoldsNoMoreZones`,
  `NextFrame_AfterTheHitchBeforeIt_KeepsOnlyItsOwnZones` (which fails if the capture does not move its own
  zone count on every frame, because the profiler counts from the start of the run),
  `FrameClosed_WithAFrameThatBlockedOnAFrameInFlight_JudgesItsOwnWorkAlone` (three cases),
  `ToJson_OfAFrameReportWithACapturedHitch_SaysTheHitchWithItsZones`,
  `ToJson_OfAFrameReportWithNoCaptureArmed_SaysThereAreNoHitches`,
  `CaptureHitchesOver_OnAHostWithNoProfiler_SaysWhatIsMissing` (`Economicon.Host.Tests`).
- `NextFrame_WithACaptureArmedAndNoFrameOverBudget_AllocatesNothing` (`Economicon.Host.Tests`): 0 bytes over
  128 frames after 16 warm-up frames, with a capture armed.
- `Profiler_AfterFramesOverTheHitchBudget_ListsEachOfThemWithTheZonesItWasIn`,
  `Profiler_WithNoHitchCaptureArmed_SaysSoRatherThanShowingAnEmptyList`,
  `TheProfilerReadOffTheTree_CarriesTheSystemsTheFramesPassesAndTheHitches`,
  `Profiler_WithAHitchCaptureArmedAndNoFrameOverIt_AllocatesNothingPerWarmedFrame` (0 bytes over 200 frames
  after 40 warm-up frames, with a capture armed and the systems of a 203-system world on show)
  (`Economicon.DevTools.Tests`), all driven by widget ID with no graphics.
- `ControlledRun_OfADevelopmentBuild_AnswersTheHitchCaptureItArmedWithTheFrame`
  (`SampleScene.Control.Tests`, slow): the sample's own program, served, answers `host:frame` with the
  capture it armed.

**Looked at, not only tested.** The sample run with `--control` and `--open-the-tools`, read with
`econ call host:frame`. Before the block on a frame in flight came out of the judgement it reported 93 of its
first 96 frames over the 13.9 ms budget, nearly all of it that block; after, 4 hitches in 143 frames, the
cold start-up ones. Frame 1: 102.4 ms of work, zones `frame:pump` 8.8 ms, `frame:views` 26.6 ms,
`frame:submit` 66.9 ms. Frame 7: 47.7 ms of work and 218.5 ms waited for the GPU, with the views zone at
234.4 ms, which is the wait sitting inside that zone. A screenshot of the window showed the tools drawing
over the scene; the profiler column itself is off a 512-pixel window, and what it lays out is read off the
widget tree by the tests above.

### Decision: what a hitch is judged on, and what it costs a frame to watch (T8, 2026-12-25)
**Options:**
- **The whole host frame, wall clock.** Simple and needs nothing of the renderer. Measured on the sample: 93
  of the first 96 frames over a 13.9 ms budget, because the frame blocks at its start waiting for the oldest
  frame in flight and that block is hundreds of milliseconds in a paced run. A capture that calls almost
  every frame a hitch says nothing.
- **The frame's own CPU work, with that block taken out.** What the engine's own frame report says a run
  judging CPU work should do (`src/Economicon.Render/FrameReport.cs:44-50`: "A run that judges the CPU frame
  rather than the GPU-inclusive interval takes this out of it, so a slow driver cannot read as slow CPU
  work"). Measured on the same sample: 4 hitches in 143 frames, the cold start-up ones.
- **The GPU-inclusive completed interval**, as the measuring pass's own capture uses
  (`src/Economicon.Cli/FrameHitches.cs`). It answers "was this frame late", but a completion is observed
  frames after the CPU moved on, so the zones have to be copied into a slot per frame in flight and held
  until their own completion arrives. The tools' question is where the frame's CPU time went, and the zones
  are CPU zones.

**Sources:** `src/Economicon.Render/FrameReport.cs:44-50` and `src/Economicon.Cli/FrameHitches.cs:10-20`,
both read in this session; the sample's own `host:frame` answers above, before and after.

**Measured (what watching costs a frame).** On the owner's PC, Release, 200 rounds of 100,000 operations
each, with nothing else of the gate running: one `Stopwatch.GetElapsedTime` 22 ns (21 best, 25 worst), one
`Profiler.ZonesClosedOn` 2 ns, one zone opened and closed while not capturing 1 ns, one zone opened and
closed while capturing 42 ns. An armed capture therefore costs a frame about 24 ns for the check itself (the
frame's elapsed reading and the zone count) and about 123 ns for the three frame zones now recording rather
than checking: about 147 ns against a 6,900,000 ns frame, which is 0.002 % of the budget. A scratch program
under `tmp/` ran the measurement and was deleted after it.

**Chosen:** the frame's own CPU work, with the block on a frame in flight taken out and reported beside the
hitch so nothing is hidden. It is the only one of the three that both answers the tools' question and leaves
a paced run readable, and the engine already judges CPU work that way everywhere else.

**Also changed, with reasons.**
- `quality/Economicon.props`: `EconomiconZones`, which defines `ECONOMICON_ZONES`. This is how a shipped
  build loses its zones, and it has to reach a game's own projects, not only the engine's.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: `CapturedHitches`, `Hitch`, `HitchZone`,
  `GameHost.Hitches`, `GameHost.CaptureHitchesOver` and `HostFrameReport.Hitches` added; the four
  `FrameZones` lines removed, because the names are internal now and a shipped build holds none of them
  (A16). Nothing else was removed.
- `tests/Economicon.DevTools.Tests/WorldUnderTheTools.cs`: the fixture host gets a profiler of its own. The
  world's profiler is the simulation's; a host records the stages of a frame in the frame thread's.
- `src/Economicon.Cli/FrameHitches.cs` and `FrameZoneReport.cs`: two doc references to `FrameZones` are
  plain text now rather than links, because the type is internal to another assembly.
- `samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`: the hitch budget is a constant and not a static
  field, because a presentation assembly may hold no static field of its own
  (`PresentationArchitectureTests`).

**Follow-ups (not tasks).**
- A hitch holds the frame thread's zones alone. A view that opened zones inside a parallel call would have
  them on other threads, which the capture does not read; the host's profiler is made for one thread today.
- The capture keeps the first 16 hitches of a run and then only counts. A run that wants the latest ones
  would need a ring, which moves what a reader is looking at while frames draw.
- A frame that threw is not judged, so a crashing frame is not a hitch. The run is ending anyway.

## 2026-12-25 - T9: a mod's own panel in the tools, and a warmed frame with every tool open at nothing

**What changed.**
- `src/Economicon.UI/ScreenLibrary.cs`: `Types`, the widget kinds a library reads its screens against, is
  public now. A widget carries the kind its load resolved against that registry, so a tree a screen is opened
  into has to be built over the very same registry.
- `src/Economicon.DevTools/ToolsScreen.cs`: the tools' widget tree is built over `screens.Types` rather than
  over the engine's kinds alone. This is what lets a mod's own widget kind live in the tools' screen; before
  it, opening a screen holding one threw `kind ('14') must be less than '14'`.
- `testmods/packs/testpack-devtools-mod-panel/` (new): the stand-in mod's own panel. It declares a column, a
  heading and a warmth bar on the tools' own screen, narrows the tool it sits beside with a patch to make
  room, and writes the bar under the def type the mod's own assembly declares. Data only; the code it names
  is the widget kind and def type `TestMod.Presentation` already registers through the engine's public
  registries (`WidgetTypes.Register`, `DefTypeRegistry.Add`).
- `testmods/packs/testpack-devtools-restyle-mod/`: three more patch files, one per tool, so the data mod now
  rewords the inspector's, the plots' and the profiler's headings as it already reworded the console's.
- Test fixtures: `LoadedTools.ReadWith` and `ToolsOverTheControlApi.OpenWith` take a load's widget kinds and
  one more def-type module, which is what a game's program hands in for any mod.
  `ToolsDrivenByWidgetId` (new) holds the six UI control methods over a tools screen; `ToolsOverTheControlApi`
  was rewritten onto it and `WorldUnderTheTools` gained the same surface (`AskByWidgetId`), so the inspector,
  the plots and the profiler are driven by widget ID over a real world.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 158.0s` (build 12.6s, fast tests 132.4s,
guard scan 12.6s). New and reworked tests, all in `Economicon.DevTools.Tests` unless said otherwise:
- `TheTools_WithTheModsOwnPackLoaded_HoldItsPanelBesideTheirOwnToolsWithItsOwnWidgetKind`: the panel, its
  heading and its warmth bar are in the tree under the mod's own IDs, beside the engine's profiler column,
  the bar's kind is `testmod:warmth-bar` and its `warmest` is the 20 the mod's pack wrote.
- `TheModsOwnWidget_ClickedByWidgetId_AnswersTheClickAndShowsTheWarmthItTookFromIt`: a click by widget ID is
  answered by the mod's own kind and the warmth it left is read off the tree.
- `TheTools_OverAWorldTheModRegisteredInto_ShowItsStoreMetricViewAndSystemInOneRun`: one run of the tools
  shows `testmod:stock`, `testmod:crates`, `testmod:catalogue` with its title, and `testmod:delivery` under
  `testmod:stockroom`.
- `TheThreeTools_DrivenByWidgetIdWithNoGraphics_ShowAStoresPageAPlotsPointsAndTheSystems`: one test types,
  clicks and reads over the control methods and finds eleven widgets of the three tools in the tree by ID,
  with the store's page, the plot's points and the systems in them.
- `AFrameWithEveryToolOpen_AfterItIsWarm_AllocatesNothingOnEitherThreadOfTheFrame`: 0 bytes on the frame
  thread over 200 frames after 40 warm-up frames, with the inspector on the second page of a 1,000,000-row
  store, 32 plots filling and the profiler listing the systems of a world of 200.
- `TheTree_WithTheDataModLoaded_ShowsEachToolsHeadingTheModReworded` and
  `Open_WithTheDataModLoaded_DrawsEachToolsHeadingInTheInkTheModPatchedIntoTheTheme`: four cases each, one
  per tool, both the mod's wording and ink and the tools' own.
- `ContentValidateLayoutPackTests` (`Economicon.Cli.Tests`), `CommittedPackTests` and `TestPackNamesTests`
  (`Economicon.Quality.Tests`): the new pack is in each list those tests hold against disk.
- `dotnet test tests/SampleScene.Control.Tests --filter "FullyQualifiedName~Tools"`: `Passed! 5`, so the
  sample's own program still opens the tools over the tree built the new way.

**Looked at, not only tested.**
- `econ content validate packs/economicon.devtools testmods/packs/testpack-devtools-mod-panel --json`: exit
  1 with one fault, `unknown-def-type` on `defs/panel.json` line 21 naming `testmod:warmth-bar-widget` - the
  right answer for a tool that runs no game and so loads no mod code, the same as the mod's own screen pack
  gets. The load order shows `testmod.devtools` with reason `follows-dependency`, following
  `economicon.devtools`.
- The panel read off the tools' own tree: `testmod.devtools:panel` at x 2360, 200 by 680, holding
  `testmod.devtools:heading` ("Workshop floor") and `testmod.devtools:warmth`, kind `testmod:warmth-bar`,
  state `{"warmth":0,"warmest":20}` - to the right of the engine's four tools, which end at 2360 because the
  mod's own patch narrowed the console strip from 880 to 680.

### Decision: how a mod's presentation side adds a panel to the tools (T9, 2026-12-25)
**Options:**
- **A call of the tools' own**, where a mod hands in a panel and something to refresh it every frame. One
  caller, a new per-frame seam to hold at zero bytes, and an engine type that has to know what a panel is.
  The code-quality rule bans an extension point with one caller, and the moddability rule says moddability
  comes from the registries that already exist rather than from new hooks.
- **The path every other screen part takes**: the mod declares its panel in its own pack, on the tools' own
  screen, under a widget kind and a def type it registers through the engine's public registries, and the
  game's program hands those registries to the load as it does for any mod. The tools' own screen is already
  data of `economicon.devtools` and a widget is a def that names its screen and its holder
  (`packs/economicon.devtools/defs/tools.json`), so a mod needs nothing new to reach it - except that the
  tools built their tree over the engine's kinds alone.

**Sources:** `.claude/rules/moddability.md` (*Not a licence for hooks*), `.claude/rules/code-quality.md`
(*Write less*), and the engine's own code read in this session: `src/Economicon.UI/ScreenLibrary.cs:88-170`
(a widget is added to the tree under the kind its load resolved) and `src/Economicon.UI/WidgetTree.cs:131-153`
(a tree resolves a kind through the registry it was built over). The experiment that settled it: the mod's
pack loaded against a tools screen whose tree held the engine's kinds alone threw
`ArgumentOutOfRangeException: kind ('14') must be less than '14'`, and the one-line change made the panel
appear and answer clicks.

**Chosen:** the second, with the one-line fix. It is additive on the engine (one public property), it fixes a
fault rather than working around one, and it leaves the first option open to be added later without taking it
away.

**Also changed, with reasons.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `ScreenLibrary.Types` added, nothing removed. It is what a
  caller needs to build a tree a screen of that library can be opened into.
- `tests/Economicon.DevTools.Tests/Economicon.DevTools.Tests.csproj`: a reference to
  `testmods/TestMod.Presentation`, whose widget kinds the mod's panel is built of. The project already
  referenced the mod's simulation side for the same reason; the engine's own `src/` names neither.
- Four tests of `RestyledToolsTests` show under "Notes for review" as removed or renamed. They were merged
  into the two `[TestCase]`-driven tests above, one case per tool: the tests rule asks for a case on an
  existing test before a near-duplicate, and the task is exactly that every tool is restyled the way the
  console is. Nothing they asserted was dropped - each of the four assertions is now a case of four.

**Follow-ups (not tasks).**
- `src/Economicon.Cli/ScreenOpenUnderLoad.cs:125-126` builds its screen library and its tree over two
  separate `WidgetTypes`. Both hold the engine's kinds in the same order, so the indices match today and the
  benchmark loads no mod; it is the same foot-gun the tools had, and `new WidgetTree(_screens.Types)` would
  close it.
- A page of a metric series costs the thread that writes it 4,560 bytes (A19). Making a state answer cost
  nothing means writing the JSON without the per-answer objects the writer takes.
- The mod's panel makes room for itself by patching the width of the tool beside it, because the tools' own
  four fill their strip. A screen that let a panel be added without a patch would need the strip to lay its
  children out by share rather than by pixels.

## Adversary round 1 (2026-12-25): FIX FIRST, two findings that block

Reviewed commit `ecaf726b` against merge base `eec2268e`. The reviewer re-ran the fast gate in its own
worktree (GREEN in 302.7s, the same 13 notes) and the slow tests of `tests/Economicon.Quality.Tests` in
Release (`327 tests, green`). In this worktree `pwsh -NoProfile -File scripts/check.ps1` was GREEN in 128.4s
and `check.ps1 -Full` GREEN in 1,021.2s (the goal changed what the card draws, so the full gate ran here too).

**Verdict:** FIX FIRST. Two findings block; three more became tasks or follow-ups as below.

### Findings that block (now T11 and T12)

1. **A click on the inspector or the profiler is thrown away while the plots poll** (bug).
   `src/Economicon.DevTools/ToolsView.Plots.cs:75`, with `Inspector.cs:121` and `ProfilerPanel.cs:127`. The ask
   block in `ReadWhatTheStateChannelAnswered` calls `AskWhatWasClicked()` on both panels without checking that
   the one state channel is free, and both panels clear the remembered click (`_wanted = null`,
   `_wantedFrom = null`) *before* asking. When `StateQueries.Ask` refuses with "The run has not answered the
   last query yet.", the click is gone: the panel shows the refusal and nothing re-asks. The comment on that
   block promises the opposite ("neither tool loses a click to the other being answered"), and A6 promises the
   refusal says which limit was reached "instead of dropping a query". Measured by the reviewer's probe with 32
   plots polling: inspector clicks dropped 12, 7 and 5 of 40 over three runs; profiler clicks 1 of 40. With the
   ask block guarded on `!queries.Waiting` in the reviewer's worktree: 0 of 40. The goal's own use reaches this
   - *Done when* asks for every tool open at once, and the performance scenario is exactly that - and
   `EveryToolOpenAllocationTests` works around it by clicking both panels *before* adding any plot.
   A second defect in the same path: `StateQueries.Refusal` (StateQueries.cs:157) is cleared only by a
   successful `Ask`, never by a successful read, so one tool's refusal is read by another as its own;
   `MetricPlots.ReadWhatTheRunAnswered` then drops its outstanding query (`_waitingOn = NoPlot`) while
   `_asked` stays true. The reviewer could not force the resulting stall, so only the dropped click is proven.

2. **Nothing in the repo tests that a merged point keeps the greatest and not the latest** (untested).
   `src/Economicon.Core/MergedValues.cs:36`. Every sampler test feeds a rising stream, where the greatest of a
   span is also the last value folded. Mutating `_openGreatest = long.Max(_openGreatest, greatest)` to
   `_openGreatest = greatest` leaves `dotnet test tests/Economicon.Core.Tests --filter MetricSampler` at
   `Passed! 62` and the whole fast gate green. The symmetric mutation on `least` is caught (4 failures in
   Core.Tests, 2 in Sim.Tests), so the gap is one-sided. The first *Done when* item names the maximum, and A11
   draws a merged point as its two extremes, so this is behaviour the goal depends on.

### Third task taken from a risk the reviewer raised (now T13)

**`tradegame-game`'s gate was never run against this branch.** It is the one *Done when* item with no evidence
anywhere in progress.md, and this goal changes `quality/Economicon.props`, a file `quality/` shares with game
repos. CI covers the three systems on the pull request; the game repo's gate is ours to run, the way earlier
engine goals did (`work/build-modes/progress.md` builds `../tradegame-game` with `-p:EngineRoot=<worktree>`).

### Findings recorded as follow-ups, not tasks (nothing in the repo reaches them)

- A series whose instrument is created *after* sampling began gets a merged point that disagrees with itself:
  ten samples of 100 from tick 6 give `least 100 greatest 100 average 50`, because `GetSampleAt` divides by
  `SamplesPerPoint(level)` rather than by how many samples were folded. Every `CreateCounter`/`CreateGauge` in
  `src`, `samples` and `testmods` runs in `Register` at world build, so nothing reaches it. This corrects the
  earlier follow-up under T1, which predicted zeros: the average is wrong, not empty.
- `ProfilerPanel.ReadTheFramesPasses` sizes its buffer as `(int)RenderPass.Ui + 1` lines of 32 chars and writes
  `'\n'` after every pass but `RenderPass.Ui`. A pass added after `Ui` in the enum overflows it.
- A mod's inspector view runs on the simulation thread between two ticks. `InspectorRows.Add` bounds a runaway
  `Add` at 4,096 rows, but a view that loops without adding blocks the simulation with no timeout.
- The tools' panel is now 2,540 logical pixels wide (A9, T6 and T7 each widened it). At 2,560 it fits by 20px;
  at 1,920 wide or any scaling above 1 the profiler column and a mod's panel lay out off-screen. Still
  reachable by widget ID, so tests and agents are unaffected.
- `ToolsScreen.MostPlots` is a compile-time 32: a pack may declare fewer plots, never more.
- `SystemsGroupedByModule` is O(n^2) over the system count and allocates two arrays per `systems` answer.
  Nothing at 200 systems on a click; a world of thousands answered per frame would feel it.
- Swapping which end of a merged span carries the least and which the greatest survives the whole suite. A11
  says the order is arbitrary either way, so nothing pins it; left as is.
- A shipped build still carries `Economicon.Persistence`'s `SaveZones` names and `World.Tick` opens a zone per
  system. Both predate this goal and the acceptance (the profiler shows system timing only) holds.
- Nothing in `docs/` tells a game how to turn `EconomiconZones` off for the build it ships - only the comment
  in `quality/Economicon.props` and two XML doc paragraphs.

### What the reviewer probed and could not break

Zero bytes on the frame thread over 600 ticks with every tool open and 32 plots holding ~228 points each (40
warm-up + 200 measured frames, Release): 0 bytes, frame median 0.070 ms, p99 0.411 ms, max 0.525 ms. History
walk invariants over capacities 1, 3, 7, 8, 10, 64 and 1,000 up to 123,456 samples: spans ordered,
non-overlapping, `least <= average <= greatest`, each the exact least, greatest and average of the ticks it
covers. `Int128` bound: 1,000 samples of `long.MaxValue` merge to level 3 without overflow, and a tick sum
that overflows a `long` throws rather than wrapping. Visibility: `econ help --json` lists all thirteen query
forms, and a served world answered `metrics`, `systems` and `metric/idle:coins` with its merged point after
2,500 ticks; `--limit 100000` refused with the 1-to-1000 bound. Moddability: a data pack that `remove`s
`economicon.devtools:profiler-systems` and `economicon.devtools:plot-32` validates with no faults, and
`grep -rni testmod src/ packs/` finds nothing. All thirteen guard-scan notes check out, including the four
merged `RestyledToolsTests` and A16's four removed `FrameZones` API lines.

## 2026-12-25, T11: a click on the inspector or the profiler waits its turn over the one state channel

**What changed.** The tools share one state channel and a plot asks it again on every frame, so a click
landed on a busy channel far more often than not and was thrown away: `Inspector.AskWhatWasClicked` and
`ProfilerPanel.AskWhatWasClicked` cleared the click they were holding and then asked, and the ask was refused
with "The run has not answered the last query yet." Both now check the channel first and keep the click where
it is, so it goes out on the first frame the channel is free (`Inspector.cs:122`, `ProfilerPanel.cs:127`).
Three further holes in the same path, all in how a refusal travels:

- `StateQueries.ReadWhatTheRunAnswered` left `Refusal` standing after an answer arrived; only a later
  successful `Ask` cleared it. An answer now takes the reason with it (`StateQueries.cs:194`).
- `MetricPlots.ReadWhatTheRunAnswered` read any refusal as the answer to its own ask and gave up its
  outstanding query (`_waitingOn = NoPlot`) while the channel still said one was asked, leaving an answer on
  the channel that the inspector then read as its own. A refusal with the query still outstanding is somebody
  else's and is now ignored (`MetricPlots.cs:197`).
- `ProfilerPanel.ReadWhatTheRunAnswered` had the same defect (`Waiting = false` on another ask's refusal) and
  got the same guard (`ProfilerPanel.cs:167`).

`Inspector.cs` went over the 400-line limit with the guard in it, so the answer reading moved to
`Inspector.Answers.cs`, the split `MetricPlots`/`MetricPlots.Answers.cs` already uses: the first file holds
the state, the asking and the reading, the second which listing a shape lands in and how each line is
written. No behaviour changed in the move.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 158.4s` (build 10.6s, fast tests 141.9s,
guard scan 5.8s), no new notes for review. The new fixture is
`tests/Economicon.DevTools.Tests/ClicksWhileThePlotsPollTests.cs`, seven tests, each about a second:

| Test | Reverting | Result |
|------|-----------|--------|
| `AClickOnTheInspector_WithAQueryStillInFlight_...` | the guard in `Inspector.AskWhatWasClicked` | red 3 of 3 runs |
| `AClickOnTheProfiler_WithAQueryStillInFlight_...` | the guard in `ProfilerPanel.AskWhatWasClicked` | red 3 of 3 runs |
| `AnAnswerTheRunWrote_AfterAnAskTheBusyChannelTurnedAway_TakesThatRefusalWithIt` | `Refusal = null` on a read | red 5 of 5 runs |
| `APlotsQueryStillInFlight_WithARefusalLeftOnTheChannel_IsKeptRatherThanGivenUp` | `|| _queries.Waiting` in `MetricPlots` | red 5 of 5 runs |
| `TheProfilersQueryStillInFlight_WithARefusalLeftOnTheChannel_IsKeptRatherThanGivenUp` | the same in `ProfilerPanel` | red 3 of 3 runs |
| `ClickingOnThroughTheInspector_WithEveryPlotPollingTheRun_AnswersEveryClick` | 40 clicks with 32 plots polling | green; see below |
| `ClickingOnThroughTheProfiler_WithEveryPlotPollingTheRun_AnswersEveryClick` | 40 clicks with 32 plots polling | green; red under the panel mutation |

`EveryToolOpenAllocationTests` now adds the 32 plots **first** and clicks the inspector and the profiler
afterwards, which is what the acceptance asked for and what a developer actually does; the warmed frame still
allocates 0 bytes on the thread that draws it.

**What I looked at.** The tools driven over the control API by widget ID (`ui:click` on
`economicon.devtools:inspector-open`, `inspector-forward` and `profiler-systems-button` with 32 plots
polling): every click answered `"refusal":"none"`, the inspector page went to
`testinspect:ledger: 0 to 15 of 1000000, next 16` with its sixteen rows behind their row numbers, and plots 1
and 32 held 10 points each. With 32 plots open a click takes several frames to get its turn (one plot
answer's round trip), which is the waiting the fix is for; nothing is dropped.

### Decision: how a test makes the one state channel busy on purpose (T11, 2026-12-25)
**Options:** (a) click many times with 32 plots polling and count the clicks that show the busy refusal -
what the reviewer did, and what the first *Done when* use is, but it is a race: of 40 inspector clicks this PC
dropped 0 where the reviewer's dropped 12, 7 and 5, so the test is green on the broken code here. (b) hold the
run inside the fixture's own state writer until the test lets it go, so a query is provably in flight while
the click lands. (c) reach into `MetricPlots`/`Inspector` private state from the test.
**Sources:** the experiment: five runs of each test with each fix reverted one at a time (table above). (a)
alone caught two of the five mutations; (b) catches each of them 3 to 5 runs out of 3 to 5. (c) is barred by
.claude/rules/tests.md, which tests observable behaviour through the public surface.
**Chosen:** (b) for the five tests that pin the mechanism, with (a) kept as the two tests over the goal's own
use. The hold is a `ManualResetEventSlim` the fixture's `writeState` waits on, read and not waited on while it
is set so the allocation tests still count zero on that thread. Waits are bounded in milliseconds, not in
frames: a frame of the tools costs microseconds while the thread that answers wakes in its own time, and the
frame-bounded first version was green 1 run in 5 on broken code for exactly that reason.

**Follow-ups noticed.**
- `Inspector.ReadWhatTheRunAnswered` still shows another ask's refusal as its own page for a frame. It gives
  nothing up (it has no flag of its own to clear) and recovers on the next read, so this is wording on screen
  for one frame, not a lost query.
- `tests/Economicon.Host.Tests` `AskingAndReadingAStateQueryEveryFrameAllocatesNothingOnTheFrameThread` timed
  out once ("The simulation answered no query in a thousand frames") on a run where other programs used 82%
  of this PC, and passed 3 of 3 immediately after and in the following whole gate. It bounds the wait in
  frames rather than in time, which is the same trap the decision above records; worth bounding in time.

## 2026-12-25, T12: a merged point keeps the greatest of its whole span, and a test says so

The reviewer's second finding: nothing was red when `MergedValues.Fold` kept the latest sample as the point's
greatest instead of the greatest of the span. Two tests now fix it, and the hole turned out to be wider than
the mutation itself.

- `MetricSamplerTests.EndTick_AsManySamplesAsALevelMergesAndFalling_KeepsTheGreatestOfTheSpanAndNotItsLastSample`
  samples ten values falling from 10 to 1 and fixes the whole point: first tick 1, last tick 10, least 1,
  greatest 10, average 5. Every merged-point case before it ended on a sample at or above the rest of its
  span (`[3, 9, 1, 4, 4, 4, 4, 4, 4, 13]`, or values counting up), so the latest sample *was* the greatest and
  the mutation changed nothing. The symmetric mutation on least was already caught, since those streams do not
  end on their least.
- `PlotsTests.Plots_OfASeriesWhoseOlderSamplesHaveMerged_DrawItsLeastAndGreatestAtTheTicksOfTheirSpan`
  (renamed from `...DrawTheLeastAndGreatestOfEveryMergedPoint`, which named what it did not check) now pins the
  merged point the plot draws as exactly `(0, 1)` and `(9, 5)`: the least at the tick the span opened on and
  the greatest of that whole span at the tick it closed on, instead of asking whether 1 and 5 appear anywhere
  among the points.

**The wider hole.** The old test added the plot *before* the ticks ran, so the plot followed the samples as
they arrived and ended up holding every tick: `(0,1) (1,2) (2,3) ... (25,1)`, 26 raw points and not one merged
point. `AppendIfNewer` then dropped the merged point of ticks 0 to 9 when it finally reached the history,
because the plot already held ticks 0 to 9 one by one. Its "reaches back past the samples the ring still
holds" assertion passed on those raw points, so the merged drawing the test is named for was never exercised.
The test now runs the ticks first and adds the plot afterwards, which is a developer opening the tools on a
run already going; the plot then reads `(0,1) (9,5) (18,4) (19,5) ... (25,1)` - the merged point of ticks 0 to
9, then the eight samples the ring still holds, A4's skip of the merged point of ticks 10 to 19 visible in the
gap.

`CountingModule` now counts *down* over its five-tick cycle (`TicksOfTheCycle - tick % TicksOfTheCycle`)
rather than up. A span of ten ticks is two whole cycles, so a rising cycle always closed on its greatest and
no plots test could have caught the mutation whatever it asserted. Falling, the span closes on its least (1)
while its greatest (5) is a sample only the merge kept. Chose this over shortening the cycle to four ticks (a
span would then close mid-cycle): falling is what the acceptance asks for, and it reads as one plain rule.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 199.7s` (build, fast tests 185.6s, guard
scan 7.4s), with `PlotsTests` 12 of 12 green. With `_openGreatest = long.Max(_openGreatest, greatest)` changed
to `_openGreatest = greatest` in `src/Economicon.Core/MergedValues.cs`, the same gate is `RED in 377.1s` and
exactly those two tests fail (`Expected: MergedSample { ... Greatest = 10 ... } But was: ... Greatest = 1`, and
`Expected: (9, 5.0d) But was: (9, 1.0d)`); the mutation was then reverted. No new "Notes for review" line: the
renamed plots test was itself added on this branch, so the guard scan sees no test removed against `main`.

**What I looked at.** The points each plot actually holds, read off the chart series the tools draw through
(the three point lists above). `econ serve scenarios/idle-mod.json` run to tick 600 answers
`world:query --query metric/idle:coins` with `"total":1, "samples":[{"tick":599,"value":23317}]`: a served
world's sampler is `TheLatestTickAlone` (`ScenarioRun.cs:24`), so no merged point exists there to look at and
the tools' own host, which sizes its sampler for history, is where this behaviour is visible.

**Follow-ups noticed.**
- A plot that has followed a run from its start never draws a merged point: by the time the history offers
  one, the plot already holds every tick of its span and `AppendIfNewer` skips it. Harmless while the plot
  holds the finer points, but a plot left open for hours keeps raw points the series itself has long merged
  away, so its oldest end is finer than the sampler's and cannot be rebuilt after a restart.
- `econ serve` keeps one sample per series, so an agent cannot see a merged point through the CLI at all. The
  control API answers merged points (its own tests do), but no scenario setting asks the served world for a
  sampler with history.

## 2026-12-25, T13: tradegame-game's gate passes against this branch, zones on and zones off

This goal's only change to shared build settings is `quality/Economicon.props`, which every game repo imports
through its own `Directory.Build.props`, so the game had to be built against this worktree both ways.

**The commands and their results.** All run with the `tradegame-game` checkout as the working directory,
`<worktree>` standing for this goal's worktree path:

| What | Command | Result |
|------|---------|--------|
| the game's own gate, zones at their default | `EngineRoot=<worktree>/ pwsh -NoProfile -File scripts/check.ps1 -Full` | `GREEN in 44.9s` (build 22.5s, tests (all) 21.9s, guard scan 0.3s), exit 0 |
| the game's own gate, zones off | the same with `EconomiconZones=false` also in the environment | `GREEN in 10.8s`, exit 0 |
| a clean Release rebuild, zones off, `EngineRoot` as a global property | `dotnet build TradeGame.Game.slnx -c Release -p:EngineRoot=<worktree>/ -p:EconomiconZones=false -t:Rebuild` | `Build succeeded. 0 Warning(s) 0 Error(s)`, 19.4s, exit 0 |
| the same rebuild at the default | without `-p:EconomiconZones=false` | `Build succeeded. 0 Warning(s) 0 Error(s)`, 26.1s, exit 0 |

`scripts/check.ps1` in the game repo forwards to the engine checkout's copy of the same script; this branch
changes nothing under `scripts/` (`git diff main --stat -- scripts/ quality/ .editorconfig Directory.Build.*
global.json` lists `quality/Economicon.props` alone), so the gate script is `main`'s either way and the engine
that matters is the one `EngineRoot` names. The gate takes no `-p:` arguments, so the zones-off gate run
passes the property through the environment; the game's props guards both properties with
`Condition="'$(X)' == ''"`, so an environment value wins there, which is the table `work/build-modes/progress.md`
records (guarded props + `EngineRoot` in the environment -> the environment's engine is used).

**The props change really reached the game, and neither run was vacuous.**
`dotnet msbuild src/Game/Game.csproj -p:Configuration=Release -getProperty:EngineRoot -getProperty:EconomiconZones
-getProperty:DefineConstants` answers `EngineRoot` = this worktree, `EconomiconZones` = `true`,
`DefineConstants` = `;ECONOMICON_ZONES;TRACE;RELEASE`; with `-p:EconomiconZones=false` it answers `false` and
`TRACE;RELEASE`. So the new property does what its comment says for a game's own code, not only for the
engine's: a game's zones go out of its retail build under the one symbol.

The engine assembly the game copied is byte for byte the one this worktree built, in both modes, and the two
modes differ: md5 of the game's `src/Game/bin/Release/net10.0/Economicon.Core.dll` equals md5 of this
worktree's `src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll`, at
`B55048987039307A67B34940BF76B324` with zones off and at `AD9F3BA9C33C4B1893637F7576A833F1` at the default.
The 2.7s build in the zones-off gate run is incremental on the rebuild before it, not a build that skipped the
symbol.

**No file of tradegame-game changed.** `git status --porcelain` in that repo was empty before the first
command and after every one of them, and `HEAD` is still `ea0ed96`. One side effect to know, the same one
`work/build-modes/progress.md` records: that repo's git-ignored `src/Game/bin/Release` now holds an engine
compiled from this worktree. Nothing tracked changed and any rebuild replaces it.

**The engine's own gate after the game runs.** `-p:EngineRoot=` is a global property, so the game's rebuilds
re-key this worktree's engine `obj`; `pwsh -NoProfile -File scripts/check.ps1` afterwards is `GREEN in 179.3s`
(build 6.9s, fast tests 162.9s, guard scan 9.4s) with the worktree clean, so nothing the game did left the
engine needing repair. The gate before the task started was `GREEN in 340.9s`.

**Notes for review.** This task added none: outside this entry, plan.json and status.md it changed no file.

**Follow-ups noticed.**
- `DefineConstants` reaches a game as `;ECONOMICON_ZONES;TRACE;RELEASE`, with a leading empty entry, because
  the props appends to a `DefineConstants` that is still empty when `Economicon.props` is imported. Roslyn
  ignores the empty entry and every build above is clean, so nothing is wrong; a `Condition` or a trim would
  only make the property read better.
- The game's gate takes no `-p:` arguments, so a shared property can only be exercised from the environment or
  by a direct `dotnet build`. If more of these properties appear, a `-Properties` pass-through on
  `scripts/check.ps1` would be worth one line.

## Adversary round 2 (2026-12-25): SHIP, every round 1 fix confirmed

Reviewed commit `80ccb08e`. Round 2 only confirms round 1's three items, each with a test that fails when the
fix is reverted; it swept nothing new, as the workflow doc's *Review once per goal* requires.

**Verdict:** SHIP. No findings. The reviewer's own fast gate in its own worktree was `GREEN in 366.6s`
(build 134.0s, fast tests 224.1s, guard scan 8.4s) with the same thirteen notes round 1 had already cleared and
no new ones. It did not re-run the slow tests, because the three fixes touch `src/Economicon.DevTools`,
`src/Economicon.Core` and two test projects, none of whose slow tests changed; it ran the changed fast fixtures
directly instead (`ClicksWhileThePlotsPollTests` 7/7, `MetricSamplerTests` 63/63, the two 32-plot click probes
three runs each).

### Item 1, the dropped click (round 1 finding 1): confirmed

T11's commit `e89276c7` carries five separate fixes. The reviewer reverted each one alone and ran
`dotnet test tests/Economicon.DevTools.Tests --filter ClicksWhileThePlotsPoll` (green baseline: 7 of 7).
Exactly one test goes red per revert, and it is the one named for that fix:

| Reverted | Test that failed |
|----------|------------------|
| the `if (_queries.Waiting) { return; }` guard in `Inspector.AskWhatWasClicked` | `AClickOnTheInspector_WithAQueryStillInFlight_WaitsForTheChannelRatherThanBeingTurnedAway` |
| the same guard in `ProfilerPanel.AskWhatWasClicked` | `AClickOnTheProfiler_WithAQueryStillInFlight_WaitsForTheChannelRatherThanBeingTurnedAway` |
| `Refusal = null;` on a successful read in `StateQueries.ReadWhatTheRunAnswered` | `AnAnswerTheRunWrote_AfterAnAskTheBusyChannelTurnedAway_TakesThatRefusalWithIt` |
| `\|\| _queries.Waiting` in `MetricPlots.ReadWhatTheRunAnswered` | `APlotsQueryStillInFlight_WithARefusalLeftOnTheChannel_IsKeptRatherThanGivenUp` |
| `\|\| _queries.Waiting` in `ProfilerPanel.ReadWhatTheRunAnswered` | `TheProfilersQueryStillInFlight_WithARefusalLeftOnTheChannel_IsKeptRatherThanGivenUp` |

Round 1's own probe shape (40 clicks with 32 plots polling) is now in the suite; on fixed code it passed three
runs in a row, with no busy refusal among the answers and all 40 pages unique.

Round 1's second defect, one tool reading another's refusal, is genuinely closed rather than masked: every
refusal path in `StateQueries.ReadWhatTheRunAnswered` (`answer.Length > buffer`, `ArgumentException`,
`InvalidOperationException`) sets `_asked = false` *before* setting `Refusal`, so `Waiting` is false for a
tool's own genuine refusal and the new guards cannot swallow it - the "history shrank, ask for the first page
again" path in `MetricPlots` still runs. The guard also cannot starve a click: `ToolsView.Plots`
reads first and asks second, and the inspector asks ahead of the profiler and the plots, so a kept click goes
out on the first frame after the in-flight plot answer lands. The `Inspector.cs` to `Inspector.Answers.cs`
split is line-for-line the same code plus the guard.

### Item 2, the untested merged greatest (round 1 finding 2): confirmed

Re-applying round 1's exact mutation in `src/Economicon.Core/MergedValues.cs`
(`_openGreatest = long.Max(_openGreatest, greatest);` to `_openGreatest = greatest;`) now fails:
`EndTick_AsManySamplesAsALevelMergesAndFalling_KeepsTheGreatestOfTheSpanAndNotItsLastSample` expects
`Greatest = 10` and gets `Greatest = 1` (`Failed: 1, Passed: 62, Total: 63`). The series really falls
(`10, 9, 8, 7, 6, 5, 4, 3, 2, 1`), so the greatest is the first sample and a merge keeping the latest value is
caught; it is not green for an unrelated reason. A second test covers the same bug through the drawn plot.

### Item 3, `tradegame-game`'s gate (the risk that became T13): confirmed, and not vacuous

The reviewer reproduced the load-bearing spot check against the game checkout with `EngineRoot` pointed at its
own worktree of the same HEAD: `-getProperty:EconomiconZones -getProperty:DefineConstants` answers `true` and
`;ECONOMICON_ZONES;TRACE;RELEASE` at the default, `false` and `TRACE;RELEASE` with `-p:EconomiconZones=false`
- exactly what the T13 entry records, so the new property really reaches a game's own compilation and the two
modes really differ. `git diff main --stat -- scripts/ quality/ .editorconfig Directory.Build.* global.json`
lists `quality/Economicon.props` alone (12 added lines), so the gate script the game forwards to is `main`'s
and the engine that matters is the one `EngineRoot` names. The game repo stayed clean at `ea0ed96`, before and
after, and the reviewer committed nothing there.

### Also checked

status.md holds the three lines and nothing else and breaks no owner-text rule; progress.md records round 1 in
full; plan.json has T11 to T13 passing and T10 blocked on the owner's pause, which goal.md's *Performance*
section puts out of scope until he lifts it. Nothing between `ecaf726b` and HEAD weakens a check: no test
removed, skipped or loosened, no suppression, no budget raised, no baseline re-recorded, and the gate's note
list is still the same thirteen. `EveryToolOpenAllocationTests`'s per-answer allocation budget is unchanged;
its only change is clicking *after* the plots are added, the stricter order the acceptance asked for.

### Non-blocking notes the reviewer left, and the risks it named

- The two 40-click race tests are machine-dependent: on this PC they stayed green even on the broken code, so
  the five held-answer tests are what actually pin the mechanism. The T11 decision record says so plainly.
  Follow-up: were those five ever deleted, the regression could return unnoticed on this machine.
- The reviewer's fast-test stage reported other programs using 85% of this PC, so the 3s fast-test limit was
  not judged in its run either. Green regardless.
- T13's game-repo gate runs are recorded rather than cheaply reproducible: round 2 re-ran the property
  evaluation, not `check.ps1 -Full` in the game repo, so the recorded md5 equality of the copied
  `Economicon.Core.dll` is taken on the T13 entry's word.
- T10's timings on the owner's PC stay unmeasured under his own pause, so the goal's numbers for the inspector,
  the plots and the profiler view on his machine are still unproven. The summary lists them as open with their
  command and budget, which is what goal.md's *Performance* section asks for.

### The full gate here, and the one red run

The goal changes what the card draws, so `check.ps1 -Full` ran in this worktree at HEAD. The first attempt was
started while the reviewer's own full build was running in a sibling worktree, and came back
`RED in 2,178.1s`: five failures, every one an `OneTimeSetUp` in `tests/Economicon.Quality.Tests` whose nested
`dotnet build src/Economicon.Cli --configuration Release` was stopped at its 6-minute timeout
(`EconsReleaseBuild_HasNoPathThatWouldCrowdTheWindowsLimit`,
`EconsReleaseBuild_CarriesTheNativeBuildOfEveryDesktopSystem`,
`EconsReleaseBuild_CarriesNoNativeBuildForAPhoneOrATablet`, and two pass-baseline setups). No assertion
failed; the build stage alone took 518.6s against round 1's whole-gate 1,021.2s.

It was re-run twice with nothing else competing. The second run built in 20.2s (against 518.6s) and came back
`RED in 1,379.1s` on a different test and this time on a real assertion:
`TimeControlsOnTheFrameThreadTests.HoldAndGoOn_ClickedOverAndOverWhileTicksRun_LeaveEveryFrameTheyLandInInsideTheBudget`,
longest frame 103.1 ms against a 13.9 ms budget. The third run was `GREEN in 1,179.4s`, and the test passes 3
of 3 in isolation in Release. What that test is, and why it failed, is the entry below.

## 2026-12-25, finish: the branch is 149 commits behind main, and that is what the red gate was

**What the red gate was.** The failing test is not this goal's: it came in with
`goal/m5-devtools-console` through the merge commit `6fbc9f58` ("the developer tools are in this branch",
the orchestrator note above), and this goal's own commits never touch it or the time controls - T11's commit
`e89276c7` does not touch `src/Economicon.DevTools/DevelopmentTools.cs`, and that file holds no reference to
`StateQueries`, `_queries` or `Waiting`, so the new channel guard is not in the path the test measures. Every
fixture in `tests/Economicon.DevTools.Tests` is `[NonParallelizable]`, so nothing in that assembly competes
with it; the gate's other test projects do, and `tests/Economicon.Quality.Tests` spawns whole Release
`dotnet build` subprocesses while it runs.

**Main has already fixed it.** `origin/main`'s tip, `2bc193b4` ("test: tell a stalled machine from a slow
engine in two timing tests", the owner's merged pull request #107), rewrites exactly this test. Main holds the
**middling** frame of 20 pairs of clicks to the budget and retries up to five rounds, with the comment "A
machine other programs share holds a frame back now and then, whatever this code does, so it is the middling
frame that is held to the budget, in the quietest round." The version this branch carries holds the
**longest** frame of one round to the same budget. That is strictly the more load-sensitive of the two, and
`goal/m5-devtools-console` merged to main as #95 before #107 made it tolerant, so this branch is carrying a
pre-fix variant that its own merge resurrected.

**The branch is 149 commits behind `origin/main` and 45 ahead.** Its last merge of main was `8034a2a4`, before
#107 landed. Merging `origin/main` brings main's own tolerant version of the test back and is what the workflow
doc tells a session to do; it is not a loosened check, since it is the owner's own merged version.

**Why the merge was not done in this session.** `git merge --no-commit --no-ff origin/main` leaves three
conflicts: `src/Economicon.UI/PublicAPI.Unshipped.txt` and `src/Economicon.DevTools/PublicAPI.Unshipped.txt`,
both mechanical (the union of two API lists), and one real one in
`src/Economicon.Render/Renderer.Frames.cs:300`. There main adds an early skip for a pass that draws nothing
(`if (!_sprites.Draws((RenderPass)pass)) { passes[pass] = new PassReport(..., 0, 0, 0); continue; }`) and takes
its `before` clock reading inside the loop, while this goal's T7 hoisted `before` above the loop so that the
reading which ends one pass starts the next. The two can be reconciled - with a `continue`, `before` still
holds the previous drawn pass's `ended`, so the chaining stays valid - but it changes which pass the cost of
testing a skipped pass is attributed to, which is a frame-timing judgement in code this goal itself changed,
and the renderer is what the card draws, so it needs the full gate again. The `finish-goal` skill says a review
session that also builds outgrows its context, so the merge was aborted (`git merge --abort`, the worktree
clean at `80ccb08e`) and left as T14.

**Where the goal stands.** The fast gate is `GREEN in 775.7s` at `80ccb08e`, the full gate `GREEN in 1,179.4s`
at the same commit, and adversary round 2 is SHIP with no findings. The goal's work is done; what is left is
bringing the branch up to main so a pull request can be created at all - with three conflicts, GitHub cannot
build a merge commit, so CI, which runs on `pull_request`, would never start. No pull request was opened for
that reason.


## 2026-12-25 - T14: main is in the branch (orchestrator)

- The three conflicts: both `PublicAPI.Unshipped.txt` files are the union of the two lists, less two entries main's
  code no longer has (`PresentationSwitch.Begin` without its last parameter, `SeriesDef.Binding`). In
  `Renderer.Frames.cs` main's skip of a pass that draws nothing and T7's one chain of clock readings are both kept: a
  skipped pass takes no reading and reports zero, and the look at whether it draws falls to the next pass that does.
  `UploadMeshes` is its own method only because `Fill` had grown past 50 lines.
- `EndFrame_AfterAFrameOfSprites_ReportsWhatEachPassCostTheFrameThreadToRecord` now holds both: a pass that drew
  something took time, one that drew nothing took exactly none. It goes red when every pass is begun.
- `TimeControlsOnTheFrameThreadTests` is main's own version.
- The idle game links `DrivenTicks.Screenshots.cs` and `AskedState.cs` too: this branch split them out of files it
  already links.

## 2026-12-25 - The full check of the merged branch, and two waits it showed (orchestrator)

The first full check after the merge was red on three tests, none of them in this goal's own code:

- `ContentValidateLayoutPackTests` still named this branch's panel pack without its folder, as main now lists them.
- `Run_OfTheGame_DrawsEveryStandingWorkshopAndSaysWhatItDrew`: the idle game stopped once its world had reached the
  ticks asked for, while its last frame still showed an earlier one. `HasPlayed` now waits for the picture as well.
- `Pending_WhileItsMeshIsBeingReplaced_...`: the frame that carries a mesh to the GPU can end before the task that
  prepared it has completed. The test waits for the task.

With frames held 300 ms and the task held 500 ms, both fail as they were and pass now.

**The second full check** was red on twelve tests while the PC had 1.7 GB of memory free. Eleven sat behind two builds that
`Economicon.Quality.Tests` starts and that were stopped at their six-minute limit; run again on their own, all 14 tests
of those fixtures passed. Every drawing test passed. The twelfth,
`NextFrame_WithACrashGuardItsMarkerAndItsRing_CostsAFrameNothingMeasurable`, looked for the crash marker in the moment
`RunMarkerFile` says there may be none, while it is replaced; it now waits up to ten seconds for one and is red when no
marker is written. After that change to one test the fast check ran here, and the pull request runs everything online.

**The pull request's run** was red in `native-aot`: the two builds drew the same picture, but `sample-builds.ps1` also held
them to the same `hitches`, and one slow frame on that machine had landed in the regular build only. Which frames went
over their budget is how long they took, so the field joins the timings the comparison already leaves out, with a case
of its own; every other field is still compared.

## 2026-12-26 - T10 Measured on the quiet PC by tool-speed-scenes

The scene, the machine, the command (`econ bench speed-scenes`) and every number are in
`work/tool-speed-scenes/summary.md` ("The seven open measurements") and that goal's progress.md, T9. Every limit this
task states held, and the first baseline is in `benchmarks/baselines.jsonl`.
