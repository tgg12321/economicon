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
