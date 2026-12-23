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
