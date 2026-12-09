# M1 core sim runtime: a world that ticks the same way on every machine, with any number of threads

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-06, drafted by Claude; approved by the owner on 2026-12-06 ("Im fine with your recommendations on those questions": the breakdown and its order, the economy-scale size, and provisional speed budgets that agents settle by measurement)
- **Amended:** 2026-12-07 by the owner: a plain-language *For the owner* section is added for him to read, and agents ask him only about choices that clear the new bar (workflow doc, *Stop for the owner*); *Owner decides* records his two answers on `Fixed64` rounding and the `DMath` list and gains the significant-trade-off item
- **Amended:** 2026-12-09 by the owner ("go ahead with your recommendations"): the children run in parallel lanes, up to five autopilots at once (see *Parallel lanes* under *Breakdown*); `m1-ci-hash-compare` is split out of `m1-acceptance`; the `System.IO.Hashing` package (MIT, Microsoft) is granted to `m1-table-stores-hashing` for xxHash3; new benchmark baselines may be recorded on a busy PC for now and re-recorded later in a quiet window
- **Repo:** economicon

## For the owner
**Name:** The game world, the same on every PC
**Summary:** The heart of the engine: a game world that moves forward step by step and can use many processor cores. Given the same start, it gives exactly the same result on any PC and with any number of cores, which multiplayer and replays depend on.
**You'll get:**
- A world that runs with identical results on Windows, Linux and Mac
- The same result whether it uses 1 core or 32
- Several worlds running side by side in one program
- Mods can add their own data and logic the same way the engine does
**Parts:**
- `m1-measurement`: Tools that prove the engine stays fast
- `m1-fixed-math`: Exact numbers and money on every PC
- `m1-rng-ids`: Repeatable random numbers and names
- `m1-determinism-analyzers`: Build checks for same-everywhere code
- `m1-world-schedule`: A world that runs in a set order
- `m1-table-stores-hashing`: World data you can check for a match
- `m1-entities`: Things that come and go in the world
- `m1-jobs`: Many cores, same result
- `m1-ci-hash-compare`: Same results checked on every system
- `m1-acceptance`: The full-size proof on every system

## Why
M0 gave the build its guarantees and the engine its logging, metrics and profiler. There is still no
simulation: no numbers that behave the same on every CPU, no world, no schedule, no storage, and no way to
use many threads without changing the result. Design §13 defines M1 as that core. Everything after it
(commands and saves in M2, content in M3, the games) stands on these pieces. So M1 must also prove they are
deterministic (the same inputs give the same result, bit for bit) and fast, before anything depends on them.
It also builds the two tools every later goal proves its speed with.

## Done when
- [ ] All ten child goals are merged and CI on `main` is green: Windows x64, Linux x64, macOS ARM64 and the
      NativeAOT job.
- [ ] **Threads.** A test runs the `core-load` world (see *Performance*) for at least 100 ticks with 1, 2, 8
      and 32 worker threads and gets the same hash trail each time. A hash is a short fingerprint of a
      store's bytes. The hash trail is every store's hash at every tick. The test runs in
      `check.ps1 -Full` and in CI on all three operating systems.
- [ ] **Many worlds.** A test advances 8 `core-load` worlds, seeds 1 to 8, together in one process on one
      shared pool of worker threads. Each world's hash trail equals the trail of the same seed run alone.
      No two seeds give the same trail.
- [ ] **Machines.** CI fails unless the `core-load` hash trail is byte-identical on Windows x64, Linux x64
      and macOS ARM64, and between the regular build and the NativeAOT build. progress.md links one CI run,
      on a throwaway branch, where a line that behaves differently per platform turned this check red.
- [ ] **Allocation.** After warm-up, 1,000 ticks of `core-load` allocate exactly zero bytes on every thread
      that runs simulation work, with 1 and with 8 worker threads. A fast test proves it at a smaller world
      size with the `Economicon.Testing` helper. `econ bench` reports it at full size.
- [ ] **Economy-scale numbers.** Tests add and multiply counts and money as `long` integers at the sizes in
      *Performance* and get exact results. Every `Fixed64` operation, and every engine helper for `long`
      money, whose result does not fit fails with an error that names the operation. None wraps around
      silently, in any build.
- [ ] **Benchmarks.** `econ bench` on the M1 suite exits 0 on the owner's PC. Every scenario in the
      *Performance* table has a stored baseline for that PC. A test shows the verb exits 1 when a scenario
      is slower than its baseline by more than the regression budget.
- [ ] **Analyzers.** For each of the six rules design §5 lists under "Custom analyzers, due in M1", a test
      builds a tier L project that breaks the rule, and the build fails with that rule's ID.
      `Economicon.Core`, `Economicon.Sim` and `testmods/TestMod` build clean under all six.
- [ ] **Mods.** `testmods/TestMod` references only the engine's public API. It registers a module with its
      own ID, version and one dependency; a table store; an entity component; a system placed after one
      system of another module and before a second, by ID; and a bench scenario. A test shows the system
      runs in that place, the store is in the hash trail, and the scenario is in the `econ bench` report.
      No engine file names the mod.
- [ ] **Visibility.** `econ info --json` lists `Economicon.Sim` with tier `L`. For each world scenario,
      `econ bench --json` reports the order the systems ran in, each system's tick time (median, 99th
      percentile, maximum) and the final state hash.
- [ ] `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built against `main`, with no file in that
      repo changed.

## Scope
**In** (the M1 row of design §13, nothing more):
- `Fixed64` (fixed-point numbers, Q32.32: 32 bits before the point, 32 after) and `DMath` (math that gives
  the same bits on every machine).
- A counter-based random number generator: each draw is computed from (world seed, system, entity or chunk,
  tick), so no generator is shared between threads.
- IDs: the namespaced ID (`pack:name`) and the per-world entity ID.
- `World` and `WorldBuilder`; modules with an ID, a version and dependencies.
- The schedule: six phases per tick, and before/after ordering between systems.
- The job scheduler with ordered reductions (partial results combined in a fixed order).
- Table stores (dense arrays) and our own entity tables; command buffers for spawning and removing entities.
- Per-store hashing and the hash trail.
- The six custom determinism analyzers, and the generator for typed log calls (design §9).
- `econ bench` with stored baselines, and the allocation-test helper in `Economicon.Testing`.
- Three new projects, each created by the child that first needs it (design §3): `Economicon.Testing`,
  `Economicon.Analyzers`, `Economicon.Sim`.

**Out:**
- M2: actions, commands and their validation, sim events, sessions, the command log, snapshots, saves,
  replays, diff, bisect, invariants, `econ run`, `sweep`, `replay`, `diff`, `bisect`, `inspect`, `serve`,
  `report.json`, failure bundles, state queries, field images, watches.
- M3: content packs, defs, the content database, the content fingerprint, hot reload, the rules layer.
- M6: the mod loader and the mod SDK package. Until then a mod is handed to `econ` in-process, as in M0.
- All presentation (M4, M5), and publishing sim data to presentation buffers (design §4.2).
- Running two systems at the same time. Design §4.4 keeps that for later, if a benchmark shows the need.
- Systems that run every N ticks (design §4.2). The M1 row does not name them.
- Source-generated module registration tables (design §4.6). In M1 a module registers its parts by hand in
  `Register`; nothing scans with reflection.
- Hitch capture, a human-readable console log, and downsampling of old metric data. No M1 item or exit
  criterion needs them. `work/m0-diagnostics/summary.md` places hitch capture in M2.
- A sample game. `core-load` and the other scenarios are synthetic loads with no game meaning.
- Removing the old benchmark program and its tests. The gate flags a removed project and removed tests, so
  that is the owner's call after `m1-measurement`.
- Left for the owner from the M0 summaries, not part of M1: the JIT setting for a game's own program; a
  game's Release build picking up the engine's Debug build; `econ diag`'s missing error path; CI job time
  limits; the `GC.Collect` overloads that are not banned.
- Any change to `tradegame-game` beyond keeping its gate green.

## Decisions already made
- **All M1 engine code is tier L** (must match on every machine): no `float` or `double` in state or
  arithmetic (design §5, principle 6).
- **`Fixed64` is Q32.32, for prices, rates and ratios. Counts and money are `long` integers.** Overflow
  fails, it never wraps (design §5).
- **Our own job scheduler**: a fixed worker pool, chunks of constant size never sized by core count, partial
  results combined in chunk order, no shared random generator (design §4.5).
- **Our own storage**: struct-of-arrays tables and archetype entity tables iterated in entity ID order.
  State holds IDs, never object references. No `Dictionary` or `HashSet` iteration in sim logic (design §4.3).
- **The six phases** are `ApplyCommands → PreUpdate → Update → PostUpdate → ApplyStructuralChanges →
  Publish`. Systems run one after another. Order inside a phase comes from before/after constraints, ties
  broken by ID. A cycle is a load error (design §4.4).
- **Structural changes go through command buffers**, applied sorted by (system order, entity ID, sequence)
  (design §4.4).
- **Hashes are xxHash3, one per store.** A store that no system wrote since its last hash is not hashed
  again (design §6).
- **A module has a stable ID, a version and declared dependencies** (design §4.6).
- **No static mutable state; a `World` owns its clock, random root, ID allocator, log scope and metrics**
  (principle 4). **No reflection-based code** (principle 8).
- **`Economicon.Core` and `Economicon.Sim` read no wall clock.** The host hands in a `TimeProvider`, as the
  profiler does since M0.
- **Typed log calls are written by a generator in `Economicon.Analyzers`** (design §9; owner, 2026-12-06).
- **Performance is measured on the owner's PC** (Ryzen 9 9950X3D, design §9). Allocation tests are exact.
- **Developer-loop time is judged in minutes, not seconds** (owner, 2026-12-05).
- **We build these ourselves** (design §11). A new package is an owner decision, granted per child.
- **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*).

## Approach
Tools first, then numbers, then rules, then the world from the bottom up, then the proof.
1. Measuring tools come first, so every later child proves its budget the same way (principle 10).
2. Numbers come before anything built on them (design §5 asks for exactly that).
3. The analyzers come before `Economicon.Sim` exists, so the sim code is written under them from day one.
4. World and schedule, then stores and hashing, then entities, then threads. Each child ends with something
   that runs and can be hashed or timed.
5. The last child runs the whole thing at full size and wires the cross-machine checks into CI.
Rejected: one large "sim runtime" goal (M0's first goal grew from 9 tasks to 24); starting with the world
and adding the numbers later (design §5 forbids building on unproven numbers).

## Performance
Every number is measured on the owner's PC in a Release build by `econ bench`. Every scenario also allocates
exactly zero bytes per tick after warm-up. The design gives the frame budget (6.9 ms), the hitch line
(13.9 ms), the entity range (10⁴ to 10⁶), the thread counts and many worlds per process (64 in its M1 row, lowered to 8 by the owner on 2026-12-06). It gives no tick budget and
no world size for M1, so most numbers below are provisional. The owner approved them on 2026-12-06 as
provisional: each child measures its scenario early. A provisional budget that is met stands. One that
cannot be met is parked as a question with the measurements, and the tasks that do not depend on it go on.
A child may tighten a provisional number from its measurements, never loosen one.

| Child | Scenario (one tick) | Budget | Where the number comes from |
|-------|---------------------|--------|-----------------------------|
| 1 `m1-measurement` | `diag-load`, run by `econ bench` | median ≤ 200 µs, 99th percentile ≤ 400 µs, maximum ≤ 2 ms | approved M0 goal |
| 1 `m1-measurement` | regression budget, all scenarios | fail when median is over baseline by 10 %, or 99th percentile by 25 % | provisional (owner, 2026-12-06) |
| 2 `m1-fixed-math` | `fixed-math`: 1,000,000 overflow-checked `Fixed64` multiply-and-add, 1 thread | median ≤ 6.9 ms | provisional (owner, 2026-12-06) |
| 3 `m1-rng-ids` | `rng-draws`: 1,000,000 draws, one stream per entity, 1 thread | median ≤ 6.9 ms | provisional (owner, 2026-12-06) |
| 4 `m1-determinism-analyzers` | generated typed log call; `diag-load` unchanged | 0 bytes per call; `diag-load` still in budget | design §9; approved M0 goal |
| 5 `m1-world-schedule` | `schedule-load`: 200 systems that do nothing | median ≤ 50 µs, 99th percentile ≤ 100 µs, maximum ≤ 1 ms | provisional (owner, 2026-12-06) |
| 6 `m1-table-stores-hashing` | `hash-load`: one table store of 1,000,000 rows × 4 columns of 8 bytes, written and hashed | median ≤ 6.9 ms; an unwritten store is hashed 0 times (a count) | provisional (owner, 2026-12-06) |
| 7 `m1-entities` | `entity-load`: 100,000 entities, one system updates one component of each, 1,000 spawns and 1,000 removals | median ≤ 1 ms, maximum ≤ 6.9 ms | provisional (owner, 2026-12-06) |
| 8 `m1-jobs` | `jobs-load`: an ordered reduction over 1,000,000 elements | median with 8 threads ≤ half the median with 1 thread | provisional (owner, 2026-12-06) |
| 9 `m1-acceptance` | `core-load` (below), 8 threads | median ≤ 4 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms | provisional (owner, 2026-12-06) |
| 8 `m1-jobs` | diagnostics with 8 `core-load` worlds on one pool, zone capture off and on | the cost added to the whole process's tick, not per world, inside one budget the child measures and proposes | owner, 2026-12-06 |

**`core-load`** is a synthetic world with no game meaning (shape provisional, owner 2026-12-06): 100,000
entities in 4 archetypes (an archetype is the set of entities that have the same components); 10 systems
that each visit every entity once with `Fixed64` arithmetic and one random draw, in parallel chunks; one
table store of 65,536 rows; 1,000 spawns and 1,000 removals per tick; every store hashed every tick.

**Economy-scale sizes** (owner, 2026-12-06): sums and products up to 10¹⁸ in minor units, for
example 10 billion units at 1,000,000.00 each. `long` holds about 9.2 × 10¹⁸.

Developer-loop time: no new limit. The gate's existing rule stays (each fast test at most 1 s). Each child's
summary states the full gate's time before and after.

## Moddability
There are no content packs until M3 and no mod loader until M6. So in M1 a mod is a C# assembly that sees
only the public API, handed to `econ` in-process. `testmods/TestMod` plays that part. What it reaches:
- **Numbers, random draws, IDs:** the same public types the engine uses. A mod's IDs are `pack:name`.
- **Analyzers:** a mod project that sets a tier builds under the same six rules, and the log generator works
  in it.
- **Modules:** a mod is a module with its own ID, version and dependencies, registered through the same
  `IModule` call as engine code.
- **Schedule:** a mod places a system before or after any other system by ID. No list is edited.
- **Storage:** a mod registers its own table stores and entity components. They are hashed like any other.
- **Command buffers and jobs:** a mod's system spawns and removes entities and runs ordered reductions
  through the same calls.
- **Benchmarks and tests:** a mod adds its own bench scenario with its own baseline, and uses the
  allocation helper in its own tests.
- Engine numbers a mod or game would tune (chunk size, hash interval, ring sizes) are passed in by whoever
  builds the world, so they can move into content in M3 without a rewrite.
- No hooks, callbacks or options are added for modders.
- Not in M1: a mod removing or replacing another module's system. The design does not describe it.
Proof: the **Mods** item in *Done when*, and one such item in every child.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** every implementation choice the design leaves open,
with a decision record: internal naming, file layout, public type and member names, data layouts, the
random algorithm, chunk sizes, how hashes reach CI, how a module's version is written, which `econ` verb
prints what beyond the items above.
**Owner decides (park in questions.md):** loosening any budget, provisional or not; any new package; any owner-controlled file a
child's goal.md does not grant; anything that weakens a check; re-recording a baseline; any departure from
the design; the diagnostics budget's number; a design decision with a significant trade-off that is costly
to change later (workflow doc, *Stop for the owner*). Decided by the owner on 2026-12-06: diagnostics are
budgeted for the whole process per tick, never per world; many-worlds work has no speed target until
`econ sweep` exists (M2). Decided by the owner on 2026-12-07: `Fixed64` rounds to nearest, ties to even,
for every inexact result; `DMath` ships `Abs`, `Sign`, `Min`, `Max`, `Clamp`, `Floor`, `Ceiling`, `Round`,
`Truncate`, `Sqrt`, `Exp`, `Log`, `Pow`, and any other function is added by a later goal that needs it
(recorded in `m1-fixed-math`'s goal).

## Risks and unknowns
- **Goal growth.** M0's first goal grew from 9 tasks to 24. Each child here has an explicit Out list.
- **Timing noise.** M0 saw the 99th percentile swing 175 to 212 µs and the maximum 487 to 992 µs on
  unchanged code. A regression budget on noisy numbers either flakes or means nothing. `m1-measurement`
  measures the spread before it builds the comparison.
- **Fixed-point speed and range** (design risk 8). `m1-fixed-math` measures before anything is built on it.
- **`Economicon.Analyzers` is a new kind of project** (compiler plug-ins). How it builds under the repo's
  shared settings, and how its analyzers reach every tier L project, is unproven. Spike first in that child.
- **The hash needs each store's bytes in one fixed form**, and M2's snapshots reuse that form (design §6).
  `m1-table-stores-hashing` fixes it early; a wrong choice costs M2.
- **The xxHash3 library**: design §11 calls it part of .NET, but no `System.IO.Hashing` file is in the
  .NET 10.0.15 runtime folder on the owner's PC. It probably needs a package line, which is an owner grant.
- **32 threads on a small CI runner** will be slow. The sweep's world size in CI may need to be smaller
  than on the owner's PC; equality is what CI proves, not speed.
- **The job scheduler lives in tier L `Economicon.Core`**, where `Environment.ProcessorCount` is banned. The
  default thread count (cores − 1, design §4.5) must come from the host.
- **Many worlds on one pool**: found late if only the last child tries it. `m1-jobs` runs two worlds on one
  pool as an early task.
- **Agent rules mention tools that M1 replaces** (`.claude/rules/performance.md`, `tests.md`,
  `determinism.md`). Agents cannot edit them. The owner updates them as each child lands.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <the M1 suite> --json`: exit code 0, and
   every scenario in the *Performance* table is listed with its numbers and its baseline.
3. `dotnet run --project src/Economicon.Cli -- info --json`: `Economicon.Sim` shows tier `L`.
4. GitHub Actions on `main`: the three OS jobs, the NativeAOT job and the hash comparison are green.
5. Add `double x = 1.5;` to a method in `Economicon.Sim` and build: an analyzer error. Revert.
6. Read each child's `summary.md`: numbers, assumptions, follow-ups.

## Breakdown
The first child, `m1-measurement`, was started on 2026-12-06 under the owner's delegation with its three measurement tolerances provisional (its goal.md says how agents settle them). The owner approved the epic and its provisional numbers the same day.
1. `m1-measurement` (feature): the allocation-test helper in a new `Economicon.Testing`, and `econ bench`
   with stored baselines and a regression check; `diag-load` is its first scenario. Takes the M0 follow-up
   on how allocation tests stay exact. Proves the exit criterion "benchmark baselines recorded" (the store
   and the first baseline; every later child adds its own scenario and baseline). Expected owner files: the
   declared API files. Depends on —.
2. `m1-fixed-math` (feature): `Fixed64` and `DMath`, overflow that always fails, and the economy-scale
   tests. Proves "economy-scale numbers do not overflow". Expected owner files: the declared API files.
   Depends on `m1-measurement`.
3. `m1-rng-ids` (feature): the counter-based random generator, the namespaced ID and the per-world entity
   ID allocator. Proves no exit criterion alone; the thread and world checks rest on it. Expected owner
   files: the declared API files. Depends on `m1-measurement`, `m1-fixed-math`.
4. `m1-determinism-analyzers` (feature): the new `Economicon.Analyzers` with the six rules of design §5 and
   the generator for typed log calls (M0 follow-up). Proves the **Analyzers** item above. Expected owner
   files: `quality/Packages.props` (the compiler packages analyzers are written against),
   `quality/Economicon.props` (run the analyzers in tier builds), the declared API files. Depends on
   `m1-fixed-math`.
5. `m1-world-schedule` (feature): the new `Economicon.Sim` with `World`, `WorldBuilder`, modules, the six
   phases, system ordering and each system's tick time; the tick samples the metrics (M0 follow-up: the
   driver's job leaves `DiagLoad`). Proves no exit criterion alone; first real tick. Expected owner files:
   the declared API files. Depends on `m1-rng-ids`, `m1-determinism-analyzers`.
6. `m1-table-stores-hashing` (feature): the one store interface, table stores, systems' declared reads and
   writes checked in debug and test runs, xxHash3 per store, the hash trail. Proves no exit criterion
   alone; every equality check needs it. Expected owner files: `quality/Packages.props` (the hashing
   library, if it is a package), the declared API files. Depends on `m1-world-schedule`.
7. `m1-entities` (feature): archetype entity tables iterated in entity ID order, command buffers for
   spawning and removing, entity storage in the hash trail, the `entity` field on log lines. Proves no
   exit criterion alone. Expected owner files: the declared API files. Depends on
   `m1-table-stores-hashing`.
8. `m1-jobs` (feature): the job scheduler (fixed chunks, ordered reductions, per-chunk random streams, many
   worlds sharing one pool), with the M0 follow-ups for threads: worker thread IDs in the trace, log
   context per thread, log file writes off the tick thread; and the diagnostics cost model the owner chose on
   2026-12-06 (design §9): zones recorded only while a capture is on, metrics kept in plain per-world fields
   and published every N ticks instead of per change, tick-path logging rate-limited, and one budget for the
   whole process measured with 8 worlds, capture off and on. Proves "1/2/8/32-thread hash equality".
   Expected owner files: the declared API files. Depends on `m1-entities`.
9. `m1-acceptance` (feature): `core-load` at full size with its baseline; 8 worlds in one process; points
   the cross-machine hash comparison from `m1-ci-hash-compare` at the `core-load` hash trail. Proves
   "8 worlds in one process" (64 in the design, lowered by the owner on 2026-12-06), "cross-arch equal hashes in CI" and "a steady-state tick allocates
   nothing". Expected owner files: `.github/workflows/*.yml`, the declared API files. Depends on `m1-jobs`,
   `m1-ci-hash-compare`.
10. `m1-ci-hash-compare` (feature, added 2026-12-09, split out of `m1-acceptance`): the CI checks that compare
   a deterministic output across the three operating systems and between the regular and NativeAOT builds
   (with the M0 follow-up on line endings in compared output), first proven on what exists on `main` (the
   `Fixed64`, `DMath` and random-draw results), and the nightly benchmark job. `m1-acceptance` later feeds it
   the `core-load` trail. Depends on `m1-rng-ids`.

### Parallel lanes (owner, 2026-12-09)
Up to five autopilots run at once, each in its own worktree. Order of merging to `main` still follows the
dependencies above, but a child may **start** before the children it depends on are merged, when most of its
work does not need them:
- An empty `Economicon.Sim` project (tier L, with its test project) is put on `main` first, so the children
  that add to it do not each create it.
- `m1-world-schedule` starts without waiting for `m1-determinism-analyzers`; it merges `main` and fixes what
  the analyzers find once they land.
- `m1-table-stores-hashing` builds the store interface, table stores, the fixed byte form and hashing on their
  own; its tasks that need the `World` (registering stores, declared reads and writes, the per-tick hash
  trail) come last.
- `m1-jobs` builds the scheduler in `Economicon.Core` on its own; its tasks that need a world with stores
  (many worlds on one pool, thread-count hash equality) come last.
- `m1-ci-hash-compare` starts at once.
- `m1-entities` starts once `m1-world-schedule` and `m1-table-stores-hashing` are on `main`; `m1-acceptance`
  once everything else is.

A task that needs another child's work merges `origin/main` first. If that work is not on `main` yet, the
task is marked blocked with the reason "waits on `<child>` reaching main" (not an owner question); the
orchestrating session restarts the autopilot when it lands. Speed budgets measured while other lanes run are
judged as measured: a pass stands; a miss is re-measured once the PC is quieter before it counts.
