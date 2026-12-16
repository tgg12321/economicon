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

## 2026-12-16 — T2: Add the econ diff verb with paging, --json, exit codes and refusals

### What changed
- `src/Economicon.Cli/DiffCommand.cs`, `DiffOptions.cs`, `DiffReportJson.cs`: the `econ diff <snapshot>
  <snapshot>` verb. It parses two snapshot paths followed by `--json`, `--limit`, `--from`, `--max-bytes` and
  `--entities` (the same option set `inspect` has), reads each snapshot through m2-snapshots' bounded reader,
  restores both into worlds built from the program's module catalog, and prints one bounded page of
  differences.
- `src/Economicon.Cli/SnapshotBounds.cs`: the five snapshot bounds moved out of `InspectCommand` so both verbs
  share one set (`InspectCommand`, `InspectOptions`, `EngineSuite.LiveQuery`, `EngineSuite.SnapshotQuery`,
  `ServedWorld.Queries` and `InspectQueryTests` now read them there). No behavior change; `InspectCommand`
  was the wrong home once a second verb needed them.
- `src/Economicon.Cli/ExitCode.cs`: `DifferencesFound = 1`, the same code a failed scenario leaves, so a
  script reads the answer off the exit code alone.
- `src/Economicon.Cli/Verbs.cs`: the verb, its usage line, its five options and its four exit codes, which is
  what `econ help --json` lists.
- `src/Economicon.Persistence/SavedWorldStateDiff.cs`: a `Between(SavedWorld, SavedWorld, World, World,
  StatePage)` overload beside the stream one, and `src/Economicon.Cli/SnapshotWorld.cs` split into `Building`
  (which world a saved state needs) and `Restoring`.
- `src/Economicon.Sim/StateDifference.cs`: `TextOf(StateDifferenceSide)`, so the CLI prints the engine's own
  wording for a store or entity only one side holds instead of repeating it.

### Decisions
- **Exit codes (A1), default page size (A2).** 0 equal, 1 differences found, 2 a bad command line, 3 an
  engine failure. The code is chosen from `Total`, not from how many the page lists, so `--from` past the end
  still reports honestly instead of claiming the states match. The default page is
  `ScenarioSettings.DefaultPageSize` (20), the same as every other bounded listing.
- Chose one report written once with `Utf8JsonWriter` over a text printer beside a JSON printer: the text
  line and the `--json` object are the same object, printed through `JsonAnswer.Write` or `AnswerText.Write`,
  so the two can never disagree and there is no second formatter to keep in step.
- Chose a `SavedWorld` overload of `Between` over reusing the stream one from the CLI: the CLI must read each
  snapshot anyway to learn which catalog modules registered its stores, and the stream overload would then
  decompress both files a second time. The stream overload now validates and delegates, so there is one walk.
- Chose one `SnapshotWorld` building both worlds over two: the two states must be restored into separate
  worlds (the overload refuses the same world twice), but they come from the same catalog.
- Test state is driven through systems and submitted commands only. Writing a store directly from a test
  throws `StoreAccessException`, so the one-field case goes through the mod's dispatch command and the
  25-difference case through two differently loaded copies of the test pack.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 44.5s** (build 22.1s, tests (fast) 20.2s, guard scan
  2.2s).
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~DiffCommandTests"`: **Passed 8,
  Failed 0, 141 ms**. Equal snapshots print `0 differences` and exit 0; one changed field exits 1 naming the
  store, row, field and both values; the `--json` shape is pinned by `DiffJson.verified.txt`; a store only one
  side holds is named with the engine's wording from each side; 25 differences are cut to a page of 20 with
  the total and where the next page starts; and paging from each `next` lists all 25 rows exactly once.
  `Diff_OfTwoStatesWhereOneSpawnedAnotherEntity_NamesTheEntityRatherThanARow` covers the other half of
  goal.md's "store, row/entity, field": a difference at an entity carries `entity` and no `row`.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~DiffRefusalTests"`: **Passed 16,
  Failed 0, 111 ms**. Exit 3 for a missing file (either side), a snapshot cut short (naming the byte), a
  changed byte (naming the chunk), a file over `--max-bytes` (naming the limit), and a mod's snapshot read by
  the engine's own catalog (naming the store's pack). Exit 2 for no files, an option where the files go, one
  file only, and seven bad options, each printing the usage line and nothing on standard output.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~HelpCommandTests"`: **Passed 44,
  Failed 0, 83 ms**. `Help_WithJson_GivesTheDiffVerbItsPagingOptionsAndTheCodeDifferencesLeave` pins the
  verb's usage, its five options and its four exit codes in the help golden.
- Looked at it, not only the tests: ran `econ run scenarios/turn-order.json --snapshot` twice into separate
  run folders and a third time with the last command dropped, then ran the verb over the pairs. Equal
  snapshots: `0 differences` / `next none`, exit 0, and `{"total":0,"from":0,"differences":[],"next":null}`.
  Differing ones: exit 1 and two lines naming `engine:turn-order-trail` row 0 fields 0 and 1 with
  `first 123457689 second 12345768` and `first 9 second 8`, matching the `--json` object. `--limit 1` printed
  `2 differences (showing 1 to 1)` and `next 1`. One file only printed the usage line on standard error and
  exited 2.

### Notes for review
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed: declares the `SavedWorld` overload of
  `SavedWorldStateDiff.Between` the CLI calls, so neither snapshot is decompressed twice.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: declares `StateDifference.TextOf`, so the CLI prints
  the engine's wording for a one-sided difference instead of its own copy.
- `tests/Economicon.Cli.Tests/DiffJson.verified.txt` added: the new golden pinning the verb's `--json` shape,
  which acceptance criterion 2 asks for. Checked by hand against the received file before committing.

### Follow-ups
- The verb reads both snapshots fully before comparing, which is what the bounded reader gives. If a later
  goal diffs snapshots too large to hold twice, the comparison would have to stream store by store.
- `DiffOptions` and `InspectOptions` now parse the same five options separately. Worth one parser if a third
  verb needs them.

## 2026-12-16 — T3: Ship the desync demo module and its three scenario files

A synthetic module, `engine:desync-demo`, and the three scenarios the diff and the bisect are demonstrated on.
The module holds a four-row table store (`engine:desync-ledger`, one `long` column) and four entities with a
`long` component (`engine:desync-stock`); one system raises every ledger row by its own step (row + 1) and
every stock by one, each tick. One command type, `engine:desync-plant`, carries the demo's one value with its
three settings: plant nothing, add one to ledger row 2, or add one to entity 2's stock. Nothing the tick does
reads a planted value except to raise it by its own fixed step, so the difference stays in exactly the field it
was planted in for the rest of the run.

### Decision: where the demo's one setting with three values is carried (T3, 2026-12-16)

**Options.**
- *A scenario setting.* `ScenarioSettings` is a closed set of engine numbers
  (`src/Economicon.Cli/ScenarioSettings.cs`), and `ModuleCatalog` makes each module from an argument-less
  `Func<IModule>` (`src/Economicon.Cli/ModuleCatalog.cs:27,46-53`): there is no path from a file's settings to
  a module at all. Cost: a demo-specific field in the engine's own settings block, plus a change to the
  construction contract of every module in the catalog.
- *A scenario command.* All three files carry one order at `afterTick: 536`, applied in tick 537 because the
  turn delay is one tick, differing only in its four payload bytes (`00000000`, `01000000`, `02000000`). Cost:
  nothing beyond the module. `turn-order` already carries its input this way. The value is not world state, so
  the trails agree until the tick that applies it, and a replay replants the difference from the run's own
  command log.
- *A tunable.* `Tunables.Store` "is hashed in the world's trail like any store"
  (`src/Economicon.Sim/Tunables.cs:15`), so setting it at start would make the trails differ from tick 0 and
  the demo would show a difference that never starts at one tick — which is what the bisect has to find.

**Sources.** The three files above, read in this session; no external source applies to a choice inside this
repo's own scenario format.

**Chosen.** The scenario command. It is the only one of the three that reaches a module today, the only one
that leaves the trails equal until the planted tick, and the cheapest to reverse (the payload of three files).

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 44.1s** (build 22.5s, fast tests 19.3s, guard scan
  2.3s).
- `dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~DesyncDemo"`: **Passed 5, Failed 0,
  75 ms**. `Plant_InTheLedger_MovesThatOneRowAndNothingElse` and
  `Plant_InAStock_MovesThatOneEntitysStockAndNothingElse` hold a planted run against an unplanted one of the
  same length and assert exactly one field moved; `Plant_WithNothingToPlant_...` asserts the off setting
  leaves the world where an unplanted run leaves it; the two refusal cases assert a value outside the three
  the module has is rejected with `DesyncDemoModule.NoSuchPlant` and nothing moves.
- Mutation check that those two tests earn their place: with both `+= PlantedAmount` writes in
  `DesyncDemo.Plant` changed to `+= 0`, the run was **Failed 2, Passed 3**; restored, **Passed 5**.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~DesyncDemoScenario|FullyQualifiedName~CommittedScenario"`:
  **Passed 20, Failed 0, 213 ms**. `AShippedDesyncScenario_NamesTheModuleOfTheBinarysOwnCatalog` builds each
  file against `ModuleCatalog.OfTheEngine` and pins the checkpoint interval at 100 with 537 not a multiple of
  it; `TheShippedDesyncScenarios_DifferOnlyInWhatTheyPlant` reads all three and asserts their text is equal
  once the name and the plant payload are taken out, and that the three payloads are distinct;
  `Run_OfAShippedDesyncScenario_ExitsZeroAndPasses` runs each; `Run_OfAPlantedDesyncScenario_HashesAsTheUnplantedRunUntilThePlantedTick`
  runs copies checkpointed at every tick and asserts every tick before 537 hashes alike and every tick from
  537 on differs; `Run_OfTheShippedDesyncScenarios_TrailsNoTickThePlantLandsIn` asserts the shipped trails do
  not hold tick 537 at all.
- Looked at it, not only the tests: `econ run scenarios/desync-<off|table|component>.json --snapshot` each
  printed `600 of 600 ticks of 2 systems, seed 1. Pass.` and exited 0. `econ diff` over the kept snapshots
  gave exactly one difference each and exited 1:
  `0 store engine:desync-ledger row 2 field 0 first 1800 second 1801` for the table plant, and
  `0 store engine:desync-stock entity 2#1 field 0 first 601 second 602` for the component plant — a row for
  the table store and an entity for the component, which is the pair the diff verb has to name. Reading the
  three `report.json` hash trails side by side, the off run and both planted runs share the hash at ticks 0,
  100, 200, 300, 400 and 500 and differ at 599: the difference sits between two checkpoints, which is what
  the bisect is for.

### Decisions and notes

- The plant writes the ledger row or the stock directly rather than storing a setting a later system reads: a
  setting kept in a store would itself be hashed and would show up as a second difference, leaving the diff
  with two fields instead of the one the goal asks for.
- The module lives in `src/Economicon.Sim` (tier L, deterministic by construction) rather than in the CLI, so
  the demo registers through the same public module API a mod would and the CLI only lists it in its catalog.
- A scenario file's `name` is required and unique, so the three files differ in their name as well as in the
  one payload. `TheShippedDesyncScenarios_DifferOnlyInWhatTheyPlant` takes the name out before comparing and
  says why: a scenario's name is its identity, not one of its settings.
- The claims each file carries are over ledger rows 0, 1 and 3 at tick 599 — the rows neither plant touches —
  so all three files claim the same three numbers (600, 1200, 2400) and a plant that spread beyond its field
  would fail them.
- Tests of the planted tick run copies of the shipped files with `checkpointInterval` alone changed to 1,
  because the shipped files deliberately do not trail tick 537.

### Notes for review
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: declares `DesyncDemoModule`, `DesyncPlant` and the
  byte format its source generator writes, which acceptance criterion 2 asks to be in the engine's module
  catalog.

### Follow-ups
- The demo's two plants both add one. If a later goal wants a difference the diff shows as a removed or added
  entity, the module would need a plant that spawns or removes one.

## 2026-12-16 — T4: The diff budget in econ bench, and a mod's stores compared

- `engine:snapshot-diff` is in the engine bench suite (`src/Economicon.Cli/EngineSuite.SnapshotDiff.cs`,
  `DiffLoad.cs`): one pass builds `autosave-load`'s world, writes it to two snapshot files before and after
  raising three cells of its 1,000,000-row grid, builds the two worlds a comparison restores into, and then
  measures the comparison alone — opening both files, reading, checking and decompressing both states,
  walking every store and writing the first page of differences and its total as JSON. Five warm-up
  comparisons, twenty-one measured ones.
- It is in the suite's pinned lists, so the nightly job runs it: `EngineSuite.Scenarios()`, the complete
  ordered list in `EngineSuiteRegistrationTests`, the suite list in `EngineSuiteTests` and that file's
  may-allocate list. **`.github/workflows/nightly.yml` needs no change**: the job runs
  `bench engine --against "$AGAINST" --json`, the whole suite, so a scenario in the suite is in the job.
- **The numbers, on the owner's PC** (`AMD Ryzen 9 9950X3D 16-Core Processor`, x64, windows, 16 logical
  processors, `econ` pinned to processors 16-31 by the agent job), Release, `bench engine --json`, while the
  owner had a game and Discord running (CPU 12-22 %):
  - scenario `engine:snapshot-diff`, two files of **7,459,683 and 7,459,774 bytes** holding **36,524,528
    bytes of state each**, 3 differences found and a 298-byte page of JSON per comparison.
  - the two verification passes after the baseline was recorded: median **220.8 ms** / maximum **276.3 ms**,
    and median **183.8 ms** / maximum **263.0 ms**. Both passed, at -17.4 % and further below the baseline.
  - the five recording passes: medians 224.0, 377.0, 267.2, 261.4 and 289.3 ms, worst comparison seen
    **440.5 ms**.
- **Baseline.** `benchmarks/baselines.jsonl` gained one line, the only baseline this goal adds:
  `engine:snapshot-diff` on that machine at median 267,225,800 ns, 99th percentile and maximum 384,950,700 ns
  — the median of the five `--record` runs the suite takes for a baseline. No existing baseline was touched.
- **A mod's stores compare**: `tests/Economicon.Cli.Tests/ModStoreDiffTests.cs`,
  `Between_TwoWorldsOfAModWhoseStoreDiffersInOneField_NamesThePackTheRowAndTheField` — in-process, through
  the public API alone, two TestMod worlds whose dispatch desk differs in one field. The comparison finds
  exactly one difference and names it `testmod:desk`, row 1, the crates column, 0 against 7. `git grep -ln
  TestMod -- src/` is empty: no engine file names it.
- Looked at it, not only the tests: read the `bench engine --json` report itself, where the scenario reports
  its median, 99th percentile, maximum, `allocatedBytes` of 5,652,485,440 over the pass, its baseline, its
  stand against that baseline, and the `produced` line
  `3 differences and 298 bytes of JSON, over files of 7459683 and 7459774 bytes holding 36524528 bytes of
  state each` — the bytes compared are visible in the report, not only in this file.
- The fast check is green (`GREEN in 34.6s`: build, fast tests, guard scan).

### Decision: what figure the diff budget holds (T4, 2026-12-16)

**Options:** (a) leave the goal's provisional 10 s, which was set without a measurement and is forty times
what the work costs — a budget that loose would not catch a comparison that got four times slower;
(b) tighten to 1 s for all three figures; (c) tighten further, to 500 ms, about 1.3x the slowest median
measured — which the next noisy pass would fail.
**Sources:** the eight Release passes above, run on the PC the owner was playing on, which is the machine
these budgets are judged on (`docs/agents/workflow.md`, "a check that only holds on an idle PC is wrong").
The suite's own house margin for a tool path is in `EngineSuite.Budgets.cs`: 1.9x the slowest median measured
and 2.5x the worst run, and `field-image`, the other tool path between ticks, holds its median, 99th
percentile and maximum to one figure for the same reason.
**Chosen:** (b), 1 s for all three — 2.7x the slowest median (377.0 ms) and 2.3x the worst comparison
(440.5 ms) measured under load, the same margin the suite's other budgets keep. All three figures are one
number because a comparison of two saves is never part of a tick, so its slowest run is not a hitch in a
frame. A provisional budget may be tightened and never loosened (goal.md, *Performance*), so 10 s stays the
ceiling this sits under.

### Decision: where the scenario sits in the suite (T4, 2026-12-16)

**Options:** (a) beside the other snapshot scenarios, after `watch-load`; (b) last in the suite.
**Sources:** measured both, a whole Release pass each. With the comparisons in the middle,
`core-load-invariants` — the scenario that followed them — had a median of 2.635 ms; with them last, 2.281 ms.
A comparison allocates about 269 MB of buffers and the pass holds the two restored worlds until the next pass
replaces them.
**Chosen:** (b). The heap a pass leaves behind is paid for by whatever runs after it, and nothing should run
after it. The scenario's own numbers did not move (231.8 ms against 258.2 ms, inside the spread of the
recording passes).

### Decisions and notes

- The measured work starts at the two files: the worlds, the fill and the snapshots are made in the pass's
  constructor, before the first tick, because the goal times "the diff call from the two files on disk to the
  finished first page of JSON" (goal.md, *Performance*). `SnapshotQueryLoad` draws the same line.
- The two restore-target worlds are built unfilled: a restore replaces every store's rows, so a fill would
  only be thrown away.
- Each of the pass's three worlds gets its own `MetricSampler`: a sampler holds one series per name and every
  world registers the engine's own metrics, so sharing one throws on the second world.
- The two states are parted in three cells — the grid's first row, a middle row and its last, each in a
  different column — so a comparison that stopped at the first difference, or read only the opening of the
  store, would be caught.
- `MayAllocate` is set, as `snapshot-query` sets it: reading a save back is loading, not a tick, and a
  comparison decompresses both states into buffers of their own.

### Notes for review
- `benchmarks/baselines.jsonl` gained one line: the first baseline of `engine:snapshot-diff` on the owner's
  PC, which acceptance criterion 3 asks for. Nothing existing was re-recorded.
- The two pinned scenario lists in `EngineSuiteTests.cs` and the one in `EngineSuiteRegistrationTests.cs`
  gained `engine:snapshot-diff`: the suite genuinely has a new scenario, and it genuinely may allocate.

### Follow-ups
- `engine:core-load-invariants` fails its "at most 10 % over `core-load-debug-run`" check on a busy PC: it was
  recorded with 7.7 % of that 10 % used (`work/m2-invariants-bundles/progress.md`), and it missed in every
  pass this session, by 269,100 ns to 642,200 ns. `engine:publish-load` and `engine:content-read` missed in
  some passes too. All of them run before `snapshot-diff` and none is this goal's work; the suite therefore
  still exits 1 on this machine under load, while `engine:snapshot-diff` itself passes. Worth re-measuring on
  a quiet PC, and widening the added-cost allowance is the owner's call.

## 2026-12-16 — T5: Bisect two runs to the first differing tick, and the econ bisect verb

`RunDivergence.Between` (Persistence) takes two replays, two hosts and a page, walks both checkpoint trails
to the first checkpoint whose hash differs, re-simulates each run once up to the end of that interval with
every store hashed every tick, and stops both worlds standing on the first differing tick — then diffs them
there with T1's `WorldStateDiff.Between`, so the report names the store, the entity or row and the field.
`econ bisect <runA> <runB> [--json] [--limit] [--from] [--threads]` prints or serializes it.

### Decision: how the two re-simulations are stepped (T5, 2026-12-16)
**Options:**
- (a) **Step both runs together, one tick at a time** (`ReplayedRun.PlayTicks(1)` on each, then compare every
  store's `Hash()`). One pass over each run, no per-tick hash storage, and both worlds are already standing on
  the differing tick when the loop stops, which is exactly what `WorldStateDiff.Between` needs. `HashTrail`
  cannot serve here: it records only on checkpoint ticks (`src/Economicon.Persistence/HashTrail.cs`), so the
  per-tick hashes have to come from `World.GetStore(order).Hash()`.
- (b) **Replay A to the end of the interval recording a hash per tick per store, then replay B and compare.**
  Needs interval × stores hashes in memory, and A has to be re-simulated a second time to get its world back
  to the tick that differs — the goal names "one re-simulation each" (goal.md, *Done when*), so this breaks it.
- (c) **A per-tick callback added to the replay API** so a caller can observe each tick. New public surface on
  `ReplayedRun` for one caller, and it still needs (a)'s comparison to do anything.
**Sources:** the replay API itself — `ReplayedRun.PlayTicks/PlayUpTo/PlayToTheEnd`
(`src/Economicon.Persistence/ReplayedRun.cs`) is already public and already steps a run tick by tick, and
`World.GetStore(int)`/`IStateStore.Hash()` are the per-tick hashes the trail does not keep; measured on the
desync-component pair below, a bisect of two 600-tick runs takes 0.62 s wall clock end to end.
**Chosen:** (a). No extension to the replay API was needed: `PlayTicks(1)` is public, so the whole mechanism
sits in Persistence with nothing new on `ReplayedRun`. It is the only option that holds to one re-simulation
per run *and* leaves the two worlds positioned for the diff.

### Decisions and notes
- Refusals got their own public type, `RunsCannotBeComparedException`. `Between` threw
  `InvalidOperationException` before, which a caller cannot tell from the same exception thrown by a module's
  system while a run is re-simulated — and `econ bisect` has to: files that cannot be compared are a usage
  error (exit 2), a system that throws is an engine error (exit 3). `Program.Main` has no global handler, so
  without the split one of the two either crashed with a stack trace or was reported as the wrong kind of
  failure. `Between_ARunWhoseSystemThrowsWhileItIsReSimulated_ThrowsThatAndNotARefusal` proves a system's
  exception escapes `Between` unchanged; the CLI exit code for it is T6's ("a test per exit code").
- `DiffReportJson` gained `WriteTo(Utf8JsonWriter, StateDifferences)` so the bisect report can embed the same
  difference page as one object of a larger report. `Write(StateDifferences, Stream)` now calls it, so the two
  formats cannot drift apart and `DiffJson.verified.txt` still pins both.
- Chose one `JobScheduler` and one log for both re-simulations over two of each: a scheduler is a worker pool,
  not run state, and the runs are stepped one after the other. Each run keeps its own `MetricSampler`, because
  a sampler holds one series per name and throws on the second world.
- `econ help --json` needs no golden update: it derives its verb list from `Verbs.All` and the repo has no
  help golden file (`find . -name "*.verified.*"` finds none for help), so the 46 `HelpCommandTests` cover the
  new verb's description, usage, options and exit codes as data.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 44.8s** (build 20.2s, tests 21.8s, guard scan 2.8s).
- `RunDivergenceTests` 8/8 (147 ms): the first differing tick, the stores that differ, the entity and field,
  no divergence over two recordings of one run, the interval searched, four refusals (different checkpoint
  intervals, different start ticks, different stores, a run that does not play its own recording back) and the
  system-threw case above.
- `BisectCommandTests` 6/6 (265 ms): no divergence exits 0; a table store parts ways at tick 537 naming
  `engine:desync-ledger` and row 2; a component parts ways naming the entity, with the JSON pinned by
  `BisectJson.verified.txt`; the interval searched is the one the planted tick lies in; one run only is
  refused with the usage; a folder with no recording says so with the path.
- Looked at it through the CLI, not only the tests: recorded the three desync scenarios into a scratch runs
  folder (600 ticks each, `pass: true`) and bisected them.
  - Table plant: `{"pass":false,"tick":537,"stores":["engine:desync-ledger"],"checkpointInterval":100,
    "checkpointsCompared":7,"intervalFrom":501,"intervalTo":599,"firstTicks":538,"secondTicks":538,
    "differences":{"total":1,"from":0,"differences":[{"store":"engine:desync-ledger","row":2,"field":0,
    "first":1614,"second":1615}],"next":null}}`, exit 1, 0.62 s wall clock.
  - Component plant: the same tick, `"stores":["engine:desync-stock"]`, difference
    `{"store":"engine:desync-stock","entity":"2#1","field":0,"first":539,"second":540}`.
  - Two recordings of the quiet scenario: `{"pass":true,"tick":null,...,"firstTicks":0,"secondTicks":0,...}`,
    exit 0 — nothing is re-simulated when the trails agree.
  The text form prints the tick and the interval it lay in, the ticks each run was re-simulated, the stores,
  then the difference page.

### Notes for review
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` gained the `RunDivergence` surface (the call and its
  nine properties) and the two `RunsCannotBeComparedException` lines: the goal's acceptance asks for the new
  public call to be declared, and the refusal type is public because a caller outside the assembly has to
  catch it to tell a refusal from an engine error.
- `tests/Economicon.Cli.Tests/BisectJson.verified.txt` is new: the golden the acceptance asks for, pinning the
  bisect report. It was checked by hand against the CLI output quoted above before it was accepted.

### Follow-ups
- A divergence that heals before the next checkpoint is found because the comparison starts at each run's
  first tick rather than the bounding interval's start (see A5); a run whose *first* checkpoint already
  differs is T6's case list.

## 2026-12-16 — T6: Bisect's edges, its refusals, its exit codes and the worlds at the split

### What changed
- `tests/Economicon.Persistence.Tests/RunDivergenceTests.cs`: four cases the comparison had no test for — a
  divergence before the first checkpoint, one on a checkpoint tick, one visible only in the final hash after
  the last checkpoint, and a replay the reader itself refuses because another engine version recorded it.
  `RecordedRuns.SnapshotStartReplayOf`/`SnapshotStartBytesOf` gained `postedDifferentlyFrom` so a run that
  starts from a snapshot can be made to differ, which is how the before-the-first-checkpoint case is built
  (with `CheckpointInterval = 2` and six ticks, a seed-start trail has a checkpoint at tick 0).
- `tests/Economicon.Cli.Tests/BurningDesyncModule.cs`: the desync demo plus a system that throws at a chosen
  tick, so the engine-error exit code is reached through the real verb.
- `src/Economicon.Persistence/RunDivergence.cs`: `Between` takes an optional
  `Action<long, World, World>? atTheSplit`, called with the first differing tick and both worlds standing at
  it. That is the only moment the two states exist together; a caller that wants more than the report takes
  it there. Not called where the runs never part ways.
- `src/Economicon.Cli/`: `econ bisect --snapshots <folder>` writes both worlds at that tick as
  `snapshot-first-tick<N>.esnap` and `snapshot-second-tick<N>.esnap` (`RunFiles.SnapshotOf`), names both
  paths in the text answer and in the report's new `snapshots` object (null where the runs agree). The folder
  is created before either recording is read, so a path that cannot hold them is a usage error and not the
  answer to two re-simulations. `Verbs.cs` lists the option; `ReplayRecordedElsewhereException` now shares the
  catch with the other two refusals, which already printed the same message and code.
- `src/Economicon.Cli/FileFormat.cs`: the file-format list moved out of `Verbs.cs` onto the record it
  describes (`FileFormat.All`), because the `--snapshots` entry pushed `Verbs.cs` one line past the 400-line
  guard. No behavior change; `HelpCommand` and `HelpReport` read the same list.
- `tests/Economicon.Cli.Tests/HelpCommandTests.cs`: help's bisect entry is asserted against the verb's real
  option list and all four exit codes, so the codes the tests exercise are the codes help documents.

### Evidence
- `scripts/check.ps1`: `GREEN in 31.4s` (build 7.9s, fast tests 20.9s, guard scan 2.6s).
- `dotnet test tests/Economicon.Persistence.Tests --filter "FullyQualifiedName~RunDivergenceTests"`:
  12 passed, 187 ms. `--filter "FullyQualifiedName~BisectCommandTests"`: 11 passed, 303 ms.
  `--filter "FullyQualifiedName~HelpCommandTests"`: 47 passed, 83 ms.
- The acceptance item by item: the three divergence edges are
  `Between_TwoRunsThatPartWaysBeforeTheirFirstCheckpoint_NamesThatTickAndSearchesFromTheirStart`,
  `..._OnACheckpointTick_NamesThatTickAndNotTheOneAfterIt` and
  `..._AfterTheirLastCheckpoint_NamesThatTickFromTheFinalHash`; the two refusals are
  `Bisect_OfRunsRecordedWithDifferentCheckpointIntervals_SaysSoAndExitsTwo` (T5) and
  `Bisect_OfARunRecordedByAnotherEngineVersion_SaysBothVersionsAndExitsTwo`; the four exit codes are covered
  by those two, `Bisect_OfTwoRecordingsOfTheSameRun_...` (0), `Bisect_OfTwoRunsThatPartWays_...` (1) and
  `Bisect_OfRunsWhoseSystemThrowsWhileTheyAreReSimulated_NamesTheSystemAndExitsThree`, with
  `Help_WithJson_GivesTheBisectVerbItsSnapshotOptionAndEveryCodeItCanLeave` holding help to the same four;
  the snapshots at the split are
  `Bisect_AskedForTheWorldsAtTheSplit_WritesTwoSnapshotsThatDiffFindsTheSameDifferenceIn`, which runs
  `econ diff` over the two files bisect wrote and asserts the page is the same text bisect reported.
- Looked at it through the binary (`econ.exe`, two 600-tick recordings of the quiet and table-plant desync
  scenarios, `--threads 1`): `econ bisect` of the two, pointed at a folder of its own with `--snapshots`,
  exits 1 and prints "The two runs first part ways at tick 537, inside the interval from 501 to 599 that 7
  checkpoints every 100 ticks pointed at.", "Re-simulated 538 ticks of the first and 538 of the second.",
  "Stores that differ there: engine:desync-ledger", "Wrote both worlds at that tick to
  'snapshot-first-tick537.esnap' and 'snapshot-second-tick537.esnap'." (full paths). With `--json` the report
  carries `"snapshots":{"first":"...","second":"..."}`. `econ diff` over those two files exits 1 with
  `{"total":1,"from":0,"differences":[{"store":"engine:desync-ledger","row":2,"field":0,"first":1614,
  "second":1615}],"next":null}` — byte for byte the `differences` object bisect itself printed.

### Decisions and notes
- Chose a delegate seam (`Action<long, World, World>?`) over returning the two worlds from `Between`: the
  worlds are disposed with the playback, so handing them back would outlive them, and the code-quality rule
  asks for a delegate rather than an interface for a single seam. The tick is passed rather than derived from
  `world.Tick`, so the caller never has to know which side of the step the worlds stand on.
- Chose `--snapshots <folder>` over two file arguments: one name holds for any tick, and the names the folder
  gets are the ones `econ diff` and `econ inspect` already read.
- A replay recorded by another engine version whose checkpoint trail happens to agree throughout is never
  played back, so bisect reports no divergence and exits 0 rather than refusing. No up-front version check was
  added: it would refuse pairs the comparison can answer from trails alone.

### Notes for review
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: the declared signature of `RunDivergence.Between`
  gained the optional `atTheSplit` parameter the acceptance's snapshot item needs.
- `tests/Economicon.Cli.Tests/BisectJson.verified.txt`: the golden gained `"snapshots":null`, the intended
  shape of a report written without `--snapshots`. Checked against the CLI output quoted above.

### Follow-ups
- `econ bisect "" <run>` throws an unhandled `ArgumentException` from `File.OpenRead("")` instead of the usage
  error an empty path is; pre-existing, every verb that reads a path by this route shares it.
- An I/O failure part way through writing a snapshot (a directory standing where the file goes, a full disk)
  is answered by the engine-error catch, so the exit code is right but the message says "while re-simulating".
  The folder check up front covers the path a command line gets wrong.

## 2026-12-16 — T7: The whole desync demo through the binary's entry point

### What changed
- `tests/Economicon.Cli.Tests/DesyncDemoTests.cs`: one test that walks the demo the way a player's desync
  report arrives. It runs the three shipped scenario files through `Program.Run` with
  `ModuleCatalog.OfTheEngine` (the binary's own entry point and catalog), bisects the unplanted run against
  each planted one, diffs the two worlds bisect wrote at the tick they part ways in, and bisects two runs of
  the unplanted file. No engine code changed: every verb the chain uses was built in T2, T3, T5 and T6, and
  this is the seam between them that no per-verb test stands on both sides of.

### Evidence
- `scripts/check.ps1`: `GREEN in 35.1s` (build 11.6s, fast tests 20.8s, guard scan 2.7s). No new note; the
  four listed are T5's and T6's, with reasons in their entries.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~DesyncDemoTests"`: 1 passed, 211 ms,
  so the whole chain fits the fast tier.
- The test is not vacuous: with the table file's plant moved from after tick 536 to after tick 436 (reverted),
  it fails with `Expected: 537, But was: 437`. A second attempt at falsifying it by writing the first world
  twice as both snapshots was refused by the build (IDE0060 on the then-unused parameter), so the planted
  tick is the one the experiment used.
- The acceptance item by item, all inside
  `TheDesyncDemo_RunThenBisectedThenDiffed_NamesThePlantedTickTheStoreAndTheOneFieldThatMoved`: the three
  files each exit 0 (asserted in `TheRunOf`, which also proves the four runs each recorded a folder of their
  own under one fixed clock); the ledger plant reports tick 537, `engine:desync-ledger` and row 2, the stock
  plant tick 537, `engine:desync-stock` and entity 2; `econ diff` of the two snapshots lists one difference,
  naming the store by `pack:name`, the field and both values one apart, and its whole page is byte for byte
  the page bisect itself reported; two runs of the unplanted file report no divergence, write no snapshot and
  exit 0.
- Looked at it through the binary, not only the tests (`econ.exe`, a scratch runs folder, `--threads 1`):
  `econ run` of all three files exited 0 with `"pass":true`; `econ bisect` off against table exited 1 with
  "The two runs first part ways at tick 537, inside the interval from 501 to 599 that 7 checkpoints every 100
  ticks pointed at.", "Stores that differ there: engine:desync-ledger" and the snapshot paths; off against
  component exited 1 with `"stores":["engine:desync-stock"]` and
  `{"store":"engine:desync-stock","entity":"2#1","field":0,"first":539,"second":540}`; off against a second
  off run printed "The two runs do not part ways" and exited 0; `econ diff` of the two snapshots exited 1 with
  `{"total":1,"from":0,"differences":[{"store":"engine:desync-ledger","row":2,"field":0,"first":1614,
  "second":1615}],"next":null}`.

### Decisions
- Chose one test over a fixture of four: the acceptance asks for one, and the four steps share the runs the
  first step records, so splitting them would re-run the demo three more times for no new coverage.
- Chose to assert the diff page against bisect's own `differences` object rather than a golden: the two are
  already pinned by `BisectJson.verified.txt` and `DiffJson.verified.txt`, and the equality is the claim this
  test adds - that the worlds bisect wrote stand at the tick it reported.
- Chose `--threads 1` on `run` and `bisect` and nothing on `diff`: `diff` reads two files and takes no thread
  count, so passing one would be a usage error rather than the answer.

### Follow-ups
- None new. The two from T6 (an empty path argument, and an I/O failure part way through a snapshot write)
  still stand.

## 2026-12-16 — T8: The bisect count, pinned exactly, and a bisect of two mod runs

A bisect now reports how many re-simulations it started, and tests pin that count — and how far each run was
played — exactly, on short runs in the fast tier and on 10,000-tick `core-load` runs in the slow tier. A
fourth test bisects two runs of the stand-in mod's own world, in process and through the public API alone.

### What changed
- `src/Economicon.Persistence/RunDivergence.cs`: a public `ReSimulations` count. Every playback the
  comparison builds goes through one private `ReSimulated` helper that increments it, so the number in the
  report is the number of playbacks that happened: 0 where the trails agree and nothing is played, 2 where
  they part ways. See A7 in questions.md.
- `src/Economicon.Cli/`: `econ bisect` prints "Re-simulated 2 runs: 538 ticks of the first and 538 of the
  second." and `--json` carries `"reSimulations"` beside `firstTicks` and `secondTicks`.
- `tests/Economicon.Persistence.Tests/CoreLoadRuns.cs`: recordings of the `core-load` world with the desync
  demo beside it, so one run can be made to part ways from the other at a chosen tick by the one command the
  demo registers. `CoreLoadModule` registers no command type and identical inputs replay identically, so a
  command is the only way to make two runs of it differ.
- `tests/Economicon.Persistence.Tests/BisectCountTests.cs`: the counts asserted as numbers, not as a budget —
  a fast test on a 300-tick pair, and a slow-tier `[TestCaseSource]` over the goal's parting ticks (1, 99,
  100, 101, 5,037, 9,999) on 10,000-tick pairs.
- `tests/Economicon.Persistence.Tests/SnapshotHost.cs`: the entity-ID bound is now a constructor argument
  (default unchanged at 32); a 400-entity load needs more than 32 live IDs.
- `tests/Economicon.Cli.Tests/LostOrderModule.cs`: a test-only pack outside the mod that takes the newest
  order off the mod's bench at one tick and nothing else, ever. It registers no store, so a world built with
  it holds exactly the stores the mod's own modules registered.
- `tests/Economicon.Cli.Tests/ModRunBisectTests.cs` and `PlaybackHost.cs`: the bisect of two mod runs, and
  the per-playback host it needs. `ModWorld` gained an `Inputs` property so a test can record a run of it.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 46.4s` (build 23.4s, tests (fast) 20.3s, guard scan
  2.7s), and `GREEN in 55.4s` and `GREEN in 34.8s` after the two earlier commits.
- `BisectCountTests` in full (fast case plus all six slow cases): `Passed! - Failed: 0, Passed: 7` in 53 s
  (Debug, the owner's PC while it was in use).
- `Between_TwoShortRunsThatPartWays_PlaysEachRunOnceAndNoFurtherThanThatTick` and
  `Between_TwoLongRunsThatPartWays_PlaysEachRunOnceAndNoFurtherThanThatTick(D)` assert
  `ReSimulations == 2` and `FirstTicks == SecondTicks == D + 1` for every D, which is inside the goal's
  D + 100 ceiling because the search starts at each run's first tick (A5), not at the checkpoint before it.
- `RunDivergenceTests`: `Between_TwoRunsThatPartWays_ReportsOneReSimulationOfEachRun` (2) and
  `Between_TwoRecordingsOfTheSameRun_ReSimulatesNeitherRun` (0). `Passed! 14 of 14`.
- `ModRunBisectTests.Between_TwoModRunsOneOfWhichLostAnOrder_ReportsThatTickAndTheModsStore`: the runs part
  ways at the tick the pack took the order (1), and the stores named are the mod's own `testmod:order` and
  the engine's store of live entity IDs, which taking an entity out of the world necessarily changes too.
- No engine file names the stand-in mod: `git grep -n -i testmod -- src/ quality/` finds nothing.
- **Falsification, three experiments, each reverted straight after.** (1) A second `ReplayedRun.Of` inside
  `ReSimulated` — the fast count test fails. (2) `started++` changed to `started += 2` — the fast count test
  fails with `Expected: 2 / But was: 4`, so the assertion catches a wrong count and not just a throw.
  (3) The mod bisect's lost tick moved past the end of the run so the pack never fires — all four of its
  assertions fail (`Expected: 99 / But was: null`, no stores, 0 re-simulations).
- Looked at it through the binary, not only the tests: two 600-tick recordings (`econ run
  scenarios/desync-off.json` and `scenarios/desync-component.json`, `--threads 1`), then `econ bisect` over
  the pair. It exits 1 and prints "The two runs first part ways at tick 537, inside the interval from 501 to
  599 that 7 checkpoints every 100 ticks pointed at.", "Re-simulated 2 runs: 538 ticks of the first and 538
  of the second.", "Stores that differ there: engine:desync-stock" and the one difference
  (`entity 2#1 field 0 first 539 second 540`). `--json` gives `"firstTicks":538,"secondTicks":538,
  "reSimulations":2`. The same file bisected against itself exits 0 with
  `"firstTicks":0,"secondTicks":0,"reSimulations":0` — the count really is 0 where no run is played.

### Decision: how large the `core-load` world in the count tests is (T8, 2026-12-16)
**Options:** the scenario's own size (100,000 entities, 1,000 churn a tick, a 65,536-row field store) — the
size the budget is measured at, but a 10,000-tick pair of recordings plus two playbacks of it comes to
roughly 25 to 30 minutes per case, six cases in the slow tier; or the same module at a size a test can play
(400 entities, 40 churn, 64 field rows), keeping the scenario's shape — its four archetypes, its ten visit
passes, its churn and its folded field store — at a fraction of the rows.
**Sources:** `CoreLoadModule(int entities, int churnPerTick, int fieldRows)`
(`src/Economicon.Sim/CoreLoadModule.cs`) exists for exactly this and validates that both spread evenly over
the four archetypes; `BenchWorldHashCadenceTests` already runs the module small for the same reason. Measured
here: the six slow cases together run in 53 s at 400 entities, against the ~25 min a single 100,000-entity
case extrapolates to from the scenario's measured tick cost.
**Chosen:** the small size. What these tests pin is a count, and a count does not vary with the world's size:
the comparison builds one playback per run whatever is in it. The budget in *ticks* at the scenario's own
size is already measured by `econ bench` (T4), so nothing is left unproven by running the count small.

### Decisions and notes
- The mod bisect's divergence is made by a pack *outside* the mod, not by changing the mod: no engine or
  module API lets one module write another's store, and the goal says the mod itself stays as it is. The
  pack holds no store of its own and removes one entity at one tick, so the two runs hold the same stores
  (which the comparison refuses two runs over otherwise) and differ in the mod's own rows from that tick.
- The pack takes its order at tick 1, before the mod's bench holds any order old enough for the mod's own
  system to take off (it removes orders two ticks after they are placed, so its first removal is at tick 2).
  That way the only entity either run removes that tick is the one the pack took, with no reliance on how
  entity IDs are recycled.
- Each playback is given its own metric sampler (`PlaybackHost`). A world claims its metric series from the
  sampler it is built on, so a second world built on the same sampler throws from `MetricSampler.CreateSeries`
  — which is what a first attempt, reusing the recording world's host, did.

### Notes for review, with reasons
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares the one new public member,
  `RunDivergence.ReSimulations`, which the goal asks a bisect to report.
- `tests/Economicon.Cli.Tests/BisectJson.verified.txt`: re-recorded for the new `reSimulations` field, which
  the goal asks `econ bisect --json` to carry. The one-line change was checked by hand against the CLI output
  quoted above.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` and `tests/Economicon.Cli.Tests/DiffJson.verified.txt`: no
  change in this task; their reasons are in the T1 and T5 entries.

### Follow-ups
- None new. The two from T6 (an empty path argument, and an I/O failure part way through a snapshot write)
  still stand.

## Adversary round 1 (2026-12-16, commit b7798e43)

**Verdict: FIX FIRST.** Three findings, all agreed with and all confirmed by reading the code; each becomes a
task (T9, T10, T11). The probes that held are the bulk of its report: the demo's tick 537 and store, the
edges (tick 1, tick 500 on a checkpoint, tick 599 in the final hash), the refusals, paging over a 7-difference
diff, byte-identical JSON at 1, 2 and 8 threads, the slow count test at all six parting ticks, the 1,000,000-
difference diff at 26 ms, and `git grep -il testmod -- src/` empty.

- **F1 (bug → T9).** `RunDivergence.TheTrailsCompared` (`src/Economicon.Persistence/RunDivergence.cs:200`)
  advances past any checkpoint tick the other trail does not have and stops when the shorter trail ends, so two
  runs of different lengths that really diverge are reported `pass: true`, exit 0.
  `RefuseUnlessTheTrailsLineUp` (:165) checks the checkpoint interval and the start tick, never the length.
  Its probe: a 600-tick off run against a 160-tick table run (trails `[0,100,200,300,400,500,599]` against
  `[0,100,159]`, sharing only 0 and 100, both agreeing because the plant fires at 149) exits 0 with
  `tick: null`, while the same 160-tick table run against a 160-tick off run exits 1 at tick 150 naming
  `engine:desync-ledger`. The same pair of worlds, two opposite answers. The method's own comment names the
  different-length case, so this is the boundary the mechanism was built knowing about and left open: a run
  cut short by a crash is exactly what someone bisects.
- **F2 (goal gap → T10).** `econ bisect --json` carries no time taken. goal.md *Visibility* requires "the ticks
  re-simulated per run, **the time taken**, and the snapshots it wrote", and *Performance* says bisect's wall
  time is "reported beside them, with no budget". Confirmed: no `Stopwatch`, `elapsed` or `Elapsed` anywhere in
  `BisectReportJson.cs`, `BisectCommand.cs` or `RunDivergence.cs`. The two wall-clock figures in this file are
  an agent's shell timing, not the tool's own report, and nothing here records a decision to leave the field
  out. The *Done when* bullet happens not to repeat it; *Visibility* is part of the goal all the same.
- **F3 (untested → T11).** The "a difference is never dropped" fallback in
  `SavedWorldStateDiff.Compare` (`src/Economicon.Persistence/SavedWorldStateDiff.cs:169`) has no test:
  replacing its body with `_ = named;` left Persistence 240/240 and Cli 1427/1427 green, and without it
  `econ diff` answers "no differences", exit 0, for two states whose stored bytes differ. Its probe reaches the
  case with two runs differing only in a dead slot's reuse counter (one spawns and removes a cart, the other
  never does): with the fallback, `engine:entity-ids: held in another form`, total 1; without it, total 0.
  Entity churn that differs between two runs is this goal's own use, so the guard needs the test that fails
  when it is reverted.

### The full gate at this commit
`check.ps1 -Full` came in RED at 799.2 s with one failure:
`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime` (expected a frame
time over 6.44 ms, got 4.73 ms). It is a GPU-vs-CPU timing test in `Economicon.Render.Tests`, which this branch
does not touch (`git diff --stat origin/main...HEAD -- tests/Economicon.Render.Tests src/Economicon.Render` is
empty) and whose last three commits are all on `main`. It ran while the adversary's own builds and 10,000-tick
runs had the machine; alone on a quiet machine it passes in 15 ms. Per goal.md *Performance* ("a miss is
re-measured once the PC is quieter before it counts") it is re-measured, not a failure of this work. Re-run
once the adversary had let go of the machine, the same gate at the same commit came in **GREEN in 910.0s**
(build 39.9 s, tests 867.2 s, guard scan 2.9 s, the same four review notes), which settles it as load and
not this branch. The gate still has to be re-run after T9 to T11 land.

### Follow-ups from round 1 (not tasks)
- `econ diff --max-bytes 2147483647` dies with an unhandled `ArgumentOutOfRangeException` (exit 127). `econ
  inspect` on `main` does the same from the same 1..`int.MaxValue` bound
  (`src/Economicon.Cli/InspectOptions.cs:105`), so it is pre-existing and wider than this goal.
- A missing input file exits 3 from `diff` and 2 from `bisect`. Both are documented; the asymmetry is a trip
  hazard for a script driving both verbs.
- `econ bisect --snapshots <dir>` creates the folder before reading the replays, so a refused bisect leaves an
  empty folder, and a re-run at a different tick leaves the old pair beside the new.
- A divergence living only in entity-id reuse counters reports the store in `stores[]` with
  `differences.total: 0` from the live-world path, where the saved-snapshot path says "held in another form".
  The tick and store are right either way.
- `WorldStateDiff.Between` dispatches on exactly `TableStore`, `Component` and `EntityIdStore` and silently
  does nothing otherwise. No fourth store kind exists in the repo yet.
- `SavedWorldStateDiff.Walk` pairs stores strictly by ordinal ID, so M3's renamed or patched stores will need
  that merge to take an ID mapping; `RunDivergence.Between` is hard-wired to two replays, so an N-peer check
  (`m2-multi-peer-checks`) is a new call rather than a parameter.
- Still standing from T6: an empty path argument, and an I/O failure part way through a snapshot write.

## 2026-12-16 - T9: refuse or bound two runs whose trails do not line up over their shared range

Round 1's F1: `RunDivergence.Between` answered "no divergence", exit 0, for two runs of different lengths that
really do part ways, because the trail comparison stops where the shorter trail ends and the agreement up to
there was taken for the whole answer.

**Decision (acceptance item 1): compare to the last tick both runs hashed and report it as the bound, not
refuse.** A run cut short by a crash is exactly what someone bisects, so refusing the pair would turn the
headline case away. Comparing over the range both runs actually reached is the honest answer, and it needs no
new report field: the bound goes out through `intervalTo`, which already says how far the walk went. Refusing
would also have been the easier thing to reverse, but it answers nothing, where this answers what the two
recordings can be asked.

What changed:

- `RunDivergence.Between` now computes `searchTo`: the checkpoint tick the trails disagree at, or, when they
  agree at every tick they share, `TheTrailsRunOutAt` - the last tick both runs hashed, when one trail ran out
  before the other's, and -1 when every entry of both trails was compared. Only -1 keeps the old "no
  divergence, nothing searched, no re-simulation" answer, so two runs of the same length are untouched.
  The test is `compared == first.Count && compared == second.Count`, not equal counts or equal last ticks:
  two trails of the same interval and start are not always prefixes of one another (a 5-tick run at interval 2
  holds ticks 0, 2, 4 and a 4-tick run holds 0, 2, 3 - equal counts, different ticks).
- A run that hashed nothing at all (a recording of no ticks) still answers "no divergence": there is no tick
  to compare at. Follow-up, not a task - `econ run` always hashes a run's last tick, so an empty trail means a
  zero-tick run.
- `econ bisect` says how far it reached when it compared past the checkpoints: "The two runs do not part ways
  up to tick 159, as far as both of them ran: 2 checkpoints every 100 ticks hold the same hash."
- `econ help --json` documents it (acceptance item 4): exit 0 is now "the two runs never part ways over the
  ticks both of them ran: every checkpoint they share holds the same hash, and so does every tick after the
  last of those", and the verb's summary says the re-simulation stops at the last tick both of them ran. No
  golden covers the help text, so nothing was re-recorded; the four notes for review are the same four as at
  the reviewed commit, with the reasons already given in earlier entries.

Evidence:

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 51.8s (build 23.9s, tests (fast) 24.5s, guard scan 3.4s).
  An earlier run came in RED only on `NoTestFileButTheSampleDataPacksOwn_NamesOne` taking 8.8s of its 3s fast
  budget on a busy machine (an unrelated content-pack test this change does not touch); it passed in 24.5s on
  the next run.
- Tests: `Between_TwoRunsOfDifferentLengthsThatPartWaysPastTheCheckpointsTheyShare_NamesThatTick`,
  `Between_TwoRunsOfDifferentLengthsThatAgree_ReportsNoDivergenceAndTheTickItSearchedTo` (Persistence), and
  `Bisect_OfARunCutShortAgainstALongerRunThatPartWaysPastTheirSharedCheckpoints_NamesThatTick`,
  `Bisect_OfARunCutShortAgainstALongerRunThatAgrees_SaysTheLastTickBothRunsRan`,
  `Bisect_OfTwoRunsCutShortThatPartWays_NamesTheSameTickAsAgainstALongerRun` (Cli). The two that stand on the
  bug fail when `RunDivergence.cs` is put back as it was at ebfa283d (acceptance item 3; checked).
- Looked at it through the CLI, not only the tests, with a 600-tick off run and 160-tick runs of both files
  written into a scratch folder (`econ run` has no option to cut a scenario short, so the probe writes its
  own): 600 off against 160 table exits 1 with
  `{"pass":false,"tick":150,"stores":["engine:desync-ledger"],"checkpointsCompared":2,"intervalFrom":101,"intervalTo":159,"reSimulations":2,...,"differences":{"total":1,...,"row":2,"field":0,"first":453,"second":454}}`;
  160 off against 160 table gives the same tick 150, store and row from 3 shared checkpoints; 600 off against
  160 off exits 0 saying it compared up to tick 159. Before the fix the first of those exited 0 with nothing.
- Gate noise on a loaded machine, for the record: two further fast-check runs in this session came in RED on a
  different unrelated test each time - `Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread`
  (its reader thread got no turn at all) and `Snapshot_TakenAtTwoTicks_WritesTheTwoWorldsToTwoFiles` (3.8s of
  its 3s budget, 115 ms when run alone) - and green on the next run each time. Both are timing tests that hold
  only on a quiet PC; neither is touched by this task. Worth a look at finish, not a task here.

## 2026-12-16 - T10: what a bisect took, in its report

- `econ bisect --json` now carries `milliseconds` beside the counts: what the whole search took, measured by
  the host around the trail comparison, both re-simulations and the diff at the tick the runs part ways at
  (`BisectCommand.Compare`). The simulation reads no clock, as every other measured span in the CLI is
  measured (`econ replay`'s `milliseconds`, `report.json`'s `bundle.milliseconds`). No budget hangs on it:
  goal.md *Performance* bounds the counts, which are the same on every machine, and reports the wall time
  beside them.
- `Compare` grew past the 50-line limit with the two clock readings in it, so the search itself moved into
  `Searched`, which owns the scheduler and the two metric samplers; the log stays in `Compare`, which needs
  it to name the system an engine error came from. No behaviour changed with the move: the same 14 bisect
  tests pass.
- Chose milliseconds as a whole number over a fractional one: it is what every other span the CLI reports
  uses, bisect's own spans are tens of milliseconds upwards, and a reader of a desync report wants the order
  of magnitude, not microseconds. Cheap to widen later if a bisect ever lands under a millisecond.
- **The golden file.** `tests/Economicon.Cli.Tests/BisectJson.verified.txt` gained `"milliseconds":0`. To keep
  it a statement about the shape, the test that pins it now runs the verb on a clock that stands still:
  `FakeClock` takes how far its timestamp moves per reading (1 microsecond as before, the default), and the
  golden test passes 0, so no time passes however many times the host and the profiler read it. The first
  attempt let the clock advance a microsecond a reading and the golden came out `"milliseconds":4` - stable,
  but only as long as nothing changes how often the profiler reads the clock, which is not what a golden
  should depend on. The same choice as `ReplayJson.verified.txt`, which carries `"milliseconds":0`.
- Tests: `Bisect_OfRunsThatPartWays_ReportsWhatTheSearchTook` (the field is there and is not negative, on the
  real clock) and `Bisect_OfRunsThatPartWaysInAComponent_ReportsTheTickTheStoreTheEntityAndTheIntervalSearched`
  (the golden, on the standing clock). The first fails with "The given key was not present" before the change.
- Gate: `GREEN in 37.0s` (build 8.4s, fast tests 21.9s, guard scan 2.9s).
- Notes for review this task adds: `tests/Economicon.Cli.Tests/BisectJson.verified.txt` - re-recorded for the
  new `milliseconds` field, which this task's goal item asks the report to carry.
- Looked at it through the CLI, not only the tests: two 600-tick runs of `desync-off.json` and
  `desync-component.json` recorded into a scratch folder, then
  `econ bisect <off> <component> --json` exits 1 with
  `{"pass":false,"tick":537,...,"reSimulations":2,"milliseconds":61,"snapshots":null,...}` and the same pair
  without `--json` prints the same facts without a time, as `econ replay` does. The off run bisected against
  itself exits 0 with `"reSimulations":0,"milliseconds":7` - the trail comparison alone, with no world played
  again, which is what the field spanning the whole search should look like.
- Follow-up (not a task): `econ bisect "" ""` dies with an unhandled `ArgumentException` from `File.OpenRead`
  rather than the usage refusal every other bad path gets, because `Read` guards only IO and format failures.
  Noticed while driving the verb by hand with an empty variable; no test or scenario reaches it.

## 2026-12-16 - T11: the guard that keeps a diff from dropping a store it cannot name

- `SavedWorldStateDiff.Compare` falls back to "held in another form" for a store whose bytes differ but whose
  field walk names nothing. Nothing reached that fallback: the whole fast suite (9,560 tests) passes with its
  body replaced by `_ = named;`, so a diff could have silently dropped a real difference. The new test closes
  that hole; no production code changed.
- The case it drives is the adversary's probe (acceptance item 2): two trade worlds over 6 ticks, one of which
  spawns a cart in tick 4 and removes it in tick 5, after the trade module has spawned all three of its own.
  Both worlds end with the same live entities and the same component rows, so every field walk comes up empty;
  they differ only in the dead slot's reuse counter and the free slot that removal left in the allocator's
  chain, which live in `engine:entity-ids`' bytes and in no field of it. The diff is exactly one difference,
  `engine:entity-ids: held in another form`.
- Chose the dead-slot case over writing a store whose bytes differ by hand: it is a state a real desync
  reaches (one run allocates an entity the other never does, then frees it, and from there on the two hand out
  different IDs), and it needs no test-only store kind. `WorldStateDiff.BetweenTheEntitiesOf` walks only live
  slots by design, so no change there would name it either.
- Test: `Between_ASnapshotWhoseWorldUsedAndFreedAnEntitySlot_ListsTheEntityIdStoreAsHeldInAnotherForm`
  (`tests/Economicon.Persistence.Tests/SnapshotDiffTests.cs`). With the fallback's body replaced by
  `_ = named;` it is the only failure in the whole fast suite (`Failed: 1, Passed: 242` in Persistence, every
  other assembly green) - acceptance item 3, checked both ways in this session.
- `SnapshotDiffTests.Advanced(World)` gained a tick count defaulting to the four ticks every other test uses,
  so the new case can run the six ticks it needs. No existing test's behaviour changed.
- Gate: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 64.3s (build 15.1s, fast tests 45.8s, guard scan
  3.4s). The four notes for review are the same four as at the last commit, with their reasons in earlier
  entries; this task adds none.
- Looked at the diff path through the CLI, not only the tests: two 600-tick runs of `desync-off.json` and
  `desync-component.json`, then `econ bisect <off> <component> --snapshots <folder>`, then
  `econ diff <first> <second> --json` on the two worlds it wrote at tick 537 -
  `{"total":1,"from":0,"differences":[{"store":"engine:desync-stock","entity":"2#1","field":0,"first":539,"second":540}],"next":null}`.
  That is the complement of the new test: where the field walk can name the difference the guard stays out of
  the way. The dead-slot case itself cannot be driven from the CLI today, because no module in the binary's
  catalog removes an entity (`DesyncDemo` only spawns, in the world's first tick), so the fallback is proven
  by the Persistence test and its mutation check rather than by hand.

## Adversary round 2 (2026-12-16, commit 71c59b18)

**Verdict: SHIP.** No findings. The round only confirmed round 1's three fixes, each by reverting it in the
adversary's own worktree and re-running the suite:

- **F1 (T9) holds.** `RunDivergence.cs:122-128` computes `searchTo` as the disagreeing checkpoint tick, else
  the last tick both runs hashed (`TheTrailsRunOutAt`, :238-255), and -1 only when every entry of both trails
  was compared, so equal-length runs are untouched. Put back as it was, two Persistence tests and two CLI
  tests fail. Round 1's own probe through the CLI now exits 1 at tick 150 naming `engine:desync-ledger`
  (`intervalTo: 159`) where it used to exit 0 with `tick: null`, in both argument orders; the same pair at the
  same length answers identically, and a different-length pair that agrees exits 0 saying how far it compared.
- **F2 (T10) holds.** `milliseconds` comes from a host-clock span around the whole search
  (`BisectReportJson.cs:45`, `BisectCommand.cs:23,46-48`); real CLI runs reported 56 to 61 ms. Dropping the
  write fails two tests, one of them the golden.
- **F3 (T11) holds.** Replacing the fallback's body with `_ = named;` fails exactly the new test and nothing
  else in the Persistence suite (Failed: 1, Passed: 260).

It also checked the whole diff since round 1 for a weakened check and found none: no test removed, skipped or
loosened, no suppression, no budget change, no process file touched, and `FakeClock`'s new optional parameter
defaults to the old behaviour.

### Notes from round 2 (not findings, not tasks)
- Fixed in this session: T9's title in plan.json still said "Refuse two runs whose checkpoint trails do not
  line up"; the task's own decision record chose to bound instead of refuse, so the title now says so.
- Follow-up: the time measurement itself is unguarded - hardcoding `var milliseconds = 0L;` leaves all 18
  bisect tests green, because the new test asserts only "not negative" (as its acceptance asked) and the
  golden pins 0 on a standing clock. A `FakeClock(Now, microsecondsPerReading: 2000)` test asserting a nonzero
  count would close it. The live path is observably right (56 to 61 ms through the CLI), so this strengthens a
  test rather than fixing a defect.
- Follow-up: a one-tick run bisected against a 600-tick one reports `intervalFrom: 1, intervalTo: 0`, an empty
  stretch read literally, though the walk did compare tick 0 and the answer is right. Cosmetic field pairing.
- Noted risk, already a follow-up from T9: `TheTrailsRunOutAt` assumes a recording hashes its own last tick
  (`econ run` always does). A recorder that stopped without one would bound the search at the last checkpoint
  instead - a narrower search, safe, but it would miss a divergence after it.

## 2026-12-16 - merge main into the branch before the pull request

CI on the branch head came in red on two jobs, both in areas this branch does not touch: the Windows job on
`ControlRequestFuzzTests.Serve_OfManyRequestsAtTheHeaderAndContentLimits_AnswersEachInsideThemAndRefusesEachPast`
(empty responses) and the macOS job on the gate's own self-test, whose nested test host crashed with
`ArgumentException: Destination is too short`. The branch was 52 commits behind `main`, which has since fixed
the served control path (`6131c8ff fix: let served client threads share the error writer safely`) and the
simulation-version refusals (`5e3982d7`), so `main` was merged in rather than treated as a failure of this
work. The same local full gate was green at the pre-merge commit, and `main`'s own CI is green at its head.

Five conflicts, all resolved as what both sides added, with no behaviour of either side dropped:

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: `main`'s file plus this goal's 16 declared members.
- `src/Economicon.Cli/EngineSuite.cs`: both `DisposeSnapshotDiff()` and `main`'s `DisposeSaveLoad()`.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the allocating-scenario list holds `SaveLoad` and then
  `SnapshotDiffName`, the order `Scenarios()` returns them in.
- `tests/Economicon.Persistence.Tests/SnapshotHost.cs`: both optional parameters (`maximumLiveEntityIds`,
  `checksStoreAccess`), both fields and both assignments.
- `src/Economicon.Cli/Verbs.cs`: both sides had added a file-format list independently - this goal's
  `FileFormat.All` (7 formats) and `main`'s `Verbs.Formats` (8, with `save.esav`). `main`'s is kept, since the
  save format belongs in it; `FileFormat.All` is deleted and `HelpCommand` and `HelpReport` read
  `Verbs.Formats`. With the two new verbs beside it, `Verbs.cs` then stood at 405 lines over the guard's 400,
  so the list moved to `Verbs.Formats.cs` (a partial, as `ContentCommand.Def.cs` and `EngineSuite.*.cs` do),
  leaving `Verbs.cs` at 390 lines. `Verbs.cs` also needed `using Economicon.Persistence;` that `main` added
  with the list and the merge dropped with it.

The notes for review grew by three that come from `main`, not from this work: `Economicon.Session`'s declared
API, the `Save.Bytes` golden, and the renamed test `Progress_ReadWhileASaveIsWritten_RisesToTheSavesOwnByteCount`
(m2-saves, reason in that goal's progress.md).

Gate after the merge: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 45.5s (build 17.8s, fast tests 23.2s,
guard scan 4.4s). The full gate follows.

## 2026-12-16 - the gates at the merge commit (a52dbeb8)

- `pwsh -NoProfile -File scripts/check.ps1 -Full` here: **GREEN in 794.2s** (build 37.8s, tests (all) 753.3s,
  guard scan 3.1s), with the four notes this goal's own entries give reasons for. The three notes that came in
  with `main` are gone from the list: the guard compares against `main`, and after the merge those files no
  longer differ from it.
- The game repo's gate, built against this worktree (`$env:EngineRoot` pointed here, its own forwarding
  `scripts/check.ps1`, run from that repo so the gate takes it as the repo under check): **GREEN in 10.6s**
  (build 4.8s, tests (all) 5.6s, guard scan 0.1s). `src/Game/obj/project.assets.json` names this worktree, so
  the reference really is this engine; `git status` in that repo is clean before and after, so no file there
  changed.

## 2026-12-16 - CI at the merge commit, and the summary

Run 49815270140 at `a52dbeb8`: the Linux and Windows check jobs, `native-aot` and all three `multi-peer` jobs
green. `check (macos-latest)` was cancelled by the hosted queue, so only three of the four hash trails reached
`compare-trails`, which failed on "Expected 4 trail files, 3 arrived". The three that arrived are the same
bytes (sha256 D7589B6F...), so nothing points at a real disagreement. `gh run rerun` is outside the set an
agent may run, so this commit re-runs the whole workflow at the new branch head instead; its result is recorded
below and in the summary.

## 2026-12-16 - CI at the branch head (9c37e012)

Run 49825480791 repeated run 49815270140 exactly: Linux check, Windows check, `native-aot` and all three
`multi-peer` jobs green (macOS included), `check (macos-latest)` cancelled about fifteen minutes in with no
step and no log, and `compare-trails` red only on "Expected 4 trail files, 3 arrived". The three trails that
arrived agree to the byte. The same macOS job ran 35 minutes and passed on `main` at `5e3982d7` this morning,
so this is the hosted macOS queue, not this work; macOS also built and ran the engine in `multi-peer
(macos-latest)` on both runs. `gh run rerun` needs the owner, so the summary asks him to re-run that one job
on the pull request, whose `pull_request` event is itself a fresh attempt at it.

## 2026-12-16 - CI green on the pull request

Pull request 43's own run (49836793744, head `4ce28b04`) is green on every job: the Windows, Linux and macOS
ARM64 checks, `native-aot`, all three `multi-peer` jobs and `compare-trails`, whose four trails agree to the
byte. The macOS check ran its full 40 minutes there, which settles the two earlier cancellations as the hosted
queue rather than anything in this work. The push run at the same commit (49836758941) passed every check and
the comparison too, and is red only because `multi-peer (macos-latest)` was dropped the same way. The summary's
*Before you merge* no longer asks for a re-run.

- 2026-12-16 (orchestrator): the served-world test helper now waits up to 30 s for the server to publish its connection file (was 5 s), and fails at once if the server thread dies first. A slow macOS CI runner and a busy PC both missed 5 s; shutdown waits are unchanged. Owner review: a longer startup wait in a test.
