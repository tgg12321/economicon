# Progress

## 2026-12-16 — Planned 8 tasks

Planned `econ diff`, the desync demo, `econ bisect` and the budget as 8 tasks in the order goal.md's
*Approach* gives: the diff call with its decision record (T1), the verb with paging, `--json` and exit codes
(T2), the demo module and its three scenario files (T3), the diff budget in `econ bench` with its first
baseline and the TestMod diff proof (T4), bisect (T5), its edges, refusals and snapshots at the split (T6),
the whole demo through the binary's entry point (T7), and the bisect count with the TestMod bisect proof (T8).

**No task is blocked.** goal.md marks the bisect items **[waits: `m2-replays`]**, but that work is already on
`main`: `src/Economicon.Persistence/Replay.cs`, `ReplayedRun.cs`, `ReplayWorldHost.cs` and the `replay` verb
are in this worktree's history, and `work/m2-replays/plan.json` has every task passing. `ReplayedRun.PlayTo`
is resumable and the playback world hashes every store every tick, which is exactly what bisect walks, so
*Approach* step 0's blocking rule is satisfied and the waits items keep their planned order without a
`blocked_by`.

**Risks placed in the tasks that answer them.** Stepping two replays together is T5's first acceptance
criterion (a decision record, with any small public extension to the replay API named and reasoned). The diff
budget is T4, measured on the owner's PC with its own baseline. The demo's exactness is T3's last criterion:
the hash trails must differ from tick 537 on and not before, which fails if nothing reads the changed value.
The tick numbering convention is pinned by T3's hash-trail test and T7's end-to-end test.

Where tasks must touch owner-open files, the task says so: `PublicAPI.Unshipped.txt` (T1, T5),
`.verified.*` goldens for `econ diff --json`, `econ bisect --json` and `econ help --json` (T2, T5),
`benchmarks/baselines.jsonl` (T4, one new baseline line). No task needs a process file.

### Follow-ups
- None yet.

## 2026-12-16 — T1 passes: two snapshots compared, exact on small worlds

`SavedWorldStateDiff.Between` in Economicon.Persistence takes two snapshot streams with the bounded reader's
limits, two caller-built worlds and a page, and lists every difference naming the store, the row or the
entity, the field and both values through `StoredValue`, the printer the scenario report already uses. The
walk itself is `WorldStateDiff.Between` in Economicon.Sim, because field-level comparison needs
`StoredFields`, `Component.Holds`, `EntityIdStore` and the `EntityId(slot, reuse)` constructor, all internal
to Sim; Persistence holds the snapshot reading and the store matching, exactly as `SavedWorldStateJson` sits
in front of `WorldStateJson`. `StateDifferences` collects the list on a `StatePage` and counts every
difference, so T2's paging has its total.

Stores are matched by `pack:name` through each snapshot's ID table in one merge loop over the two ordinal
store-ID lists, so a store only one snapshot holds is listed as such without a second pass.

### Decision: How two snapshots are compared (T1, 2026-12-16)
**Options:**
- (a) **Restore both snapshots into worlds built from the same modules and walk the stores** (chosen).
  `SavedWorld.RestoreInto` already refuses a world that is not of its snapshot's stores, row counts and
  column types before it changes anything, so each world is validated against its own snapshot and the two
  worlds may still differ from each other — which is the whole point of a diff. Walking live stores is what
  gives a row, an entity and a field name per difference, and the values print through the one `StoredValue`
  printer the state query and the scenario report use.
- (b) **Compare each store's bytes straight out of the snapshot chunks**, with no world at all. Cheapest and
  needs no modules, but a byte offset is not a row, a column or a field: the component byte form is header,
  then per archetype table a row count, the entity ids in row order and then the values, so two worlds with
  equal per-entity values differ in bytes whenever the rows are ordered differently, and a real difference
  cannot be named beyond "these stores differ". The goal's own *Done when* asks for the store, the row or
  entity, the field and both values, which this cannot give.
- The byte form is still used, but only as a skip: a store whose two `StoreBytesAt` spans are `SequenceEqual`
  is skipped without walking it. `SequenceEqual` is exact, vectorized, allocation-free and side-effect-free.
  Store **hashes** were rejected for the skip: `TableStore.Hash()` and `Component.Hash()` mutate the store
  (`HashCount`, clearing `WrittenSinceItsLastHash`), so hashing to compare would change the state being
  compared. Byte equality is one-sided — equal bytes mean equal state, unequal bytes may still be equal
  state — which is what a skip needs.

**Sources:** `work/m2-queries-watches/progress.md:596-606` and `:633-637` (the same build-and-restore choice
for the snapshot state query, measured there at **71 to 92 ms of its 100 ms budget** at 32 MB of stores, nine
tenths of it the reader decompressing the whole file; the hybrid that decompresses only the chunks a query
needs was rejected because the reader has no such seam); `src/Economicon.Sim/Component.cs:122-188` (the
component byte form and `Holds`); `src/Economicon.Sim/EntityIdStore.cs:1-80`; `src/Economicon.Sim/World.Restore.cs`.

**Chosen:** (a), with the byte-equality skip. Two snapshot reads are the diff's floor, so the measured
71–92 ms per read puts a 32 MB pair at roughly 140 to 180 ms against T1's 10 s budget — two orders of margin,
and the skip keeps the walk off every store that did not change, which in a bisect is nearly all of them.
Deterministic by construction: ordinal store order, slot order for entities, row and column order for tables,
no hashing and no dictionary iteration. T4 measures the budget for real.

### What the diff names
An entity that only one world holds is named in **both** stores that genuinely differ: `engine:entity-ids`
(existence, read from the two allocators' reuse counters) and each component that holds it. Entities are
walked by slot rather than by table row, because two worlds that parted ways put the same entity in different
rows; a slot's reuse counter is odd exactly while that entity is alive, so the two counter arrays name every
entity only one world holds whatever components it is made of. Recorded as assumption A4.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 52.5s** (build 29.7s, tests (fast) 20.9s, guard scan 1.9s).
- `dotnet test tests/Economicon.Persistence.Tests --filter "FullyQualifiedName~SnapshotDiffTests"`:
  **Passed 8, Failed 0, 117 ms**. The eight: two snapshots of the same world list nothing; a store only one
  snapshot holds is listed as only in it; a table store holding another number names that row and column; a
  table store with fewer rows and one with another column type are listed as held in another form; a component
  holding another number names that entity and field; a world that spawned another entity and one that removed
  an entity name that entity as only in the one that has it.
- Looked at it, not only the tests: wrote the two snapshots to disk (`plain.snapshot` 602 bytes,
  `retonned.snapshot` 603 bytes), ran the public call over the two files and got
  `a:tons entity 0#1 field 0: 10 and 99`, then ran the same snapshot state query path `econ inspect` uses
  (`SavedWorldStateJson.WriteFrom`, query `a:tons/0#1/0`) over each file: `"value":10` and `"value":99`. The
  diff names the field the state query shows changed. `econ diff` itself is T2; the CLI's own module catalog
  cannot build the test module, so the look went through the same code the verb will call.

### Notes for review
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: declares the diff's Sim surface
  (`StateDifference`, `StateDifferenceSide`, `StateDifferences`, `WorldStateDiff`), as T1 planned.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed: declares `SavedWorldStateDiff.Between`, the
  public call T1's acceptance criterion asks for.

### Follow-ups
- `TheSameSequenceOfRequests_SentToTwoServes_LeavesBothWorldsAtTheSameStateHash`
  (`tests/Economicon.Cli.Tests/ServeCommandTests.cs:490`) took 4.4 s against the fast tier's 3 s limit during
  one run while the machine was busy, and 177 ms on its own. It starts three `econ serve` child processes, so
  it is a fast test whose cost is not its own work; worth moving to the slow tier or cutting to one process.
- Paging tests for `StateDifferences` (including its refusal of an index past the page) belong to T2's
  bounded-listing criterion, which is where the page size and the `--json` shape are decided.
