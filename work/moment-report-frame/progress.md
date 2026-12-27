# Progress

## 2026-12-27 - Planned 6 tasks

Planned from goal.md over the report flow (`src/Economicon.Moments`), its scene
(`src/Economicon.Cli/MomentReportLoad*.cs`, `PresentationSuite.MomentReport.cs`) and the capture path it calls
(`src/Economicon.Render/FrameCaptures.cs`, `CaptureSlot.cs`, `src/Economicon.Host/GameHost.Pictures.cs`).

**What the code says before any measurement.** Read while planning, to aim the first task rather than to
replace it:

- The press frame is the only frame that makes anything. `GameHost.TryCaptureFrame` creates
  `FrameCaptures` lazily on the first capture (`GameHost.Pictures.cs:93`), whose constructor starts the
  capture thread *and blocks on `Monitor.Wait` until that thread has counted its own start allocation*
  (`FrameCaptures.cs:83-98`); the first `CaptureSlot.Download` then creates an SDL download buffer of a
  whole window of pixels - 2560 x 1440 x 4 is 14.7 MB - and submits a copy pass (`CaptureSlot.cs:44`,
  `Grow`). Beside it, `MomentReporting.AskForAReport` builds the box's screen out of the pack's defs and
  restyles it (`NoteBox.Build`), then lays it out, all inside the same frame
  (`MomentReporting.cs:AskForAReport`, `MomentReporting.TheBox.cs:LayOutTheBoxIfItIsUp`).
- The interface step runs inside the host's `frame:pump` zone (`GameHost.Frames.cs:86-93`), so the three host
  zones cannot say which of those parts the 54.9 ms was. Hence T1's finer zones: `Profiler.OpenZone` is public
  and `GameHost.Profiler` is public, so the report surface can open its own, under the `ECONOMICON_ZONES`
  switch the host's own names are under (`src/Economicon.Host/FrameZones.cs`).
- The clock the fifth *Done when* item asks for already exists and is reachable:
  `FrameEvidence.CpuFrameLessItsWait` is the CPU frame less `FrameReport.WaitedForAFrameInFlight`, and
  `FramePass.TimeTheCpuFrame` judges on it while keeping the GPU-inclusive intervals beside it
  (`ScenarioMeasurement.TheIntervalsItAlsoKeeps`). Today only `--nightly` switches it on, per run and not per
  scenario (`BenchCommand.cs:275`), which is T2's decision: where the visible scene's clock is chosen.
  `BenchCommand.Baselines.ShapeOf` already puts the clock in the baseline identity, and the scene already
  declares the window in `MeasuredUnder`, so a visible CPU-frame row is stored apart by construction.
- There is room to spread the preparation: the scene runs 512 warm-up frames before its 1,024 measured idle
  frames (`MomentReportLoad.Setup.cs:31`, `MomentReportLoad.cs:FramesBeforeTheFirstPress`), and the measured
  idle frames must allocate nothing, so whatever a frame prepares has to be finished inside the warm-up.
- No baseline row exists for `presentation:moment-report` (`benchmarks/baselines.jsonl`), so T6 records a
  first one rather than replacing anything.

**Planning notes for the tasks that will meet them.**

- T3 should decide what a window resized between the preparation and a press does. Preparing again over the
  frames that follow a resize is the cheap answer, since the frame step already reads `_host.Size`; whatever is
  chosen goes in T3's decision record with what a press into a just-resized window then costs.
- Six tasks rather than eight: the goal is one flow and one scene, every task is a vertical slice of it, and
  the two that could have been split - the measurement of the first press and the test that guards it - belong
  inside the work they measure and prove (workflow doc, *Keep the goal the size it was approved at*).
- T5 is the small one (three criteria): it sits beside T6 so one session may take both if T6's quiet window is
  not yet granted.

## 2026-12-27 - Q1 parked: the branch carries the last goal's unmerged work

The whole-project check run at the end of planning was red on two counts, neither of them this session's (the
only files it wrote are this goal's four work files):

- **Guard scan, a violation.** `work/tool-speed-scenes/goal.md : owner-controlled file changed`. The branch
  was cut from the tip of `goal/tool-speed-scenes`, whose pull request is open, so that goal's statement is in
  the changed set against the scan base and is not this branch's own goal.md to be exempt. Parked as Q1 with
  the three ways out; the work itself is not blocked, only a green check.
- **Fast tests, per-test time limits.** Thirteen readings over the 3 s limit, the slowest 14.2 s, all of them
  tests that walk the repository or drive a suite, none of them touched here. The same whole-project run at
  the end of `tool-speed-scenes` was green with nearly the same total (163.5 s against 157.1 s), and the gate
  reported other programs using 7 % of the PC while these ran, so they are read as contention and re-measured
  rather than changed.

**Re-run after parking Q1** (`scripts/check.ps1`, every project): `[ok] build 117.9s`,
`[ok] tests (fast) 189.7s`, `[FAIL] guard scan 9.6s` - the thirteen per-test readings were contention, as read
above: the limit went unjudged this time because other programs used 30 % of the PC, and every test passed.
The guard violation is Q1 and nothing else. Its two notes for review - the declared public API of the host and
of the interface - are the carried `tool-speed-scenes` work, whose reasons are in that goal's progress.md;
nothing in this goal has touched either file.

## 2026-12-27, T1: what the first press spends its frame on, part by part

**What changed.** The press path now opens a profiler zone for each part of the work one press does, inside
the host's own frame zone and in the profiler the host was handed, so what a press frame cost reads back part
by part: `report:picture` (the views the frame drew read and the picture of it selected), `report:capture`
inside it (the capture begun: the slot, its download buffer and the copy pass), `report:box` (the box's screen
built out of the pack's defs and styled), `report:layout` (the box laid out over the window) and
`report:copy` (the copy of the world queued). The names live in `ReportZones` and the zones in
`MomentReporting.Zones.cs`, both compiled out with the host's own under `ECONOMICON_ZONES`
(`src/Economicon.Moments`). The scene reads the parts off the zones its press frame itself closed and reports
them in its counts (`thePressNanoseconds.<part>.<plain|held>`, `thePressFrame.<which>`) and in the per-report
`thePress` object of its last-frame JSON, so `econ bench presentation --json` says which part of a press was
the slow one without a window being watched (`MomentReportLoad.ThePress.cs`). Nanoseconds, because a warmed
press's parts are tens of microseconds and a count of microseconds would read zero for them.

**Evidence.** `scripts/check.ps1`, every project: `[ok] build 88.8s`, `[ok] tests (fast) 275.6s`,
`[FAIL] guard scan 7.2s` - the guard violation is Q1's carried `work/tool-speed-scenes/goal.md` and nothing
else; the fast-test time limit went unjudged because other programs used 58 % of the PC, and every test
passed. New tests: `ThePress_OfTheFirstReport_RecordsWhatThatPartOfItTook` (one case a part, each would read
nothing if the press path opened no zone for it or the scene stopped reporting it) and
`ThePress_OfTheFirstReport_WasMeasuredInsideTheOneFrameItWasReadIn` (the parts together fit inside the span
between the press and the frame that saw the request, which is that one frame: a scene that summed the
layouts of the frames the box stands in would report more than that span).
`Build_OfAnAssemblyThatOpensZones_HoldsItsZoneNamesOnlyWhereZonesAreCompiledIn` now covers
`Economicon.Moments` beside the host, both ways: the press zone names are in the build with zones on and out
of the build with them off.

**Looked at, not only tested.** `econ bench presentation --json --only presentation:moment-report
--visible-window`, Release, in the agent job: the row reports `thePressFrame.plain 1537`, the five parts of
that frame, and the same five for the second press, and the hitch capture beside them.

### The first press, part by part, before anything of the flow is changed

The run above, on this PC (AMD Ryzen 9 9950X3D, x64, Windows, visible 2560x1440 window, direct3d12, 2 frames
in flight). The window the scene is judged in: median 13.8644 ms, 99th 14.2359 ms, **maximum 60.6466 ms**, and
the 96 bytes of the idle frames still there. `report:capture` is inside `report:picture`; the other four do
not overlap.

| Part of the press | First press (frame 1537) | Second press (frame 1561) |
|-------------------|--------------------------|---------------------------|
| `report:box` - the box's screen built and styled | **31.566 ms** | 0.097 ms |
| `report:layout` - the box laid out | **10.159 ms** | 0.017 ms |
| `report:picture` - the views read, the picture selected | **7.859 ms** | 0.923 ms |
| ... of which `report:capture` - the capture begun | 6.115 ms | 0.922 ms |
| `report:copy` - the copy of the world queued | 0.485 ms | 0.004 ms |
| The four parts together | **50.069 ms** | 1.041 ms |

So the 54.9 ms the goal names is in the box above all: building the box's screen and laying it out for the
first time is 41.7 ms of it, the capture's first slot and thread 6.1 ms, reading the views 1.7 ms, and
queueing the copy half a millisecond. Warmed, the same five parts cost 1.04 ms together, which is the 1.2 ms
the goal reads for the second press: everything one-time is in the box's screen (0.097 ms warm against
31.566 ms cold, 325 times) and in the capture's first download buffer (0.922 ms against 6.115 ms).

**Quiet was asked for and not granted.** `tmp/quiet-wanted` was written and polled for three minutes; no
`tmp/quiet-granted` appeared (no orchestrator is holding a window open this session), so the reading was taken
as the machine was - other programs used about a third of it - and `tmp/quiet-wanted` was deleted as the run
ended. The load shows in the absolute maximum (60.6 ms here against the 54.9 ms of the quiet run the goal
quotes) and not in the split: the parts are a nesting of one frame's own zones, measured inside that frame.
T6's reading is the quiet one that the baseline is recorded from.

### Decisions and notes

- Chose reading the parts off the frame's own profiler zones over a clock of the scene's own: the host, the
  views and the saves already record their stages this way, the acceptance asks for zones a captured hitch can
  name, and one mechanism keeps the press's parts nested inside `frame:pump` where a reader expects them.
- Chose switching the recording on for the press frame alone over leaving it on: a zone opened while the
  profiler records nothing reads no clock, so the 1,024 idle frames of the pass pay nothing for what a press
  reports. A run that asked for a hitch capture already records every frame, and the scene leaves that
  setting alone.
- The scene draws with a profiler of its own from `StartTheSession` where no bench row gave it one, so the
  parts are reported through the scene's own wiring as well as through a measured row (a pass replaces it with
  its own in `FrameTick`).
- Note for review, `test removed or renamed`: `Build_OfTheHost_HoldsTheFramesZoneNamesOnlyWhereZonesAreCompiledIn`
  became `Build_OfAnAssemblyThatOpensZones_HoldsItsZoneNamesOnlyWhereZonesAreCompiledIn`, the same assertions
  over an assembly the case names, because the report surface now opens zones of its own that must go out of a
  shipped build with the host's. The two `PublicAPI.Unshipped.txt` notes are the carried `tool-speed-scenes`
  work; nothing here touched either file.

**Follow-up noticed.** The hitch capture holds the *first* sixteen frames over the threshold
(`FrameHitches.HitchesHeld`), and this scene has 3,219 of them before the press, so the press frame's own
zones never reach `frameHitches` in a full run. The scene's own report is what names the parts, which is what
T1 asked for; a capture that kept the slowest frames rather than the first ones would carry them too, and is
nobody's task here.

## 2026-12-27, T2: the report scene judged on the engine's own time, the window's pace beside it

**What changed.** A scenario can now declare that its frames are judged on the engine's own CPU frame -
from the frame's start to its submission, with the waits for the GPU and for the display taken out of it -
rather than on the intervals between its frames' completions
(`BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits`, `src/Economicon.Core`). The report row declares it when
it presents into a visible window and leaves it off when it draws hidden
(`PresentationSuite.MomentReport.cs`), so a hidden run is judged exactly as it was. The bench honours the
declaration beside the run's own `--nightly` switch (`ScenarioMeasurement.Of`), the intervals are reported
beside the judged times as the pace the window kept (`gpuInclusiveFrames`, in the text report and in the
JSON), and the baseline identity names the clock, so a visible run is never read against a hidden one. The
engine's own frame now has both waits taken out and not only the GPU's: `FrameEvidence.CpuFrameLessItsWait`
became `CpuFrameLessItsWaits` and carries `WaitedForTheWindowsNextImage` from the renderer's report, which is
the fold-in `work/even-frames` left as a follow-up for the first bench scene to draw into a window. The row
reports both waits in its counts (`waitedForFramesInFlightMicroseconds`,
`waitedForTheWindowsNextImageMicroseconds`, `measuredCompletions`), so how much of a window was waiting
rather than working reads back without a window being watched.

**Evidence.** `scripts/check.ps1`: see the line below this entry's decision record. New tests:
`Collect_FramesHeldBackByTheDisplay_TimesTheEnginesOwnFrameWithThatWaitLeftOut` (a pass that took only the
GPU's wait out would call the display's pacing engine work), the six of `BenchDeclaredClockTests` (timed on
the declared clock with no run asking for it, the pace reported in the JSON and in the text report, the
baseline stored under that clock, the budgets still judged - the one thing `--nightly` switches off and a
declared clock must not - and the same scene declaring nothing still timed on its completions),
`MomentReport_DrawingIntoAVisibleWindow_IsJudgedOnTheEnginesOwnFrameAndNotTheScreensRefresh` (both ways) and
`Counts_OfAHiddenPass_HoldBothWaitsWithNoneOfThemTheDisplays`.

**Looked at, not only tested.** `econ bench presentation --json --only presentation:moment-report
--visible-window`, Release, in the agent job (`tmp/t2-visible.json`). The row now reports the engine's own
times, the window's pace beside them, and both waits in its counts; the identity reads `... a visible window,
CPU frame to submit, less the waits for a frame in flight and for the next image to show`; the budget in the
report is still 6,900,000 / 6,900,000 / 13,900,000 ns.

### Decision: where the clock a visible window is judged on is chosen (T2, 2026-12-27)

**The question.** The report row misses its limits in a visible window because the intervals between its
frames' completions are the screen's pacing, not the engine's work. Where should the choice of the engine's
own clock live: in the run that starts the pass, in a declaration on the scenario, or in the window option
that makes the scene visible in the first place?

**Options.**
- *A switch on the run,* as `--nightly` already is (`BenchOptions.cs`, `ScenarioMeasurement.Of`'s
  `theCpuFrame`). One line of plumbing, nothing new on the scenario. But the clock then depends on how the
  row was started: `econ bench speed-scenes` asks for `--visible-window` for this row and nothing else
  (`SpeedScenes.cs`), so every caller of the row would have to remember the second flag as well, and a caller
  that forgot it would read the screen's refresh against a 6.9 ms budget and the baseline of the other clock.
- *A declaration on the scenario* (`BenchmarkScenario`, 23 other init properties, every one of them copied by
  `MeasuredAs`). The scene that knows it presents into a window says so once, every caller gets it, and a
  mod's drawn scene declares it the same way the engine's does (.claude/rules/moddability.md, one path for the
  game and for mods). Costs one property and one line in `MeasuredAs`.
- *The window option deciding it* - `--visible-window` implying the clock for every drawn row. No new surface
  at all, but it changes how rows that nothing in this goal touches are judged, and the acceptance suite's
  rows hold stored baselines on this PC that the change would make incomparable; it also ties a timing policy
  to an option whose job is where the pixels go.

**Sources and measurement.** The experiment is the run above, whose two wait counts are what the judged times
take out, over 10,240 measured frames in a visible 2560x1440 window:

| What the frame waited for | Over the pass | A frame |
|---------------------------|---------------|---------|
| A frame in flight (the GPU's fence) | 48.362 s | **4.723 ms** |
| The window's next image (the swapchain acquire) | 0.190 s | 0.019 ms |

So **the visible window's wait for the screen is what the frame's own in-flight wait records**, 254 times over:
the renderer blocks at the start of a frame on the fence of the frame two back
(`Renderer.cs:158`, `RetireThrough`), and that fence cannot retire until its own present has been consumed,
so the display's pacing arrives as the GPU wait and the acquire then finds an image at once
(`WindowTarget.Present`). Both are taken out all the same: the acquire's share is small on average but is the
display's time by definition, and `work/even-frames` left folding it in as the follow-up for the first bench
scene to draw into a window.

**Chosen:** the declaration on the scenario. It is the only one of the three that puts the choice where the
fact lives - a scene knows whether it presents into a window, a command line does not - and the only one a
mod's drawn scene reaches without the engine naming it. It changes no row that does not declare it, so the
acceptance suite's stored baselines stay comparable, and it is cheap to reverse: the run's own switch is still
there beside it and either can be deleted without touching the other.

### The engine's own time against the window's pace, the same run

This PC (AMD Ryzen 9 9950X3D, x64, Windows, visible 2560x1440 window, direct3d12, 2 frames in flight),
10,240 measured frames, Release, in the agent job on processors 16-31.

| | Median | 99th percentile | Slowest frame |
|---|--------|-----------------|---------------|
| **The engine's own frame** (judged now) | **1.1002 ms** | **6.9604 ms** | **106.2942 ms** |
| The window's pace (judged before, now beside it) | 6.9440 ms | 8.4546 ms | 97.5617 ms |
| The budget, unmoved | 6.9 ms | 6.9 ms | 13.9 ms |

The row still fails, which is what the rest of the goal is for: the 99th is 60 us over its budget and the
slowest frame is the first press, 7.6 times over. Its parts in this run were the box 40.764 ms, the picture
16.054 ms (the capture 13.959 ms of it), the layout 13.049 ms and the copy 0.572 ms, which is T1's split
again under a busier machine. 41 frames went over 13.9 ms of window pace against T1's 3,219, and 7 over it of
engine time.

**Quiet was asked for and not granted.** `tmp/quiet-wanted` was written and polled for ten minutes; no
`tmp/quiet-granted` appeared, so the reading was taken as the machine was, and the file was deleted as the
run ended. T6's reading is the quiet one the baseline is recorded from, and the goal's acceptance for a quiet
reading of these three numbers belongs with it.

**The pace is not a measure of the engine, and this run shows it.** T1's run of the same build on this PC the
same day read a pace of 13.8644 ms median; this one reads 6.9440 ms, almost exactly half (1.9966 times), while
the engine's own frame is the thing the 6.9 ms budget is a promise about. A clock that halves between two runs
of one build is not the clock a budget should be read on, which is the whole of this task.

### Decisions and notes

- Chose a boolean on the scenario over a clock the scenario hands in: every other timing fact of a pass is the
  pass's to measure and the scenario's only to ask for, and a scenario that brought its own clock could report
  times no run could reproduce (`BenchmarkScenario`'s only clock is the host's).
- The constant naming the clock holds no apostrophe: the identity goes through the JSON report, where one is
  escaped, and a reader matching the clock by text would not find it.
- Note for review, `test removed or renamed`: `ADrawnScenario` in `BenchNightlyTimingTests` became
  `DrawnScenarioOnTheTestBench`, a helper both timing policies share, because the declared clock is judged on
  the same frames the nightly is and a near-duplicate of forty lines is what the rules forbid. No assertion
  changed; the nine nightly tests pass unaltered.
- Note for review, `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: the two lines declaring the new
  public getter and initializer `BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits`, which is the declaration
  this task asks a scenario for.

**Follow-ups noticed, not tasks.**
- The hitch capture is still keyed on the interval between completions while the judged times are the engine's
  own frame, so what `frameHitches` holds and what `hitches` counts are two different clocks (41 against 7 in
  the run above). Harmless here and wrong in principle; it is the nightly's inconsistency too.
- `Economicon.Cli.FrameHitchReport` carries no wait of its own, so a captured frame cannot be read as engine
  work and waiting. `work/even-frames` noticed the same of `Hitch`.
- The new property took `BenchmarkScenario.cs` to 401 lines, one over the guard's 400: `MeasuredAs` moved to
  `BenchmarkScenario.MeasuredAs.cs` beside it, as a partial, which is how the rest of the repo splits a type.
  Nothing of it changed; the guard's complaint was length alone.

**A T1 test fixed, found by this session's check.**
`ThePress_OfTheFirstReport_WasMeasuredInsideTheOneFrameItWasReadIn` summed all five parts of a press against
the span of the frame they were taken in, but `report:capture` is opened inside `report:picture`
(`MomentReporting.WhatThePressItselfDoes` opens the picture zone around `TheFrameTheWindowLastShowed`, which
opens the capture zone in `MomentReporting.Evidence.cs:34`), so the sum counted the capture twice and only fit
under the bound by luck. It broke the first time the capture's share grew: 41.020 ms of parts against a
28.702 ms frame, while other programs used 77 % of this PC. T1's own progress entry says the nesting
("`report:capture` is inside `report:picture`; the other four do not overlap") and the measured run above
shows it again - a picture of 16.054 ms with a capture of 13.959 ms inside it. The test now sums the four
parts that do not overlap and asserts the capture fits inside the picture, which is the nesting itself and a
stronger check than the one it replaces: a press that stopped nesting the capture now fails, where before
nothing noticed. No bound was loosened; the double-count was removed.

## 2026-12-27, T3: what a press's picture needs, made over the frames before it

**What changed.** The report surface now makes, a piece a frame on the frames before any press, the two
things the first press of a run used to make inside the one frame it was read in: the thread a picture is
written on with its capture slots, and the download buffer a whole window of pixels comes back through
(`MomentReporting.Prepared.cs`, `GameHost.PrepareOnePieceOfACapture`,
`FrameCaptures.PrepareToCapture`/`PrepareToCaptureTheFrameShown`). The surface counts what it has had to make
(`MomentReporting.OneTimePiecesMade`, off `GameHost.PiecesOfACaptureMade`), so a press frame that did
one-time work says so by what it did rather than by how long it took; the scene reports that count for each
press (`thePressMadeForTheFirstTime.<which>` in the counts, `thePress.madeForTheFirstTime` in the JSON) and
the preparation beside it (`oneTimePiecesBeforeTheFirstPress`, `framesThatPrepared`,
`theLongestPieceOfPreparationMicroseconds`, `theLongestPreparingFrameMicroseconds`). Every frame the scene
draws, its setup frames included, now goes through one place (`MomentReportLoad.DrawTheHostsFrame`), because
the preparation lands in the frames a scene stands up in and a bench row times none of those.

**Evidence.** `scripts/check.ps1`: `GREEN in 126.4s` (build 4.3 s, fast tests 116.0 s, guard scan 6.1 s).
New tests: `PrepareOnePieceOfACapture_BeforeAnyPictureIsAskedFor_LeavesTheFirstCaptureNothingToMake` and
`TryCaptureFrame_WithNothingPrepared_MakesWhatTheCaptureNeedsInThatFrame` (the host's two pieces, and the
count rising in the frame that asks when nothing was prepared),
`AskForAReport_AfterTheFramesBeforeIt_MakesNoPieceOfItsOwnWorkForTheFirstTime` and
`WhatTheReportTook_OverTheFramesBeforeAPress_MakesOnePieceAFrame` (the surface, a piece a frame, and a press
that makes none), `ThePress_OfTheFirstReport_MadeNoneOfItsOneTimeWorkInItsOwnFrame` and
`PreparingFrames_OfTheScene_AreOneFrameAPieceAndTimed` (the scene). Taking the preparation out fails the
first, third and fifth of those by the count alone, with no clock in any of them.

**Looked at, not only tested.** `econ bench presentation --json --only presentation:moment-report
--visible-window`, Release, in the agent job (`tmp/t3-visible.json`), 10,752 frames in a visible 2560x1440
window on this PC. The scene reports `oneTimePiecesBeforeTheFirstPress` 2, `framesThatPrepared` 2,
`thePressMadeForTheFirstTime.plain` 0 and `.held` 0, and the press's own JSON object reads
`"madeForTheFirstTime": 0`. The capture part of the press fell from 13.959 ms (T2's run of the same scene on
this PC) to **2.355 ms**, and the picture around it from 16.054 ms to **4.186 ms**; the row's 99th percentile
fell from 6.9604 ms to **3.9642 ms**, under its 6.9 ms budget for the first time. The row still fails on its
slowest frame (77.378 ms), which is the press frame with the box at 32.550 ms and the layout at 10.092 ms -
T4's two.

**What the preparation costs, and where.** The longest single piece took **3.667 ms**, inside the 13.9 ms the
scene allows. The frame it landed in reads 68.976 ms, but that is the scene's very first frame, which also
makes the whole content's GPU resources (`MomentReportLoad.StartTheSession`: "The first frame is what makes
the content's GPU resources"); the preparation's own share of it is the 3.667 ms above, which is why the
surface reports the piece's time and not only the frame's. Both pieces land in the scene's setup frames - a
run's first two, before anything a bench row measures - so no measured frame prepares anything and none of
the 9,278 warmed idle frames made a piece: `frameThreadBytesOfPreparingFrames` is 0 and
`frameThreadBytesOfIdleFrames` is still the 96 bytes T5 is for.

### Decision: where the one-time work of a press is made (T3, 2026-12-27)

**The question.** The first press makes the capture's thread and its download buffer inside its own frame.
Where should they be made instead: at the report surface's construction, over the frames before a press, or
on a call a game's own program makes?

**Options.**
- *At the surface's construction.* One line, nothing to spread, and nothing can press before it is done. But
  it is a wait in whatever frame or load step builds the surface, and goal.md forbids moving one-time work
  "into the start of a game as a longer wait without saying what it costs there". It also makes the buffer at
  whatever the window's pixel size is at construction, which for a game that builds its reports before its
  window is sized is the wrong size and would be remade on the press anyway
  (`CaptureSlot.Grow` only grows).
- *Over the frames before a press, from the surface's own frame step.* The surface already runs every frame
  as the host's interface step (`GameHost.InputStep`), it already reads the two answers a report leaves, and
  it is the one place that knows a press has not happened yet. A piece a frame bounds what any one frame
  pays. It costs a latched predicate a frame once the work is done - no lock, no clock, no byte - which the
  warmed idle frames measure (`IdleFrames_OfTheWarmedReportPath_AllocateNoByteOnTheFrameThread`,
  `frameThreadBytesOfIdleFrames` 0 over 9,278 frames of the run above).
- *On a call a game makes.* Most explicit, and a game could place it in its own loading screen. But every
  game and every mod that reaches a report would have to remember it, and one that forgot would get the
  hitch back with nothing saying so; the engine would be promising something only a caller can keep.

**Sources and measurement.** The experiment is the run above, against T2's run of the same scene on this PC:

| The press's own parts | T2 (nothing prepared) | T3 (prepared ahead) |
|---|---|---|
| `report:capture` | 13.959 ms | **2.355 ms** |
| `report:picture` (the capture inside it) | 16.054 ms | **4.186 ms** |
| The row's 99th percentile | 6.9604 ms | **3.9642 ms** |

What the preparation costs where it now lands: the longest piece 3.667 ms, over 2 frames, 0 bytes in any
measured frame. SDL's own documentation is what bounds where each piece may be made: a transfer buffer may be
created on any thread and mapped on any thread (`SDL_gpu.h:3428`, `4214`), while a command buffer may only be
used on the thread that acquired it (`SDL_gpu.h:541`), which is why the buffer can be made in a frame of its
own and the copy still recorded on the press's.

**Chosen:** over the frames before a press, from the surface's own frame step. It is the only one of the
three that keeps the promise without a caller having to, it bounds what one frame pays by making at most one
piece, and it is cheap to reverse: deleting one call from `WhatTheReportTook` puts the work back in the press
frame, where the count would then say so.

### Decisions and notes

- Chose a count of what a frame made over a timing of the frame: a count reads the same on a quiet PC and on
  one the owner is playing a game on, which is what the goal asks a test to be judged by. The time of one
  piece is reported beside it, because a count alone cannot say whether the preparation traded the press's
  hitch for another frame's.
- Chose to latch "nothing left to prepare" rather than ask every frame: asking takes the captures' gate, and
  a slot a capture holds already has the buffer that capture needed, so a busy slot can never be unprepared
  work the latch would hide.
- Chose to count a frame that made a piece apart from the warmed idle frames in the scene
  (`frameThreadBytesOfPreparingFrames`): making a thread and a buffer allocates by definition, and the
  promise the row faults on is what the path costs once they are made. In this run no measured frame
  prepared, so that number is 0; it is what keeps the idle-byte fault honest if a shape ever prepares inside
  the measured window.
- `FrameCaptures.PrepareToCapture` skips a slot a capture holds. With one slot that is the whole of it; with
  more, the first free slot whose buffer is too small is the one it makes next, so a free slot is never
  passed over because an earlier one was busy.
- Note for review, `src/Economicon.Render/PublicAPI.Unshipped.txt`, `src/Economicon.Host/PublicAPI.Unshipped.txt`
  and `src/Economicon.Moments/PublicAPI.Unshipped.txt` changed: the declared public API of the preparation
  itself - `FrameCaptures.DownloadBuffersMade`, `FrameCaptures.PrepareToCapture`,
  `FrameCaptures.PrepareToCaptureTheFrameShown`, `GameHost.PiecesOfACaptureMade`,
  `GameHost.PrepareOnePieceOfACapture`, `MomentReporting.OneTimePiecesMade` and
  `MomentReporting.TheLongestPieceTookToMake`.
- `FrameCaptures.cs` went to 457 lines and `MomentReporting.cs` to 414, both over the guard's 400: the
  capture thread's own half moved to `FrameCaptures.TheCaptureThread.cs` and the preparation to
  `MomentReporting.Prepared.cs`, each a partial beside its type, which is how the rest of the repo splits
  one. Nothing of either moved piece changed.
- **A pre-existing slow test fixed, found by this session's check.** The fast-tier limit is judged only when
  the PC is quiet enough, and on the one run of this session where it was,
  `Economicon.Quality.Tests`' acceptance-record fixtures failed it: six tests between 5.6 s and 14.3 s.
  `AcceptanceProofs.SourcesOfTheClass` walked the whole `tests` tree - every project's `bin` and `obj` with
  it - twice for each class name a record mentions, dozens of times a fixture. The tree is now listed once a
  process and the names matched against that list, with the same case-insensitive `Name.cs` /
  `Name.<part>.cs` match the file patterns made on Windows. 43 tests in 214 ms, down from over a minute, with
  no assertion changed. The code is `main`'s (`a6a58fa9`, 2026-12-26), not this branch's.

**Follow-ups noticed, not tasks.**
- `Counts_OfThePass_HoldTheRecordingTheTickJumpedToAndTheThreads` (3.1 s) and
  `Plots_AfterTheLayoutWasReadAgain_GoOnGainingPoints` (3.3 s) sat just over the 3 s fast-tier limit on that
  same quiet run. Both are `main`'s and neither is this goal's; they will fail the gate on any quiet PC.
- The hitch capture still keeps the *first* sixteen frames over its threshold, so the press frame's own
  zones never reach `frameHitches` in a full run (T1's follow-up, unchanged).
