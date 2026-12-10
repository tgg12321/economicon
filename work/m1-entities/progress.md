# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the ten *Done when* items of goal.md as outcomes, and 10 tasks whose acceptance
criteria trace back to them. The branch starts from `main` at `f706ea8`, which has both lanes this goal waits
on (`m1-world-schedule`, `m1-table-stores-hashing`) and the six determinism analyzers with the typed log
generator, so no task starts out blocked.

**Why 10 and not 6 to 8.** goal.md has ten *Done when* items, asks for the spike first (*Approach*, step 1)
and asks that the spike and each mechanism's research and implementation be separate tasks (*Risks*, "Context
size"). Folding further would put two mechanisms with a decision record each into one session: the two
candidates were the command buffer (T4 and T5) and the hash trail with declared access (T6 and T7), and each
pair already carries nine or ten acceptance criteria.

Order and why:

1. **T1** is the spike, a task of its own because its risk can stop the goal: keeping 100,000 rows in entity
   ID order under 1,000 spawns and 1,000 removals a tick, with every store hashed, inside 1 ms. It fixes the
   layout, the lookup, the table order and the chunking `m1-jobs` needs before any public surface exists.
   Prototypes are throwaway (questions.md, A4).
2. **T2, T3** build the storage: registration with the duplicate-ID check across every store, archetype
   tables, then the query in ID order and the lookup (items 1 and 2).
3. **T4, T5** build command buffers (item 3): recording and applying first, then each ordering rule test
   first, as *Approach* step 3 asks.
4. **T6, T7** put components and the allocator in the hash trail, then the access check and the value pinned
   on the three CI machines (items 4 and 5, and item 10's three OS jobs).
5. **T8** is the `entity` log field (item 6). It depends on nothing, so it is the task to work if a question
   parks the storage chain.
6. **T9** is `engine:entity-load` with its baseline, allocation test and JSON report (items 7 and 8, and item
   10's NativeAOT job, which reaches the entity code through the scenario). It comes after T8 so the baseline
   is recorded on the tick the goal ends with.
7. **T10** is TestMod and the gates that need the whole goal (items 9 and 10).

What the code already has, found while planning (so no task rebuilds it):

- `World` owns one `EntityIdAllocator` (`World.Entities`, built from `WorldBuilder.MaximumLiveEntityIds`).
- A module's system in `ApplyStructuralChanges` already fails the world build
  (`Schedule.cs`, tested by `WorldBuilderSystemErrorTests`); a part's engine step may take that phase
  (`WorldPartBuilder.AddStep`). See questions.md, A5.
- `WorldStores`, `SystemStoreAccess` and `HashTrail` are typed to `TableStore`, not `IStateStore`: T6 widens
  them, T2 only needs the one ID space for its duplicate check.
- `SystemContext` carries `Tick`, `Seed` and `System` only; T4 adds the command buffer and T8 the log scope.
- `EngineSourcesNameNoModTests` already fails if a file under `src/` names the mod.
- `quality/Economicon.props` sets `IsAotCompatible`, so a generic type made at run time is a build error in
  `Economicon.Sim`: the component API must not need one (T2).
- Baselines live in `benchmarks/baselines.jsonl`; world scenarios report through `Systems` and `StateHashes`
  on `BenchmarkScenario`, and a count through `Counts` (as `hash-load` does).

Nothing is parked for the owner. Five assumptions are in questions.md (A1 to A5).

**Follow-up (plan, 2026-12-09): the fast check's 1 s per-test limit trips under load.** Four runs of
`scripts/check.ps1` on this docs-only change, with other lanes running: red (9 tests over 1 s), green, red
(2 tests over 1 s), green. Every test named was one this goal does not touch (the analyzer tests,
`EngineSources_NameTheStandInModNowhere`, `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`,
`Measure_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing`), and none failed an
assertion. Nothing was changed for it: marking a test slow or raising the limit is the owner's.

## T1 (2026-12-09): the spike that chose the table layout

No engine code changed. The prototypes are throwaway under git-ignored `tmp/t1/` (questions.md, A4):
`tmp/t1/spike/Program.cs` (the layouts, the driver and the timing), `tmp/t1/Directory.Build.props` (keeps the
repo's analyzers off scratch code and sets what `econ` runs with: Release, `TieredCompilation` off, server GC,
concurrent GC, `TieredPGO`). It references `Economicon.Core` for the real `EntityIdAllocator` and
`System.IO.Hashing` for xxHash3 (the version `quality/Packages.props` pins).

### Decision: the archetype table layout, and how it keeps ascending entity ID order under slot reuse (T1, 2026-12-09)

**The question.** The allocator hands out the most recently freed slot first, so a new entity usually belongs
in the middle of a table, not at its end. Which layout keeps every table in ascending `EntityId` order with
100,000 entities, 1,000 spawns and 1,000 removals a tick and everything hashed every tick, inside a 1 ms median
and a 6.9 ms maximum at 0 bytes a tick?

**Options, each prototyped and measured.**

- **A. Sorted rows, batched merge.** Every column of a table (the IDs and one per component) is dense and in
  ascending ID order at all times. At apply, each table gets its removals and its spawns sorted by ID, builds
  one plan (the runs of surviving rows and how far each run shifts: minus one per removal before it, plus one
  per spawn before it) and moves every column by that plan, one `memmove` per run, in place; then the new rows
  are written into the gaps. A run whose shift is zero is not touched. Iteration is a straight loop over a
  span; hashing appends the columns where they are.
  - **A1:** a world-wide `slot -> row` array, rewritten for every row that moved.
  - **A2:** no such array; a row is found by binary search of its table's ID column.
- **B. Dense rows that never move, with a separate sorted index.** A removed row is a hole the next spawn of
  that table fills; a per-table index (the IDs in ascending order and each one's row) is what iteration and
  hashing go through, kept sorted by the same batched merge over 12 bytes a row instead of the whole row.
  - **B1:** hashed in ID order, each column gathered through the index into a scratch buffer first, so the
    bytes are the same as A's (the prototypes' final hashes are compared and agree).
  - **B2:** hashed in row order as the columns lie. Measured only to show where B1's time goes: the bytes
    then depend on which holes were filled in which order, which `IStateStore.WriteBytes` forbids ("the same
    bytes ... whatever the writes that led to them").
- **C. Sorted rows in small fixed-capacity blocks with slack** (an insert shifts only its block). Considered,
  not prototyped: at this churn every block is touched every tick, the hash would have to be fed block by
  block around the slack, and the 1,000,000-entity numbers below show A's cost is of the same order as the
  hash any changed table already pays. Left as the follow-up to reach for if a game has tables far larger
  than its churn (see *What A costs as tables grow*).

**How it was measured.** `tmp/t1/spike`, the owner's PC (Ryzen 9 9950X3D, Windows 11, .NET 10.0.15, x64), in
the agent job: 16 logical processors, below normal priority, other lanes and the owner's programs running.
One tick is: one system adds to one 8-byte component of every entity in iteration order; 1,000 entities are
picked for removal (half of them from the lowest tenth of a table, so many freed slots are low); the removals
are sorted by ID; the real `EntityIdAllocator` takes the 1,000 IDs back and hands out 1,000 (each landing on a
freed slot); the spawns are sorted by table and slot; every table applies its removals and spawns; every
component is hashed with xxHash3 (per table that has it: the row count, the ID column, the value column);
the allocator's state is hashed. 300 warm-up ticks (three turnovers of 1,000, so B's rows are scattered as
they would be in a long run), then 1,000 measured ticks, three passes. Components: `A` 8 bytes (updated), `B`
16 bytes, `C` 8 bytes. Shapes: **4 tables** `{A}`, `{A,B}`, `{A,C}`, `{A,B,C}` of 25,000 each, spawns going
to the tables in turn (so three in four land in a table other than the one whose slot they reuse); **1
table** `{A,B}` of 100,000, the worst case for a merge. Two orders at apply: **spawns first** (a spawn takes a
slot freed the tick before, so inserts and removals are at unrelated rows) and **removals first** (a spawn
takes a slot a removal of the same tick freed). After each pass the program checks every table is in
ascending ID order, every row is alive, the rows equal the allocator's `LiveCount` (100,000), and a lookup of
every ID gives its own row.

Commands (from the repo root):

```
dotnet build -c Release tmp/t1/spike
dotnet tmp/t1/spike/bin/Release/net10.0/Spike.dll 300 1000 3                          # the tables below
dotnet tmp/t1/spike/bin/Release/net10.0/Spike.dll 200 300 1 gallop 1000000 1000 A1    # 1,000,000 entities
dotnet tmp/t1/spike/bin/Release/net10.0/Spike.dll 200 300 1 gallop 1000000 10 A1      # ... with 10 + 10 a tick
```

**One tick, microseconds: median / 99th percentile / maximum of each of the three passes.** Budget: median
1,000, maximum 6,900. Every pass of every layout allocated **0.0 bytes per tick**
(`GC.GetAllocatedBytesForCurrentThread` over the 1,000 measured ticks).

| Shape, order | A1 sorted rows + map | A2 sorted rows, search | B1 index, hashed in ID order | B2 index, row-order hash |
|---|---|---|---|---|
| 4 tables, spawns first | 416 / 569 / 846 · 426 / 618 / 1,637 · 515 / 2,129 / 31,217 | 421 / 690 / 2,323 · 385 / 484 / 516 · 386 / 515 / 589 | 631 / 755 / 833 · 600 / 733 / 988 · 563 / 688 / 939 | 393 / 506 / 655 · 372 / 502 / 605 · 391 / 508 / 680 |
| 4 tables, removals first | 437 / 522 / 578 · 396 / 520 / 585 · 364 / 503 / 776 | 364 / 476 / 596 · 400 / 535 / 572 · 388 / 520 / 586 | 559 / 724 / 869 · 555 / 759 / 1,664 · 497 / 700 / 989 | 441 / 987 / 4,661 · 379 / 499 / 771 · 360 / 476 / 624 |
| 1 table, spawns first | 576 / 703 / 15,569 · 579 / 1,188 / 2,615 · 612 / 4,803 / 30,204 | 596 / 1,959 / 2,803 · 532 / 5,392 / 17,388 · 561 / 820 / 2,394 | 1,510 / 7,243 / 28,518 · 585 / 800 / 830 · 725 / 1,043 / 1,638 | 431 / 558 / 635 · 437 / 944 / 3,951 · 418 / 531 / 561 |
| 1 table, removals first | 279 / 330 / 442 · 249 / 302 / 392 · 274 / 328 / 544 | 279 / 376 / 507 · 275 / 462 / 1,823 · 281 / 344 / 491 | 448 / 860 / 2,618 · 492 / 793 / 1,597 · 504 / 590 / 800 | 295 / 375 / 445 · 306 / 405 / 709 · 317 / 686 / 1,616 |

Where the time goes (median of each part, microseconds, ranges over the three passes; 4 tables, spawns first):

| Part | A1 | A2 | B1 | B2 |
|---|---|---|---|---|
| The system's update of 100,000 values | 22 to 29 | 21 to 22 | 55 to 61 | 44 to 46 |
| Picking the 1,000 to remove | 33 to 46 | 29 to 34 | 43 to 48 | 32 to 33 |
| Apply, all of it | 272 to 342 | 249 to 265 | 250 to 270 | 209 to 221 |
| of which sorting the commands and the 2,000 allocator calls | 59 to 76 | 52 to 53 | 67 to 74 | 52 to 55 |
| of which finding rows and building the plan | 44 to 51 | 41 to 43 | (not split) | (not split) |
| of which moving the columns | 125 to 154 | 120 to 129 | | |
| of which rewriting `slot -> row` | 41 to 54 | 0 | | |
| Hashing every component | 71 to 81 | 69 to 85 | 203 to 229 | 71 to 83 |
| Hashing the allocator's state | 14 to 15 | 13 to 14 | 14 to 15 | 13 to 14 |

Lookup of a live entity's row by ID (1,000,000 lookups of IDs drawn at random, best of 5 rounds, including
the allocator's `IsAlive` and the read of one value): **A1 5.5 to 9.1 ns, A2 78 to 105 ns, B 5.1 to 8.4 ns.**

What the numbers say:

- **Every layout that keeps ID order meets the median, with room.** A1 is 249 to 612 µs across all 12
  passes, 39% under budget at its worst (1 table, spawns first), 364 to 515 µs on the 4-table shape.
- **The maximum is the machine, not the layout.** Passes of the same code range from a maximum of 392 µs
  to 31 ms; maxima of 15 to 31 ms appear in the other layouts' passes too (A2 17.4 ms, B1 28.5 ms), in a
  process that allocates nothing, on a PC running other lanes at below normal priority. In 7 of A1's 12
  passes the maximum is 392 to 846 µs, about 1.5 to 2 times the median and far inside 6.9 ms; in two it is
  1.6 and 2.6 ms; in three it is over the budget (15.6, 30.2 and 31.2 ms). An earlier run of the A code
  (before the doubling-step search below) during a quieter minute had every one of its 8 passes between
  393 and 868 µs maximum (medians 237 to 424 µs). By the epic's rule a pass stands and a miss measured
  under load is re-measured before it counts; T9 measures the real scenario.
- **B loses where it was expected to win.** Its merge moves 12 bytes a row instead of 16 to 40, yet its
  apply is only about 10 to 40% cheaper than A1's (250 to 270 µs against 272 to 342 on 4 tables, 237 to
  316 against 383 to 408 on 1 table), because the fixed work (sorting, the allocator, finding positions,
  100 to 130 µs) is paid either way. It then pays twice more every tick: iteration through the
  index is 2 to 2.5 times slower (55 to 61 µs against 22 to 29), and a fixed byte form costs a gather per
  column (203 to 229 µs against 71 to 81). B2 shows B is only competitive with a hash that depends on
  history, which the store interface rules out.
- **The `slot -> row` array is worth its 35 to 63 µs a tick.** Without it a lookup is a binary search at 78
  to 105 ns; with it 5.5 to 9.1 ns. State holds IDs, never references (design section 4.3), so game systems
  will look entities up far more often than the world spawns them: 100,000 lookups a tick is 0.6 to 0.9 ms
  with the array and 8 to 10 ms without.
- Searching for each insert position by doubling steps from the last one instead of a fresh binary search
  (the positions come in ascending order) took finding-and-planning from 58 to 66 µs to 47 to 58 µs on the
  1-table shape (one pass each way); kept, a small gain.

**What A costs as tables grow** (1,000,000 entities, one pass of 300 ticks, A1; B1 beside it):

| Shape, order, churn | A1 median | of which apply | of which hashing components | B1 median |
|---|---|---|---|---|
| 1 table, spawns first, 1,000 + 1,000 | 3.60 ms | 1.86 ms | 0.97 ms | 14.3 ms |
| 4 tables, spawns first, 1,000 + 1,000 | 3.99 ms | 2.24 ms | 0.93 ms | 15.0 ms |
| 1 table, spawns first, 10 + 10 | 3.10 ms | 1.36 ms | 1.16 ms | 5.5 ms |
| 1 table, removals first, 10 + 10 | 1.38 ms | 0.005 ms | 1.02 ms | 5.0 ms |

A's apply grows with the rows after the first change in a table, not with the number of changes: ten spawns
into a 1,000,000-row table still move most of it (1.36 ms). That is the same order as the hash a changed
table pays anyway (about 1 ms here), and a spawn that lands on the slot a removal of the same tick freed in
its own table moves nothing. It is the known price of this layout; layout C is the answer if a game ever has
million-row tables with a trickle of churn. Follow-up, not a task: nothing in this goal reaches that size.

**Sources** (fetched in this session through the fetch agent; quoted lines are the ones it gave as verbatim):

- Bevy, `crates/bevy_ecs/src/storage/table/mod.rs`,
  https://raw.githubusercontent.com/bevyengine/bevy/main/crates/bevy_ecs/src/storage/table/mod.rs: a table is
  "A column-oriented [structure-of-arrays] based storage for [`Component`]s of entities in a [`World`]" with
  an `entities: Vec<Entity>` beside the columns, and `swap_remove_unchecked` "Removes the entity at the given
  row and returns the entity swapped in to replace it". Rows are dense, in no ID order, and the order
  depends on history.
- Bevy `EntityLocation`, https://docs.rs/bevy_ecs/latest/bevy_ecs/entity/struct.EntityLocation.html: an ID
  maps to `table_id` and `table_row` ("The index of the [`Entity`] within its [`Table`]"), a per-entity
  record, which is what A1's `slot -> (table, row)` is.
- Unity Entities, https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/concepts-archetypes.html:
  "A chunk contains an array for each component type, plus an additional array to store the entity IDs",
  "Each chunk consists of 16 KiB", and "When an entity is removed from the chunk ... the last entity of the
  chunk is moved to fill the gap." Dense, again in no ID order.
- Unity Entities, command buffer playback,
  https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffer-playback.html:
  "Use the sort keys to sort the commands on playback, before Unity performs the commands"; and
  https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffers.html:
  entities a buffer creates "don't fully exist until the command buffer is played back". Evidence for T4:
  sorted playback and IDs handed out at apply are established practice.
- EnTT, https://raw.githubusercontent.com/skypjack/entt/master/docs/md/entity.md: "All pools rearranges
  their items in order to keep the internal arrays tightly packed"; pointer stability is "enabled on
  request" by "creating tombstones upon deletion"; sorting is offered as a separate in-place step. B's holes
  are EnTT's stable storage; none of the libraries keeps ID order for free.
- The ECS FAQ, https://raw.githubusercontent.com/SanderMertens/ecs-faq/master/README.md: "An archetype ECS
  stores entities in tables, where components are columns and entities are rows."
- The measurements above, where no source exists: no library read here keeps rows in entity ID order, so
  the cost of doing so is this spike's numbers.

**Chosen: A1, sorted rows with a batched in-place merge and a `slot -> (table, row)` array.** It is the
fastest layout whose bytes are a fixed form, its iteration is a straight loop over a span (no index, no
delegate, no gather), its hash is taken where the columns lie, and it is the simplest of the three to get
right: the order is a property of the memory, not of a second structure that has to agree with it.

What T2 to T6 take from it:

- **Apply, per table:** removals and spawns each sorted by ID; one plan; every column moved by it; new rows
  written. Every removed row is located in every table **before** any table writes a spawn: a spawn may take
  the slot of an entity another table has not removed yet, and writing its row into the map first sent the
  removal to the wrong row (found in the prototype, by the post-pass check).
- **Capacity:** columns grow by doubling up to what the world was built with; the plan and its scratch
  arrays are sized by the command buffers' capacity, so a steady tick allocates nothing.

### Decision: the lookup from `EntityId` to table and row (T1, 2026-12-09)
**Options:** (a) a world-wide array indexed by slot holding the table and the row, rewritten at apply for
every row that moved: 5.5 to 9.1 ns a lookup, 35 to 63 µs a tick at this churn. (b) a table number per slot
and a binary search of that table's ID column: nothing to maintain, 78 to 105 ns a lookup. (c) B's stable
rows: the same lookup as (a) with nothing rewritten, but B lost above.
**Sources:** the measurements above; Bevy's `EntityLocation` (a per-entity record of table and row).
**Chosen:** (a). A lookup is: the allocator's `IsAlive(id)` (one read of the slot's reuse counter, which
also rejects a removed ID, an ID whose slot was reused, and the default ID), then the slot's table and row.
T3's record says whether "not alive" throws or reports, and whether table and row share one array entry.

### Decision: the order tables are visited in (T1, 2026-12-09)
**Options:** (a) by the tables' component IDs alone: sort each table's component IDs ascending
(`NamespacedId.CompareTo`, ordinal), then compare two tables' lists element by element, a list that is the
start of another coming first. For components `a`, `b`, `c`: `{a}`, `{a,b}`, `{a,b,c}`, `{a,c}`, `{b}`.
(b) fewest components first, then (a): also from IDs alone, but adding a component to the game moves tables
for no reason a reader could guess. (c) by the dense numbers components get at registration, or the order
tables were first needed: both change with module order or with which entity spawned first, which the goal
rules out.
**Sources:** goal.md, *Done when* (from component IDs alone); `NamespacedId.CompareTo` is ordinal
(`src/Economicon.Core/NamespacedId.cs`), the order `HashTrail` already lists stores in.
**Chosen:** (a). The order is fixed when the world is built if every table is made then, or kept as a sorted
list when a table is first needed; T2 chooses which. Nothing to measure: it is a sort of a handful of lists.

### Decision: fixed-size chunks over the rows, for `m1-jobs` (T1, 2026-12-09)
**Options:** (a) chunk `k` of a table is rows `[k * S, (k + 1) * S)` of its columns for one constant `S`
(a number of rows, never derived from the core count), the last chunk short; (b) chunks as storage blocks
(layout C or Unity's 16 KiB chunks), where a chunk is its own memory.
**Chosen:** (a), which layout A gives for free: the columns are dense and in ID order, so chunk order is
row order is ID order, partial results combine in chunk order, and two chunks never share a cache line
except at their one boundary. (In B a chunk of the index writes rows scattered over the whole column.)
- **What a spawn or removal does to chunks:** rows after it shift, so an entity can move to the next or the
  previous chunk. That happens only in `ApplyStructuralChanges`; between two applies the tables do not
  change, so every phase's jobs see the same chunks, and the boundaries are a function of the table's rows
  alone, the same on every machine and at every thread count.
- **Random streams:** keyed by entity, `(world seed, system, EntityId, tick)`, as `m1-rng-ids` built them,
  so a draw does not depend on which chunk the entity is in. A stream per chunk, if a system wants one, is
  keyed by the `EntityId` of the chunk's first row, not by the chunk's number.

### Decision: what the allocator must expose (T1, 2026-12-09)
**Its state** is: how many slots were ever handed out, each slot's reuse counter (odd is alive), and the
free slots in the order the next allocations take them. `_nextFreeSlot` entries of live slots are leftovers
and are not state.
**Options for hashing it:** (a) that form: the slot count and free count, the reuse counters where they lie,
then the free chain walked into a scratch buffer. **8 µs** a tick with no slot free (100,000 slots, 400 KB),
**13 to 21 µs** with 1,000 free (the walk). The same bytes for the same state whatever was freed and reused
on the way. (b) both arrays as they lie in memory plus the head: **15 to 20 µs**, and the bytes carry the
leftovers. Both measured every tick of every pass above (the "hash alloc" and "alloc raw" columns of the
program's output).
**Chosen:** (a); T6 fixes the byte form. **The smallest addition to `EntityIdAllocator`** is two read-only
members: the reuse counters of the slots handed out so far as a `ReadOnlySpan<uint>` (its length is the slot
count), and a call that copies the free slots, next-to-be-handed-out first, into a caller's span (their
number is the slot count less `LiveCount`). The prototype reached the private fields with `UnsafeAccessor`.
**For the tables to stay in step** nothing more is needed: `Allocate`, `Remove`, `IsAlive` and `LiveCount`
are there, and the `slot -> (table, row)` array is sized by the world's maximum live entities and indexed
by `EntityId.Slot`. A world that spawns or removes nothing in a tick has not written the allocator, so its
store gives the hash it has.

### T1 evidence and close-out

- Acceptance 1 (layout record, two layouts measured on the shape, numbers against the budget, bytes,
  commands, sources): the first decision above.
- Acceptance 2 (lookup and its cost, table order from component IDs, chunks for `m1-jobs`): the three
  decisions after it.
- Acceptance 3 (what the allocator exposes, what hashing it cost): the last decision.
- Acceptance 4: nothing under `tmp/` is committed (`git status` shows only this goal's four files);
  `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 33.3s` (build, fast tests, guard scan). A layout that keeps entity ID
  order meets the budget, so nothing is parked and T9 is not blocked.
- Looked at, not only measured: the program's own output per pass (live count 100,000, slots and free
  slots, the final component hash equal across A1, A2 and B1 in each of the four shapes, the allocator hash
  equal across all four layouts).
- questions.md: A6 (the layout, in plain words, with what it costs as tables grow).

Follow-ups noticed (not tasks):
- Sorting the commands and the 2,000 allocator calls is 52 to 76 µs of the tick, a fifth of apply. T4 and
  T5 choose the sort; a sort on one packed integer key instead of `IComparable` calls is the first thing to
  try there.
- Layout C (blocks with slack) for tables far larger than their churn; see *What A costs as tables grow*.
- A lookup at 1,000,000 entities is 14 to 37 ns, cache misses on three arrays; T3 may pack table and row
  into one entry.

## T2 (2026-12-09): entity components and archetype tables

A module registers an entity component (`ModuleBuilder.AddComponent<T>`) and an archetype
(`ModuleBuilder.AddArchetype`); the built world owns one table per archetype in T1's layout, and a value is
read and written by `EntityId` (`Component<T>.Read`, `Component<T>.Write`). New in `src/Economicon.Sim`:
`Component`, `Component<T>`, `Archetype` (public), and `ComponentLayout`, `EntityTables`, `ArchetypeTable`,
`RowMerge` and four small row structs (internal).

### Decision: which types a component holds, and how a type outside that is refused (T2, 2026-12-09)
**The question.** A component column is hashed and saved as it lies in memory (T1), so every byte of every
value has to be set by the value and be the same on every machine. `where T : unmanaged` alone does not give
that: the C# reference lists `nint`, `nuint`, `char`, `float`, `double`, `decimal`, `bool`, "any enum type",
"any pointer type" and "any user-defined struct type that contains fields of unmanaged types only" as
unmanaged, which lets in fractions in binary floating point (ruled out for tier L state), addresses, and
structs with padding.
**Options:**
- (a) Any unmanaged struct, checked by the compiler only. No code, and no protection: a padded struct or a
  `double` field would give two machines different hashes for equal worlds, found only by a desync.
- (b) A fixed list, checked when the component is registered, by reading the fields of the registered type:
  the type is a whole number (`sbyte` to `ulong`), a `Fixed64` or an `EntityId`, or a struct whose fields are
  those, laid out in declared order (`LayoutKind.Sequential`) with field sizes adding up to the struct's
  size, which is exactly "no padding". Anything else is refused. The type parameter carries
  `[DynamicallyAccessedMembers(PublicFields | NonPublicFields)]`, which the trimming docs give as what
  `GetFields()` needs ("Annotate each parameter, field, or generic type parameter in the chain"; "When
  requirements are satisfied, the code becomes fully trim-compatible").
- (c) The same, also looking into the fields of a field's own struct type, so a component may nest structs.
  The annotation does not reach that far: even `All` "preserves all members on the target type and all
  members on its nested types (but not transitive dependencies like members on a property's return type)",
  so in the build games ship as the inner fields may not be there to read, and the analyzer makes the call a
  build error here.
- (d) The module describes the layout itself, or a source generator does: no reflection at all, but a second
  description that can disagree with the struct, or a generator, which is far more than this goal needs.
**Sources** (fetched in this session through the fetch agent):
- https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/fixing-warnings (the three quotes above;
  its table maps `GetField()`/`GetFields()` to `PublicFields`).
- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/unmanaged-types (the
  list of unmanaged types quoted in the question).
- https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.layoutkind: `Auto`, "The
  runtime automatically chooses an appropriate layout for the members of an object in unmanaged memory";
  "C#, Visual Basic, and C++ compilers specify `Sequential` layout for value types." So a struct that asks
  for `Auto` (as `SystemContext` does) may have its fields in another order on another runtime.
- https://learn.microsoft.com/en-us/dotnet/api/system.boolean: "A Boolean value occupies one byte of
  memory"; the page does not promise that byte is 0 or 1 for a value made by unsafe code, so `bool` is not
  on the list (a `byte` does the job).
- Experiments in this session: (1) the build refused the first version of the generic tests with `IL2091`
  ("'T' generic argument does not satisfy 'DynamicallyAccessedMemberTypes.PublicFields',
  'DynamicallyAccessedMemberTypes.NonPublicFields' in 'ModuleBuilder.AddComponent<T>'") until their own type
  parameter carried the annotation, so the build does hold every caller to it; (2)
  `Build_WithAComponentTypeStorageCannotHold_...` shows a `double` field, a padded struct (`int` then
  `long`: 16 bytes for 12 bytes of fields), an `Auto` struct, a `bool` field, a nested struct and an enum each
  refused; `Build_WithAComponentOfWholeNumbersAndIds_Loads` shows the held ones, among them a 48-byte struct
  with a field of every width.
**Chosen:** (b). It is a small closed check (about 60 lines, every input listable), it keeps padding out by
refusing it, which is what lets T6 hash a column where it lies (T6's record still has to choose the byte
form), and widening the list later breaks nobody, while narrowing it would. **How it is refused:**
`AddComponent<T>` throws an `ArgumentException` naming the component's ID, the type and what to change, out
of the module's `Register`, which `WorldBuilder.Build` turns into the `WorldLoadException` that names the
module, exactly as a table store with a column type off its list is refused. **No generic type is made at
run time:** `Component<T>` is made by `new` inside the generic `AddComponent<T>`, so the compiler sees every
instantiation; the tables move, grow and fill a column through six non-generic calls on `Component` (one per
column per batch, never one per entity). CI's NativeAOT job built the commit green (run 48388909913); it
first *runs* entity code in T9.
A consequence for game and mod code: this repo's analyzers (`MA0008`) ask every struct of two or more fields
to state its layout, and a component must say `LayoutKind.Sequential`; a generic helper that passes its own
`T` on to `AddComponent<T>` must carry the same annotation, or it does not build.

### Decision: how a spawn says which components it has and passes their values (T2, 2026-12-09)
**Options:**
- (a) **Archetypes registered while the world is built, and a staged row per spawn.** A module registers the
  set of components (`AddArchetype`) and gets an `Archetype` back. A spawn names the archetype and gets a
  row of zeros in that table's staging columns; a typed call per component writes a value into it; at
  `ApplyStructuralChanges` the staged values are copied to the rows the new IDs sort to. Any number of
  components, values never leave typed arrays (no boxing, no bytes reinterpreted), and every table exists
  before the first tick: the table order is fixed at load, a tick never makes a table, and a bad set is a
  load error.
- (b) **The spawn call takes the components and values itself** (`Spawn(a, valueA, b, valueB)`), the
  archetype being whatever set was passed, made on first use. One call, but it needs one generic overload
  per number of components (a cap in the API), a search for the table from the set on every spawn, and
  tables that appear mid-run, so the visit order of tables would have to be kept sorted as they appear and a
  tick could allocate.
- (c) **Values as bytes in the command buffer**, copied into columns at apply: one staging area, but it
  reinterprets memory by offset and loses the types.
**Sources** (fetched in this session):
- Unity Entities 1.3, https://docs.unity3d.com/Packages/com.unity.entities@1.3/api/Unity.Entities.EntityManager.CreateArchetype.html:
  "public EntityArchetype CreateArchetype(params ComponentType[] types)", "Creates a new archetype in the ECS
  framework's internal type registry, unless the archetype already exists."; and
  https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/concepts-archetypes.html: "The set of
  existing archetypes in a world tends to stabilize early in the lifetime of a program".
- Unity `EntityCommandBuffer`, https://docs.unity3d.com/Packages/com.unity.entities@1.3/api/Unity.Entities.EntityCommandBuffer.html:
  `CreateEntity(EntityArchetype)` "Records a command to create an entity with specified archetype.";
  `SetComponent<T>(Entity, T)` "Records a command to set a component value on an entity." This is shape (a).
- Bevy, https://docs.rs/bevy_ecs/latest/bevy_ecs/system/struct.Commands.html: "pub fn spawn<T: Bundle>(&mut
  self, bundle: T) -> EntityCommands<'_>", "Spawns a new Entity with the given components"; shape (b), which
  Rust's tuples-as-bundles make cheap and C# does not have.
- Flecs, https://www.flecs.dev/flecs/Quickstart.html: `e.set<Position>({10, 20})`, "A component will be
  added if the entity doesn't have it yet." (components added one at a time to a living entity, which this
  goal leaves out).
- The ECS FAQ, https://raw.githubusercontent.com/SanderMertens/ecs-faq/master/README.md: many archetypes
  "can create a lot of small tables, which can degrade performance", which registering them makes visible
  at load.
**Chosen:** (a). Two modules that register the same set, in any order, get the same table
(`AddArchetype_OfAComponentSetAlreadyRegisteredInAnotherOrder_IsTheSameTable`). A component a spawn gives no
value for is zero (`Apply_OfASpawnGivenNoValueForAComponent_StartsItAtZeroWhateverWasStagedBefore`). In this
task the staging calls are internal (`EntityTables.Stage`, `Component<T>.Stage`); T4 chooses the public
names and what a system gets back for a new entity. Tables are numbered in T1's recorded order when the
world is built (`EntityTables.Build`); T3 proves the order through the query.

### Decision: limits (T2, 2026-12-09)
**Options:** (a) fixed caps (for example 32 components in an archetype, so a set fits a bit mask; 256 tables,
so a table number fits a byte beside the row): nothing built here uses a mask, and a cap is an error a mod
meets for no reason. (b) no cap beyond memory: an archetype's components are an array, a table number is an
`int`, and each component keeps one array entry per table (8 bytes times components times tables, taken once
at load).
**Chosen:** (b); T1's lookup measurement used an `int` table and row in one entry. What is refused, as a
load error naming the module and the component, each with a test: an archetype that names a component twice
(`Build_WithAnArchetypeThatNamesAComponentTwice_...`) and one that names a component registered for another
world (`Build_WithAnArchetypeOfAnotherWorldsComponent_...`: a module object registers once per world, and a
handle kept from an earlier world would write that world's memory). An archetype of no components is allowed
and is a table of IDs alone. A world holds at most `MaximumLiveEntityIds` entities, the allocator's own
bound; a table starts at `WorldBuilder.StartingEntityRows` (default 16; negative is a load error) and
doubles up to that bound.

### How things were done
- **The one ID space while `WorldStores` is typed to `TableStore`.** `WorldStores.Of` now takes the
  registered components beside the table stores and checks all their IDs together (sorted, neighbours
  compared) before it builds the table stores' array; the message and the modules named are the ones the
  table-store check already gave. The tables are built after it, because their order compares component IDs.
  T6 puts the components in `WorldStores` themselves and this check becomes the store check again.
- **How the tests reach the batch entry.** `EntityTables.Apply(removed, spawned, spawnedIds)` is what the
  world will call at `ApplyStructuralChanges`. It is internal, and nothing public spawns or removes outside
  a tick, so `Economicon.Sim.csproj` now names `Economicon.Sim.Tests` as a friend
  (`InternalsVisibleTo`), and the test helper `StructuralChanges.Apply` does by hand what T4's world will
  do: the allocator (`World.Entities`) takes the removed IDs back and hands out the new ones, then the
  tables take the batch. The entity IDs are the caller's to hand out and take back, in whatever order T4
  and T5 decide; the tables hold no allocator.
- **The lookup differs from T1's sketch in one step.** T1 wrote "the allocator's `IsAlive(id)`, then the
  slot's table and row". Built here: the slot's table and row, then a check that the row is inside the
  table and its ID column holds exactly that ID. It rejects the same IDs (removed, slot reused, default,
  never spawned), reads the same number of arrays, and stays right if some code hands out or takes back an ID
  without the tables being told (`World.Entities` is public). Measured below at the same cost. T3's record
  decides "throws or reports"; today a lookup of an entity with no row throws `ArgumentException` naming it
  (`Read_OfARemovedEntity_ThrowsNamingTheEntity`).
- **Not carried over from the spike:** the doubling-step search for a spawn's row. Each search is a plain
  binary search that starts where the last one ended. T9 measures the real scenario; the spike's gain was
  about 10 µs a tick.

### Measurements (T2, rough, to check the built code against the spike)
The owner's PC, Release, inside the test host (workstation GC, tiered compilation on, other lanes running),
by a throwaway test that was deleted afterwards: 100,000 entities in three tables, 1,000 removals (half from
the lowest tenth of slots) and 1,000 spawns a batch, 300 warm-up and 300 measured batches, three runs.
- Lookup and read of one value, 1,000,000 random IDs, best of 7 rounds: **7.1, 12.3 and 7.6 ns** (T1's
  layout A1: 5.5 to 9.1 ns).
- `EntityTables.Apply` alone (finding the removed rows, the per-table sorts, the plan, the moves, the map
  and the new rows; not the allocator calls): median **307, 402 and 315 µs**, 99th percentile 437, 3,463 and
  413 µs, maximum 491, 16,564 and 446 µs (the middle run had a stall, as T1's passes did). The spike's
  whole apply was 272 to 342 µs with the allocator and command sort in it, so the built tables are somewhat
  slower than the prototype in this host; the budget is T9's to prove on `econ bench`.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 25.0s` (build, fast tests, guard scan).
- Acceptance 1 (records, assumption, no run-time generic type): the three decisions above; questions.md A7.
- Acceptance 2 (registration through `ModuleBuilder`, the world owns the storage, capacities passed in):
  `AddComponent_UnderAnId_HandsTheModuleAComponentOfThatId`,
  `Write_ThroughOneWorldsComponent_LeavesTheSameEntityOfAnotherWorldItsValue`,
  `Apply_OfMoreSpawnsThanATableStartsWith_GrowsItAndKeepsEveryValue` (`StartingEntityRows` 2, up to
  `MaximumLiveEntityIds` 64), `Build_WithANegativeNumberOfStartingEntityRows_FailsNamingTheNumber`.
- Acceptance 3 (load errors): `Build_WithTwoComponentsOfTheSameId_...`,
  `Build_WithAComponentAndATableStoreOfTheSameId_...`,
  `Build_WithAComponentUnderTheIdOfAnotherModulesStore_...` (both registration orders),
  `Build_WithAComponentTypeStorageCannotHold_...` (six types).
- Acceptance 4 (three archetypes, read back by ID, T1's layout):
  `Apply_OfSpawnsIntoThreeArchetypes_GivesEveryComponentValueBackByEntityId`,
  `Apply_OfARemoval_...`, `Apply_OfASpawnOnALowReusedSlot_PutsItsRowBeforeTheOlderEntitiesOnHigherSlots`,
  `Apply_OfRemovalsAndSpawnsInOneBatch_...`, and
  `Apply_OverManyRandomBatches_KeepsEveryTableInIdOrderWithEveryValueOnItsEntity` (300 random batches, three
  seeds, checked against a plain list after every batch).
- Acceptance 5 (0 bytes): `ReadAndWrite_OfLiveEntitiesValuesAfterWarmUp_AllocateNothing`, and
  `Apply_OfABatchOfRemovalsAndSpawnsAfterWarmUp_AllocatesNothing`.
- Seen failing: the registration tests failed first on a registration that checked nothing ("Expected:
  <Economicon.Sim.WorldLoadException> But was: null", ten cases). The table tests passed on the first run of
  the storage, so each was then seen red by breaking the code it guards, nine breakages in turn: not zeroing
  the staging rows, not sorting the removed rows, not sorting the spawns, not rewriting the moved rows'
  locations, a lookup that does not check the row's ID, moving right-shifting runs first to last, not
  growing the component columns, taking a removal before a spawn on the same row ("Expected: 0#1 But was:
  1#3"), and copying the removed rows ("Expected: 0 But was: 160000" bytes). Each made the test named for
  it fail and nothing else unexpected.
- Looked at: nothing of this task reaches the `econ` CLI yet (the scenario and its report are T9), so what
  was looked at is the tables themselves through the test host: the ID column of each table after each
  batch (`EntityTables.Ids`), and the timing run's output above (live count 100,000 after 600 batches).
- CI: the first commit of this task (`00215bb`) is green on the three OS jobs, NativeAOT and compare-trails
  (run 48388909913). The earlier red run (48382083488, a docs-only commit) was the `compare-trails` job; two
  later runs are green, so nothing was done about it.

Notes for review, with reasons:
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the new public members of this task (`Component`,
  `Component<T>` with `Read` and `Write`, `Archetype`, `ModuleBuilder.AddComponent<T>` and `AddArchetype`,
  `WorldBuilder.StartingEntityRows`).
- Not a note, but a settings change: `Economicon.Sim.csproj` gained `InternalsVisibleTo` for
  `Economicon.Sim.Tests` (see *How the tests reach the batch entry*).

Follow-ups noticed (not tasks):
- A component cannot hold a nested struct, an enum, a `bool` or a `char` yet; each is refused with a
  message. Widen `ComponentLayout`'s list when a game needs one (a nested struct needs the annotation
  problem in option (c) solved, for example by registering the inner type too).
- A mod that wants an archetype with another module's component needs that module's `Component` object;
  nothing looks a component up by ID across modules yet.
- For T4: the public shape of a staged spawn; how large staging may grow (it doubles today) and what a full
  buffer does; refusing an `Archetype` of another world at the spawn call; `World.Entities` is public, so a
  host can hand out or take back an ID the tables never hear of.
- For T3: whether a lookup also has a form that reports "not alive" instead of throwing.
- Float components for tier A simulation are refused here like any other type off the list.

## T3 (2026-12-09): the query in entity ID order, and the lookup by ID

A module registers a query for a set of components (`ModuleBuilder.AddQuery`) and hands it to its systems. A
`foreach` over the query gives one `EntityRows` per archetype table that has those components and holds an
entity: the IDs in ascending order (`EntityRows.Ids`) and, through `Component<T>.Read(rows)` and
`Component<T>.Write(rows)`, each component's values as a span over the table's own column. New in
`src/Economicon.Sim`: `EntityQuery` (with its `Enumerator`) and `EntityRows`, both public.

### Decision: the shape of the query a system iterates with (T3, 2026-12-09)
**The question.** How does a system visit the entities that have a set of components, in ascending
`EntityId` order within each table, over the table's own memory, with no virtual call and no delegate per
entity, at 0 bytes?
**Options:**
- (a) **Table by table, spans per column.** The outer loop is over the matching tables, the inner loop is the
  system's own `for` over spans. What the libraries built on tables do: flecs ("Iteration is split up into
  two loops: the outer loop which iterates tables, and the inner loop which iterates the entities in that
  table."; "This approach provides direct access to component arrays") and Unity's chunk jobs ("The job
  invokes your `Execute` method once for each matching chunk"; "you can iterate over the data inside each
  chunk, entity by entity"). Measured: **20 µs** for 100,000 values.
- (b) **A callback per entity** (`query.ForEach((id, ref age) => ...)`): the least to write, and what flecs
  calls "the default and often fastest approach for iterating a query in C++", where the callback is a
  template the compiler inlines. In C# it is a delegate call per entity, which the acceptance rules out.
  Measured: **99 µs** for the same loop with a delegate per value, five times (a).
- (c) **One entity at a time by ID** (`component.Write(id)` for each ID of a table): no new type at all.
  Measured: **426 µs**, 21 times (a), because every value is found through the slot map again.
- (d) **A struct callback through a generic method** (`ForEach<TAction>(ref TAction)`), which the JIT can
  inline: as fast as (a) in principle, but an overload per number of components and a struct type per loop
  body, for the same machine code as a `for`.
**Sources** (fetched in this session through the fetch agent; quoted lines are the ones it gave as verbatim):
- flecs, https://www.flecs.dev/flecs/Queries.html: the quotes above, the C loop
  `while (ecs_query_next(&it)) {` / `Position *p = ecs_field(&it, Position, 0);` /
  `for (int i = 0; i < it.count; i ++) {`, and "a table is locked by the C++ each and run functions, meaning
  no entities can be moved from or to it."
- Unity Entities 1.3, https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/iterating-data-ijobchunk.html:
  the two quotes above.
- Bevy, https://docs.rs/bevy_ecs/latest/bevy_ecs/system/struct.Query.html: "`Table` offers fast iteration
  speeds, but slower insertion and removal speeds."
- C# reference, https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/iteration-statements:
  `foreach` works with "an instance of any type that satisfies the following conditions": "A type has the
  public parameterless `GetEnumerator` method." and "The return type of the `GetEnumerator` method has the
  public `Current` property and the public parameterless `MoveNext` method whose return type is `bool`." So
  the enumerator is a struct found by pattern: no interface, no boxing.
- The experiment (owner's PC, Release, inside the test host with other lanes running; a throwaway test,
  deleted): 100,000 entities with an age in two tables, each age incremented, median of 300 rounds, three
  passes: spans **20.1, 19.9, 20.0 µs**; a delegate per entity **99.1, 99.1, 99.0 µs**; a lookup by ID per
  entity **426.0, 426.2, 426.1 µs**; the query's own work (stepping the two tables and taking a column
  span of each) under 0.1 µs. T1's prototype loop over the same shape was 22 to 29 µs.
**Chosen:** (a).
- **Registered while the world is built** (`AddQuery`), like components and archetypes: every table exists
  by the end of the build (T2), so the tables a query matches are worked out once in `EntityTables.Build`,
  after every module has registered (a later module's archetype is matched too:
  `Query_OverSeveralArchetypes_...` registers its queries before any component or archetype). A tick never
  searches for tables and never allocates.
- **Which entities:** those whose archetype has every component named, whatever else it has. A query of no
  components visits every entity.
- **The order:** the matching tables in table-number order, which is T1's recorded order from component IDs
  alone; the rows of each as they lie, which is ascending `EntityId` (T2). A table with no entity is not
  visited, so `rows.Ids` is never empty.
- **`EntityRows` is a `ref struct`**, so a system cannot keep it in a field past its run; the rows do not
  move while a system runs (T4 applies spawns and removals between systems), which is the guarantee flecs
  gets by locking the table.
- **How the loop is shaped** (acceptance 5): `foreach (var rows in query)` calls the struct enumerator's
  `MoveNext` and `Current` (non-virtual, on a sealed class's array of matched tables); per table and
  column, one non-virtual `component.Read(rows)` or `Write(rows)` (a world check, an array entry, a span);
  per row, the system's own `for` over spans, with nothing of the engine in it: no call, no interface, no
  delegate.
- Not built, nothing here uses them: excluded or optional components, a merged global ID order (A2), a
  check that a query names a component once (twice is harmless).

### Decision: looking up an entity that is not alive (T3, 2026-12-09)
**Options:**
- (a) **It fails**: `Read(id)` and `Write(id)` throw an `ArgumentException` naming the entity (`slot#reuse`)
  for a removed ID, an ID whose slot has since been reused, the default ID and an ID never handed out.
  A system that reaches for an entity it believes alive has a bug, and the error says which entity.
- (b) **It reports**: a second form that answers without throwing. Unity's lookup has both
  (https://docs.unity3d.com/Packages/com.unity.entities@1.3/api/Unity.Entities.ComponentLookup-1.html:
  `HasComponent` "Reports whether the specified Entity instance still refers to a valid entity and that it
  has a component of type T."; `TryGetComponent` "Retrieves the component associated with the specified
  Entity, if it exists."), because state that holds IDs will hold IDs of entities that have gone.
- (c) **It returns a default value** for an entity that is not there: a silent wrong answer, never.
**Chosen:** (a) now, as T2 built it; (b) is a follow-up to add beside it, not instead of it, when a system
first holds an ID that may have gone. Nothing in this goal does: its systems and TestMod reach entities
through a query, which only hands out live ones. Adding the reporting form later changes no existing call.
**How "not alive" is known** (T1 left this to T3): the slot's entry in the world's location array (table
and row in one 8-byte entry, one array) and then the ID in that row, compared whole, reuse counter and all.
A stale entry cannot give a wrong row: the row either is past the table's end or holds another ID.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 19.6s` (build, fast tests, guard scan); 269 tests in
  `Economicon.Sim.Tests`.
- Acceptance 1 (a system visits through a query, IDs and values over the table's memory):
  `Query_OfAComponentSet_VisitsTheEntitiesThatHaveItWithTheirIdsAndValues`,
  `Advance_WithASystemThatWritesThroughAQuery_ChangesEveryEntityThatHasTheComponents` (a real system in a
  real tick, three ticks). questions.md A8; `PublicAPI.Unshipped.txt`.
- Acceptance 2 (order under slot reuse): `Query_AfterSpawnsOnLowReusedSlots_VisitsThemBeforeTheOlderEntitiesOnHigherSlots`,
  `Query_AfterManyRandomBatches_VisitsEveryLiveEntityInAscendingIdOrderWithinEachTable` (300 random
  batches, three seeds).
- Acceptance 3 (table order): `Query_OverSeveralArchetypes_VisitsTheirTablesInTheOrderOfTheirComponentIds`
  (five archetypes registered in one order, spawned into in another, components registered in two orders:
  `{a}`, `{a,b}`, `{a,b,c}`, `{a,c}`, `{b}`).
- Acceptance 4 (lookup): `Write_OfALiveEntity_IsTheValueInItsRowOfItsTable` (after 300 batches, a lookup of
  every visited ID is the same place in memory as its row); `Read_OfARemovedEntity_ThrowsNamingTheEntity`
  (T2), `Read_OfAnEntityWhoseSlotWasReused_ThrowsNamingItAndTheNewEntityReadsItsOwnValue`,
  `Read_OfTheDefaultEntityId_ThrowsNamingIt` (nothing spawned, and slot 0 alive).
- Acceptance 5 (0 bytes, loop shape): `Query_OverThreeArchetypesAfterWarmUp_AllocatesNothing`; the loop
  shape above.
- The boundary: `Read_OfRowsWhoseArchetypeLacksTheComponent_ThrowsNamingTheComponent`,
  `Read_OfRowsOfAnotherWorld_ThrowsNamingTheComponent`,
  `Build_WithAQueryOfAnotherWorldsComponent_FailsNamingTheModuleAndTheComponent`.
- Seen failing: 14 of the new tests failed on a query that visited nothing ("Expected: 83 But was: 80",
  "Expected is <System.String[5]>, actual is <System.String[0]>", "Expected: <System.ArgumentException>
  But was: null"). The lookup tests passed on T2's tables, so they were seen red by comparing only the slot
  in the row check ("Expected: <System.ArgumentException> But was: null" for the reused slot and for the
  default ID with slot 0 alive); reversing the matched tables failed the table-order test ("Expected: "a"
  But was: "b"") and the first test ("Expected: (2#1, 7) But was: (1#1, 80)").
- Looked at: nothing of this task reaches the `econ` CLI yet (T9 adds the scenario), so what was looked at
  is the query in a real tick through the test host (the aging system over three ticks) and the timing
  run's output above (the first entity's age 900, 1,800 and 2,700 after the three passes of 900 rounds:
  every round reached it once through each of the three loops).

Notes for review, with reasons:
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the new public members of this task (`EntityQuery` and its
  `Enumerator`, `EntityRows`, `ModuleBuilder.AddQuery`, `Component<T>.Read(EntityRows)` and
  `Write(EntityRows)`).
- The "another world" load error for an archetype now says "cannot name component" where it said "cannot
  have component": the check is shared with queries. No test expectation changed.

Follow-ups noticed (not tasks):
- A lookup that reports instead of throwing (see the decision above). T5's "removing an entity that is not
  alive fails" may want it for a system that removes what another system may already have removed.
- `component.Read(default)` does not compile (ambiguous between an entity and rows); write
  `default(EntityId)`.
- T7: a query and `Read(rows)`/`Write(rows)` are where declared access to a component is checked, once per
  table, not per row.

## T4 (2026-12-09): command buffers, applied where the engine's own phase begins

A system records a spawn (`context.Spawn(archetype)`, then `Set(component, value)` on the `NewEntity` it gets
back) and a removal (`context.Remove(entity)`) through its `SystemContext`. Nothing changes until the world
applies the buffer where `ApplyStructuralChanges` begins: its one `EntityIdAllocator` takes the removed IDs
back and hands out the new ones, and the tables take the batch (T2's `EntityTables.Apply`). New in
`src/Economicon.Sim`: `NewEntity` (public), `EntityCommands` (internal, the world's buffer),
`SystemContext.Spawn` and `Remove`, `WorldBuilder.StartingEntityCommands`, `Schedule.StructuralChangesAt`.

### Decision: the command buffer calls a system reaches through its context (T4, 2026-12-09)
**The question.** How does a system say "spawn one of these with these values" and "remove that one", and
what does it hold for an entity that does not exist yet?
**Options:**
- (a) **Two calls on the context and a handle that only takes values.** `context.Spawn(archetype)` gives a
  `NewEntity`; `Set(component, value)` on it writes the staged row (T2's staging); `context.Remove(id)`. The
  handle is a `ref struct`: it cannot be put in a field, so it cannot outlive the system's run and write a
  staged row that has since been handed to another spawn. It carries no ID. This is Unity's recording shape
  without its placeholder ("they return `Entity` values with negative indices that represent placeholder
  entities that don't exist yet"; "There is no way to determine which "real" entity corresponds to a given
  temporary entity").
- (b) **The same, with a placeholder ID** the system may store in other components, rewritten to the real ID
  at apply (Unity: "valid references to temporary entities created earlier in the buffer will be
  automatically replaced"). It needs the engine to know which fields of which components hold IDs and to
  patch them at apply. Nothing in this goal stores the ID of an entity spawned in the same tick.
- (c) **The real ID at once**, reserved when the command is recorded (flecs: "Creating a staged entity
  allocates its identifier immediately."). The system can use the ID straight away, but the allocator then
  changes before `ApplyStructuralChanges` (its live count and `IsAlive` would show an entity no query has),
  and the IDs handed out would follow the order code happened to record in, which is what the design's sort
  exists to prevent once systems record from worker threads (`m1-jobs`).
- (d) **A public buffer object** (`context.Commands.Spawn(...)`), as Unity's `EntityCommandBuffer` and Bevy's
  `Commands` are: one more public type for the same two calls. The buffer stays internal, so per-thread
  buffers can come later without a public change.
**Sources** (fetched in this session through the fetch agent; quoted lines are the ones it gave as verbatim):
- Unity Entities 1.3, https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffers.html:
  "they don't fully exist until the command buffer is played back, but they can still be used in subsequent
  commands within the same command buffer", and the two "temporary entity" quotes above.
- Unity Entities 1.3, https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffer-automatic-playback.html:
  the "negative indices" quote above.
- Bevy, https://docs.rs/bevy_ecs/latest/bevy_ecs/system/struct.Commands.html: `spawn` "Spawns a new Entity
  with the given components and returns the entity's corresponding EntityCommands."; "all queued commands are
  automatically applied in sequence when the `ApplyDeferred` system runs". (The page does not say when the ID
  is reserved, so nothing is claimed about that.)
- flecs, https://www.flecs.dev/flecs/Manual.html: the quote in (c), and "The queued changes become visible
  when the stage is merged."
**Chosen:** (a), on the context itself rather than (d). The context is what every system already has, the
calls can name the system and the tick in their errors (T5), and T7 checks declared access in the same two
places. Recorded in questions.md as A10. What is refused when recorded, each with a test: an archetype
registered for another world (`Spawn_OfAnArchetypeOfAnotherWorld_FailsSayingSo`), a value for a component
of another world (`Set_OfAComponentOfAnotherWorld_FailsNamingTheComponent`) and a value for a component the
archetype does not have (`Set_OfAComponentTheArchetypeLacks_FailsNamingTheComponent`). A component given no
value starts at zero (T2).

### Decision: how a spawn takes its place in the sort, and when its ID is handed out (T4, 2026-12-09)
**The question.** The design sorts commands by (system order, entity ID, sequence). A removal has an entity
ID. A spawn has none until the allocator hands one out.
**Options:**
- (a) **IDs handed out at apply, a system's spawns after its removals.** The order is: systems in schedule
  order; within a system its removals in ascending entity ID (two of one entity by sequence), then its spawns
  in the order it recorded them, each handed its ID as it is applied. A spawn sorts as if its entity ID were
  above every real one. A system that replaces entities therefore reuses the slots it just freed: it never
  needs room above the world's maximum (with every ID alive, spawning before removing would fail in the
  allocator, which throws when `MaximumLiveEntityIds` are alive), and T1 measured this order as the cheap one
  for the tables (1 table: 249 to 279 µs a tick "removals first" against 576 to 612 µs "spawns first",
  because a spawn on the slot a removal just freed moves no row).
- (b) **IDs handed out at apply, a system's spawns before its removals** (as if a spawn had the default ID,
  which sorts first): needs the headroom and pays the dearer merge, for no gain.
- (c) **IDs reserved when recorded**, so a spawn sorts by its real ID: option (c) of the decision above,
  rejected there.
**Sources:** Unity playback, https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffer-playback.html:
"Use the sort keys to sort the commands on playback, before Unity performs the commands."; "If the recorded
sort keys are independent from the scheduling, then the sorting makes the playback order deterministic."
T1's measurements (this file, T1, the layout table); `EntityIdAllocator.Allocate` (`SlotNeverUsed` throws at
the maximum).
**Chosen:** (a). **What T4 built of it:** IDs are handed out at apply, after the removals. T4 applies the
commands in the order they were recorded (every removal, then every spawn), which is (a) for one system
that records its removals in ascending order. The sort itself (schedule order across systems, ascending
removals, a system's spawns after its own removals rather than after every system's) is T5's, each rule
test first, as the plan splits it.

### Decision: where in the tick the world applies the buffer (T4, 2026-12-09)
**The question.** A module's system cannot take `ApplyStructuralChanges`, but a part's engine step can
(`WorldPartBuilder.AddStep`; questions.md, A5). Does such a step run before or after the spawns and removals
are applied?
**Options:**
- (a) **Where the phase begins:** after the last system of the phases before it, before any step in it. A
  step in the engine's phase and every `Publish` system run on the changed world. A part that keeps
  something in step with the tables (an index, `m1-jobs`' chunks) does it in a step there.
- (b) **Where the phase ends:** after its steps, before the first `Publish` system. A step would see the
  world as the tick found it and could record commands applied in the same tick, but nothing could react
  to the new shape before `Publish`, and "in the phase that applies the changes, they are not applied yet"
  is a rule nobody would guess.
- (c) **As a step of its own in the schedule** (an engine system with an ID, ordered by before/after
  constraints, timed and profiled like any system). The cleanest to see, but every world would gain a system:
  `SystemCount`, the run order and the per-system reports of every existing world, test, bench scenario and
  the sibling game repo would change, which this goal may not do to `tradegame-game`.
**Sources:** Unity, https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffer-automatic-playback.html:
its built-in playback systems "update at the beginning and end of the standard system groups" (fixed
points, not per system). Bevy, https://docs.rs/bevy_ecs/latest/bevy_ecs/schedule/struct.ApplyDeferred.html:
applied "between systems with dependencies if the dependency has deferred buffers", with the note
"Modifying a Schedule may change the order buffers are applied." flecs,
https://www.flecs.dev/flecs/Systems.html: "During a sync point enqueued commands are ran, which ensures that
systems after a sync point can see all mutations from before a sync point." A fixed point is the one that
does not move when a mod adds a system.
**Chosen:** (a), in `World.Advance`: the systems before the phase run, the buffer is applied, the rest run.
A world with no step and no `Publish` system applies at the end of the tick, before the hashes are taken.
Test: `Advance_WithAPartsStepInTheEnginesPhase_RunsTheStepAfterTheSpawnsAndRemovalsAreApplied`.
- **Timing:** the two runs of systems each take their own first clock reading, so the time the apply takes
  is in no system's time (one more clock reading a tick). No test shows this: the fake clock moves only when
  it is read, and nothing of a test's runs inside the apply. T9's report is where it is seen (the tick's
  time against the sum of its systems').
- **A command recorded after the apply** (by a step of the engine's phase or a `Publish` system) stays in
  the buffer and is applied in the next tick, as built. T5's record decides whether that stands or is refused.

### Decision: what a full buffer does (T4, 2026-12-09)
**Options:** (a) it grows: the host passes a starting size (`WorldBuilder.StartingEntityCommands`, default
16, room for that many spawns and that many removals), and the lists double when a tick records more, as the
tables (`StartingEntityRows`) and the allocator do. Unity's buffer does the same ("You don't specify a size
because the buffer will grow as needed.", https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-entity-command-buffer-use.html).
(b) a hard limit that fails naming the system and the capacity: a mod's system would fail on a number the
host chose, in the middle of a tick.
**Chosen:** (a). Growth happens while a world warms up; a tick that records no more than an earlier one
allocates nothing. A negative starting size is a load error naming the number. The tables' own scratch
(staging rows, the batch lists, the merge plan) grows the same way on first use, as T2 built it. Tests:
`Advance_WithMoreCommandsInATickThanTheBufferStartedWith_AppliesEveryOne` (starting at 0 and at 1, 20
removals and 40 spawns in one tick), `Build_WithANegativeNumberOfStartingEntityCommands_FailsNamingTheNumber`.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 33.7s` (build, fast tests, guard scan); 292 tests in
  `Economicon.Sim.Tests`.
- Acceptance 1 (records, assumption): the four decisions above; questions.md A10, A11, A12.
- Acceptance 2 (nothing changes until the phase): `Spawn_RecordedInUpdate_IsNotSeenByAPostUpdateSystemOfTheSameTick`,
  `Spawn_RecordedInUpdate_IsSeenWithItsValuesByAPublishSystemOfTheSameTick`,
  `Spawn_RecordedInOneTick_IsSeenByASystemOfEveryPhaseOfTheNextTick` (five phases), and the same three for
  `Remove_...` (a query, a lookup by ID and the count of live entities in each).
- Acceptance 3 (one allocator): `Advance_WithASystemThatSpawnsAndRemovesEveryTick_KeepsTheAllocatorsLiveIdsTheRowsOfTheTables`
  (after each of five ticks `World.Entities.LiveCount` equals the rows of all tables and every row's ID is
  alive in it). `new EntityIdAllocator(` appears once in `src/Economicon.Sim` (`World.cs`). The cover for "no
  system runs in `ApplyStructuralChanges`" is the existing
  `WorldBuilderSystemErrorTests.Build_WithAModulesSystemInTheEnginesPhase_FailsNamingTheSystemAndItsModule`
  (questions.md, A5), green.
- Acceptance 4 (0 bytes, capacity): `Advance_WithASystemThatSpawnsAndRemovesAfterWarmUp_AllocatesNothing`
  (2,000 measured ticks, a quarter of 32 entities replaced each tick, half into another table), and the two
  capacity tests above. `PublicAPI.Unshipped.txt` declares the new members.
- Seen failing: the "is seen" tests failed first on a world that recorded and never applied ("Expected:
  <tick 1: ages [10, 30], 2 live, found False> But was: <tick 1: ages [10, 20, 30], 3 live, found True>",
  12 cases), and the negative starting size on "Expected: <Economicon.Sim.WorldLoadException> But was:
  <System.OverflowException ...>". The rest passed on the first run of the code they guard, so each was seen
  red by breaking it, eight breakages in turn: applying after every system (both "is not seen" tests),
  applying after the engine-phase steps (the part's step test), not telling the allocator of removals
  ("Expected: (3, 3, True) But was: (4, 3, True)"), a removal list that does not grow, a spawn list that
  does not grow, no world check on the archetype, none on the component ("Expected:
  <System.ArgumentException> But was: null"), and a new ID array per apply ("Expected: 0 But was: 304000").
- Looked at: nothing of this task reaches the `econ` CLI yet (T9 adds the scenario), so what was looked at
  is real ticks through the test host: what a system of each phase saw of the world tick by tick (the
  `Sight` lines in the failure messages above, before and after), and the live count after each of five
  ticks of spawns and removals (2, 3, 4, 5, 6).
- CI: run 48395524622 (T3's last commit) is green; the runs of this task's two code commits were still in
  the hosted queue or cancelled by a newer push when this was written.

Notes for review, with reasons:
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the new public members of this task (`NewEntity` and its
  `Set<T>`, `SystemContext.Spawn` and `Remove`, `WorldBuilder.StartingEntityCommands`).

Follow-ups noticed (not tasks):
- For T5: the sort (see the second decision); an entity that is not alive is refused today by the allocator
  at apply, with an error naming the ID alone; a tick with more spawns than `MaximumLiveEntityIds` has room
  for fails in the allocator half-way through the apply, with the allocator ahead of the tables; a system
  that throws after recording leaves its commands in the buffer.
- A system cannot learn the ID of an entity it spawns until a later system or tick sees it in a query
  (option (b) of the first decision is the way to add that).
- `default(SystemContext).Spawn` is a null reference: a context only ever comes from the world.
- The apply could open a profiler zone of its own so a profile shows it; nothing reads one yet.
## T5 (2026-12-09): the order spawns and removals are applied in, and what is refused

The world's command buffer (`EntityCommands`) now holds one list of commands, each under one sort key, and
applies it sorted: systems in schedule order, a system's removals in ascending entity ID order, then its
spawns in the order it recorded them. A removal of an entity that is not alive fails where the system records
it; an entity removed twice in a tick is removed once; a system that runs after the tick's changes are
applied (a `Publish` system, a part's step in the engine's phase) may record none. New in
`src/Economicon.Sim`: `EntityCommand` (internal, one recorded command), `SystemContext.Order` and
`World.ContextAt` (both internal). No public member was added.

### Decision: how the commands are sorted (T5, 2026-12-09)
**The question.** The design sorts by (system order, entity ID, sequence); T4 fixed that a system's spawns
come after its removals. Which sort gives that at 0 bytes, reads no hash code and no address, and gives one
order for equal keys?
**Options, each measured** (2,000 commands of 4 systems, 1,000 removals of random slots among 100,000 and
1,000 spawns; median of 5,000 sorts, three passes; owner's PC, Release, other lanes running):
- (a) **One packed 64-bit key per command, `keys.Sort(commands)`.** The key is the recording system's place
  in the run order above bit 32, then one bit that is set for a spawn, then 32 bits: the removed entity's
  slot, or for a spawn how many commands the tick had recorded before it. **10.6, 10.6, 10.7 µs** when the
  systems recorded in schedule order (what one thread does), **11.3, 16.0, 17.1 µs** when recorded in any
  order; 0 bytes in 1,000 rounds.
- (b) A command struct that compares its three parts (`IComparable<T>`, `span.Sort()`): **53.9 to 55.7 µs**
  and **66.4 to 88.8 µs**.
- (c) The same through a `Comparison<T>` delegate: **66.1 to 67.7 µs** and **92.7 to 116.8 µs**.
- (d) Not built: a counting pass per system and a sort inside each. More code than (a) for a sort that is
  already about 1% of the 1 ms tick.
**Sources:** the experiment (`tmp/t5/sortspike`, throwaway, git-ignored; `dotnet build -c Release
tmp/t5/sortspike`, then `dotnet tmp/t5/sortspike/bin/Release/net10.0/SortSpike.dll`); it also checks (a) and
(b) give the same order. https://learn.microsoft.com/en-us/dotnet/api/system.memoryextensions.sort:
"Sorts a pair of spans (one containing the keys and the other containing the corresponding items) based on
the keys in the first Span<T> using the IComparable<T> implementation of each key." The page says nothing
about whether equal keys keep their order, so nothing here relies on it. T1's follow-up (a packed key is
the first thing to try).
**Chosen:** (a).
- **No hash code, no address:** the key is made of the schedule's run order (worked out from system IDs and
  constraints when the world is built), the entity's slot and a count. The sort compares `ulong` values.
- **Entity ID order from the slot alone:** every removal is of an entity alive when it was recorded (below),
  and nothing is spawned or removed between two applies, so two removals of one batch with the same slot are
  the same entity. Ascending slot is ascending `EntityId` for them.
- **One order for equal keys:** a spawn's key holds its sequence, so no two spawns share a key. Two removals
  share a key only when one system removed one entity twice: the two commands are the same command, the
  first applied removes the entity and the other is dropped, so which of them came first changes nothing.
  The design's "sequence" for removals is therefore not stored.
- **How a spawn takes its place** (T4's record, now built): the spawn bit puts it above every removal of
  its own system and below every command of the next. Its ID is handed out as it is applied, so a system's
  spawns take the slots that system just freed, last freed first.
- **Limits:** a tick holds fewer than 2^32 commands and a world fewer than 2^31 systems, both far past what
  memory allows first.
- The apply is one walk of the sorted list: a removal goes to the allocator and the tables' batch, a spawn
  is handed its ID and goes to the batch; then the tables take the batch as T2 built it.

### Decision: two removals of one entity in one tick (T5, 2026-12-09)
**Options:**
- (a) **It is removed once**, whether one system recorded both or two systems one each. The first in the
  sorted order removes it; the later one finds it not alive and is dropped. An entity that took the freed
  slot in between has another reuse counter, so it is not touched. flecs does the same: "It is valid to
  delete an already deleted entity:" with the comment "OK: post condition is satisfied".
- (b) **It fails**, naming both systems. Unity's buffer does: "At playback, this command throws an error if
  the entity is deferred," "or was destroyed between recording and playback". But no system can see what
  another recorded (nothing changes until the apply), so two systems that each have a reason to remove an
  entity in the same tick could not avoid the error without a shared "about to go" component in every game.
- (c) **It warns and goes on**, as Bevy's `despawn` does ("This will emit a warning if the entity does not
  exist."; `try_despawn`: "Unlike Self::despawn, this will not emit a warning if the entity does not
  exist."). A warning per tick for a normal situation is noise, and writing a log line from the apply is a
  cost in the tick.
**Sources** (fetched in this session through the fetch agent; quoted lines are the ones it gave as verbatim):
https://www.flecs.dev/flecs/EntitiesComponents.html;
https://docs.unity3d.com/Packages/com.unity.entities@1.3/api/Unity.Entities.EntityCommandBuffer.DestroyEntity.html;
https://docs.rs/bevy_ecs/latest/bevy_ecs/system/struct.EntityCommands.html.
**Chosen:** (a). Tests: `Remove_OfOneEntityTwiceByOneSystem_RemovesItOnce` (its slot is handed out once
afterwards) and `Remove_OfOneEntityByTwoSystems_RemovesItOnceAndLeavesTheEntityThatTookItsSlot` (the first
system also spawns onto the freed slot before the second system's removal is applied). questions.md, A13.

### Decision: removing an entity that is not alive (T5, 2026-12-09)
**Options:**
- (a) **It fails when recorded**, inside the system's own call: `context.Remove(id)` asks the world's
  allocator (`IsAlive`, one read and one compare, 0.26 ns in `m1-rng-ids`) and throws an `ArgumentException`
  naming the entity (`slot#reuse`), the system and the tick. The stack trace is the faulty system's.
- (b) **It fails when applied.** The check would see the whole batch, but the error would come out of the
  world's own phase with no system on the stack, the buffer would have to keep each command's tick for the
  message, and the apply would have to check everything before changing anything to leave the world whole.
**Why (a) is enough:** nothing is spawned or removed between two applies, so an entity alive when a removal
is recorded is alive when the batch is applied, unless an earlier command of the same batch removed it, and
that is the duplicate above. So "not alive" (the default ID, an ID never handed out, an entity removed in an
earlier tick, one whose slot was reused since) is always known at the call.
**Chosen:** (a). **What state the world is left in:** the error leaves `World.Advance` like any error a
system throws. The systems before it in the tick have run, the failing system stopped at the call, no later
system ran, nothing structural was applied (the allocator and the tables are as the tick found them), the
tick is not counted (`World.Tick` unchanged), and the commands recorded earlier in that tick are still in
the buffer. A world whose tick failed is not meant to be advanced again. Tests:
`Remove_OfAnEntityThatNeverLived_FailsWhenRecordedNamingTheEntityTheSystemAndTheTick` (`0#0` with slot 0
alive, `9#1`), `Remove_OfAnEntityRemovedInAnEarlierTick_FailsNamingTheEntityTheSystemAndTheTick` (`1#1`,
tick 1). questions.md, A14.

### Decision: a spawn or removal recorded by a `Publish` system (T5, 2026-12-09)
**Options:**
- (a) **Refused**: `Spawn` and `Remove` throw an `InvalidOperationException` naming the system and the tick
  when the system runs after the world applied the tick's changes: a `Publish` system, or a part's step in
  the engine's own phase (questions.md, A5 and A11). Between two ticks the buffer is then always empty, so
  the world's state is exactly its stores: the hashes taken at the end of a tick cover everything the next
  tick starts from, and a snapshot (M2) has no pending commands or staged values to save. The design gives
  `Publish` the job of sending out ("`Publish` sends events out, samples metrics and takes hashes").
- (b) **Applied at the next tick's `ApplyStructuralChanges`**, as T4 left it. Bevy has such a catch-all
  (`set_apply_final_deferred`: "This is a catch-all in case a system uses commands but was not explicitly
  ordered before an instance of" `ApplyDeferred`; "By default this setting is true"), but it applies them at
  the end of the same schedule run, not a run later. Here it would leave state outside the hash trail at
  every tick's end, would need a rule for where last tick's commands sort among this tick's, and would make
  the buffer part of every save.
**Sources:** https://docs.rs/bevy_ecs/latest/bevy_ecs/schedule/struct.Schedule.html (fetched in this
session); docs/design/2026-12-04-engine-design.md, section 4.4; `IStateStore` and `HashTrail` as shipped.
**Chosen:** (a). Allowing it later breaks no system; taking it away later would. How it is known: the
system's place in the run order against `Schedule.StructuralChangesAt`, so the buffer holds no "open" flag.
Tests: `Spawn_RecordedByAPublishSystem_FailsNamingTheSystemAndTheTick` (tick 2),
`Remove_RecordedByAPublishSystem_FailsNamingTheSystemAndTheTick`,
`Spawn_RecordedByAStepOfTheEnginesPhase_FailsNamingTheStepAndTheTick`. questions.md, A15.

### How things were done
- **Recording out of schedule order in a test.** Systems run one after another, so through `World.Advance`
  alone the recording order is the schedule order. `World.ContextAt(order)` (internal; it is also what the
  tick itself now calls) gives a test the context the next tick will hand a system, and
  `Advance_WithCommandsRecordedAgainstTheScheduleOrder_AppliesThemInScheduleOrder` records through three of
  them, last system first, then advances. This is the path `m1-jobs`' worker threads will make real.
- **`SystemContext` carries its system's place in the run order** (`Order`, internal), which is what the
  buffer sorts by and refuses by; the calls pass the context to the buffer, so the errors can name the
  system and the tick.
- **Test helpers moved, no test changed:** `SpawnTrees`, `AgesVisited` and the system-from-a-lambda helper
  of `EntityCommandTests` moved to `Herding.cs` so the new fixture shares them; the last is now called
  `Declared` (a `using static` method cannot be called `System`).

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.6s` (build, fast tests, guard scan); 304 tests in
  `Economicon.Sim.Tests`.
- Acceptance 1 (schedule order whatever the recording order):
  `Advance_WithCommandsRecordedAgainstTheScheduleOrder_AppliesThemInScheduleOrder`.
- Acceptance 2 (descending removals applied ascending; a spawn's place):
  `Remove_RecordedInDescendingIdOrder_IsAppliedInAscendingIdOrder` (the next tick's spawns are handed slot
  3, then 2, then 1), `Spawn_RecordedBesideRemovals_TakesItsIdAfterItsOwnSystemsRemovalsAndBeforeTheNextSystems`.
- Acceptance 3 (duplicates, `Publish`) and 4 (not alive): the three decisions above with their tests.
- Acceptance 5 (0 bytes, the sort): `Advance_WithSeveralSystemsThatSpawnAndRemoveAfterWarmUp_AllocatesNothing`
  (three systems, each replacing a quarter of every table last row first, the third also removing what the
  first removed; 2,000 measured ticks), and the first decision.
- Seen failing: the eleven new ordering tests failed first on T4's buffer ("Expected: 301 But was: 300",
  "Expected: 102 But was: 100", "Expected: 100 But was: 200", the allocator's "Entity ID 1#1 is not alive"
  with no system or tick for the duplicates and the not-alive cases, "Expected:
  <System.InvalidOperationException> But was: null" for the three late recorders). The allocation test
  passed on the first run, so it was seen red by copying the commands in the apply ("Expected: 0 But was:
  1840000"). The sort was then broken three ways in turn: no sort (3 tests red), no spawn bit in the key (7
  red), no system order in the key. The last showed the schedule-order test still passing, because its two
  systems' removals happened to be in ascending ID order; the test was changed so schedule order and ID
  order disagree, and is now red on that break ("Expected: 300 But was: 301").
- Looked at: nothing of this task reaches the `econ` CLI yet (T9 adds the scenario), so what was looked at
  is real ticks through the test host: the ages by entity slot after each tick in the messages above, before
  and after, and the three error texts as a host would see them.
- CI: the runs of T4's commits were cancelled by newer pushes in the hosted queue; the run of this task's
  first commit (48401138564) was still queued when this was written. The last green run is 48395524622.

Notes for review, with reasons:
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: unchanged by this task; the note is the earlier tasks' new
  members (T2 to T4).

Follow-ups noticed (not tasks):
- Still open from T4: a tick with more spawns than `MaximumLiveEntityIds` has room for fails in the
  allocator half-way through the apply (less likely now that a system's spawns follow its own removals);
  a system that throws after recording leaves its commands in the buffer.
- A `SystemContext` copied and used after its system's run still records under that system's order; nothing
  refuses it.
- A system that may hold the ID of an entity another system removed in an earlier tick has no way to ask
  "is it alive" before `Remove` (the reporting lookup of A9 is that way).
- If T9 shows the sort matters, spawns recorded by one thread are already in order and could skip it; at
  11 to 17 µs for 2,000 commands nothing suggests it does.

## T6 (2026-12-09): components and the entity IDs as stores in the hash trail

Every registered entity component is now a store of its world (`Component` implements `IStateStore`), and every
world has one store more, its own: the state of its `EntityIdAllocator`, under `engine:entity-ids`
(`EntityIdStore`, internal). Both are in `World.GetStore`, the `HashTrail` and the bench report's store hashes
through the paths tables already used. `WorldStores`, `HashTrail` and `SystemStoreAccess` hold any store through
a new internal interface, `IWorldStore`. New public members: `Component.Hash`, `Component.HashCount`,
`Component.WriteBytes` (Economicon.Sim); `EntityIdAllocator.ReuseCounters`, `EntityIdAllocator.CopyFreeSlots`
(Economicon.Core).

### Decision: the component byte form in the hash, and how each value is tied to its entity (T6, 2026-12-09)
**The question.** A component has one column per archetype table that has it. Which bytes does it hash and
write, so that they are the same on every machine for the same entities and values, say which entity each
value belongs to, and cost little at 100,000 entities hashed every tick?
**Options, each measured** (T1's shape: 100,000 entities in 4 tables of 25,000, components `A` 8 bytes in all
four, `B` 16 bytes in two, `C` 8 bytes in two; xxHash3 through the pinned package; median of 2,000 ticks after
300, three passes; owner's PC, Release, other lanes running):
- (a) **Per table that has the component, in the tables' one order: the row count, the table's entity ID
  column, the value column, each appended where it lies.** Nothing is copied. **68.4, 68.1, 68.2 µs** for the
  three components. The IDs of a table are hashed once per component of it.
- (b) **Values only, and the IDs of each table hashed once as a store of their own.** **50.7, 50.9, 50.4 µs**:
  17.5 µs less. But a component's bytes no longer say which entity a value belongs to (goal.md asks that they
  do), a snapshot of one component could not be read without another store, and the world would have stores
  no module registered, one per table, under IDs made from component IDs.
- (c) **Records of (entity ID, value), gathered into a scratch buffer and hashed.** **292.8, 291.8, 331.4 µs**:
  every value is copied every tick.
**Sources:** the experiment (`tmp/t6/forms`, throwaway, git-ignored; `dotnet build -c Release tmp/t6/forms`,
then `dotnet tmp/t6/forms/bin/Release/net10.0/Forms.dll`); T1's record measured (a) inside its whole tick at 71
to 81 µs.
**Chosen:** (a). **The form, version 1, every number little-endian:** the version (4 bytes), the bytes one
value takes (4), the number of tables that have the component (8); then per table, in the order tables are
visited in (T1): its row count (8), each row's entity ID in row order (8 each: slot, then reuse counter), each
row's value in row order as it is in memory, zero bytes up to a multiple of 8. A table with no entity is there
with a row count of 0, so the shape depends only on what the modules registered.
- **Tied to its entity:** a row's ID and value are at the same place in their two blocks, and the rows are in
  ascending ID order. The same values under another ID, or two entities' values swapped, are other bytes
  (`Hash_OfTheSameValuesUnderAnotherEntityId_IsAnotherHash`, `Hash_WithTwoEntitiesValuesSwapped_IsAnotherHash`).
- **Against `TableStore`'s version 1 form:** the same conventions (little-endian, the version first, blocks of
  values starting at a multiple of 8, the store's ID not in the bytes, hashed where the columns lie) and a
  version of its own: the two forms are told apart by what the ID is registered as, not by a code in the
  bytes. A table's form has type codes because its columns are one of two types; a component's has the
  value size, because its type is any struct on T2's list and the engine does not describe struct fields.
- **For M2's snapshots:** `WriteBytes` writes exactly the hashed bytes. They are enough to rebuild the
  columns and the `slot -> row` array given the registered archetypes; what a snapshot adds (which type and
  which tables the bytes were written for) is M2's to decide and would be a new version or a wrapper.
- **What costs a hash:** a component is hashed again after a value was handed out to write
  (`Component<T>.Write`), after an entity came to or left one of its tables, and after the run of a system
  that declared it in `Writes`; otherwise it gives the hash it has.

### Decision: how padding bytes are kept out of the hash (T6, 2026-12-09)
**Options:**
- (a) **Refuse padded types when the component is registered**, which T2 built (`ComponentLayout`): then every
  byte of a column is set by a value, and the column is hashed as it lies. `B`'s 50,000 values of 16 bytes
  with their IDs: **22.5, 22.6, 24.2 µs**.
- (b) **Hold any struct and write each value field by field** into a scratch buffer before hashing:
  **74.7, 74.0, 107.3 µs** for the same values, three to four times (a), and it needs the engine to know every
  field of every component type, which the trimming rules stop it reading for nested structs (T2).
**Sources:** the same run of `tmp/t6/forms` ("B alone" lines).
**Chosen:** (a). **The test that would catch padding:**
`Build_WithAComponentTypeStorageCannotHold_FailsNamingTheModuleTheIdTheTypeAndWhy("padding")` (T2): a struct of
an `int` then a `long` fails the world build with an error naming the module, the ID, the type and "padding".
The zero bytes the form itself adds after a block are in the hash
(`WriteBytes_OfValuesThatDoNotFillEightBytes_FillsEachTablesValuesUpWithZerosAndTheyAreHashed`).

### Decision: the allocator state's byte form (T6, 2026-12-09)
**Options, measured in the same run** (100,000 slots):
- (a) **The state and nothing else:** the slot count, the free count, each slot's reuse counter where it
  lies, then the free slots in the order the next allocations take them, copied out of the chain into a list
  the store keeps. **7.6, 7.5, 8.0 µs** with no slot free; **10.6, 10.5, 10.5 µs** with 1,000 free.
- (b) **Both of the allocator's arrays as they lie, and the chain's head:** **19.8, 19.8, 21.1 µs** (the
  arrays are at their doubled capacity), and the bytes carry the links live slots left behind, so two
  allocators in the same state could differ.
**Chosen:** (a), as T1 proposed. **The form, version 1, little-endian:** the version (4 bytes), the number of
free slots (4), the number of slots ever handed out (8), each slot's reuse counter in slot order (4 each, odd
is alive), zero bytes up to a multiple of 8, the free slots next-to-be-handed-out first (4 each), zero bytes
up to a multiple of 8. Not in it: the world's maximum live entities (a setting of the world, not state) and
the links of live slots (`WriteBytes_OfAnAllocatorThatReachedTheSameStateByOtherCalls_AreTheSameBytes`). The
free order is in it, because two worlds that would hand out different IDs next are not the same world
(`Hash_OfTheSameSlotsFreedInAnotherOrder_IsAnotherHash`).
- **The engine ID:** `engine:entity-ids`. A module's table or component under that ID fails the world build
  naming the module and the ID (`Build_WithAModulesStoreUnderTheEntityIdStoresId_...`).
- **The smallest addition to `EntityIdAllocator`:** two read-only members, declared in
  `src/Economicon.Core/PublicAPI.Unshipped.txt`: `ReuseCounters` (the counters of the slots handed out so far,
  as a span) and `CopyFreeSlots(Span<int>)` (the free slots in order; it returns their number and fails on a
  span too short). Tests: `EntityIdAllocatorStateTests` (6).
- **When it is hashed again:** after a tick whose commands the world applied
  (`EntityCommands.Apply`), since every command hands an ID out or takes one back.

### How things were done
- **One internal interface for the world's side of a store.** `IWorldStore : IStateStore` has what
  `SystemStoreAccess` and the hash need of any store (`CheckedBy`, `DeclaredAs`, `MarkWritten`); `TableStore`,
  `Component` and `EntityIdStore` implement it explicitly, so nothing of it is public. `TableStore`'s three
  internal members became those.
- **Reading a component's or the entity IDs' hash or bytes is a declared read**, as a table's is
  (`Advance_WhenASystemReadsAnEntityStoreItDidNotDeclare_...`, four cases). The checks on a component's
  values, spawns and removals are T7's.
- **The big-endian refusal moved to where it covers every store:** `WorldBuilder.Build` refuses to build a
  world on a big-endian machine (`TableStore` still refuses for a table made outside a world). No test: no
  CI machine is big-endian.
- **`EntityIdStore.StoreId` is a `const string`**, not a static `NamespacedId`:
  `EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange` allows no static struct, and went red on it.
- **The allocator is made by `WorldBuilder.Build`** (it was made by `World`), so the store exists when the
  one ID space is checked. A bad `MaximumLiveEntityIds` fails with the same exception as before.

### Existing tests this task rewrote, and why
Every world has one store more, so every test that listed or counted a world's stores, trail entries or store
hashes changed its expectation; none was catching a bug.
- `WorldHashTrailTests`: `Advance_AtEveryTick_...`, `Advance_WithAHashIntervalOfFour_...`,
  `Advance_PastTheHashTicksTheTrailKeeps_...` (an `engine:entity-ids` entry per hash tick);
  `Advance_OfWorldsBuiltFromTheSameInputs_...` (`Ticks * 4` entries); `Advance_WhenOneStoreGetsOneOtherValue...`
  (4 stores a tick); `HashTrail_ReadAtAnEntryItDoesNotHold_Throws` (case 2 is now 3);
  `Build_WithMoreHashTicksThanOneArrayHolds_...` ("3 stores"); `Advance_OfAWorldWithNoStores_LeavesTheTrailEmpty`
  renamed `Advance_OfAWorldWithNoModules_RecordsItsOwnStoreOfItsEntityIdsAlone`. Its trail helpers moved to
  `Trail.cs`, shared with the new fixture.
- `WorldFinalStateHashTests`: three stores where it said two; the two swapped stores are now second and third
  from the end; `StoreCount` 3 and 1; `FinalStateHash_OfAWorldWithNoStores_IsTheHashOfNoBytes` renamed
  `FinalStateHash_OfAWorldWithNoModules_IsTheHashOfItsEntityIdStoresHashAlone`.
- `WorldStateHashesTests`: the entity IDs' hash listed last;
  `Of_AWorldWithNoStores_GivesItsFinalStateHashAndNoStoreHash` renamed
  `Of_AWorldWithNoModules_GivesItsFinalStateHashAndItsEntityIdStoresHashAlone`.
- `WorldAllocationTests.Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing`: three entries a
  hash tick.
- `Economicon.Cli.Tests`: `BenchStateHashesTests` (two tests: the store listed first in the JSON, "stores 3");
  `EngineSuiteTests` (`Scenarios_ThatRunAWorld_GiveItsStateHashesOnceATickHasRun`, two cases, and the text
  report's "final state hash 0xE4F564B215F1AB88, stores 1"). Their constants are in `NoEntities.cs`.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 23.6s` (build, fast tests, guard scan); 344 tests in
  `Economicon.Sim.Tests`.
- Acceptance 1 (records, padding test): the three decisions above.
- Acceptance 2 (stores through `IStateStore`, fixed bytes and hashes): `GetStore_OfAComponentsId_...`,
  `GetStore_OfTheEntityIdStoresId_GivesEveryWorldItsOwn`,
  `Advance_OfAWorldWithEntities_RecordsEveryComponentAndTheEntityIdsUnderTheirIdsInIdOrder`;
  `WriteBytes_OfASmallComponent_AreTheFormsBytesOnEveryMachine` and
  `Hash_OfASmallComponent_IsTheSameNumberOnEveryMachine` (`0xD57DEB0FE5D626FA`);
  `WriteBytes_OfASmallAllocator_...` and `Hash_OfASmallAllocator_...` (`0xDB9ADAE7219540E6`); an allocator that
  handed out nothing (`0x26F2A1148CF52011`). Each hash constant was computed outside the engine:
  `dotnet tmp/t6/forms/bin/Release/net10.0/Forms.dll hash <the hex text in the test>` (the package's
  `XxHash3.HashToUInt64` over `Convert.FromHexString`), and agreed with what the store gave.
- Acceptance 3 (same trail; one difference): `Advance_OfWorldsGivenTheSameSeedAndCommands_...` (four worlds,
  100 ticks, 400 entries all distinct, and the final state hash pinned at `0xA0307C9C0D54D940`, the same in two
  Debug runs and a Release run here); `Advance_WhenOneWorldDoesOneThingMoreAtOneTick_...` (a value moved, a
  spawn more, a removal more: the first difference is at that tick, and the entity IDs differ only for the
  last two).
- Acceptance 4 (what is hashed): `Advance_WithEntitiesNoSystemWritesSpawnsOrRemoves_HashesEachOfTheirStoresOnceInAHundredTicks`,
  `Advance_WithOneSpawnOrOneRemoval_HashesAgainTheComponentsOfThatArchetypeAndTheEntityIdsAndNoOther` (counts
  2, 1, 2, 2: the load is not a tree's), `Advance_WithASystemThatDeclaredAComponentToWrite_...`.
- Acceptance 5 (0 bytes): `Advance_WithSpawnsRemovalsUpdatesAndEveryStoreHashedAfterWarmUp_AllocatesNothing`
  (2,100 ticks, every store hashed 2,100 times, a slot free at the close of every other tick).
- Seen failing: the new tests passed on their first run, so each mechanism was broken in turn and the tests
  run: no mark of the IDs' store at apply (5 red, "Expected: 400 But was: 301"); no mark of components at
  merge (2); the IDs left out of a component's hash (5); `Write(rows)` and `Write(entity)` not marking (1, 2);
  a declared write not marking a component (1); the read check off a component's hash and the IDs' bytes (1
  each); the free slots left out of the allocator's hash (4); no engine ID clash check (2); a list taken
  anew at every hash (the allocation test). Three breaks showed nothing at first (the zero bytes after a
  block left out of each hash): the hash checks gained a one-byte component and an allocator of seven slots
  with three free, and are now red on them ("Expected: 4582731676858485459 But was: 6544475197586732299").
  The allocator's two members: 3 of their 6 tests red with the chain not walked and the span not cut.
- Looked at: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`, three runs, exit 0,
  all seven scenarios pass at 0 bytes. `engine:diag-load` and `engine:schedule-load` each list
  `engine:entity-ids` = `0x26F2A1148CF52011` under `storeHashes` and `finalStateHash` `0xE4F564B215F1AB88`, the
  two constants computed by hand above. Their medians: diag-load 59.8, 59.1, 58.9 µs; schedule-load 13.2,
  13.1, 13.5 µs. The commit before this task (`559ddfe`, built in a scratch worktree, two runs): 58.9, 58.7 and
  13.3, 13.0 µs. The task added nothing a tick can measure.
- The slow tests of the two projects whose worlds changed: `Economicon.Cli.Tests`, Release, `Category=Slow`:
  30 passed (`Economicon.Sim.Tests` has none).
- CI: the runs of this task's first three commits were cancelled by newer pushes in the hosted queue; run
  48406930129 (the tests' commit) was queued when this was written.

Notes for review, with reasons:
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: the allocator's two read-only members, which the store of
  its state reads (goal.md, *Owner files this goal may change*).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `Component.Hash`, `HashCount` and `WriteBytes`, which
  `IStateStore` asks of a store; the rest is T2 to T4's.
- Three tests renamed (`..._OfAWorldWithNoStores_...`): a world with no modules now has one store, so each
  asserts what such a world holds; see the list above.

Follow-ups noticed (not tasks):
- `World.Entities` is public: an ID handed out or taken back on it directly (not through a system's
  commands) reaches neither the tables nor the mark that makes the IDs' store hash again. Nothing in the
  repo does it outside the tests' seeding before the first tick.
- The IDs of a table are hashed once per component of it: about 17.5 of 68 µs at 100,000 entities and three
  components. If T9 shows hashing matters, option (b) of the first decision is the thing to weigh.
- `engine:schedule-load`'s median is 13.0 to 13.5 µs against its stored baseline of 11.5 µs, before and after
  this task, on a busy PC; inside its budget, and the baseline is information only.
- The "hash only when written" lines are now in three stores (`TableStore`, `Component`, `EntityIdStore`),
  about ten lines each.
- Systems in T2 to T5's tests write components and spawn without declaring them; T7's check will ask those
  tests to declare.
## T7 (2026-12-09): components in systems' declared access, and the trail pinned across the three CI machines

A world that checks store access now refuses a system that touches a component it did not declare: reading or
writing a value (by entity ID or over a table's rows), and recording a spawn or a removal of an entity that has
the component. `StoreAccessException` names the system, the component and the access. The pinned trail test
holds a fixed small world of three archetypes, a table store and the entity IDs over 120 ticks of spawns,
removals and updates to one number, and CI gives that same number on Windows x64, Linux x64 and macOS ARM64.

### Decision: what a spawn and a removal have to declare, and whether the check fires when the command is recorded or when it is applied (T7, 2026-12-09)
**The question.** A spawn puts a row into every column of its archetype and a removal takes one out of each, so
both change component state without ever handing the system a value. Which declaration do they need, and where
does the refusal happen?
**Options for what they declare:**
- (a) **Every component of the entity's archetype in `Writes`.** A spawn adds a row to each of those columns
  and a removal takes one out, which is what `Writes` means for a table store; it is also what T6 measured and
  recorded as a write for hashing ("a spawn or a removal counts as a write to every component of that entity's
  archetype"), so what is hashed again and what must be declared are the same set, with nothing for a reader
  of either list to reconcile. A read declaration is not enough: the tests pass `declaredToRead: true` and
  still fail (`..._FailsNamingTheSystemTheComponentAndTheSpawn`, `...TheRemoval`).
- (b) **The archetype declared as a thing of its own** (a `Spawns`/`Removes` list beside `Reads` and `Writes`).
  It would say more exactly what a system does, but it needs a second kind of declaration in
  `SystemDeclaration`, a second list for `SystemStoreAccess` to resolve, and two answers to "may this system
  write `a:age`" for `m1-jobs` to reconcile when it decides which systems may run beside each other. Nothing
  in this goal or the epic asks a system to spawn into an archetype whose components it may not write.
**Options for where it fires:**
- (c) **When the command is recorded**, in `EntityCommands.Spawn` and `Remove`. The recording system is the one
  running, so `SystemStoreAccess` names it and its own frames are on the stack. It is where A14 already put the
  not-alive error, so both failures of a bad `Remove` come from the same call.
- (d) **When the world applies the buffers.** No system is running then (`World.Advance` applies them where
  `ApplyStructuralChanges` begins, A11), so the message could not name the system the acceptance asks for
  without the buffer carrying each command's declaration check forward, and the world would have to check the
  whole batch before changing anything, or fail half-way through an apply.
**Sources:** the repo as it stands, read in this session: `SystemStoreAccess.Reading`/`Writing` (the access
check fires at the touch, inside the running system), `EntityCommands.Remove`'s not-alive path (A14),
`World.Advance`'s apply point (A11), T6's record of what a command marks written, and
`EngineSuite.cs:38` (`ChecksStoreAccess = false`: a checked world is a developer's and a test's, never a
player's, so the cost of the check is not on the shipped path). Measurement: the allocation test below shows
the tick costs 0 bytes with the check on and with it off, and the two bench runs below show the suite's
unchecked worlds unchanged by this task.
**Chosen:** (a) and (c). The check is one `DeclaredAccess` comparison per component of the command's archetype,
reached only when the world checks: `EntityCommands` asks `_checksAccess` before it looks a removal's
components up, so an unchecked world pays one comparison per command.
**Where the world is left when it fires:** nothing of that tick has been applied (the buffers are applied at
`ApplyStructuralChanges`, after `Update`), and the tick is not counted, as A14's not-alive error leaves it.
The not-alive check comes first, so removing a dead entity reports that, declared or not.

### How things were done
- **One place per kind of touch.** `Component.CheckRead`/`CheckWrite` (private protected, called by
  `Component<T>.Read`/`Write` for one entity and for a table's rows, and by `WriteBytes` and `Hash`) and
  `Component.CheckRecording` (called by `EntityCommands` through `ArchetypeTable.Components` for a removal and
  `Archetype.Components` for a spawn). `SystemStoreAccess.Recording` is the third sibling of `Reading` and
  `Writing` and gives the same two messages: one for "no system is running", one naming the system.
- **The check is not compiled out of Release.** `WorldBuilder.ChecksStoreAccess` defaults to `true`
  (`WorldBuilder.cs:89`), so a test run checks in Debug and in Release alike; `econ bench` builds its worlds
  with it off. `ChecksStoreAccess_OfAWorldWhoseHostSaidNothingAboutIt_IsOn` pins the default, and the Release
  run below shows the new refusals firing in a Release test run.
- **A spawn's values need nothing of their own.** `NewEntity.Set` writes a staged column of the archetype the
  spawn already had to declare to write, so the spawn's check covers it.

### Existing tests this task rewrote, and why
Systems of T2 to T5's tests wrote components and spawned without declaring (the follow-up T6 noted), and some
tests write values or record commands themselves between two ticks, which no system of a world does.
- Declared what they touch: `EntityAllocationTests` (`Advance_WithASystemThatSpawnsAndRemoves...`,
  `Advance_WithSeveralSystemsThatSpawnAndRemove...` through `Herding.Declared`), `EntityQueryTests`
  (`b:age` declares `a:age` to write).
- Built unchecked, with the reason in a comment at each: `ArchetypeTableTests` (2),
  `ComponentStoreTests` (3), `EntityQueryTests` (1), `EntityAllocationTests`
  (`ReadAndWrite_OfLiveEntitiesValues...`, `Query_OverThreeArchetypes...`), `EntityCommandOrderTests` (1).
- `EntityHashTrailTests.Advance_WithOneSpawnOrOneRemoval_...` and
  `Advance_WhenASystemReadsAnEntityStoreItDidNotDeclare_...`: their systems declare nothing on purpose
  (`Herding.DeclaringNothing`, new beside `Herding.Declared`), the first so the hashes taken again are the
  command's doing and not a declared write's, the second because the undeclared read is what it asserts.
  `Herding.Declared` now declares the herd's three components to write.
- No test's expectation was loosened and none was removed or renamed, so this task adds no "Notes for review"
  line of its own (`check.ps1` lists T6's three renames and the two `PublicAPI.Unshipped.txt` files).

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 15.4s`; 360 tests in `Economicon.Sim.Tests`.
- Acceptance 1 (a test per kind of access): `EntityStoreAccessTests`, 14 cases, each asserting the message
  names the system (`'b:audit'`), the component (`'a:age'` or `'a:load'`) and the access:
  `..._ReadsAComponentItDidNotDeclare_...` (by entity ID and over rows),
  `..._WritesAComponentItDeclaredOnlyToRead_...` (and the values are unchanged),
  `..._WritesAComponentItNeverDeclared_...`, `..._SpawnsAnEntityWithAComponentItDidNotDeclareToWrite_...`
  (declared to read, and not declared), `..._RemovesAnEntityWithAComponentItDidNotDeclareToWrite_...` (same
  two), `Write_ToAWorldsComponentWhileNoSystemIsRunning_...`, and
  `Advance_WhenASystemTouchesOnlyWhatItDeclared_RunsAndAWriteLetsItReadSpawnAndRemove`.
- Acceptance 2 (on in a test run, off for a host that says so, 0 bytes either way):
  `WorldStoreAccessTests.ChecksStoreAccess_OfAWorldWhoseHostSaidNothingAboutIt_IsOn`;
  `EntityStoreAccessTests.Advance_OfAWorldBuiltNotToCheck_LetsASystemThatDeclaredNothingReadWriteSpawnAndRemove`;
  `EntityAllocationTests.Advance_WithSpawnsRemovalsUpdatesAndEveryStoreHashedAfterWarmUp_AllocatesNothing`
  now `[TestCase(true)]` and `[TestCase(false)]` (2,100 ticks each, every store hashed at every one).
  Release run of the four fixtures that hold this task's work
  (`dotnet test tests/Economicon.Sim.Tests -c Release --filter "FullyQualifiedName~EntityStoreAccessTests|FullyQualifiedName~PinnedTrailTests|FullyQualifiedName~WorldStoreAccessTests|FullyQualifiedName~EntityAllocationTests"`):
  `Passed! - Failed: 0, Passed: 40` in 244 ms, so the refusals and the pinned number hold in the Release tests
  of `check.ps1 -Full` as well as in Debug.
- Acceptance 3 (the pinned trail): `PinnedTrailTests.Advance_OfAFixedWorldThroughSpawnsRemovalsAndUpdates_LeavesTheTrailEveryMachineLeaves`
  folds 120 ticks x 5 stores = 600 entries to `0xD1683802DBC224C4`, and asserts beside it which stores the
  entries are of, in ID order, and how many entities each of the three tables ended with. Seen red twice: against
  a placeholder constant (`Expected: 0 But was: 15089372136432870596`, which is that number), and with one
  spawn more at tick 77 — a stone spawned on a tick the fixed world does not spawn one — which folded to
  `0xDEF6C42A992DEE2F` (`The trail folds to 0xDEF6C42A992DEE2F.`, the message the test prints).
  `Trail.Fold` writes each entry's tick and hash little-endian, so the number is of the trail and not of the
  machine. The 12 access tests were seen red first as well: `Expected: StoreAccessException But was: null`.
- Acceptance 4 (the three machines): run 48409876130 on `a425e54`, all five jobs green —
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `compare-trails`:
  https://github.com/tgg12321/economicon/actions/runs/48409876130
- Looked at: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`, then the same
  without `--json` twice. Runs 2 and 3: `7 scenarios: 7 passed, 0 failed`, exit 0, every scenario at 0 bytes,
  both world scenarios still `final state hash 0xE4F564B215F1AB88, stores 1`. Run 3's `engine:diag-load`:
  median 59.5 µs, 99th percentile 62.9 µs, maximum 192.2 µs, 0 hitches; `engine:schedule-load` median
  13.7 µs — the same as T6 measured (58.9 to 59.8 and 13.0 to 13.5 µs), as expected: the suite builds its
  worlds with the check off. Run 1 failed `engine:diag-load` on its maximum (31.95 ms against the 2 ms
  budget, 5 hitches, one system showing a 14.2 ms maximum) while another lane and the owner's games had the
  PC; its median (62.6 µs) and 99th percentile (105.9 µs) stayed inside the budget. Runs 2 and 3 pass with
  0 hitches, so the miss did not stand (epic, *Parallel lanes*). This task cannot have caused it: it changes
  only what a checked world does, and no bench world checks.

Follow-ups noticed (not tasks):
- A system that declares a component to write may spawn into any archetype that has it; nothing says which
  archetypes a system spawns into, so the check cannot catch a spawn into the wrong one. Option (b) above is
  what would.
- `SystemStoreAccess.Recording` builds its message with string interpolation, as `Reading` and `Writing` do:
  the allocation only happens on the throwing path.
- The pinned trail test's constant is in the test, so a deliberate change to any store's byte form makes it
  red with the new number in its own message; nothing reads it from a file.
- The commit that recorded this task (`2cc982c`) has a stray `@` as its subject line and the real summary
  on its second line, from a shell quoting slip; its content is right. Pushed already, and a force push is
  not allowed, so the message stands.
## T8 (2026-12-09): the `entity` field on every log line, set by a per-entity scope

Every line `JsonLinesLog` writes now carries an `entity` field beside `world`, `tick` and `system` (design
section 9): the entity's `slot#reuse` inside a per-entity scope, and the empty string outside one. A system
opens the scope through its context (`using var _ = context.LogAbout(cart)`), and the world takes the entity
back off the log before each system and at the tick's end, so no line is about the wrong thing.

### Decision: the "no entity" form of the field (T8, 2026-12-09)
**The question.** goal.md asks that *every* line carry the field, so most lines - a line about the world, a
load's lines, anything written between two ticks - need a form that says "no entity".
**Options, with the bytes each adds to a line** (measured on `diag-load`'s shortest line, `Step reached`,
which is 109 bytes without the field):
- (a) **The empty string**, `,"entity":""`: 12 bytes. The field is a string on every line, so a reader never
  meets two types in one column; it is what a line already does for "no system" (`Log.System = ""` between
  ticks), so the line has one convention and not two; and no entity ID can take that text, because every ID's
  text has a `#` in it (`EntityId.ToString`).
- (b) **JSON `null`**, `,"entity":null`: 14 bytes. `jq 'select(.entity)'` would then pick the lines about an
  entity with no comparison. Against it: the column holds two JSON types, and the OpenTelemetry common
  specification's rule for representations outside OTLP - which a JSON Lines file is - says the opposite,
  "Empty values SHOULD be represented as the empty string", even though it keeps `null` a valid attribute
  value elsewhere and shows `{"session.id": null}` in its own non-OTLP example.
- (c) **Leave the field off a line with no entity**: 0 bytes, but goal.md asks every line to carry it, and a
  reader could not tell a line about no entity from a line written before the field existed.
- (d) **The default ID's own text**, `,"entity":"0#0"`: 15 bytes, and it reads as an entity that exists. Slot
  0 with counter 0 is the one ID no allocator hands out, so only a reader who knows that would see "none".
**Sources:** the OpenTelemetry common specification, read in this session
(https://opentelemetry.io/docs/specs/otel/common/, sections *AnyValue* and *AnyValue representation for
non-OTLP protocols* > *Empty Values*): `null` is a valid attribute value and empty values "MUST be stored and
passed on to processors / exporters", while the non-OTLP representation rule names the empty string. The
repo as it stands: `JsonLinesLog.BeginLine` and `World.Advance`'s `Log.System = ""`, and `EntityId.ToString`.
**Chosen:** (a). A line about an entity costs 3 bytes more than its empty form (`"3#5"` against `""`).
`diag-load` writes 100 lines a tick, so the field costs that scenario 1,200 bytes a tick of stream, and the
measurements below show no cost a tick can tell apart.

### Decision: the shape of the per-entity log scope, and where the field goes in the line (T8, 2026-12-09)
**The question.** goal.md says the field is set and cleared by the world and the system context through an
explicit per-entity scope or log call, never per row of a query loop and never from a string a caller
formatted, so `entity-load`'s 100,000 rows a tick pay nothing for it.
**Options for the scope:**
- (a) **A scope from the system context**: `using var _ = context.LogAbout(cart);` gives a `LoggedEntity`, a
  `readonly ref struct` whose `Dispose` puts back the entity of the scope around it. Entering and leaving is
  one 8-byte field write each; a ref struct cannot be stored in a field or captured, so a system cannot keep
  one past its own run, and a loop that logs nothing never touches the field. Measured: 10,000 lines written
  inside a scope allocate 0 bytes (`Write_WithAnEntitySetAfterWarmUp_AllocatesNothingPerCall`).
- (b) **An entity on every log call** (`logger.Write(level, entity, template, values)`): no scope type, but
  every call site and every declaration the log generator of `m1-determinism-analyzers` writes would gain a
  parameter, a system logging three lines about one entity would pass it three times, and the cost is the same
  field write, just repeated. It also splits the typed call into two shapes for mod authors to choose between.
- (c) **The property on the log, set and cleared by hand** (`log.Entity = cart; ...; log.Entity = default`):
  no new type at all, but an early return or a throw leaves the entity behind, and every line of that system
  after it is then about the wrong entity.
**Options for where the field goes:** after `system` and before `level`, so the four context fields design
section 9 names stay together at the front of every line; or at the end of the line beside `exception`, where
it would be the only context field away from the others and a reader scanning lines by eye would have to look
in two places.
**Sources:** the repo, read in this session: `Zone` (`src/Economicon.Core/Zone.cs`), the profiler's own
`readonly ref struct` scope with a `Dispose` and no `IDisposable`, which (a) follows; `LogValue.WriteTo`, the
pattern `EntityId.WriteTo` now joins; design section 9's field list.
**Chosen:** (a), with the field after `system`. `JsonLinesLog.Entity` stays public and settable because the
world, in another assembly, sets and clears it from outside the scope; the test
`Advance_AfterASystemLeftAnEntityOnTheLog_LeavesTheNextSystemsLineWithNoEntity` pins what the world does when
a system sets it and does not take it back.
**The one place the field is written from:** `JsonLinesLog.BeginLine` (`src/Economicon.Core/JsonLinesLog.cs`),
through `EntityId.WriteTo`, which writes the slot, the `#` and the reuse counter straight into the line
buffer. No caller formats a text, and `EntityId.ToString` is not on the path.

### Existing tests and recorded output this task changed, and why
Every line gained 12 bytes, so every test that pins a whole line or counts a line's bytes changed. No
expectation was loosened, nothing was removed, and no test was renamed, so the task adds no "Notes for
review" line of its own.
- `JsonLinesLogTests`: the `MessageStart` prefix constant and the four exact-line expectations
  (`Write_TemplateWithAnIntegerAndAString_...`, `Write_TickAndSystemSetBetweenLines_...`,
  `Log_WithAnException_...`), and the two line-byte counts (`MarketClearedLineBytes` 109 to 121,
  `WidgetsBuiltLineBytes` 119 to 131) the two allocation tests assert the stream's length with.
- `Economicon.Cli.Tests`: the pinned lines of `DiagCommandTests` (1), `DiagLoadTests` (3), `TestModTests` (1)
  and `WorkshopTests` (1). No `.verified.*` file holds a log line, so no golden file changed.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 24.0s`.
- Acceptance 2 (the field on every line): `JsonLinesLogTests.Write_WithNoEntitySet_CarriesTheEntityFieldEmpty`,
  `..._InsideAnEntityScope_CarriesThatEntityAsItsSlotAndReuse` (`3#5`),
  `..._AfterAnEntityScopeClosed_CarriesTheEntityFieldEmptyAgain`,
  `..._InsideAnEntityScopeWithinAnother_CarriesTheInnerEntityAndThenTheOuterAgain`;
  `WorldLogContextTests.Advance_WithASystemThatLogsInsideAnEntityScope_SetsTheEntityOnThatLineAlone` (the
  line inside the scope, the line after it closed and the next system's line: `3#5`, ``, ``),
  `..._AfterASystemLeftAnEntityOnTheLog_LeavesTheNextSystemsLineWithNoEntity`,
  `Advance_WhenTheTickIsOver_LeavesTheLogWithNoEntity` (a line written between two ticks).
  The generator: `TypedLogMessageTests.WidgetsBuilt_InsideAnEntityScope_CarriesThatEntityAsTheTypedCallDoes`
  (the generated method's line and the typed call's line are the same bytes, both carrying `"entity":"3#5"`).
- Acceptance 3 (0 bytes): `JsonLinesLogTests.Write_WithAnEntitySetAfterWarmUp_AllocatesNothingPerCall`,
  10,000 measured lines inside a scope, 0 bytes, and the stream's length checked against 124 bytes a line.
- Seen failing first: with the field written but never filled, 4 red
  (`Expected string length 3 but was 0`, and the allocation test's `Expected: 1364000`); with the scope's
  `Dispose` putting back the entity it had opened instead of the one around it, 2 red
  (`..._AfterAnEntityScopeClosed_...`, `..._InsideAnEntityScopeWithinAnother_...`); with the world's two
  clears taken out, 2 red (`..._AfterASystemLeftAnEntityOnTheLog_...`, `Advance_WhenTheTickIsOver_...`).
- Acceptance 5 (`diag-load` in budget, baseline not re-recorded). Release, owner's PC (Ryzen 9 9950X3D), with
  other lanes and the owner's games on the machine:
  `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` and the same without `--json`
  twice. `7 scenarios: 7 passed, 0 failed`, exit 0, every scenario at 0 bytes a tick.
  `engine:diag-load`: median 62.2, 60.9 µs and a 99th percentile of 80.1, 66.8, 69.9 µs, maximum 135.3 and
  176.0 µs, 0 hitches, 0 bytes - against the budget of a 200 µs median, a 400 µs 99th percentile and a 2 ms
  maximum, and +2.5 % to +4.7 % on the median against its stored baseline of 59.4 µs, inside the 10 % the
  comparison allows. T7 measured 58.9 to 59.8 µs on the same PC before the field, so the 12 bytes a line cost
  about 2 to 3 µs of a 10,000-tick pass's median at 100 lines a tick. `git diff benchmarks/` is empty: no
  baseline entry changed.
  `engine:schedule-load` (200 systems, so 200 of the world's new per-system clears a tick): median 14.0 µs
  twice, against 13.0 to 13.7 µs in T6 and T7 - inside the noise of a loaded PC, and `ok` against its budget.
- Looked at: `dotnet run -c Release --project src/Economicon.Cli -- diag --runs tmp/t8/runs` and the
  `log.jsonl` it wrote: 1,000 lines, all 1,000 carrying the field, the first reading
  `{"world":1,"tick":0,"system":"diag:system0","entity":"","level":"info","category":"diag.load","message":"Step reached"}`.
  No engine system logs about an entity yet, so a real run's lines all carry the empty form; the set form is
  what the tests above read, and `entity-load` and TestMod (T9, T10) bring the first lines with an entity in
  them.

Notes for review, with reasons:
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: `JsonLinesLog.Entity` and `ForEntity`, and the `LoggedEntity`
  scope - the `entity` log member goal.md's *Owner files this goal may change* names.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `SystemContext.LogAbout`, how a system opens the scope.

Follow-ups noticed (not tasks):
- `JsonLinesLog.Entity` is public and settable, so a host can set an entity without a scope. The world's two
  clears are what keep that from reaching another system's lines; nothing in the repo does it outside the
  test module written for that case.
- A line carries the entity's `slot#reuse` and not its archetype or its components; a reader who wants those
  looks the entity up. Nothing asks for more yet.

## T9 (2026-12-09): `engine:entity-load`, its budget and first baseline, and its report

The engine suite's eighth scenario: 100,000 entities in four archetypes, one system adding the tick's number
to a component of every one of them, one system removing 1,000 and spawning 1,000 a tick through the world's
command buffer, and every store hashed every tick. New in `src/Economicon.Cli`: `EntityLoadModule` (public,
the module a host registers), `EntityLoad` (internal, its work), `Extent` (its sixteen-byte component), and
`EngineSuite.EntityLoadLiveCount` with `StartEntityLoad`, `EntityLoadScenario()` and the budget.

### Decision: how the scenario's spawns and removals pick entities (T9, 2026-12-09)
**The question.** The pass must end at exactly 100,000 live entities, many spawns must land on low reused
slots (the risk T1 measured), and the picking must cost nothing a tick and be the same on every machine.
**Options:**
- (a) **A fixed number per table, half from its lowest tenth; spawns spread over the archetypes in one fixed
  order.** The churn system walks its query, and from each table removes `churn / archetypes` rows: half
  picked evenly over the table's lowest tenth and half evenly over the rest, starting from a row that walks
  on by a prime every tick. It then records the same number of spawns into each of the four archetypes. Every
  table gives up as many rows as it gains, whichever archetype a freed slot came from, so the tables hold
  their size without the code having to know which table of the query is which archetype. This is the shape
  T1 measured (half the removals from the lowest tenth, spawns going to the tables in turn so three in four
  land in a table other than the one whose slot they reuse).
- (b) **Picked by a draw from the engine's random streams** (`RandomSource.ForEntity`), as the spike's driver
  did. It is the same on every machine too, but a draw per pick is work the scenario measures that is not
  entity work, and a run would churn a different set of rows at every size, which makes the world's hash
  harder to read as "this many spawns and removals happened".
- (c) **Remove the lowest rows of each table.** The cheapest to pick, but then every spawn reuses a slot at
  the very front and the merge moves every row of the table every tick, which measures the worst case rather
  than the shape the epic names.
**Sources:** T1's layout record above (the shape and its numbers); `EntityIdAllocator` hands out the most
recently freed slot first (`work/m1-rng-ids/progress.md`, T10); the measurements below.
**Chosen:** (a). A pick is an add and a compare: the step over a band is `band.Length / picks`, at least one
row wide, and the picks span less than the band, so no row is picked twice and the walk is one rotation of
the band. `EntityLoadModule`'s constructor refuses a size that would not spread (the entities must divide by
the four archetypes and be a whole number of fill ticks of the churn; the churn must divide by two bands of
each table; a table's lowest tenth must hold a row for each pick), each with a message naming the numbers.

### Decision: the capacities the scenario's world is built with (T9, 2026-12-09)
**Chosen:** `MaximumLiveEntityIds = 100,000` (the entities and nothing more: the churn system's spawns take
the slots its own removals freed in the same tick, because a system's removals are applied before its spawns,
T4's record), `StartingEntityRows = 25,000` (the rows of each table once the world is filled, so no table
ever grows), `StartingEntityCommands = 1,000` (room for the thousand spawns and thousand removals of a tick,
so no tick grows the buffer), `HashInterval = 1` (the world builder's default: every store hashed every
tick, as `core-load` does), `TimedTickCapacity = 1,001` (the measured ticks, so once the warm-up has rolled
through, the ring holds exactly the ticks the report judges, as `diag-load`'s does) and
`ChecksStoreAccess = false` (as the suite's other worlds: a pass measures the tick players get).
**How the world is filled.** 100 ticks of the churn system spawning 1,000 and removing none, run in the
scenario's own `Start`, so filling is a world's setup and not a tick a pass measures. The system knows a fill
tick by the world's own tick number (under `FillTicks`), so nothing outside the world switches it;
on the first tick the tables are empty, the query yields nothing and no removal is recorded.

### Decision: the warm-up and measured ticks (T9, 2026-12-09)
**Chosen:** 300 warm-up and 1,001 measured, the counts T1's spike used: 300 is three turnovers of the
thousand a tick churns, where the free list and the tables reach the shape a long run holds them in, and the
spike measured a thousand ticks. An odd measured count puts the median on the middle tick rather than the
lower of two, as every other scenario's does. A pass is then about 0.6 s of ticks (1,401 world ticks at
230 µs, plus the fill).

### The Release runs on the owner's PC

Build: `dotnet build -c Release src/Economicon.Cli`. Runs: `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine`
(six times), then the same with `--record` (five times), then
`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`. Owner's PC (Ryzen 9 9950X3D,
Windows 11, x64), Release, other programs running: **recorded under load**, as the epic's 2026-12-09
amendment allows.

| Run | median | 99th percentile | maximum | bytes | live entities |
|---|---|---|---|---|---|
| 1 | 240.0 µs | 281.0 µs | 399.0 µs | 0 | 100,000 |
| 2 | 229.9 | 270.2 | 297.2 | 0 | 100,000 |
| 3 | 229.8 | 272.2 | 302.4 | 0 | 100,000 |
| 4 | 231.4 | 271.5 | 323.9 | 0 | 100,000 |
| 5 | 230.6 | 286.8 | 320.0 | 0 | 100,000 |
| 6 | 230.6 | 283.3 | 321.4 | 0 | 100,000 |
| `--record` 1 to 5 | 232.0, 230.5, 229.8, 230.7, 229.4 | 281.7, 270.5, 269.7, 272.2, 269.3 | 378.2, 309.8, 329.2, 331.4, 305.9 | 0 | 100,000 |

The median is 4.3 times under the owner's provisional 1 ms and the slowest tick 17 times under his 6.9 ms.
The two systems' own medians are 20.4 µs (the update of 100,000 counters) and 23.2 µs (recording the tick's
2,000 commands); the rest of the 231 µs is the apply and the hashes, which belong to no system because the
world applies the buffer between its two runs of systems (T4's record).

**The budget** (`EngineSuite.Budgets.cs`): median 1 ms, 99th percentile 1.3 ms, maximum 6.9 ms. The median
and the slowest tick stay where the owner set them, and the 99th percentile is new. Why the median is not
tightened to 1.9 times the slowest median measured (456 µs), as the other scenarios' budgets are: T1 measured
this same shape - four tables, removals before spawns - at medians of 364 to 515 µs and 99th percentiles of
503 to 522 µs while five lanes and the owner's own programs ran beside it, and a check that only holds on an
idle PC is wrong (`docs/agents/workflow.md`). 1.9 times the slowest median the shape has ever measured is
979 µs, which is the owner's own 1 ms, so his number is the tightening the measurements allow. The 99th
percentile is 2.5 times the worst the shape measured under that load (522 µs), the multiplier every other
budget uses. The maximum keeps the frame: the spike saw maxima of 15 to 31 ms on this PC for this work under
load, in a process that allocates nothing, and the maximum is also what counts a hitch
(`ScenarioMeasurement`), so a maximum drawn from a quiet pass's 399 µs would report hitches that are nothing
of the sort while the owner games beside the run.

**The baseline** is the median of the five `--record` runs: median 230,500 ns, 99th percentile 270,500 ns,
maximum 329,200 ns, one new line in `benchmarks/baselines.jsonl`. `git diff` shows no existing entry changed.

**The verifying run** (`bench engine --json`) exits **0** with all eight scenarios green, `entity-load` at
median 230,900 ns, 99th percentile 272,200 ns, maximum 282,300 ns, 0 bytes, +0.2 % against its own baseline,
and `diag-load` at median 53,000 ns against its stored 59,400 ns baseline (T8's criterion, re-confirmed).
`entity-load`'s entry:

```json
{
  "scenario": "engine:entity-load", "passes": true,
  "medianNanoseconds": 230900, "percentile99Nanoseconds": 272200, "maximumNanoseconds": 282300,
  "hitches": 0, "allocatedBytes": 0,
  "baseline": { "medianNanoseconds": 230500, "percentile99Nanoseconds": 270500, "maximumNanoseconds": 329200 },
  "counts": { "liveEntityCount": 100000 },
  "systems": [
    { "system": "engine:entity-load-update", "phase": "Update",
      "medianNanoseconds": 20400, "percentile99Nanoseconds": 24300, "maximumNanoseconds": 34100 },
    { "system": "engine:entity-load-churn", "phase": "PostUpdate",
      "medianNanoseconds": 23200, "percentile99Nanoseconds": 26000, "maximumNanoseconds": 27300 }
  ],
  "finalStateHash": "0x25EA0409B861474E",
  "storeHashes": [
    { "store": "engine:entity-ids", "hash": "0x456A451B32238846" },
    { "store": "engine:entity-load-counter", "hash": "0x9F440DBD9675B3BE" },
    { "store": "engine:entity-load-extent", "hash": "0xEAEEB8908E112FF8" },
    { "store": "engine:entity-load-weight", "hash": "0xD96EA9DF0D7449D2" }
  ]
}
```

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 28.4s` (build, fast tests, guard scan).
- Acceptance 1 (the scenario in `EngineSuite`, its shape, the record of how it picks and what it is built
  with): the three decisions above; `Scenarios_TheEnginesSuite_HoldEntityLoadAt100000EntitiesAndItsMeasuredBudget`.
- Acceptance 2 (a fast test of the same shape at a smaller size, 0 bytes; `EngineSuiteTests` cover the
  scenario): `EntityLoadTests` at 1,000 entities churning 40 a tick -
  `Advance_TheLoadsFillTicks_FillTheWorldWithTheEntitiesItChurns`,
  `Advance_ATickAfterTheFill_ChurnsTheEntityIds_AndLeavesTheWorldTheSizeItChurnsAt` (the live count holds and
  the entity-ID store's hash moves, so the tick both removed and spawned),
  `Advance_TheFillAndThreeChurnedTicks_LeaveTheWorldAtOneHashOnEveryMachine` (the world's whole state pinned
  to `0xE1C471D0D68F15D8`, which CI holds on the three machines), `Advance_AfterWarmUp_AllocatesNothing`
  (`Allocation.Measure`, 0 bytes over four ticks of spawns, removals, updates and hashes). Those worlds are
  built with the store access check **on**, the world builder's default, so they also show the two systems
  declare everything their spawns, removals and writes touch (T7).
- Acceptance 3 (the report): `BenchJson_TheEnginesSuite_CarriesEntityLoadsSystemsItsStateHashesAndItsLiveEntityCount`
  (the two systems in run order with each one's three times, the final state hash, the component stores, and
  `counts.liveEntityCount` of 100,000) and
  `Bench_TheEnginesSuite_RunsEveryTickOfEntityLoad_AndReportsItWithNoByteAllocated` (the text report's
  `counted liveEntityCount 100000` and 0 bytes), both `[Category("Slow")]`, both run above:
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~EntityLoad"`, 8 passed.
- Acceptance 4 (the Release run, the budget, the first baseline): the section above.
- Looked at, not only tested: the `--json` report quoted above and the text report's `entity-load` lines -
  the two systems with their phases, the four store hashes, the live count, and `0 bytes`.

### CI on the pushed commit
- `8bbbfec`, run https://github.com/TrentonGoins/economicon/actions/runs/48444319520: **green on all five
  jobs** - check (ubuntu-latest), check (windows-latest), check (macos-latest), native-aot and
  compare-trails. The same code as `e9800c9` below, so the macOS red there was the runner: this run's macOS
  test step took 398.2 s against that one's 509.1 s. The three machines also hold the world hash this task
  pinned (`EntityLoadTests`, `0xE1C471D0D68F15D8`) and the native-aot job publishes the scenario's code with
  trim and AOT warnings as errors.
- `e9800c9`, run https://github.com/TrentonGoins/economicon/actions/runs/48440851352: **native-aot green**,
  **check (ubuntu-latest) green**, **check (windows-latest) green**, check (macos-latest) **red** and
  `compare-trails` red after it (that job needs all four trail files and three arrived).
- The macOS job's red is not this task's: `HashTrail_WrittenByTwoProcesses_IsTheSameBytes`
  (`Economicon.Quality.Tests`) failed with `System.TimeoutException: dotnet ... econ.dll hash-trail engine
  --out ... was stopped after 00:00:30`. `econ hash-trail engine` writes the five sections of `EngineTrail`
  (`fixed64`, `dmath`, `rng-draws`, `id-keys`, `entity-ids`), none of which this task touches, and the
  scenario's code is not in that path. The whole job was slow: its test step took 509.1 s against 324.6 s on
  the green run 40 minutes earlier (`48432287691`, same test, same machine kind), so the hosted runner was
  about 1.6 times slower than the one that passed, where that command is 2.3 s of work on the owner's PC and
  the test gives a child process 30 s. The three passes of `entity-load` this task adds to a Release test run
  are about 1 s of work on the owner's PC (1,401 ticks each at 231 µs), which cannot account for 185 s.
- The commit after it was pushed for the next run, which is the green one above.

### The existing test this task changed, and why
`Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` runs the whole suite against
baselines of nothing that it records itself, one per scenario, so the eighth scenario needed its line too; CI
caught it (the verb exits 1 when a scenario has no baseline for the machine), where the fast check does not
run it. The test's shape and what it asserts are unchanged.

### Why the JSON and the public surface changed, one line each
- **`src/Economicon.Cli`'s new public types** (`EntityLoadModule`, `Extent`, `EngineSuite.EntityLoadLiveCount`):
  the suite and its tests build and read the scenario's world, and `Economicon.Cli` has no declared public API
  file - it is a program, not a shipped assembly - so `HashLoad` and `EntityIdsLoad` are public for the same
  reason.
- **No JSON field is new**: the entry reports through the fields world scenarios already have (`systems`,
  `storeHashes`, `finalStateHash`) and one count under the scenario's own name (`counts.liveEntityCount`),
  which is the path `hash-load` already uses. No golden file changed; there is none for the bench report.
- **`EngineSuite.Scenarios()`** gained two one-line calls and lost two scenario bodies (`HashLoadScenario()`,
  `EntityLoadScenario()`): with eight scenarios the method was past the 50 lines the build allows.

Follow-ups noticed (not tasks):
- The world's hash is pinned at the test's 1,000-entity size, not at the scenario's 100,000: a pass of the
  scenario reports its final hash, and nothing compares it between machines. `m1-acceptance`'s `core-load`
  is where a cross-machine hash of a world this size belongs.
- The tick's time is above the sum of its systems' by about 190 µs, which is the apply and the hashes. The
  report shows neither as a line of its own; a reader subtracts. If that ever matters, the apply could be a
  step with an ID of its own (T4's record, option (c)).

## T10 (2026-12-09): a mod's own entities, the merge of main, and the gates

The stand-in mod now has entities of its own. New in `testmods/TestMod`: `Order` (its component: the widgets
an order asks for and the tick it was placed on, two whole numbers with no padding), `Workbench` (the
component, the archetype and the query it registers, and the tick that places and takes off orders), and
`OrdersModule` (what a host registers: the module `testmod:workbench`, the component `testmod:order` and the
system `testmod:orders` in `Update`, declaring the component it writes). `WorkbenchTests` in
`Economicon.Cli.Tests` is the test of it. No engine file names the mod.

Everything the mod uses is the public API of `Economicon.Core` and `Economicon.Sim`: `ModuleBuilder`'s
`AddComponent`, `AddArchetype` and `AddQuery`, `SystemContext`'s `Spawn`, `Remove` and the `NewEntity` it
hands back, `Component<T>`'s `Read` over `EntityRows`, and `SystemDeclaration.Writes`. No `InternalsVisibleTo`
reaches TestMod, and nothing in the mod names an internal type: the project references the two engine
assemblies and nothing else.

### Decision: what the mod's entities are, and how its test shows the applied order (T10, 2026-12-09)
**The question.** The goal asks for a mod component and a mod system that spawns and removes through the
command buffer, with a test that shows the values, the applied order *seen in the entity IDs*, and the
component in the hash trail. What the mod should hold, and which test shape proves the order, is the choice.
**Options:**
- (a) **A bench of orders that each live a fixed number of ticks, with the removals recorded in descending
  entity ID order.** Each tick places three orders and takes off the three placed two ticks ago. The system
  walks its query's rows from the last back, so it records the removals in descending entity ID order, which
  is the order the world must *not* apply them in. The world applies a tick's removals in ascending order
  (T5), so the highest slot is freed last; the allocator hands out the most recently freed slot first
  (`work/m1-rng-ids/progress.md`, T10), so the first order placed in that tick lands on the highest freed
  slot. The test reads the three new orders at `2#3`, `1#3`, `0#3` and finds the tick's first, second and
  third order there. Had the world applied the removals as recorded, slot 0 would be freed last and the first
  order would be at `0#3`: the test fails on exactly that.
- (b) **Spawn and remove without an order the test can read back** (for example remove every order each tick,
  or spawn into a fresh slot every time): fewer moving parts, but then the test shows only that the entities
  came and went, not that the world sorted the mod's commands. The goal names the sorted order as what the
  test has to show, and this is the one shape where a mod can see it: the IDs its next spawns are handed.
- (c) **Let the mod's system read the allocator's free list** to assert the order directly: there is no public
  way to, and a mod should not need one. The IDs it is handed are the mod-visible evidence.
**Sources and evidence:** the allocator's LIFO reuse (`src/Economicon.Core/EntityIdAllocator.cs`,
`Allocate` and `Remove`); the apply order and that a system's removals are applied before its spawns
(progress.md, T4 and T5); the run below, where the predicted IDs and values matched on the first green.
**Chosen:** (a). The mod is a workbench of orders because the stand-in mod already builds and prices widgets
(`Workshop`, `WidgetPricing`) and keeps a stockroom (`StockroomModule`), so an order is the same world's
vocabulary and nothing new is invented for it.

### The merge of `origin/main`
The branch was 150 commits behind (`m2-field-images`, `m2-binary-format`, `m3-content-packs` and more landed
while this goal ran). `git merge origin/main` conflicted in eight files; every one was two lanes adding
beside each other, and every resolution keeps both sides:

- `benchmarks/baselines.jsonl`, `src/Economicon.Core/PublicAPI.Unshipped.txt`,
  `src/Economicon.Sim/PublicAPI.Unshipped.txt`, `src/Economicon.Sim/Economicon.Sim.csproj`,
  `src/Economicon.Cli/EngineSuite.Budgets.cs`: both lanes' lines, in order.
- `src/Economicon.Sim/ModuleBuilder.cs`: main's grid-shape overload of `AddTableStore` and this goal's
  `AddComponent`, `AddArchetype` and `AddQuery`, both kept.
- `src/Economicon.Cli/EngineSuite.cs` and `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: both lanes
  appended scenarios and both indexed `Scenarios()[7]`. **`entity-load` moved to the end of the suite's
  order** (index 10 of 11) so `field-image`, `serialize-load` and `pack-order` keep the places main's own
  tests read them at, and its tests now find it by name through an `EntityLoadOf(engine)` helper, as main's
  two newest scenarios' tests already do. The suite's order is a list of names in one test; nothing else
  depends on it.

`EngineSuite.cs` came out of the merge at 458 lines against the build's 400, so the scenario's own parts
(`EntityLoadLiveCountName`, the pass's sampler and world, `EntityLoadLiveCount`, `EntityLoadScenario`,
`EntityLoadCounts` and `StartEntityLoad`) moved into **`src/Economicon.Cli/EngineSuite.EntityLoad.cs`**, a
partial of the same shape as `EngineSuite.PackOrder.cs`, which main added for the same reason.
`EngineSuite.cs` is 390 lines again. No behavior moved with them.

### Two tests from main this task changed, and why
Both are main's tests of worlds whose modules register no store. This goal (T6) gives every world its own
store of its entity IDs, so such a world's state is that one store's hash and not the hash of no bytes:

- `EngineSuiteTests.Scenarios_ThatRunAWorld_GiveItsStateHashesOnceATickHasRun` (diag-load, schedule-load):
  expects `NoEntities.FinalStateHashOfAWorldWithNoOtherStore` and the one store `engine:entity-ids`, through
  the constants T6 already put in `NoEntities` for the Cli tests.
- `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_AndReportsEverySystemWithNoByteAllocated`:
  the report's line is now `final state hash 0x...AB88, stores 1`.

Neither test's shape or subject changed, and neither was loosened. `Scenarios_TheOtherNine_CountNothing`
(main's name for the test this goal had as `Scenarios_TheOtherSix_CountNothing`) now excludes `entity-load`
beside `hash-load` by name and asserts the count of what is left, so the nine in its name stays true as
scenarios are added.

### Evidence
- Acceptance 1 and 2 (the mod's component and system through the public API, and the test of its values, the
  applied order and the trail): `WorkbenchTests` -
  `World_OfTheModsWorkbench_HoldsTheOrdersItPlaced_UnderTheEntityIdsTheWorldHandedThem` (six orders of two
  ticks, each read back by the ID the world handed it),
  `World_OfTheModsWorkbench_WhenItsOrdersFinish_PlacesTheNewOnesOnTheSlotsItFreedInAscendingOrder` (the
  finished IDs dead, the bench's size held, and the tick's orders on `2#3`, `1#3`, `0#3` in placing order),
  `World_OfTheModsWorkbench_RecordsTheModsComponentInItsHashTrailUnderItsIdAtEveryTick`, and
  `Advance_OfAWorldWithTheModsWorkbench_AfterWarmUp_AllocatesNothing` (`Allocation.Measure`, 0 bytes over
  1,000 ticks of spawns, removals and hashes). The world is built with the store access check on, the world
  builder's default, so the mod's system is held to the component it declared like any engine system.
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~Workbench"`: 4 passed.
- Acceptance 3 (no engine file names the mod): `EngineSourcesNameNoModTests`,
  `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~EngineSourcesNameNoMod"`: 2 passed.
- Acceptance 4 (the merge, the analyzers, the sibling repo):
  - `pwsh -NoProfile -File scripts/check.ps1 -Full` here: `[ok] build 5.1s`, `[ok] tests (all) 172.6s`,
    `[ok] guard scan 2.5s`, **`GREEN in 180.3s`**.
  - The six determinism analyzers are on `main` and apply to every project but the analyzer ones
    (`quality/Economicon.props`, line 102). `TestMod.csproj` is `<EconomiconSimTier>L</EconomiconSimTier>`,
    so `Economicon.Sim` and the mod build under all of them with warnings as errors and **no suppression**:
    this task added no `#pragma`, no `[SuppressMessage]` and no analyzer setting.
  - `../tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before and after. With the
    environment variable `EngineRoot` set to this worktree's path with its trailing slash and the working
    directory in that repo, `pwsh -NoProfile -File scripts/check.ps1 -Full`: `[ok] build 7.7s`,
    `[ok] tests (all) 2.2s`, `[ok] guard scan 0.2s`, **`GREEN in 10.1s`**. Its one project references
    `$(EngineRoot)src/Economicon.Core/Economicon.Core.csproj`, so that gate compiled against this worktree.
    No file in that repo changed.
- Looked at, not only tested: `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`
  after the merge, **exit 0**, all eleven scenarios green, `engine:entity-load` at median 238.2 µs, 99th
  percentile 310.7 µs, maximum 401.3 µs, **0 bytes**, `counts.liveEntityCount` 100,000, its two systems in
  run order, and the same final state hash T9 recorded, `0x25EA0409B861474E`, against its unchanged baseline
  (+3.3 % on the median, measured while other lanes ran). The merge changed nothing the entity work does.

**The full gate's time, before and after the goal** (this PC, other lanes and the owner's programs running
both times, so each number carries that load):

| | build | tests (all) | total |
|---|---|---|---|
| `main` at `da72a07` (a detached worktree under git-ignored `tmp/`, first run) | 28.4s | 171.0s | `GREEN in 200.1s` |
| `main` at `da72a07`, second run (warm) | 4.8s | 187.0s | `GREEN in 192.6s` |
| this branch at `713ad24` (warm) | 5.1s | 172.6s | `GREEN in 180.3s` |

Read it as: **this goal adds no measurable gate time.** Its own slow tests are three passes of `entity-load`
at 1,000 entities and one of the suite's scenario, about a second of work on this PC; the spread between two
runs of the same commit on `main` (192.6 s and 200.1 s) is larger than the difference between `main` and this
branch. The fast gate here is `GREEN in 34.5s` (build 23.1 s on a cold build, tests 9.0 s, guard scan 2.5 s).

### Notes for review this goal added, with a reason for each
The fast check lists five, all from earlier tasks and all already reasoned above in their own entries; they
are gathered here for the adversary:

- `src/Economicon.Core/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt` **changed
  (the declared public API)**: every public member this goal adds is declared there, which goal.md grants
  under *Owner files this goal may change* - the component, archetype, query and command buffer types (T2 to
  T5), `EntityIdAllocator`'s two readers and the `entity` log members (T6, T8).
- `Advance_OfAWorldWithNoStores_LeavesTheTrailEmpty`, `FinalStateHash_OfAWorldWithNoStores_IsTheHashOfNoBytes`
  and `Of_AWorldWithNoStores_GivesItsFinalStateHashAndNoStoreHash` **removed or renamed**: T6 renamed all
  three because a world now always has one store, its entity IDs, so "no stores" is a state no world can be
  in; each kept its subject and its assertions (progress.md, T6, "The existing tests this task rewrote").
  The two tests from main this task changed are not notes: neither was removed nor renamed.

Follow-ups noticed (not tasks):
- The mod's entities are not reachable from `econ`: `bench` runs the engine suite alone, and TestMod's own
  scenarios are run by `Economicon.Cli.Tests` in-process until the mod loader exists (M6). A mod's world is
  inspectable through the public API, which is what the tests use, but nothing a mod registers appears in a
  CLI report yet. M2's state queries and `econ inspect` are where that belongs.
- `Workbench` reads its orders' `PlacedOnTick` to find the finished ones, which is a scan of the bench a
  tick. At the three-orders-a-tick size of the stand-in mod that is nothing; a mod that wanted this at scale
  would keep its own index. Nothing in the repo needs one.

### CI on the pushed commit
- `9a18338`, run https://github.com/TrentonGoins/economicon/actions/runs/48450502714: **green on all five
  jobs** - check (ubuntu-latest), check (windows-latest), check (macos-latest), native-aot and
  compare-trails. The same for `713ad24` (the merge and its test changes), run
  https://github.com/TrentonGoins/economicon/actions/runs/48448900987, and for `89e4e4b` (the mod's
  entities), run https://github.com/TrentonGoins/economicon/actions/runs/48446683693.
- `66728da`, run https://github.com/TrentonGoins/economicon/actions/runs/48445785416, was red before the
  merge and is not this goal's: a docs-only commit whose Windows job failed on
  `Of_TheSameCommitTwice_ReusesTheBuildWithoutBuildingAgain` (`Economicon.Cli.Tests`), which asks a reused
  build to take under a quarter of a build and measured 4.94 s against 4.16 s on the hosted runner. The two
  runs after it hold the same code plus this task's, on the same job, green.

## Adversary round 1 (finish, 2026-12-10)

**Verdict: SHIP.** No findings. The agent could not break a *Done when* item, could not make two runs or two
worlds diverge, could not find an input the goal's own use reaches that the code gets wrong, and found no
crossed guardrail. It worked in its own throwaway worktree at `5a687ec` and changed nothing on this branch.

What it verified, with its own evidence:

- `check.ps1 -Full` **GREEN in 312.0s** in its worktree (build 44.9 s, tests 264.1 s, guard scan 2.9 s), with
  the same five "Notes for review" lines, each reasoned above. CI on the branch head `5a687ec`, run
  https://github.com/TrentonGoins/economicon/actions/runs/48452318627: green on all five jobs
  (`check` on windows, ubuntu and macos, `native-aot`, `compare-trails`).
- **The budget holds.** Three Release runs of `econ bench engine --json`. Run 1, taken straight after its own
  full gate with a game, qemu and other lanes on the box, missed `entity-load`'s maximum (10.62 ms against
  6.9 ms) and `diag-load`'s p99 and maximum - exactly the case goal.md *Performance* re-measures. Runs 2 and 3,
  quieter, **exit 0 for the whole suite**: `entity-load` median 236.5 / 249.8 µs (budget 1 ms), p99 338.3 /
  452.5 µs (budget 1.3 ms), maximum 358.8 / 2734.5 µs (budget 6.9 ms), **0 bytes**; `diag-load` median 52.9 µs,
  **-10.9 % against its unchanged stored baseline**. `benchmarks/baselines.jsonl` is a one-line addition.
- **Determinism.** `engine:entity-load`'s `finalStateHash` was `0x25EA0409B861474E` in all three runs, the value
  T9 recorded; `PinnedTrailTests` (120 ticks, `0xD1683802DBC224C4`) green on all three OS jobs.
- **Mutation testing**, 9 mutations with its own probes removed: 7 killed (reversed table-order comparator,
  wrong block-alignment zeros, free slots left out of the IDs' hash, unguarded duplicate removal,
  `MarkWritten` dropped from the merge, forward-shift runs reversed, staged rows not cleared, entity IDs left
  out of the component hash, `Log.Entity` not cleared). The 2 survivors are provably equivalent (follow-up 1
  below).
- **Scale**, its own Release probe at 300 warm-up + 301 measured ticks: 100,000 / 1,000 churn median 265.4 µs;
  400,000 / 4,000 median 1429.7 µs; 1,000,000 / 10,000 median 6837.6 µs; 100,000 / 10,000 churn median
  1252.7 µs - **0 bytes at every size**. Cost tracks world size (every store hashed every tick), not churn,
  which is what T1's record predicts.
- **Probes that held**: two systems in two phases churning at random for 200 ticks over 5 seeds with the access
  check on and capacities of 2 and 1, against a plain model beside the world (every table strictly ascending by
  `EntityId`, every value on its own entity, rows always equal to `LiveCount`) - this reaches the case the
  committed batch tests do not, an earlier system's spawns taking their IDs before a later system's removals
  free theirs; starting capacities of 0; a query with no components; a component no archetype has; two worlds
  advanced tick by tick giving one hash; and a full pass as a mod from `Economicon.Cli.Tests` (which has no
  `InternalsVisibleTo` for `Economicon.Sim`): its own component, archetype, query and system over 12 ticks, in
  the trail under its own ID, with the duplicate ID, the padded type and the undeclared spawn each refused by
  name.

**Disagreements: none.** Everything it raised is a follow-up or a risk the goal's own use does not reach; none
of it is a goal gap, and nothing was added to plan.json.

Follow-ups the review found (not tasks, listed for the owner in the summary):

- Two of the nine mutations survive because the code is insensitive to them, not because the tests are weak.
  (a) `ArchetypeTable.TurnSlotsIntoTheRowsTheyGoBefore`'s `<` against `<=`: the two differ only when a row
  carries the spawn's own slot, which only a removal of the same batch can produce, and the extra index is
  cancelled by that removal in `RowMerge.Plan`. (b) Swapping the two loops of `EntityTables.Apply` passes
  too: the comment there says a spawn "would overwrite where that entity's row is", but `ArchetypeTable.Spawn`
  never writes `_locations`, so that hazard does not exist today. If staging is ever made to touch
  `_locations`, nothing in the suite would protect the ordering - worth a test at that point.
- A mod cannot reach another module's component: there is no `World.GetComponent(id)` and `World.GetStore(id)`
  gives only `IStateStore`. Symmetric with what an engine module can do (both need the registering module to
  hand the object over) and outside this goal's moddability item, but it is the first friction M3 content and
  any "a mod patches the base game's entities" work will hit. Already noted under T2.
- `EntityIdStore.FreeSlots()` allocates its `int[]` the first time the allocator has a free slot at hash time.
  `entity-load` never reaches it (removals and spawns balance inside one apply, so free is 0 at every hash), so
  that one-off is outside every 0-byte test; a world that keeps free slots pays it once as the slot count grows.
- In the quiet run 2, `entity-load`'s p99 was +25.1 % against its own baseline, just over the 25 % tolerance
  (information only; the run exits 0). The baseline was recorded under load, as the epic's amendment allows, so
  `--against` on this scenario will be noisy until it is re-recorded on a quiet PC.

Risks it could not prove harmful today, carried to the summary:

- **The IDs' store can go stale if a host or a mod uses `World.Entities` directly.** `EntityIdStore` only
  learns it was written from `EntityCommands.Apply`, which returns early when no command was recorded. Its
  probe: two worlds from a module that never spawns, one with `Entities.Allocate()` called five times between
  ticks, both reporting `0x65D9154588B2176A` after the next tick - 0 live against 5 live IDs, one hash. Both
  `EntityIdAllocator.Allocate`/`Remove` and `World.Entities` are public; nothing in `src/` or `testmods/`
  calls them on a world's allocator, so the goal's own use never reaches it, and the fix is one line (mark the
  store written from the allocator, or hash it unconditionally). This is T6's own follow-up, now with a probe
  behind it; it is the one worth doing first.
- **A tick that spawns past `MaximumLiveEntityIds` fails half-applied**: `_ids.Remove` has already run for the
  removals sorted before the failing spawn and `_tables.Apply` never runs, leaving orphan rows no `Remove` can
  reach and `LiveCount` unequal to the rows. T4 and T5 list it; nothing in the repo reaches the cap, but a game
  that hits its own entity cap would.
- **Hashing every store every tick makes the tick scale with world size**: 6.8 ms median at 1,000,000 entities,
  p99 35.8 ms. `core-load` is 100,000, so nothing planned trips it; a larger world wants a hash cadence (the
  world already has `HashInterval`), not a layout change.
