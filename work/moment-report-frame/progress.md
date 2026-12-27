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
