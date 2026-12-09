# The full-size proof: the `core-load` world, the same on every machine, with any number of threads and eight worlds at once, allocating nothing

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09 by Claude from the approved epic's Breakdown, approved under the owner's delegation of children that follow the epic (2026-12-05, reconfirmed 2026-12-08: "work through the rest of m1 and we will reconvene"; 2026-12-09, approving the parallel lanes: "go ahead with your recommendations", and "just proceed and i will review your decisions after the fact"). The epic reserves one choice for this child, the diagnostics budget's number if this goal has to measure it (see *Decisions already made*). No other choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only that number and the guardrails
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** The full-size proof on every system
**Summary:** Runs a large made-up world to prove the engine's promises hold together: the same result on Windows, Linux and Mac, with 1 core or 32, and with 8 worlds at once. It also shows a running world takes no new memory and keeps to its time limit.
**You'll get:**
- The same result on Windows, Linux and Mac, checked on every change
- The same result with 1, 2, 8 or 32 cores, and with 8 worlds side by side
- A world of 100,000 things that usually steps in under a frame, no new memory
- Proof that mods add their parts the same way the engine does

## Why
By the time this child starts, every other M1 piece is on `main` and proven on its own: `Fixed64` and `DMath`, the
random streams and IDs, the analyzers, the world and schedule, table stores and hashing, entities and command
buffers, the job scheduler, and the CI comparison across machines. The M1 exit criteria (design §13: 1/2/8/32-thread
hash equality, 8 worlds in one process, cross-arch equal hashes in CI, a steady-state tick allocates nothing,
benchmark baselines recorded) are about those pieces working together at full size, and nothing yet runs them
together. This child builds the epic's `core-load` world and runs every whole-system proof on it. It feeds the world's hash trail
to the cross-machine comparison that `m1-ci-hash-compare` built, and claims every epic *Done when* item that no other child
owns, so the epic can close.

## Done when
- [ ] **`core-load` exists at full size.** `econ bench engine` has a scenario `engine:core-load` whose world has
      the epic's shape:
      - 100,000 live entities in 4 archetypes;
      - 10 systems that each visit every entity once in parallel chunks through the `m1-jobs` scheduler, with
        `Fixed64` arithmetic and one draw from a `RandomSource` stream per visit;
      - one table store of 65,536 rows;
      - 1,000 spawns and 1,000 removals per tick through command buffers;
      - every store hashed every tick.

      Every store is written by some system every tick: each component store or archetype table and the
      65,536-row table store. The hash interval is 1, so every store is hashed every tick through the normal
      hashing path. The rule that skips an unwritten store stays on. Its module registers through the same
      `IModule` call a mod uses. Whoever builds the world passes in the entity count, the spawns and removals
      per tick, the chunk size, the worker count and the hash interval. None of them is read from the machine.

      A fast test builds the world at a smaller size, with the counts it passes in stated in the test. It reads back:
      - 4 archetypes and 10 systems in the schedule;
      - the live entity count unchanged after each tick;
      - the passed-in number of spawns and removals per tick;
      - a per-tick hash count equal to the store count;
      - a hash trail that changes from one tick to the next.
- [ ] **Speed.** On the owner's PC (Release, 8 worker threads), `econ bench engine` measures `core-load` over at
      least 1,000 ticks after warm-up. It stays within the budget in *Performance*, at exactly 0 bytes per tick
      counted on the tick thread and every worker thread (see *Allocation*). A baseline for that PC is in
      `benchmarks/baselines.jsonl`. progress.md records the numbers and whether the PC was busy when they were
      taken.
- [ ] **Threads.** A test runs `core-load` for at least 100 ticks with 1, 2, 8 and 32 worker threads and gets the
      same hash trail each time. It runs in `check.ps1 -Full` (slow tier), and so in CI on Windows x64, Linux x64
      and macOS ARM64. It runs at full size on the owner's PC. CI may run it at a smaller entity count (see
      *Decisions already made*).
- [ ] **Many worlds.** A test advances 8 `core-load` worlds, seeds 1 to 8, together in one process on one shared
      worker pool for at least 100 ticks. Each world's hash trail equals the trail of the same seed run alone, and
      no two seeds give the same trail. It runs in `check.ps1 -Full`.
- [ ] **Allocation.** Fast tests measure 1,000 ticks of `core-load` after warm-up with the `Economicon.Testing`
      helper, one test with 1 worker thread and one with 8, at a smaller size. Each gets exactly 0 bytes on the
      tick thread and on every worker thread, and each stays within the gate's 1 s.
      - If `Allocation` cannot count worker threads yet, this goal extends it with a declared public member. The
        extension keeps the helper's refusal of a host or fixture that cannot give an exact count. A test shows it
        counts a byte allocated on a worker thread.
      - `econ bench`'s per-tick byte count (`ScenarioMeasurement` in `Economicon.Cli`) counts only the tick thread
        on `main` today. This goal extends it to the worker threads and keeps it exact, including its rule that a
        count above zero is confirmed by a second pass. The exception is if `m1-jobs` already extended it for
        `jobs-load`. A test shows the bench counts a byte allocated on a worker thread.
      - `econ bench engine --json` reports `core-load`'s bytes per tick at full size as 0, worker threads
        included.
- [ ] **Machines.** The CI comparison from `m1-ci-hash-compare` compares the `core-load` hash trail across
      Windows x64, Linux x64 and macOS ARM64, and between the regular build and the NativeAOT build. The trail
      covers at least 100 ticks, and progress.md states the seed and size. CI fails unless the trail is
      byte-identical.

      progress.md links one CI run on a throwaway branch where a platform-dependent line in a `core-load` system
      turned this check red, and the green run without that line. For example, a line that branches on
      `OperatingSystem.IsWindows()` or uses `Environment.NewLine`. Neither is banned in sim code, so the line
      needs no suppression. The throwaway branch is never merged. It is deleted once both runs are linked, or
      listed in the summary for the owner if the guard does not allow the delete.
- [ ] **Visibility.**
      - `econ info --json` lists `Economicon.Sim` with tier `L`. Add the entry if an earlier child has not. A test
        checks it, and the NativeAOT job checks it beside the existing check for `Economicon.Core`.
      - For every scenario of `econ bench engine --json` that ticks a `World` (`core-load` and the world scenarios
        the other children added), the report gives three things: the order the systems ran in, each system's tick
        time (median, 99th percentile, maximum), and the final state hash. The final state hash is one value folded
        in a fixed order from the last tick's trail entry, which holds every store's hash. Use the fold
        `m1-table-stores-hashing` shipped if there is one; otherwise choose a fold here and record it.
      - A test checks those fields for `core-load` at a smaller size. It also checks that the final state hash
        equals the fold of the last trail entry of the same seed and size, run outside the bench for the same number
        of ticks (warm-up plus measured; each bench pass starts a new world).
      - A test checks that the report of each other world scenario in the engine suite carries the three fields
        (slow tier if it needs full size).
- [ ] **A mod can use it.** One test builds a world from `core-load`'s module and `testmods/TestMod`'s module,
      with TestMod using the public API alone.
      - TestMod's module has its own ID, a version and one dependency by ID.
      - It registers a table store, an entity component, a bench scenario, and a system placed by ID after one
        system of another module and before a second.
      - The test shows the system runs between those two in the reported order, TestMod's store is in the hash
        trail, and the trail is the same with 1 and 8 worker threads.
      - A second test runs `econ bench` in-process with TestMod's scenarios handed in beside the engine's, and the
        `--json` report lists TestMod's scenario.
      - `git grep -in testmod -- src/` finds nothing, so no engine file names the mod. The output is in the
        summary.
- [ ] **The analyzers reach the sim.** `Economicon.Sim` and `testmods/TestMod` build clean under all six
      determinism rules. No `#pragma`, `SuppressMessage`, `NoWarn`, lowered severity or approved exception is used
      for any of them (`git grep` in the summary). progress.md records that adding `double x = 1.5;` to a method in
      `Economicon.Sim` fails the build with the `float`/`double` rule's ID, and that the line was then reverted.
- [ ] **Benchmarks.** `econ bench engine` in Release on the owner's PC exits 0. Every scenario the epic's
      *Performance* table names has a stored baseline for that PC, under the names the scenarios shipped with:
      `diag-load`, `fixed-math`, `rng-draws`, `schedule-load`, `hash-load`, `entity-load`, `jobs-load`,
      `core-load`, and the diagnostics scenario as *Decisions already made* settles it. A scenario with no baseline
      for this machine makes the run exit 1 (`BenchJsonReportTests`).

      The epic's item "the verb exits 1 when a scenario is slower than its baseline by more than the regression
      budget" is met by the existing test `ComparedBuildsTests.AHeadBuildAFifthSlowerThanTheBase_FailsTheScenarioSayingWhy_AndExitsOne`
      (`tests/Economicon.Quality.Tests`). Since `bench-ab`, a stored baseline is information only and a slowdown is
      judged with `--against`. The summary names that test, or the test that replaced it if it has changed.

      The summary lists each scenario with its numbers and its baseline line. progress.md holds the full `--json`
      report.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job, and the hash comparison with the `core-load` trail. The other nine M1 children are on `main`
      before this goal finishes; progress.md lists each merge commit. CI green on `main` after this goal merges is
      the owner's check.

## Scope
**In:**
- The `core-load` module, its 10 systems, its archetypes and table store, its passed-in size numbers, and the
  `engine:core-load` bench scenario with its baseline for the owner's PC.
- The thread-count sweep and the 8-worlds test on `core-load`, in `check.ps1 -Full` and CI. The smaller CI size
  is set in `.github/workflows/ci.yml` if the CI size rule applies.
- The allocation proof at 1 and 8 workers, and extending the `Economicon.Testing` helper to worker threads if it
  cannot count them yet.
- Extending `econ bench`'s per-tick byte count (`ScenarioMeasurement`) to the worker threads and keeping it exact,
  unless `m1-jobs` already did.
- Feeding the `core-load` hash trail to `m1-ci-hash-compare`'s comparison (three OS, regular and NativeAOT), and
  the throwaway-branch red run.
- `econ bench --json` reporting system order, per-system tick time and the final state hash for world scenarios.
  `econ info --json` listing `Economicon.Sim` as tier `L` if it does not yet, and the NativeAOT job checking it.
- TestMod's module joining a `core-load` world, and its scenario in the bench report.
- The diagnostics scenario, only in case (b) of *Decisions already made*.
- The leftover epic checks: the analyzers over `Economicon.Sim`, every epic scenario baselined, the full bench
  exiting 0, naming the regression-exit test, and the `tradegame-game` gate.
- Fixing a defect that `core-load` or these proofs reach in a merged child's code. Each fix is test-first and
  noted in progress.md.
- Decision records for:
  - where `core-load` lives;
  - its archetype and component layout, and which system writes each store every tick;
  - what each system computes;
  - how spawns and removals are chosen each tick;
  - how the trail reaches the CI comparison;
  - how worker-thread allocation is counted, in the helper and in the bench;
  - the final state hash's fold, if this goal chooses it;
  - the CI entity count and how it reaches the tests, if it differs;
  - in case (b), the diagnostics scenario's shape and the proposed budget.

**Out:**
- Building or redesigning what other children own: `World`, the schedule, stores and hashing, entities and command
  buffers, the job scheduler, the analyzers, the CI comparison mechanism and the nightly benchmark job. They are
  used as shipped. The exceptions are the bench byte count and the allocation helper extended above, and defect
  fixes.
- Changing the world or the budget of a diagnostics scenario that `m1-jobs` shipped (case (a) below). Any speed
  target for many worlds (none until `econ sweep`, owner 2026-12-06).
- 64 worlds (lowered to 8 by the owner, 2026-12-06).
- Every M2 item: `econ run`, `sweep`, `inspect`, snapshots, saves, replays, report.json. No new `econ` verb beyond
  the smallest output the CI comparison needs, if it needs one.
- Re-recording an existing baseline (the owner does that in a quiet window).
- Running two systems at the same time; systems that run every N ticks.
- Any game meaning for `core-load`.
- A mod loader: TestMod is handed to `econ` in-process, as in M0.
- A new project (the epic names only three, all created by earlier children).
- Removing the old benchmark program and its tests (the owner's call).
- Updating `.claude/rules/*.md` and `scripts/` (the owner's files).
- Any change to `tradegame-game`.

## Decisions already made
- **The `core-load` shape is the epic's** (provisional, owner 2026-12-06), quoted in *Performance*. It has no game
  meaning.
- **`core-load` is tier L engine code** built under the six rules, in an existing tier L project (default
  `Economicon.Sim`), with the smallest public surface the bench, the tests and TestMod need. It registers through
  `IModule` like a mod (design §4.6, CLAUDE.md moddability).
- **Every store is written every tick, hash interval 1.** This is how "every store hashed every tick" is met
  (design §6). The rule that an unwritten store is not rehashed is never bypassed to make the count match.
- **Engine numbers are passed in** by whoever builds the world: entity count, spawns and removals per tick, chunk
  size, worker count and hash interval (epic, *Moddability*). The bench and the owner's PC use the full size: 100,000
  entities, 1,000 spawns and 1,000 removals per tick, hash interval 1.
- **CI size.**
  - CI equality runs use the full size unless the sweep and the many-worlds test together take more than 10
    minutes on a CI runner. In that case CI may pass a smaller entity count, never below 10,000 (the bottom of
    design §1's range). progress.md records the count with the measured times. Equality is what CI proves, not
    speed (epic risk).
  - The smaller count reaches the tests through an environment variable set in `.github/workflows/ci.yml` (an open
    file). The tests read it and use the full size when it is unset.
  - It never goes through `scripts/check.ps1`. That script is a process file, and CI runs `main`'s copy of it.
- **The diagnostics scenario** (the epic's `m1-jobs` row: diagnostics with 8 `core-load` worlds on one pool, zone
  capture off and on). Read `m1-jobs`' goal.md and summary.md on `main` first.
  - **(a) `m1-jobs` shipped it on a world of its own.** The scenario stays as shipped, with its world and its budget
    untouched. Pointing it at `core-load` would change a budget another child measured and proposed. This goal
    only records the scenario's baseline for the owner's PC if it has none. Moving it onto `core-load` is a
    follow-up line in the summary for the owner.
  - **(b) `m1-jobs` left it waiting for `core-load`, or shipped none.** This goal builds it:
    - 8 full-size `core-load` worlds, seeds 1 to 8, on one shared pool, measured with zone capture off and on;
    - it reports the cost diagnostics add to the whole process's tick, never per world (owner, 2026-12-06);
    - the budget's number is the owner's (epic, *Owner decides*): park it in questions.md with the measurements
      and a recommended number;
    - meanwhile the scenario runs under that recommended number, and its baseline is recorded.
- **Randomness, numbers and IDs** come from `RandomSource`, `WorldSeed`, `Fixed64`, `DMath`, `EntityId` and
  `NamespacedId` in `Economicon.Core`. The world, schedule, stores, hash trail, entities, command buffers and job
  scheduler come from the children that built them. Use the names they shipped.
- **The cross-machine comparison is `m1-ci-hash-compare`'s.** This goal feeds it the `core-load` trail through
  the mechanism that child shipped.
- **Baselines** (owner, 2026-12-09: "Dont worry too much about the baselines for the time being"): new baselines
  (`core-load`, and the diagnostics scenario in case (b)) may be recorded on a busy PC for now. progress.md marks
  them for re-recording in a quiet window. Existing baselines are not re-recorded.
- **Budgets measured while other lanes run** (epic, *Parallel lanes*): a pass stands. A miss is re-measured once
  the PC is quieter before it counts.
- **No new package** (design §11). `System.IO.Hashing` is already granted to `m1-table-stores-hashing`.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. Starts when the other nine children are on `main` (epic, *Parallel lanes*).
1. Build `core-load` small first, with its shape test. Then measure it at full size on the first day, so that a
   budget miss or a slow piece in an earlier child is found before the proofs are built on top. Read what
   `m1-jobs` shipped for the diagnostics scenario and for worker-thread byte counts on day one too.
2. The thread sweep and the 8-worlds test, which share the trail comparison.
3. The allocation proof: the helper and the bench's byte count extended to worker threads where needed.
4. Visibility: the bench report fields and `econ info`.
5. The CI comparison on the `core-load` trail, and the throwaway red run.
6. Last: TestMod's module in a `core-load` world, the diagnostics scenario if case (b) applies, the analyzer and
   baseline checks, the full bench, and both gates.

Rejected:
- Putting `core-load` in `Economicon.Cli` beside the other loads. `Economicon.Cli` sets no tier, so `core-load`
  would escape the tier L checks, and its systems are exactly the sim code those checks exist for.
- A separate small world per proof. The exit criteria are about one world proven every way.

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `core-load`, 8 threads | median ≤ 4 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms | epic row 9, provisional (owner, 2026-12-06) |
| `core-load`, 1 and 8 threads, after warm-up | exactly 0 bytes per tick on every thread that runs simulation work | epic, *Performance* and *Done when* |
| Diagnostics with 8 `core-load` worlds on one pool, capture off and on (case (b) only) | the cost added to the whole process's tick, inside one budget measured here and proposed to the owner | epic, `m1-jobs` row; owner, 2026-12-06 |

**`core-load`** (epic, shape provisional, owner 2026-12-06): a synthetic world with no game meaning:
- 100,000 entities in 4 archetypes;
- 10 systems that each visit every entity once, in parallel chunks, with `Fixed64` arithmetic and one random draw;
- one table store of 65,536 rows;
- 1,000 spawns and 1,000 removals per tick;
- every store hashed every tick.

A provisional budget follows the epic's rule: agents may tighten it from measurements, never loosen it. A budget that
cannot be met is parked as a question with the measurements, and the tasks that do not depend on it go on.
Developer loop: no new limit. Each fast test stays within the gate's 1 s; the agent picks the small size and churn
so that it does. The sweep, the 8-worlds test and full-size runs go in the slow tier. The summary states the full
gate's time before and after.

## Moddability
No content until M3, no mod loader until M6. Until then a mod is a C# assembly that sees only the public API and is handed to
`econ` in-process; `testmods/TestMod` plays that part. `core-load` registers through the same `IModule` call as a
mod, so this goal also proves that a mod's module joins a full-size world. TestMod's module has its own ID, version
and dependency. It adds a store, an entity component, and a system placed by ID between two systems of another
module. The result is hashed, equal across thread counts, and benchmarked like engine code. The size numbers of
`core-load` are passed in, not fixed in code. No hooks, callbacks or options for modders. Proof: the *Done when*
item "A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- where `core-load` lives among the existing tier L projects;
- its component types and archetype split;
- what each system computes and which system writes each store;
- how spawns and removals are chosen each tick;
- the chunk size;
- the small sizes and churn of the fast tests;
- the CI entity count (within the rule above) and the name of its environment variable;
- the warm-up and measured tick counts (at least 1,000 measured);
- how worker-thread allocation is counted in the helper and in the bench;
- the final state hash's fold, if `m1-table-stores-hashing` shipped none;
- how the `core-load` trail reaches the CI comparison;
- the throwaway platform-dependent line;
- the JSON field names in the bench report;
- in case (b), the diagnostics scenario's name and how its cost is computed;
- TestMod's module, store, component and system names in its own pack;
- internal naming, file layout and test structure.

**Owner decides (park in questions.md):**
- the diagnostics budget's number, in case (b) (epic);
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- changing the world or budget of a scenario another child shipped;
- any package beyond those already granted;
- anything that weakens a check, including skipping a thread count, dropping a seed, or comparing less than the
  whole trail;
- any process file;
- any departure from the design;
- a design decision with a significant trade-off that is costly to change later (workflow doc, *Stop for the
  owner*).

## Owner files this goal may change
Both are marked open in `quality/protected-paths.txt`; they are listed here to match the other M1 children. Each
change is as narrow as the work needs, with a one-line reason in progress.md.
- `.github/workflows/*.yml`: feed the `core-load` trail to the hash comparison, add the NativeAOT job's
  `Economicon.Sim` tier check, and set the CI entity count's environment variable if the CI size rule applies.
- `src/**/PublicAPI.*.txt`: declare `core-load`'s public surface, the `Allocation` extension, and any new public
  member the bench, the tests or TestMod need.

## Waits on other children
This goal starts once the nine other M1 children are on `main` (epic, *Parallel lanes*). Every task merges
`origin/main` first. The list below applies only if one of those children is reverted or missing when the goal
starts. In that case a task whose work is not there is marked blocked with the reason "waits on `<child>` reaching
main" (not an owner question), and those tasks are planned last.
- `core-load`, Speed, Threads, Many worlds, Allocation: `m1-world-schedule`, `m1-table-stores-hashing`,
  `m1-entities`, `m1-jobs`.
- Machines: `m1-ci-hash-compare`, and the four above.
- Visibility: `m1-world-schedule` (per-system tick time), `m1-table-stores-hashing` (the hash).
- A mod can use it: the four world children.
- The analyzers reach the sim: `m1-determinism-analyzers`.
- Benchmarks, Gates: all nine.

## Risks and unknowns
- **Integration finds defects late.** This is the first time every piece runs together at full size. A defect in
  a merged child is fixed here with a test. A fix that changes another child's approved behaviour in a costly way
  goes through *Owner decides*. Measure full size on day one.
- **The budget at full size.** 10 systems over 100,000 entities with a draw each, 2,000 structural changes and
  every store hashed must fit a 4 ms median on 8 threads. Measure early; if a piece blows the budget, the numbers
  show which one.
- **Busy PC.** Other lanes and the owner's games run beside the measurement. Judge by the epic's rule, and record
  when the PC was busy.
- **Worker-thread allocation.** Both the `Economicon.Testing` helper and `econ bench`'s byte count
  (`ScenarioMeasurement`) read only the calling thread today (`GC.GetAllocatedBytesForCurrentThread`). Counting
  worker threads exactly is unproven. The count must not catch other threads' unrelated work, and it must keep
  the helper's refusals and the bench's second-pass rule.
- **The diagnostics scenario's state** depends on what `m1-jobs` shipped. Case (b) adds a scenario, a measurement
  and a parked number.
- **32 threads on small CI runners** will be slow; see the CI size rule.
- **The trail's route to CI** depends on what `m1-ci-hash-compare` shipped, and may need a small new output. Keep
  it the smallest one, and not an M2 verb.
- **TestMod in the bench report.** `econ bench testmod` exits 2 until the mod loader arrives (M6). The report proof
  hands TestMod's scenarios in in-process, as the tests already do.
- **Context size.** Plan the full-size measurement, the bench byte count, the CI wiring and the red run as
  separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` here, then in `tradegame-game`: both green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0, with `core-load` listed
   with its numbers, its baseline, 0 bytes, the system order, each system's times and the final state hash, and
   every scenario of the epic's table listed with its baseline.
3. `dotnet run --project src/Economicon.Cli -- info --json`: `Economicon.Sim` shows tier `L`.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison are green, and
   progress.md links the red run.
5. Add `double x = 1.5;` to a method in `Economicon.Sim` and build: an analyzer error. Revert.
6. Read `work/m1-acceptance/summary.md` for: the numbers; the baselines marked for a quiet re-record; the diagnostics
   scenario's case and, in case (b), its parked budget; the defects fixed in other children's code; and the
   follow-ups.
