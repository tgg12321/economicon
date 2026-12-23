# Progress

## 2026-12-22: Planned 10 tasks

goal.md has ten *Done when* items, each with four to six separate proofs (a composition, its evidence, its
controlled tests and its numbers), so the plan runs one task per item rather than the usual six to eight: an
item's proofs belong in one session, and splitting one across sessions would leave the repo with a scene that
measures but reports nothing, or evidence for a scene that does not exist. T2 is the one task that carries a
whole item's composition together with its saving, heavy ticks and concurrency proof, because the heaviest
world is one piece of behaviour; T10 carries the recording window, the acceptance run and the sibling game's
gate, which are one quiet-window sitting.

Order follows goal.md's *Approach*: the timing foundation first (T1), then the heaviest world (T2), the
combined scene over it (T3, T4), the acceptance entry point across the whole inventory (T5), the hitch
capture (T6), the mod's own scene (T7), the baseline identities and regression policy (T8), the nightly jobs
(T9), and the owner-PC recording and acceptance last (T10), when every scene that needs a baseline exists.

Risks are met inside the task that needs the answer, as goal.md's *Risks and unknowns* asks: repeating and
lagging completions in T1, a renderer outrunning the event schedule and snapshot writers falling behind in
T2, combined-scene capacity in T3, whole-process versus frame allocation in T4, zones overwritten before
completion is observed in T6, and runner identity and software drivers in T9. None of them can stop the goal
on its own, so no task is a spike.

Three tasks begin with a decision record (workflow doc, *Decide with evidence*): completion-history
retention (T1), the hitch-retention bound (T6) and baseline identity and storage (T8). T9's looser allowance
is a measurement taken before the gate is switched on, which is its first acceptance criterion.

### Starting state

Every start dependency's code is in this worktree. `m4-sample` is on `origin/main` (samples/SampleScene.Run,
samples/SampleScene.Presentation, samples/SampleDataMod); `m4-d3d12-frame-budget` is merged into this branch
at 0d97bbc5 and carries the fence trace, the queue-depth rows and the backend and device in every frame
report; the M1 children and the full-size `core-load` are on main. `../tradegame-game` is present for T10's
gate. No task is blocked on another lane.

Surfaces the tasks build on, read this session: `PresentationSuite.Scenarios()` (input-frame, two mesh rows,
two text rows, four host rows), `EngineSuite.SpritesLoad.cs` and `EngineSuite.ArtLoad.cs` under
`engine-render`, `FramePass.cs` with its one caller `ScenarioMeasurement.cs:82`,
`Renderer.CompletedFrameTime` and `CompletedTimestamp`, `HostLoad.cs` (GameHost, loopback session,
publication hand-over, a held tick, two workers today), `EngineSuite.CoreLoadInSession.cs` and
`EngineSuite.AutosaveLoad.cs`, `HitchCapture.cs` with `ScenarioRun.Zones.cs`, `ScenarioJudgement.cs` with
`BaselineEntry.cs` and the 66-entry `benchmarks/baselines.jsonl`, `testmods/TestMod/PricingBenchmark.cs` as
the in-process mod pattern, and `.github/workflows/nightly.yml` beside ci.yml's three-OS rendering jobs.

Files these tasks will change that the workflow's *Settings and test changes are yours* rule covers, each
with its reason when it happens: `benchmarks/baselines.jsonl` (first baselines for new identities, T8 and
T10), declared `PublicAPI.Unshipped.txt` files where a scene reaches a new public surface (T1, T3, T7), and
`.github/workflows/nightly.yml` with narrow `.github/` helpers (T9). No process file is needed.

## 2026-12-23 - T1: completed-frame accounting and the whole CPU frame

**What changed.** A measuring frame pass now keeps every submission until its own GPU completion is observed,
and times the whole CPU frame rather than the renderer's part of it.

- `FrameEvidence` (new, `src/Economicon.Cli/FrameEvidence.cs`): one submission's frame number, the
  publication tick it showed, the renderer's own `CpuTimeToSubmit`, the whole CPU frame, and its draw calls,
  sprites and mesh instances.
- `FramePass` (`src/Economicon.Cli/FramePass.cs`) holds those records in four slots indexed by frame number
  and consumes completions in order, once each. A completion whose record a newer frame has taken, or one
  with no interval of its own, faults instead of entering the statistics. It exposes `Completions` and the
  slowest completed frame (`Slowest`, `SlowestFrameTime`).
- `FramePass.Tick` times the frame on the scenario's own clock, around the whole tick: the pump, the input
  state, the published rows a view reads and whatever a scene moves before `IRenderer.BeginFrame` are now in
  the frame's CPU time, which `FrameReport.CpuTimeToSubmit` covers none of. Both are reported, separately,
  beside the GPU-inclusive interval. `FramePass.Bind` and `HostLoad.Start` take the clock; the five scenes
  that bind a frame pass hand over the one their scenario was started with.
- `HostFrameReport.PublicationTick` (new public property) is the tick every view shown this frame drew, which
  the JSON already computed inline; the host row's evidence reads it per frame.
- The host row's report gains `measuredCompletions` and `slowestCompletedFrame` (submitted frame, shown tick,
  GPU-inclusive interval, CPU frame, renderer span, draw calls, sprites, mesh instances).

**Evidence.** `scripts/check.ps1`: `GREEN in 131.9s` (build 37.0s, fast tests 75.0s, guard scan 19.9s).
New fast tests, `FramePassTests` (8): completions consumed in order and once each between polls; a repeated
latest completion consumed once; measurement starting from the first measured submission with warm-up frames
already finished (no zero initial interval); the final outstanding frames drained once; a late completion
reporting its own submission's counts and shown tick; a completion with no interval faulting; a completion
whose record was overwritten faulting; and the whole CPU frame covering work before the renderer.
`FramePassAllocationTests` (2, real GPU host): the warmed frame path with the pass's bookkeeping allocates
exactly 0 bytes on the frame thread, and the same measurement catches a frame that allocates one small
object. `FrameReportTests.CompletedFrameTime_OfAPipelinedFrame_IsTheWholeSpanBetweenItsOwnObservedCompletions`:
each frame's interval is exactly the span between its own observed completion stamps, so the observer delay
the report carries is inside the interval and never taken out of it. `HostGpu` (slow, 6 passed) now also
asserts that all 2,048 measured completions were consumed and that the slowest frame's CPU frame time is at
least the renderer's own span.

**The mutation.** Reading the live report at completion time instead of the retained record (the bug this
task removes) fails three of the new tests: the late completion reports frame 3's draw calls against frame
1's completion (`Expected: 1, But was: 3`), the overwritten-record fault never fires, and the CPU frame reads
zero.

**What I looked at besides the tests.** `dotnet run -c Release --project src/Economicon.Cli -- bench
presentation --only presentation:host-10 --json` on this PC (Ryzen 9 9950X3D, RTX 3090, SDL 3.5.0,
`direct3d12`, offscreen 2560x1440, 2 frames in flight, cores 16-31 under the agent job, the owner's PC in
use): `measuredCompletions 2048`, equal to the row's measured frames, so every completion was consumed once;
`slowestCompletedFrame` frame 182, `shownTick 0`, `frameTimeMilliseconds 7.5087` - the same number as the
row's `maximumNanoseconds` of 7,508,700, which is the cross-check that the slowest completion and the
statistics come from the same frames - `cpuFrameTimeMilliseconds 7.4345` against
`cpuTimeToSubmitMilliseconds 7.4086`, so that frame was CPU-bound and the whole frame is the longer of the
two. `allocatedBytes 0`, 0 hitches, median 0.0546 ms. The row's stored baseline shows the median 10.9 % below
and the 99th percentile 26.7 % above it; stored-baseline differences are reported and not failed today
(T8 implements this goal's presentation policy), and the machine was shared while this ran.

**Notes for review.**
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: declares `HostFrameReport.PublicationTick`, the shown tick a
  measured frame's evidence keeps until its completion. (`src/Economicon.Render/PublicAPI.Unshipped.txt` is
  listed too; it carries `m4-d3d12-frame-budget`'s changes and nothing of this task's.)
- `tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs`: the unfinished-drain test's fake completed
  nothing until the drain, leaving five frames pending at once - more than SDL allows a renderer - so with
  per-submission retention it faulted on an overwritten record before reaching the behaviour it tests. Its
  fake now finishes one frame behind each submission, as a renderer with frames in flight does, and it still
  asserts the same fault.

### Decision: how is each submission's timing held until its completion is observed? (T1, 2026-12-23)
**Question:** a measured frame's GPU completion arrives many frames after its submission, and by then the
renderer's and host's reports hold a newer frame. Where do that submission's CPU time, shown tick and draw
counts live until its own completion is consumed?

**Options:**
- *Read the live report when the completion is seen* (what the pass did before this task). Costs nothing and
  is wrong: the 2,048-frame host row above would have labelled frame 182's completion with frame 2,178's
  counts. The three mutation failures above are this option measured.
- *A record per measured frame*, an array of 10,000 or more entries made before the warm-up. Keeps the whole
  history for a report, about 400 KB a scene at 40 bytes a record, and allocates nothing per frame because it
  is preallocated. But the pass does not own the measured count (`ScenarioMeasurement` hands the times array
  in at collection), so it would have to be told the size or grow, and nothing in this goal reads more than
  the frames still in flight plus the worst one.
- *A ring of one slot more than the most frames SDL allows in flight* (chosen). SDL's own documentation puts
  the bound at "The minimum value of allowed frames in flight is 1, and the maximum is 3", with 2 the default
  and the limit being "the maximum number of frames that can be pending on the GPU"
  (wiki.libsdl.org/SDL3/SDL_SetGPUAllowedFramesInFlight, opened this session). The renderer retires a
  submission before more than that many newer ones exist (`Renderer.BeginFrame` gates on
  `RetireThrough(_submitted - _slots.Length + 1)`, `src/Economicon.Render/Renderer.cs:169`), so four slots
  hold every submission from the frame that made it until its completion is consumed. 160 bytes a pass, no
  per-frame allocation, and the frame number on each record turns a lost association into a loud fault rather
  than a quiet relabel.

**Sources:** wiki.libsdl.org/SDL3/SDL_SetGPUAllowedFramesInFlight and wiki.libsdl.org/SDL3/SDL_QueryGPUFence
for the bound and the fence query, both opened this session; learn.microsoft.com/en-us/windows/win32/direct3d12/timing
and .../direct3d12/queries, also opened, which describe timestamp resolution through `ResolveQueryData` and
`GetTimestampFrequency` but say nothing about how many frames may be outstanding or about keeping a per-frame
record, so they neither support nor refute the ring; `src/Economicon.Render/Renderer.cs:169` and
`Renderer.Frames.cs` for the retirement gate and the renderer's own slot ring; `GameHost.Frames.cs`'s
`_pumpStarts`, which already holds one slot more than the frames in flight for the same reason; and the
measured `econ bench presentation --only presentation:host-10 --json` run above.

**Chosen:** the bounded ring with the frame number on each record. It is what the engine already does twice
for the same problem, it cannot be outgrown by a renderer SDL will build, and it costs a frame nothing.

**To change it later:** a goal that wants every measured frame's evidence (per-frame CPU statistics, say)
replaces the four-slot array with one sized to the measured count and hands that size to the pass; the
consumption rules, the faults and every test above are unchanged, because only where a record lives changes.

**Follow-ups.**
- T9 judges CPU frame-start-to-submit *statistics* against runner baselines. The per-frame CPU span now
  exists on every record, but nothing accumulates it into a median, 99th percentile and maximum; the task
  that needs them adds the accumulation (see A1 in questions.md).

## 2026-12-23 - T2: the heaviest world beside the measured frames

**What changed.** A presentation scene now measures a frame while full-size `core-load` plays through the
host's loopback session on eight simulation workers, with a tick held open and a snapshot taken every
hundred ticks.

- `HeaviestWorldLoad` (new, `src/Economicon.Cli/HeaviestWorldLoad.cs` and `.Report.cs`), the scene
  `presentation:heaviest-world`: a `GameHost` offscreen at 2560x1440, `CoreLoadModule` at its own size
  (100,000 entities, 1,000 spawns and removals a tick, every store hashed every tick) built on the pool the
  host makes for the simulation, `OnePlayerSession` over it, a view that draws what the session published,
  and a `SnapshotWriteThread` whose copies are taken on the simulation thread and compressed and written on
  its own. The frame does nothing but pump, draw and observe.
- `HeavyTicks` (new, `src/Economicon.Cli/HeavyTicks.cs` with `HeavyTick.cs`): the benchmark fixture that
  holds every hundredth tick of a world open for at least 50 ms and publishes one column of another module's
  store. It holds nothing until the host has filled the world and played its first tick
  (`StartHoldingTicks`), so no hold ever lands in the setup.
- `BenchmarkScenario.MoreMeasuredTicksNeeded` and `MostMeasuredTicks` (new public, Economicon.Core), with
  `ScenarioMeasurement` and `FramePass.Collect` honouring them: a measured window runs the ticks the scenario
  states and then as many more as the scenario asks for, up to its own bound, and summarizes only the ticks
  that really ran. The scene stops its window once it has held a heavy tick and taken a snapshot of its own.
- `HostStart` (new): the texel carry and the setup spin both host scenes do, out of `HostLoad` unchanged.
- The report states the workers, the scheduler's own count of its participants, that the frame thread is none
  of them, the host rate requested and applied, the ticks completed inside the window, the first and last
  publication tick the measured frames showed and how many showed none, the frame, publication and sim wait
  counts, every heavy tick of the window with its observed duration, the snapshots requested, taken, written
  and refused, the slowest save's time on the writing thread, and the kept snapshot read back through
  `SavedWorld.ReadFrom`.

**Evidence.** `scripts/check.ps1`: `GREEN in 76.4s` (build 22.9s, fast tests 47.9s, guard scan 5.6s).
New fast tests: `HeavyTicksTests` (3) - the cadence holds one tick in four for at least its length and keeps
the tick and duration it observed, nothing is held before the cadence starts, the ticks between the heavy
ones are none of them, and the published column reaches its reader with each tick's own rows and changes when
the world's total changes; `ScenarioMeasurementTests` (3) - a window extends until its event and summarizes
only the ticks that ran, stops at the bound when the event never comes, and a frame pass that needed no
extension counts its completions against the ticks that ran; `BenchmarkScenarioTests` (2) - the bound
defaults to the stated window and may not be shorter than it; `PresentationSuiteTests` (2) - the suite lists
the scene, it states the epic's budget, allows a frame no byte, measures at least 10,000 frames and can wait
for its events, and it runs the eight workers `core-load` is measured on at 40 ticks a second.
New slow GPU tests (`HeaviestWorldScenarioTests`, both passed, 5s and 7s): one measured pass whose faults are
empty, whose window held a heavy tick and a completed snapshot, whose every completion was consumed and whose
frame allocated nothing; and the controlled one, which holds a tick open for a minute, drives 4,096 frames
through it by hand and asserts that the session's next tick never moved, that the world still holds its
100,000 entities, that every frame drew the publication of the tick before the hold, and that no frame or
publication read waited.

**The mutation.** Making the fixture hold no tick at all fails the measured-pass test with
`the 131072 measured frames held no heavy tick, so nothing proves a frame kept going through one` - which
also shows the window stopping at its bound rather than running for ever.

**What I looked at besides the tests.** `dotnet run -c Release --project src/Economicon.Cli -- bench
presentation --only presentation:heaviest-world --json`, four passes on this PC (Ryzen 9 9950X3D, RTX 3090,
SDL 3.5.0, `direct3d12`, offscreen 2560x1440, 2 frames in flight, cores 16-31 under the agent job, the
owner's PC in use):

| pass | measured frames | median | 99th | maximum | hitches | frame bytes |
|------|-----------------|--------|------|---------|---------|-------------|
| 1 | 37,763 | 0.0539 ms | 0.390 ms | 9.93 ms | 0 | 0 |
| 2 | 25,700 | 0.0608 ms | 0.776 ms | 36.95 ms | 7 | 0 |
| 3 | 33,127 | 0.0555 ms | 0.418 ms | 19.69 ms | 1 | 0 |
| 4 | 37,762 | 0.0500 ms | 0.336 ms | 4.89 ms | 0 | 0 |

Every pass: `workers 8`, `schedulerParticipants 8`, `frameThreadIsASimulationWorker false`, `appliedRate 40`,
`liveEntityCount 100000`, `framesWithNoPublicationTick 0`, `frameWaits 0`, `publicationWaits 0`, `simWaits 0`,
`measuredCompletions` equal to `measuredFrames`, `heavyTicksInTheWindow 1` with an observed duration of 59.5
to 61.1 ms against the 50 ms asked for, `savesRefused 0`, `savesWritten` equal to `savesTaken`, a kept
snapshot of 1,534,368 bytes read back as tick 201 with 6 stores, and the slowest save 17.0 to 21.1 ms on the
writing thread while the median frame stayed at 50 to 61 microseconds. `completedTicksInTheWindow` was 96 to
100 and the window's shown ticks ran from 104 to 200, so the frames really spanned the ticks the heavy one
and the snapshot fell on.

**The maximum is over budget on this shared PC, and that is reported, not hidden.** The row fails its own
13.9 ms maximum in two of the four passes above, with the slowest frame's whole CPU frame equal to the
renderer's own span in passes 1 and 3 (a submit that waited) and far longer than it in pass 2 (19.7 of 19.7 ms
and 36.9 of 0.4 ms). The passes were taken while the owner was playing and the agent job holds cores 16-31,
and the spread between 4.89 and 36.95 ms over four passes of the same code is what a shared machine looks
like; goal.md's *Performance* says a busy-PC miss is repeated in a quieter window before it counts, and the
final 144 fps acceptance is T10's, in a quiet window, with T6's hitch zones to say where an over-budget frame
went. Nothing here was loosened for it: the budget stands at the epic's p99 of 6.9 ms and maximum of 13.9 ms,
and `econ bench` fails the row on it.

**Notes for review.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `BenchmarkScenario.MoreMeasuredTicksNeeded` and
  `MostMeasuredTicks`, the seam a measured window that has to contain a periodic simulation event needs
  (`Economicon.Host/PublicAPI.Unshipped.txt` and `Economicon.Render/PublicAPI.Unshipped.txt` are listed too;
  they carry T1's and `m4-d3d12-frame-budget`'s changes and nothing of this task's).
- `tests` note "test removed or renamed:
  `Scenarios_OfThePresentationSuite_IncludeInputMeshesTextAndAllHostRates`": renamed to
  `...IncludeInputMeshesTextAllHostRatesAndTheHeaviestWorld` because the list it pins now has the new scene
  on it. Its assertion is unchanged but for that one name.

### Decision: how does a measured window come to contain the simulation's own periodic events? (T2, 2026-12-23)
**Question:** the window has to hold a heavy tick and an autosave, which come every hundred ticks, and at the
host's 40 ticks a second that is 2.5 seconds. On this PC a frame of this scene is 50 microseconds, so the
10,000 frames the acceptance asks for are 0.6 seconds and routinely hold neither.

**Options:**
- *A larger fixed count of measured frames.* Costs nothing to build. A count that covers 2.5 seconds here is
  tens of thousands of frames, and a machine whose frames are faster needs more of them, so no count is
  right on every machine - which is the risk goal.md's *Risks and unknowns* names as "a fast renderer can
  outrun the simulation's event schedule". A pass on such a machine would report a clean window that held
  none of the work it is about.
- *Phase the cadence to the window*, firing the first heavy tick and save on the first tick after measuring
  begins. Guarantees both events within one tick of the window's start on any machine, and shortens a pass
  to the stated 10,240 frames. But then the window's own cadence is not "one tick in a hundred": over a
  24-tick window it is one in 24, and the scene would be reporting a cadence it does not run.
- *Extend the window until the events have happened* (chosen), bounded by a count the scenario states and
  with a fault when that bound is reached without them. The cadence stays the world's own, the window is
  never shorter than the acceptance asks for, and a machine too fast for the bound fails loudly. It costs a
  public seam on `BenchmarkScenario` (two members) and a measured count that differs between passes.

**Sources:** goal.md's *Heaviest tick* ("Run length must include those events in the measured window, even if
that requires more than 10,000 frames") and *Risks and unknowns*; `ScenarioMeasurement.PassOf`, whose times
array was sized by `MeasuredTicks` alone; and the four measured passes above, where the window ran to 25,700
to 37,763 frames - two and a half to three and a half times the stated 10,240 - to reach its heavy tick and
snapshot, which is the measurement that rules the fixed count out.

**Chosen:** the bounded extension. It is the only one of the three that both keeps the cadence the goal names
and cannot report a window that missed the work, and the bound keeps a pass finite: the mutation above
stopped at 131,072 frames and failed.

**To change it later:** a goal that wants a fixed window phases the cadence instead, which means arming the
fixture from the frame thread when the window opens and saying so in the report; the extension seam would
then have no caller and could go, and `ScenarioMeasurement` would be back to one count.

### Decision: how is the heaviest tick made to last 50 ms? (T2, 2026-12-23)
**Question:** a synthetic heavy system has to make one tick in a hundred last at least 50 ms. Does it burn
the CPU for that long or wait?

**Options:**
- *Burn*, spinning on arithmetic until the length has passed. Looks more like a heavy tick. It takes a core
  from the frame thread for 50 ms of every pass, so the frame's own numbers would partly measure the burn,
  and how much work 50 ms is differs by machine, so the burn would have to be calibrated at run time.
- *Wait* (chosen), on an event nobody sets, with the length as its timeout. What the goal asks of the tick is
  a length, and what the frame has to prove is that it keeps drawing while the simulation is inside one; a
  wait gives the length exactly, takes no core, and lets a test hold a tick open for a minute and drive
  frames through it by hand. `HostLoad`'s own held tick waits for the same reasons
  (`src/Economicon.Cli/HostLoad.cs`, `Run`).

**Sources:** goal.md's *Heaviest tick* ("Make one tick in 100 last at least 50 ms through a synthetic heavy
system. It affects no game design and is confined to benchmark fixtures") and its rule that simulation
workers and the frame thread are separate; `HostLoad.Run` and `HostLoadScenarioTests`, where the engine
already holds a tick this way and asserts the row's `slowTickMilliseconds` against 50 ms; and the measured
passes above, where the held tick was observed at 59.5 to 61.1 ms while the median frame stayed at 50 to 61
microseconds.

**Chosen:** the wait. It meets the length the goal states without spending the frame's own cores, and it is
what makes the controlled test deterministic rather than a race against 50 ms.

**To change it later:** a goal that wants the eight workers busy during a heavy tick gives the fixture real
chunked work instead of the wait; the cadence, the observation and every test above are unchanged, because
only what the system does inside the tick changes.

**Follow-ups.**
- The scene draws one rectangle. The drawn content of the acceptance scenes is T3's and T4's; what T2 proves
  is the world, the session and the saving beside a measured frame.
- The scene reports no `--pictures` output and no per-system times. Nothing in this goal reads them for this
  row; T5's acceptance entry point decides what every scene saves.
- The slowest save is 17 to 21 ms on the writing thread and the frame's worst case is milliseconds on a
  shared PC. Whether the two are the same event is T6's to answer, with the profiler zones of an over-budget
  frame.
