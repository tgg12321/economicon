# A world that runs in a set order: `World`, `WorldBuilder`, modules, the six phases and system ordering

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation (2026-12-08: "work through the rest of m1"; children that follow the approved epic are approved; 2026-12-09: parallel lanes, and "dont wait for my feedback, just proceed and i will review your decisions after the fact"). The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** A world that runs in a set order
**Summary:** Builds the game world and the steps it moves forward in. Each step runs the world's parts in one fixed order, worked out from what each part must come before or after. Mods slot their own parts in the same way as the engine.
**You'll get:**
- The same order of work on every PC, however the parts were added
- Mods add their own parts and say where they run, without editing any list
- A clear error at startup when a part is missing or parts form a loop
- Timings for each part, so you can see what slows the game down

## Why
Everything M1 has built so far is a standalone piece: `Fixed64` and `DMath`, the random streams
(`WorldSeed`, `RandomSource`), the IDs (`NamespacedId`, `EntityId`, `EntityIdAllocator`), the profiler, the
metric sampler and the log. Nothing owns them together and nothing runs a tick. Design §4.1 makes the `World`
the unit of simulation: it owns the clock, the random root, the entity ID allocator and its context services
(log scope, metrics, profiler zones), and is built by a `WorldBuilder` from modules (§4.6). Design §4.4 fixes
how a tick runs: six phases, systems one after another, order inside a phase from before/after constraints with
ties broken by ID, a cycle a load error. The later children (table stores, entities, jobs) all register their
parts into this world, so its registration path must take them without rework. The M0 diagnostics follow-up
also lands here: today `DiagLoad.RunTick` sets the log's tick and samples the metrics itself, the driver's job,
and the schedule is what replaces that driver (`work/m0-diagnostics/summary.md`).

## Done when
- [ ] **Modules.** A public `IModule` in `Economicon.Sim` has a stable `NamespacedId`, a version and the IDs of
      the modules it depends on, and adds its parts in `Register(ModuleBuilder)` by hand (no reflection, no
      generated tables). `WorldBuilder` takes modules in any order and calls `Register` in dependency order,
      ties broken by module ID, once per world it builds. Each of these is a load error with a test, thrown by
      `WorldBuilder` before any world exists, whose message names every module ID involved: a dependency on a
      module that is not there; a dependency cycle (the message lists the cycle in order); two modules with the
      same ID.
- [ ] **Systems, phases and one order.** A module adds a system with a `NamespacedId`, one of the six phases
      `ApplyCommands → PreUpdate → Update → PostUpdate → ApplyStructuralChanges → Publish`, and before/after
      constraints naming other systems by ID. `ApplyStructuralChanges` is the engine's phase (it applies
      `m1-entities`' command buffers there): registering a system in it is a load error whose message names the
      system and its module, with a test. One tick runs the phases in that order and the systems of each phase
      one after another on the calling thread; a test with a system in each of the other five phases reads the
      order they ran in. Within a phase, the order satisfies every constraint and, wherever the constraints
      leave a choice, runs the system with the lower ID first (ordinal `NamespacedId` order). A fixture of at
      least 12 systems in three modules, with chains, a diamond and unconstrained ties, runs in the order
      written out by hand in the test; the same modules handed to `WorldBuilder` in every order of the three,
      and with their systems registered in reverse, give the same run order. Run order is read through a public
      member of `World`, not by instrumenting systems. Load errors, each with a test and a message naming the
      systems and modules involved: a cycle of constraints (the message lists it in order); two systems with the
      same ID; a constraint naming an ID no module registered; a constraint the phase order contradicts.
- [ ] **The world.** `WorldBuilder` builds a `World` from the modules and what its caller passes in: the
      `WorldSeed`, the host's `TimeProvider`, the world's `JsonLinesLog`, `MetricSampler` and `Profiler` (or
      their sizes), and the `EntityIdAllocator`'s capacity. `Economicon.Sim` reads no wall clock and holds no
      static mutable state. Each `Register` call is handed, through `ModuleBuilder` or an object it exposes, the
      log, metric sampler and profiler of the world being built, so a module makes its systems and their
      instruments for that world; no system instance is shared between worlds (test: two worlds built from the
      same module objects, each world's systems record into that world's sampler only). Each system is handed a
      `SystemContext` with the tick number, the world seed and its own system ID; a test shows a draw a system
      takes through it for entity E equals `RandomSource.ForEntity(seed, <that system's ID>, E, tick)`'s.
      Before each system runs, the world sets the log's tick and system to that tick and that system's ID; a
      test reads both on the lines two systems write. Two worlds built from the same modules and advanced
      interleaved in one process each give the run order, log lines and metric samples of the same world
      advanced alone.
- [ ] **The tick samples the metrics.** At the end of `Publish`, after its systems, the world samples its
      `MetricSampler` for that tick; a value a system records in any phase of tick T is in T's sample (test).
      `DiagLoad.RunTick` no longer sets the log's tick or system or calls `MetricSampler.Sample`: the
      `diag-load` scenario and `econ diag` run `DiagLoad`'s systems as systems of an engine module in a
      `World`, which does both. `econ diag`'s log, metrics and trace keep the shape their existing tests check.
      Tests are rewritten only where the world changes a value, order or API they read (for example the
      `system` field, the first zone in the trace, zone counts per tick, the `DiagWorkload` hand-in, TestMod's
      reference checks), each with a one-line reason in progress.md; none is loosened.
- [ ] **Each system's time.** The world times every system on every tick with raw timestamps from the host's
      `TimeProvider`, written into the world's own per-system arrays, whether or not a profiler capture is on.
      Per-system time never runs through profiler zones: `m1-jobs` adds a capture switch, and with capture off a
      zone records nothing and reads no time, so zone-based timing would lose every system's time in a bench run
      with capture off. Whether each system also opens a zone is the agents' choice. `econ bench --json`
      reports, for each scenario that runs a `World` (`engine:schedule-load` and `engine:diag-load` at least),
      the systems in the order they ran, each with its ID, its phase and the median, 99th percentile and
      maximum of its per-tick time over the measured ticks. A test runs a scenario under a fake `TimeProvider`
      with known per-system times and reads those numbers back from the JSON. The text report stays bounded
      (agents choose how; the JSON carries every system). The per-scenario report path built here (how
      `econ bench` learns a scenario's systems; `BenchmarkScenario` is in `Economicon.Core`) is the one other
      world scenarios reuse: it is added as new optional members on `BenchmarkScenario` and nullable fields on
      `ScenarioReport`, without changing any existing member, so `m1-table-stores-hashing` (hash count, final
      state hash, per-store hashes) and `m1-jobs` (thread count, chunk size, chunk count, the 8-to-1 ratio) add
      their own fields beside it in parallel.
- [ ] **Zero bytes and benchmarks.** After warm-up, a `World` tick of a small `schedule-load` world and of the
      `diag-load` world allocates exactly 0 bytes on the calling thread, per-system timing included
      (`Economicon.Testing`'s `Allocation.Measure`, fast tier). `econ bench engine` has `engine:schedule-load`
      (shape in *Performance*); on the owner's PC in Release it exits 0 within its budget at exactly 0 bytes
      and has a committed baseline for that PC. `engine:diag-load`, now driven by a `World`, exits 0 within its
      absolute budget, and its regression is judged with `econ bench engine --against <the main commit this
      branch merged>` (paired runs under the same load, with the tolerance `--against` shipped with), which
      exits 0. Its stored baseline is not re-recorded; the plain verb's "against the baseline" lines for it are
      recorded in progress.md as information. The numbers, and the load the PC was under when they were taken,
      are in progress.md (a miss under load follows *Performance*).
- [ ] **Room for the next kinds of parts.** A later child adds a new kind of part (a store, a component, a job)
      from its own files, through a public registration path in `Economicon.Sim`, without editing `World`,
      `WorldBuilder` or `ModuleBuilder`. The spike's decision record for that path covers what the parallel
      lanes actually need, not only a part built at world build:
      (a) per-system declarations: `m1-table-stores-hashing` adds declared reads and writes to each system,
      and `m1-entities` adds components to them;
      (b) engine steps at fixed points of the tick, ordered against that phase's systems: hashing and the hash
      trail in `Publish`, applying command buffers in `ApplyStructuralChanges`, publishing metrics every N
      ticks for `m1-jobs`;
      (c) services on `SystemContext`: store access, the command buffer, the per-entity log scope, the
      scheduler, chunk size and chunk streams;
      (d) world-level settings handed to `WorldBuilder`: the hash interval, the trail capacity, the
      access-check switch, the pool, the metrics interval, the log rate limit.
      For each, the record says whether a later child gets it through the public path without editing `World`,
      `WorldBuilder`, `ModuleBuilder` or `SystemContext`, or by adding a member to one of them (allowed, with a
      reason in that child's progress.md). A test in `Economicon.Sim`'s test project declares a throwaway
      test-only kind of part through that path, with no change to those types' source, and shows: a module adds
      it from `Register`; it adds a declaration to a system (a) and an engine step at a fixed point of a phase,
      run every tick at that point in its order against the phase's systems (b); it is built after every
      module's `Register` has run in dependency order and before the schedule is built; a system of the built
      world can reach what it built; a load error it reports means no `World` is returned, and the message names
      the module that added it. In general, when any load error is found no `World` is returned, and an error
      raised while a module registers names that module's ID. This child adds no store, component or job part
      itself.
- [ ] **A mod can use it.** `testmods/TestMod` (tier L) references only the public API of `Economicon.Core`
      and `Economicon.Sim`. It declares a module with its own `testmod:` ID, its own version and one dependency
      on the engine module that runs `DiagLoad`'s systems, and a system placed after one system of that module
      and before a second, by ID; its system no longer sets the log's system itself (the world sets it to the
      system's ID). Tests: a `World` built from the engine module and TestMod's module runs TestMod's system
      between those two, with the modules handed in either order; without the engine module, building fails
      with a load error naming TestMod's module and the missing ID; `econ diag` with TestMod taking part runs
      its workshop as that system, and its zone and log lines fall between the two engine systems' in every
      tick. `git grep -i testmod -- src` finds nothing.
- [ ] **Clean under the analyzers, and the gates.** Once `m1-determinism-analyzers` is on `main` (see *Waits on
      other lanes*): main is merged in, and `Economicon.Sim` and `testmods/TestMod` build clean under its six
      rules, with no `#pragma`, `SuppressMessage`, `NoWarn`, lowered severity or new approved exception.
      `econ info --json` lists `Economicon.Sim` with tier `L`. `pwsh scripts/check.ps1 -Full` is green here. It
      is green in `../tradegame-game` built against this worktree, with no file in that repo changed. CI on the
      goal branch is green: the three OS jobs and the NativeAOT job.

## Scope
**In:**
- In `Economicon.Sim`: `World`, `WorldBuilder`, `IModule`, `ModuleBuilder`, `SystemContext`, the system
  declaration, the six phases, the constraint sort and its load errors (including a system registered in
  `ApplyStructuralChanges`), per-system timing, metric sampling in `Publish`, setting the log's tick and system,
  handing `Register` the world's log, sampler and profiler, the world's seed and `EntityIdAllocator`, the public
  path for later kinds of parts (per-system declarations, engine steps at fixed points of the tick,
  `SystemContext` services, world-level settings), with their declared public API.
- Moving `DiagLoad` and `econ diag` onto a `World` (the M0 follow-up); what replaces the `DiagWorkload`
  hand-in for mods in `econ diag`.
- The `engine:schedule-load` scenario and its baseline; per-system times and run order in `econ bench --json`,
  through new optional members on `BenchmarkScenario` and nullable `ScenarioReport` fields that other world
  scenarios reuse.
- TestMod's module and system, and the tests above.
- `econ info` listing `Economicon.Sim`: a `Sim` type added to `EngineDescription.OfThisBuild` (it lists
  assemblies through a type each defines) and `InfoCommandTests`' expected output rewritten.
- Decision records for: the public shape of modules, systems and `SystemContext`; how `Register` reaches the
  world's log, sampler and profiler; how a module's version is written; the sort; that `ApplyStructuralChanges`
  is the engine's phase, for `m1-entities`' command buffers (one line); how per-system time is stored without
  allocating and whether systems also open a profiler zone; how `econ bench` learns a scenario's systems; how a
  later child adds a kind of part, per-system declarations, engine steps, `SystemContext` services and
  world-level settings, and when the build applies them; `schedule-load`'s shape.

**Out:**
- Table stores, `IStateStore`, systems' declared reads and writes and their debug check, hashing, the hash
  trail and the final state hash in the bench report (`m1-table-stores-hashing`).
- Entities, components, command buffers, and what the engine itself does in `ApplyCommands` and
  `ApplyStructuralChanges` (`m1-entities`; commands are M2). Here `ApplyCommands` runs only the systems
  registered in it, and `ApplyStructuralChanges` runs none (no system may register there); what the engine does
  in it arrives later through the engine-step path. The allocator is owned by the world; spawning through it is
  `m1-entities`'.
- The job scheduler, parallel chunks, many worlds on one pool, per-thread log context (`m1-jobs`).
- Running two systems at the same time; systems that run every N ticks; source-generated registration tables;
  reflection scanning (epic, Out).
- Commands, events, def types, console commands and inspector views in `Register` (M2, M3 and later), and
  the game-defined calendar mapping (design §4.1; no M1 item names it).
- Version ranges on dependencies, the module list in the content fingerprint (M3), the mod loader (M6).
- A module removing, replacing or disabling another module's system (epic, Moddability).
- A host loop that runs ticks on its own thread at a game speed, pause, and publishing to presentation
  buffers.
- `econ run`, `inspect` and any other M2 verb; hitch capture.
- Removing the old benchmark program.
- Any change to `tradegame-game`.

## Decisions already made
- **The six phases** are `ApplyCommands → PreUpdate → Update → PostUpdate → ApplyStructuralChanges → Publish`.
  Systems run one after another; order inside a phase is a deterministic sort of before/after constraints,
  ties broken by ID; a cycle is a load error (design §4.4). `Publish` samples metrics (design §4.4).
- **`ApplyStructuralChanges` is the engine's phase** (decided here, 2026-12-09, so this lane and `m1-entities`
  build one rule): the engine applies command buffers there (design §4.4: "applied at the phase boundary"), so
  registering a system in it is a load error naming the system and its module.
- **A system** has a stable `pack:name` ID and `Run(in SystemContext ctx)`; all sim state lives in stores,
  never in the system (design §4.4). No stores exist until `m1-table-stores-hashing`, so until then
  `DiagLoad`'s instruments and TestMod's running total stay in their systems; this is accepted for this child.
- **A module** has a stable ID, a version and declared dependencies by ID; it registers through
  `IModule.Register(ModuleBuilder)`; a missing dependency or a cycle is a load error (design §4.6; epic).
  In M1 it registers by hand; nothing scans with reflection (epic, Out; principle 8).
- **A `World` owns its clock, random root, entity ID allocator and context services (log scope, metrics,
  profiler zones); no static mutable state** (design §4.1, principle 4). Worlds share nothing mutable.
- **No wall clock in `Economicon.Sim`:** the host hands in a `TimeProvider` (epic).
- **Per-system time is always taken**, as raw `TimeProvider` timestamps into the world's own per-system arrays,
  never through profiler zones, whether or not a profiler capture is on (`m1-jobs` adds a capture switch).
- **IDs are `NamespacedId`**, compared ordinally; random streams are `RandomSource` keyed by (world seed,
  system ID, entity or chunk, tick) (`m1-rng-ids`, merged).
- **Tier L** (design §5): no `float`/`double` in state or arithmetic in `Economicon.Sim`.
- **Engine numbers a game or mod would tune** (ring sizes, allocator capacity) are passed in by whoever builds
  the world (epic, Moddability).
- **No new package** (design §11).
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for
  trade-offs, never copied.

## Waits on other lanes
This child runs in a parallel lane (epic, *Parallel lanes*). It needs:
- **The empty `Economicon.Sim` project and its test project** (every task). The first session merges
  `origin/main`; if `Economicon.Sim` is not there yet, it merges `origin/goal/m1-sim-scaffold` instead (commit
  `d06abd0`, the same commit `main` will get). Later sessions merge `origin/main` as usual. Use the project and
  test project names that shipped.
- **`m1-determinism-analyzers`**: the *Clean under the analyzers, and the gates* item only. When it lands, the
  next session merges `origin/main` and fixes what the six rules report in `Economicon.Sim` and TestMod. Until
  then, write the code as `.claude/rules/determinism.md` asks (no `Dictionary`/`HashSet` enumeration, no
  mutable statics, no `async`, no `GetHashCode()` in logic, culture-invariant text), so the merge finds little.
  That lane also edits `src/Economicon.Cli/DiagLoad.cs` (its `[LoggerMessage]` may move to the generator),
  `testmods/TestMod/Workshop.cs` (a generated log method) and `TestModTests`: when merging, keep both sides.

Blocking rule: a task that needs another child's work merges `origin/main` first. If that work is not on
`main` yet, mark the task blocked with the reason "waits on `<child>` reaching main" (not an owner question);
the orchestrating session restarts the autopilot when it lands. Plan those tasks last.

## Approach
0. Merge `origin/main`; if `Economicon.Sim` is not on it yet, merge `origin/goal/m1-sim-scaffold`.
1. Spike first: a throwaway world with 200 empty systems and per-system timing by raw `TimeProvider`
   timestamps, timed on the owner's PC; at least two ways of storing per-system times without allocating
   compared on cost, and the added cost of also opening a profiler zone per system measured. The registration
   shape, how `Register` reaches the world's services, and the public path for later kinds of parts (what it
   covers of per-system declarations, engine steps at fixed points of the tick, `SystemContext` services and
   world-level settings, and when the build applies it) are settled and written down as decision records in
   this task, because the table-store, entity and job lanes build against them.
2. Modules: IDs, versions, dependency order and their load errors, test first.
3. Systems and the sort: phases, constraints, ties, load errors (including a system in
   `ApplyStructuralChanges`), the hand-written fixture.
4. The tick: `SystemContext`, the services handed to `Register`, log context, metric sampling in `Publish`,
   per-system timing, allocation tests.
5. The path for later kinds of parts and its throwaway test kind (a per-system declaration and an engine step
   at least).
6. `DiagLoad` and `econ diag` onto a `World`; `diag-load` within its budget and judged with `--against` main.
7. `engine:schedule-load`, per-system times in `econ bench --json`, the baseline.
8. TestMod's module and system; `econ info` listing `Economicon.Sim`.
9. Last, once `m1-determinism-analyzers` is on `main`: merge it, clean up what the rules report, the gates.

Rejected: a fixed list of systems per phase that modules edit (design §4.4 forbids it, and two mods editing one
list cannot both win); ordering by registration order (depends on which module loaded first, so adding a mod
could reorder engine systems); reflection or attribute scanning to find systems (principle 8, and NativeAOT);
per-system time taken through profiler zones (with capture off a zone reads no time, so bench runs would lose
every system's time).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, exactly 0 bytes per tick after
warm-up.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `schedule-load`: 200 systems that do nothing | median ≤ 50 µs, 99th percentile ≤ 100 µs, maximum ≤ 1 ms | epic, provisional (owner, 2026-12-06) |
| `diag-load`, now driven by a `World` | median ≤ 200 µs, 99th percentile ≤ 400 µs, maximum ≤ 2 ms; `econ bench engine --against <the main commit this branch merged>` exits 0 (its shipped tolerance); stored baseline not re-recorded, its difference recorded as information | approved M0 goal; epic, row 1; `bench-ab` |

`schedule-load`'s tick includes everything the world does per tick: setting the log context, timing each
system and sampling the metrics. How its 200 systems spread over the five phases systems may use and how many
constraints they carry is the agents' choice, recorded; the order is resolved once when the world is built,
never per tick. Loading (the sort and its checks) happens once and has no budget.

Provisional budgets follow the epic's rule: agents may tighten one from their measurements, never loosen it.

**Measuring while other lanes run** (epic, *Parallel lanes*): a pass under load counts. On a miss (a budget, or
`diag-load`'s `--against` comparison with main), record the numbers and the load at the time (for example how
many lanes were building or testing) in progress.md, mark only that measurement task blocked with the reason
"waits on a quiet window" (not an owner question), and go on with the other tasks; the orchestrating session
re-runs it when the PC is quiet. Only a miss that repeats in a quiet window is parked as an owner question, with
the measurements. `schedule-load`'s new baseline may be recorded on a busy PC for now (epic amendment,
2026-12-09); the orchestrating session re-records it later in a quiet window. Developer loop: no new limit;
each fast test stays within the gate's 1 s. The summary states the full gate's time before and after.

## Moddability
No content until M3, no mod loader until M6. A C# mod is a module like the engine's: same `IModule`, same
`ModuleBuilder`, same services handed to `Register`, same load errors. It names its module and systems in its
own pack, places a system before or after any other system by ID without editing a list, and declares which
modules it depends on. Adding a mod changes the engine's order only through the mod's constraints, directly or
transitively; a mod system with no constraints leaves the engine's order unchanged. Its systems get the same
`SystemContext`, so their random streams are keyed by their own IDs, and they are timed and reported like the
engine's. A later kind of part is added through the same public path the engine's own later children use. Sizes
the world needs are passed in by whoever builds it. No hooks, callbacks or options for modders. Not here:
removing or replacing another module's system. Proof: the *Done when* item "A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** public type and member names beyond those the design
names (`World`, `WorldBuilder`, `IModule`, `ModuleBuilder`, `SystemContext`); how a system is declared (an
interface, a sealed class with a delegate, ...); what `SystemContext` carries beyond tick, seed and system ID;
how `Register` reaches the world's log, sampler and profiler (on `ModuleBuilder` or an object it exposes); the
shape of the public path for later kinds of parts, and for each of per-system declarations, engine steps,
`SystemContext` services and world-level settings whether a later child adds it without editing the core types
or by adding a member to them; how a module's version is written; the sort's algorithm; whether a constraint
the phase order already satisfies is allowed (default: allowed; one the phase order contradicts is a load
error); the exception type for load errors; how per-system timestamps are stored, and whether each system also
opens a profiler zone; how `econ bench` learns a scenario's systems and times (`BenchmarkScenario` is in
`Economicon.Core`, which cannot see `Economicon.Sim`), as new optional members and nullable report fields; the
bench text report's form; whether `DiagWorkload` stays or modules replace it in `econ diag`; the names of
`DiagLoad`'s systems and of the engine module that holds them; how the world numbers its ticks; whether the
world makes its log, sampler and profiler or is handed them; `schedule-load`'s shape; internal naming and file
layout. Recorded deliberate choices: a constraint naming an ID no module registered is a load error. This is the
strict option (a mod that orders itself against an optional mod cannot load without it); loosening it later
breaks nothing. A system registered in `ApplyStructuralChanges` is a load error (the phase is the engine's).
**Owner decides (park in questions.md; only the tasks that depend on it wait, the rest go on):** loosening any
budget, provisional or not; re-recording an existing baseline (`diag-load`'s); any package; any owner-controlled
file this goal does not grant; anything that weakens a check. These stay parked until the owner answers, also
while he is away. Granted already (epic amendment, 2026-12-09): `schedule-load`'s new baseline may be recorded
on a busy PC. A design decision with a significant trade-off that is costly to change later (workflow doc,
*Stop for the owner*), and any departure from the design doc, are also his, but on 2026-12-09 he said "dont
wait for my feedback, just proceed and i will review your decisions after the fact": agents record such a
question in questions.md in the normal format, with the recommendation first, the orchestrating session decides
it with the recommended option, and it is logged for his review and reversible before he merges. That covers
design questions only, never the guardrails listed above. A budget miss under load is not an owner question
(see *Performance*).

## Owner files this goal may change
- None beyond what the workflow lets agents change with a reason in progress.md: the declared public API files
  (`src/**/PublicAPI.*.txt`) for the new `Economicon.Sim` types and any new public member the tests, the bench
  report or TestMod need; tests rewritten where the world changes a value, order or API they read, each with a
  one-line reason and none loosened. These include `TestModTests` (the first zone in the trace, the zone count
  of the built-in workload, the two reference checks that now allow `Economicon.Sim` beside `Economicon.Core`),
  `DiagCommandTests` (the `system` field, the `quietmod` workload if the `DiagWorkload` hand-in goes),
  `DiagLoadTests` and `EngineSuite`'s tick count if the world opens a zone per system, and
  `InfoCommandTests`' expected assembly list.

## Risks and unknowns
- **Parallel lanes build against this surface.** `m1-table-stores-hashing` and `m1-entities` register parts,
  per-system declarations and engine steps through the public path for later kinds of parts, and reach their
  services through `SystemContext`; `m1-jobs` runs inside systems, adds the scheduler and chunk streams to
  `SystemContext` and its pool and metrics interval to `WorldBuilder`. A registration shape that changes late
  costs them rework. Settle and record it in the spike; keep it small.
- **Merging with sibling lanes.** `m1-table-stores-hashing` and `m1-jobs` add their own optional members to
  `BenchmarkScenario` and nullable fields to `ScenarioReport` in parallel: conflicts in `BenchmarkScenario.cs`,
  `ScenarioReport.cs` and `EconJsonContext.cs` are expected, and the merge keeps both sides.
  `m1-table-stores-hashing`'s spike also adds the `Economicon.Cli` reference to `Economicon.Sim`; that conflict
  is routine on merge.
- **Per-system timing cost.** 200 systems in a 50 µs median leave about 250 ns per system for the call, the
  timing and the log context; two `TimeProvider` timestamps per system are a real share of that. The spike
  measures it before the public shape is fixed.
- **Setting the log's system without allocating.** `JsonLinesLog.System` is a string; the text for each
  system's ID is computed once when the world is built, never with `ToString` per tick, or the 0-byte item
  fails.
- **`diag-load` moves onto a `World`.** Its stored baseline (median about 59 µs on this PC) is not re-recorded;
  since `bench-ab` the plain verb only reports the difference from it as information and never fails on it.
  The regression is judged by `econ bench engine --against` main, whose paired runs and shipped tolerance (5 %)
  leave about 3 µs on that median for the world's per-system overhead across its 10 systems. Under load a miss
  is possible: follow *Performance* (record, block that task on a quiet window, go on). A miss that repeats in
  a quiet window is parked with the measurements.
- **The analyzers land mid-goal.** Their rules may flag registration code (for example a mutable static
  lookup or a dictionary enumerated during the sort). Write the sort over arrays in ID order from the start.
  Their lane also edits `DiagLoad.cs`, `Workshop.cs` and `TestModTests`; expect merge conflicts and keep both
  sides.
- **`econ diag` output changes** when the world names systems by ID and TestMod runs between engine systems:
  existing tests that read the `system` field, the first zone or zone counts are rewritten with a reason,
  never loosened.
- **Context size.** Plan the spike, the sort, the path for later kinds of parts and the bench report as
  separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0; `engine:schedule-load`
   and `engine:diag-load` listed with their numbers and baselines, and each with its systems in run order and
   every system's median, 99th percentile and maximum.
3. `dotnet run --project src/Economicon.Cli -- info --json`: `Economicon.Sim` shows tier `L`.
4. Read in `work/m1-world-schedule/progress.md`: the spike's numbers, the decision records, the record of how a
   later child adds a kind of part, and the load each benchmark number was taken under.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
