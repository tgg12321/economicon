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
