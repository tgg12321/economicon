# Things that come and go in a world: archetype entity tables in entity ID order, command buffers for spawning and removing, and components in the hash trail

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation, from the approved epic's Breakdown (2026-12-08: "work through the rest of m1"; children that follow the approved epic are approved; 2026-12-09: parallel lanes, "just proceed and i will review your decisions after the fact"). The epic reserves no choice for this child beyond its guardrails, so *Owner decides* holds only the guardrails

- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Things that come and go in the world
**Summary:** Lets a world hold many things that appear and disappear while it runs, and visit them in one fixed order. New ones arrive and old ones leave at one set moment in each step, so every PC ends up with exactly the same world.
**You'll get:**
- 100,000 things updated, 1,000 added and 1,000 removed, in a seventh of a frame
- The same things in the same order on every PC, checked automatically
- Mods give things their own kinds of data, the same way the engine does
- Log messages say which thing they are about, so faults are easier to find

## Why
After `m1-world-schedule` and `m1-table-stores-hashing` a world ticks through its phases and holds dense tables,
but it has no storage for things that come and go (characters, caravans, buildings, markets: design §4.3), the
second of the design's two storage kinds. `m1-rng-ids` already gives each world an `EntityIdAllocator` handing
out `EntityId` values; nothing stores data against them yet. Design §4.3 asks for our own archetype tables (an
archetype is the set of entities that have the same components), iterated in stable entity ID order, and design
§4.4 asks that spawning and removing go through command buffers applied at the `ApplyStructuralChanges` phase,
sorted by (system order, entity ID, sequence), so the result never depends on the order code happened to run in.
Each component must be hashed like any store (design §6), so equality checks see entity state. Design §9 gives
every log line an `entity` field beside `world`, `tick` and `system`; the last of the four is still missing.
`m1-jobs` (threads) and `m1-acceptance` (`core-load`, 100,000 entities in 4 archetypes) both build on this.

## Done when
- [ ] **Components and archetype tables.** In `Economicon.Sim`, a module registers an entity component (an
      unmanaged struct holding values and IDs, no object references) under a `NamespacedId`, through the same
      module registration call it registers systems and table stores with. Registering a component under an ID
      that any other store of the world already has (another component, a table store, a mod's store), or a
      component type the storage cannot hold, fails when the world is built, with an error that names the ID
      (and the type); a test per case, including a component and a table store registered under one ID.
      Entities that have the same set of components live in one archetype table, one dense column per
      component. A test spawns entities into at least three archetypes and reads every component value back by
      `EntityId`.
- [ ] **Entity ID order.** A system visits the entities that have a given set of components in ascending
      `EntityId` order within each archetype table, and visits the tables in one fixed order that the decision
      record defines from component IDs alone (never from the order tables were created, a hash or a memory
      address). A test churns spawns and removals so that freed slots are reused (the allocator hands out the
      most recently freed slot first) and shows the visit order within a table is still ascending `EntityId`
      order, including a newly spawned entity on a low slot coming before older entities on higher slots; a
      test over several archetypes shows the table order is the recorded one. Looking up a live entity's row by
      its `EntityId` is a test too; looking up a removed or default `EntityId` fails or reports "not alive" as
      the decision record says, with a test.
- [ ] **Command buffers.** A system records spawns (with the new entity's component values) and removals in a
      command buffer through its system context; nothing changes until the world's `ApplyStructuralChanges`
      phase, which applies every buffer of the tick sorted by (system order, entity ID, sequence). No system
      runs in `ApplyStructuralChanges`: registering one there fails when the world is built, with a test (if
      `m1-world-schedule` already refuses it, its test covers this). The world's `EntityIdAllocator` hands out
      and takes back the IDs; it is owned by `World` (added there by this goal if `m1-world-schedule` did not),
      and no second allocator exists. Tests show: a system in a phase before `ApplyStructuralChanges`, running
      after the system that recorded a spawn or removal, does not see it; a `Publish` system of the same tick
      and every system of the next tick do; commands recorded by two systems are applied in schedule order
      whatever order the test recorded them in; a system that records removals in descending entity ID order
      gets them applied in ascending order, seen in the IDs the next spawns are handed; how a spawn takes its
      place in the sort, what two removals of one entity in one tick do, and what a spawn or removal recorded
      by a `Publish` system does, are in a decision record, each with a test. Removing an entity that is not
      alive fails with an error that names the entity ID, the system ID and the tick.
- [ ] **In the hash trail.** Every registered entity component is a store in the hash trail under its ID,
      through the store interface `m1-table-stores-hashing` shipped, in that child's fixed byte form, and the
      bytes include which entity each value belongs to. The world's `EntityIdAllocator` state is a store in
      the hash trail too; this goal puts it there (`m1-table-stores-hashing` leaves it to this goal, since
      nothing in a world spawns or removes before it). Tests show: the same seed and the same commands give
      the same trail in two runs and in two worlds of one process; moving one value to a different entity, or
      one spawn or removal more, changes the trail; a component no system wrote since its last hash is hashed
      0 times (a count), and a spawn or removal counts as a write to every component of that entity's
      archetype and to the allocator. A test folds a fixed small world's trail over at least 100 ticks of
      spawns, removals and updates into one value compared with a constant in the test, green on Windows x64,
      Linux x64 and macOS ARM64 in CI.
- [ ] **Declared access.** Components count as stores for systems' declared reads and writes: in Debug and test
      runs, a system that reads or writes a component, or records a spawn or removal touching one, that it did
      not declare fails with an error naming the system and the component, with a test per kind of access.
- [ ] **`entity` on log lines.** Every line `JsonLinesLog` writes carries an `entity` field (design §9). A test
      shows a line written inside a system's per-entity log scope carries that entity as its `EntityId` text
      form (`slot#reuse`), and a line written with no entity set carries the "no entity" form the decision
      record chooses. The field is set and cleared by the world and the system context through an explicit
      per-entity scope or log call, never per row of a query loop and never by a string a caller formats, so
      `engine:entity-load`'s per-row update pays nothing for it. After warm-up, writing a line with an entity
      set allocates exactly 0 bytes (`Economicon.Testing` helper). Lines from the typed log generator of
      `m1-determinism-analyzers`, if it is on `main`, carry the field the same way. `diag-load` still exits 0
      within its budget against its stored baseline, not re-recorded.
- [ ] **Benchmark and allocation.** `econ bench engine` has the `engine:entity-load` scenario in *Performance*,
      run through a real world and its schedule with every store hashed every tick (as `core-load` does); on
      the owner's PC in Release it exits 0 within its budget at exactly 0 bytes per tick, with a baseline
      committed for that PC (recorded now, even on a busy PC, per the epic's 2026-12-09 amendment, and marked
      in progress.md as recorded under load). A fast test runs the same shape at a smaller size and shows a
      steady-state tick with spawns, removals and updates allocates exactly 0 bytes after warm-up
      (`Economicon.Testing` helper).
- [ ] **Visibility.** In `econ bench engine --json`, the `engine:entity-load` entry reports the order its systems
      ran in, each system's tick time (median, 99th percentile, maximum), the final state hash, and the number
      of live entities at the end of the pass (100,000 by construction, so a lost spawn or removal shows),
      in whatever form `m1-world-schedule` and `m1-table-stores-hashing` gave world scenarios.
- [ ] **A mod can use it.** `testmods/TestMod` registers its own entity component (`testmod:...`) and a system
      that spawns and removes entities carrying it through the same command buffer calls, through the public API
      alone. A test of TestMod's code (in `Economicon.Cli.Tests`, beside the existing TestMod tests) shows the
      component's values after a few ticks, the spawns and removals applied in the sorted order, and the
      component in the hash trail under its ID. No engine file names the mod.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here, with `Economicon.Sim` and TestMod clean under the
      six determinism analyzers if they are on `main`. It is green in `../tradegame-game` built against this
      worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and the
      NativeAOT job.

## Scope
**In:**
- Entity components: registration through the module API, the storage boundary (which types it holds), the
  duplicate-ID check against every store of the world.
- Archetype tables in `Economicon.Sim`: columns per component, rows in entity ID order, lookup from `EntityId`
  to row, the query a system iterates with, at the size this goal's systems need.
- Command buffers for spawning and removing, recorded through the system context and applied in
  `ApplyStructuralChanges` in the design's sort order, using the world's `EntityIdAllocator`.
- Components and the allocator's state as stores in the hash trail; components in systems' declared reads and
  writes.
- The `entity` field on `JsonLinesLog` lines.
- The `engine:entity-load` scenario and its baseline; the allocation test; its JSON report.
- TestMod's component and system.
- Decision records for: the table layout and how it keeps entity ID order under slot reuse (with the spike's
  numbers), the table order across archetypes, the lookup from ID to row, how a spawn sorts and when it gets its
  ID, duplicate removals, spawns and removals recorded in `Publish`, the component byte form in the hash
  (including padding), the storage boundary, the "no entity" log form and the per-entity log scope.

**Out:**
- Adding or removing a component on a living entity. Design §4.4 lists it as a structural change, but the epic
  names only spawning and removing for this child; a later goal adds it when one needs it.
- Recording commands from worker threads, reserving entity IDs inside parallel jobs, and iterating tables in
  parallel chunks (`m1-jobs`, if its work needs them). The layout must allow fixed-size chunks over rows in ID
  order, but nothing parallel is built here.
- Query features beyond what this goal's systems use: optional or excluded components, change tracking, tags,
  relations or parent-child links, removing what an entity's IDs point at.
- `core-load`, its 4 archetypes and the thread sweep (`m1-acceptance`, `m1-jobs`).
- Snapshots, save formats, state queries, `econ inspect`, watches (M2); the hash byte form here is only what
  hashing needs.
- Per-entity variables for data-only mods (decided with the rules layer, M3).
- An entity-count metric series; the bench report carries the live count here.
- Changes to `EntityIdAllocator` beyond the smallest addition this goal needs (recorded in progress.md).
- Any change to `tradegame-game`.

## Decisions already made
- **Our own archetype tables, iterated in stable entity ID order** (design §4.3; epic). State holds IDs, never
  object references; no `Dictionary` or `HashSet` iteration in sim logic.
- **"Entity ID order" means ascending `EntityId` within each archetype table, with the tables visited in one
  fixed order derived from component IDs alone.** This is this goal's reading of design §4.3: a query that
  spans several archetypes is not in one global entity ID order. It is not a departure from the design. Agents
  record it in questions.md as an assumption, since it fixes the visit order every game system sees.
- **Spawning and removing go through command buffers**, applied at `ApplyStructuralChanges` sorted by (system
  order, entity ID, sequence) (design §4.4). No system runs in that phase; the world applies the buffers there.
- **The world's `EntityIdAllocator` and `EntityId` from `m1-rng-ids` are the entity IDs**: slot in the low 32
  bits, reuse counter in the high 32, order by slot then counter, most recently freed slot reused first
  (`work/m1-rng-ids/progress.md`, T10). `World` owns one (added by this goal if `m1-world-schedule` did not);
  no static state.
- **The allocator's state is hashed by this goal**, not by `m1-table-stores-hashing`.
- **One store interface** for tables and entity storage, hashed with xxHash3 per store, a store unwritten since
  its last hash not hashed again (design §4.3, §6), as `m1-table-stores-hashing` shipped it.
- **Lines carry `world`, `tick`, `system`, `entity`** (design §9). The typed log call allocates nothing.
- **Numbers a game or mod would tune** (the world's maximum live entities, starting capacities) are passed in by
  whoever builds the world (epic, *Moddability*).
- **Tier L, integer-only, zero bytes per tick after warm-up** (design §5, §9).
- **`engine:entity-load` hashes every store every tick**, as `core-load` does (epic, *Performance*).
- **What this goal assumes from `m1-world-schedule` and `m1-table-stores-hashing`**: only what the epic promises
  (`World`, `WorldBuilder`, modules registering parts, the six phases, a system context, the store interface,
  the fixed byte form, the hash trail, declared reads and writes). Use the names they shipped, not the ones
  guessed here.
- **No new package** (design §11). The xxHash3 package was granted to `m1-table-stores-hashing` and is used
  through what that child built.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art (other ECS
  libraries) is evidence for trade-offs, never copied.

## Approach
0. The branch starts from `main` once `m1-world-schedule` and `m1-table-stores-hashing` are on it (see *Waiting
   on other lanes*).
1. Spike first: entity ID order under slot reuse is the speed risk. Measure at least two real layouts on the
   `entity-load` shape (100,000 entities, 1,000 spawns and 1,000 removals per tick, many landing on low reused
   slots), for example rows kept sorted by ID with a batched merge at apply, and dense columns with a separate
   sorted index, before the public surface is built. Decision record with the numbers.
2. Components, registration (with the duplicate-ID check across all stores) and archetype tables with ID-order
   iteration and lookup.
3. Command buffers and `ApplyStructuralChanges`, each ordering rule test first.
4. Components and the allocator in the hash trail; declared access; the pinned cross-machine value.
5. The `entity` log field, through the system context's per-entity scope.
6. `engine:entity-load`, the allocation test and its JSON report; TestMod and the gates last.

Rejected: an ECS package (design §11; a package is an owner decision); one sparse set per component with no
archetypes (design §4.3 names archetype tables); applying spawns and removals at once inside a system (later
systems in the tick would see a half-changed world, and order would follow code order rather than the sort).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, one thread, exactly 0 bytes per tick
after warm-up.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `entity-load`: 100,000 entities, one system updates one component of each, 1,000 spawns and 1,000 removals | median ≤ 1 ms, maximum ≤ 6.9 ms | provisional (owner, 2026-12-06) |
| `diag-load`, after the `entity` field is added to log lines | median ≤ 200 µs, 99th percentile ≤ 400 µs, maximum ≤ 2 ms; exits 0 against its stored baseline, not re-recorded | approved M0 goal; epic, row 4 |

Provisional budgets follow the epic's rule: agents may tighten one from their measurements, never loosen it. One
that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go on.
Measured while other lanes run, a pass stands; a miss is re-measured once the PC is quieter before it counts
(epic, *Parallel lanes*). The scenario runs through a real world and schedule with every store hashed every
tick, so its time includes command application and hashing.
Developer loop: no new limit; each fast test stays within the gate's 1 s. The summary states the full gate's
time before and after.

## Moddability
No content until M3, no mod loader until M6. A C# mod reaches exactly what the engine's own modules reach: it
registers its own entity components under its own pack's IDs through the same module call, its systems iterate
entities and record spawns and removals through the same system context and command buffers, and its components
are hashed and checked for declared access like any store. A mod's component cannot collide silently with an
engine component or any other store: a duplicate ID fails when the world is built. The world's maximum live
entities and capacities are passed in by whoever builds the world. No hooks, callbacks or options for modders.
Proof: the *Done when* item "A mod can use it".

## Waiting on other lanes
This child starts from `main` once `m1-world-schedule` and `m1-table-stores-hashing` are on it (epic, *Parallel
lanes*); every *Done when* item needs one or both. `m1-determinism-analyzers` is not a blocker: when it reaches
`main`, merge it and make `Economicon.Sim` and TestMod build clean under it. A task that needs another child's
work that is not on `main` yet is marked blocked with the reason "waits on `<child>` reaching main" (not an
owner question); the orchestrating session restarts the autopilot when it lands.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the table layout and how ID order survives slot reuse
(chosen by the spike's numbers); the lookup from `EntityId` to table and row; the order of tables across
archetypes (from component IDs alone); which component types storage holds (default: unmanaged structs with no
reference fields) and how a type outside that boundary is refused; the component byte form in the hash and how
padding bytes are kept out of it; the allocator state's byte form; how a spawn takes its place in the (system
order, entity ID, sequence) sort and when its ID is handed out; what two removals of one entity in one tick do;
what a spawn or removal recorded by a `Publish` system does (refused, or applied at the next tick's
`ApplyStructuralChanges`); how a spawn passes its component values; the query and command buffer API shape, kept
to what this goal's systems and TestMod use; limits (most components per archetype, most archetypes) and their
errors; the "no entity" form of the log field and the shape of the per-entity log scope; how the scenario's
spawns and removals pick entities; internal naming, file layout, public member names, exception types.
**Owner decides (park in questions.md):** loosening any budget, provisional or not; re-recording an existing
baseline (recording the new `entity-load` baseline is granted by the epic's 2026-12-09 amendment); any new
package; any owner-controlled file not granted below; anything that weakens a check; any departure from the
design doc (for example visiting a table's rows other than in entity ID order, or applying structural changes
outside `ApplyStructuralChanges`); a design decision with a significant trade-off that is costly to change
later (workflow doc, *Stop for the owner*).
The guardrail items (a budget, a baseline, a package, an owner file, a weaker check, a departure from the
design) stay parked even overnight: the task is blocked with the measurements or evidence, and tasks that do
not depend on it go on (epic, *Performance*). Only the last item is delegated: the owner is unavailable on the
night of 2026-12-09, and per his instruction that day, a design decision with a significant trade-off that is
costly to change later is decided by the orchestrating session with the recommended option and logged for his
review after the fact. Agents still record each one in questions.md in the normal format, so he can reverse it.

## Owner files this goal may change
- None beyond what agents may change with a reason (workflow doc, *Settings and test changes are yours*): the
  declared public API files (`src/**/PublicAPI.*.txt`) for the component, table, query and command buffer types,
  the `entity` log member, any smallest addition to `EntityIdAllocator` or `World`, and any new public member the
  scenario or TestMod needs. No package.

## Risks and unknowns
- **Entity ID order under slot reuse.** The allocator hands out the most recently freed slot first, so a new
  entity often belongs before existing rows, not at the end. Keeping 100,000 rows in ID order with 1,000 spawns
  and 1,000 removals a tick, with every store hashed every tick, within 1 ms is the main speed risk; the spike
  measures it first.
- **Padding bytes.** A struct's padding holds whatever was in memory, so hashing a component's raw memory could
  give different hashes for equal values. The byte form must exclude padding (refuse padded types, or write
  field by field), with a test that would catch it.
- **The API is costly to change later.** Every game and mod system will be written against the component, query
  and command buffer calls. Keep them to what this goal needs; record the shape as an assumption in
  questions.md so the owner sees it.
- **`m1-jobs` builds on the layout.** It needs fixed-size chunks over rows in ID order and per-chunk random
  streams keyed by entity; a layout that cannot be chunked costs `m1-jobs` a rewrite. Check the layout against
  that use in the decision record.
- **The `entity` field changes every log line.** Existing log tests and any recorded output change on purpose
  (a reason in progress.md). `diag-load` must stay in budget against its stored baseline: its regression check
  compares the median with that baseline (10%), and the extra bytes on every line, measured on a busy PC, may
  trip it. A trip is re-measured once the PC is quieter; if it still trips, it is a parked re-record question
  for the owner, never a reason to shorten the field or make it optional.
- **Hot-loop cost of the `entity` field.** Setting it per row inside a query loop would make every one of
  `entity-load`'s 100,000 rows pay a write per tick. It is set only by an explicit per-entity scope or log call.
- **Shapes from the other lanes.** `World`, the system context and the store interface come from children
  drafted in parallel; follow what shipped, and merge `main` again before the gates.
- **Timing on a busy PC.** Up to five lanes and the owner's games share the machine (see *Performance*).
- **Context size.** Plan the spike and each mechanism's research and implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0, `engine:entity-load`
   listed with its numbers, its baseline, its system order and times, its final hash and 100,000 live entities.
3. Read in `work/m1-entities/progress.md`: the layout spike's numbers per option and the decision records.
4. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
