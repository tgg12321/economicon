# Progress

## Planned 10 tasks, 2026-12-10

Planned from `goal.md` (approved), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 4.1, 4.3, 4.7 and 6,
and the code the goal touches (`IStateStore`, `IWorldStore`, `TableStore`, `ByteForm`, `EntityIdStore`,
`EntityIdAllocator`, `WorldStores`, `World`, `World.Commands`, `ByteWriter`/`ByteReader`,
`Economicon.Content`, `src/Economicon.Cli`'s `EngineSuite`, `benchmarks/baselines.jsonl`).

**Why 10 and not 6 to 8.** `goal.md` has 10 *Done when* items (it estimates "about 8 tasks"). Its *Risks and
unknowns* asks in so many words for the measurement, the two types, the compression spike and each
implementation to be separate tasks, for context size. Three items are too large for one session each and are
split: reading every store's byte form back (T3) from the snapshot that uses it (T4); the snapshot (T4) from
restore and the continuation check (T5). The mod proof (T9) and the scenario file (T10) stay separate because
the first is the moddability gate for the whole goal and the second waits on another lane. No task is only a
test, a doc record or a gate re-run.

**The dependency state at planning time** (`git fetch` in this session):
- `origin/main` is at `f7ad2dc`, which already carries the empty `Economicon.Persistence` project (tier L,
  referencing `Economicon.Core` and `Economicon.Sim`, so it reaches `Economicon.Content` transitively) and its
  test project. **Every "[waits] ... needs the empty `Economicon.Persistence` project on `main`" clause of
  goal.md is therefore already satisfied**; T4 to T9 are not blocked.
- `m2-run-reports` is **not** on `main` (no scenario-file work in its history). T10 is the only task that
  waits; its first acceptance criterion carries the wait, which is not an owner question (goal.md, *Approach*,
  step 0).
- `Economicon.Content` is on `main`, as are all of M1, `m2-binary-format` (`ByteWriter`, `ByteReader`,
  `ByteFormatException`, `[ByteFormat]` and the generator, `ByteLimits`) and `m2-commands-events`
  (`World.QueuedCommandCount`, `World.GetQueuedCommand`, `World.EventQueueIsEmpty`, tunables in an engine
  table store).

**Numbers the plan was sized against.** `benchmarks/baselines.jsonl` has `engine:core-load` at a 2.06 ms
median and a 2.42 ms maximum on the owner's PC, so the slack to 13.9 ms is about 11.5 ms for a copy of
`core-load`'s stores plus the 32 MB large grid table. `TableStore.WriteBytes` already writes a header and then
each column as a blittable block (`ByteForm` aligns blocks to 8 bytes), so a direct block copy is available to
T1 as its second way of copying.

**Task order.** T1 (the measurement, the goal's named unknown) and T2 (the two types, which need no world and
unblock `m3-defs-database` T7 and T8) first. T2 has no dependency, so it can run before or beside T1. Then the
vertical slices in the order *Approach* gives: read-back (T3), snapshot (T4), restore and continuation (T5),
compression (T6), the background worker (T7), `autosave-load` in `econ bench` (T8), the mod proof and the two
gates (T9), the scenario file (T10, waiting).

**Owner files these tasks may change** (all marked `open` in `quality/protected-paths.txt`, each with its
one-line reason in this file when it happens): `src/**/PublicAPI.Unshipped.txt` (T2, T3, T4, T6, T7),
`benchmarks/baselines.jsonl` (T8, the first `autosave-load` baseline only) and `.verified.*` goldens (T2, and
T3 if a store's byte form must change to be read back). No task needs a process file.

**The "Gates" outcome** is confirmed by `finish-goal` (the full check and CI once, at the end); T9 carries the
local full gate and the `../tradegame-game` gate, since no task may exist only to re-run gates.

## T1: the boundary copy, measured, 2026-12-11

Throwaway code only: a console program in the gitignored `tmp/boundary-copy/` (eight files, in no project of
`Economicon.slnx`), built and run `-c Release`. Nothing was added to `src/`, no baseline was committed, and the
diff of this task is this progress entry, `plan.json` and `status.md` alone.

**The world it measured.** `core-load` at its own size (100,000 entities in four archetypes, ten visit systems,
a 65,536-row field store, 1,000 removals and 1,000 spawns a tick, every store hashed every tick) on a
`JobScheduler` of 8 threads, plus a second module registering one table store of 1,000,000 rows by four
8-byte columns as a 1,000 x 1,000 grid, filled once at setup and never written again, and one tunable (a world
whose modules register none has no tunables store at all - `WorldTunables.Build`, src/Economicon.Sim/WorldTunables.cs:144).
Copies were taken between ticks, each right after `World.Advance()` returned, which is where an autosave's copy
sits. The stores were listed through `World.HashTrail` (the only public way to list every store of a world
today) and copied through `IStateStore.WriteBytes`.

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D (16 cores, 32 GB), Windows 11, Release, x64. Not idle: a
qemu VM, Steam and two games were resident while this ran.

**Bytes copied** (one snapshot of this world, 8 stores, 36,524,528 B = 34.8 MiB):

| Store kind | Store | Bytes |
|---|---|---|
| the large grid table | `engine:autosave-grid` | 32,000,024 |
| `core-load`'s stores | `engine:core-load-level` | 1,600,048 |
| | `engine:core-load-extent` | 1,200,032 |
| | `engine:core-load-weight` | 800,032 |
| | `engine:core-load-field` | 524,312 |
| | `engine:core-load-total` | 32 |
| | **together** | **4,124,456** |
| the entity ID store | `engine:entity-ids` | 400,016 |
| the tunables store | `engine:tunables` | 32 |

**Times**, three consecutive runs of 20 warm-up and 200 measured copies each (600 measured copies per way):

| What | Median (ms) | 99th (ms) | Max (ms) | Over 13.9 ms |
|---|---|---|---|---|
| tick, no copy | 2.240 / 2.232 / 2.261 | 2.631 / 2.716 / 2.714 | 2.957 / 2.731 / 2.764 | 0 of 600 |
| way 1 copy alone | 1.485 / 1.510 / 1.500 | 1.899 / 1.835 / 1.872 | 2.118 / 1.901 / 1.949 | 0 of 600 |
| way 2 copy alone | 1.479 / 1.560 / 1.587 | 1.790 / 1.945 / 2.237 | 1.867 / 1.998 / 2.492 | 0 of 600 |
| tick + way 1 copy | 3.815 / 3.898 / 3.864 | 4.605 / 4.962 / 4.527 | 4.792 / 5.011 / 4.548 | 0 of 600 |
| tick + way 2 copy | 3.984 / 3.905 / 3.932 | 5.023 / 4.465 / 4.490 | 5.180 / 4.480 / 5.099 | 0 of 600 |

**Allocated on the copying thread** (`Economicon.Testing`'s `Allocation.Measure`, 5 warm-up and 50 measured
copies, the process built with `ConcurrentGarbageCollection` off as that measurement requires): way 1 **0 B**
over 50 copies; way 2 10,000 B over 50 copies (200 B a copy: one small writer object per store that is not
block-copied, which pooling those writers would remove).

**`core-load`'s tick on this PC and the slack.** The committed baseline for `engine:core-load` on this exact CPU
(benchmarks/baselines.jsonl) is a median of 2.0569 ms, a 99th percentile of 2.2535 ms and a maximum of
2.4241 ms, so the slack to 13.9 ms is **11.48 ms** against its maximum and 11.84 ms against its median. This
spike's own tick, which is that world plus the unwritten 32 MB store, measured 2.232 to 2.261 ms median and at
most 2.957 ms, which agrees with the baseline. The copy needs 1.5 ms of the 11.48 ms.

**Does the budget hold?** Yes, with room: the worst tick with the copy in it over 600 autosave-shaped copies was
5.01 ms against a budget of 13.9 ms, and the copy's own worst was 2.12 ms against 11.48 ms of slack. The
owner's question under *Owner decides* (a different state layout) is **not** parked: copying the stores at the
tick boundary meets the budget, so T3 to T9 go on as planned. Two earlier runs, taken while the PC was busier,
had the **tick itself** spike to 11.09 ms with no copy at all and the copy to 29 ms; the tick-only spikes show
that noise is the machine and not the copy, and the three runs above were taken quieter, as *Performance*'s
"re-measured once the PC is quieter" rule allows.

### Decision: how the boundary copy is made (T1, 2026-12-11)
**Options:**
- **Way 1, each store's `WriteBytes` into a pooled growable `IBufferWriter<byte>`, one writer per store, reused
  between copies.** Measured 1.485 to 1.510 ms median, at most 2.12 ms over 600 copies, and **0 bytes**
  allocated on the copying thread. Uses only the seam every store already has
  (`IStateStore.WriteBytes`, src/Economicon.Sim/IStateStore.cs:21), so a mod's store and the engine's are
  copied by the same code with no registration, and the bytes are by construction the bytes M1 hashes
  (`TableStore.WriteBytes` and `HashOfTheForm` walk the same header and blocks,
  src/Economicon.Sim/TableStore.cs:176 and :212; the same in `Component`, src/Economicon.Sim/Component.cs:69,
  and `EntityIdStore`, src/Economicon.Sim/EntityIdStore.cs:53).
- **Way 2, one arena for the whole world's bytes, with a table store's columns block-copied straight out of its
  arrays** (`MemoryMarshal.AsBytes(table.Read<T>(column))` into the slice, the immutable header taken once at
  setup). Measured 1.479 to 1.587 ms median, at most 2.49 ms: **no faster than way 1**, inside run-to-run
  noise. It allocated 200 B a copy as written, and it needs a store to publish its column count and column
  types, which `TableStore` does not (src/Economicon.Sim/PublicAPI.Unshipped.txt:9-16): the spike had to name
  the three tables it knew by ID, which is not a thing the engine could do for a mod's store.
**Sources:** the experiment above (`tmp/boundary-copy`, 600 measured copies a way, three runs, Release, the
owner's PC) and, read in this session, the store byte forms it rests on: src/Economicon.Sim/TableStore.cs:11-30
(the form: version, column count, row count, type codes, zero padding to 8, then each column as it is in
memory), src/Economicon.Sim/Component.cs:69-85, src/Economicon.Sim/EntityIdStore.cs:53-66,
src/Economicon.Sim/WorldTunables.cs:135-183, src/Economicon.Testing/Allocation.cs:39-90. For the
contract way 1's pooled writer has to honour, "System.Buffers - .NET"
(https://learn.microsoft.com/en-us/dotnet/standard/io/buffers), read in this session: "GetSpan and
GetMemory return a buffer with at least the requested amount of memory. Don't assume exact buffer sizes",
"A new buffer must be requested after calling Advance to continue writing more data", and "There's no
guarantee that successive calls will return the same buffer or the same-sized buffer" - so a pooled writer
may hand out its whole remaining buffer and the stores' `writer.Write(block)` calls stay correct whatever
it returns. The page says nothing about pooling a writer's own buffer; the 0-byte measurement above is the
evidence for that.
**Chosen:** way 1. It is as fast as the block copy, allocates nothing, and is the only one of the two that
works for a store the engine does not know the layout of, which the moddability rule requires. T4 takes the
snapshot through `IStateStore.WriteBytes` into one pooled writer per store.

**What the later tasks are sized against.** From the bytes above:
- **Chunk size** (T6): the largest single store's byte form is 32,000,024 B, so a chunk must be far smaller than
  a store for "no single buffer holds a whole large store compressed" to mean anything. The size is passed in,
  with 1 MiB (1,048,576 B) as the number T6 benchmarks first: 31 chunks of the grid store, and a compressed
  scratch buffer of about a chunk. Every store's byte form is a multiple of 8 B, so a chunk boundary never
  splits a value when the chunk size is too.
- **Buffer pool size** (T7): one buffer per store at that store's byte size, 36,524,528 B for a snapshot of this
  world; with the rule that a snapshot may be taken while the previous one is still being written, two sets,
  about 73 MB. The pool holds whole-store buffers, so each is in the large-object heap and none is copied
  again; that is what T7's "0 bytes on the sim thread" rests on.
- **Read limits** (T6): the limits are passed in, sized from this snapshot: a per-chunk decompressed limit of
  the chunk size the snapshot states, and a whole-snapshot limit a host sets (the default T6 tests against is
  four times this world's 36.6 MB, 150,000,000 B), so a corrupt chunk length cannot make the reader take the
  memory before it refuses.

**Follow-ups noticed** (not tasks: T3 and T4 reach them as part of what they already do):
- There is no public way to list every store of a world; the spike went through `World.HashTrail`, which needs a
  closed hash tick. T4 needs one that does not.
- `TableStore` does not publish its column count or column types, so nothing outside it can read its bytes back
  into the right columns. T3 has to add that (it is the read-back task).
- A world whose modules register no tunable has no tunables store, so T5's "a store the snapshot has and the
  world does not" refusal must not assume the tunables store is always there.
