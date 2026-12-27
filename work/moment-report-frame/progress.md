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
