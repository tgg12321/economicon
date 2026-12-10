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

## 2026-12-10 - T2: the engine:core-load scenario at full size, measured and baselined

**What changed.** `econ bench engine` has a seventeenth scenario, `engine:core-load`: one world of the epic's
whole-system shape at full size - 100,000 entities in four archetypes, ten visit systems over every one of
them in parallel chunks, a field store of 65,536 rows, 1,000 removals and 1,000 spawns a tick, every store
hashed every tick - on the suite's pool of eight worker threads, measured over 1,001 ticks after 300 warm-up
ticks. `src/Economicon.Cli/EngineSuite.CoreLoad.cs` holds it, `EngineSuite.Budgets.cs` its size, tick counts
and budget. Its world is built and filled in the scenario's own start, as `entity-load`'s is, so the first
measured tick costs what the last one does.

Every number is passed in and none is read off the machine: the size, the churn and the field rows are
`CoreLoadModule`'s own constants, the chunk size and the eight threads are handed to the world by the
scenario, and the hash interval is 1. The suite's eight-thread pool is now shared by the one world and the
three eight-world diagnostics variants rather than one pool each (`CoreLoadWorldsThreads` ->
`CoreLoadThreads`, `_coreLoadWorldsJobs` -> `_coreLoadJobs`), so a pass still makes its workers once.
`CoreLoadModule.ChunksPerTick(chunkSize)` is new and is what both the one-world and the eight-world scenarios
now report their chunk count from, in place of the private helper `CoreLoadWorlds` had.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 15.2s` (build 5.4s, tests (fast) 8.2s, guard scan 1.6s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 285.5s` (build 18.7s, tests (all) 265.2s).
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: **exit 0**, 17 scenarios, every
  one with a baseline for this machine.
- Fast: `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldCoreLoadAtItsFullSizeOnEightThreadsAndTheEpicsBudget`
  reads the scenario's name, its tick counts (and that the measured count is at least 1,000), the module's
  size, churn, field rows, archetypes, visit systems and chunk size, its parallel work
  (8 threads, chunks of 1,024, 1,044 chunks) and its budget.
  `Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget` holds the suite's order with `core-load`
  fourteenth of seventeen.
- Slow: `BenchJson_TheEnginesSuite_RunsEveryTickOfCoreLoad_AndCarriesItsSystemsHashesAndLiveCount` runs the
  whole 1,301-tick pass at full size through the verb and reads the report back: the twelve systems in the
  order they ran (the fold, the ten visits, the churn), all six stores in the last tick's trail, a final
  state hash, a hash interval of 1, 100,000 entities left alive, no byte allocated on the tick thread, and
  eight threads in its parallel work. Seen failing: with `CoreLoadHashesEveryTick` mutated to 2 it reports
  *"Expected: 1 But was: 2"* for the interval; the mutation was reverted.

### The measurement on the owner's PC

Release, eight worker threads, 1,001 measured ticks after 300 warm-up ticks, sixteen runs of
`econ bench engine`, each a new process. **The PC was busy throughout**: the owner's games and the other
lanes ran beside every run (`javaw`, `qemu-system-x86_64`, two `steamwebhelper`, `Scapewatch`, `chrome`;
the whole-machine load read 7 % between runs and spiked inside them).

| | median | 99th percentile | maximum | hitches | bytes |
|---|---|---|---|---|---|
| Budget | 4 ms | 6.9 ms | 13.9 ms | - | 0 |
| Best of 16 | 1.999 ms | 2.229 ms | 2.321 ms | 0 | 0 |
| Worst of the 13 clean runs | 2.133 ms | 2.673 ms | 4.293 ms | 0 | 0 |
| The 3 runs the machine spiked in | 2.106 - 2.230 ms | 2.247 - 12.815 ms | 14.001 - 19.585 ms | 1 - 10 | 0 |

The budget is met: the median is at most 2.230 ms in every one of the sixteen runs, a little over half the
4 ms the owner set, and the 99th percentile and the maximum are inside theirs in thirteen of them. The three
misses are all the maximum (and once the 99th percentile), all on a machine that was spiking, and each was
re-measured in a quieter window and came back inside - five consecutive runs after the first two misses
measured maxima of 2.32 to 3.78 ms. That is how a miss measured while other lanes run is judged (goal.md,
*Decisions already made*, "Budgets measured while other lanes run"), so no budget is loosened and no question
is parked.

**The budget is left exactly where the owner set it.** It cannot be tightened by the rule the suite's other
scenarios were tightened by: 1.9x the slowest median measured is 4.2 ms, above his own 4 ms, and 2.5x the
worst clean 99th percentile is 6.7 ms, a 3 % tightening that would have turned those spiking runs from one
failure into two. The maximum is the design's own ceiling for a frame (two frames at 144 fps, section 9) and
is also the line that counts a hitch, so drawing it from a quiet pass's 2.4 ms would report hitches that are
nothing of the sort while the owner games beside a run - the reasoning `entity-load` and `schedule-load`
recorded for their own maxima.

**The scenario's `--json` line** (from the exit-0 run above):

```json
{"scenario": "engine:core-load", "passes": true, "medianNanoseconds": 2055600, "percentile99Nanoseconds": 2280700, "maximumNanoseconds": 2585000, "hitches": 0, "allocatedBytes": 0, "bytesAllowed": 0, "baseline": {"medianNanoseconds": 2056900, "percentile99Nanoseconds": 2253500, "maximumNanoseconds": 2424100}, "failures": [], "againstTheBaseline": ["engine:core-load: the median of 2055600 ns is -0.1 % against its baseline of 2056900 ns.", "engine:core-load: the 99th percentile of 2280700 ns is +1.2 % against its baseline of 2253500 ns."], "recorded": null, "produced": null, "counts": {"liveEntityCount": 100000}, "finalStateHash": "0x6CF0D71E08FB928E", "parallelWork": {"threadCount": 8, "chunkSize": 1024, "chunkCount": 1044}, "medianLimit": null, "addedCost": null}
```

**Where the tick goes**, from the same run's per-system times (median, 99th percentile, maximum, in ns):

| system | median | 99th | maximum |
|---|---|---|---|
| `engine:core-load-fold` | 143,200 | 198,900 | 226,500 |
| `engine:core-load-visit-0` .. `-9` | 159,800 - 161,100 | 177,600 - 187,900 | 195,400 - 258,800 |
| `engine:core-load-churn` | 69,000 | 105,600 | 113,200 |

The twelve systems sum to about 1.81 ms of the 2.06 ms median; the rest is the world's own tick - applying
the tick's command buffer between the two runs of systems, and hashing all six stores. No piece of a merged
child stands out as the cost, so the risk goal.md names ("if a piece blows the budget, the numbers show which
one") did not land.

**The world's state is the same from run to run** on this machine: `finalStateHash 0x6CF0D71E08FB928E` in
every one of the sixteen runs, over stores `engine:core-load-extent 0xE623EA570C39140F`,
`-field 0x57C6CF0AE15E54BC`, `-level 0x809FBC33DDE34E51`, `-total 0xEEEEC5B9FF8521F6`,
`-weight 0x35BD8D24BCAFE2A5` and `engine:entity-ids 0xB385962AB8395E61`. The hash trail across machines and
thread counts is T3's and T6's.

### The baseline

`benchmarks/baselines.jsonl` gains
`{"scenario":"engine:core-load",...,"logicalProcessors":16,"medianNanoseconds":2056900,"percentile99Nanoseconds":2253500,"maximumNanoseconds":2424100}`,
the median of five `econ bench engine --record` runs as the verb records one. **It is marked for re-recording
in a quiet window**: every run behind it was taken while the owner's games and the other lanes ran (goal.md,
*Decisions already made*, "Baselines"). A sixth run was needed because the fourth missed the maximum by
0.1 ms while the machine spiked and the verb does not record a run it judged a failure.

No existing baseline was re-recorded: `econ bench --record` stores only a scenario whose baseline is missing
(`BenchCommand`, `judgement.OnlyTheBaselineIsMissing`).

### The whole suite, and the test that makes a slowdown exit 1

`dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` exits 0 with all seventeen
scenarios carrying a baseline for this machine. Every scenario goal.md's *Benchmarks* item names is there
under the name it shipped with (medians from that run, in ns): `diag-load` 61,100, `fixed-math` 1,372,700,
`rng-draws` 2,519,600, `schedule-load` 13,800, `hash-load` 1,904,300, `entity-load` 262,600,
`jobs-load-1-thread` 4,103,300, `jobs-load-8-threads` 779,000, `core-load` 2,055,600, and the diagnostics
scenario as the three variants `m1-jobs` shipped (`core-load-8-worlds-no-diagnostics` 21,521,400,
`-capture-off` 20,641,500, `-capture-on` 20,383,500), beside `dmath` 4,432,700, `entity-ids` 7,700,
`field-image` 65,741,700, `serialize-load` 14,800 and `pack-order` 18,650,300. The full report is in
`tmp/t2/report.json` of that run; the whole of it is appended at the end of this entry.

A scenario with no baseline for this machine makes the run exit 1: that is what every `FAILED` line of the
sixteen measurement runs above was, before the baseline was recorded
(*"the baseline for this machine is missing, so nothing says whether it got slower"*), and
`BenchJsonReportTests` pins it. The epic's item "the verb exits 1 when a scenario is slower than its baseline
by more than the regression budget" is met by
`ComparedBuildsTests.AHeadBuildAFifthSlowerThanTheBase_FailsTheScenarioSayingWhy_AndExitsOne`
(`tests/Economicon.Quality.Tests/ComparedBuildsTests.cs:141`), unchanged by this task.

### What the scenario costs the gate

The full gate, measured on this PC with the owner's games running, on the commit before this task and on it:

| | build | tests (all) | whole gate |
|---|---|---|---|
| Before (`cf8f114`) | 25.0s | 220.4s | **246.7s** |
| After (`29f6b74`) | 18.7s | 265.2s | **285.5s** |

About 45 s of slow tier, 39 s of gate: the new scenario's own report test runs the full-size pass in Debug
(~13 s of ticks), the suite's whole-pass test now runs it too (that one test measured 2 m 11 s and 2 m 21 s
with it, against ~2 m before), and the two Release passes of `PassBaselinesTests` each gained about 3 s. Under
a minute, so no task and no question (workflow doc, *Keep the goal the size it was approved at*). The build
numbers differ the other way and are noise on a busy machine. `PassTimeLimit` derives a pass's stuck-detector
from the suite's own declared ticks, so the new scenario raises it by itself and no hand-set number had to
move.

### The defect reading the diff found

`EngineSuite.Dispose()` did not dispose `core-load`'s metric sampler or its log, so every `EngineSuite` that
had run the scenario left a log's writing thread and a sampler's meters behind until the process ended. Fixed
in the same shape as the five world scenarios beside it. It is not covered by a test: neither a disposed
`JsonLinesLog` nor a disposed `MetricSampler` can be seen from outside the suite, and none of the other five
scenarios' disposals is tested either; exposing a pass's log publicly to test it would put a field in the
engine's API for a test's sake.

Splitting `EngineSuite.cs` came with it: the two lines took the file to 402 of the 400 lines the guard scan
allows, so `schedule-load`'s fields, its two read-back properties, its scenario and its start moved to
`src/Economicon.Cli/EngineSuite.ScheduleLoad.cs`, the file-per-world-scenario shape the suite already has
(`EngineSuite.EntityLoad.cs`, `.JobsLoad.cs`, `.CoreLoadWorlds.cs`, `.FieldImage.cs`, `.PackOrder.cs`).
Nothing of the scenario changed and its tests were not touched.

### Decision: how the single-world scenario gets its eight worker threads (T2, 2026-12-10)

**Options:**
- **Share the suite's existing eight-thread pool** (`_coreLoadJobs`, built by the suite for the three
  eight-world diagnostics variants). The suite's scenarios run one after another and a pool's workers sleep
  between passes, so the one world has all eight threads to itself while it is measured. One pool of workers
  per suite instead of two.
- **A second pool of eight threads for this scenario alone.** Sixteen worker threads alive in a process that
  measures eight at a time, on a machine the owner games on; the agent job already holds `econ` to a subset
  of the cores (`scripts/agent-job.ps1`), so eight extra sleeping workers compete for the same mask.
- **`_worldJobs`, the suite's one-thread scheduler** used by `diag-load`, `schedule-load` and `entity-load`.
  Not an option for this scenario: the epic's shape is ten systems visiting every entity *in parallel
  chunks*, and the goal measures it on eight worker threads.

**Sources:** the suite as shipped (`EngineSuite.cs`, `EngineSuite.CoreLoadWorlds.cs`), which already builds
one eight-thread pool for the whole suite and comments that a pass makes its workers once;
`work/m1-jobs/progress.md` T9 on the chunk size measured fastest for this world; and the sixteen runs above,
in which the shared pool measured a median of 1.999 to 2.230 ms with no hitch in thirteen of them.

**Chosen:** share the pool. The scenarios are sequential, so a second pool would buy nothing a shared one
does not give and would cost eight idle threads on a mask the owner's game shares. The 8-worlds variants'
reported numbers did not move: their medians against baselines recorded before this task were +1.5 to +4.4 %,
inside the run-to-run spread of a busy machine, and all three still pass.

### Decision: where the chunk count a world scenario reports comes from (T2, 2026-12-10)

**Options:**
- **One method on the module, `ChunksPerTick(chunkSize)`.** The module knows its visit systems, its entities
  and its field rows; the host knows the chunk size it hands the world. Both scenarios then report the same
  arithmetic, and `CoreLoadWorlds` multiplies by its eight worlds.
- **A second private helper in `EngineSuite.CoreLoad.cs`**, beside the `ChunksOf` one `CoreLoadWorlds`
  already had. Two copies of the same rounding-up, in two files, for one world and for eight.
- **A number written down in the suite.** 1,044 for one world and 8,352 for eight, which stop being true the
  moment the size or the chunk size is passed in differently - and the whole point of the shape is that they
  are passed in.

**Sources:** `src/Economicon.Cli/CoreLoadWorlds.cs` as shipped, whose `WorkOn` built the count from a private
`ChunksOf`; the code-quality rule on searching for an existing helper before writing a near-duplicate; and
the fast shape test, which computes 1,044 as `(10 * 98) + 64` from the sizes rather than reading the module's
answer back at itself.

**Chosen:** the method on the module. It is the type that holds the sizes, a mod that builds a world from
this module can report its own parallel work the same way, and the duplicate helper is gone.

**Reason for the one "Notes for review" entry** (`src/Economicon.Sim/PublicAPI.Unshipped.txt : changed`): the
new `CoreLoadModule.ChunksPerTick` is public, so it has to be declared or the build fails `RS0016`.

**Follow-ups noticed** (none earns a task):
- `core-load`'s maximum budget of 13.9 ms is 5.8x its quiet worst tick, where `entity-load`'s is 17x and
  `schedule-load`'s 11x its own. Three of sixteen runs on this busy PC had a worst tick over it (14.0 to
  19.6 ms) while none came near the median or - but once - the 99th percentile. Nothing to do here: a
  provisional budget may be tightened and never loosened, and the number is the owner's. It is worth his
  attention when he looks at the numbers in a quiet window, because this is the scenario whose worst tick
  an eight-thread pass makes most exposed to the operating system taking a core away.
- The scenario's live-entity count goes in the report under `liveEntityCount`, the name `entity-load` already
  uses, so a reader comparing the two scenarios reads one name. The constant now sits in
  `EngineSuite.EntityLoad.cs` as `LiveEntityCountName`.

### The full `econ bench engine --json` report of the exit-0 run

```json
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-acceptance\\benchmarks\\baselines.jsonl","passed":17,"failed":0,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":61100,"percentile99Nanoseconds":65900,"maximumNanoseconds":112200,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 61100 ns is \u002B2.9 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 65900 ns is -0.9 % against its baseline of 66500 ns."],"recorded":null,"produced":null,"counts":null,"systems":[{"system":"diag:system0","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":20600},{"system":"diag:system1","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":16000},{"system":"diag:system2","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":57300},{"system":"diag:system3","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":21500},{"system":"diag:system4","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":10000},{"system":"diag:system5","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":44000},{"system":"diag:system6","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":42100},{"system":"diag:system7","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":20000},{"system":"diag:system8","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":41500},{"system":"diag:system9","phase":"Update","medianNanoseconds":6100,"percentile99Nanoseconds":7800,"maximumNanoseconds":41200}],"finalStateHash":"0xE4F564B215F1AB88","storeHashes":[{"store":"engine:entity-ids","hash":"0x26F2A1148CF52011"}],"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1372700,"percentile99Nanoseconds":1403700,"maximumNanoseconds":1416400,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1372700 ns is \u002B1.3 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1403700 ns is \u002B1.6 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":4432700,"percentile99Nanoseconds":4494400,"maximumNanoseconds":4566900,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 4432700 ns is \u002B4.6 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4494400 ns is \u002B3.4 % against its baseline of 4347100 ns."],"recorded":null,"produced":null,"counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:rng-draws","passes":true,"medianNanoseconds":2519600,"percentile99Nanoseconds":3345700,"maximumNanoseconds":3415000,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":2346900,"percentile99Nanoseconds":2410000,"maximumNanoseconds":2435600},"failures":[],"againstTheBaseline":["engine:rng-draws: the median of 2519600 ns is \u002B7.4 % against its baseline of 2346900 ns.","engine:rng-draws: the 99th percentile of 3345700 ns is \u002B38.8 % against its baseline of 2410000 ns, more than the 25 % tolerance."],"recorded":null,"produced":"0xD1E940238A00AE71","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:entity-ids","passes":true,"medianNanoseconds":7700,"percentile99Nanoseconds":8700,"maximumNanoseconds":59600,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":7300,"percentile99Nanoseconds":10400,"maximumNanoseconds":80100},"failures":[],"againstTheBaseline":["engine:entity-ids: the median of 7700 ns is \u002B5.5 % against its baseline of 7300 ns.","engine:entity-ids: the 99th percentile of 8700 ns is -16.3 % against its baseline of 10400 ns."],"recorded":null,"produced":"0x3E04D91D9703ECE4","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:schedule-load","passes":true,"medianNanoseconds":13800,"percentile99Nanoseconds":16100,"maximumNanoseconds":21300,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":11500,"percentile99Nanoseconds":13700,"maximumNanoseconds":59700},"failures":[],"againstTheBaseline":["engine:schedule-load: the median of 13800 ns is \u002B20.0 % against its baseline of 11500 ns, more than the 10 % tolerance.","engine:schedule-load: the 99th percentile of 16100 ns is \u002B17.5 % against its baseline of 13700 ns."],"recorded":null,"produced":null,"counts":null,"systems":[{"system":"engine:system005","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":800},{"system":"engine:system000","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2200},{"system":"engine:system015","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system010","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2100},{"system":"engine:system025","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2700},{"system":"engine:system020","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2500},{"system":"engine:system035","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system030","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":1400},{"system":"engine:system045","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2700},{"system":"engine:system040","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system055","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system050","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":3500},{"system":"engine:system065","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system060","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system075","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system070","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system085","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":3100},{"system":"engine:system080","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system095","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system090","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":3700},{"system":"engine:system105","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2300},{"system":"engine:system100","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system115","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system110","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2100},{"system":"engine:system125","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2300},{"system":"engine:system120","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system135","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":5100},{"system":"engine:system130","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system145","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system140","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system155","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system150","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system165","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2400},{"system":"engine:system160","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system175","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system170","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system185","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system180","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system195","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":4800},{"system":"engine:system190","phase":"ApplyCommands","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system006","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":5300},{"system":"engine:system001","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system016","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system011","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system026","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system021","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system036","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system031","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system046","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":4900},{"system":"engine:system041","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system056","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system051","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system066","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system061","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2500},{"system":"engine:system076","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system071","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2100},{"system":"engine:system086","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2200},{"system":"engine:system081","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2600},{"system":"engine:system096","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system091","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2800},{"system":"engine:system106","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system101","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system116","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system111","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system126","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":3000},{"system":"engine:system121","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system136","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2300},{"system":"engine:system131","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system146","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2500},{"system":"engine:system141","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2200},{"system":"engine:system156","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system151","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2900},{"system":"engine:system166","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":3000},{"system":"engine:system161","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system176","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system171","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system186","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system181","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system196","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system191","phase":"PreUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system007","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2500},{"system":"engine:system002","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system017","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system012","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2500},{"system":"engine:system027","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2100},{"system":"engine:system022","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2300},{"system":"engine:system037","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system032","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system047","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2700},{"system":"engine:system042","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":3100},{"system":"engine:system057","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system052","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system067","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system062","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system077","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system072","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system087","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2300},{"system":"engine:system082","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system097","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system092","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2200},{"system":"engine:system107","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system102","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system117","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system112","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system127","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2700},{"system":"engine:system122","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system137","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system132","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system147","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system142","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system157","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system152","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2600},{"system":"engine:system167","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2500},{"system":"engine:system162","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system177","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system172","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system187","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2100},{"system":"engine:system182","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":3800},{"system":"engine:system197","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system192","phase":"Update","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":4100},{"system":"engine:system008","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":4600},{"system":"engine:system003","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2700},{"system":"engine:system018","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system013","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":1600},{"system":"engine:system028","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system023","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2300},{"system":"engine:system038","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system033","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system048","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2600},{"system":"engine:system043","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system058","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":3700},{"system":"engine:system053","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system068","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2600},{"system":"engine:system063","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system078","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system073","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2100},{"system":"engine:system088","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":7000},{"system":"engine:system083","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2700},{"system":"engine:system098","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system093","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system108","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system103","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system118","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system113","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system128","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":4900},{"system":"engine:system123","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system138","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system133","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system148","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system143","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":3000},{"system":"engine:system158","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system153","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system168","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2400},{"system":"engine:system163","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system178","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system173","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system188","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2500},{"system":"engine:system183","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system198","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system193","phase":"PostUpdate","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":4300},{"system":"engine:system009","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2600},{"system":"engine:system004","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system019","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2500},{"system":"engine:system014","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system029","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system024","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system039","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system034","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system049","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2500},{"system":"engine:system044","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system059","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system054","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system069","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system064","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system079","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system074","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system089","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2800},{"system":"engine:system084","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":4800},{"system":"engine:system099","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":300},{"system":"engine:system094","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system109","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system104","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system119","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system114","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2200},{"system":"engine:system129","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":3200},{"system":"engine:system124","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system139","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system134","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system149","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":4000},{"system":"engine:system144","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2400},{"system":"engine:system159","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2200},{"system":"engine:system154","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system169","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":200,"maximumNanoseconds":2300},{"system":"engine:system164","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2700},{"system":"engine:system179","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system174","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system189","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":200},{"system":"engine:system184","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2000},{"system":"engine:system199","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":100},{"system":"engine:system194","phase":"Publish","medianNanoseconds":100,"percentile99Nanoseconds":100,"maximumNanoseconds":2200}],"finalStateHash":"0xE4F564B215F1AB88","storeHashes":[{"store":"engine:entity-ids","hash":"0x26F2A1148CF52011"}],"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:hash-load","passes":true,"medianNanoseconds":1904300,"percentile99Nanoseconds":2294300,"maximumNanoseconds":2475600,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":1675700,"percentile99Nanoseconds":1817300,"maximumNanoseconds":1844600},"failures":[],"againstTheBaseline":["engine:hash-load: the median of 1904300 ns is \u002B13.6 % against its baseline of 1675700 ns, more than the 10 % tolerance.","engine:hash-load: the 99th percentile of 2294300 ns is \u002B26.2 % against its baseline of 1817300 ns, more than the 25 % tolerance."],"recorded":null,"produced":"0xDB34E59C3CEE6BE5","counts":{"unwrittenStoreHashCount":0},"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:field-image","passes":true,"medianNanoseconds":65741700,"percentile99Nanoseconds":86654100,"maximumNanoseconds":97516800,"hitches":0,"allocatedBytes":28280,"bytesAllowed":51712,"baseline":{"medianNanoseconds":58092200,"percentile99Nanoseconds":102695100,"maximumNanoseconds":114790400},"failures":[],"againstTheBaseline":["engine:field-image: the median of 65741700 ns is \u002B13.2 % against its baseline of 58092200 ns, more than the 10 % tolerance.","engine:field-image: the 99th percentile of 86654100 ns is -15.6 % against its baseline of 102695100 ns."],"recorded":null,"produced":"2347158 bytes","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:serialize-load","passes":true,"medianNanoseconds":14800,"percentile99Nanoseconds":29500,"maximumNanoseconds":82000,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":14600,"percentile99Nanoseconds":16700,"maximumNanoseconds":64100},"failures":[],"againstTheBaseline":["engine:serialize-load: the median of 14800 ns is \u002B1.4 % against its baseline of 14600 ns.","engine:serialize-load: the 99th percentile of 29500 ns is \u002B76.6 % against its baseline of 16700 ns, more than the 25 % tolerance."],"recorded":null,"produced":"10101000","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:pack-order","passes":true,"medianNanoseconds":18650300,"percentile99Nanoseconds":21854000,"maximumNanoseconds":21854000,"hitches":0,"allocatedBytes":23272536,"bytesAllowed":0,"baseline":{"medianNanoseconds":17106300,"percentile99Nanoseconds":22709300,"maximumNanoseconds":22709300},"failures":[],"againstTheBaseline":["engine:pack-order: the median of 18650300 ns is \u002B9.0 % against its baseline of 17106300 ns.","engine:pack-order: the 99th percentile of 21854000 ns is -3.8 % against its baseline of 22709300 ns."],"recorded":null,"produced":"5200 packs ordered","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:entity-load","passes":true,"medianNanoseconds":262600,"percentile99Nanoseconds":354600,"maximumNanoseconds":386100,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":230500,"percentile99Nanoseconds":270500,"maximumNanoseconds":329200},"failures":[],"againstTheBaseline":["engine:entity-load: the median of 262600 ns is \u002B13.9 % against its baseline of 230500 ns, more than the 10 % tolerance.","engine:entity-load: the 99th percentile of 354600 ns is \u002B31.1 % against its baseline of 270500 ns, more than the 25 % tolerance."],"recorded":null,"produced":null,"counts":{"liveEntityCount":100000},"systems":[{"system":"engine:entity-load-update","phase":"Update","medianNanoseconds":21000,"percentile99Nanoseconds":33500,"maximumNanoseconds":40100},{"system":"engine:entity-load-churn","phase":"PostUpdate","medianNanoseconds":40300,"percentile99Nanoseconds":58500,"maximumNanoseconds":61400}],"finalStateHash":"0x25EA0409B861474E","storeHashes":[{"store":"engine:entity-ids","hash":"0x456A451B32238846"},{"store":"engine:entity-load-counter","hash":"0x9F440DBD9675B3BE"},{"store":"engine:entity-load-extent","hash":"0xEAEEB8908E112FF8"},{"store":"engine:entity-load-weight","hash":"0xD96EA9DF0D7449D2"}],"parallelWork":null,"medianLimit":null,"addedCost":null},{"scenario":"engine:jobs-load-1-thread","passes":true,"medianNanoseconds":4103300,"percentile99Nanoseconds":5293600,"maximumNanoseconds":5451700,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":3168500,"percentile99Nanoseconds":3266200,"maximumNanoseconds":3274400},"failures":[],"againstTheBaseline":["engine:jobs-load-1-thread: the median of 4103300 ns is \u002B29.5 % against its baseline of 3168500 ns, more than the 10 % tolerance.","engine:jobs-load-1-thread: the 99th percentile of 5293600 ns is \u002B62.1 % against its baseline of 3266200 ns, more than the 25 % tolerance."],"recorded":null,"produced":"0x030B47FBA13AE3FB","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":{"threadCount":1,"chunkSize":1024,"chunkCount":977},"medianLimit":null,"addedCost":null},{"scenario":"engine:jobs-load-8-threads","passes":true,"medianNanoseconds":779000,"percentile99Nanoseconds":894700,"maximumNanoseconds":895200,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":437000,"percentile99Nanoseconds":475400,"maximumNanoseconds":486300},"failures":[],"againstTheBaseline":["engine:jobs-load-8-threads: the median of 779000 ns is \u002B78.3 % against its baseline of 437000 ns, more than the 10 % tolerance.","engine:jobs-load-8-threads: the 99th percentile of 894700 ns is \u002B88.2 % against its baseline of 475400 ns, more than the 25 % tolerance."],"recorded":null,"produced":"0x030B47FBA13AE3FB","counts":null,"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":{"threadCount":8,"chunkSize":1024,"chunkCount":977},"medianLimit":{"ofScenario":"engine:jobs-load-1-thread","ofMedianNanoseconds":4103300,"ratio":0.19,"limit":0.5},"addedCost":null},{"scenario":"engine:core-load","passes":true,"medianNanoseconds":2055600,"percentile99Nanoseconds":2280700,"maximumNanoseconds":2585000,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":2056900,"percentile99Nanoseconds":2253500,"maximumNanoseconds":2424100},"failures":[],"againstTheBaseline":["engine:core-load: the median of 2055600 ns is -0.1 % against its baseline of 2056900 ns.","engine:core-load: the 99th percentile of 2280700 ns is \u002B1.2 % against its baseline of 2253500 ns."],"recorded":null,"produced":null,"counts":{"liveEntityCount":100000},"systems":[{"system":"engine:core-load-fold","phase":"Update","medianNanoseconds":143200,"percentile99Nanoseconds":198900,"maximumNanoseconds":226500},{"system":"engine:core-load-visit-0","phase":"Update","medianNanoseconds":161100,"percentile99Nanoseconds":185600,"maximumNanoseconds":216800},{"system":"engine:core-load-visit-1","phase":"Update","medianNanoseconds":160600,"percentile99Nanoseconds":187900,"maximumNanoseconds":222200},{"system":"engine:core-load-visit-2","phase":"Update","medianNanoseconds":160400,"percentile99Nanoseconds":186000,"maximumNanoseconds":239100},{"system":"engine:core-load-visit-3","phase":"Update","medianNanoseconds":160300,"percentile99Nanoseconds":187300,"maximumNanoseconds":234300},{"system":"engine:core-load-visit-4","phase":"Update","medianNanoseconds":160100,"percentile99Nanoseconds":182400,"maximumNanoseconds":258800},{"system":"engine:core-load-visit-5","phase":"Update","medianNanoseconds":160000,"percentile99Nanoseconds":178900,"maximumNanoseconds":241500},{"system":"engine:core-load-visit-6","phase":"Update","medianNanoseconds":160100,"percentile99Nanoseconds":178700,"maximumNanoseconds":235700},{"system":"engine:core-load-visit-7","phase":"Update","medianNanoseconds":159800,"percentile99Nanoseconds":178400,"maximumNanoseconds":195400},{"system":"engine:core-load-visit-8","phase":"Update","medianNanoseconds":159800,"percentile99Nanoseconds":177600,"maximumNanoseconds":203000},{"system":"engine:core-load-visit-9","phase":"Update","medianNanoseconds":160100,"percentile99Nanoseconds":187300,"maximumNanoseconds":243000},{"system":"engine:core-load-churn","phase":"PostUpdate","medianNanoseconds":69000,"percentile99Nanoseconds":105600,"maximumNanoseconds":113200}],"finalStateHash":"0x6CF0D71E08FB928E","storeHashes":[{"store":"engine:core-load-extent","hash":"0xE623EA570C39140F"},{"store":"engine:core-load-field","hash":"0x57C6CF0AE15E54BC"},{"store":"engine:core-load-level","hash":"0x809FBC33DDE34E51"},{"store":"engine:core-load-total","hash":"0xEEEEC5B9FF8521F6"},{"store":"engine:core-load-weight","hash":"0x35BD8D24BCAFE2A5"},{"store":"engine:entity-ids","hash":"0xB385962AB8395E61"}],"parallelWork":{"threadCount":8,"chunkSize":1024,"chunkCount":1044},"medianLimit":null,"addedCost":null},{"scenario":"engine:core-load-8-worlds-no-diagnostics","passes":true,"medianNanoseconds":21521400,"percentile99Nanoseconds":25580800,"maximumNanoseconds":25580800,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":18941900,"percentile99Nanoseconds":23150400,"maximumNanoseconds":23150400},"failures":[],"againstTheBaseline":["engine:core-load-8-worlds-no-diagnostics: the median of 21521400 ns is \u002B13.6 % against its baseline of 18941900 ns, more than the 10 % tolerance.","engine:core-load-8-worlds-no-diagnostics: the 99th percentile of 25580800 ns is \u002B10.5 % against its baseline of 23150400 ns."],"recorded":null,"produced":"0x12D8BEC2D9246ADA","counts":{"logLinesDropped":0,"logLinesWritten":0,"metricSeries":0,"zonesClosed":0},"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":{"threadCount":8,"chunkSize":1024,"chunkCount":8352},"medianLimit":null,"addedCost":null},{"scenario":"engine:core-load-8-worlds-capture-off","passes":true,"medianNanoseconds":20641500,"percentile99Nanoseconds":22093200,"maximumNanoseconds":22093200,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":19236000,"percentile99Nanoseconds":20345700,"maximumNanoseconds":20345700},"failures":[],"againstTheBaseline":["engine:core-load-8-worlds-capture-off: the median of 20641500 ns is \u002B7.3 % against its baseline of 19236000 ns.","engine:core-load-8-worlds-capture-off: the 99th percentile of 22093200 ns is \u002B8.6 % against its baseline of 20345700 ns."],"recorded":null,"produced":"0x12D8BEC2D9246ADA","counts":{"logLinesDropped":0,"logLinesWritten":100800,"metricSeries":800,"zonesClosed":0},"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":{"threadCount":8,"chunkSize":1024,"chunkCount":8352},"medianLimit":null,"addedCost":{"overScenario":"engine:core-load-8-worlds-no-diagnostics","medianNanoseconds":-879900,"percentile99Nanoseconds":-3487600,"maximumNanoseconds":-3487600,"allowedMedianNanoseconds":4304280}},{"scenario":"engine:core-load-8-worlds-capture-on","passes":true,"medianNanoseconds":20383500,"percentile99Nanoseconds":21438400,"maximumNanoseconds":21438400,"hitches":0,"allocatedBytes":0,"bytesAllowed":0,"baseline":{"medianNanoseconds":19348100,"percentile99Nanoseconds":20383000,"maximumNanoseconds":20383000},"failures":[],"againstTheBaseline":["engine:core-load-8-worlds-capture-on: the median of 20383500 ns is \u002B5.4 % against its baseline of 19348100 ns.","engine:core-load-8-worlds-capture-on: the 99th percentile of 21438400 ns is \u002B5.2 % against its baseline of 20383000 ns."],"recorded":null,"produced":"0x12D8BEC2D9246ADA","counts":{"logLinesDropped":0,"logLinesWritten":100800,"metricSeries":800,"zonesClosed":1030176},"systems":null,"finalStateHash":null,"storeHashes":null,"parallelWork":{"threadCount":8,"chunkSize":1024,"chunkCount":8352},"medianLimit":null,"addedCost":{"overScenario":"engine:core-load-8-worlds-no-diagnostics","medianNanoseconds":-1137900,"percentile99Nanoseconds":-4142400,"maximumNanoseconds":-4142400,"allowedMedianNanoseconds":4304280}}]}
```

## 2026-12-10 - T3: the thread sweep and eight worlds on one pool, with the CI size in the workflow

**What changed.** Two whole-world equality proofs over `core-load` now share one statement of the size they
run at.

- `tests/Economicon.Sim.Tests/CoreLoadSize.cs` is new: it reads the entity count from
  `ECONOMICON_CI_ENTITIES` and builds the load. Unset or empty (a developer's machine, and the owner's PC)
  means the scenario's own full shape - 100,000 entities, 1,000 churn, a 65,536-row field store. Set, it
  means that many entities with the scenario's churn and a field store of 8,192 rows, and it refuses a value
  that is not a whole number or is below 10,000 (goal.md's floor, the bottom of design section 1's range).
  `CoreLoadSizeTests` covers all five cases, including that `TheWorldsLoad()` reads that variable by name.
- `CoreLoadThreadSweepTests` (the sweep `m1-jobs` shipped) now takes its world from that one place instead of
  choosing a size off the generic `CI` flag. Its ticks, thread counts and expectations are unchanged.
- `CoreLoadManyWorldsTests` is new and slow: eight worlds, seeds 1 to 8, each on a thread of its own and all
  released by a barrier so their chunks are in one shared eight-thread pool together, over the load's fill
  ticks plus 100 more. Each world's whole trail must equal the trail its seed leaves with no other world in
  the process, and the eight trails' hashes must all differ. `CoreLoadWorld` gained an optional
  `sharedJobs`, the shape `WorldHost` already had: with a pool handed in it makes none of its own and disposes
  none.
- `.github/workflows/ci.yml` sets `ECONOMICON_CI_ENTITIES: 10000` beside `TRAIL`. **The one-line reason:**
  the build servers must run both proofs at a smaller world, and the count belongs in the owner's own file
  rather than in a constant inside a test (questions.md, A2). The gate script is untouched.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 25.9s` (build 16.0s, tests (fast) 8.3s, guard scan 1.6s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 306.4s` (build 22.1s, tests (all) 282.6s), both
  proofs at the full 100,000 because the variable is unset here.
- `dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~CoreLoadManyWorldsTests"`: 2 passed at
  full size (NUnit 10 s of ticks after the fixture's eight runs; 35 s wall with the build).
- `dotnet test ... --filter "FullyQualifiedName~CoreLoadThreadSweepTests"`: 4 passed, 17 s of ticks at full
  size, 2 s at 10,000.
- `CoreLoadSizeTests`: 6 passed, 27 ms.

**What the two proofs catch.** Each was seen red, and each mutation reverted:

| Mutation | What turned red |
|---|---|
| `CoreLoadVisit` adds `Fixed64.FromRaw(Environment.CurrentManagedThreadId)` to every row it writes - a line no analyzer bans | the eight-worlds equality: `Values differ at index [0]` ... `Values differ at index [8]`, `Expected: HashTrailEntry { Tick = 1, Store = engine:core-load-level, Hash = 9074047349329445957 }`, `But was: ... Hash = 559712343982331916` |
| `CoreLoadWorld` builds every world on seed 1 | the distinctness check: `Expected: 8 But was: 1` |
| `CoreLoad` keeps a static `_removalsSoFar` counter in the removal walk | the build, before any test: `error ECON0102: '_removalsSoFar' is a static field that can be reassigned, which a tier L simulation assembly must not have` - the attempt to plant a cross-world leak the proof would catch was refused by the compiler, so the proof was shown with the thread-id line instead |

### Decision: the CI entity count, and how it reaches the two proofs (T3, 2026-12-10)

**The variable and the count:** `ECONOMICON_CI_ENTITIES`, set to `10000` in `.github/workflows/ci.yml`'s
workflow-level `env` block, so every job of the workflow sees it and the gate step - which runs `main`'s
`check.ps1` - passes it down to the test host without the script knowing anything about it. The tests use the
full 100,000 wherever it is unset, and refuse a count below 10,000.

**Options:**
- **The named variable in the workflow file** (goal.md, *Decisions already made*; questions.md, A2). One
  visible place, in a file the owner controls, and a developer machine can never silently run a smaller world
  because some tool set a generic flag.
- **Keep reading the generic `CI` flag**, as the sweep did on `main`. No workflow change, but the size then
  lives in a constant inside a test, every tool that sets `CI` shrinks the proof, and the count cannot be
  changed without changing a test.
- **Pass it through `scripts/check.ps1`.** Ruled out by goal.md: the gate script is a process file and CI runs
  `main`'s copy of it, so a branch could not change the count it is judged by.

**Measurements for the 10-minute rule** (goal.md: full size unless the sweep and the many-worlds test
together take more than ten minutes on a CI runner):

| | sweep | eight worlds | together |
|---|---|---|---|
| This PC, 100,000 entities | 17 s | 25 s | 42 s |
| This PC, 10,000 entities | 2 s | 8 s | 10 s |
| A hosted runner, 10,000 (estimated at the 10.5x factor below) | ~21 s | ~84 s | ~1 m 45 s |
| A hosted runner, 100,000 (same factor) | ~3 m | ~4 m 20 s | **~7 m 20 s** |

The 10.5x factor is `m1-jobs`' own measurement of a hosted runner against this PC on the same build
(work/m1-jobs/progress.md, T11: "the runner that failed is 10.5x this PC on the same build"), and that child
also measured the same macOS runner varying 2.7x from one run to the next. 7 m 20 s against a 10-minute
limit, times a 2.7x spread on the slowest runner, crosses it; the hosted runners have four logical CPUs, so
the sweep's 32-thread case is also the case the factor understates. Two runs on the three runners show the
same thing from the other side - the whole slow tier is already most of the limit, and the runners' own
variance is larger than the thing being measured:

| Run | Windows | Linux | macOS | What the sweep ran at |
|---|---|---|---|---|
| CI 48501192009 (`main`, `docs: finish m1-jobs`) | tests 596.2 s | 463.4 s | 361.2 s | 10,000, off the generic flag |
| CI 48516577423 (this branch, `ab4937a`) | tests 638.4 s | 317.8 s | 571.7 s | 100,000: the commit had moved the sweep onto the variable, which that commit did not yet set |

**Chosen:** 10,000 entities, named in the workflow file. Equality is what CI proves and it does not depend on
the size (goal.md, epic risk); the full size stays where the cores are, on the owner's PC, where both proofs
run in every `check.ps1 -Full`. 10,000 is the floor goal.md sets, and the tests refuse anything lower, so the
count cannot drift below the smallest world the engine is designed for.

**An experiment that gave nothing.** Pinning a local `dotnet test` to four logical CPUs
(`Start-Process ... ; $p.ProcessorAffinity = 0xF`) to stand in for a hosted runner did not bind: the sweep
took the same 17 s of ticks as unpinned, because the test host is not that process's child in the way the
affinity would be inherited (MSBuild and vstest node reuse). The runner evidence above is from the runners
themselves instead.

**What it costs the gate.** The full gate on this PC, with the owner's games and other lanes running: before
this task `GREEN in 285.5s` (tests 265.2 s, T2's entry), after `GREEN in 306.4s` (tests 282.6 s). About 17 s
of slow tier for eight full-size worlds advanced twice over - under a minute, so no task and no question
(workflow doc, *Keep the goal the size it was approved at*).

### Both proofs on the three runners

CI 48519315334 on this branch (`82126c2`), with `ECONOMICON_CI_ENTITIES: 10000` in place, ran both proofs at
10,000 entities on all three systems; the owner's PC runs them at 100,000 in every `check.ps1 -Full`, because
the variable is unset here.

| Runner | Size both proofs ran at | `tests (all)` (the whole slow tier) | Gate |
|---|---|---|---|
| Windows x64 | 10,000 | 624.1 s | `RED in 701.1s` (see below) |
| Linux x64 | 10,000 | 350.6 s | `GREEN in 391.2s` |
| macOS ARM64 | 10,000 | 460.0 s | `GREEN in 508.3s` |

Against the three references for the same step - `main` with the sweep at 10,000 off the generic flag
(596.2 / 463.4 / 361.2 s) and this branch with the sweep at full size (638.4 / 317.8 / 571.7 s) - the whole
slow tier moves less between runs of the same code than between runners, so the two proofs at 10,000 are a
small part of a step that is already 5.8 to 10.4 minutes, and well inside the ten minutes the two of them are
allowed.

**The red Windows job is not this task's work, and is a limit this task's load reached.**
`GameOutsideTheSolutionTests.ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame`
failed with `System.TimeoutException : dotnet build ... Game.slnx ... -c Release was stopped after
00:01:00`: `FixtureGame.BuildTimeout` is a flat one minute for a build of a whole game solution against a
full copy of the engine, and `m1-jobs` measured the hosted runners' whole-solution build at 64.9 s and 67.2 s
with nothing else running (work/m1-jobs/progress.md, T11), listing that shape of flat limit as a follow-up.
The same test was green on the Windows runner of the run before this one and on `main`, and green again on
the very next commit (CI 48521982406, nothing touched but this file), so it is not systematic and nothing was
loosened for it. It stays what `m1-jobs` already listed: a flat stuck detector a minute wide over work the
runners themselves measure at over a minute, which this goal's added slow-tier load now tips over now and
then. **Follow-up for the owner's list:** derive `FixtureGame.BuildTimeout` and `FixtureProject.BuildTimeout`
from the machine, as `PassTimeLimit` already is, or raise them past the runners' measured whole-solution
build.

**The green run.** CI 48521982406 (`d5bda40`): all four jobs green - the three OS gates, the NativeAOT job and
the trail comparison.

| Runner | Size both proofs ran at | `tests (all)` | Gate |
|---|---|---|---|
| Windows x64 | 10,000 | 473.9 s | `GREEN in 532.8s` |
| Linux x64 | 10,000 | 390.8 s | `GREEN in 440.3s` |
| macOS ARM64 | 10,000 | 548.3 s | `GREEN in 600.1s` |
| This PC (`check.ps1 -Full`) | 100,000 | 282.6 s | `GREEN in 306.4s` |

**What was looked at, beyond the tests.** `dotnet run --project src/Economicon.Cli -- info --json` ->
`{"engine":"Economicon","contractVersion":0,"assemblies":[...{"name":"Economicon.Sim","tier":"L"}...],"jobThreads":15}`,
so the worlds both proofs build come from the assembly `econ` itself reports at tier `L`; and the trails the
proofs compare are the world's own `HashTrail`, the same one `econ hash-trail` writes (T6's work).

**Follow-ups noticed in T3** (neither is a task here):
- `FixtureGame.BuildTimeout` and `FixtureProject.BuildTimeout` are flat one-minute stuck detectors over
  builds the hosted runners measure at over a minute; one of them turned a Windows job red once under this
  task's load and was green on the next commit. Derive them from the machine as `PassTimeLimit` is.
- `WorldThreadSweepTests`, the stores sweep `m1-jobs` shipped, runs a fixed 10,000 rows everywhere and does
  not read the new variable. It needs no size from the machine today; if it ever grows, it reads
  `CoreLoadSize` rather than a flag of its own.

## 2026-12-10 - T4: allocation counted on every thread a core-load tick runs on

**What changed.** The `Economicon.Testing` helper and `econ bench` now hold a tick to allocating nothing on
the worker threads as well as on the thread that runs it:

- `Economicon.Core.Jobs.WorkerBytes` (new, public): the bytes a `JobScheduler`'s worker threads have
  allocated. One chunk for each thread of the pool; each thread writes its own
  `GC.GetAllocatedBytesForCurrentThread()` into its chunk's slot and waits there for the others, so no thread
  runs two chunks and no thread is left out. The calling thread's slot stays at nothing, because whoever
  measures reads that count itself.
- `Economicon.Testing.Allocation.MeasureEveryThread` (new, declared public) and
  `Economicon.Testing.AllocatedBytes`: the same measurement as `Measure`, with a reading of the other
  threads handed in, answering the bytes of the calling thread and of those threads separately. `Measure` is
  now that call with nothing to add, so both share one body and both keep both refusals (a host that
  collects in the background, a fixture NUnit may run beside others).
- `engine:core-load` counts the suite's eight pool threads: `AllocatedOnOtherThreads` on the scenario, read
  by `ScenarioMeasurement` before and after the measured ticks, so the report's `allocatedBytes` is every
  thread that ran the tick. A fresh reading is made in each pass's start, as its world, log and sampler are.

### Decision: how worker-thread allocation is counted, in the helper and in the bench (T4, 2026-12-10)

**Options:**

- **(A) The whole process's count.** `GC.GetTotalAllocatedBytes(precise: true)` around the measured runs.
  The docs: "Gets a count of the bytes allocated over the lifetime of the process. The returned value does
  not include any native allocations", and `precise` "If `true`, gather a precise number; otherwise, gather
  an approximate count. Gathering a precise value entails a significant performance penalty." Measured here:
  a reading costs 1,479 ns, and with one 1 MB array allocated on a thread outside the pool between two
  readings it rose by 1,049,296 B while the pool's own threads had allocated nothing. So it cannot tell the
  measured work's bytes from another thread's unrelated work - a test host, a game's own threads or the
  runtime's all land on it - which is the one thing the goal's risk section names.
- **(B) Counting inside the work itself.** What `m1-jobs` shipped for `jobs-load`
  (`src/Economicon.Cli/JobsLoad.cs:91`, `DrawnAmounts.AllocatedOnWorkers`): each chunk body reads its own
  thread's count at that thread's first chunk and at the end of every chunk. Exact, and it cannot catch
  another thread's work, but every load has to carry the reading inside its own chunk bodies. For
  `core-load` that would put measurement machinery inside the ten visit systems and the fold, in the tier L
  simulation assembly, and the `Economicon.Testing` helper could not offer it at all: the helper never sees
  the chunk bodies.
- **(C) A reading job over the pool's own threads.** The chosen one, above. Measured here: 0 B while a
  thread outside the pool allocated 1 MB; a reading costs 0.06 ms on 8 threads and 0.33 ms on 32 with the
  workers asleep (longest of 200 readings: 0.28 ms and 0.45 ms), and a measurement takes two of them, not one
  per tick.

**Sources:** `GC.GetTotalAllocatedBytes` and `GC.GetAllocatedBytesForCurrentThread` on learn.microsoft.com,
opened this session (https://learn.microsoft.com/en-us/dotnet/api/system.gc.gettotalallocatedbytes,
https://learn.microsoft.com/en-us/dotnet/api/system.gc.getallocatedbytesforcurrentthread: the second "Gets
the total number of bytes allocated to the current thread since the beginning of its lifetime", which is why
no thread can read another's); `src/Economicon.Cli/JobsLoad.cs` and
`tests/Economicon.Core.Tests/Jobs/ThreadAllocations.cs` for what `m1-jobs` shipped; and the two experiments
whose numbers are above, run in this worktree while other lanes ran on the PC.

**Chosen:** (C). It is exact for three reasons, each pinned by a test: every number comes from the thread
itself, the only thread that can read it; the sum is over the pool's own threads alone
(`Read_WhileAThreadOutsideThePoolAllocated_CountsNoneOfIt`); and the reading itself allocates nothing on
them, so two readings around the work differ by exactly what the work allocated
(`Read_TwiceWithNoChunkInBetween_CountsNothingOfItsOwn`, and
`MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn`, which reads the answer
against the arrays the workers' chunks made: 4,120 B each, to the byte). It also serves both callers from
one mechanism - the helper cannot be used by `econ bench`, which must not reference NUnit - and it leaves
both the sim assembly and the scheduler alone. The route the goal says to park, the scheduler reading its
own workers around a call, would have changed `JobScheduler`'s public surface (goal.md, *Scope*, Out); it was
not needed, because `WorkerBytes` uses the scheduler's public `Run` and nothing else.

**What a reading refuses.** A reading made for more threads than the pool has never sees its last thread
arrive, and says so with the number that did (`Read_MadeForMoreThreadsThanThePoolHas_RefusesSayingWhoArrived`);
one made for fewer is refused as soon as a chunk lands on a thread past its slots
(`RunChunk_OnAThreadPastTheThreadsTheReadingWasMadeFor_RefusesNamingBoth`, which hands the chunk over as the
scheduler would, since which thread takes which chunk is chance). The wait is a bounded spin of
`Thread.Yield()` and not a clock or a sleep: a tier L assembly reads no clock, and `Thread.Sleep` is banned
repo-wide ("Never sleep; wait on a real condition").

**The mutation that proves the count is of the workers.** `Waste = new byte[64]` added to a `core-load` visit
chunk (`src/Economicon.Sim/CoreLoadVisit.cs`) turned the new fast tests red with **18,792,840 B on the
workers and 3,207,160 B on the tick thread at 8 threads**, and **22,000,000 B all on the tick thread at 1
thread**: 22,000 B a tick either way, which is 250 chunks (ten visit passes of 25) x 88 B, an array of 64
bytes and its 24-byte header. The line was reverted (`git checkout --`) and both tests are green again.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 15.7s` (build 5.0s, tests (fast) 8.2s, guard scan
  1.5s), green on four runs in a row after the test size below was settled.
- New tests: `WorkerBytesTests` (nine, `tests/Economicon.Core.Tests/Jobs`), `AllocationTests` and
  `AllocationBesideOtherFixturesTests` and the background-collection fixture's `AllocationTests` (four
  between them, for the new member and its two refusals), `CoreLoadAllocationTests` (the two below), and
  `BenchParallelScenarioTests.Bench_AScenarioWhoseChunksAllocateOnItsWorkers_FailsOnThoseBytes_AndExitsOne`.
- `CoreLoadAllocationTests.Advance_OfTheCoreLoadWorldAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker`
  at 1 and 8 threads: 1,000 measured ticks after 100 warm-up ticks, **0 B on the tick thread and 0 B on every
  worker**, in **245 ms** and **59 ms**. The size is 160 entities over the four archetypes, 16 removed and 16
  spawned a tick in each, a field store of 64 rows, chunks of 16. It started at 400 entities, where the
  one-thread run measured 468 ms alone but reached the gate's one-second limit inside a loaded
  `check.ps1` run (`tests (fast)` red once in ten runs); at 160 it is 245 ms with four times that margin.
- The bench counts a byte allocated on a worker:
  `Bench_AScenarioWhoseChunksAllocateOnItsWorkers_FailsOnThoseBytes_AndExitsOne` (added here; the test that
  was already there, `Bench_AScenarioThatCountedBytesOnOtherThreadsInItsMeasuredTicks_FailsOnThem_AndExitsOne`,
  hands the verb a number rather than allocating on a real thread). Its scenario's chunks allocate only when
  they run on a worker, so every byte the verb reports is a worker's; the verb fails the scenario, says the
  bytes were "on the tick's thread and the threads the scenario counts itself", exits 1, and ran the whole
  scenario twice, which is its rule that a count above zero is confirmed by a second pass.
- `BenchJson_TheEnginesSuite_RunsEveryTickOfCoreLoad_AndCarriesItsSystemsHashesAndLiveCount` (slow tier,
  full size, 29 s): `allocatedBytes` 0 with the eight pool threads counted.

**`econ bench engine --json` at full size, Release, on the owner's PC.** `engine:core-load` reports
**0 bytes per tick with the eight pool threads counted**, and keeps its budget: median 2,137,200 ns, 99th
percentile 2,407,200 ns, maximum 2,587,400 ns, 0 hitches, 100,000 entities left alive, +3.9 % on its median
against the baseline T2 recorded. The counted zero is the whole report's story too: every world scenario and
every tick scenario reads 0 bytes, and the only two that read more are the two that are allowed to
(`engine:field-image` 28,280 B and `engine:pack-order` 23,272,536 B, both loading content rather than
ticking a world).

The PC was busy, so the run was taken three times: once while this session's own test loops ran, twice with
nothing of this session beside it. Each time the verb exited 1 on **one** scenario of another child, and a
different one each time, always on a single long tick rather than a median:
`engine:jobs-load-1-thread`'s 99th percentile at 7,617,400 ns and then 7,223,600 ns against its 6,900,000 ns
budget (its median 7,116,100 ns, then 3,977,100 ns, then 4,834,300 ns, against a baseline of 3,168,500 ns),
and on the third run `engine:serialize-load`'s maximum at 324,900 ns against 300,000 ns while jobs-load
passed. That is the shape of a busy machine, not a regression: nothing here touches those scenarios, their
worlds or their budgets, which are another child's and the owner's to change (goal.md, *Owner decides*).
`core-load` itself kept its budget on all three runs with 0 hitches and 0 bytes: medians 2,423,700 ns,
2,137,200 ns and 2,029,600 ns against a 4,000,000 ns budget. The *Benchmarks* item's "exits 0" is confirmed
at finish, on the quietest window the PC gives.

**How long a reading waits before it refuses.** 3,000,000 looks, each a `Thread.Yield()`. A reading that
answers spends almost none of them (0.06 ms on 8 threads, 0.33 ms on 32, with the workers asleep), while the
bound itself is 0.4 s of waiting on this PC and more on a hosted runner of two cores, which runs the same
fast tests on a pool of eight. The one test that spends the whole bound,
`Read_MadeForMoreThreadsThanThePoolHas_RefusesSayingWhoArrived`, is in the slow tier for that reason; every
other test of the reading is fast.

**Notes for review this task added, with their reasons.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `WorkerBytes` and its two members, the mechanism
  the bench and the tests both read the pool's threads through (goal.md, *Owner files this goal may change*).
- `src/Economicon.Testing/PublicAPI.Unshipped.txt`: declares `Allocation.MeasureEveryThread` and
  `AllocatedBytes`, the helper extension goal.md's *Allocation* item asks for.
- No test was removed, renamed or skipped, no suppression added and no setting changed.

**What was looked at, beyond the tests.**
`dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` (the report above): `core-load`'s
line read back from the JSON, with its bytes at 0, its twelve systems' times and the live entity count, which
is how an agent sees that the counting is on and what it says.

**Two races the first version of the new tests had, and what makes them deterministic.** Nothing makes a
worker take a chunk of any particular call: with sixteen tiny chunks the calling thread can drain a whole
call before a sleeping worker wakes. The bench test passed four runs and then failed a fifth inside
`check.ps1`, with the verb reporting 0 bytes because every measured tick had run on the calling thread alone
(the workers had only taken chunks of the warm-up ticks). Both tests now force the split: the bench
scenario's calling-thread chunks wait for a worker to run one (`TimeoutException` after 30 s, as
`CallerThreads` does), and the `MeasureEveryThread` test resets the chunks' meeting before every call, so
every thread of the pool runs a chunk of every call. Each test then asserts the chunks a worker really ran -
at least one for every tick of both passes, and at least one per worker per measured call - so a tick that
quietly ran on one thread fails the test instead of passing it. Both run green on three runs in a row, and
the whole gate on four of five (see the follow-up below for the fifth).

**Follow-ups noticed in T4** (none is a task here):
- The gate's flat one-second limit on a fast test tripped once in five `check.ps1` runs on two of
  `m1-jobs`' scheduler tests, `Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn` (1.1 s) and
  `Run_WithWorkForEveryThread_RunsChunksOnThatManyThreadsEachWithItsOwnNumber(8)` (1.4 s), in a run whose
  whole fast tier took 18.6 s instead of its usual 8.2 s. Both take 50 ms and under a millisecond when run
  on their own here, so what the run measured was the PC, not the tests. Nothing in this task touches them.
  It is the same shape of finding T3 recorded for `FixtureGame.BuildTimeout`: a flat limit over work whose
  time is the machine's.
- `JobScheduler` does not say how many threads it was made with, so `WorkerBytes` is handed the count, as
  `Profiler` is. A reading made for the wrong count is refused rather than wrong, but a thread count on the
  scheduler would make the mismatch impossible. It is the scheduler's own public surface, so it is the
  owner's call (goal.md, *Scope*, Out).
- The three eight-world diagnostics scenarios `m1-jobs` shipped count no worker bytes
  (`AllocatedOnOtherThreads` is none on them), so their reported bytes are their tick thread's alone. They
  could read their shared pool through `WorkerBytes` as `core-load` now does; their world and budget are
  another child's, so this goal leaves them as shipped.
- `engine:jobs-load-1-thread`'s 99th-percentile budget sits at 6.9 ms over a baseline of 3.27 ms, and one
  long tick in a thousand trips it on a busy PC. Either the budget or the hitch is worth a look by whoever
  owns that scenario.

## 2026-12-10 - T5: the three fields for every world scenario, and the sim's tier in the native build

**What changed.** Every scenario of `econ bench engine --json` that advances a world now reports the order its
systems ran in, each system's median, 99th percentile and maximum, and the world's final state hash with the
store hashes it was folded from. The one-world scenarios already did (`diag-load`, `schedule-load`,
`entity-load`, `core-load`); the three eight-world diagnostics variants did not, and now do through two new
readers in `Economicon.Sim`:

- `WorldSystemTimes.Over(worlds)`: every system in run order with each tick's time added up over the worlds,
  which is what a system cost the whole process's tick (the owner, 2026-12-06: never per world). It refuses
  worlds that do not line up (a different schedule or different ticks held), naming where they differ.
- `WorldStateHashes.Over(worlds)`: each world's final state hash under its own seed, in the order the fold
  combines them, folded by the rule a world folds its stores' hashes by. It replaces
  `CoreLoadWorlds.FoldedStateHash()`, so the engine keeps one rule for combining hashes.

The variants' worlds now keep the measured ticks of a pass (`TimedTickCapacity`), where they kept one tick:
without it a system's three numbers would all be the last tick's. The fold they used to report in the
`produced` line is gone from there - it is the `finalStateHash` field now, and the same number twice in one
report is noise.

`econ info --json` already listed `Economicon.Sim` with tier `L`, and `InfoCommandTests.InfoJson_ExitsZero_`
`AndWritesTheEngineAndItsAssembliesAsOneJsonObject` pins the whole line byte for byte, the Sim entry included;
the NativeAOT job now greps for that entry beside the `Economicon.Core` one it already greps for.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 26.0s`. New and changed tests:

- `WorldSystemTimesTests.Over_SeveralWorldsOfOneSchedule_AddsWhatEachSystemTookInEveryWorld` (two worlds on
  clocks of different steps, so the sum is a number neither world holds),
  `Over_WorldsThatRunDifferentSystems_FailsNamingThePlaceTheSchedulesDiffer`, `Over_NoWorldAtAll_FailsSayingSo`.
- `WorldStateHashesTests.Over_SeveralWorlds_GivesEachWorldsFinalStateHashUnderItsSeed_FoldedInThatOrder` (the
  fold worked out in the test by the hashing package itself, not by the code under test),
  `Over_AWorldThatHasClosedNoHashTick_FailsSayingSo`, `Over_NoWorldAtAll_FailsSayingSo`.
- `BenchCoreLoadReportTests`, new: a `core-load` world at the shape tests' small size (400 entities, 40 churned
  a tick, a 64-row field store, chunks of 16, two threads), handed to the verb as a mod's world scenario
  would be. One test holds the twelve systems in run order with three times each, strictly ordered and above
  zero on the microsecond clock; the other holds that the reported final state hash is the fold of the last
  trail entry of a world of the same seed and size advanced the same ticks (fill, then warm-up and measured)
  outside the bench. Checked that the second one fails: advancing the world beside it one tick fewer turned it
  red, and it was put back.
- `EngineSuiteTests.Scenarios_OfTheEnginesSuiteThatTickAWorld_AllReportTheirSystemsAndTheirStateHashes` (fast):
  the scenarios that answer for systems and the ones that answer for state hashes are the same seven, in the
  suite's order. A world scenario added without the fields drops out of a list and the test is red.
- `EngineSuiteTests.BenchJson_TheOtherWorldScenariosOfTheSuite_EachCarryTheirSystemsAndTheirFinalStateHash`
  (slow, 3 s): `diag-load`, `schedule-load` and `entity-load` in one pass, each report carrying its systems
  with the three numbers, its final state hash and its store hashes.
- `CoreLoadWorldsTests.BenchJson_TheThreeDiagnosticsVariants_ReportTheirCostAndLeaveTheSameState` now reads the
  three variants' state from `finalStateHash` and `storeHashes` (eight entries, `world seed 1` to
  `world seed 8`) instead of the `produced` line, and holds that the variant with no diagnostics reports
  core-load's twelve systems in run order, the two with them those twelve and the diagnostics load's ten, and
  that every system of a variant carries its three numbers. The whole fixture: `Failed: 0, Passed: 3` in 46 s
  (37 s before the task).
- `CoreLoadWorldsTests.Scenarios_TheDiagnosticsVariantsBeforeAPass_CountNothingAndFoldNoState` renamed to
  `..._CountNothingAndHaveNoSystemsOrState`: the reason is that the fold it read is no longer a field of the
  scenario, and before a pass the variants now answer as the one-world scenarios do - no systems, and a
  refusal from the state hashes rather than a number of no world.

**Notes for review added by this task.**
- `.github/workflows/ci.yml`: the NativeAOT job greps the native `info --json` for `Economicon.Sim` at tier
  `L` beside `Economicon.Core` (goal.md, *Done when*, "Visibility"; an owner file marked `open`).
- `.github/workflows/ci.yml:120-121`, two lines removed: the one-tier step and its single `grep` were replaced
  by a step that greps for both tiers, one line each. Nothing is checked less: the `Economicon.Core` grep is
  the first line of the new step, and a step of several greps fails on the first that finds nothing.
- `tests`, one test renamed: `CoreLoadWorldsTests.Scenarios_TheDiagnosticsVariantsBeforeAPass_`
  `CountNothingAndFoldNoState` is now `..._CountNothingAndHaveNoSystemsOrState`, because the fold it read is
  no longer a field of those scenarios (it is the state hash field every world scenario reports in), and the
  test holds the new answer before a pass: no systems, and a refusal rather than a hash of no world.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the two `Over` readers declared, which the bench and a mod with
  several worlds both report through (goal.md, *Owner files this goal may change*).

### Decision: the final state hash's fold (T5, 2026-12-10)

**Options:**
- **The fold `m1-table-stores-hashing` shipped.** `World.FinalStateHash()` is `HashTrail.HashOfTheLatestTick()`:
  xxHash3 over the latest hash tick's store hashes, each as eight little-endian bytes, in the trail's order,
  which is the store IDs' order. `WorldStateHashes.Of` already hands it to a report beside those store hashes,
  and `econ hash-trail`, the CI comparison and `diag-load`, `schedule-load` and `entity-load` all read it.
- **A fold chosen here.** goal.md allows one only if that child shipped none. It would be a second rule for
  combining hashes in one engine, and every number already recorded (the trail files CI compares, the
  variants' folded hash) would move.

**Sources:** `src/Economicon.Sim/HashTrail.cs:72-84` (the fold itself) and `src/Economicon.Sim/World.cs:129`;
`src/Economicon.Sim/WorldStateHashes.cs`; `tests/Economicon.Sim.Tests/WorldFinalStateHashTests.cs`, which
works the number out with the hashing package in the test. Measured here:
`BenchCoreLoadReportTests.BenchJson_ACoreLoadPass_CarriesTheFoldOfTheLastTrailEntryOfThatWorldsTicks` recomputes
the fold from the trail's public read and gets the number the report carries.

**Chosen:** the shipped fold, unchanged, for every world scenario; nothing is chosen here. The goal's own item
is met by pinning it against a world run outside the bench rather than by picking a rule.

### Decision: how a scenario that ticks eight worlds reports the three fields (T5, 2026-12-10)

**Options:**
- **Added up over the worlds, hashes folded by seed** (chosen). The systems are read from each world through
  `WorldSystemTimes.Of` and each tick's times added, so one row per system holds what that system cost the
  process's tick; the state is the eight worlds' own final state hashes, each under its seed, folded into one
  number. Twelve or twenty-two system rows and eight hash rows, whatever the world count.
- **One world's numbers, the seed-1 world's.** Cheapest, and wrong for what the scenario measures: the owner
  asked for the cost of the whole process's tick, never per world (2026-12-06), and a report of one world of
  eight would say a tick costs an eighth of what it costs.
- **Every world's systems separately** (8 x 22 rows) **and every store of every world** (8 x 6 rows). It says
  which world a divergence is in without a second run, but it is not what the scenario measures, and the three
  numbers would then be eight different tick costs under one scenario name. The per-world final hashes already
  name the world that diverged, and that world's seed run alone reports its stores.

**Sources:** `work/m1-jobs/goal.md` and this goal's *Decisions already made* on the diagnostics row (the cost
of the whole process's tick); `src/Economicon.Cli/CoreLoadWorlds.cs` as `m1-jobs` shipped it, whose
`FoldedStateHash` already combined the eight worlds' hashes with the trail's own rule - the chosen option is
that same rule, with the worlds named. Measured here: the three variants' fixture runs in 46 s against 37 s
before, so keeping the measured ticks' times for eight worlds costs about 9 s of the slow tier and 29 KB of
setup (8 worlds x 22 systems x 21 ticks x 8 bytes).

**Chosen:** the first. It is the one reading that answers what the scenario is for, it reuses the fold the
engine already has, and it keeps a report of eight worlds the same shape as a report of one.

### What the report looks like, from the CLI

`dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` on the owner's PC: **exit 0**, all
17 scenarios passing, every one that ticks a world carrying the three fields and no other carrying them.

| Scenario | Systems reported | Final state hash | Store or world rows |
|---|---|---|---|
| `diag-load` | 10 | `0xE4F564B215F1AB88` | 1 |
| `schedule-load` | 200 | `0xE4F564B215F1AB88` | 1 |
| `entity-load` | 2 | `0x25EA0409B861474E` | 4 |
| `core-load` | 12 | `0x6CF0D71E08FB928E` | 6 |
| 8 worlds, no diagnostics | 12 | `0x12D8BEC2D9246ADA` | 8 |
| 8 worlds, capture off | 22 | `0x12D8BEC2D9246ADA` | 8 |
| 8 worlds, capture on | 22 | `0x12D8BEC2D9246ADA` | 8 |

The three variants leave the same state, as they did before this task, now in the field every world scenario
says it in. The eight-world rows are `world seed 1` to `world seed 8`.

The per-system numbers say the sum over worlds is real at full size: the fold system's median is 141.2 us in
the one-world scenario and 1,162.1 us in the eight-world one (8.2x), and a visit system's 162.8 us against
1,340.6 us (8.2x). The eight-world medians add up to 15.5 ms of a 20.0 ms process tick, the rest being the
per-tick work outside the timed systems. `core-load`'s own median was 2.06 ms against its 4 ms budget, with
0 bytes on every thread. The PC was busy throughout (the owner's games and other lanes).

The two scenarios that allocate are unchanged: `field-image` 28,280 bytes of the 51,712 its pass is allowed,
and `pack-order`, which may allocate at all because loading runs as a background job and never in a tick.

## 2026-12-10 - T6: the `core-load` trail reaches the cross-machine comparison

**What changed.** `econ hash-trail engine` now writes a sixth section, `engine:core-load`: every store's hash
at the end of every one of 128 ticks of one `core-load` world, a line per store per tick, in tick order. The
section is declared in `EngineTrail.Sections()` beside the five that were there, so the comparing job in CI
needed no change at all - it compares whatever trails arrived, byte for byte, and holds no list of sections
(`.github/compare-trails.ps1`, header). `CoreLoadTrail` holds the world: the load's shape at 10,000 entities,
1,000 churned a tick, a field store of 8,192 rows, chunks of 1,024, two worker threads, seed 1. Nothing of it
is read from the machine.

A line reads `engine:core-load <store id> <tick> ok <hash>`, for example
`engine:core-load engine:core-load-level 10 ok bcea790087e1ec08`. The ticks run from the world's eleventh (the
ten fill ticks are its setup) to its 138th, and within a tick the stores come in the trail's own order, which
is their IDs'. Tick-major, so the first line two machines differ in is the earliest tick that moved and not
merely the first one listed, and it names the store.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 40.2s`. New and changed tests:

- `CoreLoadTrailTests` (fast, 0.3 s for the fixture), new:
  `Section_OverAPrefixOfItsTicks_HoldsEveryStoresHashOfEveryTick_InTickThenStoreOrder` builds a world of the
  section's own load, seed and chunk size beside it, keeps every tick in that world's own hash trail, and
  holds the section's lines against it word for word - the store IDs, the tick numbers, the hashes and their
  order. `..._NamesTheTickAndTheStoreOnEveryLine` holds that a line names both.
  `Section_WrittenTwiceInOneProcess_HoldsTheSameLines` is the same-machine agreement the comparison rests on.
  `Trail_TheWorldItsCoreLoadSectionAdvances_IsTheSizeTicksAndSeedTheSectionNames` reads the world's inputs
  back and holds the tick count at or above the hundred the goal asks for.
- `EngineTrailTests.Trail_HoldsEverySectionTheEngineDeclares_InTheOrderTheyAreDeclaredIn` and
  `HashTrailJsonTests.HashTrailJson_TheSections_AreTheEnginesInTheOrderTheyWereWritten` now name six
  sections, the new one last. Those two lists are what lets the comparing job hold no list of its own.
- `EngineTrailTests` and `TestModTrailTests` pass a small tick count to `EngineTrail.Sections`, as they
  already pass a small input count: those fixtures read the trail's shape, which holds at any number of
  ticks, and a world of the section's size costs the fast tier more than every row they fold.
- Slow tier, unchanged and green with the section in: `HashTrailCommandTests`
  (`HashTrail_OverTheWholeInputSet_WritesNoCarriageReturnAndStaysInsideTheBound`, no carriage return and
  inside the 1 MB bound, and `HashTrail_RunTwiceInOneProcess_WritesTheSameBytes`), `EngineTrailTests`'
  culture cases, and `EconProcessTests.HashTrail_WrittenByTwoProcesses_IsTheSameBytes` - two real processes,
  the same bytes.

**What it looks like from the CLI.** `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll hash-trail
engine --out <file>`: `Trail engine written to <file> (458945 bytes)`, with 768 `engine:core-load` lines (128
ticks x 6 stores: the load's five and the world's own store of entity IDs) and ticks 10 to 137. `--json`
lists the six sections with their line counts and fingerprints, `engine:core-load` last at 768 lines.

### Decision: how the `core-load` trail reaches the comparison (T6, 2026-12-10)

**Options:**
- **A sixth section of the engine trail** (chosen): `engine:core-load`, written by the verb that already
  exists and compared by the job that already runs. `EngineTrail`'s own header says this is the route it was
  built for - "a later goal adds a section here and changes nothing in CI" - and `compare-trails.ps1` holds
  no list of sections or files, so nothing in `.github/` changes. The four producers (Windows x64, Linux
  x64, macOS ARM64 and the NativeAOT binary) each write one file and the comparing job demands all four.
- **A trail of its own**, `econ hash-trail core-load --out <file>`, uploaded as a fifth to eighth artifact.
  It would separate the world's hashes from the number and draw rows, but it costs a step in each of the four
  producing jobs and raises the comparing job's expected file count to eight - four changes to an owner file
  for a separation the section name already gives, since every line names its section and the summary
  reports per section.
- **A new output read from `econ bench --json`** (the report's final state hash). Rejected: the bench is not
  run in the comparing jobs, the number is one fold of one tick rather than every store of 128 ticks, so a
  divergence would not say which tick or store moved, and goal.md's own risk note asks for the smallest
  route and not an M2 verb.

**Sources:** `src/Economicon.Cli/EngineTrail.cs` lines 12-20; `.github/compare-trails.ps1` lines 1-13 (no
list of sections, no list of files, and it reports the first differing line); `.github/workflows/ci.yml`
lines 88-102 (the producing step, kept its own step "so the job log times it against the 60 s budget") and
lines 209-230 (the comparing job, four files expected); `tests/Economicon.Cli.Tests/HashTrailCommandTests.cs`
line 18 (the 1 MB bound).

**Chosen:** the section. Measured on the owner's PC (Release, busy with the owner's games and other lanes),
four runs of the whole verb: 3.40, 3.48, 3.51 and 3.52 s of the 60 s the step is given, writing 458,945 bytes
of the 1,048,576-byte bound (44%). The section's share of the file is exact: the same verb with the section
cut to one tick wrote 411,092 bytes, so a tick costs 377 bytes and the section 48,230 (4.6% of the bound).
Its share of the time is under the measurement's own noise - those one-tick runs read 3.72, 5.63, 6.09 and
6.60 s, the PC having got busier - and T3's numbers for this size (a 2 s sweep of about 440 ticks in the test
host) put the section's 138 ticks at about 0.6 s.

### Decision: the section's world - size, seed, ticks, threads and what a row holds (T6, 2026-12-10)

**Options:**
- **10,000 entities, 1,000 churned a tick, 8,192 field rows, chunks of 1,024, two threads, seed 1, 128
  ticks, every tick written in full** (chosen).
- **The scenario's full size** (100,000 entities, 65,536 field rows). The comparison is about results and not
  speed, and the full size costs ten times the ticks' work and ten times the fill (100 setup ticks against
  10) on every runner, including the hosted ones, where T3 measured a factor of about 10.5 against this PC.
  It would also put a world of 100 fill ticks in the fast test that reads the section's rows, which the 1 s
  rule does not hold at.
- **Fewer ticks (100, the goal's floor)**, or **a sample of ticks with a fold line per store** as the number
  rows do. A sample would hide exactly what the section is for: the tick a divergence first shows in. At 377
  bytes a tick, writing every tick costs 4.6% of the file bound, so sampling buys nothing.
- **The machine's thread count** instead of two. Rejected: nothing about the trail may be read from the
  machine, or a runner of two cores and a PC of sixteen would be comparing different runs. Two makes a chunk
  run beside another chunk, which one would not; that the count changes no result is the thread sweep's
  proof (`CoreLoadThreadSweepTests`), not this section's.

**Sources:** `tests/Economicon.Sim.Tests/CoreLoadSize.cs` (10,000 entities and 8,192 field rows are the size
the hosted equality proofs run at, and 10,000 is the floor goal.md sets); progress.md, T3 (the hosted factor,
and the 2 s sweep at this size); docs/design, section 1 (10,000 is the bottom of the world sizes the engine
is built for); `src/Economicon.Cli/EngineSuite.CoreLoad.cs` (the suite's own world, which this one is built
like). Measured here: the file and time numbers in the decision above, and the fast fixture at 0.3 s.

**Chosen:** the first. Ten chunks of entities for each visit system and eight of field rows still split the
work several ways, so the ordered reduction and the parallel visits are what the comparison covers; 128 ticks
is above the goal's hundred and inside both bounds with room; and a row holding one store's hash for one tick
is what makes a red CI log say where to look. A row carries the outcome word `ok` where another section's
carries an operation's outcome, so every line of the file is one shape.

### The CI run: the trail compared across the three systems and the native build (T6)

CI 48539802796 on this branch
(`45fb0b4`), with the `core-load` section in the trail: **green**, all five jobs - the three OS jobs, the
NativeAOT job and `compare-trails`. **Seed 1, 10,000 entities, 1,000 churned a tick, 8,192 field rows, chunks
of 1,024, two worker threads, 128 ticks.** The comparing job's verdict: `All 4 trails are the same bytes.`

| Producer | Trail file | Bytes | SHA256 | The write step |
|---|---|---|---|---|
| Windows x64 | `trail-windows-x64.txt` | 458,945 | `D7589B6F...F43E6EF4` | 5.7 s |
| Linux x64 | `trail-linux-x64.txt` | 458,945 | `D7589B6F...F43E6EF4` | 4.6 s |
| macOS ARM64 | `trail-macos-arm64.txt` | 458,945 | `D7589B6F...F43E6EF4` | 7.7 s |
| Linux x64, NativeAOT | `trail-linux-x64-aot.txt` | 458,945 | `D7589B6F...F43E6EF4` | 4.9 s |
| The owner's PC (Release, busy) | written here | 458,945 | `D7589B6F...F43E6EF4` | 3.4 s |

Every write is inside the step's 60 s budget with over 50 s to spare, the slowest being macOS ARM64 at
7.7 s, and the file is 44% of its 1 MB bound. The whole hash of the file is the same on five machines and
builds, this PC's own run included, so the section's hashes of a `core-load` world's six stores over 128
ticks are byte-identical on Windows, Linux, macOS ARM64 and the build games ship as.

**Follow-up noticed.** `EngineTrail`'s header says 128 sample lines a row leave the file "at about 0.4 MB of
the 1 MB bound - room for the section a later goal adds". That room is now taken (0.44 MB): a reader adding a
seventh section has about 0.56 MB, which the line no longer says. One line of comment, no behaviour.

## 2026-12-10 - T7: the comparison catches a line that reads the machine

**What was done.** A throwaway branch, `throwaway/core-load-platform-line`, added one line to a `core-load`
system and changed nothing else. In the spawn loop of `CoreLoad.RecordSpawns`
(`src/Economicon.Sim/CoreLoad.cs`, the `if (weight)` branch), the weight a spawn starts with became

```csharp
spawned.Set(_weight, tick - spawn + Environment.NewLine.Length);
```

`Environment.NewLine` is two characters on Windows and one on Linux and macOS, so every entity Windows spawns
into the two archetypes that carry a weight starts one higher than the same entity elsewhere. The line needs
no suppression: nothing bans `Environment.NewLine` in a simulation assembly
(`quality/BannedSymbols.Sim.txt` bans only `TickCount`, `TickCount64` and `ProcessorCount` of `Environment`),
and no analyzer or single-machine test can see it. The fast check here was green with it in (`GREEN in 22.0s`),
and so was every gate job on all three systems in CI. Only the trail comparison caught it.

**The red run.** [48542679103](https://github.com/tgg12321/economicon/actions/runs/48542679103)
(`92aab9b`, the line's own commit): `check
(windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all **success**,
`compare-trails` **failure** - the one job that puts the four machines' bytes side by side. Its log:

```
  trail-linux-x64-aot.txt  458945 bytes  sha256 6B64A5E4...4D9EA7DC
  trail-linux-x64.txt      458945 bytes  sha256 6B64A5E4...4D9EA7DC
  trail-macos-arm64.txt    458945 bytes  sha256 6B64A5E4...4D9EA7DC
  trail-windows-x64.txt    458945 bytes  sha256 CD2421A2...72FCF193
The hash trails do not agree:
  trail-windows-x64.txt differs from trail-linux-x64.txt at line 5825, byte 411017.
    trail-linux-x64.txt has : engine:core-load engine:core-load-weight 10 ok 2a5058803fcb655a
    trail-windows-x64.txt has : engine:core-load engine:core-load-weight 10 ok f2ad0950c9591967
```

**The two platforms that differed, and where.** **Windows x64 against Linux x64** (and so against macOS ARM64
and the NativeAOT build, which agreed with Linux byte for byte, as did the two of them with each other). The
first differing line is **5825**: the `core-load` section's weight-component store at **tick 10**, the first
tick the section writes, which is the first tick after the ten that fill the world. 128 lines differ in all -
that store's line in every one of the section's 128 ticks - and no other line of the 458,945-byte file moves:
not the level, the extent, the field, the fold total or the entity IDs, since the line touched only the
weight. A red log so names the tick and the store to look at, which is what the section was shaped for (T6).

**The same difference measured here first.** Before the run, on this PC (Release), the verb wrote the trail
twice: once as the branch stood (`Environment.NewLine.Length`, 2 on Windows) and once with that term replaced
by the literal `1`, which is what a one-character-newline machine computes. `cmp`: `differ: char 411018, line
5825`; 128 differing lines; the two hashes at line 5825 `f2ad0950c9591967` and `2a5058803fcb655a` - the same
two hashes, the same line and the same count CI then reported from four real machines.

**The green run.** The line was reverted on the same branch (`8d2b495`, which left the branch's tree
byte-identical to this goal branch: `git diff goal/m1-acceptance --stat` printed nothing) and the branch's
checks run again: [48550252666](https://github.com/tgg12321/economicon/actions/runs/48550252666) (`f95763f`)
is **green in all five jobs**, `compare-trails` included. Its log:

```
  trail-linux-x64-aot.txt  458945 bytes  sha256 D7589B6F...F43E6EF4
  trail-linux-x64.txt      458945 bytes  sha256 D7589B6F...F43E6EF4
  trail-macos-arm64.txt    458945 bytes  sha256 D7589B6F...F43E6EF4
  trail-windows-x64.txt    458945 bytes  sha256 D7589B6F...F43E6EF4
All 4 trails are the same bytes.
```

That is the same whole-file hash T6's green run and this PC wrote (`D7589B6F...F43E6EF4`), so the one line is
all that moved and removing it put the four machines back on the same bytes.

**Two runs in between, both red for reasons outside this branch.** The revert's own first run
([48545017242](https://github.com/tgg12321/economicon/actions/runs/48545017242)) and one re-run of it
([48547488694](https://github.com/tgg12321/economicon/actions/runs/48547488694)) failed, on a tree identical
to this goal branch's own green run 48541914863 of twenty minutes earlier. Neither failure was the code's:

- **The hosted Linux image changed under the runs.** GitHub moved `ubuntu-latest` to `ubuntu-26.04` (image
  `20261207.23`) while they were queued, and on that image `apt-get update` fetched only
  `packages.microsoft.com` - no Ubuntu archive index at all - so the render smoke's driver step died with
  `E: Package 'mesa-vulkan-drivers' has no installation candidate` (exit 100) and the job never reached the
  trail. The comparing job then reported `Expected 4 trail files, 2 arrived`, which is the behaviour it was
  built for: a missing trail is a failure, never "nothing was compared". The third run's Linux job installed
  the driver and passed, as did the run on `main` at the same minute, so the image was broken for about a
  quarter of an hour and needed no change here. Worth knowing when a Linux job fails at that step again.
- **A one-minute build timeout** in `ReleaseBuild_WithTheEngineRootGivenFromOutside_ShipsTheEngineBesideTheGame`
  (`tests/Economicon.Quality.Tests`) on a hosted Windows runner, in a test that builds a game solution and
  never touches `core-load`. It passed on the next run. A follow-up, not a task: the test gives one minute to
  a `dotnet build` of a whole solution on a machine whose speed it does not control.

**The branch.** `throwaway/core-load-platform-line` is **never merged**, and the guard does not allow an
agent to delete a remote branch (`PreToolUse` hook: "Not allowed: force push, mirror or deleting remote
branches"). It stays on GitHub with its four commits - the line, its revert, and two empty commits that
asked for a re-run - and goes in the summary for the owner to delete. Nothing of it reaches this goal branch:
`git grep -n NewLine -- src/Economicon.Sim/` finds nothing here.

### Decision: which platform-dependent line to add (T7, 2026-12-10)

**Options:**
- **`Environment.NewLine.Length` in a spawn's weight** (chosen). It reads the machine, it is not banned, and
  it lands in a component store that some system writes every tick, so the difference is hashed from the
  section's first tick onward and in every later one.
- **A branch on `OperatingSystem.IsWindows()`** in a visit system, goal.md's other example. It would work the
  same way, but the visit's level is the value two fast tests re-derive from the formula
  (`CoreLoadVisitTests`, `CoreLoadFoldTests`), so the gate would have gone red on Windows before CI ever
  compared anything, and the point of the exercise is a line only the cross-machine comparison can catch.
- **A line in the fold or the field pass.** Same objection: `CoreLoadFoldTests` holds the field's rows
  against the formula.

**Sources:** `quality/BannedSymbols.Sim.txt` lines 8-10 (which `Environment` members are banned);
`tests/Economicon.Sim.Tests/CoreLoadVisitTests.cs` line 108 and `CoreLoadFoldTests.cs` line 44 (the two
tests that re-derive a level and a field row); the two runs above and the local two-trail measurement.

**Chosen:** the weight. No test on one machine reads a spawned weight's value, so every gate job stayed
green and the comparison was the only check left to catch it - exactly the proof the goal asks for.

## 2026-12-10 - T8: a mod's module and its scenario in a `core-load` world

**What was done.** `testmods/TestMod` gained the workshop's night shift: a module of the mod's own pack
(`src` names nothing of it) that joins a `core-load` world through the public API alone, and a benchmark
scenario of its own that measures one tick of such a world.

- `testmods/TestMod/NightShiftModule.cs`: module `testmod:nights`, version 4.2.0, depending by ID on
  `engine:core-load` and nothing else. It registers a table store (`testmod:station-tally`, six stations of
  one `long` column), an entity component (`testmod:crate`, a `long`), the archetype and query those crates
  live in, and one system (`testmod:night-shift`, `Update`) declared `After = [engine:core-load-visit-8]`
  and `Before = [engine:core-load-visit-9]`, writing its two stores. The system stacks fourteen crates in
  the world's first tick through the world's own command buffer, tallies every station each tick with the
  tick's own number in the value, and adds what a station tallied to the crates standing at it. The engine's
  module and systems are named by ID as strings: nothing of the engine's is referenced in the mod's code.
- `testmods/TestMod/NightShiftBenchmark.cs`: the mod's fourth scenario, `testmod:night-shift`, a pass over a
  world of its own module and `CoreLoadModule(400, 40, 64)` on a pool of two threads, chunks of 16, 5
  warm-up and 101 measured ticks, with the three fields every world scenario answers by
  (`WorldSystemTimes.Of`, `WorldStateHashes.Of`) and its own produced number.
- `tests/Economicon.Cli.Tests/NightShiftTests.cs`: eight tests, all fast tier.
- `tests/Economicon.Cli.Tests/NamesAlreadyInUseTests.cs`: the mod's fourth scenario name joins the three
  already read against the ID rule (an extended list, not a changed expectation).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 14.7s` (build 4.5 s, fast tests 8.1 s,
guard scan 2.1 s), with no new line under "Notes for review". The eight new tests:
`Failed: 0, Passed: 8, Duration: 194 ms` (`dotnet test tests/Economicon.Cli.Tests --filter
"FullyQualifiedName~NightShiftTests"`), so every one of them is far inside the fast tier's second.

| Test | What it would catch |
|---|---|
| `Module_TheModsOwn_IsNamedInItsOwnPackWithItsOwnVersionAndOneDependencyByName` | a module with no ID of its own, the engine's version, or no dependency |
| `World_OfTheModsModuleWithoutTheLoad_FailsToLoadNamingTheModuleItDependsOn` | a dependency the world does not enforce (it fails with `engine:core-load` in the message) |
| `World_OfTheLoadAndTheModsModule_RunsTheModsSystemBetweenTheTwoSystemsItNamedById` | the mod's system placed anywhere but between the two systems it named - the thirteen systems are asserted in full run order |
| `World_OfTheLoadAndTheModsModule_HashesTheModsStoreIntoItsTrailAtEveryTick` | a mod's table store left out of the world's hash trail |
| `World_OfTheLoadAndTheModsModule_HashesTheModsComponentFromTheTickItsCratesAreStacked` | a mod's entity component left out of the trail |
| `World_OfTheLoadAndTheModsModule_HoldsTheCratesTheShiftStacked` | a mod's spawns lost in a world that churns its own entities (418 live: 400 of the load and 14 crates) |
| `Advance_OfTheLoadAndTheModsModule_LeavesTheTrailOneWorkerThreadLeaves` | a mod's system or store making a world's result depend on the thread count (1 against 8, whole trail) |
| `BenchJson_TheModsWorldScenarioBesideTheEnginesSuite_ListsItWithItsSystemsAndItsStateHash` | the mod's scenario missing from the report when it is handed in beside the engine suite's, or reported without its systems, its state hash or the mod's stores |

**What was looked at.** The report the last test produces, read as JSON: suite `testmod`, one scenario
`testmod:night-shift`, `passes: true`, `allocatedBytes: 0`, `produced 42456`, exit 0. Its `systems` array
holds the thirteen systems in run order with `testmod:night-shift` between `engine:core-load-visit-8` and
`engine:core-load-visit-9`, each with its median, 99th percentile and maximum; `finalStateHash`
`0x5D5CE996881283B7` folds the eight `storeHashes` of the last tick, which include `testmod:crate`
(`0x0CB6DDA46A5D955B`) and `testmod:station-tally` (`0xD2B7B0F29DB60CAC`) beside the load's five and
`engine:entity-ids`. So a mod's world is measured, hashed and reported exactly as the engine's own is.

**No engine file names the mod.** `git grep -in testmod -- src/` prints nothing (exit 1, no matches). Goes
in the summary for the owner.

### Decision: where the mod's bench scenario is declared (T8, 2026-12-10)

**Options:**
- **The mod declares a `BenchmarkScenario` in its own pack and hands it to `econ bench` in-process**
  (chosen), as its three existing scenarios do (`WorkshopBenchmark`, `PricingBenchmark`,
  `SamplingBenchmark`), with the module registering the store, the component and the system.
- **A scenario registry on `ModuleBuilder`**, so `Register` could add a scenario the way it adds a system.
  Rejected: `ModuleBuilder`'s whole public surface is `AddPart`, `AddSystem`, `AddTableStore`,
  `AddComponent`, `AddArchetype`, `AddQuery` and the world's instruments
  (`src/Economicon.Sim/PublicAPI.Unshipped.txt`); a scenario registry would be a new engine mechanism with
  one caller, which the code-quality rule refuses, and `BenchmarkScenario` lives in `Economicon.Core`, which
  `Economicon.Sim` would then have to reach into the bench for. goal.md's own *Done when* says the proof is
  "a second test runs `econ bench` in-process with TestMod's scenarios handed in beside the engine's", and
  *Risks* says the same ("The report proof hands TestMod's scenarios in in-process, as the tests already
  do"), so handing it in is the shipped path and not a shortcut.

**Sources:** `src/Economicon.Sim/PublicAPI.Unshipped.txt` (the builder's full surface, no scenario call);
`src/Economicon.Cli/BenchCommand.cs:27` and `src/Economicon.Cli/Program.cs:79` (the verb takes scenarios
from its caller, and the engine's own suite is handed in the same way, not registered by a module);
`testmods/TestMod/WorkshopBenchmark.cs` (the mod's existing scenarios).

**Chosen:** the first. The mod's module registers everything a world holds; its scenario is declared beside
it in the same pack and handed to the verb, which is how the engine's own suite reaches the verb too.

### Decision: which two engine systems the mod's system goes between (T8, 2026-12-10)

**Options:**
- **The load's last two visit systems**, `engine:core-load-visit-8` and `engine:core-load-visit-9` (chosen).
- **Two systems in the middle**, say visits 3 and 4. The schedule satisfies the constraint either way, but
  it takes the lowest system ID wherever the constraints leave a choice
  (`src/Economicon.Sim/SystemOrder.cs`, Kahn's algorithm with the lowest ready ID): with visits 5 to 9 ready
  beside the mod's system, every one of them would run before a pack whose ID starts with `testmod`, and the
  run order would read as though the constraint had done nothing.

**Sources:** `src/Economicon.Sim/SystemOrder.cs` (the tie-break, and the per-phase topological order);
`testmods/TestMod/WorkshopModule.cs` (the mod's existing system goes between the last two of the
diagnostics load's ten systems, for this reason); the run order the new test asserts and the bench report
read above.

**Chosen:** the last two. The placement is then one only the constraint gives, which is what the item is
proving: a mod can put its system where it wants in another module's schedule, by ID.

**Follow-ups noticed.**
- The mod names `engine:core-load`, `engine:core-load-visit-8` and `engine:core-load-visit-9` as strings, as
  a mod must. Nothing in the engine pins those IDs as a published contract, so a later goal that renames a
  `core-load` system would break a mod silently at world load rather than at build. One line of thought for
  whoever writes the mod-loader goal; the test here catches the drift inside this repo.

## 2026-12-10 - Adversary round 1

**Verdict: SHIP.** No findings: no *Done when* item broken, no two runs made to diverge, no input the goal's
own use reaches handled wrongly, no guardrail crossed. The review ran targeted slow tiers rather than a second
full gate (33 `~CoreLoad` Sim tests at full size in 35 s, 17 Cli tests over the night-shift, bench-report,
trail and eight-world fixtures in 31 s) because this session was running `check.ps1 -Full` at the time.

**What it proved independently** (the probes that held, kept short):
- `econ hash-trail engine` in Release wrote 458,945 bytes with sha256 `d7589b6f…f43e6ef4`, byte-for-byte the
  hash this file records from Windows x64, Linux x64, macOS ARM64 and the NativeAOT producer; written twice in
  two processes, identical; 768 `engine:core-load` lines, ticks 10-137, 6 stores.
- Scaling and allocation at four times the measured size (Release, busy PC, 8 threads, 200 ticks after
  warm-up): 100,000 entities -> median 1.734 ms / p99 2.862 / max 6.844, 0 B on the tick thread and 0 B on the
  workers; 400,000 -> 7.580 / 8.820 / 8.946, again 0 B and 0 B. Cost grows about linearly (4.4x for 4x the
  world) and there is no steady-state allocation at either size.
- Mutations that must bite, bit: weakening `WorkerBytes.Reading`'s barrier to one arrival failed 4-5 of the 9
  `WorkerBytesTests` on each of three runs; planting `Waste = new byte[64]` in `CoreLoadVisit` turned the
  8-thread allocation test red with 8,957,256 B on the workers; `double x = 1.5;` in `CoreLoad.Visited` fails
  the build with `error ECON0100`. All reverted.
- Boundary and host independence: the smallest load the module accepts (8 entities, 4 churn, 1 field row,
  chunk size 1) churns five ticks without losing an entity; a ragged chunk size of 7 leaves the identical
  trail on 1, 3 and 8 threads; `StartingEntityRows` 100 vs 1,000 and `MaximumLiveEntityIds` 400 vs 40,000
  reach the identical final state hash, so no host number leaks into the hashes CI compares.
- The CI size path: `ECONOMICON_CI_ENTITIES=10000` makes the sweep and the eight-worlds proof pass, the floor
  refuses 9,000 and a non-number by name, and nothing else reads the variable - a developer machine cannot
  silently shrink. `JobScheduler(32)` really starts 31 worker threads, so the 32-thread sweep is not the
  machine's count in disguise, and neither comparison is vacuous or self-comparing.
- `git grep -in testmod -- src/` prints nothing (exit 1); TestMod's csproj has only `ProjectReference`s to
  Core and Sim with no `InternalsVisibleTo`, so its module, store, component, system-by-ID placement and
  measurement go through the public API alone.
- Every guard-scan note has its reason here, no note hides a failure, and `Economicon.Sim` and
  `testmods/TestMod` carry no suppression, `NoWarn`, lowered severity or approved exception for any of the six
  rules. `quality/`, `.editorconfig`, `Directory.Build.*`, `global.json` and `scripts/` are untouched; one
  baseline line was added and none re-recorded.

### The two notes fixed in this session

- **`CoreLoadModule.ChunksPerTick` understated a tick's chunks.** The fold cuts its field store twice - once
  to advance every row (`Jobs.Run`) and once to reduce them into the total (`Jobs.Reduce`) - and the formula
  counted one pass, so a full-size tick reported 1,044 chunks where it cuts 1,108. The count is informational
  JSON that no judgement reads, but the member is public and its own summary claimed to be the tick's chunk
  count. Fixed by naming the two passes (`FieldPasses = 2`) and counting both, with the two chunk-count
  expectations (`EngineSuiteTests.CoreLoadChunkCount`, `CoreLoadWorldsTests.ChunksATick`) and the
  eight-worlds summary corrected with it. The stored `--json` report in T2's entry above predates the fix and
  still shows `"chunkCount": 1044` for that run; every other number in it stands.
- **`EngineTrail`'s header comment was stale**, still promising "room for the section a later goal adds" at
  2.3 s and 0.4 MB. The section is now in it: about 3.5 s for the whole trail, 17 times inside the 60 s a
  runner is given, and about 0.44 MB of the 1 MB bound.

### Follow-ups the round opened (not tasks: nothing the goal's own use reaches gets them wrong)

- `CoreLoadShapeTests` asserts the per-tick hash count as `HashTrail.Count == ticks * StoreCount`, which
  `HashTrail.Record` makes true by construction; the store-level `HashCount` is never read. The real counts
  were probed and hold (every one of the six stores rehashes and changes every tick over five churned ticks at
  400 entities), but a store that stopped being written would not move this test. In the shipped engine
  `SystemStoreAccess.Revoke` marks every *declared* write store written, so "written" is by declaration: a
  fold that wrote its total only on even ticks survived all 445 fast Sim tests. Worth a test that reads each
  store's own `HashCount`, and a look at whether declaration should count as a write.
- `CoreLoadAllocationTests` does not assert that a worker actually ran a core-load chunk, unlike the two tests
  T4 hardened, so the 8-thread "0 bytes on every worker" could in principle become vacuous. It is not today
  (the planted allocation turned it red on the workers).
- `WorkerBytes.Reading` throws after a bounded 3,000,000-yield spin if a pool thread never takes a chunk; on a
  hard-oversubscribed machine that would fail an `econ bench` pass rather than report a number.
- `ScenarioMeasurement` reports pass 1's times beside pass 2's systems and state hashes when a byte count is
  confirmed by a second pass. Harmless for every scenario today (`core-load` counts 0 bytes, so no second
  pass runs, and the two passes are deterministic), but the report mixes two passes if one ever does.
- `testmod:night-shift` has no baseline in `benchmarks/baselines.jsonl`. Nothing reaches it: `econ bench
  testmod` exits 2 until the mod loader arrives, and every TestMod bench test writes its own temporary
  baseline file.
- `CoreLoadExtent` stays internal, so a mod sees the extent store's hash but not its values. The decision
  record's reason stands (no public engine type that exists only for a benchmark); recorded, not changed.

## 2026-12-10 - Finish: the gates

- `pwsh -NoProfile -File scripts/check.ps1 -Full` here, on `22c2b97`: **GREEN in 326.6s** (build 44.7 s, tests
  (all) 279.5 s, guard scan 2.3 s), with the owner's games and the other lanes on the PC.
- `../tradegame-game` built against this worktree: `EngineRoot` set to
  `C:/Users/Trenton/source/repos/economicon--m1-acceptance/` (`dotnet msbuild -getProperty:EngineRoot` answers
  that path), `git status --porcelain` empty before and after, so no file of that repo changed:
  `pwsh scripts/check.ps1 -Full` -> **GREEN in 10.4s** (build 7.8 s, tests (all) 2.3 s, guard scan 0.2 s).
- CI on the goal branch, run 48556395880 on `22c2b97`: **success in 14m26s**, all five jobs green -
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, and
  `compare-trails` with the `core-load` trail in it.

**Notes for review from that run**, each with its reason (the reasons are in the task entries above):
- `.github/workflows/ci.yml:120-121`, two lines removed from the native job: the single-tier `grep` for
  `Economicon.Core` became a two-`grep` step that checks `Economicon.Core` *and* `Economicon.Sim` (T5).
  Nothing is checked less.
- `tests`, test renamed: `Scenarios_TheDiagnosticsVariantsBeforeAPass_CountNothingAndFoldNoState` - the fold it
  read is no longer a scenario field, and the new behaviour (no systems and a refusal) is what it now asserts
  (T5).
- `.github/workflows/ci.yml` changed (CI): the `core-load` trail fed to the comparison (T6), the
  `Economicon.Sim` tier check in the native job (T5), and `ECONOMICON_CI_ENTITIES` for the equality proofs
  (T3).
- `src/Economicon.Core/PublicAPI.Unshipped.txt`, `src/Economicon.Sim/PublicAPI.Unshipped.txt`,
  `src/Economicon.Testing/PublicAPI.Unshipped.txt` changed (the declared public API): `core-load`'s surface
  for the bench, the tests and TestMod (T1), the worker-thread byte reading (T4) and the `Allocation`
  extension (T4).

**On the final head** (`4ee1768`, the two one-minute note fixes on top of `22c2b97`):
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 292.1s** (build 31.8 s, tests (all) 258.3 s,
  guard scan 2.1 s), with the same seven notes for review and no new one.
- `dotnet test tests/Economicon.Cli.Tests` over the two chunk-count fixtures and the suite: 49 passed, 0
  failed, in 3 m 38 s.
- CI run 48561624878: **failure**, and not a real one. `native-aot`, `check (windows-latest)` and
  `check (ubuntu-latest)` all succeeded; `check (macos-latest)` was **cancelled by the hosted queue** at
  14:10:02 after sitting from 13:55:01 with no step ever started, so no macOS trail was uploaded and
  `compare-trails` went red on *"Expected 4 trail files, 3 arrived"*. The three that arrived are
  byte-identical - 458,945 bytes, sha256 `D7589B6FA9D97E44FAF1EB8C999DC121CD4F4D173091A47BF10DA265F43E6EF4`,
  the same hash the green run 48556395880 and the local run produce. `gh run rerun` is outside the set the
  guard allows an agent, so the finish commit starts a fresh run instead; its result is linked in the summary.
