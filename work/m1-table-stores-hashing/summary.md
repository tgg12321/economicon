# World data you can check for a match

## For the owner
**What changed for you:**
- The world keeps its data in tables and fingerprints each one at every step
- Windows, Linux and Mac make the same fingerprints from the same data
- Data no step changes is skipped; mods add their own data the same way

**Before you merge:**
- 24 decisions I made are listed below; reverse any you disagree with
- The big-table speed baseline was recorded on a busy PC; redo it in a quiet window if you want

## Details

### What was built

`Economicon.Sim` has one store interface, `IStateStore` (ID, `WriteBytes`, `Hash`, `HashCount`), and
`TableStore`: dense struct-of-arrays columns of `long` or `Fixed64`, one plain array per column, a fixed row
count, and columns handed out as spans with no copy (`Read<T>(column)`, `Write<T>(column)`). A store writes a
fixed byte form (version 1: a small header with the row count and each column's type, then each column's
block as it is in memory, little-endian; a big-endian host cannot make a table) and its hash is xxHash3
(`System.IO.Hashing`, seed 0) over exactly those bytes, fed in place. No public API line names a type of the
hashing package. A store that was not written since its last hash returns that hash and is not hashed again;
`HashCount` shows it.

In a world, a module registers a table with `ModuleBuilder.AddTableStore(id, rowCount, columnTypes)`; the
world makes and owns it (`World.GetStore(id)`), and two stores under one ID fail the load naming the ID and
both modules. A system declares `Reads` and `Writes` on its `SystemDeclaration`. A checking world
(`WorldBuilder.ChecksStoreAccess`, on unless the host turns it off; `econ bench` turns it off) throws
`StoreAccessException` naming the system, the store and the access on an undeclared read, a write to a
read-only store, an undeclared write, or a write outside a granted system's run. Stores a system declared to
write are marked written when its run ends. At the close of every hash tick (`WorldBuilder.HashInterval`,
default every tick) the world records every store's hash in `World.HashTrail`, a ring of
`WorldBuilder.HashTickCapacity` hash ticks (default 256), read as (tick, store ID, hash), oldest tick first
and stores in ordinal ID order. `World.FinalStateHash()` combines the latest hash tick's hashes.

`econ bench` gained `engine:hash-load` (a table of 1,000,000 rows × 4 columns written and hashed every tick,
beside a second table no tick writes), with budget 3.3 / 4.8 / 6.9 ms (median / 99th percentile / slowest
tick) and a first baseline for this PC. `econ bench --json` carries per scenario `counts` (here
`unwrittenStoreHashCount`), and for scenarios that run a world `finalStateHash` and `storeHashes`.
`testmods/TestMod` has a `StockroomModule` with its own table `testmod:stock` and a system that declares and
writes it, through the public API alone.

**How to see it working:**

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~HashTrail"
dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~WorldStoreAccess"
```

The suite for the owner's check is `engine`. Run in this session (Release, this PC, other lanes running):
exit 0, all seven scenarios in budget at 0 bytes; `engine:hash-load` median 1,661,300 ns, `produced`
`0xDB34E59C3CEE6BE5`, `counts.unwrittenStoreHashCount` 0. The two world scenarios report `finalStateHash`
`0x2D06800538D394C2` (the hash of no bytes) and an empty `storeHashes`: no engine scenario's world registers a
store yet (a follow-up below). The byte-form decision record with its measurements is in `progress.md` under
T1; the hash test turning red on a one-byte change is under T3.

CI on the branch head before this summary, `b3de052`: green on Windows x64, Linux x64, macOS ARM64 and
NativeAOT, https://github.com/tgg12321/economicon/actions/runs/48366937633. `../tradegame-game`'s full gate
against this worktree: `GREEN in 10.6s` with that repo unchanged (T9). `Economicon.Sim` and TestMod build
clean under the six determinism rules with no suppression (T9).

### The adversary's verdict

**SHIP**, round 2, at `9b40de7`, no disagreements. Round 1 (at `ca599e6`) was FIX FIRST with one finding: no
test held the rule that a store a system names in both `Reads` and `Writes` is its to write. T10 added the
adversary's probe test; in round 2 the adversary re-applied the mutation itself (1 failed, 215 passed),
reverted it (216 passed), and confirmed the fix touched nothing under `src/` and no process, budget, baseline
or existing test. Its own full gate at `9b40de7`: `GREEN in 179.0s`. Round 1's probes that held: ring wrap at
capacities 1 to 16, module order reversed, 0-row and 0-column stores, two worlds on two threads, a NativeAOT
publish with the same hashes as the JIT build, six mutations killed.

### The assumptions you can reverse

24, in full in `questions.md` as A1 to A24. No question is waiting on you.

1. **A1** - Proof that needs this PC or the build server is recorded output, not a test.
2. **A2** - `hash-load` got its baseline once it had its finished shape (T4), not at the spike.
3. **A3** - The closing gates are spread over the tasks that cause them; no task only re-runs gates.
4. **A4** - Tasks that needed `m1-world-schedule` started out marked as waiting on that lane.
5. **A5** - The byte form is design §6's: a header, then each column as it sits in memory, hashed in place.
6. **A6** - Column types are exactly `long` and `Fixed64`; anything else throws when the table is made.
7. **A7** - A store counts as written whenever a caller is handed a column to write to.
8. **A8** - Columns are declared as a list of types and reached by number, with the type checked exactly.
9. **A9** - A store hands over its bytes through `WriteBytes(IBufferWriter<byte>)`; `Hash()` sits beside it.
10. **A10** - On a big-endian machine a table refuses to be created (no test: no such machine runs them).
11. **A11** - A bench scenario reports its own whole-number counts under `counts` in the JSON.
12. **A12** - `hash-load`'s budget is 3.3 / 4.8 / 6.9 ms, about twice what this PC measured (tightened).
13. **A13** - `HashCount` is on the store interface, so every kind of store shows the skip.
14. **A14** - A module asks for a table by ID; the world being built makes it and owns it.
15. **A15** - A system lists `Reads` and `Writes`; a store in `Writes` may be read too.
16. **A16** - Every world checks store access unless its host turns that off; `econ bench` turns it off.
17. **A17** - A store changes only inside a system that declared the write; a host may read between ticks.
18. **A18** - The trail is one tick number per hash tick and one hash per store, read by index, oldest first.
19. **A19** - The trail keeps the latest 256 hash ticks unless the host names another capacity.
20. **A20** - With an interval above 1, hash ticks are multiples of it from tick 0, taken as the tick closes.
21. **A21** - The final state hash is xxHash3 over the latest hash tick's store hashes in ID order.
22. **A22** - The report fields are `finalStateHash` (a string) and `storeHashes` (an array in ID order).
23. **A23** - `FinalStateHash()` throws until the world has closed one hash tick.
24. **A24** - TestMod's table and system live in a module of their own, beside the workshop's.

### The decision records

Each is in `progress.md` with its options, sources and measurements.

- **The byte form and how it is hashed** (T1): design §6's form fed to the hash in place, 1.56 to 1.74 ms a
  tick against 3.9 to 7.8 ms for a copy, a per-value encoder or varints; the same bytes as the portable encoder.
- **How columns are declared, read and written** (T2): `Read<T>`/`Write<T>` by column number, not typed
  handles or a call pair per type; the three cost the same.
- **How a store hands over its byte form** (T3): `IBufferWriter<byte>`, not a span to fill or a `Stream`.
- **How a scenario's extra number reaches the report** (T4): `BenchmarkScenario.Counts`, a name-to-number map.
- **How a module registers a table, and who makes it** (T5): the builder makes it for the world being built.
- **How a system declares reads and writes** (T6): two ID lists on `SystemDeclaration`, no reflection.
- **How the access check is switched** (T6): a builder property, on by default; no compile switch, no static.
- **A write outside the granted system's run** (T6): spans cannot outlive the run (compiler), asking for write
  access outside a run throws under the check, and declared writes are marked when the run ends.
- **The trail's layout, read, order and default capacity** (T7): 13 ns to record a hash tick of 32 stores.
- **Which ticks are hash ticks, and where the hashes are taken** (T7): multiples of the interval, at tick close.
- **How store hashes are combined** (T8): xxHash3 over the hashes, not a sum or exclusive-or.
- **The report fields for a world's hashes** (T8): an ordered array, not an object keyed by ID.

### Notes for review

From `check.ps1 -Full`, each with its reason:

- `quality/Packages.props` (two notes: the file, and its added line): `System.IO.Hashing` 10.0.15, the package
  the owner granted for xxHash3, at the version of the runtime the pinned SDK brings.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the public members this goal adds (stores, the byte form and
  hash, registration, declared access, the trail, the final state hash).
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: `BenchmarkScenario.Counts` and `StateHashes`, how a scenario
  (the engine's or a mod's) hands the report its counts and a world's hashes.

Not listed by the scan, worth knowing:

- `benchmarks/baselines.jsonl`: one added line, `hash-load`'s first baseline; no existing entry changed.
- T4 renamed three tests and changed their hash constants because the scenario now hashes a table's byte form
  instead of one bare block (`HashLoadTests`, `EngineSuiteTests`); nothing they held was dropped.
- `src/Economicon.Cli/BenchOptions.cs` is `BenchCommand.cs`'s option parsing split out while merging
  `origin/main` (commit 5650230); behaviour unchanged, and the reason was not written down at the time.

### Questions still parked

None.

### Follow-ups

- Re-record `hash-load`'s baseline in a quiet window (the owner's; see *Before you merge*).
- No engine or TestMod bench scenario's world registers a store, so `econ bench --json` shows an empty
  `storeHashes`, and the trail is readable from code only until M2's `inspect`.
- Inside a world the skip follows declared writes, not values: a store whose system declared the write and
  ran is hashed again even when no value changed.
- A system may declare reads or writes on a store another module registered; a declared write there marks
  that store written every tick. goal.md leaves cross-module access out rather than forbidding it.
- `AddTableStore` accepts the default `NamespacedId` and an ID whose pack differs from the module's.
- `m1-entities` needs its own registration call for entity storage and a seam in `WorldStores` and
  `SystemStoreAccess`, which hold `TableStore` today; it also decides whether `StateHash.Of` stays.
- Column types beyond `long` and `Fixed64` (`int`, `EntityId`), each with its own type code.
- A table of more than 268,435,455 rows per column would overflow one span; refuse it at creation when
  something reaches that size. Adversary scale numbers: 4M rows 11.0 ms median, 8M rows 24.2 ms.
- The big-endian refusal has no test. `IStateStore` has no column count. `WriteBytes` has no allocation test.
- `storeHashes` has no limit or paging; `econ bench --against` carries no `produced`, `counts` or hashes;
  the report does not say whether a world checks access.
- Hashing time at tick close is in no system's time and no profiler zone.
- The final state hash is not kept per hash tick; per-store hash intervals are not built (goal.md, *Out*).
- A rule against unsafe code that keeps a pointer into a store, for mods.
- Three scenarios format `0x` hashes with their own copy of the format.
- `../tradegame-game` imports the main checkout's package list whatever `EngineRoot` says; harmless until a
  game references `Economicon.Sim`.
- The full gate takes about 19 s longer than `main` did before this goal (194.8 s to 214.0 s, busy PC).

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 206.8s` (build 17.0s, tests (all) 183.0s, guard
scan 6.7s), four notes, at `30e78f1`; the commits after it change only this goal's notes.
