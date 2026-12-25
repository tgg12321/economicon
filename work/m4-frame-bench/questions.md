# Questions for the owner

None parked at planning. Nothing in goal.md needs a creative or game-design choice, and no task has to weaken
a check, loosen a budget, replace an existing baseline or touch a process file to be done. Technical
decisions and their trade-offs are logged here as assumptions by the task that makes them, with an
`A<n> (<task>, <date>): Owner review:` heading where the trade-off would be costly to reverse.

## A1 (T1, 2026-12-23): Reports name the slowest frame of a run, not every frame

**Question:** which completed frames does a measuring pass report, now that each one's evidence is kept
until its completion is observed?

**Options:**
- *The slowest completed frame and the count of completions* (chosen). The report answers the question a
  reader of a frame benchmark has - which frame was the worst, what it drew, which published tick it showed
  and how its CPU time compares with its whole interval - in a fixed amount of memory, and the count proves
  every measured completion was consumed. The measured host row in progress.md shows the slowest frame's
  interval equal to the run's own maximum, so the two cannot drift apart unnoticed.
- *Every measured frame's evidence.* Would also give CPU statistics (median, 99th percentile, maximum of the
  CPU frame) and a full timeline, at about 400 KB a scene. Nothing in this goal reads it yet, and `econ bench`
  prints one object per scene rather than a per-frame table.

**Chosen:** the slowest frame and the count. The goal's timing item asks for the CPU frame reported
separately from the GPU-inclusive interval, which this does, and the visibility list asks for the tick each
measured frame showed, which the slowest frame and the last frame together cover for a reader.

**To change it later:** T9 needs CPU statistics against runner baselines. Adding them means sizing the pass's
records to the measured count and summarizing them the way tick times are summarized; the consumption rules
and their tests do not change.

## A2 (T2, 2026-12-23): Reports name the window's first and last shown tick, not every frame's

**Question:** the goal asks the report to say the publication tick each measured frame showed. Tens of
thousands of frames show a tick each; which of them does the report carry?

**Options:**
- *The window's first and last shown tick, the count of frames that showed none, and the slowest completed
  frame's own* (chosen). A reader sees the span of ticks the measured frames drew, that every one of them
  drew one, and which tick the worst frame was showing - in a fixed amount of memory, with nothing to page.
  The measured passes in progress.md show this span running from tick 104 to tick 200 with none missing,
  which is what says the frames really covered the ticks the heavy tick and the snapshot fell on.
- *Every measured frame's shown tick.* A table of 25,000 to 38,000 numbers a pass, which `econ bench` prints
  as one object per scene rather than a per-frame table, and which nothing in this goal reads.

**Chosen:** the span and the count. It answers what a reader of a frame benchmark asks - did every frame draw
a published tick, and which ticks did the window cover - and it is the same shape as A1's choice for the
slowest frame.

**To change it later:** a goal that wants a per-frame table sizes the frame pass's records to the measured
count, as A1 says, and prints the shown tick beside each; nothing about the consumption rules changes.

## A3 (T3, 2026-12-23): The measured combined frame composes the base packs; a check covers the mod too
**Question:** goal.md asks the combined frame to preserve the sample's base and data-mod startup variants
through the same composition and to record the selected variant in each report. Does the acceptance measure
both, or one of them with a check over both?

**Options:**
- *Two measured scenarios, one a variant.* Everything the report says of one it says of the other, measured.
  It doubles a 10,000-frame acceptance row for a difference the sample's own proofs already cover: the mod
  replaces a picture, a font and a material, none of which changes how many sprites, instances or glyphs a
  frame draws, so the second row's numbers would be the first row's with a different picture behind them.
- *One measured scenario over the base packs, with the variant named in its report, and a focused check that
  runs the composition both ways* (chosen). goal.md's own words are "record the selected variant in each
  report and exercise both in a focused composition check", which reads as one selected variant a pass. The
  check runs the whole composition at a quarter of the target on a side, drives frames by hand and asserts
  both variants load their own packs in order and draw the whole scene.

**Chosen:** the second. It is what goal.md asks for in words, it keeps the acceptance one row a scene, and
the variant is a constructor argument of the composition, so a pass of the other is one line away. The
sample's four mod-replacement proofs and its per-machine pictures stay the sample's own, which the same goal
item asks for.

**To change it later:** the suite registers a second scenario with the other variant and T8 gives it a
baseline identity of its own; nothing in the composition changes, because it already takes the variant.

## A4 (T4, 2026-12-23): The measured window's font load is a face the readouts do not draw
**Question:** goal.md asks the measured frames to contain "a real-font load". The readouts' two faces are
read before the first frame, because a frame that finds a face missing draws without it and the whole scene
has to be drawn in every measured frame (T3). Which font, then, is the one read while the frames draw?

**Options:**
- *A third face of the readouts' own font file, registered on the first measured frame* (chosen). The glyph
  thread reads and parses a real TrueType file inside the window, which is the work the budget is a promise
  about, and nothing a frame draws changes, so every measured frame still holds the whole scene.
- *The heading face registered late, as the refilling text row does it.* The headings would be missing from
  every frame until it arrived, so the frames before it draw 1,000 glyphs short of the scene and the
  composition the other goal item asks for is no longer whole in each of them.
- *The sample's own scene font registered late.* Same, and it would also leave the sample's tick number
  undrawn, which is the proof that the views follow the session's publications.

**Chosen:** the first. The font read is the file read and parsed on the thread that reads fonts, and the
report states how many fonts the window read (`fontsRead`, three where the readouts own two). The refill
that happens beside it does re-rasterize every glyph the readouts draw from a real face, so a face the
window reads and a face the window rasterizes from are both covered.

**To change it later:** the registration is one line in the resource work; a variant that draws the late face
would need the whole-scene rule to know which glyphs are not there yet, which is the second option's cost.

## A5 (T4, 2026-12-23): A refill's frames are counted, not called frames short of the scene
**Question:** a refill empties the glyph atlas while the frames draw, so the frames until its glyphs are back
draw fewer than the 20,000 the screen holds. Is such a frame a frame short of the whole scene?

**Options:**
- *Counted as the refill's own, bounded, and reported apart* (chosen). A measured frame whose atlas reports
  glyphs still coming back is counted in `framesWhileTheGlyphsCameBack` and its glyph count kept as
  `leastGlyphsWhileTheAtlasRefilled`; the scene's own `glyphs` is the least any frame with a whole atlas drew.
  More than 64 such frames, or none at all, is a fault: a refill that never happened and a refill that never
  ends are both failures.
- *A frame short of the whole scene.* Every run would then fail, because goal.md asks for the refill inside
  the measured window and for the composition whole in each frame, and no atlas can be both emptied and full.
- *No refill inside the window.* It is what goal.md's own *Done when* asks for, so this is not open.

**Chosen:** the first. What the refill may not do is cost a frame its 13.9 ms or a byte on the frame thread,
and both of those are still judged over every measured frame, the refill's among them. The bound of 64 frames
comes from the work itself: about 150 distinct glyphs at two sizes against a 65,536-pixel rasterizing budget
is a pass or two, and the pages reach the GPU a frame or two after that.

**To change it later:** the bound is one constant and the rule one branch; a stricter rule would need the
screen to keep drawing from the old places through a refill, which the engine's atlas does not offer.

## A6 (T5, 2026-12-23): The acceptance run cannot be narrowed to fewer scenes than the whole inventory
**Question:** Should `econ bench presentation-acceptance --only <scene>` measure that one scene, as `--only`
does for every other suite?
**Options:** Let `--only` narrow it, as the other suites allow, which makes iterating on one acceptance row
cheap but means a run that measured one scene of eight still exits zero and reads as an acceptance; or refuse
any run that would leave a required scene out, naming every one that would be missing, which is what the
goal's "runs the complete inventory without omissions" asks and leaves iteration to the scene's own suite,
where its own command and its own shorter window already live.
**Chosen:** refuse it. The suite declares its required inventory and the verb checks what a run would measure
against it before anything is measured, so a scene dropped from either suite's registration is caught the same
way as one left out by `--only`. Iterating on one scene is `econ bench presentation --only presentation:<scene>`
or `econ bench engine-render --only engine-render:<scene>`, unchanged.
**To change it later:** delete the check in `BenchSuites.BenchTheAcceptance` and
`PresentationAcceptance.ScenesItWouldMiss`, and the two tests that cover them. Nothing else depends on it.

## A7 (T6, 2026-12-23): Frame zones are recorded whenever `econ bench` measures, not behind a build switch
**Question:** The goal asks that "in a dev build" an over-budget frame write its zones. What makes a build a
dev build here: a compile-time switch, a run-time option, or the verb itself?
**Options:** A `#if DEBUG` or an MSBuild constant, which keeps every byte of the capture out of a shipped
game but also out of every Release measurement this epic takes, so the acceptance would prove the capture in a
build nobody measures; a run-time option that switches the capture on, which leaves every default run with no
diagnosis of its own hitches and one more thing to remember; or the verb, because `econ bench` is a developer
tool that exists only to measure - no game ships it - and a game that wants the same thing hands its host a
profiler itself (`GameHost.Profiler`), which is off by default.
**Chosen:** the verb. Every `econ bench` pass of a drawn scenario records the frame's zones and keeps the
frames over its budget; a game host records nothing until a game sets its profiler. Measured on the owner's
PC: a frame that opens the host's three stages costs 199.4 ns of bookkeeping against 43.8 ns with nothing
recorded, 0.003 % of a 6.9 ms frame, and `presentation:mesh-load` kept its 3 ms median budget and its zero
bytes a frame with the capture on throughout.
**To change it later:** gate `FramePass.CaptureHitchesOver` on whatever says the build is a dev build. The
capture is one call from `ScenarioMeasurement.PassOf` and nothing else reaches it.

## A8 (T6, 2026-12-23): A hitch is demonstrated by lowering what the capture keeps, not by delaying a frame
**Question:** How does a run show the frame capture working on a machine whose frames all keep their budget,
without changing the workload the acceptance measures?
**Options:** A hook that makes a chosen frame slow - a sleep or a stall on the frame path - which produces a
real over-budget frame but puts test-only code in the path every measured frame runs, which the repo's rules
forbid; a scenario of its own whose budget is tiny, which would then fail its own suite for doing what it was
built to do; or `--hitch-over <microseconds>`, which lowers only the line the capture keeps a frame at and
leaves the scenario's own budget, and so its hitch count and its verdict, exactly as they were.
**Chosen:** `--hitch-over`. The frame it captures really did pass the threshold it was given, the threshold is
reported on every captured frame so no reader can mistake it for the budget, and the demonstration is a
separate command from any acceptance run. Both numbers appear side by side in the report: a
`presentation:mesh-load` pass with `--hitch-over 500` held 16 of 1,001 frames over 0.5 ms while reporting 0
hitches against its own 13.9 ms maximum, and passed.
**To change it later:** remove the option from `BenchOptions` and `Verbs`, and the threshold parameter from
`ScenarioMeasurement.Of`; the capture then always reads the scenario's maximum.

## A9 (T7, 2026-12-23): Owner review: the mod's drawn scene is timed on the frame's own CPU time
**Question:** The engine's drawn scenes are measured by the interval between GPU completions. A mod declares
its scene through the public `BenchmarkScenario` contract alone. Which clock measures the mod's scene?
**Options:**
- *The frame's own CPU time, which the measurement already takes around any tick.* `ScenarioMeasurement`
  builds the completion-interval pass for a scene only by recognising `FramePass` as the target of the tick
  delegate the scene returns (`src/Economicon.Cli/ScenarioMeasurement.cs:84`), and `FramePass`,
  `FrameEvidence` and `FrameHitches` are internal to `Economicon.Cli`, which no mod references. A mod's scene
  therefore returns a plain frame and the measurement times it on the clock it is handed: that is the whole
  CPU frame, pump to submit, and not the interval between completions. Everything else is identical - the
  same host, renderer, publication, report, budget and baseline path. Nothing moves in the engine.
- *Make the completion-interval pass reachable by a mod.* `FramePass` would move from `Economicon.Cli` to
  `Economicon.Host` and become public, with `FrameEvidence` and `FrameHitches` beside it, and
  `ScenarioMeasurement` would read the public type. The mod's row would then be the same metric as the
  engine's rows. It costs three types of benchmark bookkeeping in the shipped host API, and it touches the
  hitch capture T1 and T6 built; the goal's scope asks for neither.
**Chosen:** the frame's own CPU time, and the scene says so. Its report carries
`"measuredFrameTime": "CPU frame: the interval between GPU completions is the engine's own measurement of its
own scenes and is not inferred from this."`, and the renderer's own GPU-inclusive `frameTimeMilliseconds` sits
in the `frame` object of the same report, so both numbers are there and neither stands for the other
(goal.md, *Visibility*: unavailable GPU timing is labelled, never inferred from CPU time). The mod's scene
exists to prove a mod reaches the benchmark path, and it does: the same host, the same renderer, the same
publication, the same report, the same baseline file, measured and judged beside the engine's own rows.
**To change it later:** move `FramePass`, `FrameEvidence` and `FrameHitches` into `Economicon.Host`, declare
them public, and have `FloorBenchmark.Start` build one; `ScenarioMeasurement` then finds it as it finds the
engine's. Nothing of the scene itself changes.

## A10 (T8, 2026-12-23): Owner review: a speed record is kept per picture setup, written as one line
**Question:** A stored record of a scene's speed was kept per scenario and machine. Two runs of one scene can
measure quite different work - another graphics backend, another picture size, another number of pictures in
flight, another clock. How do those facts enter the record's identity, so that unlike runs never share one?
**Options:**
- *One line of text the scene declares, stored as one field of the entry.* The scene composes it from what
  only it knows (backend, size, queue depth) and the run appends the clock it timed on. Nothing is a closed
  set, so an add-on's scene can name a fact the engine never heard of, and a reader of the committed file sees
  the whole shape on the line. A line that differs in any part is a new identity: the run then reports that
  nothing comparable is stored rather than quietly comparing unlike work.
- *A named field per fact: backend, width, height, pictures in flight, clock.* Reads tidily for the engine's
  own scenes and for nothing else: an add-on's scene, a plain numeric scenario and a hosted runner each have
  facts outside those five and nowhere to put them, and adding a sixth later changes the format of a file that
  is already committed.
- *Put the facts in the scene's name instead.* Costs nothing and is what the repository already does for a
  setting fixed in code. It cannot carry a setting the command line gives: a run asked for a different number
  of pictures in flight keeps the same name and would be read against the default's record, which is the
  concealment this goal forbids.
**Chosen:** the one line. Every record already in the file was written before shapes existed and is left
exactly as it is, found exactly as it was; only the scenes this goal adds carry a line. A run whose line the
file does not hold is told which lines it does hold, that this run is not comparable with them, and that they
are never written over - and a first record for the new line is taken beside them, never over them.
**To change it later:** every record written under a line would have to be measured again, because a line is
not a set of fields and cannot be split back into ones it was never built from. That is why one place composes
the line for every engine scene and the run appends the clock, so each record the engine writes has the same
parts in the same order.

## A11 (T9, 2026-12-23): Owner review: the nightly measures every drawn scene, not the host's rate scenes
**Question:** The goal asks the nightly to run "every presentation scene". The presentation suite also holds
scenes that measure the host's own tick rates (10, 20 and 40 a second, and paused) and one that measures an
input frame. Are those part of the nightly too, or is the nightly the drawn inventory the acceptance suite
already defines?
**Options:**
- *The acceptance inventory: every drawn scene of the presentation and rendering suites.* It is the one list
  the repository already defines as the whole drawn inventory, and a run of it refuses to leave a scene out,
  so nothing can be skipped quietly. Eight scenes, each over the nightly window, on three software drivers.
- *Every scenario of the presentation suite as well.* Four more rate scenes and an input frame per platform.
  What they measure is how often the host comes round, which is a clock and a scheduler, not a frame's cost
  on a graphics driver; the rates they are held to are the same on any machine, and the every-push check
  already runs them. On a software driver they would mostly measure how long a software frame takes to draw,
  which the drawn scenes measure already and far more precisely.
**Chosen:** the acceptance inventory. It is what "every drawn scene" means in this repository, a run of it
cannot be narrowed, and the rate scenes' own gate is the one that already runs on every push.
**To change it later:** one line of the workflow measures a second suite beside the first, and that suite's
rows need baselines of their own on each runner. Nothing recorded would have to be measured again.

## A12 (T9, 2026-12-23): Owner review: a nightly scene is measured over a twentieth of the owner's window
**Question:** The owner's acceptance pass measures each scene over 10,240 frames. A hosted runner has no GPU
and draws with a software driver. Over how many frames does the nightly measure each scene?
**Options:**
- *512 frames, a twentieth of the owner's window.* Eight scenes on each of three drivers, inside a night and
  inside the job limits a hosted runner has. 512 frames still hold a 99th percentile of five frames and a
  hitch count, which is what the nightly judges.
- *The owner's own 10,240 frames.* The same window everywhere, so a runner's numbers read beside the owner's
  without a second thought. Measured: one scene alone took 18 minutes on the Windows software driver and did
  not finish in 45 minutes on the Linux one, so eight scenes cannot be measured on three drivers in a night.
- *A window each platform sets for itself.* Each driver measured over as much as it can hold. Every platform
  would then be a different measurement, and a window is part of a record's identity, so nothing could be
  compared across platforms even in principle.
**Chosen:** 512 frames, flat on every platform, and said so in the record's identity, so a nightly number is
never read against the owner's. The owner's own pass is untouched: it never measures a scene over less than
the scene asks for.
**To change it later:** one constant, and every baseline recorded under the old window is re-recorded, because
the window is part of what the record was measured under and nothing is written over.

## A13 (T9, 2026-12-23): Every run of a runner's first record is measured in the one job that takes it
**Question:** A stored record is the middle of several runs and each run has to be its own program. A hosted
runner is a fresh machine each time and the file that gathers the runs until the last arrives is never kept.
How does a runner get its first records?
**Options:**
- *One hand-started run measures the inventory as many times as a record takes, in one job.* The gathering
  file lives and dies inside that job, exactly as it was built to; the file of records it produces is handed
  back and the owner commits it. How many runs a record takes is read back from the first run's own report,
  so the workflow holds no second copy of that number.
- *One hand-started run per measurement, each handing back the gathering file for the owner to commit.* Five
  commits of a file the repository deliberately does not keep, in the right order, before the records appear.
- *Let the nightly take a record whenever one is missing.* Then a bad night becomes the record every good
  night after it is judged against, which is the one thing the goal forbids.
**Chosen:** the one job. An ordinary nightly can neither write a record nor replace one: writing happens only
when the hand-started run is asked for it by name, a stored record is never written over, and a run that
failed anything but the missing record is not stored at all.
**To change it later:** the loop is one step of the workflow; nothing recorded depends on it.

## A14 (T9, 2026-12-23): A scene measured over a shorter window than it states is a separate record
**Question:** A scene states the window it was written for. The nightly measures it over fewer frames than
that. Should asking for a shorter window be allowed at all, and if so, what keeps the two apart?
**Options:**
- *Allow it, and let the window be part of what the record was measured under.* The shorter window is a new
  identity, so a nightly number can never be read against a record taken over the long one; a run that finds
  no record for its own window is told so. The window a scene states stays what the owner's pass measures.
- *Refuse any window shorter than the scene's own.* What the engine did until now. It means a scene cannot be
  measured on a machine that cannot hold its window, which is every hosted runner.
- *Give each scene a second, shorter window of its own.* Every scene would carry two numbers and every new
  scene would have to choose both, for one caller.
**Chosen:** allow it, with the window in the identity. A window is a fact about the machine a scene was
written for, not a rule about what may be measured; what must never happen is two unlike windows sharing one
record, and the identity is what stops that.
**To change it later:** the guard refuses a shorter window again and the nightly loses its window; the records
already taken under it stay readable, because each says the window it was measured over.

## A15 (T9, 2026-12-23): Owner review: a night may be half over on the middle frame, double on the worst
**Question:** Every nightly row is judged against that runner's own stored record, because the absolute
budgets are the owner's graphics card's. By how much may a night exceed the record before it counts as a
slowdown?
**Options:**
- *Half over on the middle frame, double on the worst-in-a-hundred.* Measured: two passes of the whole
  inventory on one and the same hosted machine, with nothing in the engine changed between them, moved the
  middle frame by up to a third and the worst-in-a-hundred by up to two thirds. These two allowances sit
  above the worst of that with room to spare, and still catch a real slowdown, which shows up on every scene
  at once rather than on one.
- *The same allowances the owner's own machine uses, a tenth and a quarter.* Would have called both of those
  passes a slowdown, every night, with nothing wrong.
- *Report the difference and never fail on it.* Then nothing catches a slowdown on the machines the owner
  does not run, which is the only reason this nightly exists.
**Chosen:** half over and double. What makes allowances this tight possible is that a record is kept per
processor as well as per scene: the three passes measured this evening were handed two different processors,
and a machine given another one is told it has no comparable history instead of being called slow. Published
measurements of the same hosting put a single measurement anywhere from a quarter to nearly double its usual
time once the processor changes, which no allowance could absorb and the separate history does.
**To change it later:** two numbers in one file, and nothing already recorded has to be measured again. The
first recorded run of each machine measures the inventory five times, and those five say whether either
allowance needs to move before any night is judged.

## Q16 (T10, 2026-12-23): Can the PC be left alone for about an hour to take the speed records?
**Decision:** May the speed records for the new picture scenes be taken in a quiet hour on this PC?
**Why it matters:** Nothing can say a picture got slower until the first records exist, and a record taken
while anything else runs is a record of a busy machine that every later run is then judged against.
**Choices:**
- **A quiet hour, nothing else running** (recommended): the records come out right the first time and the
  acceptance run that follows them is the one you read.
- **Take them while other work runs**: no waiting, but six of the eight scenes already missed their speed
  limits on a busy machine, so most records would simply not be taken and the hour would be spent twice.
- **Leave the records untaken for now**: everything else is finished and merged, and the speed checks stay
  silent until somebody takes them.
**Recommendation:** The records are written once and never written over, so the one hour they are taken in is
the hour every later picture is compared against. A busy hour would bake this machine's worst day into them.
**Question:** When can an exclusive, quiet window be held on the owner's PC so that T10's first baselines and
acceptance run can be measured with nothing else on the machine?
**Context:** This session rehearsed every command below against a copy of the baselines under `tmp/dry/`
(progress.md, 2026-12-23, T10 first half). `benchmarks/baselines.jsonl` still holds exactly the 67 entries it
held before, and `benchmarks/baselines.recording.jsonl` does not exist - the window must start from that, or
runs of a different condition would be gathered into one median. Baseline runs are exclusive across epics
(goal.md, *Dependencies*), so the other lanes stop first.
**Options:** The window, in order. Run every command from this worktree, **inside the agent job**: the stored
identity carries the processor count, the job pins a session to processors 16-31, and 66 of the 67 records
already in the file were taken at 16 logical processors. A run outside the job sees 32 and would be told it
has no comparable history.

1. `dotnet build src/Economicon.Cli -c Release --nologo` - about 45 s. Needed once; it does not need the
   window and may be done before it.
2. Five recording passes, each its own process, each about 3 minutes on a busy PC and less on a quiet one:
   `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench presentation-acceptance --record --json > tmp/window/record-<n>.json`
   for `<n>` 1 to 5. **What must be true:** every pass's only failure a row reports is its missing baseline.
   A row that misses a time budget in a pass is not stored for that pass at all, and `recorded.ofRuns` says
   how many runs the baseline still wants. After the fifth, `benchmarks/baselines.jsonl` holds eight new
   entries, named `presentation-acceptance:` and the scene, and `benchmarks/baselines.recording.jsonl` is
   gone. Nothing is ever written over: a stored entry refuses a second record.
3. The acceptance run itself, judged against what step 2 stored, about 3 minutes:
   `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench presentation-acceptance --pictures tmp/window/pictures --json > tmp/window/acceptance.json`
   **What must be true:** it exits 0; `lastTick.backend` is `direct3d12` and `lastTick.device` names the GPU;
   every row's `judged.baselineIdentity` is found rather than missing; `frame-load` reports
   `measuredFrames` 10,240, `percentile99Nanoseconds` at most 6,900,000, `maximumNanoseconds` at most
   13,900,000, `hitches` 0 and `allocatedOnTheTickThread` 0, and every other drawn row the same way.
   `tmp/window/pictures` then holds `presentation-acceptance-frame-load.png` at 2560x1440 (T12 added it).
4. The forced-hitch report, about 4 s:
   `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench presentation --only presentation:mesh-load --hitch-over 500 --json > tmp/window/hitch.json`
   **What must be true:** the scene passes its own budgets, `frameHitches.thresholdNanoseconds` is 500,000,
   `frameHitches.captured` is more than zero and each captured frame carries its CPU zones, while the row's
   own `hitches` stay counted at the scene's maximum and not at the lowered line (questions.md, A8).
5. The gates, after the measurements, with the time of each written down:
   `pwsh -NoProfile -File scripts/check.ps1 -Full` here, and in `../tradegame-game`, unchanged, with
   `EngineRoot` set to this worktree (`C:/Users/Trenton/source/repos/economicon--m4-frame-bench/`, trailing
   slash) and the same script path. The game's solution already builds against this worktree that way.

A miss in step 3 is repeated in a quieter window with both runs recorded (goal.md, *Performance*); it is
never repaired by shortening the run or loosening a budget.
**Answer:** Taken in a quiet window on 2026-12-23, 16:54 to 17:32, after the owner said the PC was free. All eight records are
stored and the acceptance run is green (progress.md, the second window).

## Q17 (T10, 2026-12-23): Should the lightest picture be judged against its record at all?

**Decision:** May the lightest of the eight pictures stop being compared against its own stored record?
**Why it matters:** That row calls a run slower about one time in seven with nothing slower in the engine, so a
real slowdown somewhere else would be read as one more false alarm.
**Choices:**
- **Judge it on its limits only** (recommended): it still has to stay under the speed limits every picture
  has, with forty times the room it needs; it stops being compared against its own stored number.
- **Allow it to move more than the others**: keep the comparison and let this one row swing further before it
  counts, which hides a real change of a third or less.
- **Leave it as it is**: every run of the whole set is read with this row's false alarm in it, and whoever
  reads it has to know which alarms to ignore.
**Recommendation:** The row measures an almost empty picture drawn while the heaviest world plays, and a
sixtieth of a millisecond cannot be measured on a shared machine to a tenth of itself. Its limits still hold.
**Question:** Should `presentation-acceptance:heaviest-world` keep `aBaselineDifferenceFailsTheRun`, given
that its median is a 46 microsecond quantity held to a 10 % tolerance?
**Context:** 21 recorded passes of the acceptance suite (`tmp/window-1/record-*.json`,
`tmp/window-2/record-*.json` and the three acceptance runs; progress.md, 2026-12-23, T10 reading) give this
row a median of 43,700 to 58,400 ns, a 34 % spread, while its own time budgets are median 2,000,000 ns, p99
6,900,000 ns and maximum 13,900,000 ns - it sits 43 times inside its median budget. Three of the 21 passes
failed on the median tolerance alone (`tmp/window-2/record-7.json` +16.5 %, `tmp/window-2/acceptance-2.json`
+26.7 %, and pass 7 of window 1). The measured population is set by the sim's calendar, not by a frame count
(`HeaviestWorldLoad.MoreFramesNeeded` at src/Economicon.Cli/HeaviestWorldLoad.cs:194, read through
`MoreMeasuredTicksNeeded` at src/Economicon.Cli/PresentationSuite.HeaviestWorld.cs:40; goal.md *The heaviest
tick is real*: the pass runs on until a heavy tick and an autosave have happened), so a pass measures 31,936 to 45,453 frames and the median and the
count move together (Pearson r = -0.84): the row is reading how much of the machine the frame thread got, not
how fast the engine is.
**Options:**
1. `aBaselineDifferenceFailsTheRun: false` for this row only, keeping its three time budgets and its recorded
   numbers in the report: no engine change can hide behind it that its 2 ms median budget would not also
   allow, and the false alarms stop. Cheapest to reverse: one flag.
2. A wider median tolerance for this row (25 %, as its p99 already has): the +26.7 % pass would still have
   failed, so it does not fix the alarm it is meant to fix.
3. Leave it: every acceptance run carries a row that fails about one time in seven on a machine the owner also
   uses, which is the state this question is about.
**Answer:** Option 1, on 2026-12-25. The owner's words, passed on by the team lead: "just go with your
recommendations". The row is judged on its three time limits and its zero bytes, its record is still stored
and the difference still reported, and a difference no longer fails the run. The mod's equally light row,
`presentation-acceptance:testmod-floor-frame`, goes under the same answer. The other seven rows still fail on a
difference, and `--nightly` and `--against` judge every row as before.

## A16 (T13, 2026-12-24): Owner review: a font keeps its answers at four sizes and 8,192 code points
**Question:** Reading a font while the frames draw is the point of the refilling text scene, and the tables a
face keeps its answers in were made the first time text was laid out at a size - which, for a font that
arrives mid-run, is inside a measured frame. Where should those tables be made instead?
**Options:**
- *Make every table with the face, on the thread that reads the font, with a fixed number of them.* A face
  keeps four pixel sizes and 8,192 code points, all allocated at the read; a fifth size and a code point the
  table has no room for are read from the file every time instead, which is slower and allocates nothing.
  Costs 456 KiB a face for a font of 1,400 glyphs, against 98 KiB a size before, and the engine's own scene
  uses two sizes and about forty code points.
- *Let the frame thread read the file instead of making a table.* The rasterizing thread already asks a face
  for every glyph's metrics, so it would make the table a frame later. Measured: the three file reads a glyph
  cost 4.8 ms of a 5.8 ms frame for 20,000 glyphs before this cache existed (work/m4-text/progress.md, T10),
  so the frames until the table arrives would blow the 13.9 ms maximum - a worse hitch than the allocation.
- *Tell the library which sizes a font will be laid out at.* The sizes belong to the screen, not the font, so
  every caller and the pack format would carry them, for one mechanism's benefit.
**Chosen:** the first. The frame thread allocates nothing at any size or code point, the memory is bounded and
stated, and the two boundaries degrade into a slower read rather than a wrong answer.
**To change it later:** two constants (`SizesKept`, `CodePointsCached` in `GlyphMeasurements`). Raising either
costs memory a face; lowering it moves more answers back to the file.

## Q18 (T15, 2026-12-24): Can the PC be left alone for half an hour for one more speed record?

**Decision:** May the speed record for the add-on's own picture be taken in a quiet half hour?
**Why it matters:** Nothing can say that picture got slower until its first record exists, and a record taken
while anything else runs is a record of a busy machine that every later run is then judged against.
**Choices:**
- **A quiet half hour, nothing else running** (recommended): the record comes out right the first time and
  the run that proves the whole set, the add-on's picture among them, is the one you read.
- **Take it while other work runs**: no waiting, but this is the lightest picture of the set, a twentieth of
  a millisecond, and a busy half hour would bake this machine's worst day into the number every later run of
  it is compared against.
- **Leave the record untaken for now**: everything else of the work is finished and the whole set already
  runs in one command; the speed check for this one picture stays silent until somebody takes it.
**Recommendation:** The record is written once and never written over, so the half hour it is taken in is the
half hour every later run of that picture is compared against. The rest of the set keeps the records it
already has: nothing of them is taken again.
**Question:** When can an exclusive, quiet window of about 35 minutes be held on the owner's PC so that
`presentation-acceptance:testmod-floor-frame` can be recorded and the whole nine-row acceptance run judged?
**Context:** The seam, the row, its requirement and the caller are built, tested and pushed (progress.md,
T15). A dry nightly pass through the new caller measured all nine rows in 23 s on `direct3d12`
(RTX 3090, 2560x1440, 512 frames a scene, the PC in use): the mod's row read a 48,100 ns median with 0 bytes
on its frame thread, 40 of 40 cells drawn every frame, and the heaviest world turning beside it (100,000
entities, 8 heavy ticks, 8 saves) - `tmp/t15/nightly.json`. What is missing is only the record: no entry for
that row exists in `benchmarks/baselines.jsonl`, and a baseline is the median of five runs, each its own
process (`BaselineRecording.RunsOfABaseline`). The eight rows already stored are never written over - a run
stores only a row whose baseline is missing (`BenchCommand.Reported`) - so this window adds one entry and
changes none. Baseline runs are exclusive across epics (goal.md, *Dependencies*), so the other lanes stop
first.
**Options:** The window, in order. Run every command from this worktree, **inside the agent job**: the stored
identity carries the processor count, the job pins a session to processors 16-31, and every record in the file
was taken at 16 logical processors. The dry pass above ran outside the job and read 24, which is why it is
evidence of the seam and not of the speed.

1. `dotnet build testmods/TestMod.Presentation.Bench -c Release --nologo` - about 60 s. Needed once; it does
   not need the window and may be done before it.
2. Five recording passes, each its own process, each about 4 minutes:
   `dotnet testmods/TestMod.Presentation.Bench/bin/Release/net10.0/TestMod.Presentation.Bench.dll bench presentation-acceptance --record --json > tmp/window-3/record-<n>.json`
   for `<n>` 1 to 5. **What must be true:** every pass measures all nine rows; the only failure the mod's row
   reports is its missing baseline, and `recorded.ofRuns` says how many runs it still wants. The eight engine
   rows are judged against their stored baselines in these passes and record nothing. After the fifth,
   `benchmarks/baselines.jsonl` holds one new entry, `presentation-acceptance:testmod-floor-frame`, and
   `benchmarks/baselines.recording.jsonl` is gone.
3. The acceptance run itself, judged against what step 2 stored, about 4 minutes:
   `dotnet testmods/TestMod.Presentation.Bench/bin/Release/net10.0/TestMod.Presentation.Bench.dll bench presentation-acceptance --pictures tmp/window-3/pictures --json > tmp/window-3/acceptance.json`
   **What must be true:** it exits 0; every row's `judged.baselineIdentity` is found rather than missing; the
   mod's row reports `measuredFrames` 10,240, 40 of 40 cells on every frame, `allocatedOnTheTickThread` 0 and
   a published tick behind every measured frame.
4. `pwsh -NoProfile -File scripts/check.ps1 -Full` after the measurements, with its time written down.

Two notes for the answer. A miss in step 3 is repeated in a quieter window with both runs recorded (goal.md,
*Performance*); it is never repaired by shortening the run or loosening a budget. And this row is the
lightest of the nine (48 microseconds against a 2 ms median budget), so whatever is decided in Q17 for the
other light row - judging it on its limits alone rather than against its own record - should be decided for
this row in the same breath.
**Answer to Q18 (orchestrator, 2026-12-24):** the quiet window was held. The add-on picture's record is stored. The run
that judges the whole set failed on the combined scene alone, which is its own task now (T16, progress.md).

## Q19 (T16, 2026-12-24): Can the PC be left alone again to time the combined picture?

**Decision:** May the combined picture be timed in a quiet hour to see whether it now keeps its speed?
**Why it matters:** The combined picture is the only one of the nine that misses its speed limit. Two costs
were taken out of it, and nothing but a quiet machine can say whether that was enough.
**Choices:**
- **A quiet hour, nothing else running** (recommended): the one run that says whether the whole set passes,
  and the comparison with the old build that says how much the change bought.
- **Time it while other work runs**: no waiting, but the PC in use reads this picture at 35 to 166 times its
  limit at the worst frames, which says nothing about the change.
- **Hand it over as it is**: everything that could be built and tested is built and tested, and the speed
  question stays open until somebody holds the hour.
**Recommendation:** The change is measured and proven on the busy PC only as a ratio, about a tenth faster.
Whether that clears the limit is a question about this picture's worst frames, and those can only be read
quiet.
**Question:** When can an exclusive, quiet window of about 70 minutes be held so that
`presentation:frame-load` can be compared against `10fe07bb` on its 99th percentile, and the nine-row
acceptance run judged?
**Context:** The two changes are built, tested and pushed (progress.md, T16): the sort counts every key byte
in one walk, and the frame's streams are filled in one walk instead of four. The fast check is green; the
scene draws exactly the counts and the picture it drew before, with 0 bytes on its frame thread. The paired
run on the busy PC (`bench presentation --only presentation:frame-load --against 10fe07bb`, 12 pairs) read a
median pair ratio of 0.912. The 99th percentile and the acceptance's exit code are the two things that need
the quiet machine. Baseline-quality runs are exclusive across epics (goal.md, *Dependencies*), so the other
lanes stop first.
**Options:** The window, in order. Run every command from this worktree, **inside the agent job** (16 logical
processors), Release.

1. `dotnet run --project src/Economicon.Cli -c Release -- bench presentation --only presentation:frame-load --against 10fe07bb --json > tmp/window-5/against.json`
   - about 70 minutes, 12 alternating pairs. **What must be true:** `medianRatio` below 1, and the head
   build's 99th percentiles lower than the base build's, pair by pair.
2. `dotnet testmods/TestMod.Presentation.Bench/bin/Release/net10.0/TestMod.Presentation.Bench.dll bench presentation-acceptance --pictures tmp/window-5/pictures --json > tmp/window-5/acceptance.json`
   - about 4 minutes, repeated a few times. **What must be true:** it exits 0, with `presentation:frame-load`
   under 6.9 ms at the 99th percentile in every pass and no other row beyond its tolerance.
3. If the combined picture still misses, the window's numbers go in progress.md, the task stays open and
   nothing is loosened or re-recorded (goal.md, *Performance*).
**Answer (orchestrator, 2026-12-24):** the quiet window was held. The change makes the picture about 3 % faster and does
not make it keep its limit on every run, so the work goes on (T16, progress.md).

## A17 (T17, 2026-12-24): The frame's map of glyph places is made as big as the atlas could ever fill it

**Question:** What size does the frame thread's map of where each glyph sits get, so that taking in arriving
glyphs never grows it on the frame thread?

**Options:**
- A round number (8,192 was the probe that proved the cause): no arithmetic, but nothing says it is enough, and
  a scene with a larger atlas would grow it again on some frames and not others - the same flake, moved.
- What the pages have room for, by area: a glyph with anything to draw is at least a pixel square, so padded it
  takes `(1 + 2 x padding)` squared of a page and no page holds more than its area divided by that. For the
  combined scene's atlas (256 pixels square, padding 1) that is 7,281 glyphs; for the 512-pixel atlases the UI
  and text scenes use, 29,127, which is about 1.4 MB of map made once when the scene opens and never again.
- Counting the padded boxes along each axis instead (42 x 42 for a 128-pixel page): a slightly smaller number,
  but it is not a bound - rectangles of mixed sizes do not have to line up in a grid - so it could be too small.

**Chosen:** the area bound, as `GlyphAtlas.GlyphsItHasRoomFor`. It is the only one of the three that is a real
bound and it needs nothing but the numbers the atlas was built with. A glyph with nothing to draw (a space) is
cached without taking room on a page, so enough of those are the one way past the bound; taking one in is left
out when the map is full, which costs nothing, because a glyph the map cannot hold draws nothing anyway and is
asked for again like any the frame thread did not keep up with. A test covers that boundary.

**To change it later:** the number is worked out in one place (the atlas's constructor) and read in one
(`GlyphSupply`'s constructor and its intake), so a different bound is a line each. A scene that wanted less
memory would need a smaller atlas, not a smaller map.

## A18 (T16, 2026-12-24): Owner review: a view may hand the renderer a run of sprites of one texture at once

**Question:** The combined picture's frame thread spends about 43 % of its time on the 100,000 moving
sprites, and the engine's share of that is the seven things `Renderer.DrawSprite` checks on every single
sprite (a frame is running, the pass draws sprites, the filter is one of the engine's, the texture is alive,
the pass has a camera, the texture's pixels have arrived) plus the sprite's own part of its texture. All but
the last are the same for every sprite of one texture. Should the renderer gain a second way to be given
sprites - a whole run of one pass, texture and material at once - so a view pays those checks once a run
instead of once a sprite?

**Options:**
1. **A span of sprites (`DrawSprites`), one call a texture** (chosen). The engine's public drawing surface
   gains one method. Measured in a scratch fixture in `Economicon.Render.Tests` (Release, direct3d12, RTX
   3090, 2560x1440, 100,000 sprites over 8 textures, 40 alternating pairs, the median of the pair ratios):
   moving the sprites and handing them over in 8 runs against moving them and handing them over one at a
   time, **ratio 0.724** (1,916 us a frame down to 1,400 us), lowest ratio 0.696, highest 0.805. Reordering
   alone, without the runs, bought almost nothing (**ratio 0.964**), so the gain is the checks and not the
   memory order.
2. **A run the caller opens and closes** (a `BeginSprites` scope, each sprite drawn through it). The same
   checks hoisted, with no array of sprites for the caller to keep. It needs a ref struct in the public API
   and leaves the caller's loop a call a sprite; the field would still have to walk its sprites in texture
   order, which is where its own arrays would then be strided and cache-hostile.
3. **Leave it as it is.** No public API grows, and the combined picture keeps paying 100,000 sets of the same
   seven checks a frame. The picture misses its frame budget, and the measurements name no other single cost
   in the engine's frame path of this size.

**Chosen:** the span. It is the smallest addition that removes the cost (one method, no new type), it reads
like `DrawLine`, which already takes a span, and a view that keeps its sprites as records rather than as
positions is both the natural shape for it and no more expensive to move: the whole-record move measured no
worse than moving positions alone. The per-sprite check that is really per sprite - the sprite's own part of
its texture - stays inside the loop, with a test that fails if it is hoisted out.

**To change it later:** the method would come out of `IRenderer`, `Renderer` and
`Economicon.Render/PublicAPI.Unshipped.txt`, and `SpriteField` would go back to a call a sprite with its
positions in one array and its sprites built in the draw loop. Nothing outside the engine's own benchmark
scenes uses it yet, so removing it costs one file in the engine and one in the bench. It is additive: no
existing caller changes, and `DrawSprite` behaves exactly as it did.

## Q20 (T16, 2026-12-24): Can the PC be left alone once more to time the combined picture?

**Decision:** May the combined picture be timed in a quiet hour, so it can be said whether it now keeps its
speed limit?
**Why it matters:** The combined picture is the only one of the nine that misses its limit. A third of the
work its frame does for the moving sprites has been taken out, and only a quiet machine can say whether that
is enough.
**Choices:**
- **A quiet hour, nothing else running** (recommended): the one run that says whether the whole set passes,
  and the comparison with the old build that says how much was bought.
- **Keep timing it while other work runs**: no waiting, but on a PC in use the same picture read anywhere
  from 4 to 9 at the middle frame and 9 to 98 at the worst, against a limit of about 7 - the machine's own
  noise is bigger than the change.
- **Hand it over as it is**: everything that can be built, tested and measured without a quiet machine is
  done, and the speed question stays open until somebody holds the hour.
**Recommendation:** The change is proven on a measurement of the drawing alone, repeated 40 times against the
old shape: a bit over a quarter of that work is gone. Whether that clears the limit is a question about this
picture's worst frames, and those can only be read on a quiet machine.
**Question:** When can an exclusive, quiet window of about 90 minutes be held so that
`presentation:frame-load` can be compared against `06120295` and the nine-row acceptance run judged?
**Context:** The change is built, tested and pushed (progress.md, this session's T16 entry): the renderer
takes a whole run of sprites of one texture in one call and judges the run once instead of once a sprite, and
the sprite field hands over 8 runs instead of 100,000 single sprites. The fast check is green in 91.5 s. The
scene draws every count it drew before and its picture moves less between the two builds than between two
runs of the same build. In a scratch fixture of the move and the submission alone, 40 alternating pairs, the
median pair ratio is 0.724 (1,916 us a frame down to 1,400 us). What a busy PC cannot settle is the 99th
percentile of a whole run: the built-in 12-pair comparison stopped in pair 10 when a pass ran past its
allowance, and five pairs run by hand read a median pair ratio of 0.853 with two of five going the other way.
Baseline-quality runs are exclusive across epics (goal.md, *Dependencies*), so the other lanes stop first.
**Options:** The window, in order. Run every command from this worktree, **inside the agent job** (16 logical
processors), Release.

1. `dotnet run --project src/Economicon.Cli -c Release -- bench presentation --only presentation:frame-load --against 06120295 --json > tmp/window-6/against.json`
   - about 90 minutes, 12 alternating pairs. **What must be true:** `medianRatio` below 1, and the head
   build's 99th percentiles lower than the base build's, pair by pair. If a pass runs past its allowance
   again, the five-pairs-by-hand shape in progress.md is the fallback and its numbers go in the entry.
2. `dotnet testmods/TestMod.Presentation.Bench/bin/Release/net10.0/TestMod.Presentation.Bench.dll bench presentation-acceptance --pictures tmp/window-6/pictures --json > tmp/window-6/acceptance.json`
   - about 4 minutes, repeated a few times. **What must be true:** it exits 0, with `presentation:frame-load`
   under 6.9 ms at the 99th percentile in **every** pass and no other row beyond its tolerance.
3. If the combined picture still misses, the window's numbers go in progress.md, the task stays open and
   nothing is loosened or re-recorded (goal.md, *Performance*).
**Answer (orchestrator, 2026-12-24):** the quiet window was held. The combined picture now keeps its speed limit in every
one of three runs, with room to spare: 5.6 at the worst hundredth of frames against a limit of 6.9, where the old build
read 6.5 to 6.9.

## A19 (T18, 2026-12-25): The engine's own description now says how many processors the run may use
**Question:** How does a test of a started `econ` know the job-thread default that run should print, when the
process it starts is not always given the processors the test host has?
**Options:** (a) Print the logical processors the run counted beside the job threads in `econ info --json`, and
hold the line to the rule between them (the processors less one). The one JSON line is still the same bytes from
the JIT and the NativeAOT build on one machine, which is what CI compares, and the number that decides the
thread count becomes visible to an agent reading the line instead of implicit. (b) Fix the processors the
started run may use (the runtime reads `DOTNET_PROCESSOR_COUNT`) and keep comparing with the test host's own
count. Nothing is printed that was not printed before, but the line then says nothing about the machine it was
really read on, and the rule is held only at a count no run uses. (c) Read the processors back from the child's
affinity mask: `AllowedProcessors.OfThisProcess` exists, but .NET cannot read an affinity mask on macOS, which
the gate runs.
**Chosen:** (a), with (b) beside it as a second test: the line now carries `logicalProcessors`, the process test
holds `jobThreads` to the processors that line reports less one, and a second test starts a run told it has four
processors and holds the line to four and three. That second one fails whichever way the machine the test host
is on is confined, which is what the old assumption could not do.
**To change it later:** one field out of `EngineDescription`, and two test expectations back to the host's own
count. Nothing reads the field by name.

## A20 (T19, 2026-12-25): A waiting control is bounded by the simulation's own loop, not by a span of clock
**Question:** What bounds a control client's wait for an answer, now that a span of wall clock makes a paused
run's acknowledgement fail whenever this PC is busy enough to keep the simulation thread off a core for five
seconds?
**Options:** (a) Count the frames the waiting client itself draws. Nothing new on the host, and the number is
the client's own; but the frame thread and the simulation thread are starved separately, so a client drawing
fast beside a starved simulation refuses a healthy run - the same flake in another shape. (b) Count the passes
the simulation makes of its own loop (`GameHost.SimulationPasses`, new). Every control is answered on the first
pass that reads it and a step on the pass that runs its last tick, so a simulation that went round its loop 64
times without answering and without reaching a tick is a run that is refusing, whatever the PC is doing; a
simulation that makes no pass at all is not bounded by this at all, which is why a wall-clock backstop stays,
at 30 seconds, for a thread that is not being run. (c) Keep the clock and widen the span. It would have to be
widened again for the next busy day, and it never distinguishes a starved thread from a stuck run.
**Chosen:** (b). `DrivenTicks.PumpUntil` now refuses on 64 passes without an answer, and separately on 30
seconds with no pass at all, each with a message that says which of the two it caught. The step case keeps its
old progress signal beside it: a new tick resets the count, so a run-to over many ticks is never refused for
its length. One cost: a step on a run that cannot advance (a session waiting on a turn that never comes) is now
refused after those 64 passes, about a quarter of a second, instead of after five seconds. The client is told
the same thing either way, and the frames go on being drawn while it waits.
**To change it later:** one constant in `DrivenTicks`, or the two checks back to one span of clock. The host's
pass count is one `Volatile.Write` on the simulation thread and nothing else reads it.
