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

## 2026-12-10 - T1: core-load moved into the tier L sim project, and the rules reached it

**What changed.** `CoreLoad.cs`, `CoreLoadModule.cs`, `CoreLoadVisit.cs` and `CoreLoadFold.cs` moved from
`src/Economicon.Cli` to `src/Economicon.Sim`, with their five test files and the `CoreLoadWorld` host from
`tests/Economicon.Cli.Tests` to `tests/Economicon.Sim.Tests`. No system of the load is left under
`src/Economicon.Cli`: `git grep -ln "class CoreLoad" -- src/` gives the four files in `src/Economicon.Sim`
and `src/Economicon.Cli/CoreLoadWorlds.cs`, which holds no system.
`CoreLoadWorlds.cs` and `EngineSuite.CoreLoadWorlds.cs` stay in `econ`'s project - they
are the bench's eight-world host and the suite's three diagnostics variants, not systems of the load - and
build their worlds from the moved module through `using Economicon.Sim`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 19.5s` (build 10.0s, tests (fast) 8.3s,
guard scan 1.2s). All 22 `CoreLoad` tests, slow tier included, pass with their expectations unchanged:
`dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~CoreLoad"` -> `Failed: 0, Passed: 22`.
`dotnet run --project src/Economicon.Cli -- info --json` ->
`{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"econ","tier":null}],"jobThreads":15}`,
so the load now lives in an assembly `econ` itself reports at tier `L` while `econ`'s own has no tier. The
PC was busy throughout (the owner's games and other lanes: ~45% of 32 logical CPUs, `javaw`,
`qemu-system-x86_64`, Steam). Gate time before the task 17.5s, after 19.5s - seconds, so no task or question
(workflow doc, *Keep the goal the size it was approved at*).

**The first fast-gate run of the session was red and is not a finding.** Fifteen fast tests of merged
children were over the one-second fast-tier limit by 0.0-1.2s on a cold build while the machine spiked; the
same run repeated immediately was `GREEN in 17.5s` with every one of them inside the limit, and nothing had
changed in between. Logged here because the next session should not go hunting for it.

### Decision: where `core-load` lives (T1, 2026-12-10)

**Options:**
- **`src/Economicon.Sim` (tier L).** The project that holds `World`, the schedule, the stores, the hash trail,
  the entities and the command buffers the load is built out of, and the one goal.md names as the default.
  `<EconomiconSimTier>L</EconomiconSimTier>`, so all six determinism rules (ECON0100-ECON0105), the banned
  symbols of `quality/BannedSymbols.Sim.txt` and `SimStaticStateTests` apply. Needs the load's public surface
  declared in `PublicAPI.Unshipped.txt`.
- **`src/Economicon.Content` (tier L).** Also tier L, but it is the pack and def loader; a benchmark world of
  entities and systems has nothing to do with reading content off disk, and the load would then sit below the
  `World` it builds.
- **`src/Economicon.Core` (tier L).** Tier L, but `Core` is numbers, IDs, RNG, jobs and diagnostics and knows
  nothing of a `World`; the load could not compile there.
- **Leave it in `src/Economicon.Cli`.** That project sets no `<EconomiconSimTier>`, so none of the six rules,
  the banned symbols or the static-state check reach it. goal.md's *Approach*, Rejected, rules this out, and
  its *The analyzers reach the sim* item asks for the opposite.

**Sources:** the four `.csproj` files in this worktree (`grep -rn EconomiconSimTier --include=*.csproj src/
testmods/` gives tier `L` for `Economicon.Core`, `Economicon.Content`, `Economicon.Sim` and
`testmods/TestMod`, and nothing for `Economicon.Cli`); `quality/Economicon.Sim.props` and
`.claude/rules/determinism.md` for what the tier turns on; the build itself, which is the measurement below.

**Chosen:** `src/Economicon.Sim`. It is the only tier L project the load can compile in, it is goal.md's
default, and the move was not paperwork - the rules caught two real defects the moment they reached the code:

- **ECON0105 (culture) x3.** `CoreLoadModule.VisitId` built a visit system's ID with
  `$"{Pack}:core-load-visit-{visit}"`, and `CheckTheSizeSpreads` built its message with two more int holes.
  The error: *"The hole 'visit' of an interpolated string formats an int without a culture, which tier L
  simulation code must not do: the machine's language would decide the result."* A store and system ID whose
  text the machine's language decides is exactly what this goal's *Machines* item exists to catch, and it
  would have been caught on a runner rather than here. All three now go through
  `FormattableString.Invariant`.
- **`SimStaticStateTests`.** `Economicon.Sim` is held to the strict rule that a static field is a constant or
  a readonly primitive, boolean or string, because many worlds run in one process. The move failed it with
  ten fields: *"Expected: <empty> But was: < "Half", "Half", "<LevelId>k__BackingField", ... "Growth" >"* -
  the module's seven store and system IDs and the two `Fixed64` factors. Fixed by making all nine computed
  properties rather than static fields, the way `Fixed64.One` itself is done in `Economicon.Core`. Every one
  of them is a constant expression, so the visit and field loops pay nothing for it (T2's measurement is the
  check on that); none is read inside a tick. The check was not loosened and no exception was added to it.

**The sixteen-byte component `entity-load` shares with it.** `core-load` now has its own,
`CoreLoadExtent` (internal, `LayoutKind.Sequential`, two `long`s) in `Economicon.Sim`; `Economicon.Cli`'s
`Extent` stays exactly where `entity-load` reads it, unchanged. The alternatives were worse: moving the one
type to `Economicon.Sim` and making it public would put a type that exists only for a benchmark into the
engine's public API, and making it internal there would mean adding `InternalsVisibleTo Economicon.Cli`,
which hands the command line every internal of the simulation assembly for the sake of one value type. Two
four-line value types is the cheaper price, and the two loads' shapes are owned by different goals, so they
are free to drift. `core-load`'s component IDs are unchanged, so no hash moves.

**The pack name.** `CoreLoadModule` read its pack from `EngineSuite.Name` in `econ`'s project, which it can
no longer see. It now reads `PackManifest.ReservedId` in `Economicon.Content`, which is the same string
`"engine"` and is the engine's own reserved pack ID, documented there as the one packs may not claim because
"the engine names its own systems, metrics and benchmark scenarios `engine:...`". One definition, no second
literal to drift, and the IDs are byte-identical, so no store, system or scenario name moved.

**The nine other M1 children on `main`.** The owner merges a child by fast-forward, so a child's landing
commit on `main` is its own last commit and there is no separate merge commit (`git log origin/main --merges
--first-parent` holds none for a child):

| Child | Commit on `main` | Date |
|-------|------------------|------|
| `m1-measurement` | `0f9b9e1` | 2026-12-06 |
| `m1-fixed-math` | `83e1dc0` | 2026-12-08 |
| `m1-rng-ids` | `be5209c` | 2026-12-08 |
| `m1-determinism-analyzers` | `b75be0f` | 2026-12-09 |
| `m1-world-schedule` | `d844294` | 2026-12-09 |
| `m1-table-stores-hashing` | `9e82b84` | 2026-12-09 |
| `m1-ci-hash-compare` | `b6a119a` | 2026-12-09 |
| `m1-entities` | `e257223` | 2026-12-09 |
| `m1-jobs` | `cf23b91` | 2026-12-10 |

### The public surface the move declares

`src/Economicon.Sim/PublicAPI.Unshipped.txt` gains 26 lines, all of them `CoreLoadModule`: the type, its two
constructors, its six scenario-shape constants, its seven store and system ID properties, `VisitId`, the four
size properties, `Register`, and `IModule`'s `Id`, `Version` and `DependsOn`. That is what the bench (which
builds the scenario's worlds), the tests and TestMod need, and nothing else: `CoreLoad`, `CoreLoadVisit`,
`CoreLoadFold` and `CoreLoadExtent` are all internal, reachable from `Economicon.Sim.Tests` through the
`InternalsVisibleTo` the project already had.
**Reason for the one "Notes for review" entry** (`src/Economicon.Sim/PublicAPI.Unshipped.txt : changed`): the
moved module's public surface has to be declared in the project it moved to, or the build fails `RS0016`.

### The shape test

`CoreLoadShapeTests.CoreLoadWorld_AtASizeItIsPassed_HasTheSameShapeAtEveryTick` is new and fast (81 ms). It
builds a world at the numbers it states - 400 entities, 40 removed and 40 spawned a tick, a field store of 64
rows, chunks of 16, two worker threads, hash interval 1 - and reads back off that world: 4 archetypes its
live entities lie in, 10 visit systems in the schedule, a live count of 400 unchanged after each of three
churned ticks, 40 removals and 40 spawns at each of them, `HashTrail.StoreCount` of 6 with
`HashTrail.Count` equal to ticks times that, and three different tick hashes. The archetype count is read
from the world's own tables (`world.EntityTables.Locate`), since all three components span all four
archetypes and the hash trail cannot tell four tables from one.

Seen failing, both mutations reverted:
- `_churnPerTable = churnPerTable - 1` -> *"Expected: all items equal to 40 But was: < 36, 36, 36 >"* for the
  removals and the spawns, and *"all items equal to 400 But was: < 360, 360, 360 >"* for the size.
- `_levelled = builder.AddArchetype(_level, _weight)`, collapsing two archetypes into one -> the world could
  not churn at all (*"Entity ID allocator holds at most 400 live IDs at once"*).
- The archetype read-back was separately seen computing its answer from the world and not from the module's
  constant: asserting 3 under unmutated code gave *"Expected: 3 But was: 4"*.

### The six determinism rules over the project `core-load` now lives in

`double x = 1.5;` added to `CoreLoad.LiveRows()` fails the build:

```
CoreLoad.cs(74,16): error ECON0100: The local 'x' is a double, which tier L state must not be: a
floating-point result is not the same on every machine. Use long for counts and money, Fixed64 for prices,
rates and ratios, and DMath for the rest; a float or a double is allowed only in an explicit conversion
operator to one, for display.
```

The line was reverted (`git checkout -- src/Economicon.Sim/CoreLoad.cs`; `git status --short` clean for that
file). `Economicon.Sim` and `testmods/TestMod` build clean under all six rules with nothing suppressed:

```
$ git grep -n -E "pragma warning|SuppressMessage|NoWarn|ECON010[0-5]" -- src/Economicon.Sim testmods/TestMod
testmods/TestMod/PricingBenchmark.cs:31:    // number takes a double, which tier L code must not hold (ECON0100), and 6 ms 900 us is the same length
testmods/TestMod/WidgetTrail.cs:21:    /// assembly may hold no static whose elements can be changed through it (<c>ECON0102</c>), and not the

$ git grep -n -E "ECON010[0-5]|Economicon.Sim|TestMod" -- quality/approved-exceptions.txt quality/protected-paths.txt
(no match)

$ git grep -n -E "ECON010[0-5]" -- '*.editorconfig' quality/
(no match)
```

The only two hits are comments saying how that code obeys a rule; neither suppresses anything, neither
project has an approved exception, and no severity is lowered anywhere.

**Tests renamed only for their new home.** All 22 of the load's tests keep their method names and their
expectations; their namespace moved from `Economicon.Cli.Tests` to `Economicon.Sim.Tests`, so their fully
qualified names changed. Two further changes, neither an expectation: `CoreLoadTests` reads
`NoEntities.StoreId` directly, because `Economicon.Sim.Tests` has its own `NoEntities` whose `StoreId` is
already a `NamespacedId` rather than a string, and `CoreLoadShapeTests`' fixture summary now says the small
world is read back there too.

**Follow-ups noticed** (neither earns a task):
- `econ`'s `Extent` is now read by `entity-load` alone; a later goal that moves `entity-load` into a tier L
  project could rename it `EntityLoadExtent` and drop the near-duplicate.
- No CLI verb ticks a single `core-load` world yet, so the look at this task was `econ info --json` plus the
  full-size slow shape test. T2's scenario and T6's trail section are what make the load itself visible from
  the command line.
