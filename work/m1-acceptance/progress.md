# Progress

## 2026-12-10 - Planned 8 tasks

Read goal.md, the epic's `work/m1-core-sim-runtime/goal.md`, `docs/agents/workflow.md`, the path-scoped code
rules, and on `main`: `work/m1-jobs/{goal,summary,progress}.md`, the `core-load` sources and tests, the engine
benchmark suite, `ScenarioMeasurement`, `Economicon.Testing/Allocation.cs`, `EngineTrail`, `HashTrailCommand`,
`WorldSystemTimes`, `WorldStateHashes`, `EngineDescription` and `.github/workflows/ci.yml`.

**All nine other M1 children are on `main`.** `git log origin/main --grep "docs: finish"` holds m1-fixed-math,
m1-rng-ids, m1-determinism-analyzers, m1-world-schedule, m1-table-stores-hashing, m1-measurement,
m1-ci-hash-compare, m1-entities and m1-jobs. The goal starts unblocked, so the *Waits on other children* list
does not apply and no task is planned blocked. T1 records each merge commit.

**What `m1-jobs` already shipped, and what that leaves this goal.** The branch point `cf23b91` already holds a
`core-load` world of the epic's shape (100,000 entities in 4 archetypes, ten visit systems in parallel chunks
with `Fixed64` and one chunk-stream draw each, a 65,536-row table store written in chunks and folded by an
ordered reduction, 1,000 spawns and 1,000 removals a tick), a thread-count sweep over it on 1, 2, 8 and 32
threads, three diagnostics variants on eight full-size worlds on one shared pool, and the bench's worker-byte
plumbing (`BenchmarkScenario.AllocatedOnOtherThreads`, read by `ScenarioMeasurement`). Checked against each
*Done when* item, this leaves:

- `core-load` lives in `src/Economicon.Cli` (`CoreLoad.cs`, `CoreLoadModule.cs`, `CoreLoadVisit.cs`,
  `CoreLoadFold.cs`), which sets no `<EconomiconSimTier>`: its systems escape the six determinism rules. That
  is exactly what goal.md's *Approach*, Rejected, rules out, and what its *The analyzers reach the sim* item
  asks for. T1 moves it, with its tests, and proves the rules now reach it.
- There is **no single-world `engine:core-load` scenario**: the suite's sixteen scenarios hold the three
  eight-world diagnostics variants and no `core-load` row of its own, and `benchmarks/baselines.jsonl` has no
  `engine:core-load` line. T2 adds the scenario at full size, measures it and records its baseline. It is
  planned second because a budget miss or a slow piece in a merged child has to surface before the proofs are
  built on top (goal.md, *Approach*, 1).
- The sweep exists in the slow tier, reading the hosted size off the generic `CI` flag. T3 keeps it, adds the
  eight-worlds trail-equality test (the shipped eight-world work measures diagnostics cost, not trail
  equality; `WorldSharedPoolTests` compares two worlds, not eight at this size), and moves the CI size onto a
  named variable set in `ci.yml` as *Decisions already made* requires.
- `Allocation.Measure` still reads `GC.GetAllocatedBytesForCurrentThread` on the calling thread alone, so the
  helper cannot count workers yet. `econ bench`'s count is already extended (`jobs-load` counts its own
  workers), so T4's bench half is wiring `core-load`'s number, and its helper half needs the research the goal
  names as a decision record.
- The report's three fields have a path (`WorldSystemTimes`, `WorldStateHashes`, `World.FinalStateHash`, which
  is `m1-table-stores-hashing`'s fold); `diag-load`, `schedule-load` and `entity-load` use it. T5 gives
  `core-load` the fields, pins the fold against a world run outside the bench, and settles how a scenario that
  ticks eight worlds answers. `econ info --json` already lists `Economicon.Sim` with tier `L` through
  `typeof(World)`; T5 adds the test and the NativeAOT job's check line.
- The trail mechanism takes one name and a list of sections (`EngineTrail.Sections()`), and the comparison job
  holds no list of files, so T6 is a new section and needs no CI change. T7 is the throwaway red run, kept a
  task of its own for context size (goal.md, *Risks*).
- `testmods/TestMod`'s `WorkshopModule` already has an ID, a version, a dependency and a system placed between
  two systems - of the `diag-load` world. T8 does the same against `core-load`, with a store, a component and
  a scenario of its own.

**The diagnostics scenario is case (a).** `m1-jobs` shipped it: three variants on eight full-size `core-load`
worlds on one shared eight-thread pool (no diagnostics, capture off, capture on), reporting the cost added to
the whole process's tick, with the owner's answer to its Q1 (a fifth of the median tick) built as
`AddedCostLimit` and all three baselines recorded for the owner's PC. The scenario stays as shipped, its world
and its budget untouched; nothing is built here and no budget number is parked. It already runs on
`core-load`, so case (a)'s follow-up is moot too. See questions.md, A1.

**Eight tasks.** Each is one *Done when* item, or a pair that shares a mechanism (T3: the sweep and the eight
worlds share the trail comparison). T6 and T7 are split because the red run needs its own CI round trip and
goal.md's *Risks* asks for it separately. *Gates* is confirmed once at finish, not planned as a task.

**Owner files the work will change, both marked `open`:** `.github/workflows/ci.yml` (the CI entity count in
T3, the NativeAOT tier check in T5) and `src/**/PublicAPI.Unshipped.txt` (the moved module's surface in T1,
the `Allocation` member in T4). Each change carries its one-line reason here when it lands.

**Follow-ups noted at planning** (neither is a task):
- The sixteen-byte `Extent` component is shared by `core-load` and `entity-load`; T1 decides whether it moves
  with the load or stays where `entity-load` reads it.
- `m1-jobs`' own follow-up list (its summary.md) stays open; this goal touches none of it except where a proof
  here reaches a defect.
