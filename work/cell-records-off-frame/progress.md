# Progress

## 2026-12-28 - Planned 7 tasks

The goal is a tweak with one unknown at its centre: why `CellRecords.Replace` sometimes takes twenty times its
median on the frame's thread. goal.md says to find out before choosing a design, so T1 measures and T2 chooses
with T1's numbers in the decision record. The rest is the hand-over proved (T3), the promises kept (T4, T5),
the bench shape measured (T6) and the guide (T7).

**What the code already gives us**, read this session:

- `src/Mercator.Render/CellRecords.cs` - `Replace` checks and packs all 400,002 records on the caller's thread
  (`Pack`), arms the one `CellRecordUpload` and hands it to the upload thread. Three GPU buffers rotate, with
  the ordering argument in a comment there; `work/lit-planets/questions.md` A3 is the owner-reviewed record of
  why three.
- `src/Mercator.Render/Mesh.cs` (`UpdateAsync`) - the repo already prepares a mesh off the frame's thread:
  `ReadOnlyMemory` in, `Task.Run`, prepare, `QueueMesh`, with `Renderer.TryStartPreparingAMesh` and
  `PendingMeshes` gating shutdown. That is the nearest prior art for T2's decision and one of its options.
- `src/Mercator.Render/TextureUploads.*` - the upload thread alternates whole staging blocks between textures
  and buffer uploads, so neither starves the other; `CellRecordUpload.Stage` already copies from the packed
  array into a mapped block, which is where the "pack inside the staging copy" option would live.
- `src/Mercator.Cli/FrameHitches.cs`, `HitchCapture.cs`, `FramePass.cs` and `econ bench --hitch-over` - the
  frames of a pass that went over a threshold are kept with the CPU zones they closed. T1 needs no new
  mechanism, only zones opened inside the planet scene's own tick.
- `src/Mercator.Cli/PlanetLoad.cs` - the measured scene. Its `RecordsAt` writes 400,002 `CellRecord`s on the
  frame's thread before `Replace` packs them, so both the caller's fill and the engine's pack are per-cell work
  on the frame today: T1 must time them apart and T6's shape must move both.
- `work/lit-planets/progress.md` T8 - the committed baseline (median 0.380 ms, 99th 2.94 ms, slowest 3.75 ms, 0
  bytes) and why the baseline is stored under backend, frame size and frames in flight.

**Why the bench's worst frame and the game's disagree** is itself part of T1: the committed scene's slowest
frame is 3.75 ms where the game's globe saw 46.99 ms of packing alone. The scene arms a replacement about
every fifth frame, so four frames in five pay no packing at all; the game's measurement was taken on a PC in
use while a recording played. T1 measures under that load, which is what goal.md's first *Done when* asks for.

**Order.** T1 first because goal.md forbids choosing a design before measuring. T2 is the only task every
other one needs. T4 and T5 split the third *Done when* item into the promises about drawing (refusals, half a
replacement, the allowance) and the promises about lifetime (disposal, allocation), because one session cannot
hold eight behaviours and their tests. T6 waits for T3 so the shape is measured over a hand-over already
proved to leave the frame's thread alone.

**Files outside src and tests these tasks will touch**, each the agent's to change with a reason:
`src/Mercator.Render/PublicAPI.Unshipped.txt` (T2), `benchmarks/speed-scenes.md` and `benchmarks/baselines.jsonl`
(T6), `docs/modding/a-planet-of-cells.md` (T7). None is a process file.

## 2026-12-28 - T1: where a worst frame's time goes while 400,002 records are replaced

**What changed.** The planet scene now opens two profiler zones of its own inside its frame, `planet:fill`
around the caller writing a record for every cell and `planet:replace` around `CellRecords.Replace`, both
inside the pass's own `frame` zone, so a captured hitch names the caller's work and the engine's apart.
`FramePass.Bind` hands back the pass instead of only its tick, because the scene opens its zones in the
pass's profiler, the way a scene with a host of its own hands that profiler to the host
(`FrameLoad.Setup`); its four other callers take `.Tick` from it. `RecordsAt` became `FillTheReplacement`,
which writes the scene's one array and returns nothing, so the fill is a statement the zone can wrap.
A scene no pass drives (a test calling `RunTick`) opens a zone that holds no ring and reads no clock.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 172.3s (16 of 41 test projects).
`PlanetLoadTests.CapturedFrame_OfThePlanetArmingAReplacement_NamesTheCallersFillAndTheEnginesPackApart`
drives the 642-cell planet through a pass capturing every frame and asserts the captured frame's zones read
`frame@0, planet:fill@1, planet:replace@1` with the two inside the frame they ran in; renaming the fill zone
turns it red (`planet:x` instead of `planet:fill`, run this session).
`TurningThePlanetAndReplacingItsRecordsAllocatesNothing` passes unchanged and now runs with the zones
recording, because the capture test leaves the profiler on: zone recording allocates nothing either.
The picture `econ bench presentation --only presentation:planet-load --pictures` saved still shows the lit
planet with its day side, night side, continents and coasts.

**The runs.** Release build, `econ bench presentation --only presentation:planet-load --hitch-over <us>`,
2560x1440, direct3d12, NVIDIA GeForce RTX 3090, AMD Ryzen 9 9950X3D, 1,001 measured frames after 60 warm-up,
on the owner's PC while it was in use. "Other" is the share of the whole PC other programs used while the
run measured (`scripts/machine-load.ps1`). No frame of any run allocated a byte, on the frame thread or on
the upload thread.

| Run | Capture over | Median | 99th | Slowest | Hitches over 13.9 ms | Replacements | Bytes a frame | Other | Beside it |
|-----|-----|-----|-----|-----|-----|-----|-----|-----|-----|
| 1 | 4.0 ms | 1.232 ms | 2.745 ms | 3.557 ms | 0 | 219 | 0 | 35 % | a browser, a chat client, a store client, a game and three agent sessions |
| 2 | 2.5 ms | 1.067 ms | 2.087 ms | 2.182 ms | 0 | 214 | 0 | 5.6 % | a test host |
| 3 | 1.8 ms | 1.065 ms | 2.077 ms | 2.316 ms | 0 | 215 | 0 | 8.1 % | a test host |
| 4 | 1.8 ms | 1.067 ms | 1.555 ms | 2.046 ms | 0 | 214 | 0 | 4.2 % | a test host |
| 5 | 1.8 ms | 1.083 ms | 15.705 ms | 39.401 ms | 22 | 238 | 0 | 48.4 % | 12 threads kept busy |
| 6 | 10.0 ms | 1.126 ms | 11.160 ms | 16.567 ms | 4 | 234 | 0 | 48.8 % | 12 threads kept busy and the trade game's globe |
| 7 | 10.0 ms | 1.064 ms | 7.327 ms | 20.077 ms | 4 | 221 | 0 | 49.0 % | 12 threads kept busy |

Judged against the stored baseline and **not re-recorded**: every run's median is about +180 % against the
baseline's 0.380 ms (+224 % on run 1), and the 99th percentile is under its 2.939 ms baseline on runs 1 to 4
(-6.6 % to -47.1 %) and far over it on runs 5 to 7. Runs 5, 6 and 7 fail the scenario's own budget (99th
percentile over 6.9 ms, slowest over 13.9 ms); runs 1 to 4 pass it. The budget and the baseline both stand
as they are.

**Where a worst frame's time goes.** Out of the zones of the captured frames (`summarize.py` over the runs'
JSON). Two kinds of slow frame, and they are not the same thing:

- **A frame that arms a replacement** spends almost all of its CPU on the two per-cell loops. Quiet PC (run
  3, 16 captured frames over 1.8 ms): whole CPU frame 2.80-3.16 ms, of which the engine's pack 2.15-2.55 ms
  (**75-86 %**), the caller's fill 0.35-0.71 ms (**12-24 %**) and everything else 0.05-0.31 ms (**2-10 %**),
  nearly all of that last part the renderer's own submission. Under load (run 6, frames over 10 ms): CPU
  frame 4.42-10.26 ms, pack 3.40-9.04 ms, fill 0.60-4.28 ms. The worst frame whose zones were captured is
  run 6's frame 1995: a 16.567 ms interval over a CPU frame of 8.580 ms = fill 4.279 ms (49.9 %) + pack
  3.989 ms (46.5 %) + 0.312 ms rest. The second worst, frame 1886: 14.720 ms over 8.994 ms CPU = fill 0.814
  + pack 7.610 + rest 0.570.
- **A frame that arms nothing** (four frames in five) can be just as slow and carries no per-cell work at
  all: run 7's slowest frame, a 20.077 ms interval, had **0.057 ms** of CPU, and run 6 holds five more like
  it (10.3-11.2 ms intervals over 0.07-1.24 ms of CPU). Where such a frame has about 1.1 ms of CPU, that CPU
  is the wait for a frame in flight (`waitedForAFrameInFlight` 1.04-1.23 ms on the last frame of runs 1, 2
  and 4), which is this pass's steady state: the scene is GPU-bound at about 1.06 ms a frame, and that, not
  the engine, is what the median measures. That is also why the median reads 1.07 ms here against a 0.380 ms
  baseline: the baseline was recorded with the GPU to itself, and a browser, Discord and a game were drawing
  on it throughout these runs.

**So:** the packing is the single biggest piece of a slow frame's CPU whenever a replacement is armed - 75 %
to 88 % of it on a quiet PC, and the largest piece in all but one captured frame under load - and the
caller's own fill is the next biggest. Both are per-cell loops over 400,002 records, and under contention
both stretch together (pack 2.3 -> 9.0 ms, fill 0.45 -> 4.28 ms), which says the cause is the loop losing
its core rather than anything particular to packing. Taking the packing off the frame's thread removes the
larger of the two from one frame in five; it leaves the fill with the caller, which is why the goal's own
*Done when* asks for a hand-over the caller can prepare off the frame too.

**What the captured evidence cannot say.**

- **The worst frame of a run is usually not among the captured ones.** The capture holds the first 16 frames
  over its threshold, not the worst 16 (`FrameHitches.HitchesHeld`), so run 5's 39.401 ms frame has no zones
  here at all: its 16 slots filled with 3-4 ms frames early in the pass. The thresholds were raised run by
  run to work around it (1.8 ms, then 10 ms), which is why runs 6 and 7 hold the slowest frames that were
  captured. Changing what the capture keeps is not this goal's work.
- **The zones are CPU only.** A frame's time here is the interval between GPU completions, so an interval
  with little CPU in it says the time went somewhere these zones do not reach - the GPU, the driver or the
  scheduler. The fence observation was never late enough to matter (longest delay 0.003 ms).
- **Why a per-cell loop stretches** is not answered by the zones: that both loops stretch by the same factor
  under CPU contention points at the core being taken away, but nothing here separates that from a cache or
  paging effect. The game's 46.99 ms of packing was never reproduced on a quiet PC: the worst packing
  measured here is 9.035 ms, and only with 12 threads busy beside it.
- **This scene is not the game's globe.** It arms a replacement every 4.6 frames (214-238 over 1,001), not
  every frame, and it runs no simulation, no recording and no UI beside the planet.

**Decisions.** Both are routine, one line each (workflow doc, *Decide with evidence*).
Chose two zone names in the scene over one zone around the whole arming: the goal's question is which of the
two per-cell loops a slow frame goes on, and one zone cannot answer it.
Chose to let `FramePass.Bind` return the pass over giving `PlanetLoad` a profiler of its own: a second
profiler would record zones no capture reads, and the four other callers only append `.Tick`.

**Harness.** `work/cell-records-off-frame/measurements/` holds `run.ps1` (one run with hitch capture and
what else used the PC), `busy-run.ps1` (the same with cores kept busy beside it) and `summarize.py` (where
each captured frame's CPU went). T6 measures the new shape with them. The runs' own JSON and pictures are
ignored there: the numbers above are the record.

**Follow-ups noticed** (none earns a task):
- The capture keeping the *first* frames over the threshold rather than the worst is what made this
  measurement awkward; a capture that kept the worst would have answered the goal's question in one run.
- The planet scene reports no wait: `FramePass.WaitedForFramesInFlight` reaches the report for the combined
  frame and the heaviest world, but not for this scene, so the GPU-bound steady state had to be read out of
  the last frame's JSON.

## 2026-12-29 - T2: handing a full replacement over off the frame's thread

**What changed.** `CellRecords.ReplaceOffTheFrame(ReadOnlyMemory<CellRecord>)` beside `Replace`: it checks
only the count on the caller's thread, then queues one reusable work item that does the per-cell checking and
packing on a thread of the pool and hands the one upload to the upload thread from there. Two new properties
say what the caller needs to know: `IsPreparing`, true while the records handed over are still being read, so
its memory is its own again the moment it clears; and `Refusal`, the reason a hand-over was refused, naming
the cell, because off the frame's thread there is no call left to throw out of. `IsReplacing` now covers both
the preparation and the journey, so `Replace` and `ReplaceOffTheFrame` refuse each other and no second
replacement can write the one packed copy while the first is in it. `CreateCellRecords` and `Replace` are
unchanged in behaviour; the renderer's shutdown wait for meshes being prepared now covers record packings too
(`TryStartPreparingAMesh` -> `TryStartPreparing`, `WaitForTheMeshesBeingPrepared` -> `WaitForWhatIsBeingPrepared`),
because a packing on its way to queueing an upload must not find the device gone.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 130.4s (29 of 41 test projects).
Eleven new tests in `PerCellRecordTests`, every one of the sixteen that were there before passing unchanged:
- `ReplaceOffTheFrame_WithOtherRecords_RedrawsTheSurfaceAndCarriesNoMeshBytes` - the pixel test: the two
  halves come back blue and yellow, 24 record bytes carried, 0 mesh bytes.
- `ReplaceOffTheFrame_OncePreparingHasFinished_DrawsWhatWasHandedOverThoughTheCallerRefilledItsArray` - the
  caller overwrites its array with red the moment `IsPreparing` clears and the picture is still blue, which
  is what makes the documented moment true.
- `ReplaceOffTheFrame_WhileAReplacementIsStillBeingPrepared_NamesTheFault` and
  `Replace_WhileAHandOverIsStillBeingPrepared_NamesTheFault` - both refusals while the packing is held on a
  gate, each asserting the set was still preparing when it refused.
- `ReplaceOffTheFrame_WhileAReplacementIsStillBeingCarried_NamesTheFault`,
  `ReplaceOffTheFrame_WithADifferentNumberOfCells_NamesBothCounts`,
  `ReplaceOffTheFrame_WithSuchARecord_NamesTheCellAndGoesOnDrawingWhatItHolds` (two cases),
  `ReplaceOffTheFrame_AfterARefusedHandOver_TakesAnotherAndClearsTheRefusal`,
  `ReplaceOffTheFrame_FrameAfterFrame_AllocatesNothing`.

**Reverting it turns the tests red, run this session.** Packing on the calling thread (`_packing.Execute()`
instead of queueing it) makes `ReplaceOffTheFrame_WhileAReplacementIsStillBeingPrepared_NamesTheFault` fail:
with the gate held, the call never returns to be refused. Queueing with `Task.Run` instead of the work item
makes `ReplaceOffTheFrame_FrameAfterFrame_AllocatesNothing` fail at 3,536 bytes over 8 hand-overs on the
thread that draws.

**What was looked at, not only the tests.** The pictures the pixel tests save
(`tests/Mercator.Render.Tests/bin/Debug/net10.0/`): `lit-mesh-handed-over-cell-colours.png` shows the blue and
yellow halves of a replacement that never touched the frame's thread, and `lit-mesh-refused-finite.png` is
wholly green, the colour the set already held, with no part of the refused replacement in it.

### Decision: where the checking and packing of a replacement run, and how the caller's memory is handed over (T2, 2026-12-29)

**Options:**
- *A thread of the pool prepares into the engine's own array*, the caller keeping its own memory and lending
  it for the preparation, as `Mesh.UpdateAsync` already does for a shape (`src/Mercator.Render/Mesh.cs:63`:
  "Keep inputs unchanged until the task finishes preparing a private copy"). The frame's thread then does one
  count check and one queueing, both O(1). The hazard it carries is the lease: the caller must not write its
  array until the preparation has finished, and nothing can detect that it did. Against it, the engine already
  has every other piece - the packed array, the one upload and a lock-free hand-over to the upload thread that
  a pool thread may use (`TextureUploads.Handoff.cs`, "Handing either over takes no lock at all") - so the
  option adds one work item and one flag.
- *Packing inside the upload thread's own staging copy*, the upload thread converting each record as it fills
  a staging block. It needs no second thread at all and no extra array. Against it: goal.md's own risk list
  says the upload thread also carries textures and meshes, and T1 measured the pack at 2.15-2.55 ms a
  replacement on a quiet PC and up to 9.04 ms under load, which is that much of every texture's and mesh's
  journey held up; the lease on the caller's memory stretches from one preparation to the whole carry, which
  T1 measured at about five frames for 400,002 records; and the check would run block by block, so a bad
  record is found only after earlier blocks have already been copied into a GPU buffer, which is the one
  promise goal.md spells out as "refused with the cell named, before any of it is seen".
- *The caller fills memory the engine lends it* - `BeginReplacement()` giving back a span of the engine's own
  `CellRecord` array, `CommitReplacement()` queueing the pack - as Unity does for mesh data
  (docs.unity.com, Mesh.AllocateWritableMeshData: "You can access the resulting MeshDataArray and MeshData
  structs from any thread", applied and disposed in one call, "Use this to create new Meshes using the C# Job
  System and Burst"). It removes the lease hazard outright, because there is no caller memory to reuse early,
  and makes a wrong use (committing without beginning) detectable. Against it: a second engine-owned array of
  4.8 MB for the measured planet on top of the packed one; it still needs the checking and packing off the
  frame, so it is this option *plus* option A rather than instead of it; and it forces whatever produces a
  game's records - a recording, a sim snapshot, a mod's own code - to write into the renderer's array, which
  couples that producer to the renderer's lifetime and to one replacement at a time.

**Sources:**
- `dotnet/runtime`, release/10.0, `src/libraries/System.Private.CoreLib/src/System/Threading/ThreadPoolWorkQueue.cs`,
  read this session: `UnsafeQueueUserWorkItem(IThreadPoolWorkItem callBack, bool preferLocal)` ends
  `UnsafeQueueUserWorkItemInternal(callBack!, preferLocal)`, which is `s_workQueue.Enqueue(callBack, ...)` -
  the caller's own object is what is queued. The `WaitCallback` overload beside it does
  `object tpcallBack = new QueueUserWorkItemCallbackDefaultContext(callBack!, state);` first, and the
  `Action<TState>` overload `new QueueUserWorkItemCallbackDefaultContext<TState>(callBack!, state)`.
  https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/libraries/System.Private.CoreLib/src/System/Threading/ThreadPoolWorkQueue.cs
- The API pages for `ThreadPool.UnsafeQueueUserWorkItem` and `IThreadPoolWorkItem` say nothing about
  allocation either way; the only remark is "The thread pool will invoke the work item's Execute() method. It
  is the responsibility of that work item to propagate ExecutionContext if it's needed; the thread pool will
  not do so." https://learn.microsoft.com/en-us/dotnet/api/system.threading.threadpool.unsafequeueuserworkitem
  and https://learn.microsoft.com/en-us/dotnet/api/system.threading.ithreadpoolworkitem (read this session).
- Unity's engine-lends-the-memory API, read this session:
  https://docs.unity.com/en-us/engine/current/script-reference/unityengine/mesh/allocatewritablemeshdata and
  .../applyanddisposewritablemeshdata. Worth noting what they do *not* say: neither page states who owns the
  memory, when the caller must stop writing, or that the design avoids garbage - the one reason given is
  "Creating a MeshDataArray has some overhead for memory tracking and safety reasons". So Unity is evidence
  that lending memory for a job to fill is an established shape, not evidence about its cost.
- T1's measurements above: the pack is 75-88 % of a slow frame's CPU on a quiet PC and the largest piece of
  all but one captured frame under load, which is what has to leave the frame whichever option is taken.
- **Measured this session**, with `ReplaceOffTheFrame_FrameAfterFrame_AllocatesNothing` over 32 frames
  arming 8 hand-overs, counting both the drawing thread (`GC.GetAllocatedBytesForCurrentThread`) and the whole
  process (`GC.GetTotalAllocatedBytes(precise: true)`): the reusable work item allocates **0 bytes** on either
  count; `Task.Run(_packing.Execute)` in its place allocates **3,536 bytes**, about 442 a replacement, on the
  thread that draws.

**Chosen:** option A, with the queueing done by `ThreadPool.UnsafeQueueUserWorkItem` over one reusable
`IThreadPoolWorkItem` the set owns for its whole life rather than by `Task.Run`. It is the only one of the
three that leaves the upload thread alone, refuses a bad record before any of it is seen, and costs the frame
nothing at all; it reuses the mesh path's shape, so there is one way in this engine to prepare something off
the frame and one lock-free way to hand it to the upload thread; and the 4.8 MB and the producer coupling
option C asks for buy only a hazard that the API can instead make plain, which is what `IsPreparing` and its
test do. `Task.Run` was rejected on the measurement above: a Task per replacement is 442 bytes of garbage a
frame on the one path whose reason for existing is to stop frames hitching. What it would cost to change
later: option C can be added beside this one without touching it (it would hand `ReplaceOffTheFrame` the
engine's own array), and option B is the only one that could not, because it would have to undo the three
buffers in rotation as well.

**Assumptions, each recorded in questions.md:** A2 (the method's name and the two properties), A3 (how a
refusal off the frame's thread reaches the caller).

**Notes for review.** `src/Mercator.Render/PublicAPI.Unshipped.txt`: the three new public members of
`CellRecords` (`ReplaceOffTheFrame`, `IsPreparing`, `Refusal`), which is the API this task was asked to add.

**Follow-ups noticed** (none earns a task):
- `Refusal` and `IsPreparing` are readable on the set but reach no frame report, so an agent watching a run
  through `econ` cannot see a refused hand-over. T3 is the task that lets an agent see this path; this belongs
  with it.
- The renderer's one preparation count now covers two different kinds of work. If a third ever joins them it
  may be worth saying which kind shutdown is waiting for, in the log, rather than only that it waits.
## 2026-12-29, T3: the frame's thread says how many records it packed, and which thread really did

**What changed.** A set of records now says where the per-cell work of the replacement it last took ran:
`RecordsCheckedOnTheFrameThread` (all of them for `Replace` and for the set's first records, none at all for
`ReplaceOffTheFrame`) and `ThreadThatPacked` (the managed id of the thread that checked and packed it). One
`Pack` writes both, once a replacement and never per cell, and tells the renderer. The renderer counts, from
each frame's start, how many records its own thread checked and packed, and keeps the thread of the last
packing of any of its sets; both reach the frame report as `CellRecordsCheckedOnTheFrameThread` and
`CellRecordsPackedOnThread`, beside the new `FrameReport.FrameThread`, so the JSON alone says whether the
per-cell work ran on the thread that draws. The renderer now also tells the handoff its thread when it is
created, not only as each frame begins, because a set made before the first frame is packed on that thread.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 167.7s (29 of 41 test projects).
Four new tests in `PerCellRecordTests`:
- `ReplaceOffTheFrame_OfEveryRecord_LeavesEveryOneOfThemToAnotherThread` - no record checked on the thread
  that draws, and the packing on a thread that is not it.
- `Replace_OnTheThreadThatDraws_ChecksAndPacksEveryRecordThere` - the contrast that makes the first mean
  something: every record counted, on the frame's own thread.
- `FrameReport_OfAFrameHandingRecordsOverOffTheFrame_SaysWhereTheirPackingRan` - reads `frameThread`,
  `cellRecordsCheckedOnTheFrameThread` and `cellRecordsPackedOnThread` out of the report's JSON.
- `ReplaceOffTheFrame_OfTheMeasuredPlanetsRecords_LeavesAllOfThemToAnotherThread`, `[Category("Slow")]`, the
  400,002 records the goal names (88 ms on this PC, with the whole 4,800,024-byte replacement allowed in one
  frame so the carry is short).

**Reverting it turns the tests red, run this session.** Packing on the calling thread (`_packing.Execute()`
in place of the queueing) fails three of the four: both `LeavesEveryOneOfThemToAnotherThread` tests and the
report's JSON test (`cellRecordsCheckedOnTheFrameThread` reads the cell count, and the thread that packed is
the thread that draws, 30 in that run). `Replace_OnTheThreadThatDraws_ChecksAndPacksEveryRecordThere` goes on
passing, which is what it is for.

**What was looked at, not only the tests.** `econ bench presentation --only presentation:planet-load --json`,
Release, on this PC: the scene's last frame reads `"frameThread":2`, `"cellsInRecordSets":400002`,
`"cellRecordsCheckedOnTheFrameThread":0` and `"cellRecordsPackedOnThread":2`. That is the planet as it stands
before T6: it still replaces on the frame's thread (thread 2 is the frame's own), and the last measured frame
is one of the four in five that carry a replacement without packing one, so its own count is zero. Median
1.065 ms, 99th 1.996 ms, slowest 2.811 ms, 0 bytes, 215 full replacements over 1,061 frames - the same ground
T1 measured, and the baseline difference T1 recorded stands unchanged.

**Decisions made.** The frame report counts what *the frame's thread* did since the frame began, rather than
summing what the sets it drew were last packed by, so a frame that draws a set replaced ten frames ago does
not read as a frame that packed it; a replacement handed over between two frames falls to the frame after it,
which is the frame whose thread did the work. The thread in the report is the last packing of any of the
renderer's sets, as `ThreadThatStagedTheLastTexture` already does for textures, rather than a per-set id the
report would have to choose between when a frame blends two sets; each set still says its own. Both are one
line to change and needed no research.

**Notes for review.** `src/Mercator.Render/PublicAPI.Unshipped.txt`: the two new members of `CellRecords`, the
three of `FrameReport` and the two of `PassReport`, which are the visibility this task was asked to add.

**Also in this change.** `Renderer.cs` and `FrameReport.cs` both sat at the guard's 400-line limit, so the
additions made the check red until each was split: the sprite, rectangle and line draws left `Renderer.cs` for
`Renderer.Sprites.cs` (beside the `Renderer.Meshes.cs` that was already there), and the report's JSON writing
left `FrameReport.cs` for `FrameReport.Json.cs`. Both moves are verbatim; no behaviour changed.

**Follow-ups noticed** (neither earns a task):
- `Refusal` and `IsPreparing` still reach no frame report, so a refused hand-over is invisible to an agent
  watching a run. T4 is the task that holds the refusal's promise; it belongs there if anywhere.
- A frame report read on its own cannot tell a frame that packed nothing because the work ran elsewhere from
  one that packed nothing because no replacement was due. The count of replacements a run made would say
  which, and `econ bench` already reports that for the planet scene.

## 2026-12-29, T4: what a hand-over promises, held and proved

**What changed.** Nothing about how a hand-over works; what it already promised is now held by tests, and a
refused one is visible to an agent. Thirteen behaviours of `ReplaceOffTheFrame` are now pinned:

- A record no lit mesh can be drawn from is refused with the cell and the part at fault named, and no byte of
  the refused set reaches the card: the four cases (a height that is not a number, a height without end, a
  glow over one, a glow below zero) all leave the set drawing what it held, with the set not carrying
  anything, and the eight frames after the refusal carry zero record bytes. The wrong count keeps its own
  test.
- No frame draws half a hand-over, and the three buffers in rotation still hold their argument: one test
  drives frames while a hand-over is part-carried and counts every pixel that is not the colour the set
  already held, and another walks the rotation - four hand-overs in a row, each drawn whole, the first three
  drawn from three different buffers and the fourth back round to the first.
- The wrong use of the caller's memory the API can detect - handing the same array over again while the first
  hand-over is still reading it - is refused, and the picture after it is whole.
- The frames' shared allowance is kept with a texture and a mesh travelling beside the records, and the
  texture and the mesh still arrive.
- A refused hand-over now reaches the frame report as `CellRecordHandOversRefused` (see the decision below).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 171.1s (29 of 41 test projects; the only note
is the declared public API file, for the one member added below). Eight new tests and two new cases in
`PerCellRecordTests`: `WhileItIsStillBeingCarried_DrawsOnlyTheRecordsTheSetAlreadyHeld`,
`OneAfterAnother_WritesEachIntoTheNextBufferOfTheRotation`,
`OfAnArrayStillBeingRead_RefusesItAndLeavesThePictureWhole`,
`BesideATextureAndAMesh_KeepsEveryFrameInsideTheSharedAllowance`,
`BesideATextureAndAMesh_HoldsThemUpNoLongerThanReplacingOnTheFrameDoes`,
`FrameReport_OfAFrameAfterARefusedHandOver_SaysOneWasRefused`, and `[Category("Slow")]`
`OfTheMeasuredPlanetsRecords_CarriesATextureAndAMeshWhileTheyArePrepared`.

**Reverting it turns the tests red, run this session.**
- Two buffers in rotation instead of three: the rotation walk fails on both its assertions (the three are no
  longer three, and the fourth no longer comes back round to the first).
- Drawing from the buffer a replacement is being written into (`_drawFrom = _writeTo` in `Arm`):
  `WhileItIsStillBeingCarried` fails with "a frame drew some of the hand-over before all of it had arrived".
- Arming and queueing a refused hand-over anyway: all four refusal cases fail on all three counts - the set
  was carrying a refused replacement, the frame drew some of it, and the frames after it carried its bytes.
  (The first shape of that assertion missed it, because the refused 24 bytes were carried by the frame that
  drew the picture rather than by the frames counted after it; the test now counts frames first and draws the
  picture after, and the refusal is read the moment it arrives rather than at the end.)
- Letting a second hand-over through while the first is still being prepared (the `IsReplacing` check): the
  test host crashes outright - `ArgumentOutOfRangeException` in `CellRecordUpload.Stage` on the upload thread,
  two hand-overs sharing the one packed copy and the one journey. That refusal is load-bearing.

**The upload thread is not held up by packing off the frame (goal.md, Risks and unknowns).** Two
measurements, this PC, Debug, the fast tier's 16 KB-a-frame allowance unless said otherwise:
- A 128 x 128 texture (65,536 bytes), a mesh and a 16,392-byte replacement handed over together take **8
  frames** to all arrive, and **8 frames** when the same records are packed on the frame's thread by
  `Replace` instead: the same bytes in the same allowance, and nothing of the packing in the upload thread's
  way. Warm, both ways take 1.1-1.4 ms (6 runs each). Measured first, a round costs about 10 ms whichever way
  it replaces, so the test warms the staging path once before it measures; with the two rounds swapped the
  10 ms follows the first round, not the way of replacing (5 runs).
- At the size the goal names, with a 131,072-byte allowance: preparing 400,002 records took **9.3 to 9.5 ms**
  (3 runs), during which **185 to 199 frames** ran and carried all **65,704 bytes** of the texture and the
  mesh beside it, and **0 bytes** of the records themselves - nothing of a replacement travels before all of
  it is packed.

**What was looked at, not only the tests.** `econ bench presentation --only presentation:planet-load --json`,
Release, on this PC: the last frame's JSON carries `"cellRecordHandOversRefused":0` beside
`"cellRecordsCheckedOnTheFrameThread":0` and `"cellRecordsPackedOnThread":2`, so an agent watching a run sees
whether any hand-over was turned away without reading code. The run itself is T1's and T3's ground unchanged
(400,002 cells in record sets, 4,800,024 record bytes in the frame that carries one).

### Decision: how an agent sees a refused hand-over (T4, 2026-12-29)
**Options:** Leave it on the set alone, as T2 built it - `Refusal` names the cell, but a refused hand-over
leaves the picture exactly as it was, so a run watched through `econ bench` or the control API looks healthy
while the planet silently stops changing; the visibility rule calls such a feature unfinished. Carry the
reason itself in the frame report as a string - an agent reads the message without touching the set, but it
puts a per-set string on a per-frame report two sets could disagree about. Count them on the renderer and
leave the reason on the set, which is exactly how `TexturesFailed` and `ArtTexture.Failure` already divide
the same job (`FrameReport.cs:196-209`).
**Sources:** the repo itself, read this session: `FrameReport.TexturesFailed` is a running total of textures
whose file could not be read, with "`ArtTexture.Failure` says why for each"; `Renderer.Frames.cs:265` fills it
straight from the loader. No research beyond the repo: this is the pattern the engine already uses for the
same shape of problem, and one line either way to change.
**Chosen:** the third. `FrameReport.CellRecordHandOversRefused` is a running total since the renderer was
made, incremented with one interlocked add on the pool thread that found the bad record, and `Refusal` goes on
naming the cell per set. A running total rather than a count from the frame's start, because a refusal is
found off the frame's thread: counting from a frame's start would leave one that lands mid-frame belonging to
no frame at all. It costs a frame one volatile int read.

**Notes for review.** `src/Mercator.Render/PublicAPI.Unshipped.txt`: one new public member,
`FrameReport.CellRecordHandOversRefused`, the visibility this task added (the decision above).

**Follow-ups noticed** (neither earns a task):
- The refusal count is per renderer, so a game with two renderers reads two counts. Nothing in the repo makes
  more than one.
- `CarryATextureAndAMeshBeside` warms the staging path by running a whole round. If more tests come to need
  warm numbers, that warm-up belongs in a fixture rather than in each test.

## 2026-12-29, T5: letting a set go at any moment, and what steady replacing costs

**What changed.** A new fixture holds the whole life of a set of records, and the renderer gained one reading
an agent and the bench can use. `CellRecordLifetimeTests` (6 tests, 384 ms) pins:

- Letting a **set** go at each of the three moments of a hand-over. While it is being prepared and while it is
  still being carried, the set refuses with "Run frames until the records have reached the GPU before disposing
  them.", goes on holding its buffers, and takes the hand-over to the end; once the hand-over has arrived it
  lets go, refuses everything asked of it afterwards as disposed, and a second disposal changes nothing. This
  is the pattern `Mesh.Dispose` already uses for a pending mesh (`Mesh.cs:135`).
- Shutting the **renderer** down under a hand-over still being prepared: the disposal does not return while
  the packing is held, so that thread never writes into a buffer the shutdown freed and never hands the upload
  thread work after it stopped; once it returns, a hand-over is refused as disposed and the set lets go.
- **Steady replacing allocates nothing on any of the three threads it runs on**, read one at a time: 12 full
  replacements of 1,366 cells after 3 warm-up ones read 0 bytes on the thread that draws, 0 on the upload
  thread and 0 on the thread that prepares.
- **Making, replacing and disposing a set leaves the renderer holding nothing**: 16 rounds of 4,096 cells
  grew the managed heap by 0 bytes (bound: one round's 49,152 bytes of records) and left nothing waiting for
  the upload thread.

**Each test catches a bug; reverted this session.**
- Dropping the `IsReplacing` guard from `CellRecords.Dispose`: both disposal-moment tests fail (nothing was
  thrown), and the preparing one then sits out the hook's whole 30 s patience with its buffers already freed.
- `_disposed = false` instead of `true` in `Dispose`: the arrived-and-let-go test fails on both counts - the
  set took a hand-over after it had been disposed.
- Dropping `WaitForWhatIsBeingPrepared()` from `Renderer.Dispose`: the shutdown test fails with "the disposal
  did not wait for the thread packing the records" in 69 ms.
- One allocation inside `PackAndArm`: the three-thread test fails on "the thread that prepares" with 1,152
  bytes over the 12 measured replacements, while the other two threads still read zero - the reading really is
  per thread.
- The renderer keeping every record upload it is queued: the growth test fails with 792,856 bytes over the 16
  rounds against its 49,152-byte bound, a 16-fold margin.

**What was looked at, not only the tests.** `econ bench presentation --only presentation:planet-load --json`,
Release, on this PC: `"allocatedBytes":0` with the thread that packs now counted into the scene's bytes, over
214 full replacements of 4,800,024 bytes in 1,061 frames; median 1.069 ms, 99th 1.892 ms, slowest 1.969 ms, 0
hitches. The planet still packs on the frame's thread before T6 (`"cellRecordsPackedOnThread":2`, the frame's
own), so the new term reads zero there - which is what it should read, and it proves the new term does not
disturb the measurement T6 will take with it.

### Decision: how the bytes a packing allocates are counted (T5, 2026-12-29)
**Options:** Leave the test to read the whole process (`GC.GetTotalAllocatedBytes(precise: true)`), as
`ReplaceOffTheFrame_FrameAfterFrame_AllocatesNothing` does - strictly stronger than three per-thread readings,
but it names no thread, so a byte allocated by the packing cannot be told from one allocated anywhere else,
and `econ bench` cannot use it at all because a scenario's own threads are read one at a time
(`ScenarioMeasurement`, `AllocatedOnOtherThreads`). Keep a running count of the packing thread's own
`GC.GetAllocatedBytesForCurrentThread()`, as the upload thread does
(`TextureUploads.Staging.cs:79`) - but a packing runs on whichever thread of the pool took it, so a running
count of one thread's total would jump by whatever that thread had allocated elsewhere. Sum what each packing
itself allocated: read the thread's count at both ends of `PackAndArm` and add the difference.
**Sources:** the repo, read this session: `Renderer.BytesTheUploadThreadAllocated` and
`BytesTheLoadingThreadAllocated` are the two existing readings of this shape, and
`src/Mercator.Cli/PresentationSuite.PlanetLoad.cs:25` is where a scene's other threads reach a measurement.
`Mercator.Testing.Allocation.MeasureEveryThread`'s own remarks require that the reading count only the
threads the runs use.
**Chosen:** the third. `Renderer.BytesPackingRecordsAllocated` is the sum of what every finished packing
allocated, added once a hand-over with one interlocked add, and read before the set stops preparing so a
caller that waits for a hand-over sees its cost too. It costs a hand-over two reads of a thread-local counter,
never per cell. T6 needs it: the planet scene's bytes a frame are the frame thread's plus
`AllocatedOnOtherThreads`, so without it a scene preparing its records on the pool would report 0 bytes a
frame while a pool thread allocated.

**Also in this change.** `PlanetLoad.UploadBytesAllocated` is now `BytesAllocatedOffTheFrame` and sums the
upload thread's bytes with the packing's, so the planet's bench counts the thread that prepares from the
moment T6 moves the work there. `PlanetLoadTests` reads the new name.

**Notes for review.** `src/Mercator.Render/PublicAPI.Unshipped.txt`: one new public member,
`Renderer.BytesPackingRecordsAllocated`, the reading the decision above adds.

**The fast check is green, but only on a busy PC (Q4).** Three fast-tier tests exceed
`check.ps1`'s 3 s limit whenever a change to `src/Mercator.Render` pulls its 29 test projects into the check
and external load is under the 10 % share above which the limit is not judged: 11.6 s, 4.5 s and 3.7 s, in
`IdleGame.Rendering.Tests`, `Mercator.Cli.Rendering.Tests` and `Mercator.DevTools.Tests`. Each passes on its
own in 2-3 s. **Not this goal's doing:** with every source change of this session reverted and only a comment
line added to `CellRecords.cs`, enough to pull the same 29 projects in, the same three failed at the same
times. `check.ps1 -Whole` on the pre-session tree was green only because load happened to be 14 %, which
switches the limit off. Moving a test to the slow tier is a weakening of a check, so it is parked as Q4 rather
than done. The run this task is reported on is `pwsh -NoProfile -File scripts/check.ps1` **GREEN in 165.8s**
(29 of 41 test projects, all three gates `[ok]`, the only note the declared public API file) - green because
load happened to be 11 %, so the limit was not judged. Three earlier runs of the same tree were red on those
three tests alone at 7-9 % load. Everything this task touched is green on its own regardless:
`Mercator.Render.Tests` 463/463 (`CellRecordLifetimeTests` 6/6 in 384 ms) and `PlanetLoadTests` 5/5.

**Follow-ups noticed** (neither earns a task):
- The moment in the middle of `Renderer.Dispose` where it has stopped taking preparations but has not yet
  stopped the upload thread is covered by code (`TryStartPreparing`) and by the shutdown test's
  after-the-disposal assertion, but no test drives a hand-over arriving inside that window. Driving it needs a
  second set and a signal the renderer does not publish.
- `CellRecords` and `Mesh` now repeat the same three-part disposal (refuse while pending, refuse inside a
  frame, release), word for word in two places.

## 2026-12-29, T6: the 400,002-cell planet measured with another thread preparing its records

**What changed.** The lit planet scene now has two measured shapes, and the bench suite runs both:
`presentation:planet-load` as it was, and `presentation:planet-load-off-the-frame`, the shape a game runs. In
the new shape a thread of the scene's own writes the next full set of 400,002 records while the planet turns,
the engine checks and packs the set on a thread of the pool, and the thread that draws only hands the finished
set over (`CellRecords.ReplaceOffTheFrame`) and submits the frame. Nothing it does grows with the number of
cells. `benchmarks/speed-scenes.md` carries the shape, its budget and the command that measures it on its own.

**The numbers, Release `econ.exe`, 2560x1440, 2 frames in flight, direct3d12 on an RTX 3090, this PC.** Each
pass is 60 warm-up and 1,001 measured frames. The budget: median at most 3 ms, 99th percentile at most 6.9 ms,
no frame over 13.9 ms, 0 bytes a frame.

| Run | Median | 99th | Slowest | Bytes a frame | Full replacements | Hitches |
|-----|--------|------|---------|---------------|-------------------|---------|
| judged 1 | 1.0637 ms | 1.4063 ms | 1.4301 ms | 0 | 221 of 4,800,024 bytes | 0 |
| judged 2 | 1.0614 ms | 1.4047 ms | 1.5462 ms | 0 | 223 | 0 |
| judged 3 | 1.0636 ms | 1.4064 ms | 1.4618 ms | 0 | 218 | 0 |

All three passed every limit, and with room: the median is about a third of its 3 ms, the 99th percentile a
fifth of its 6.9 ms and the slowest frame a ninth of its 13.9 ms. **What else was running:** the owner was not gaming - no game process - and this agent session
was the only other load; the whole PC read 0.4 %, 1.2 % and 4.6 % busy in the moment before each run, and the
session itself runs on processors 16-31 under `agent-job.ps1`. The bytes a frame count the upload thread, the
pool threads that packed and the scene's own writing thread, all three (`PlanetLoad.BytesAllocatedOffTheFrame`).

**Its first baseline** was recorded from five Release launcher runs with `--record`: medians 1.0623, 1.0638,
1.0589, 1.0565 and 1.0575 ms, and the stored row is median 1.0589 ms, 99th 1.2576 ms, slowest 1.4104 ms. One
line added to `benchmarks/baselines.jsonl`; nothing in it was changed (`git diff`: 1 insertion, 0 deletions).

**The old row did not move, and was not re-recorded** (questions.md, A1). Three judged runs of
`presentation:planet-load` beside the new ones read medians 1.0673, 1.0657 and 1.0642 ms - the same 1.069 ms
T5 measured before this task touched anything - so the second shape costs the first nothing. Its stored
baseline of 0.3803 ms is `work/lit-planets` T8's and still stands; the run reports the median as +180 % against
it, as it did before this task, and a baseline difference does not fail this scenario.

**What moving the work bought, the two shapes side by side.** Three runs each, same session:

| | Median | 99th | Slowest |
|-|--------|------|---------|
| prepared on the frame | 1.0642 - 1.0673 ms | 1.9170 - 2.5720 ms | 2.2399 - 3.2191 ms |
| prepared off the frame | 1.0614 - 1.0637 ms | 1.4047 - 1.4064 ms | 1.4301 - 1.5462 ms |

The median is the same because it is not the packing's: the frame's own JSON shows
`waitedForAFrameInFlightMilliseconds` 1.0233 of a 1.0793 ms frame, so a median frame of either shape is
waiting on the pace of two frames in flight, not working. What the move bought is the tail, which is what the
goal was given for: the 99th percentile falls by 27 to 45 % and the slowest frame by 33 to 54 %, and the
slowest frame stops wandering with the load (2.24 to 3.22 ms on the frame, 1.43 to 1.55 ms off it). No frame
of the new shape missed any limit, so the fourth acceptance item does not arise.

**What was looked at, not only the tests.** The scene's picture was written by
`econ bench presentation --only presentation:planet-load-off-the-frame --pictures tmp/planet-off-the-frame`
and opened in this session: the lit planet still stands, green continents over a dark blue sea, the sun over
the camera's left shoulder with a day side, a terminator and an ambient-lit night limb, and the coasts stepped
cell by cell where the land stands over the sea. The same run's JSON says the shape really ran:
`frameThread` 2 against `cellRecordsPackedOnThread` 14, `cellRecordsCheckedOnTheFrameThread` 0,
`cellRecordHandOversRefused` 0, `cellsInRecordSets` 400002, `allocatedBytes` 0.

**Tests.** `PlanetLoadOffTheFrameTests` (3, 45 ms, 642 cells) holds the fast-tier claims, and
`PlanetLoadTestsFullSize` holds them at 400,002 cells.

**Each test catches a bug; reverted this session.**
- One allocation inside the pass that writes records: the allocation test fails with 704 bytes over the
  measured frames, where the frame thread still reads zero - the scene's own writing thread really is counted.
- `Replace` instead of `ReplaceOffTheFrame` in the hand-over: the frame-thread test fails on the thread that
  packed (30 against the frame's own 30), and the full-size cases fail on the bench report's own line, which
  then says 642 (or 400,002) records checked on the thread that draws instead of 0.
- A capture that still named `planet:fill` would fail the zone test, whose whole assertion is that the only
  zone inside the frame is `planet:hand-over`.

### Decision: how the second shape is built and measured (T6, 2026-12-29)
**Options:** A scene class of its own - the two shapes could then drift apart, and 300 lines of planet, surface
and camera would be copied for a difference of three methods. One scene with the shape as a word of its
construction, as `MeshLoad`'s two rows already are (`PresentationSuite.MeshLoad.cs:13`,
`MeshLoadScenario(bool upload)`) - the planet, the surface, the camera, the light and the picture are one
piece of code the two rows share, and only where the records are written and handed over differs. A setting
read at run time - nothing would then pin which shape a baseline row belongs to.
**Sources:** the repo, read this session: `MeshLoadScenario(bool upload)` and
`DevToolsConsoleScenario(toolsOpen:)`, `ModDevModeScenario(modeIsOn:)`, `BindLoadTickScenario(watched:)` are
four rows already built this way, each a scenario name of its own with a baseline of its own.
**Chosen:** the second. `PlanetLoad(bool preparedOffTheFrame)` and `PlanetLoadScenario(bool offTheFrame)`, two
scenario names, two baseline rows, one scene.

### Decision: where the thread that writes the records comes from (T6, 2026-12-29)
**Options:** The thread pool, a work item per set - the pool is already where the engine's own packing runs,
but a scene asking the pool for a job every few frames pays for the request on the frame and the job object
is an allocation unless it is pooled by hand. A thread of the scene's own, parked on a kernel event between
passes - which is what every other scene of this suite that has heavy work already uses
(`SceneWorkThread`, nine scenes), and its own comment records why a kernel event and not a
`ManualResetEventSlim`: the slim one creates its lock object the first time a wait really blocks, 24 bytes
landing inside a measured frame as readily as before one. A busy-waiting thread - a core burnt for nothing.
**Sources:** the repo, read this session: `SceneWorkThread` and its test
(`SceneWorkThreadTests.BytesAllocated_OverPassesThatAllocateNothing_StaysWhereTheFirstPassLeftIt`), and the
nine scenes that take one. The measurement this task ran is the evidence it holds: 0 bytes a frame over three
passes of 1,061 frames with the thread woken 218 to 223 times.
**Chosen:** the scene's own thread, through the existing helper. The helper was the text scenes' by name only
(`TextWorkThread`), so it is renamed `SceneWorkThread` and takes the thread's name, rather than a second copy
of 60 lines of threading and allocation accounting being written beside it. It gained one member, `PassFinished`,
which is how a frame asks whether the next set is ready without waiting for it.

### Decision: how the scene's two arrays of records keep out of each other's way (T6, 2026-12-29)
**Options:** One array, with the writing thread waiting for `IsPreparing` to clear before it refills - the
caller's memory is its own again long before the set arrives, so this works, but the waiting would be a spin
on another thread or a second signal, and a frame would have to wake the writer at a moment that is not the
hand-over. Two arrays the frame swaps over as it hands one of them to the engine - the writer always has an
array nobody is reading, because the frame only hands a set over when the last one has fully arrived, and the
swap is two reference writes on the frame. Three or more - nothing to buy with the third, because a hand-over
is never armed while the one before it is still out.
**Sources:** `CellRecords.ReplaceOffTheFrame`'s own contract, read this session
(`src/Mercator.Render/CellRecords.cs:157-196`): the records handed over are read on another thread and must
stay unchanged until `IsPreparing` clears, and the set refuses a second hand-over while `IsReplacing` holds.
**Chosen:** two arrays. One more array of records in setup, 4.8 MB at the measured size, and nothing waits.

**Also in this change.** `PlanetLoad.Produced` now says how many of the last set's records the thread that
draws checked and packed itself - 0 for the new shape, 400,002 for the old one - so a reader of the bench
report alone can tell which shape ran, without opening the frame JSON. `PlanetLoad.cs` passed the 400-line
guard limit once the second shape was in it, so the surface and the record paths moved to
`PlanetLoad.Records.cs` as a partial, the way `FrameLoad` and `MomentReportLoad` are already split.

**The new row is not in the acceptance's drawn inventory.** `presentation-acceptance:planet-load` goes on
measuring the old shape beside the rest of the drawn inventory. The acceptance's rows are measured in one pass
against baselines of their own, so adding a row there is a second five-run recording of the whole acceptance,
which this goal did not ask for and A1 did not settle. One line in `PresentationAcceptance.TheDrawnInventory`
to add it later.

**Notes for review.** `src/Mercator.Render/PublicAPI.Unshipped.txt` is listed as changed; that is T4's and
T5's two members, not this task's - this task added no public engine API and no new note.

**Follow-ups noticed** (neither earns a task):
- Nothing in a test proves the scene's two arrays never meet: the engine cannot see a caller writing into an
  array it is packing, and the promise is held by the frame only handing a set over when the last has arrived.
  The argument is in the code; a test would need the engine to publish when a packing reads.
- The acceptance row above.

## 2026-12-29 - T7: the guide and a mod show how to hand records over

`docs/modding/a-planet-of-cells.md` gained **Prepare the records off the thread that draws**: where the
checking and the packing run, that the handed-over array is the engine's until `IsPreparing` clears and the
caller's own after it, that a record no lit mesh can be drawn from lands on `Refusal` instead of being thrown,
the two arrays a caller keeps and why, and T6's measured numbers both ways (99th percentile 1.92 to 2.57 ms
packing on the frame against 1.40 ms off it; worst frame 2.24 to 3.22 ms against 1.43 to 1.55 ms; budget 6.9
and 13.9 ms; nothing allocated a frame). Its *What it costs* section gained the upload cost of a set: 12
bytes a cell, 4,800,024 bytes at 400,002 cells, about 220 frames at the default allowance.

**The page's example is a file the gate builds.** The block is
`testmods/TestMod.Presentation/WidgetTower.OffTheFrame.cs` character for character, and
`PlanetGuideTests.PlanetGuidesExamples_AreTheCommittedFilesTheGateCompiles` reads every titled block of the
page and holds it to the committed file. That is how the mod guide's own blocks are held
(`ModdingGuideTests.GuidesFiles_AreTheCommittedSampleAndThePackThatModsIt`); `ModdingGuide.Read()` gained a
`ReadPage(file)` beside it rather than a second copy of the fence reader. The reasoning is in questions.md, A4.

**The stand-in presentation mod hands a surface over off the frame's thread**, through the public render API
alone: `WidgetTower.RecolourOffTheFrame`, with `IsPreparingTheRecolouring`, `RecolouringRefused` and
`RecolouringPackedOnThread` beside it. The tower is now a partial class and the new path is its own file, so
the page's example is a whole file a reader can follow. The mod's own count check was left out: the engine's
own `ReplaceOffTheFrame` already refuses a set of the wrong size, and the example reads better without a
second one.

**Evidence.** `GREEN in 101.8s` (build 6.4s, fast tests 88.5s, guard scan 6.9s). New tests:
`PlanetGuideTests.PlanetGuidesExamples_AreTheCommittedFilesTheGateCompiles`, and in `WidgetTowerTests`
`RecolourOffTheFrame_WithTheWallsArrayRefilledOnceThePreparingClears_DrawsTheColoursHandedOver`,
`RecolourOffTheFrame_OfEveryWall_ChecksAndPacksNoneOfThemOnTheThreadThatDraws` and
`RecolourOffTheFrame_WithAWallNoMeshCanDraw_NamesTheWallAndGoesOnDrawingTheColoursItHolds`.
`ModdingGuideTests` (6, slow) was run too, because this task changed the reader it uses: all passed.

**Each test catches a bug.**
- The page drifting from the file: changing one identifier in the page's block turned
  `PlanetGuidesExamples_AreTheCommittedFilesTheGateCompiles` red; reverted.
- `IsPreparing` clearing before the packed copy is taken: a mod that refills its array the moment the API
  says it may would then draw the colour it wrote over, which the first tower test reads off the picture.
- `Replace` instead of `ReplaceOffTheFrame` in the mod's hand-over: the second tower test fails on the frame's
  own report, which then counts four walls checked on the thread that draws instead of none.
- A refusal that threw, or one with no cell named: the third tower test fails on both, and on the walls still
  showing the colours the tower holds.

**What was looked at, not only the tests.** The picture the hand-over drew,
`mod-lit-tower-handed-over-off-the-frame.png`, was opened in this session: the two walls facing the camera
stand in the blue and the orange handed over, not the magenta the test wrote over its own array with after
the preparing cleared, and the background is the tower's own blue.

**Notes for review.** `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` is listed as changed: four
lines for the stand-in mod's new hand-over members, which a mod test calls.
`src/Mercator.Render/PublicAPI.Unshipped.txt` is T4's and T5's, not this task's.

**Follow-up noticed** (does not earn a task): the page's measured numbers are prose, so a later run that
moves them will not turn anything red; only the example itself is held to the engine.

## 2026-12-29 - Finish: the full check and Adversary round 1

**The full check on this PC.** `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 1,164.6s** on
commit 0598a744 (build 106.7s, tests (all) 1,051.2s, guard scan 6.7s). It was run locally as well as on CI
because this goal changed what the graphics card draws (`src/Mercator.Render`, workflow doc, *Review once per
goal*). Two "Notes for review", both with reasons already in progress.md: the declared public API of
`src/Mercator.Render` (T2's three members, T4's one, T5's one) and of `testmods/TestMod.Presentation` (T7's
four).

**A first `-Full` run of this session went RED, and the cause was mine, not the work's.**
`Mercator.Quality.Tests.BaseBuildCacheTests` resolves `HEAD` by running git while the test runs; I committed
status.md (0598a744) while that run was in flight, so `HEAD` moved under it - the second `Of("HEAD")` built a
new sha instead of reusing the cache, and `HEAD~1` became the f60da0c8 the fixture had already built, which
is why `head.Sha != before.Sha` and `before.Built` failed. Nothing in the goal's own work is involved. The
re-run with HEAD frozen is the green one above. **For the next session:** never commit on a branch while
`check.ps1 -Full` is running on it.

**Adversary round 1: SHIP.** No blocking findings. Its own gate run in a detached worktree at 0598a744 read
GREEN in 256.6s (fast), with `tests/Mercator.Render.Tests` 26/26 and `tests/Mercator.Cli.Rendering.Tests`
55/55 of the slow tier in Release.

Its probes that held, as independent evidence: two buffers in rotation instead of three is caught by the
rotation test; the lease broken (the preparing flag cleared before the pack) crashes the test host; counting
every pack as the frame thread's is caught at both sizes. Two sets handed over at once both arrive
pixel-exact with zero bytes allocated process-wide. At four times the measured size, 1,600,002 records, the
frame thread packs none of them and the hand-over call itself is flat - 0.0003 ms at 1,600,002 records
against 0.0021 ms at 2. Its own Release bench runs reproduce the tail: off the frame, 12 busy threads beside
it, median 1.052 ms, 99th 1.390 ms, slowest 1.406 ms, 0 hitches, 0 bytes, against on the frame under the same
load 1.061 / 2.790 / 3.185 ms - the tail falls by 50 % and 56 %, so the budget holds on a loaded PC and not
only an idle one. `benchmarks/baselines.jsonl` is one insertion and zero deletions with the old
`presentation:planet-load` row byte-identical, so A1's claim holds. No process file is in the diff, no test
was removed, skipped or renamed, no suppression was added and no budget was loosened.

**Fixed in this session, no second review (workflow doc: a note that takes a minute).** status.md's
`**Health:**` read `on-track` while Q4 is parked and unanswered; `slowed` is what the workflow defines for a
parked question, and `work/lit-planets` was corrected the same way at its own finish. It is `slowed` from
here on, and the goal goes to the owner with Q4 still his to answer.

**The adversary's remaining notes and risks, none of which earns a task** (workflow doc, *Keep the goal the
size it was approved at*: none is a *Done when* item unmet, and the goal's own use reaches none of them):
- `Refusal`'s text and `IsPreparing` reach no frame report; only the refusal count does. Agreed and already
  this goal's own follow-up from T2 and T3; the T4 decision record argues it against the
  `TexturesFailed`/`ArtTexture.Failure` precedent, which reports a count and not the reason either.
- `src/Mercator.Cli/PlanetLoad.cs` never reads `SceneWorkThread.Failure` as `TextLoad` does, so a
  record-writing pass that threw would leave the scene handing over stale records while reporting healthy
  frames. Agreed, and worth doing; `WriteTheNextRecords` writes two floats and an int per cell into an array
  it owns, so nothing in the repo reaches it.
- `RecordsCheckedOnTheFrameThread` counts what `CellRecords.Pack` did, so it pins "the packing ran elsewhere"
  rather than the broader "nothing the frame does grows with the number of cells": a per-cell loop added
  elsewhere in `ReplaceOffTheFrame` would read 0. True, and T3's acceptance asked for the narrower claim; the
  broader one is held by the allocation tests and by the measured flat hand-over above, not by the counter.
- `CellRecords.cs:187-193` takes the caller's array into the packing before `Owner.TryStartPreparing()`, so a
  hand-over refused in the shutdown window holds a 4.8 MB reference until the next `Take`. Benign: the work
  item was never queued, so nothing reads it, and the renderer is going away.
- `ReplaceOffTheFrame` queues onto the shared thread pool with no timeout anywhere, so a game that saturated
  the pool would delay a hand-over and both disposals would wait on it. Nothing in the repo starves the pool
  and `Mesh.UpdateAsync` carries the same exposure, which is the precedent T2 chose deliberately.
- Two threads calling `ReplaceOffTheFrame` on one set at once would both pass the `IsReplacing` guard, which
  is a read-then-set and not atomic. Pre-existing: `Replace` has had the same hole since before this goal, and
  the type is documented as the renderer thread's.
- `CellRecords.Dispose` and `Mesh.Dispose` repeat the same three-part disposal word for word. Already this
  goal's own T5 follow-up.
- The off-the-frame median equals the on-the-frame median because both shapes are GPU-bound at about 1.06 ms;
  all of the gain is in the tail. Said plainly in T6 above and in the guide. Not a finding, a reminder.

**Nothing disagreed with.** Every note above is accepted as true; what differs is only whether it earns a
task, and none does.

**Still parked for the owner:** Q4 (three fast-tier tests outside this goal over the 3 s limit: move them to
the slow tier, speed them up, or leave them). The adversary could not reproduce the overruns because every
run of its own loaded the PC past the 10 % share at which the limit stops being judged, but it accepted the
mechanism: a comment-only change to `src/Mercator.Render/CellRecords.cs` pulls in the same 29 projects, so
any change this goal could make reaches them. The fast check is reliably green only on a busy PC until the
owner answers.
