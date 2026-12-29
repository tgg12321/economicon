# Smooth planets while their history plays

## For the owner
**What changed for you:**
- The hitch you could see when a planet changed is gone
- A planet's worst frames are about half as long when it changes
- Games and mods can change a planet this way too

**Before you merge:**
- Three checks unrelated to this work run too long on this PC; your answer is waiting
- The older planet measurement still reads high against its stored number

## Details

### What was built

`CellRecords` gained a second way to take a full replacement, `ReplaceOffTheFrame`, in which both the checking
of every record and the packing of it run on a thread of the pool and the frame's thread does nothing that
grows with the number of cells: one count check and one queueing, both O(1). `IsPreparing` says when the
caller's own memory is free again (as soon as the engine has its own copy, four frames in five before the
replacement has arrived), `IsReplacing` says when the whole journey is over, and `Refusal` names the cell and
the part at fault of a record that cannot be drawn - the same check and the same words `Replace` uses, since
a refusal found off the frame's thread has no call left to throw out of. `CreateCellRecords` and `Replace`
are untouched and every one of their tests passes unchanged. No SDL type reaches the public API.

Three counters make the path visible to an agent without a window: `FrameReport.CellRecordHandOversRefused`,
the records the frame's thread checked and packed itself, and which thread really packed the last set, all in
the frame report's JSON. `Renderer.BytesPackingRecordsAllocated` lets a scene count what a pool thread
allocated, so a bench shape that prepares off the frame cannot report 0 bytes a frame while a pool thread
allocates.

The lit planet scene now has two measured shapes: `presentation:planet-load` as it was, and
`presentation:planet-load-off-the-frame`, the shape a game runs, in which a thread of the scene's own writes
the next full set of 400,002 records while the planet turns. `docs/modding/a-planet-of-cells.md` shows the
way, and its example is `testmods/TestMod.Presentation/WidgetTower.OffTheFrame.cs` character for character,
a file the gate builds and the stand-in mod draws a picture with.

**How to see it working.**

```
dotnet test tests/Mercator.Render.Tests --filter "FullyQualifiedName~CellRecord"
dotnet run -c Release --project src/Mercator.Cli -- bench presentation --only presentation:planet-load-off-the-frame --json
dotnet run -c Release --project src/Mercator.Cli -- bench presentation --only presentation:planet-load-off-the-frame --pictures tmp/planet-off-the-frame
```

The JSON carries `cellRecordsCheckedOnTheFrameThread` 0 against `cellRecordsPackedOnThread` on another thread,
`cellsInRecordSets` 400002 and `allocatedBytes` 0; the picture is the lit planet with its land standing over
its sea.

### The numbers

Release `econ.exe`, 2560x1440, 2 frames in flight, direct3d12 on an RTX 3090, 1,001 measured frames after 60
warm-up, on this PC. Budget: median at most 3 ms, 99th percentile at most 6.9 ms, no frame over 13.9 ms, 0
bytes a frame.

| Run | Median | 99th | Slowest | Bytes a frame | Full replacements | Hitches |
|-----|--------|------|---------|---------------|-------------------|---------|
| judged 1 | 1.0637 ms | 1.4063 ms | 1.4301 ms | 0 | 221 | 0 |
| judged 2 | 1.0614 ms | 1.4047 ms | 1.5462 ms | 0 | 223 | 0 |
| judged 3 | 1.0636 ms | 1.4064 ms | 1.4618 ms | 0 | 218 | 0 |

All three pass every limit with room. What the move bought is the tail, which is what the goal was given for:
the 99th percentile falls by 27 to 45 % and the slowest frame by 33 to 54 %, and the slowest frame stops
wandering with the load (2.24-3.22 ms prepared on the frame, 1.43-1.55 ms prepared off it). The median is the
same in both shapes because it is not the packing's: the scene is GPU-bound at about 1.06 ms a frame, and a
median frame of either shape is waiting on the pace of two frames in flight rather than working. The
adversary reproduced the tail independently under 12 busy threads: 99th 1.390 ms and slowest 1.406 ms off the
frame against 2.790 ms and 3.185 ms on it, so the budget holds on a PC in use and not only an idle one.

T1's measurement, which chose the design, is in progress.md: whenever a replacement is armed, the packing is
75-88 % of a slow frame's CPU on a quiet PC and the caller's own fill is the next biggest piece; a frame that
arms nothing can be just as slow and carries no per-cell work at all, which is the GPU and not the engine.

### The adversary's verdict

**SHIP**, round 1, no blocking findings. Its probes caught every mutation it tried (two buffers in rotation
instead of three, the lease on the caller's memory broken, every pack counted as the frame thread's), and at
four times the measured size - 1,600,002 records - the frame thread packs none of them and the hand-over call
is flat: 0.0003 ms at 1,600,002 records against 0.0021 ms at 2.

**Nothing was disagreed with.** Its eight notes and three risks are all accepted as true; none earns a task,
and all are listed as follow-ups below. One was fixed in this session: status.md read `on-track` while a
question was parked, and is now `slowed`.

### Assumptions (each is yours to reverse)

- **A1** - should the new measured shape replace the planet measurement this PC has a stored number for, or
  stand beside it? *Chosen:* stand beside it, with a first number of its own from five runs; no stored number
  overwritten and no budget moved.
- **A2** - what is the hand-over called, and how does the caller learn its memory is free again? *Chosen:*
  `ReplaceOffTheFrame` with two flags, `IsPreparing` for the caller's memory and `IsReplacing` for the whole
  journey; no task to await, because a task a frame allocates (442 bytes, measured) is the thing this goal
  exists to remove.
- **A3** - how does a cell that cannot be drawn reach the caller, when there is no call left to throw out of?
  *Chosen:* `Refusal` held on the set, cleared when it next takes a replacement; the set goes on drawing what
  it holds, and the cell is named exactly as `Replace` names it.
- **A4** - how is the guide's example "compiled by a test"? *Chosen:* held character for character to a
  committed file the gate already builds and the stand-in mod draws with, the way the mod guide's own blocks
  are held, rather than a build of its own costing minutes of gate time.

### Decisions (progress.md holds each in full)

- **Where the checking and packing run, and how the caller's memory is handed over** (T2): a pool thread
  prepares into the engine's own array while the caller lends its own, as `Mesh.UpdateAsync` already does for
  a shape, queued by `ThreadPool.UnsafeQueueUserWorkItem` over one reusable work item the set owns for life.
  Chosen over packing inside the upload thread's staging copy (it would undo the three buffers in rotation)
  and over the engine lending the caller memory (4.8 MB and producer coupling for a hazard the API can instead
  make plain). `Task.Run` was rejected on a measurement: 442 bytes of garbage a replacement.
- **How an agent sees a refused hand-over** (T4): `FrameReport.CellRecordHandOversRefused` as a running total
  since the renderer was made rather than a count from the frame's start, because a refusal found off the
  frame's thread would otherwise belong to no frame at all. One volatile int read a frame.
- **How the bytes a packing allocates are counted** (T5): `Renderer.BytesPackingRecordsAllocated`, summed once
  a hand-over with an interlocked add and read before the set stops preparing, never per cell.
- **How the second bench shape is built** (T6): one scene with the shape as a word of its construction, two
  scenario names and two baseline rows, as four other rows in the bench already are - not a scene class of its
  own (300 lines copied for a difference of three methods) and not a setting read at run time (nothing would
  pin which shape a baseline belongs to).
- **Where the scene's writing thread comes from** (T6): the scene's own thread through the existing helper,
  renamed `SceneWorkThread` since it was the text scenes' by name only, rather than 60 lines of threading
  copied beside it.
- **How the scene's two arrays keep out of each other's way** (T6): two arrays, one more in setup at 4.8 MB,
  so nothing waits.
- Two routine ones from T1: two zone names in the scene rather than one around the whole arming (one zone
  cannot say which of the two per-cell loops a slow frame goes on), and `FramePass.Bind` returning the pass.

### Notes for review from the check (neither is a failure)

- `src/Mercator.Render/PublicAPI.Unshipped.txt` changed - the declared public API, which is what T2, T4 and T5
  were asked to add: `ReplaceOffTheFrame`, `IsPreparing` and `Refusal` on `CellRecords`,
  `FrameReport.CellRecordHandOversRefused`, `Renderer.BytesPackingRecordsAllocated`.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed - four lines for the stand-in mod's own
  hand-over members, which T7's mod test calls.

No test was removed, skipped or renamed, no suppression was added, no analysis setting or package version
changed, no budget was loosened and no process file is in the diff.

### Still parked for you

- **Q4** - three fast-tier tests outside this goal (a first-time text drawing test, a test that opens every
  developer tool at once, a screen-size test) run longer than the fast check's 3 s limit whenever a change to
  `src/Mercator.Render` pulls in the 29 projects that depend on it and the PC is quiet enough for the limit to
  be judged. Move them to the slow tier (recommended), speed them up, or leave them. Not caused by this goal:
  reproduced with every source change of the session reverted and only a comment line added. The adversary
  could not reproduce the overruns because its own runs loaded the PC past the share at which the limit stops
  being judged, but accepted the mechanism.

### Follow-ups (none earns a task)

- `Refusal`'s text and `IsPreparing` reach no frame report; only the refusal count does, so an agent reading a
  run cannot see *why* a hand-over was refused. The texture path reports a count and not the reason either.
- `src/Mercator.Cli/PlanetLoad.cs` never reads `SceneWorkThread.Failure` as `TextLoad` does, so a
  record-writing pass that threw would leave the scene handing over stale records while reporting healthy
  frames. Nothing in the repo reaches it: that pass writes two floats and an int per cell into its own array.
- `RecordsCheckedOnTheFrameThread` counts what `Pack` did, so it pins "the packing ran elsewhere" rather than
  the broader "nothing the frame does grows with the number of cells"; the broader claim is held by the
  allocation tests and the measured flat hand-over instead.
- A hand-over refused in the renderer's shutdown window holds the caller's 4.8 MB array until the next
  hand-over. Benign: the work item was never queued and the renderer is going away.
- `ReplaceOffTheFrame` queues onto the shared thread pool with no timeout, so a game that saturated the pool
  would delay a hand-over and both disposals would wait on it. `Mesh.UpdateAsync` carries the same exposure.
- Two threads calling `ReplaceOffTheFrame` on one set at once would both pass the `IsReplacing` guard, which is
  a read-then-set and not atomic. Pre-existing: `Replace` has had the same hole, and the type is documented as
  the renderer thread's.
- `CellRecords.Dispose` and `Mesh.Dispose` repeat the same three-part disposal word for word.
- Nothing in a test proves the bench scene's two arrays never meet; the engine cannot see a caller writing into
  an array it is packing, and the promise is held by the frame only handing a set over when the last arrived.
- The hitch capture keeps the *first* frames over its threshold rather than the worst, which is what made T1's
  measurement awkward; a capture that kept the worst would have answered in one run.
- The guide's measured numbers are prose, so a later run that moves them turns nothing red.
- The older `presentation:planet-load` row has now read about +180 % against its stored number across two
  goals, information only in both (a baseline difference does not fail that scenario). Correctly not
  re-recorded here, but you may want to decide about the row itself.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 1,164.6s** on commit 0598a744 (build 106.7s,
tests (all) 1,051.2s, guard scan 6.7s), run locally as well as on CI because this goal changed what the
graphics card draws. An earlier `-Full` run of the same session went RED only because status.md was committed
while it was in flight and one quality test resolves `HEAD` by running git as it runs; the re-run with HEAD
frozen is the green one.
