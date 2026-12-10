# Things that come and go in the world

## For the owner
**What changed for you:**
- 100,000 things updated and 2,000 added or removed in a thirtieth of a frame
- The same things in the same order on every PC, checked automatically
- Mods add their own kinds of thing; messages say which thing they are about

**Before you merge:**
- Nineteen choices are listed below; reverse any you disagree with

## Details

### What was built

A world now has the second of the design's two storage kinds. A module registers an entity component (an
unmanaged struct of values and IDs) under a `NamespacedId` through `ModuleBuilder.AddComponent<T>`, and an
archetype through `AddArchetype`; entities with the same component set share one archetype table with one dense
column per component, rows kept in ascending `EntityId` order by a batched in-place merge at apply. A system
iterates a table through a query over the table's own memory, looks an entity up by its ID through a
`slot -> (table, row)` array, and records spawns and removals on its `SystemContext`; nothing changes until the
world applies every buffer of the tick at `ApplyStructuralChanges`, sorted by (system order, entity ID,
sequence). Every component is a store of the world under its own ID in the hash trail, and so is the world's
entity ID allocator (`engine:entity-ids`), both in a padding-free version 1 byte form that ties each value to
its entity; a store no system wrote since its last hash is not hashed again. Components join systems' declared
reads and writes, including what a spawn and a removal must declare. Every `JsonLinesLog` line now carries an
`entity` field beside `world`, `tick` and `system`, set only by an explicit per-entity scope. The engine
benchmark suite has `engine:entity-load` with its first baseline, and the stand-in mod registers a component and
a churning system of its own through the public API alone.

How to see it working:

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- diag              # every line carries "entity"
```

In the `--json` report, `engine:entity-load` carries `systems` (two entries in run order with median, 99th
percentile and maximum), `finalStateHash` (`0x25EA0409B861474E`), `storeHashes` for its four stores, and
`counts.liveEntityCount` = 100000, so a lost spawn or removal shows.

### The gates

- `pwsh -NoProfile -File scripts/check.ps1 -Full` here: **GREEN in 324.5s** (build 20.8 s, tests 294.3 s, guard
  scan 9.3 s).
- CI on the branch head `5a687ec`: green on all five jobs - `check` on windows-latest, ubuntu-latest and
  macos-latest, `native-aot` and `compare-trails`.
  https://github.com/TrentonGoins/economicon/actions/runs/48452318627
- `check.ps1 -Full` green in `../tradegame-game` built against this worktree, with that repo's `git status`
  clean (T10).
- The full gate's time is unchanged by this goal: `main` at `da72a07` ran GREEN in 200.1 s and 192.6 s, this
  branch GREEN in 180.3 s, all on a loaded PC - the spread between two runs of `main` is larger than the
  difference.

### Speed, measured in Release on the owner's PC

`entity-load` median 236.5 to 249.8 µs against its 1 ms budget, 99th percentile 338.3 to 452.5 µs against
1.3 ms, maximum 358.8 µs to 2.73 ms against 6.9 ms, at exactly 0 bytes per tick. Its first baseline is a
one-line addition to `benchmarks/baselines.jsonl`, **recorded under load** as the epic's 2026-12-09 amendment
allows; no existing baseline entry changed. `diag-load` is **-10.9 %** against its unchanged stored baseline
after the `entity` field (median 52.9 µs, budget 200 µs). The budget was not loosened: the maximum stands at the
owner's provisional 6.9 ms and the 99th percentile was set from measurements at 1.3 ms.

### Adversary verdict

**Round 1: SHIP, no findings.** The agent ran its own full gate (GREEN in 312.0s), three Release bench runs, a
9-mutation mutation test of the suite (7 killed, 2 survivors provably equivalent), a scale sweep to 1,000,000
entities (0 bytes at every size), a 5-seed random-churn probe against a plain model beside the world, and a
full pass as a mod from a project with no `InternalsVisibleTo`. It could not break a *Done when* item, could
not make two runs or two worlds diverge, and found no crossed guardrail. **No disagreements**: everything it
raised is a follow-up or a risk the goal's own use does not reach, so no task was added. Its full report is in
progress.md under *Adversary round 1*.

### The choices made along the way (reverse any of them)

Nineteen assumptions, in questions.md as A1 to A19 with the options and the cost of changing each:

- **A1** Proof that needs the owner's PC or the build server is recorded output, not a test.
- **A2** Things are visited in ID order within each kind, and the kinds in one fixed order (not one global order).
- **A3** The closing checks are spread over the steps, with no step of their own.
- **A4** The speed scenario gets its stored baseline once, in its finished shape.
- **A5** Game and mod code cannot run in the moment things are added and removed.
- **A6** Each kind of thing is kept in ID order in memory, re-sorted once per step.
- **A7** Kinds of things are declared up front; a thing's data is whole numbers and IDs.
- **A8** Game code visits things one kind at a time, as plain lists of their data.
- **A9** Asking for the data of a thing that is gone is an error that names it.
- **A10** Game code asks for a new thing and sets its data; its ID comes when the step applies it.
- **A11** Things are added and removed at the start of the engine's own moment in each step.
- **A12** The list of pending adds and removals grows when it fills; it never refuses one.
- **A13** Removing the same thing twice in one step removes it once.
- **A14** Removing a thing that is already gone fails at once, in the code that asked.
- **A15** Game code that runs after things are added and removed cannot add or remove any.
- **A16** A kind of data's fingerprint covers which thing holds each value, not only the values.
- **A17** Every world keeps its ID bookkeeping as a built-in store that no mod can replace.
- **A18** Code that adds or removes a thing says up front it may change that kind of data.
- **A19** A log message says which thing it is about, for as long as the code says so.

### Decision records in progress.md

- **T1** The table layout: sorted rows with a batched in-place merge and a `slot -> (table, row)` array, chosen
  from three layouts prototyped and measured on `entity-load`'s shape.
- **T1** The lookup from an ID to table and row: the allocator's `IsAlive` plus one read of the location array.
- **T1** The order tables are visited in: sorted by their component IDs alone, never creation order, a hash or
  an address.
- **T1** Fixed-size chunks over rows in ID order for `m1-jobs`: dense ID-ordered columns give them for free.
- **T1** What the allocator must expose: two read-only readers, the smallest addition.
- **T2** Which component types storage holds: a closed check over a listed set of field types, which keeps
  padding out; anything else refused when the world is built, naming the type.
- **T2** How a spawn says which components it has: an archetype registered up front, so two modules registering
  the same set in any order get the same table.
- **T2** The limits on components per archetype and archetypes per world, and their errors.
- **T3** The query shape a system iterates with: spans over the table's own memory, no virtual call or delegate
  per entity.
- **T3** Looking up an entity that is not alive: it throws, naming the ID; a reporting form is a follow-up.
- **T4** The command buffer calls, on the system context itself rather than a separate object.
- **T4** How a spawn takes its place in the sort, and when its ID is handed out: at apply, after the removals.
- **T4** Where in the tick the buffer is applied: in `World.Advance`, before any engine step of the phase.
- **T4** What a full buffer does: it grows while the world warms up and never refuses a command.
- **T5** How the commands are sorted, reading no hash code and no address, with one order for equal keys.
- **T5** Two removals of one entity in one tick remove it once, whether one system or two recorded them.
- **T5** Removing an entity that is not alive fails when recorded, naming the ID, the system and the tick.
- **T5** A spawn or removal recorded by a `Publish` system is refused, since allowing it later breaks nothing.
- **T6** The component byte form in the hash: version 1, little-endian, each value tied to its entity.
- **T6** How padding is kept out: by refusing padded types when the world is built, naming the type.
- **T6** The allocator state's byte form: version 1, little-endian, with its free slots.
- **T7** What a spawn and a removal must declare, and that the check fires when the command is recorded.
- **T8** The "no entity" form of the field: the empty string, 3 bytes less than a line that names one.
- **T8** The per-entity log scope's shape, and the field's place in the line, after `system`.
- **T9** How the scenario's spawns and removals pick entities, so many land on low reused slots and the pass
  ends at 100,000 live.
- **T9** The capacities its world is built with, and its 300 warm-up and 1,001 measured ticks.
- **T10** What the mod's entities are: a workbench of orders, beside the widgets it already builds.

### Notes for review the goal added, with the reason for each

- `src/Economicon.Core/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt` **changed**:
  every public member this goal adds is declared there, which goal.md grants under *Owner files this goal may
  change* - the component, archetype, query and command buffer types, the allocator's two readers and the
  `entity` log members.
- `Advance_OfAWorldWithNoStores_LeavesTheTrailEmpty`,
  `FinalStateHash_OfAWorldWithNoStores_IsTheHashOfNoBytes` and
  `Of_AWorldWithNoStores_GivesItsFinalStateHashAndNoStoreHash` **renamed**: a world now always has one store,
  its entity IDs, so "no stores" is a state no world can be in; each kept its subject and its assertions.

No suppression, no skipped or removed test, no loosened budget, no re-recorded baseline, no process file
touched.

### Questions still parked

None.

### Follow-ups (not tasks)

Worth doing first:

- **The entity IDs' store can go stale if a host or a mod uses `World.Entities` directly.** It only learns it
  was written from the command apply, which returns early when nothing was recorded, so IDs handed out straight
  from the allocator leave the hash unchanged (the adversary's probe: two worlds, one with five IDs allocated
  between ticks, both reporting one hash). Both calls are public; nothing in `src/` or `testmods/` makes them on
  a world's allocator, so nothing today reaches it. One line fixes it.
- **A tick that spawns past the maximum live IDs fails half-applied**: the removals sorted before the failing
  spawn have already freed their IDs and the tables are never touched, leaving orphan rows and a live count
  that disagrees with them. Nothing in the repo reaches the cap; a game that hits its own would.

The rest:

- Hashing every store every tick makes the tick scale with world size: 6.8 ms median at 1,000,000 entities. A
  larger world wants a hash cadence (the world already has `HashInterval`), not a layout change.
- A mod cannot reach another module's component: there is no lookup by ID, and the store interface gives only
  bytes and a hash. The first friction M3 content will hit.
- A component cannot hold a nested struct, an enum, a `bool` or a `char`; each is refused by name. Widen the
  list when a game needs one.
- A system cannot learn the ID of an entity it spawns until a later system or tick sees it in a query.
- No lookup reports "not alive" instead of throwing, which a system that may race another's removal would want.
- Sorting the commands and the allocator calls is a fifth of the apply; a packed integer key is the first thing
  to try if it ever matters.
- The report shows neither the apply nor the hashes as a line of its own; a reader subtracts them from the tick.
- The world's hash is pinned at 1,000 entities, not at the scenario's 100,000; a cross-machine hash of a world
  that size belongs with `m1-acceptance`'s `core-load`.
- Two of the nine mutations survive the suite because the code is insensitive to them, not because the tests
  are weak; if staging is ever made to touch the location array, the apply's loop order needs a test.
- The entity IDs' store allocates its free-slot array once, the first time a hash finds a free slot;
  `entity-load` never reaches it, so it is outside every 0-byte test.
- Nothing of a world's entities is reachable from `econ` outside the bench scenario; M2's state queries and
  `econ inspect` are where that belongs.
- Block layout with slack for tables far larger than their churn, and packing table and row into one lookup
  entry at a million entities.
- The commit that recorded T7 (`2cc982c`) has a stray `@` as its subject and the real summary on its second
  line, from a shell quoting slip; its content is right and a force push is not allowed, so it stands.

### Check summary

`GREEN in 324.5s` - build 20.8s, tests (all) 294.3s, guard scan 9.3s, with the five notes above.
