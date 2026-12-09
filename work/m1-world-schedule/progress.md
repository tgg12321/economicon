# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the nine *Done when* items of goal.md copied verbatim as outcomes, and 10 tasks
whose acceptance criteria trace back to them.

**Why 10 and not 6 to 8** (`plan-goal` allows up to 10 with a reason): goal.md's *Risks and unknowns* ends with
"Context size. Plan the spike, the sort, the path for later kinds of parts and the bench report as separate
tasks", which names four of them outright, and its *Approach* lists ten steps. Three *Done when* items carry
five or more checkable criteria each on their own ("Systems, phases and one order", "The world", "Room for the
next kinds of parts"), so folding any two of them into one task would pass the five-criteria limit. The split
below keeps every task a vertical slice that leaves the repo green.

Order and why:

1. **T1** is *Approach* step 1, the spike, and it is first because three sibling lanes build against what it
   decides: the registration surface, how `Register` reaches the world's services, and the public path for
   later kinds of parts (goal.md, *Risks and unknowns*, "Parallel lanes build against this surface"). It also
   measures per-system timing on the 200-system shape before any public shape is fixed, because 200 systems in
   a 50 us median leave about 250 ns each and two timestamps per system are a real share of that.
2. **T2** builds modules, their dependency order and their three load errors; **T3** adds systems, the six
   phases, the constraint sort and its four load errors, with a tick that runs them, so the hand-written
   12-system fixture is proved as soon as the order exists. The sort is its own task because goal.md asks for
   it to be, and because it carries a decision record of its own.
3. **T4** fills in what the world owns and hands out (the seed, the clock, the allocator, the services
   `Register` gets, `SystemContext`); **T5** adds the per-tick instruments (metric sampling in `Publish`,
   per-system timing, the interleaved-worlds check and the 0-byte allocation test). T4 before T5 because the
   timing needs the host `TimeProvider` the world is handed, and the interleaving check needs the samples.
4. **T6** is the public path for later kinds of parts and its throwaway test-only kind, placed after the world
   runs so the engine step can be proved in its order against a phase's systems.
5. **T7** moves `DiagLoad` and `econ diag` onto a `World` (the M0 follow-up) and judges `diag-load` against
   the main commit this branch merged; **T8** adds `engine:schedule-load` and the per-system run order and
   times in `econ bench --json`. T8 follows T7 because the report path must carry both world scenarios.
6. **T9** gives TestMod a module of its own placed between two engine systems, which needs T7's engine module,
   and lists `Economicon.Sim` in `econ info`.
7. **T10** is last and starts blocked with the reason "waits on `m1-determinism-analyzers` reaching main"
   (goal.md, *Waits on other lanes*; not an owner question). It merges that lane once it is on `main`, cleans
   up what the six rules report, and proves both gates, the sibling game repo and CI. The other nine tasks run
   meanwhile; until then the code is written as `.claude/rules/determinism.md` asks, so the merge finds little.

The empty `Economicon.Sim` project and its test project are already on `origin/main` (commit `d06abd0`), which
this branch is built on, so *Approach* step 0 needs no merge of `origin/goal/m1-sim-scaffold`.

Settings, golden and declared-API files the plan expects to change, each the agent's to make with a one-line
reason here (goal.md, *Owner files this goal may change*): `src/Economicon.Sim/PublicAPI.Unshipped.txt` and
`src/Economicon.Core/PublicAPI.Unshipped.txt` for the new public members (T2 to T9), and the tests the world
changes a value, order or API of - `TestModTests`, `DiagCommandTests`, `DiagLoadTests`, `EngineSuiteTests` and
`InfoCommandTests` (T7 to T9). No process file is touched.

The plan-level assumptions are in questions.md (A1 to A4). No question is parked for the owner.

## T1 spike: the registration surface, the part path, and what per-system timing costs (2026-12-09)

The prototype lived in git-ignored `tmp/t1/` and is not committed (questions.md, A2). It is a throwaway world of
200 systems that do nothing, with the real `JsonLinesLog`, `MetricSampler` and `Profiler` from
`Economicon.Core`, run as `econ bench` runs a scenario (`ScenarioMeasurement.PassOf`: 100 warm-up ticks, then
10,001 measured ticks each timed alone with `TimeProvider.System`, nanoseconds taken through `Int128`, nearest
rank percentiles).

### Decision: how a system is declared (T1, 2026-12-09)
**Options:**
- **An interface, `ISystem.Run(in SystemContext ctx)`.** Design section 4.4 names this shape outright ("A
  **system** is a stateless class with `Run(in SystemContext ctx)`"). One interface call per system per tick.
  Unity's Entities package takes the type-based road further still: a system is a type, and its place in the
  order comes from attributes on it - `UpdateInGroup`, `UpdateBefore`, `UpdateAfter` ("You can use the
  following attributes on a system to determine its update order"), with types found for you during "default
  world initialization" unless marked `DisableAutoCreation`
  (https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-update-order.html). The attribute
  half is not for us (principle 8 and NativeAOT rule out scanning; the epic puts reflection out of scope), but
  the type-per-system half is what this option is.
- **A delegate carried by the declaration**, `delegate void SystemRun(in SystemContext ctx)`. Bevy's systems
  are plain functions registered on the app (`add_systems`), and ordering is `.before(...)`/`.after(...)` on
  the registration rather than on a type
  (https://docs.rs/bevy_ecs/latest/src/bevy_ecs/schedule/schedule.rs.html,
  https://docs.rs/bevy_app/latest/bevy_app/trait.Plugin.html). flecs' systems are callbacks given a phase at
  declaration (`ECS_SYSTEM(world, Move, EcsOnUpdate, ...)`,
  https://www.flecs.dev/flecs/Systems.html). The attraction was avoiding 200 types for `schedule-load`.
**Sources:** the three pages above, opened this session, and the prototype in `tmp/t1/`.
**Chosen:** the interface. The reason the delegate looked necessary turned out not to exist: 200 systems are
200 *instances*, not 200 types - the prototype registers one `EmptySystem` class 200 times with 200 IDs, and
`DiagLoad`'s ten systems are ten instances of one class holding their own instruments. An interface call and a
delegate call cost the same here (the prototype's floor is 1.5 to 3.0 ns per system for the call, the context
struct and the log context together, which is the whole per-system cost before any clock is read), so nothing
was bought. The interface matches design section 4.4 exactly, so no departure from the design doc is needed,
and it keeps a system a thing with a name and a constructor that the module hands its instruments to.
`SystemContext` is a 48-byte readonly struct passed `in`.

### Decision: how `Register` reaches the world's log, sampler and profiler (T1, 2026-12-09)
**Options:**
- **Properties on `ModuleBuilder`** (`Log`, `Metrics`, `Profiler`), beside `Module` (the ID being registered)
  and the two add methods. One type for a module to learn.
- **An object `ModuleBuilder` exposes** (`builder.Services.Log`), so the same bundle can later be handed to a
  part's build and to `SystemContext` unchanged.
**Sources:** Bevy's `Plugin::build(&self, app: &mut App)` hands the plugin one object, the app itself, and
everything a plugin needs comes off it ("Configures the App to which this plugin is added",
https://docs.rs/bevy_app/latest/bevy_app/trait.Plugin.html); flecs' module import hands the world
(https://www.flecs.dev/flecs/Quickstart.html).
**Chosen:** properties on `ModuleBuilder`. One object, as both prior arts do it, and no second type whose only
job is to be passed on; the code-quality rule rules out the wrapper until two callers need it. A module that
creates a part hands it whichever of the three it needs, so a part needs no bundle of its own.

### Decision: how a module's version is written (T1, 2026-12-09)
**Options:**
- **`readonly record struct ModuleVersion(int Major, int Minor, int Patch)`** with an invariant
  `ToString()` of `1.2.3`.
- **`System.Version`.** A BCL class, already comparable, culture-free text.
**Sources:** no external source was needed or opened for this one; the evidence is in this repo, read this
session. `System.Version` leaves `Build` and `Revision` at -1 when unset, so `new Version(1, 2)` prints `1.2`
and `new Version(1, 2, 0)` prints `1.2.0`: the module list with versions is part of M3's content fingerprint
(design section 4.6), and two spellings of one version would hash differently. It is also a class, so a
module's version could be null.
**Chosen:** `ModuleVersion`, three numbers that always print one way. No comparison operators: version ranges
on dependencies are out of scope (goal.md, *Out*), so nothing compares two versions yet.

### Decision: how the world numbers its ticks (T1, 2026-12-09)
**Options:** `Advance()` with the world holding the number (design section 4.1 gives the world its clock), or
`Advance(long tick)` with the caller numbering them, as `BenchmarkScenario`'s `Action<long>` and
`DiagLoad.RunTick(long)` do today.
**Sources:** design section 4.1 and 4.2, and `src/Economicon.Cli/ScenarioMeasurement.cs:48` (the bench hands
the tick number), read this session.
**Chosen:** `World.Advance()` takes nothing. `World.Tick` is the number of the tick `Advance` will run next: it
starts at 0, so after N advances it is N, and it is also how many ticks the world has run. A caller that
numbers ticks itself could hand in a number that disagrees with the log's and the metrics' - exactly the
confusion this child is removing from `DiagLoad.RunTick`. The bench scenario ignores the number it is handed
and calls `Advance()`.

### Decision: the exception type load errors use (T1, 2026-12-09)
**Options:** `InvalidOperationException` per error; `ArgumentException` naming the modules parameter; or one
public `WorldLoadException` in `Economicon.Sim`.
**Sources:** `.claude/rules/moddability.md` ("Validate at load and report the pack, file and line. A bad mod
fails loudly at load") and `.claude/rules/visibility.md` ("Errors say where"), read this session; Bevy keeps a
dedicated `ScheduleBuildError` for exactly this set of failures, with variants for each
(https://docs.rs/bevy_ecs/latest/bevy_ecs/schedule/enum.ScheduleBuildError.html).
**Chosen:** one public sealed `WorldLoadException`, thrown by `WorldBuilder.Build` and nothing else. Every
load error is one type a host can catch at its load boundary and print, and a test asserts the type and reads
the message. One type rather than Bevy's variant per failure: the message carries the IDs, and nothing in the
engine branches on which load error it was. An error a module's `Register` or a part's `Build` raised is
wrapped in one, naming that module's ID, with the original as `InnerException`.

### Decision: how per-system times are stored, and whether a system also opens a profiler zone (T1, 2026-12-09)
**Options and measurements** (the prototype; medians over 10,001 measured ticks, 200 systems, Release, AMD
Ryzen 9 9950X3D, Windows 11; `TimeProvider.System.TimestampFrequency` is 10,000,000 Hz, so one clock unit is
100 ns). Every variant allocated **exactly 0 bytes** over the measured ticks.

| Variant | median | 99th | per system | memory for 10,001 ticks |
|---------|--------|------|-----------|--------------------------|
| the call and the context struct alone | 0.3 us | 0.3 us | 1.5 ns | - |
| and the log's tick and system set per system | 0.5 us | 0.6 us | 2.5 ns | 1.6 KB of ID text |
| flat tick-major ring, two timestamps per system | 7.0 us | 10.1 us | 35.0 ns | 15 MB |
| flat tick-major ring, one timestamp per boundary | 3.7 us | 5.5 us | 18.5 ns | 15 MB |
| array per system, two timestamps per system | 6.9 us | 7.9 us | 34.5 ns | 15 MB |
| array per system, one timestamp per boundary | 3.6 us | 7.2 us | 18.0 ns | 15 MB |
| latest tick only, one timestamp per boundary | 3.6 us | 7.1 us | 18.0 ns | 1.6 KB |
| flat ring, one timestamp per boundary, **and a profiler zone per system** | 10.8 us | 15.0 us | 54.0 ns | 15 MB |

Three runs earlier in the session, with 7 other build and test processes running and the machine at 26 to 36 %
CPU, gave the same ordering and about a quarter more: flat rolling 4.6 us, flat pair 8.5 to 8.8 us, zone
13.4 to 13.6 us. The table above was taken with the machine at 3 to 4 % CPU and no other build running.

What the numbers say:
- **The clock is the whole cost.** `TimeProvider.System.GetTimestamp()` is 18 to 19 ns a call on this machine
  (`(3.7 us - 0.5 us) / 201` and `(7.0 us - 0.5 us) / 400` agree). Where the times are *put* is free: flat
  ring, array per system and a single latest-tick array are within 0.1 us of each other, which is under 0.5 ns
  a system.
- **One timestamp per boundary halves it.** Taking a timestamp before the first system and one after each
  system is 201 clock reads a tick instead of 400, and costs 3.7 us instead of 7.0 us. A system's span then
  also carries the log context set for it, which is work done for that system.
- **A profiler zone per system costs 7.1 us more** (10.8 vs 3.7), 36 ns a system: a zone reads the clock twice
  more and writes a record.
- **The clock's resolution is 100 ns**, so a system that does nothing reads 0 on 80 to 82 % of ticks and one
  clock unit (100 ns) on the rest. Per-system times are honest numbers at the resolution the host's clock has,
  and `econ bench`'s per-system medians for `schedule-load` will be 0: that is the clock, not a bug. T8's test
  of the numbers uses a fake `TimeProvider`, which has whatever resolution the test gives it.

**Chosen:**
- **One timestamp per boundary** (systems + 1 a tick), into **one flat tick-major ring** of
  `capacity * systemCount` longs, written sequentially within a tick. Flat over an array per system because
  cost is equal and one array is one allocation and one bounds check on an array the loop holds in a local;
  `WorldBuilder` refuses a capacity whose product with the system count overflows an `int`, with a load error
  that says both numbers. The capacity is passed in by whoever builds the world, as `Profiler`'s and
  `MetricSampler`'s ring capacities already are; `econ bench` passes its scenario's measured tick count, and a
  ring of that size holds exactly the measured ticks once the warm-up has rolled through it. Raw timestamps go
  in: `World.TimestampFrequency` turns them into nanoseconds, as `Profiler` does it.
- Latest-tick-only was rejected even though it ties on cost and needs 1.6 KB instead of 15 MB: the bench would
  have to harvest 200 values between every pair of ticks, and the only place it can do that is inside the tick
  `ScenarioMeasurement` times, so the scenario's reported median would carry bench bookkeeping a game never
  pays.
- **Each system also opens a profiler zone**, named by its ID's text. It costs 7.1 us of a 50 us budget here
  and buys the thing the visibility rule asks for: `econ diag`'s trace shows where a tick's time went without
  a bench run. `m1-jobs` adds a capture switch, after which a zone with capture off reads no clock, so this
  cost goes away in a bench run. Per-system *timing* never runs through zones, as goal.md requires.
- **The text of each system's ID is held from world build**: the world keeps a `string[]` indexed by run
  order, filled once from `NamespacedId.ToString()` (which returns the ID's own stored text, so nothing is
  built), and `log.System = _names[i]` is a reference store. Measured at 1 ns a system, 0 bytes. No `ToString`
  runs per tick, which is what the 0-byte item needs.

**Margin against the provisional budget** (median <= 50 us, 99th <= 100 us, maximum <= 1 ms): the chosen shape
is 10.8 us median and 15.0 us 99th percentile quiet, 13.6 us median under load - **3.7x under the median
budget** and 6.7x under the 99th percentile. It can be tightened, and T8 will do it from the real scenario's
numbers rather than the prototype's (the prototype has no sort, no phases and no constraints, though none of
those costs anything per tick). On the measurements here the median lands near 25 us by this repo's rule of
1.9x the slowest median measured; T8 decides.

### Decision: the sort of before/after constraints (T1, 2026-12-09, extended in T3)
Recorded here because the sources were open in this session and three sibling lanes build against the answer;
T3 extends it with what was built.
**Options:**
- **Kahn (1962), choosing the lowest ID among the ready systems.** Wikipedia's account: "First, find a list of
  "start nodes" that have no incoming edges and insert them into a set S", then repeatedly "remove a node n
  from S", and - the sentence this choice turns on - "Depending on the order that nodes n are removed from set
  S, a different solution is created." Taking the lowest `NamespacedId` each time therefore fixes one order
  out of the many a DAG allows. Tie-breaking a Kahn sort this way is established: "A variation of Kahn's
  algorithm that breaks ties lexicographically forms a key component of the Coffman-Graham algorithm". A cycle
  is what is left over: "if graph has edges then return error (graph has at least one cycle)".
  (https://en.wikipedia.org/wiki/Topological_sorting)
- **Depth-first search (Tarjan 1976), same page**: "An alternative algorithm for topological sorting is based
  on depth-first search", linear time, "stop (graph has at least one cycle)". It gives *a* valid order, but
  the order depends on which node the walk starts from and in what order each node's edges are visited, so the
  lowest-ID rule has to be imposed twice (on the roots and on every edge list) and the result still is not the
  lexicographically smallest order. It also reports the cycle as the stack it stopped on rather than as a
  list.
**What the prior art does, and why neither is enough here:**
- Bevy sorts topologically and is open that the result is arbitrary: a test in its own schedule source says
  "Without a shuffler, schedule building is totally deterministic (but arbitrary)", and an unordered pair of
  conflicting systems is allowed by default, reported only when ambiguity detection is switched on
  ("Suppress warnings and errors that would result from systems in these sets having ambiguities (conflicting
  access but indeterminate order)"); its build errors are `HierarchySort`, `DependencySort` and
  `FlatDependencySort`, each wrapping a toposort error
  (https://docs.rs/bevy_ecs/latest/src/bevy_ecs/schedule/schedule.rs.html,
  https://docs.rs/bevy_ecs/latest/bevy_ecs/schedule/enum.ScheduleBuildError.html). Arbitrary-but-stable is not
  enough for us: the same order must come out whichever order the modules were handed in.
- flecs orders systems within a phase by entity id "to ensure deterministic order", which "generally means
  that systems will be ran in the order they are declared", and warns that even that is not guaranteed:
  "when an application deletes entities before creating a system, the system can receive a recycled id"
  (https://www.flecs.dev/flecs/Systems.html). That is ordering by registration order, which goal.md rejects
  for the reason flecs' own caveat shows: it depends on what happened before the system was declared.
- Unity documents neither a tie-break nor what a cycle does; its constraints "only apply relative to direct
  children of the same system group", and a constraint naming a system elsewhere is not said to be an error
  (https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-update-order.html). This child
  takes the opposite choice deliberately: a constraint naming an ID no module registered is a load error
  (goal.md, *Agents decide*).
**Chosen:** Kahn with the lowest `NamespacedId` first, run per phase over arrays held in ID order - systems
sorted by ID once, constraints resolved to indices by binary search over that array, in-degrees and the ready
set as `int[]`, and the ready set scanned for its lowest index rather than kept in a heap (a phase holds tens
of systems, and a scan over an array in ID order is the shape `.claude/rules/determinism.md` asks for: no
`Dictionary` enumeration anywhere in the sort). This is the only one of the three options that gives one
order whatever order the modules and their systems arrived in, which is the *Done when* item. The cycle is
what is left when the ready set empties with systems remaining, and the message lists it in order by walking
the remaining constraint edges from the lowest remaining ID.

### Decision: the public path a later child adds a new kind of part through (T1, 2026-12-09)
`m1-table-stores-hashing`, `m1-entities` and `m1-jobs` build against this, so it is settled here. The path is
three public types in `Economicon.Sim`:

```
public interface IWorldPart { NamespacedId Id { get; } void Build(WorldPartBuilder builder); }
public sealed class WorldPartBuilder { ReadOnlySpan<RegisteredSystem> Systems { get; } void AddStep(SystemDeclaration step); }
public readonly struct RegisteredSystem { NamespacedId Id; SystemPhase Phase; NamespacedId Module; }
```

and one method on `ModuleBuilder`: `AddPart(IWorldPart part)`. A module creates the part itself, so it can
hand the part object straight to the systems it registers; `WorldBuilder` calls every part's `Build` after
every module's `Register` has run in dependency order and before the schedule is sorted, in the order the
parts were added. A part reports a load error by throwing; `WorldBuilder` wraps it in a `WorldLoadException`
naming the module that added the part, and returns no `World`.

What the four things the parallel lanes need get, and whether each needs a member added to a core type:

| What a later child needs | How it gets it | Edits `World`, `WorldBuilder`, `ModuleBuilder` or `SystemContext`? |
|---|---|---|
| (a) **per-system declarations** - declared reads and writes (`m1-table-stores-hashing`), components (`m1-entities`) | The part collects them in its own files, keyed by system ID: the module calls its own `part.Reads(systemId, storeId)` at `Register`, and `Build` validates every system ID it was given against `WorldPartBuilder.Systems`, which carries each registered system's ID, phase and module. The declaration is typed in that child's own code; nothing goes in a bag of `object` on `SystemDeclaration`. | **No** |
| (b) **engine steps at fixed points of the tick**, ordered against that phase's systems - hashing and the hash trail in `Publish`, command buffers in `ApplyStructuralChanges`, metrics every N ticks for `m1-jobs` | `WorldPartBuilder.AddStep(SystemDeclaration)`. A step *is* a system to the schedule: same ID, phase and before/after constraints, same sort, same timing, same zone. The one difference is that a step may take `ApplyStructuralChanges`, which a module's system may not. | **No** |
| (c) **services on `SystemContext`** - store access, the command buffer, the per-entity log scope, the scheduler, chunk size and chunk streams | The system captures the part object at `Register` (the module creates both and passes one to the other), so a tick reaches a store or a scheduler through a field, not through a lookup. `SystemContext` keeps tick, seed and system ID and nothing else. | **No** for anything a system can capture at registration, which is all four lanes need. A later child may still add a member with a reason in its own progress.md - `m1-jobs`' scheduler is the likely one if a system must reach it without having been handed it. |
| (d) **world-level settings handed to `WorldBuilder`** - the hash interval, the trail capacity, the access-check switch, the pool, the metrics interval, the log rate limit | The host configures the module that adds the part, and the module constructs the part with the numbers: `new HashingModule(interval: 60, trailCapacity: 256)`. The host is the composition root that builds the module list, so it already decides these; this is how Bevy's plugins carry their settings (https://docs.rs/bevy_app/latest/bevy_app/trait.Plugin.html). `WorldBuilder` itself takes only what every world has: the seed, the `TimeProvider`, the log, the metric sampler, the profiler, the entity-ID capacity and the per-system time ring capacity. | **No** for a setting one part uses. **Yes, with a reason**, for something genuinely shared between worlds - `m1-jobs`' worker pool is one world-level thing a module cannot own, so that lane will add a `WorldBuilder` member and say why. |

**Sources:** Bevy's `Plugin` trait and its plugin-carries-its-settings shape
(https://docs.rs/bevy_app/latest/bevy_app/trait.Plugin.html); flecs' module import
(https://www.flecs.dev/flecs/Quickstart.html); Unity's system groups and the way a constraint there silently
does nothing across a group boundary
(https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-update-order.html).
**Chosen** for the reasons in the table: a part is an object its module owns, built in a second pass, that can
add steps and reach the registered systems. The alternative considered and rejected was a generic bag on
`SystemDeclaration` (`Declare(object)`) for (a): it makes every per-system declaration untyped at the seam and
pushes a `switch` over types into each part, where keying by system ID inside the part costs nothing and stays
typed.

### The public names this surface uses (T1, 2026-12-09)
So the table-store, entity and job lanes build against one written answer. All in `Economicon.Sim`:

- `IModule`: `NamespacedId Id`, `ModuleVersion Version`, `IReadOnlyList<NamespacedId> DependsOn`,
  `void Register(ModuleBuilder builder)`. Dependencies come off an instance field set in the module's
  constructor, never a `static readonly` array (the determinism rule bans mutable statics, and an array field
  is mutable content).
- `ModuleVersion`: `readonly record struct ModuleVersion(int Major, int Minor, int Patch)`, invariant
  `ToString()` of `1.2.3`.
- `ModuleBuilder` (sealed class): `NamespacedId Module`, `JsonLinesLog Log`, `MetricSampler Metrics`,
  `Profiler Profiler`, `void AddSystem(SystemDeclaration system)`, `void AddPart(IWorldPart part)`.
- `ISystem`: `void Run(in SystemContext ctx)`.
- `SystemContext` (readonly struct, passed `in`): `long Tick`, `WorldSeed Seed`, `NamespacedId System`.
- `SystemDeclaration` (sealed class): constructed from `(NamespacedId id, SystemPhase phase, ISystem system)`,
  with `IReadOnlyList<NamespacedId> After` and `Before` as `init` properties defaulting to empty, the idiom
  `BenchmarkScenario.Produced` already uses.
- `SystemPhase` (enum, in run order so the phase order is the numeric order): `ApplyCommands`, `PreUpdate`,
  `Update`, `PostUpdate`, `ApplyStructuralChanges`, `Publish`. An enum and not a registry because the six are
  fixed by design section 4.4; they are not content a mod adds.
- `IWorldPart`, `WorldPartBuilder`, `RegisteredSystem`: as above.
- `WorldBuilder` (sealed class): takes the modules and the world's own things, `World Build()`.
- `World` (sealed class): `long Tick`, `WorldSeed Seed`, `EntityIdAllocator Entities`, `JsonLinesLog Log`,
  `MetricSampler Metrics`, `Profiler Profiler`, `void Advance()`, and the schedule and times read back by
  run order - `int SystemCount`, `NamespacedId GetSystem(int order)`, `SystemPhase GetPhase(int order)`,
  `long TimestampFrequency`, `int TimeCount`, `long GetTime(int order, int sample)`.
- `WorldLoadException` (sealed): every load error.

### Decision: `ApplyStructuralChanges` is the engine's phase (T1, 2026-12-09)
One line, as goal.md asks: design section 4.4 has structural changes "applied at the phase boundary", so the
phase belongs to the engine and `m1-entities` applies its command buffers there as an engine step (b). A
module registering a system in it is a load error naming the system and its module.

### Follow-ups noticed
- The clock's 100 ns resolution means a per-system median of 0 for anything under about 100 ns. If per-system
  numbers ever need finer grain, the world would have to time groups of systems rather than each one, or the
  report would have to carry a count of ticks over the resolution instead of a median. Nothing in M1 needs it.
- `tests/Economicon.Sim.Tests` is in the solution with one test and no reference to `Economicon.Testing`; T5's
  allocation test needs that reference added.

### T1 done (2026-12-09)
**What changed:** `work/m1-world-schedule/progress.md` (the records above) and `questions.md` (A5, A6). No
source file: T1 is the spike, and its prototype is throwaway code under git-ignored `tmp/t1/` that is not
committed (questions.md, A2).
**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 6.1s` (build 1.8s, tests (fast) 3.8s,
guard scan 0.4s), with no "Notes for review" line, because nothing in the repo changed but these two goal
files. **What I looked at, not only tests:** the prototype's own output, four runs of it, printed above as the
variant table and the per-system granularity lines; the ticks-run and first-stored-time columns of each run
confirm every variant really ran 10,101 ticks and wrote into its store.
**Decisions:** the nine records above (how a system is declared; how `Register` reaches the world's services;
the module version; tick numbering; the load-error exception type; per-system time storage and the profiler
zone; the sort; the part path and the four things the lanes need; `ApplyStructuralChanges` as the engine's
phase). Two of them are also assumptions the owner reads at the end, because they have a consequence he would
care about: A5 (a zone per system) and A6 (the per-system time ring and its memory).
**Follow-ups:** the two under *Follow-ups noticed* above.

## T2 modules: their IDs, versions, dependency order and the load errors (2026-12-09)

**What changed:** `Economicon.Sim` has `IModule`, `ModuleVersion`, `ModuleBuilder`, `World`, `WorldBuilder`,
`WorldLoadException` and the internal `ModuleOrder`. `WorldBuilder.Build()` puts the modules in one order and
calls each one's `Register` once, or throws a `WorldLoadException` and returns no world.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 7.4s` (build 3.0s, tests (fast) 3.9s,
guard scan 0.5s), 18 tests in `tests/Economicon.Sim.Tests`. The ones that carry T2's criteria:
`Build_WithModulesInAnyOrder_RegistersInDependencyOrderThenById` (six test cases, one per order of the three
modules), `Build_WithThreeModules_CallsEachModulesRegisterExactlyOnce`,
`Build_WhenAModuleRegisters_TheBuilderNamesThatModule`, `Build_WithModules_ReturnsAWorld`,
`Build_WithADependencyNoModuleProvides_FailsNamingBothModuleIds`,
`Build_WithADependencyCycle_FailsListingTheCycleInOrder`,
`Build_WithTwoModulesOfTheSameId_FailsNamingThatId`,
`Build_WhenAModulesRegisterThrows_FailsNamingThatModuleAndKeepsTheCause`,
`Build_WhenAModuleIsMissingItsDependency_RegistersNoModule`,
`Build_WithANullModuleInTheList_FailsSayingWhereItIs`, `WorldBuilder_WithNoModuleListAtAll_Throws`,
`ToString_OfAVersion_IsItsThreeNumbersDotSeparated`.

**That the order test catches the bug it is for:** with `LowestReady` scanning the ID-ordered array from the
end instead of the front - the one line that implements "lower ID first" - all six of its cases fail
(`Failed: 6, Passed: 3`). The scan direction was put back before the commit.

**What I looked at, not only tests:** a throwaway program under git-ignored `tmp/t2/` (not committed,
questions.md A2) built worlds from real module objects and printed what a host would see:

```
three modules, handed in reverse: engine depends on core, mod depends on engine
  registered engine:core1 v1.4.0
  registered engine:core2 v1.4.0
  registered testmod:shop v1.4.0
  built a world
a mod whose dependency nobody provides
  WorldLoadException: Module 'testmod:shop' depends on module 'engine:absent', which is not among the modules the world is built from.
a cycle of three
  WorldLoadException: Modules form a dependency cycle: 'a:one' depends on 'a:three' depends on 'a:two' depends on 'a:one'.
two modules with the same ID
  WorldLoadException: Two modules have the module ID 'engine:core'.
a module that throws while registering
  WorldLoadException: Module 'testmod:bad' failed while it registered: no anvil in the workshop
```

Reading that output changed one thing: the last message carried only the module's ID, so a host printing
`Message` alone lost what the module had complained about. The cause's own words are now in the message as
well as in `InnerException`, with the test assertion to match.

### Decision: how the modules are put in order (T2, 2026-12-09)
**Options:** Kahn's algorithm taking the lowest `NamespacedId` among the ready modules, with the ready module
found by scanning an ID-sorted array; or the same with in-degrees and a reverse-edge table kept up to date as
modules are emitted.
**Sources:** T1's sort record above (Wikipedia, *Topological sorting*: "Depending on the order that nodes n are
removed from set S, a different solution is created", and the lexicographic tie-break as the component of
Coffman-Graham), opened in that session; the measurement here is that the module count is tens, not hundreds.
**Chosen:** the scan. Modules sorted by ID once, dependencies resolved to indices by binary search over that
array, and "the lowest ready ID" is then "the first index whose dependencies have all registered" - no
`Dictionary` or `HashSet` anywhere, which is the shape the determinism rule and the analyzer lane ask for.
In-degree bookkeeping buys an asymptotic win that a tens-of-modules load pass cannot notice, at the price of a
reverse-edge table. T3's system sort has hundreds of systems per world and will choose again on its own
numbers.
**To change it later:** one private method; the order it produces is fixed by the tests, not by the algorithm.

### Decision: a module's failure is always wrapped (T2, 2026-12-09)
`Register` runs inside a `try` that catches every exception and rethrows it as a `WorldLoadException` naming
the module and repeating the cause's message, with the original as `InnerException`. No exception type is let
through unwrapped, including `WorldLoadException` itself: a load error raised inside a module's registration is
that module's, and T6's parts need the same rule. One `catch (Exception)` at the load boundary is what the
code-quality rule allows for a host boundary, and the moddability rule asks for exactly this (a bad mod fails
loudly at load, naming its pack).

### What T2 left for the tasks after it
- `ModuleBuilder` carries only `Module`, the ID of the module registering. `AddSystem` arrives in T3 and
  `AddPart` in T6, and the world's log, metric sampler and profiler in T4 - each with the test that needs it,
  as the vertical slices the plan chose (questions.md, A4).
- `World` has no members yet: T2's criteria need it only as what `Build` returns and does not return on a load
  error. T3 gives it the tick and the run order.

**Notes for review:** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - it declares the six public types
T2 adds (`IModule`, `ModuleVersion`, `ModuleBuilder`, `World`, `WorldBuilder`, `WorldLoadException`) and their
members, which the analyzer requires of every public symbol.

**Follow-ups:** none new. `ModuleVersion` has no comparison operators, because nothing compares two versions
until version ranges arrive (goal.md, *Out*).

## T3 systems, the six phases, and the one order the constraints give (2026-12-09)

**What changed:** `Economicon.Sim` has `SystemPhase` (the six, in run order), `ISystem`, `SystemContext`,
`SystemDeclaration` and `ModuleBuilder.AddSystem`, the internal `SystemRegistration`, `Schedule` and
`SystemOrder`, and a `World` that holds its schedule and runs it: `Tick`, `SystemCount`, `GetSystem(order)`,
`GetPhase(order)`, `Advance()`.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 16.9s` (build 10.9s, tests (fast) 5.0s,
guard scan 0.9s), 52 tests in `tests/Economicon.Sim.Tests`. The ones that carry T3's criteria:
`Build_WithTheModulesInAnyOrder_SchedulesTheSystemsInTheOneOrderTheConstraintsGive` (six cases, one per order
of the three modules) and `Build_WithEveryModulesSystemsRegisteredInReverse_SchedulesThemInThatSameOrder` (the
same six with every module registering its systems backwards), both against the 15-system fixture in
`tests/Economicon.Sim.Tests/ScheduleFixture.cs` whose order is written out by hand there;
`Build_WithASystemInEachPhaseAModuleMayUse_SchedulesThePhasesInTheirFixedOrder` and
`...SchedulesEachOneUnderItsOwnPhase`; `Advance_WithSystemsInManyPhases_RunsThemInTheOrderTheWorldSchedulesThem`,
`Advance_Twice_RunsEverySystemOnceATick`, `Advance_WithASystem_RunsItOnTheThreadThatAdvanced`,
`Advance_OfANewWorld_HandsItsSystemsTickZero`, `Advance_Twice_HandsItsSystemsTheSecondTicksNumber`,
`Tick_AfterTwoAdvances_IsTwo`, `Build_WithNoSystems_SchedulesNone`, `GetSystem_PastTheLastSystem_Throws`; and
the load errors `Build_WithAModulesSystemInTheEnginesPhase_FailsNamingTheSystemAndItsModule`,
`Build_WithACycleOfConstraints_FailsListingTheCycleInOrder`, `Build_WithACycleOfBeforeConstraints_Fails`,
`Build_WithASystemConstrainedAgainstItself_Fails`,
`Build_WithTwoSystemsOfTheSameId_FailsNamingThatIdAndBothModules`,
`Build_WithAConstraintNamingASystemNoModuleRegistered_FailsNamingBothSystemsAndTheModule`,
`Build_WithABeforeConstraintNamingASystemNoModuleRegistered_Fails`,
`Build_WithAnAfterConstraintThePhaseOrderContradicts_FailsNamingBothSystemsAndPhases`,
`Build_WithABeforeConstraintThePhaseOrderContradicts_Fails`,
`Build_WithAConstraintThePhaseOrderAlreadySatisfies_BuildsTheWorld`,
`AddSystem_WithNoDeclaration_FailsNamingTheModule`, `SystemDeclaration_WithNoSystem_Throws`.

**That each test catches the bug it is for.** The tests were written before the types existed (they failed to
compile), so each was also run against a mutation of the finished code, one at a time, each put back
afterwards:

| Mutation of the production code | Result |
|---|---|
| the ready scan runs from the end of the ID-ordered array (highest ID first) | `Failed: 13, Passed: 39` - all 12 fixture cases and the run-order test |
| `Advance` walks the schedule backwards | `Failed: 1` - `Advance_WithSystemsInManyPhases_RunsThemInTheOrderTheWorldSchedulesThem` |
| a cross-phase constraint is never treated as contradicted | `Failed: 2` - both phase-contradiction tests |
| the phases run in the opposite order | `Failed: 16, Passed: 36` |
| the duplicate-ID scan starts one system late | `Failed: 1` - `Build_WithTwoSystemsOfTheSameId_...` |

**What I looked at, not only tests:** a throwaway program under git-ignored `tmp/t3/look/` (not committed,
questions.md A2) built a world from three real packs - the engine's own systems, a market pack, and a mod that
slots `shop:haggle` between `market:clear` and `engine:wages` - and printed what a host would see. The CLI
does not reach a `World` until T7, so this is T3's own look at it.

```
  the schedule, 8 systems:
     0  ApplyCommands          engine:commands
     1  PreUpdate              shop:restock
     2  Update                 engine:prices
     3  Update                 market:clear
     4  Update                 shop:haggle
     5  Update                 engine:wages
     6  Publish                market:report
     7  Publish                engine:hash
  the world is now at tick 2
  a mod's system in the engine's own phase
    WorldLoadException: System 'shop:sneak' of module 'testmod:shop' takes the ApplyStructuralChanges phase,
    which is the engine's own: a module's systems take one of the other five phases.
  a cycle of three constraints
    WorldLoadException: The systems of the Update phase form a cycle of before/after constraints: 'a:one' of
    module 'a:pack' runs after 'a:three' of module 'a:pack' runs after 'a:two' of module 'a:pack' runs after
    'a:one' of module 'a:pack'.
  two packs claiming one system ID
    WorldLoadException: Two systems have the system ID 'engine:prices': one from module 'engine:core' and one
    from module 'testmod:shop'.
  a mod ordering itself against a system nobody registered
    WorldLoadException: System 'shop:haggle' of module 'testmod:shop' must run after system 'market:clear',
    which no module registered.
  a constraint the phase order contradicts
    WorldLoadException: System 'engine:prices' of module 'engine:core' in the Update phase must run after
    system 'engine:hash' of module 'engine:core' in the Publish phase, which the phase order makes impossible.
```

Reading that output changed one thing: two of the five messages began with a bare quoted ID
(`'shop:haggle' of module ...`), which reads as a fragment in a log line. Both now open with `System '...'`
like the other three. The tests assert on the IDs the message names, so none changed.

### Decision: the sort of before/after constraints (T3, 2026-12-09, extending the T1 record above)
**The question:** which topological sort turns the many orders a phase's before/after constraints allow into
exactly one, whatever order the modules and their systems arrived in.
**Options:**
- **Kahn (1962) with the lowest ID taken first.** Wikipedia: "First, find a list of "start nodes" that have
  no incoming edges and insert them into a set S", then in the loop "remove a node n from S" and "if m has no
  other incoming edges then insert m into S". The sentence the choice turns on: "Depending on the order that
  nodes n are removed from set S, a different solution is created", and "Reflecting the non-uniqueness of the
  resulting sort, the structure S can be simply a set or a queue or a stack." Taking the lowest ID each time
  is therefore what picks one order; the same page lists "smallest-numbered available vertex first" as one of
  the valid orders of its example, and records the tie-break as established practice: "A variation of Kahn's
  algorithm that breaks ties lexicographically forms a key component of the Coffman-Graham algorithm for
  parallel scheduling and layered graph drawing". A cycle is what is left over: "if graph has edges then
  return error (graph has at least one cycle)".
- **Depth-first search (Tarjan 1976).** Wikipedia: "The algorithm loops through each node of the graph, in an
  arbitrary order, initiating a depth-first search"; "Each node n gets prepended to the output list L only
  after considering all other nodes that depend on n"; a cycle is "if n has a temporary mark then stop (graph
  has at least one cycle)"; "Since each edge and node is visited once, the algorithm runs in linear time."
  cp-algorithms gives the same algorithm by exit time - "the desired topological ordering are the vertices in
  descending order of their exit times" - and is explicit that it does not detect cycles: "Here is an
  implementation which assumes that the graph is acyclic, i.e. the desired topological ordering exists."
  Its problem statement also shows the freedom this leaves: "if several answers are possible, output any of
  them". Both pages give the same complexity class as Kahn, O(|V|+|E|).
**Sources** (opened in this session): https://en.wikipedia.org/wiki/Topological_sorting and
https://cp-algorithms.com/graph/topological-sort.html for the two algorithms; and for what engines do,
https://docs.rs/bevy_ecs/latest/bevy_ecs/schedule/enum.ScheduleBuildError.html (Bevy's build errors are
`HierarchySort` "Tried to topologically sort the hierarchy of system sets", `DependencySort` "Tried to
topologically sort the dependency graph", `FlatDependencySort`, `CrossDependency`,
`SetsHaveOrderButIntersect`, `SystemTypeSetAmbiguity`, `Uninitialized`, `Elevated` - no variant names a
cycle, an unknown system or a tie-break),
https://www.flecs.dev/flecs/Systems.html ("A pipeline by default orders systems by their entity id, to ensure
deterministic order", which "generally means that systems will be ran in the order they are declared", with
the caveat "Note that this is not guaranteed: when an application deletes entities before creating a system,
the system can receive a recycled id"), and
https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-update-order.html (`UpdateBefore` and
`UpdateAfter` "Order systems relative to other systems within the same group", and "These attributes only
apply relative to direct children of the same system group"; the page documents no tie-break and no cycle
error).
**Chosen:** Kahn with the lowest `NamespacedId` first, run once per phase (`src/Economicon.Sim/SystemOrder.cs`).
- **Why not DFS.** DFS gives *a* valid order, not *the* order: the loop over the roots is "in an arbitrary
  order" and so is each node's edge list, so the lowest-ID rule would have to be imposed in two places and
  the result still would not be the lexicographically smallest order. It also reports a cycle as the stack it
  stopped on rather than as a list, and the *Done when* item asks for the cycle listed in order. The
  asymptotic class is the same, and a phase holds tens of systems, so nothing is bought by it.
- **Why not what the engines do.** Bevy sorts topologically and leaves the result arbitrary-but-stable; flecs
  orders by entity id, which is registration order and which its own caveat shows is not even stable across
  runs that delete entities first; Unity documents neither a tie-break nor an error. All three fail the
  *Done when* item that the same modules in any order give the same run order.
- **Why it is deterministic.** The only inputs are the system IDs and the constraints. Systems are sorted
  once by `NamespacedId`, which compares `string.CompareOrdinal` over the whole text, so the order is the same
  on every machine and in every culture. A constraint resolves to an index by `Array.BinarySearch` over that
  array. "The lowest ready ID" is then "the first index whose predecessors have all run", found by scanning
  the array front to back. Nothing reads a hash code, enumerates a `Dictionary` or a `HashSet`, or depends on
  the order the modules or their systems arrived in - the registration order survives only as the order of
  each system's predecessor list, which is read in full and never for a choice. `Array.Sort` is unstable, but
  nothing rests on stability: two systems with the same ID are a load error, and the message names the two
  modules in ID order so even it does not depend on which registered first.
- **What it allocates.** Nothing per tick: the sort runs once in `WorldBuilder.Build`, and `World.Advance`
  walks three arrays in run order and makes one `SystemContext` struct per system. The load pass itself
  allocates only what it sizes up front - four arrays of the system count, one predecessor list per system,
  and the run order - and the arrays it leaves behind for the world are exactly the three a tick reads.
- **Why per phase rather than once over everything.** The phase order is stronger than any constraint, so a
  phase's systems can never interleave with another's; sorting per phase also means a cross-phase constraint
  needs no edge at all. One the phase order already satisfies is simply true and is dropped; one it
  contradicts is a load error, because a system cannot run before a phase that is over and asking for it is a
  mistake in the declaration, not something to satisfy as far as possible.
**To change it later:** two private methods of `SystemOrder`. The order they produce is fixed by the
15-system fixture, not by the algorithm.

### `ApplyStructuralChanges` is the engine's phase (the one-line record T3 asks for)
Design section 4.4 has structural changes applied at the phase boundary, so the phase belongs to the engine:
`m1-entities` applies its command buffers there as an engine step, and a module's system registered in it is
a load error naming the system and its module (`Schedule.NoModuleTakesTheEnginesPhase`). Nothing can be
scheduled into it until T6 adds engine steps, so the phase is empty in every world this task builds.

### What T3 left for the tasks after it
- `SystemContext` carries the tick and the running system's ID. T4 adds the world seed and the services
  `Register` is handed, and sets the log's tick and system before each system.
- `Schedule` holds three arrays in run order (the system, its ID, its phase). T5 adds the per-system time
  ring and the profiler zone beside them, and T6's engine steps enter through the same arrays.
- The six phases are an enum whose numeric order is the run order, so `SystemOrder` walks them with
  `phase++`. `ApplyStructuralChanges` is reachable only by an engine step (T6).

**Notes for review:** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - it declares the public types T3
adds (`ISystem`, `SystemContext`, `SystemDeclaration`, `SystemPhase` and its six members),
`ModuleBuilder.AddSystem`, and `World`'s `Tick`, `SystemCount`, `GetSystem`, `GetPhase` and `Advance`, which
the analyzer requires of every public symbol.

**Follow-ups:**
- A constraint listing the same system twice, or `After` and `Before` naming the same system, adds the edge
  twice or makes a two-system cycle. Both are harmless (the order is the same; the cycle is a load error that
  names both systems), so neither earns a task: nothing in the repo writes such a declaration.
- `SystemContext` has no public constructor, so a game cannot build one to unit-test one of its own systems
  in isolation; it runs a one-system world instead. Recorded as questions.md A7.
- CI's "Check (full), with main's gate" job failed once on this branch (run 48257872495), in
  `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`, with `held.txt` still locked by another
  process. It runs `main`'s own gate over `main`'s code (detached at `80a2784`), nothing this goal touches,
  and the next run of the same job was green: a flaky timing test on the hosted runner. Not acted on here
  (the skill's rule: a newer run is green), but it can make a future full check red for no reason.

## T4 the world's own things: its seed, clock, allocator, the services `Register` gets and `SystemContext` (2026-12-09)

**What changed:** `WorldBuilder` takes the things a host gives one world - `Seed`, `Time` (a `TimeProvider`),
`Log`, `Metrics`, `Profiler` and `MaximumLiveEntityIds` - as `required` init properties beside the module list.
`World` hands each of them back (`Seed`, `Entities`, `Log`, `Metrics`, `Profiler`, `TimestampFrequency`) and
builds its own `EntityIdAllocator`. `ModuleBuilder` carries the world's `Log`, `Metrics` and `Profiler`, so a
module makes its systems and their instruments for the world being built. `SystemContext` carries the world
seed beside the tick and the system ID. A tick sets the log's tick and system before each system, from a
`string[]` of ID text the schedule fills once at build, and clears the system when the tick ends.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 17.4s` (build 12.4s, tests (fast) 4.0s,
guard scan 1.0s), 72 tests in `tests/Economicon.Sim.Tests` (52 before). The ones that carry T4's criteria:

| Criterion | Tests |
|---|---|
| the world is built from what its caller passes in | `WorldOwnThingsTests`: `Build_WithTheWorldsSeed_GivesTheWorldThatSeed`, `...ThatLog`, `...ThatSampler`, `...ThatProfiler`, `Build_WithTheHostsClock_TakesItsTimestampFrequencyFromIt`, `Build_WithAnEntityIdBound_GivesTheWorldAnAllocatorOfItsOwn`, `...BoundsTheWorldsAllocatorByIt`, `Build_TwiceFromTheSameModules_GivesEachWorldItsOwnEntityIds` |
| `Register` is handed that world's log, sampler and profiler, and nothing is shared between worlds | `WorldServicesTests`: `Register_WhileAWorldIsBuilt_IsHandedThatWorldsLog`, `...MetricSampler`, `...Profiler`, `Build_TwiceFromTheSameModule_MakesEachWorldASystemOfItsOwn`, `Advance_OfTwoWorldsBuiltFromTheSameModule_RecordsOnlyIntoTheSamplerOfTheWorldThatRan` |
| a draw through `SystemContext` is the stream of (seed, system, entity, tick) | `SystemContextTests`: `Advance_WithASystem_HandsItTheWorldsSeed`, `...HandsItASeedThatDrawsItsOwnStream`, `Advance_Twice_HandsTheSecondTickTheDrawOfThatTick` |
| the log's tick and system before each system | `WorldLogContextTests`: `Advance_BeforeEachSystem_SetsTheLogsSystemToThatSystemsId`, `Advance_Twice_SetsTheLogsTickToTheTickEachLineWasWrittenIn`, `Advance_WhenTheTickIsOver_LeavesTheLogWithNoSystem` |
| no static mutable state in `Economicon.Sim` | `SimStaticStateTests.EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange` |

**That each test catches the bug it is for.** The seed, services and context tests were written before the
members existed (they failed to compile: `'World' does not contain a definition for 'Seed'`,
`'SystemContext' does not contain a definition for 'Seed'`). The log-context tests failed on their assertions
first (`Expected: < "a:first", "a:second" > But was: < <string.Empty>, <string.Empty> >`, and ticks
`< "0", "0", "0", "0" >` where `< "0", "0", "1", "1" >` was wanted). Each of the rest was also run against a
mutation of the finished code, one at a time, put back afterwards:

| Mutation of the production code | Result |
|---|---|
| `ModuleBuilder` is handed a fresh `MetricSampler` and `Profiler` instead of the world's | `Failed: 3` - the sampler and profiler hand-in tests and `Advance_OfTwoWorldsBuiltFromTheSameModule_...` |
| `ModuleBuilder` is handed a fresh `JsonLinesLog` | `Failed: 1` - `Register_WhileAWorldIsBuilt_IsHandedThatWorldsLog` |
| `World` keeps a `static int` of worlds built and a `static readonly int[]` | `Failed: 1` - `...HoldsNoStaticStateAWorldCouldReachOrChange`, naming `_worldsBuilt` and `Shared` |

**What I looked at, not only tests:** a throwaway program under git-ignored `tmp/t4/look/` (not committed,
questions.md A2) built two worlds from the same module object, with the same seed, and printed what a host
sees. The CLI does not reach a `World` until T7, so this is T4's own look at it.

```
world A, seed 11
  registering market:core v0.4.0
world B, seed 11 as well, from the same module object
  registering market:core v0.4.0
  A's clock: 10000000 ticks a second, A's seed 11
  the schedule of A: Update market:clear, Publish market:report
  A ran 2 ticks, B ran 1
  A's log:
    {"world":11,"tick":0,"system":"market:clear","level":"info","category":"market","message":"cleared the market"}
    {"world":11,"tick":0,"system":"market:report","level":"info","category":"market","message":"reported, draw 12"}
    {"world":11,"tick":1,"system":"market:clear","level":"info","category":"market","message":"cleared the market"}
    {"world":11,"tick":1,"system":"market:report","level":"info","category":"market","message":"reported, draw 10"}
  B's log:
    {"world":11,"tick":0,"system":"market:clear","level":"info","category":"market","message":"cleared the market"}
    {"world":11,"tick":0,"system":"market:report","level":"info","category":"market","message":"reported, draw 12"}
  A's samples:
    market:trades = 4 at tick 2
    market:lastdraw = 10 at tick 2
  B's samples (one tick's worth, and nothing A recorded):
    market:trades = 2 at tick 1
    market:lastdraw = 12 at tick 1
  A's zones: 2, B's: 1
  the first ID A hands out: 0#1, and B: 0#1
  A holds 1 entity, B holds 1
  the log of A between ticks says system ''
a world of a module that depends on one nobody handed in
  WorldLoadException: Module 'testmod:shop' depends on module 'market:absent', which is not among the modules the world is built from.
```

Two worlds of one seed drew the same number on their first tick (12) and each kept its own lines, samples,
zones and entity IDs; the second world's second tick drew 10, so the tick is in the key. Reading the output
changed one thing: between two ticks the log still named the last system that had run, which would attribute a
host's own line to a system. `Advance` now clears it, with the test above.

### Decision: how a host hands a world its own things (T4, 2026-12-09)
**Options:**
- **`required` init properties on `WorldBuilder`** beside the module-list constructor:
  `new WorldBuilder(modules) { Seed = ..., Time = ..., Log = ..., Metrics = ..., Profiler = ...,
  MaximumLiveEntityIds = ... }`. The C# documentation is explicit that this is compiler-enforced: `required`
  "indicates that the field or property it applies to must be initialized by an object initializer", "Any
  expression that initializes a new instance of the type must initialize all required members", and a missing
  one is `Error CS9035: Required member 'Person.FirstName' must be set`. It also says what it does not do: "It's
  valid to set a `required` property to `null` or `default`", with only a nullable warning
  (https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/required,
  https://learn.microsoft.com/en-us/dotnet/csharp/properties). The same page shows the pattern the docs
  themselves demonstrate: `required ... { get; init; }` with a parameterless constructor.
- **Constructor parameters** for all seven things, as `Profiler(TimeProvider, int)` and
  `MetricSampler(int)` in `Economicon.Core` do it. The docs note what this costs: a get-only property set in a
  constructor means "Callers can't use object initializers to assign a value to the property".
**Sources:** the two documentation pages above, opened this session; and this repo, read this session:
`SystemDeclaration.After`/`Before` and `BenchmarkScenario.Produced` already use `init` properties for what a
caller may state by name, and `quality/Economicon.props:42` makes every warning an error, so a `null` handed to
one of these properties fails the build of any project built with this repo's settings.
**Chosen:** the `required` init properties. Three reasons, in the order they mattered: the sibling lanes add to
this surface in parallel, and an added optional property (`m1-table-stores-hashing`' hash interval if it ends up
world-level, `m1-jobs`' worker pool, T5's per-system time ring capacity) changes no existing member, where a
seventh constructor parameter changes a signature every host and every test has written; the compiler still
refuses a world missing any of them (CS9035), so nothing is silently defaulted - and a default is the real
danger here, since a world with seed 0 or a clock of its own choosing would be wrong in a way no test of its
own would catch; and the call site names each thing it hands over, which is what a host reading six arguments
of `long`, `int` and `int` cannot do. No null checks were added on the properties: nullable reference types plus
warnings-as-errors cover it, and the code-quality rule is against null-checking what cannot be null.
**To change it later:** the constructor form is a mechanical change at every call site; nothing in `World`
depends on which way the things arrived.

### Decision: the world is handed its log, sampler and profiler, never makes them (T4, 2026-12-09)
goal.md leaves this to agents (*Agents decide*: "whether the world makes its log, sampler and profiler or is
handed them").
**Options:** the world makes them from sizes (`logCapacity`, `metricCapacity`, `profilerCapacity`), or the host
makes them and hands them over.
**Sources:** this repo, read this session: `JsonLinesLog`'s constructor takes a `Stream`, a world number and a
minimum level (`src/Economicon.Core/JsonLinesLog.cs:18`) - a world that made its own would have to be handed
all three anyway; `MetricSampler` is `IDisposable` and owns process-wide meters
(`src/Economicon.Core/MetricSampler.cs:12`), so whoever makes it must outlive and dispose it; and
`src/Economicon.Cli/DiagLoad.cs:46` already builds all three in the host and passes them in.
**Chosen:** handed over. The host owns what it has to dispose, and `econ diag` and `econ bench` already hold
these three to write their files from; a world that made its own would hide them behind a world the CLI would
then have to ask for them back.
**To change it later:** `WorldBuilder` would take sizes instead of objects and `World` would construct them;
the three `World` properties that hand them back would not change.

### Where a wall-clock read in `Economicon.Sim` fails, and how the world numbers its ticks
The criterion asks for both to be recorded.
- **The banned-symbol list that already fails it** is `quality/BannedSymbols.Sim.txt`, added to every project
  with `<EconomiconSimTier>` set (`quality/Economicon.props:63-64`): it bans `DateTime.Now`, `DateTime.UtcNow`,
  `DateTime.Today`, `DateTimeOffset.Now`, `DateTimeOffset.UtcNow`, `Environment.TickCount`,
  `Environment.TickCount64` and `System.Diagnostics.Stopwatch`, as build errors
  (`TreatWarningsAsErrors`). `Economicon.Sim` sets tier `L`, so it gets the list. What the list does not ban is
  `TimeProvider.System`, which is a monotonic timestamp source rather than a wall clock; `Economicon.Sim` names
  no clock at all - the host hands one in as `WorldBuilder.Time`, exactly as `Profiler` already takes one
  (`src/Economicon.Core/Profiler.cs:18`), and the only reading the world takes is the one T5's per-system
  timing will take.
- **How the world numbers its ticks** (T1's record, now built): `World.Advance()` takes nothing. `World.Tick`
  is the number of the tick `Advance` runs next, starts at 0, and after N advances is N, so it is also how many
  ticks the world has run. The tick a system is handed in `SystemContext.Tick` and the tick on every log line
  of that tick are that one number, and no caller can hand in a different one.

### What T4 left for the tasks after it
- `World` holds the `TimeProvider` and hands back `TimestampFrequency`; T5 adds the per-system time ring that
  reads it, the profiler zone per system (questions.md A5) and the metric sampling at the end of `Publish`.
- The log's system is set per system from `Schedule.NameAt(order)`, a `string[]` filled once at build from
  `NamespacedId.ToString()` (which returns the ID's own stored text). That nothing per tick allocates is what
  T5's allocation test proves; there is no test here that could tell a reference store from a string build.
- `tests/Economicon.Sim.Tests` still has no reference to `Economicon.Testing` (T1's follow-up); T5's
  allocation test needs it.
- Every test that builds a world goes through `tests/Economicon.Sim.Tests/WorldHost.cs`, which owns the stream,
  the log, the sampler, the profiler and a `FakeTime` that stands still. T5's timing tests move that clock.

**Notes for review:** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - it declares the members T4 adds
(`WorldBuilder`'s six init properties, `World`'s `Seed`, `Entities`, `Log`, `Metrics`, `Profiler` and
`TimestampFrequency`, `ModuleBuilder`'s `Log`, `Metrics` and `Profiler`, and `SystemContext.Seed`), which the
analyzer requires of every public symbol.

**Tests rewritten, with the reason:** every test in `WorldBuilderModuleTests`, `WorldBuilderModuleErrorTests`,
`WorldBuilderSystemErrorTests` and `WorldScheduleTests` now builds its world through `WorldHost` instead of
calling `new WorldBuilder(modules)`, because a world cannot be built without the things this task made
required. No expectation changed; `RecordingSystem` gained the seed and the draw it was handed.

**Follow-ups:**
- `WorldBuilder.Build()` may be called twice, giving two worlds that share one log, sampler and profiler while
  each has its own entity IDs. Nothing in the repo does it (a host makes a builder per world), and the
  criterion for two worlds is proved with two builders, so this earns no task; if a later child wants one
  builder to be a world template, it should say what sharing a sampler between two worlds means for the
  samples.
- `MaximumLiveEntityIds` under 1 fails with `EntityIdAllocator`'s own `ArgumentOutOfRangeException`, whose
  parameter name is `maximumLiveIds`, not the property the host set. The message says what was wrong; a load
  error naming the property would read better if a host ever trips over it.

## T5 the tick's instruments: metrics sampled in `Publish`, every system timed, and zero bytes (2026-12-09)

**What changed:** a tick now ends by closing its tick on the world's `MetricSampler`, so what any phase of
tick T recorded is in T's sample and no host calls `Sample` itself. The tick takes one clock reading before its
first system and one after each, and writes the span between the two readings around a system into the world's
own ring of the latest ticks' times: `WorldBuilder.TimedTickCapacity` says how many ticks it keeps, and
`World.TimedTickCount` and `World.GetSystemTime(order, timedTick)` read them back in run order. Each system
also opens a profiler zone named by its ID's text (questions.md A5). Two load errors guard the ring: a
capacity under 1, thrown before any module registers, and a capacity whose product with the system count is
over `Array.MaxLength`, thrown once the modules have run, naming both numbers.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 20.0s` (build 12.9s, tests (fast) 5.6s,
guard scan 1.4s), 85 tests in `tests/Economicon.Sim.Tests` (72 before). The ones that carry T5's criteria:

| Criterion | Tests |
|---|---|
| the tick samples the metrics at the end of `Publish` | `WorldMetricSampleTests`: `Advance_WhenTheTickIsOver_HasSampledWhatEveryPhaseOfThatTickRecorded`, `Advance_Twice_GivesEachTickItsOwnSample`, `Advance_OfAWorldWithNoSystems_StillSamplesTheTick` |
| every system timed from the host's clock, into the world's own arrays | `WorldSystemTimeTests`: `Advance_WithSystemsThatTakeKnownTime_RecordsWhatEachOfThemTook`, `Advance_Twice_KeepsTheTimesOfBothTicks`, `Advance_MoreTicksThanTheWorldKeeps_HoldsTheLatestTicksTimes`, `GetSystemTime_PastTheTicksTheWorldHolds_Throws`, `GetSystemTime_OfASystemTheScheduleDoesNotHave_Throws` |
| a zone per system, named by its ID | `WorldSystemTimeTests.Advance_WithASystem_OpensAZoneNamedByItsIdAroundIt` |
| the ring's load errors | `WorldSystemTimeTests`: `Build_WhenTheTimesOfEverySystemWouldNotFitAnInt_IsALoadErrorNamingBothNumbers`, `Build_WhenTheWorldWouldKeepNoTicksOfTimes_IsALoadErrorBeforeAnyModuleRegisters` |
| two worlds interleaved give what one world alone gives | `WorldInterleavedTests.Advance_OfTwoWorldsTurnAndTurnAbout_GivesEachWhatOneWorldAdvancedAloneGives` (run order, log lines, metric samples and their ticks, and every system's time, all compared element by element) |
| 0 bytes a tick | `WorldAllocationTests.Advance_AfterWarmUp_AllocatesNothing`: 20 systems over the five phases with chains, 100 warm-up ticks then 10,000 measured, **0 bytes**, 200,000 zones closed |

**That each test catches the bug it is for.** The timing and capacity tests were written before the members
existed (`'World' does not contain a definition for 'TimedTickCount'`, `'WorldBuilder' does not contain a
definition for 'TimedTickCapacity'`); the sampling tests failed on their assertions first
(`host.Metrics.SampleCount Expected: 1 But was: 0`). The two that passed as soon as they were written - the
interleaved test and the allocation test, both invariants of code already finished - were run against
mutations of the production code, one at a time, each put back afterwards:

| Mutation of the production code | Result |
|---|---|
| the ring's write position is `static`, so every world shares it | `Failed: 17`, the interleaved test among them, and `EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange` |
| the tick samples its metrics before its systems instead of after | `Failed: 2` - both phase-sample tests |
| a system's time is measured from the start of the tick, not from the system before it | `Failed: 2` - `Advance_WithSystemsThatTakeKnownTime_...`, `Advance_Twice_KeepsTheTimesOfBothTicks` |
| a system opens no profiler zone | `Failed: 1` - `Advance_WithASystem_OpensAZoneNamedByItsIdAroundIt` |
| the oldest tick held is always slot 0 | `Failed: 1` - `Advance_MoreTicksThanTheWorldKeeps_HoldsTheLatestTicksTimes` |
| the ring's size is never checked (`times > long.MaxValue`) | `Failed: 1` - the overflow test got `OverflowException` where it wanted `WorldLoadException` |
| the tick builds each system's ID text instead of holding it from build | `Failed: 1` - the allocation test, at **11,200,000 bytes** over 10,000 ticks |

Two mutations could not be compiled, which is itself the gate doing its job: writing the raw timestamp instead
of the span (`IDE0059`, `boundary` then unused) and deleting the ring check's call (`IDE0051`, the method then
unused).

**What I looked at, not only tests:** a throwaway program under git-ignored `tmp/t5/look/` (not committed,
questions.md A2) built a two-system world keeping 2 ticks of times, ran 3 ticks on a clock that steps once per
reading, and printed what a host sees. The CLI does not reach a `World` until T7, so this is T5's own look.

```
the world keeps 2 ticks of times, clock 10000000/s
the schedule:
  0: Update market:clear
  1: Publish market:report
after 3 ticks it holds 2 ticks of times:
  held tick 0: market:clear took 83 units
  held tick 0: market:report took 23 units
  held tick 1: market:clear took 123 units
  held tick 1: market:report took 33 units
the samples the world took, one a tick:
  tick 0: market:trades = 1
  tick 0: market:reports = 1
  tick 1: market:trades = 1
  tick 1: market:reports = 1
  tick 2: market:trades = 1
  tick 2: market:reports = 1
the zones of the last tick:
  market:clear start 165 took 121
  market:report start 288 took 31
the log:
  {"world":7,"tick":0,"system":"market:clear","level":"info","category":"market","message":"ran"}
  ... (six lines, two a tick, each carrying its tick and its system)
a world told to keep more ticks of times than fit:
  WorldLoadException: A world of 2 systems cannot keep 2147483647 ticks of their times: that is 4294967294
  times, over the 2147483591 one array holds.
a world told to keep no ticks of times:
  WorldLoadException: A world must keep at least one tick of its systems' times, not 0.
```

The two held ticks are ticks 1 and 2, the latest two of three, and their times are the work each system did on
that tick (`clear` 40 units a tick times the tick number plus one, plus the clock's own steps). Each system's
zone sits inside its span (121 of 123, 31 of 33): the span also carries the zone's two readings and the log
context set for that system, which is work done for that system.

Reading the output changed one thing in the production code. A capacity of 0 was refused only after every
module had registered, so the first thing a host with a bad number saw was a module's own failure (here a
duplicate metric from a sampler the look program reused), not the number it got wrong. The capacity-under-1
check moved to the top of `Build`, before any module's code runs, with the test
`Build_WhenTheWorldWouldKeepNoTicksOfTimes_IsALoadErrorBeforeAnyModuleRegisters` asserting no `Register` ran.
The overflow check has to stay after the modules: how many systems registered is not something a host can know
in advance.

### What T5 built of T1's decision, and what changed from the prototype
T1's record (`Decision: how per-system times are stored, and whether a system also opens a profiler zone`)
chose one timestamp per boundary into a flat tick-major ring sized by whoever builds the world, a profiler zone
per system, and the ID text held from world build. All four are what shipped. What differs from the prototype:

- **The capacity is a `required` init property** (`WorldBuilder.TimedTickCapacity`), as T4's six are, not a
  constructor argument: the sibling lanes add their own optional properties beside it (T4's record).
- **The ring is refused in two places, not one.** The prototype only had the overflow case. A capacity under 1
  is its own error, before any module runs, because the ring would be unusable and the host, not a module, got
  it wrong.
- **A system's span carries its zone.** The prototype measured the boundary reading before the zone was
  opened; here the reading after a system comes after its zone has closed, so the zone's two readings are on
  that system's time rather than unattributed. That is the honest attribution: it is work the world does for
  that system, and it is the same work in a bench run.
- **Nothing about a capture switch** was built: `m1-jobs` adds it. Per-system timing already never goes
  through a zone, so when that switch arrives and a zone reads no clock, every system's time is still taken.

The per-tick cost of all of this is not measured here: T8 measures it on the real `engine:schedule-load`
scenario in Release and decides whether the provisional median budget of 50 us can be tightened. The
prototype's numbers (10.8 us median for 200 systems quiet, 13.6 us under load) stand as the expectation.

**Notes for review:** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - it declares the members T5 adds
(`WorldBuilder.TimedTickCapacity`, `World.TimedTickCapacity`, `World.TimedTickCount` and
`World.GetSystemTime`), which the analyzer requires of every public symbol.
`tests/Economicon.Sim.Tests/Economicon.Sim.Tests.csproj` changed - it now references `Economicon.Testing` for
`Allocation.Measure` (T1's follow-up) and sets `ConcurrentGarbageCollection` to false, which
`Allocation.Measure` refuses to run without; the same two lines every other test project with an allocation
test has.

**Tests rewritten, with the reason:**
`WorldServicesTests.Advance_OfTwoWorldsBuiltFromTheSameModule_RecordsOnlyIntoTheSamplerOfTheWorldThatRan` no
longer calls `MetricSampler.Sample` itself, because the world now samples every tick; it reads the samples the
two worlds took (2 ticks of 1 run, and 1 tick of 1 run) instead of one sample it took by hand. Nothing was
loosened: a system recording on the other world's sampler still fails it, on a tick that counted two runs or
none.

### What T5 left for the tasks after it
- `World.GetSystemTime`, `World.TimedTickCount`, `World.GetSystem` and `World.GetPhase` are the whole surface
  T8 needs for `econ bench --json`: the systems in run order, each with its ID, its phase and its times. A
  bench run passes its measured tick count as `TimedTickCapacity`, so the ring holds exactly the measured
  ticks once warm-up has rolled through it.
- Every host that builds a world must now name `TimedTickCapacity`: T7's `DiagLoad` and `econ diag` and T8's
  bench scenario each pick their own.
- `tests/Economicon.Sim.Tests/ScheduleLoadModule.cs` is the allocation test's small world, 20 systems over the
  five phases with chains. T8 builds the real 200-system `engine:schedule-load` in `EngineSuite`; the shape
  this one uses (even spread over the five phases, each system after the one before it in its phase) is the
  obvious starting point, and T8 records what it chose.
- `tests/Economicon.Sim.Tests/FakeTime.cs` gained a `Step`, so a test can have time pass without a system
  moving the clock; `WorldHost` takes `timedTicks` and `clockStep`.

**Follow-ups:**
- `Log.Tick` is set once per system rather than once per tick (T4 built it that way, and goal.md asks for the
  tick to be set before each system). A world with no systems never sets it, so a host line written between
  the ticks of such a world carries the tick before. Nothing in the repo runs a world with no systems outside
  one test, so this earns no task.
- The profiler zone a system opens is closed before the boundary reading that ends its span, so a system's
  time is always a little larger than its zone's duration. Both numbers are honest and the difference is the
  world's own per-system work; if an agent ever compares the two directly it should know why they differ.

## T6 the public path a later child adds a new kind of part, a per-system declaration and an engine step through (2026-12-09)

**Red, then green, in two cycles.**

1. `WorldPartTests`, seven tests over a throwaway kind of part declared only in the test project
   (`TallyPart`, `TallyModule`): all seven red on their assertions, because `ModuleBuilder.AddPart` took the
   part and `WorldBuilder` never built it (`Expected: "test:tally" But was: "a:two"` for the step's place in
   its phase; `part.SystemsAtBuild` empty for the rest). Green with `WorldBuilder.BuildEveryPart`, run after
   every module's `Register` and before `Schedule.Of`, and `SystemRegistration.IsEngineStep`, which is what
   lets a step take `ApplyStructuralChanges` where a module's system still may not.
2. Two more tests for what the first cycle's code already carried, each seen red by breaking the code it
   covers (phase and module replaced by `SystemPhase.Publish` and `default` in `SeenBy`; the parts built in
   reverse): `Build_WithAPartAModuleAdded_TellsItEachSystemsPhaseAndModule` and
   `Build_WithTwoParts_BuildsThemInTheOrderTheyWereAddedAndShowsTheSecondTheFirstsStep`. Both failed, both
   pass with the code restored.

**What changed:** `src/Economicon.Sim/IWorldPart.cs`, `WorldPartBuilder.cs`, `RegisteredSystem.cs` and
`PartRegistration.cs` are new; `ModuleBuilder` gained `AddPart`, `SystemRegistration` gained `IsEngineStep`,
`Schedule` lets a step take the engine's phase, and `WorldBuilder` builds every part between the modules and
the schedule. `tests/Economicon.Sim.Tests/TallyPart.cs`, `TallyModule.cs` and `WorldPartTests.cs` are new.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 16.5s` (build 10.4s, tests (fast) 4.7s,
guard scan 1.4s). The nine tests of `WorldPartTests`:
`Build_WithAPartAModuleAdded_BuildsItOnceEveryModuleHasRegistered` (the part sees the system of a module that
registered after the one that added it), `..._BuildsItBeforeTheSchedule`, `..._TellsItEachSystemsPhaseAndModule`,
`Build_WithTwoParts_BuildsThemInTheOrderTheyWereAddedAndShowsTheSecondTheFirstsStep`,
`Advance_WithThePartsSystems_LetsEachReachWhatThePartBuilt`,
`Build_WithAPartsStep_SchedulesItWhereItsConstraintsPutItInThePhase`,
`Advance_WithAPartsStep_RunsItEveryTick`, `Build_WithAPartsStepInTheEnginesPhase_SchedulesItThere` and
`Build_WithAPartThatReportsALoadError_FailsNamingTheModuleThatAddedIt`.

**What I looked at, not only tests:** a throwaway console under git-ignored `tmp/t6/look/` builds a world from
a module that brings a part of the kind `m1-table-stores-hashing` will bring - a per-system declaration of
which systems it covers, state its systems write into, and a step in `Publish` after the module's own publish
system. Its output:

```
the schedule, after the part added its step:
  0: Update market:clear
  1: Publish market:publish
  2: Publish market:hash-trail
the part saw 2 systems when it was built: market:clear (Update, from market:core), market:publish (Publish, from market:core)
after 2 ticks the part's own state: hashes 2, prices stored 2
a part's load error: Part 'market:hashing' of module 'market:core' failed while it built: no module registered the system 'market:absent'
```

`econ` has no verb that builds a world yet (T7 puts `econ diag` on one), which is why this was a throwaway
rather than a CLI run.

### What T6 built of T1's part-path decision, and what changed
The three public types and the one method on `ModuleBuilder` are what T1's record settled, unchanged in name
or shape: `IWorldPart` (`Id`, `Build(WorldPartBuilder)`), `WorldPartBuilder`
(`ReadOnlySpan<RegisteredSystem> Systems`, `AddStep(SystemDeclaration)`), `RegisteredSystem` (`Id`, `Phase`,
`Module`) and `ModuleBuilder.AddPart(IWorldPart)`. What building it added to the record:

- **Only a step may take the engine's phase.** `SystemRegistration` carries `IsEngineStep`, set by
  `WorldPartBuilder.AddStep`, and `Schedule`'s check on `ApplyStructuralChanges` skips a step. Everything else
  about a step is a system's: the same duplicate-ID check, the same sort, the same constraints, the same
  per-system timing and zone, the same place in `World`'s run order. `m1-entities` applies its command buffers
  as such a step.
- **A step's module is the module that added the part.** `WorldPartBuilder` is constructed with it, so a
  duplicate ID or a bad constraint on a step names the pack that brought the part, not the engine.
- **`Systems` is a copy, not a span over the live list.** A part may add steps while it reads the systems, and
  a span over a growing `List<T>` is not safe to hold, so each part gets its own `RegisteredSystem[]`. One
  array per part at world build; nothing per tick.
- **A load error from a part is wrapped like a module's**, with the part's ID and its module's:
  `Part '<part>' of module '<module>' failed while it built: <cause>`, the cause as `InnerException`, and no
  `World` returned.

Where the four things the parallel lanes need stand now that the path exists (the T1 table, confirmed against
what was built):

| What a later child needs | How it gets it | Edits `World`, `WorldBuilder`, `ModuleBuilder` or `SystemContext`? |
|---|---|---|
| (a) per-system declarations (reads and writes, components) | The part's own typed method at `Register`, keyed by system ID, checked in `Build` against `WorldPartBuilder.Systems`, which carries each system's ID, phase and module. `TallyPart.Declare` and the `tmp/t6/look` part both do it, and the load error for a declaration naming nothing is tested. | **No** |
| (b) engine steps at fixed points of the tick | `WorldPartBuilder.AddStep`. Proved in its phase at its constraints' place, running every tick, and in `ApplyStructuralChanges`. | **No** |
| (c) services on `SystemContext` | The system captures the part object at `Register` - the module creates both and hands one to the other. `Advance_WithThePartsSystems_LetsEachReachWhatThePartBuilt` is that path: the array the part took in `Build` is what its systems write into on every tick. | **No** for anything a system can capture at registration, which is all four lanes need. `m1-jobs`' scheduler may still add a member, with a reason in that child's progress.md. |
| (d) world-level settings handed to `WorldBuilder` | The host constructs the module with the numbers and the module constructs the part with them. `TallyPart`'s step phase and constraints arrive that way. | **No** for a setting one part uses. **Yes, with a reason**, for something genuinely shared between worlds - `m1-jobs`' worker pool is the expected one. |

This child added no store, component or job part itself: the only parts that exist are the test project's
`TallyPart` and the throwaway one under `tmp/t6/`.

**Notes for review:** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - it declares the twelve members
T6 adds (`IWorldPart` and its two members, `ModuleBuilder.AddPart`, `RegisteredSystem` and its three
properties, and `WorldPartBuilder` with `Systems` and `AddStep`), which the analyzer requires of every public
symbol.

### What T6 left for the tasks after it
- `m1-entities` applies its command buffers as a step in `ApplyStructuralChanges`; nothing else may take that
  phase, and `Build_WithAPartsStepInTheEnginesPhase_SchedulesItThere` is the test that path builds on.
- `WorldPartBuilder.Systems` is the only way a part learns what the world has. A part that wants to know the
  *run order* cannot: the sort happens after every part is built. A part that needs the order has to read it
  off `World` after the build, or the engine step it added has to work it out as it runs.

**Follow-ups:**
- Two parts may share an ID; nothing checks it, because a part's ID is only ever used in a load error's text.
  If a later child keys anything by part ID, it should add the duplicate check (two modules and two systems
  both have one).
- A part that itself throws a `WorldLoadException` has its message wrapped in a second one, so the text reads
  `Part '...' failed while it built: <the part's own load error>`. Honest, slightly doubled; nothing in the
  repo does it.

## T7 `DiagLoad` and `econ diag` onto a `World`, and `diag-load` judged against main (2026-12-09)

**What changed:** the `diag-load` scenario is now a module. `DiagModule` (new, public) registers ten systems
`diag:system0` to `diag:system9` in `Update`, each running a tenth of `DiagLoad`'s work, and `DiagLoad` is
internal: it has no `RunTick`, sets nothing on the log and samples no metrics. Three hosts build a world from
that module - `econ diag` (`DiagRun`), the `engine:diag-load` scenario (`EngineSuite`) and the old benchmark
program (`DiagLoadBenchmark`) - and the world sets each line's tick and system, times every system, opens a
zone per system and closes the tick's metric samples. `DiagWorkload` is deleted: a mod takes part in
`econ diag` as a module of its world (`Program.Run`'s `params ReadOnlySpan<IModule> mods`), in any order.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 9.7s` (build 4.2s, tests (fast) 4.0s,
guard scan 1.4s). The tests that carry T7's criteria:

| Criterion | Tests |
|---|---|
| the load's systems are systems of a world | `DiagLoadTests.Build_OfTheDiagModule_SchedulesItsTenSystemsInTheirIdOrder` (ten systems, each in `Update`, in ID order) |
| the world sets the log's tick and system, not the load | `DiagLoadTests.Advance_OneTick_WritesAHundredLinesCarryingTheWorldsTickAndSystem`, `DiagCommandTests.Diag_WritesEveryLogLineAsOneJsonObjectWithWorldTickSystemLevelAndMessage` |
| the world samples the tick, not the load | `DiagLoadTests.Advance_OneTick_SamplesAThousandValuesAcrossAHundredSeries` (one sample for the tick), `DiagCommandTests.Diag_WritesTheWorkloadsSeriesWithASampleForEveryTick` |
| the verb's log, metrics and trace keep their shape | the nine tests of `DiagCommandTests` and the five of `TestModTests` |
| a mod takes part as a module | `DiagCommandTests.Diag_WithAModThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndItsOwnSystem`, `..._WithAModAfterOneThatNamedItsOwnSystem_WritesItsLinesWithItsOwnSystem`, `TestModTests`' five |
| 0 bytes a tick of the `diag-load` world | `DiagLoadTests.Advance_AfterWarmUp_AllocatesNothing`: 100 warm-up then 100 measured ticks, **0 bytes**, 202,000 zones closed, 20,000 log lines written |
| the whole pass through the verb | `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` (slow tier): 10,100 ticks, 0 bytes, exit 0 |

**That each test catches the bug it is for.** `DiagLoadTests` was red on the build before `DiagModule` existed
(`The type or namespace name 'Sim' does not exist in the namespace 'Economicon'`, then `'World' could not be
found`). The assertions that passed as soon as they were written were run against mutations of the production
code, one at a time, each put back afterwards:

| Mutation of the production code | Result |
|---|---|
| the module registers its systems in `Publish` instead of `Update` | `Failed: 1` - `Build_OfTheDiagModule_SchedulesItsTenSystemsInTheirIdOrder` |
| `DiagLoad.RunSystem` sets the log's system itself, as `RunTick` did | `Failed: 2` - `Advance_OneTick_WritesAHundredLinesCarryingTheWorldsTickAndSystem` and `Diag_WritesEveryLogLineAsOneJsonObjectWithWorldTickSystemLevelAndMessage` (the lines carried `system0`, not `diag:system0`) |
| the tick's zone count forgets the world's zone per system | `Failed: 1` - the slow suite test, `Expected: 10100 But was: 10201` ticks run |
| a step zone is named by building the system ID's text | `Failed: 2` - `Advance_OneTick_ClosesTheLoadsThousandZonesInsideOnePerSystem` and `Diag_WritesEveryZoneOfTheWorkloadAsAChromeTraceEvent` |

Each mutation was written to the file, so the whole assembly recompiled with it and the run above is of the
mutated code. Restoring a file by moving a copy back over it keeps the copy's older timestamp, which left the
last restore's build stale and the check red on code that was already correct; a rebuild of the untouched
source is green. An agent mutating code to check a test should restore by writing the file, not by moving one.

### Decision: how a mod takes part in `econ diag` now the run is a world (T7, 2026-12-09)
**Options:**
- **Modules replace `DiagWorkload`.** A mod hands `Program.Run` an `IModule`; the world registers it in
  dependency order beside the engine's `DiagModule` and runs its systems in the one order the phases and
  constraints give. The mod's system is named, timed and reported like the engine's, and it can place itself
  before or after any engine system by ID. `DiagWorkload` goes.
- **`DiagWorkload` stays beside modules.** A mod that only wants a line in the log writes a lambda instead of
  a module. But the delegate cannot say where in the tick it runs, cannot be ordered against the engine's
  systems, gets no `SystemContext` and is not timed, and every later thing the tick learns (declared reads and
  writes, components, chunk streams) would have to be taught to both paths.

**Sources:** `work/m1-world-schedule/goal.md` *Done when*, "A mod can use it", which asks for TestMod's system
to be placed after one engine system and before a second by ID - something a `DiagWorkload` cannot express;
`.claude/rules/moddability.md`, "One path for the game and for mods" ("No built-in shortcut a mod can't use");
`.claude/rules/code-quality.md`, "No interface, abstract base, factory or wrapper unless there are already two
real implementations or callers that need it". No external source: this is the shape of this repo's own API,
and the goal and the design doc (section 4.6, a module registers through `IModule.Register`) are the evidence.

**Chosen:** modules replace `DiagWorkload`. The engine's own load goes in through the same door, which is what
"the base game is the first mod" means here, and the one capability the delegate had that a module lacks
(brevity) is three lines of a module. questions.md A9 records it for the owner.

### Decision: the names of the load's systems and of the module that holds them (T7, 2026-12-09)
**Options:**
- **Pack `diag`, module `diag:load`, systems `diag:system0` to `diag:system9`, in `Update`, with no
  constraints.** The pack is the one the load's metric series already use (`diag:system0.series0`) and its
  meter's name, so everything the load brings is in one pack. The systems' IDs end in their number, so the
  schedule's tie-break by ordinal ID gives 0 to 9 and the load declares no constraint of its own.
- **Pack `engine`, module `engine:diag-load`, matching the benchmark scenario's name.** The scenario name and
  the module ID would then be the same text, but the module's systems would be in a different pack from the
  metric series they record on, and `engine` is the benchmark *suite*'s pack, not a module's.

**Sources:** the series names and meter already in `src/Economicon.Cli/DiagLoad.cs:47` (`diag`);
`.claude/rules/moddability.md`, "Stable, namespaced identity"; `src/Economicon.Sim/Schedule.cs`'s tie-break by
ordinal `NamespacedId`, proved by `ScheduleFixture`.

**Chosen:** the first. One pack for everything the load brings, and the run order needs no constraint to be
the order a reader expects. A mod depending on the load names `diag:load` and orders itself against
`diag:system<n>`, which is what T9 does.

### Decision: the old benchmark program drives the same world (T7, 2026-12-09)
**Options:**
- **`DiagLoadBenchmark` builds a world from `DiagModule` and calls `Advance`.** The two programs then time the
  same tick, which is the only reason the old program is still here: it is the cross-check on `econ bench`'s
  number for this scenario.
- **Keep a `DiagLoad.RunTick` for it.** The old program would go on timing a loop no host runs: its number
  would exclude the log context, the per-system timing and the tick's metric sample, so the two programs'
  numbers could not be compared and a regression in the world would not show in it.

**Sources:** `benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs`'s own summary (it exists to time the
scenario as its host runs it) and `tests/Economicon.Benchmarks.Tests/DiagLoadBenchmarkTests.cs`
(`RuntimeSettings_AreTheOnesEconRunsWith`, which holds the two programs to the same runtime settings for
exactly this reason). Measured on this PC in Release, same load as the bench runs below: the old program's
median over 10,000 ticks was 59.2 and 59.3 us over two runs, against `econ bench engine`'s 58.2 us for the
same scenario - the two agree to under 2 %, which is what makes the old program a cross-check at all.

**Chosen:** the first. Removing the old benchmark program is out of scope for this goal (goal.md, *Out*), so
while it is here it measures what the engine runs.

### `DiagWorkload`'s replacement, and what T9 still moves
`testmods/TestMod` still references `Economicon.Core` alone, so the module that puts its workshop in the
world is `WorkshopModule`, a private class inside `tests/Economicon.Cli.Tests/TestModTests.cs`, with its
system in `PreUpdate` and no constraints. T9 moves that declaration into TestMod with its `testmod:` module
ID, its version, its dependency on `diag:load` and the constraints that place it between two of the load's
systems, and deletes the shim. Everything else in T9's item is untouched here: TestMod's reference tests
(`Economicon.Core` alone) still pass unchanged.

### `econ diag` and `econ bench` on the owner's PC (T7, 2026-12-09)
**What I looked at, not only tests.** `dotnet run -c Release --project src/Economicon.Cli -- diag --json
--runs tmp/t7/runs` (git-ignored), then the three files it wrote:

- `log.jsonl`: 1,000 lines, 100 a tick for ten ticks. Every line carries the tick the world set and the system
  ID the world set: exactly ten distinct `system` values, `diag:system0` to `diag:system9`, 100 lines each.
  The first line is `{"world":1,"tick":0,"system":"diag:system0",...,"message":"Step reached"}` and the last
  `{"world":1,"tick":9,"system":"diag:system9",...,"message":"Step 90 of system9 done"}`.
- `trace.json`: 10,100 zones - 1,000 of each of the ten step names (`system0` to `system9`, the load's own)
  and 10 of each of the ten system IDs (`diag:system0` to `diag:system9`, one a tick, the world's). The
  world's zone around a system holds that system's step zones: tick 0's `diag:system0` starts at
  743485876590.1 us for 12195.1 us and the first `system0` step zone inside it starts at 743485876916.6 us.
  (That tick is the cold one; the run's own test asserts the span exactly under a clock that steps once per
  reading.)
- `metrics.json`: ten samples, ticks 0 to 9, 100 series, `diag:system0.series0` at 10 a tick - the world took
  one sample a tick and the host took none.

**`econ bench engine`** (Release, `dotnet run -c Release --no-build --project src/Economicon.Cli -- bench
engine`), on AMD Ryzen 9 9950X3D, x64, windows, 16 logical processors, processors 16-31 (the agent job's
mask). Load at the time: four other Claude sessions on the machine (the parallel lanes) and the CPU at 8-13 %
over two one-second samples; the owner was not gaming. **Exit 0, 5 of 5 scenarios passed.**

```
ok      engine:diag-load: median 58200 ns, 99th percentile 61700 ns, maximum 107400 ns, hitches 0, bytes 0
        engine:diag-load: the median of 58200 ns is -2.0 % against its baseline of 59400 ns.
        engine:diag-load: the 99th percentile of 61700 ns is -7.2 % against its baseline of 66500 ns.
```

Against its absolute budget (goal.md, *Performance*): median 58.2 us against 200 us, 99th percentile 61.7 us
against 400 us, maximum 107.4 us against 2 ms, at exactly 0 bytes. The two "against the baseline" lines above
are **information only** and the stored baseline was **not re-recorded** (`--record` was not passed): the
world's tick is 2 % *faster* than the median stored for the loop that preceded it, which is within the noise
of this machine under load.

**The old benchmark program** (`dotnet run -c Release --project benchmarks/Economicon.Benchmarks`), which CI
runs with `--allocation-only`: `median 59.2 us, 99th percentile 62.4 us, maximum 168.9 us; allocated 0 B on
the tick's thread, 0 B in the whole process` and `budget: ... met`, and `median 59.3 us, 99th percentile
74.4 us, maximum 135.9 us` on the second run. Its very first run after the build read a maximum of 3283.9 us
and said NOT MET: one descheduled tick on a machine running four other lanes, with the median (71.0 us) and
the 99th percentile (96.4 us) inside their budgets and 0 bytes allocated either way. The two runs after it,
with nothing else changed, met the whole budget. Nothing in CI judges that program's time
(`.github/workflows/ci.yml:74` passes `--allocation-only`), and 0 bytes held in all three runs.

**`econ bench engine --against d06abd0`** - `d06abd0` is the `main` commit this branch is based on
(`git merge-base HEAD origin/main`), the commit that added the empty `Economicon.Sim` project. Paired runs,
same load as above. **Exit 0, 5 of 5 passed.**

```
econ bench engine --against d06abd0b18223886a9e0b290a7b2ebb30f5167d4 ... 12 pairs, tolerance 5 %
ok      engine:diag-load: ratio 1.006, interval 1.002 to 1.016 at 961 per mille, base median 51300 ns,
        head median 51600 ns, 12 pairs; this build at worst: 99th percentile 57400 ns, maximum 165800 ns,
        hitches 0, bytes 0
```

So everything the world does per tick of this scenario - ten clock readings, ten profiler zones, ten log
context sets and the tick's metric sample - costs **0.6 %** of a `diag-load` tick, about 300 ns on 51.6 us,
and the interval's upper end (1.016) is well inside the 5 % the comparison ships with. The other four
scenarios are untouched code and came in at ratios 0.997 to 1.005.

### What T7 left for the tasks after it
- `DiagModule` is the engine module T9's TestMod depends on: `diag:load`, systems `diag:system0` to
  `diag:system9` in `Update`, no constraints of their own, so a mod system placed after `diag:system0` and
  before `diag:system1` lands between them.
- `DiagWorld` (`tests/Economicon.Cli.Tests/DiagWorld.cs`) is what a test hands a world of that module: the
  seed, the entity-ID bound and the per-tick zone count in one place. T8's and T9's tests build on it.
- `EngineSuite.StartDiagLoad` keeps the measured ticks' per-system times (`TimedTickCapacity =
  DiagLoadMeasuredTicks`), so once the 100 warm-up ticks have rolled through the ring it holds exactly the
  10,000 ticks the report judges - which is what T8 reads for the per-system numbers in `--json`.
- `econ bench engine --against d06abd0` is the command T8 and T10 re-run; `d06abd0` is the base commit.

**Notes for review:**
- `src/Economicon.Cli/Economicon.Cli.csproj` changed - it now references `Economicon.Sim`, because the verb
  and the benchmark suite build a `World`.
- The six tests the guard scan lists as removed or renamed, each because the API or the value it read changed:
  `RunTick_OneTick_ClosesAThousandZones`, `RunTick_OneTick_SamplesAThousandValuesAcrossAHundredSeries` and
  `RunTick_OneTick_WritesAHundredLinesHalfOfThemWithValues` are now `Advance_OneTick_...` and drive a world,
  because `DiagLoad.RunTick` is gone (acceptance 1); `MetricsOfTheEnginesDiagLoad_AreNamesTheIdRuleAllows` is
  now `MetricsAndSystemsOfTheEnginesDiagLoad_...` and reads the series off a built world rather than off a
  `DiagLoad` the test constructed, and also checks the ten new system IDs against the ID rule;
  `Diag_WithAWorkloadThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndNoSystem` and
  `Diag_WithAWorkloadAfterOneThatNamedItsSystem_...` are now `Diag_WithAMod...` because a mod is a module and
  the world names its system (so "no system" became "its own system"). None was loosened: each still fails on
  the bug it was written for, and the second pair still catch a system name leaking from one system's lines to
  the next's (the mutation table above).

**Tests rewritten, with the reason:**
- `DiagCommandTests`: the `system` field is now the system's ID (`diag:system0`), the trace holds 1,010 zones
  a tick rather than 1,000 (the world opens one per system) and the tick's first two clock readings are the
  world's, so the first step zone starts at 2 rather than 0. The test gained an assertion the old one could
  not make: the world's zone around a system spans all 100 of that system's step zones.
- `TestModTests`: the built-in workload's zone count per tick and the mod's two zones a tick (its own and the
  world's around its system), and its first zone now starts at 2. Its series, its earnings and its log lines
  are unchanged, which is the point of the item.
- `DiagLoadTests`: all four tests now advance a world instead of calling `RunTick`, and the tick they read is
  0 rather than 7 (the world numbers its own ticks).

**Follow-ups:**
- The load's step zones are still named `system0` to `system9` while the world's zone around each is named
  `diag:system0` to `diag:system9`. Two names for one system in the trace: honest (one is the load's own
  hundred steps, the other the system) but a reader has to be told. Renaming the step zones would change the
  scenario's shape for no gain, so it earns no task.
- `DiagRun` hands the world a seed of 1 and room for one entity ID, because nothing in the diag load draws or
  spawns. When a later child gives `econ diag` something that does, those become real numbers the verb needs
  options for.

## T8 `engine:schedule-load`, and each system's run order and times in `econ bench --json` (2026-12-09)

**What changed:** `econ bench --json` now carries, for every scenario that runs a world, the systems in the
order they ran, each with its ID, its phase and the median, 99th percentile and maximum of its own measured
ticks. The path is one new optional member on `BenchmarkScenario` (`Systems`, a `Func` read once after the
pass, as `Produced` is), one new public type in `Economicon.Core` (`ScenarioSystemTimes`: an ID, a phase and
the raw per-tick times), one public helper in `Economicon.Sim` (`WorldSystemTimes.Of`, which every world
scenario answers with) and one nullable field on `ScenarioReport` (`Systems`, a list of the new internal
`SystemReport`). No existing member of `BenchmarkScenario` or `ScenarioReport` changed, so
`m1-table-stores-hashing` and `m1-jobs` add their own fields beside these. `ScheduleLoadModule` (new, public,
in `Economicon.Cli`) brings the scenario's two hundred systems that do nothing, and `EngineSuite` declares
`engine:schedule-load` beside the other five.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 12.0s` (build 4.5s, tests (fast) 5.4s,
guard scan 2.1s). The tests that carry T8's criteria:

| Criterion | Tests |
|---|---|
| the scenario is 200 systems over the five phases a module may use | `ScheduleLoadTests.Build_OfTheScheduleLoadModule_SpreadsItsSystemsOverTheFivePhasesAModuleMayUse` (40 in each), `..._RunsEachChainedPairLaterSystemFirstAndThePairsByTheirIds` |
| the suite holds it at its size and budget | `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldScheduleLoadAtTwoHundredSystemsAndTheEpicsBudget` |
| the JSON carries every system, in run order, with its phase and its three numbers | `BenchSystemTimesTests.BenchJson_AScenarioThatRunsAWorld_HoldsEverySystemInRunOrderWithItsPhaseAndItsOwnNumbers`, under a fake clock with known per-system times |
| the three numbers are three numbers, over the measured ticks alone | the same test: the third system's last measured tick is 100 us longer (its maximum, not its 99th percentile), and the first system's long tick is a warm-up tick, which none of its numbers knows about |
| the times come from the world in run order | `WorldSystemTimesTests` (three), `ScenarioSystemTimesTests` (three) |
| a scenario that runs no world reports no systems | `BenchSystemTimesTests.BenchJson_AScenarioThatRunsNoWorld_HasNoSystemsOfItsOwn` |
| the text report stays bounded | `BenchSystemTimesTests.Bench_AScenarioThatRunsAWorld_SaysHowManySystemsItHadAndWhichWereSlowest`, and the slow suite test's 200-system line, both read to the end of the line |
| 0 bytes a tick of the scenario's world | `ScheduleLoadTests.Advance_AfterWarmUp_AllocatesNothing`: 100 warm-up then 100 measured ticks, **0 bytes**, 40,000 zones closed |
| the whole pass through the verb | `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_AndReportsEverySystemWithNoByteAllocated` (slow tier): 10,101 ticks, 0 bytes, exit 0 |

**That each test catches the bug it is for.** `ScheduleLoadTests`, `WorldSystemTimesTests`,
`ScenarioSystemTimesTests` and `BenchSystemTimesTests` were all written before the code they read existed and
were red on it (`The name 'ScheduleLoadModule' does not exist`, `The name 'WorldSystemTimes' does not exist`,
and the JSON tests on their assertions). The assertions written after the code (the suite's two
`engine:schedule-load` tests) and every invariant the first run passed were put to mutations of the
production code, one at a time, each restored by writing the file back (T7's lesson):

| Mutation of the production code | Result |
|---|---|
| each pair of systems chained the other way round | `Failed: 1` - `..._RunsEachChainedPairLaterSystemFirstAndThePairsByTheirIds` |
| every system registered in `Update` | `Failed: 2` - both `Build_OfTheScheduleLoadModule_...` tests |
| a system's median is its slowest tick | `Failed: 2` - the JSON test and the text-line test |
| a system's times read against half the clock's frequency | `Failed: 2` - the same two |
| the text line names four systems, not three | `Failed: 1` - the slow suite test (the three-system test cannot see a fourth name) |
| the slowest systems named without the ID tie-break | `Failed: 1` - the slow suite test |
| every system reports the `Update` phase | `Failed: 1` - `WorldSystemTimesTests.Of_AWorldThatHasRun_...` |

Two mutations could not be compiled, which is the gate doing its job: dropping every constraint from the
module (`IDE0060`, `system` then unused) and leaving a system's times in the clock's own units (`IDE0060`,
`timestampFrequency` then unused). The first two rows of the table are the second attempt at those two,
written so they compile.

### Decision: how `econ bench` learns a scenario's systems and times (T8, 2026-12-09)
**Options:**
- **The scenario hands over the raw per-system times after its pass; the verb takes the numbers.** One
  optional `Func` on `BenchmarkScenario`, read once after the pass beside `Produced`, answering with a
  `ScenarioSystemTimes` per system: an ID, a phase and the per-tick times in the clock's own units. The verb
  turns them into nanoseconds and takes the median, 99th percentile and maximum with the same nearest-rank
  rule it takes a tick's by (`ScenarioMeasurement.AtPercent`), so every number in any report of this engine
  comes from one rule and a mod's world scenario cannot report a median taken another way.
- **The scenario reports the three numbers itself.** `Economicon.Core` would carry no times, only statistics,
  and `Economicon.Sim` (or each mod) would have to repeat the percentile rule. Two implementations of one
  rule, and a report whose numbers the verb does not own.
- **The verb reaches into the `World` itself.** Impossible as declared: `BenchmarkScenario` is in
  `Economicon.Core`, which cannot see `Economicon.Sim` (goal.md, *Agents decide*), and a mod's world
  scenario would need the same door anyway.

**Sources:** Bevy's profiling documentation, read this session
(docs.rs/crate/bevy/0.18.1/source/docs/profiling.md): its per-system timings exist only as `tracing` spans -
"Enable the `trace` cargo feature to enable Bevy's built-in spans", "You also need to select a `tracing`
backend" - and the per-system statistics a reader gets ("a button to display statistics of mean time per call
(MTPC) for all systems") are Tracy's, not the engine's. That is exactly the shape this goal rejected for
per-system timing, a capture that can be off, and it is why the numbers are taken from the world's own arrays
here and reported by the benchmark verb rather than by a profiler.
pytest-benchmark's usage page, read this session
(pytest-benchmark.readthedocs.io/en/stable/usage.html): `--benchmark-json PATH` "will include the complete
data (all the timings, not just the stats)", while the terminal table shows a chosen set of columns
(`--benchmark-columns`, default "min, max, mean, stddev, median, iqr, outliers, ops, rounds, iterations") and
its cProfile integration prints only the rows asked for (`--benchmark-cprofile-top COUNT`, "How many rows to
display"). The established split is the one taken below: the machine-readable report carries everything, the
human one a bounded summary.
In this repo: `ScenarioMeasurement.AtPercent` (the nearest-rank rule, "always a time something really took"),
`BenchmarkScenario.Produced` (the precedent for a member read once after a pass), `World.GetSystemTime` (the
world's own ring).

**Chosen:** the first. `Economicon.Core` gains one type that carries times and no statistics;
`Economicon.Sim` gains `WorldSystemTimes.Of`, the one path every world scenario reports through, so a mod's
world scenario is three lines and its numbers mean what the engine's mean. The cross-check that it is really
the tick being reported: on the owner's PC, `diag-load`'s ten per-system medians sum to 58.0 us against the
tick's own median of 57.8 us (the run below).

### Decision: the bounded form of the text report (T8, 2026-12-09)
**Options:**
- **One line: how many systems, and the three slowest by median, slowest first.** Fixed width whatever the
  world holds - 10 systems or 200 read the same - and it answers the question a reader of the text report has
  ("where did the tick go?") without hiding that there is more. Ordered by median and then by ID, because
  `List` of `T`'s sort is not stable and two runs of one pass would otherwise name different systems.
- **A line per system.** 200 lines for one scenario of a six-scenario suite buries everything else the pass
  said, and `.claude/rules/visibility.md` asks for bounded output ("Compact by default, with a limit, a total
  and a way to page").
- **Nothing in the text report.** A reader would have to run the verb again with `--json` to see any of it.

**Sources:** `.claude/rules/visibility.md`, "Output is bounded"; pytest-benchmark's `--benchmark-cprofile-top`
and `--benchmark-json` split above.

**Chosen:** the first, with three systems named. The JSON carries all of them, which is where an agent reads
them anyway.

### `schedule-load`'s shape (T8, 2026-12-09)
Two hundred systems that do nothing (`ScheduleLoadModule`), `engine:system000` to `engine:system199`, in the
pack the suite itself is named in. What the choices were:

- **Spread:** forty in each of the five phases a module may use, so a tick pays for every phase boundary the
  schedule has and no system sits in `ApplyStructuralChanges`, which a module's system may not take.
- **Constraints:** half the systems carry one. Within a phase, the system at an even place runs *after* the
  one at the place above it, which turns each pair around; nothing orders one pair against another, so the
  pairs fall in ordinal ID order. So the schedule exercises both halves of the sort - constraints that
  reorder, and the tie-break that settles the rest - and a dropped constraint shows in a test (the mutation
  table above). A chain of forty per phase was the other option: the sort would have no tie to break and
  nothing in the fixture would catch the tie-break going wrong.
- **IDs** are zero-padded to three digits, so a system's place in ordinal ID order is its number and the run
  order a reader of the report sees is the one they expect.
- **Tick counts:** 100 warm-up, 10,001 measured, `diag-load`'s and `entity-ids`' order of magnitude because
  the tick is tens of microseconds; an odd measured count puts the median on the middle tick. The world keeps
  the measured ticks' times, so once the warm-up has rolled through the ring it holds exactly the ticks the
  report judges - 200 systems by 10,001 ticks is 16 MB, taken once at world build and never per tick.

### `econ bench engine` on the owner's PC (T8, 2026-12-09)
AMD Ryzen 9 9950X3D, x64, windows, 16 logical processors, processors 16-31 (the agent job's mask), Release,
`dotnet run -c Release --no-build --project src/Economicon.Cli -- bench engine`. Load at the time: eight
other Claude sessions on the machine (the parallel lanes) and the CPU at 6.8-8 % over two one-second samples;
the owner was not gaming.

The first run, before the baseline existed, exits 1 because that scenario's baseline is missing while
everything else is ok:

```
FAILED  engine:schedule-load: median 11500 ns, 99th percentile 13800 ns, maximum 17500 ns, hitches 0, bytes 0
        systems 200, slowest by median: engine:system000 (ApplyCommands) 100 ns, ...
```

Then the five `--record` runs that make a baseline (the median of five, each its own process):

| Run | Median | 99th percentile | Maximum |
|---|---|---|---|
| plain | 11500 ns | 13800 ns | 17500 ns |
| record 1 | 11500 ns | 13500 ns | 59700 ns |
| record 2 | 11500 ns | 13700 ns | 78500 ns |
| record 3 | 11700 ns | 13900 ns | 87800 ns |
| record 4 | 11400 ns | 13500 ns | 34600 ns |
| record 5 | 11600 ns | 13700 ns | 19000 ns |

`recorded the baseline of engine:schedule-load from 5 runs: median 11500 ns, 99th percentile 13700 ns,
maximum 59700 ns`, committed in `benchmarks/baselines.jsonl`. **This is a first baseline, not a re-recording**
(goal.md, *Owner decides*, grants recording it on a busy PC).

The judging run after it, with the tightened budget built in. **Exit 0, 6 of 6 scenarios passed:**

```
ok      engine:schedule-load: median 11700 ns, 99th percentile 13900 ns, maximum 60500 ns, hitches 0, bytes 0
        engine:schedule-load: the median of 11700 ns is +1.7 % against its baseline of 11500 ns.
        engine:schedule-load: the 99th percentile of 13900 ns is +1.5 % against its baseline of 13700 ns.
        systems 200, slowest by median: engine:system000 (ApplyCommands) 100 ns, engine:system001 (PreUpdate) 100 ns, engine:system002 (Update) 100 ns
```

**The budget is tightened** from the epic's provisional median of 50 us to 22 us (1.9x the slowest of the six
medians above) and the 99th percentile from 100 us to 35 us (2.5x the worst), the multipliers the other
scenarios' budgets use. The slowest tick stays at the epic's 1 ms: the worst tick of the six runs ranged from
17.5 to 87.8 us, a spread of five, because at 11.5 us a tick the worst of ten thousand is the operating
system taking the core away and not the work - and the maximum is also what counts a hitch, so a maximum
drawn from those numbers would report hitches that are nothing of the sort while the owner's game runs beside
the pass. A provisional budget may be tightened and never loosened (goal.md, *Performance*). `diag-load` was
untouched by this task and its numbers held: median 58600 ns against its 200 us budget, 0 bytes, and -1.3 %
against the baseline T7 left alone.

**What I looked at, not only tests.** The same verb with `--json`, written to git-ignored `tmp/t8/bench.json`
(30 KB, exit 0, nothing on standard error), read back as JSON:

- Six scenarios, `passed 6, failed 0`. The two that run a world carry a `systems` array - `engine:diag-load`
  10 entries, `engine:schedule-load` 200 - and the four that do not carry `null`.
- `engine:diag-load`: all ten systems `diag:system0` to `diag:system9`, phase `Update`, each with median
  5800 ns, 99th percentile 6000-6100 ns and maxima 49100-89900 ns. **The ten medians sum to 58.0 us against
  the tick's own median of 57.8 us**: the per-system numbers really are the tick, split ten ways.
- `engine:schedule-load`: 200 entries, 40 in each of `ApplyCommands`, `PreUpdate`, `Update`, `PostUpdate` and
  `Publish`. The run order the JSON lists them in starts `engine:system005`, `engine:system000`,
  `engine:system015`, `engine:system010`: each chained pair turned around, the pairs in ID order, which is
  what the fixture's own test asserts.
- Every one of those 200 medians is exactly 100 ns, and their sum (20 us) is more than the tick's median
  (12.6 us on that run). That is the host clock's resolution, not a bug: the system clock on Windows counts
  in 100 ns units, and a system that does nothing takes about 60 ns, so its span reads as 0 or 100 ns and its
  median rounds up to one unit. Per-system numbers are therefore meaningful from about a microsecond up,
  which is where every real system lives (`diag-load`'s are 5.8 us). The follow-up below records it.

### What T8 left for the tasks after it
- `BenchmarkScenario.Systems` and `ScenarioReport.Systems` are the pattern the sibling lanes copy: a new
  optional `Func` on the scenario read once after the pass, and a new nullable field on the report.
  `m1-table-stores-hashing`'s hash count and state hashes and `m1-jobs`' thread count, chunk size and ratio
  go in beside them; nothing existing changed, so the merge keeps both sides.
- `WorldSystemTimes.Of` is the only thing a world scenario needs for the systems half of its report, the
  engine's and a mod's alike.
- `ScheduleLoadModule` is public, as `DiagModule` is, so T9's and a later child's tests can build a world of
  two hundred systems without the suite.
- `econ bench engine` now has six scenarios: a test that records baselines for the whole suite has to record
  one for `engine:schedule-load` too.

**Notes for review:**
- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed - it declares `ScenarioSystemTimes`, its three
  members and `BenchmarkScenario.Systems`, which the analyzer requires of every public symbol.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - it declares `WorldSystemTimes` and its one method,
  for the same reason.
- `benchmarks/baselines.jsonl` changed - one line added, the first baseline of `engine:schedule-load` for the
  owner's PC, recorded by `econ bench engine --record` five times. No existing line was touched.

**Tests rewritten, with the reason:**
- `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget` reads the suite's whole list
  of scenario names, which gained `engine:schedule-load`.
- `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` runs the
  whole suite, so it records a baseline for the new scenario as it does for the other five; without that line
  the pass exits 1 on a missing baseline. Nothing else about it changed, and nothing was loosened.

**Follow-ups:**
- Per-system times are quantized to the host clock's resolution (100 ns on Windows), so a system faster than
  one unit reads as one unit and a sum of such medians overstates the tick. Nothing in the repo needs
  sub-microsecond per-system numbers, and the alternative (timing a system over several ticks) would not be
  the per-tick number the goal asks for, so this earns no task; a later child that wants nanosecond detail
  for a single system should time a batch of its ticks rather than one.
- The "against the baseline" line prints `-+0.0 %` when a median is a hair under its baseline (seen on
  `engine:fixed-math` in the run above): the sign is written by hand and then again by the format. It is
  cosmetic, in code this task did not touch, so it earns no task.

## T9 a mod's module: TestMod's system between two engine systems, and `econ info` listing `Economicon.Sim` (2026-12-09)

**What changed:** `testmods/TestMod` now joins a world the way a mod does. `WorkshopModule` is a module of the
mod's own pack (`testmod:mod`, version 2.1.0) that depends on `diag:load` and adds the workshop as the system
`testmod:workshop` in `Update`, after `diag:system8` and before `diag:system9`. The workshop no longer sets the
log's system itself: the world names it on every line. TestMod references `Economicon.Sim` beside
`Economicon.Core` and nothing else of the engine's, and `econ info --json` now lists `Economicon.Sim` with its
tier.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 17.5s` (build 6.3s, fast tests 4.4s, guard
scan 2.0s). The slow process test that reads the same JSON: `dotnet test tests/Economicon.Quality.Tests
--filter "FullyQualifiedName~EconProcessTests"` - 4 passed.

Tests, all in `TestModTests` unless said otherwise:

- `World_OfTheEngineModuleAndTheMods_RunsTheModsSystemBetweenTheTwoItNamed` (both orders of the two modules):
  the built world's run order read off `World.GetSystem` is `diag:system0` to `diag:system8`,
  `testmod:workshop`, `diag:system9`.
- `World_OfTheModWithoutTheEngineModule_FailsToLoadNamingTheModsModuleAndTheModuleItNeeds`: the message is
  "Module 'testmod:mod' depends on module 'diag:load', which is not among the modules the world is built
  from."
- `Diag_WithTestModTakingPart_WritesItsLogLineBetweenTheTwoEngineSystemsLinesInEveryTick` and
  `..._ClosesItsZoneBetweenTheTwoEngineSystemsZonesInEveryTick`: in the run's log the systems that write are
  `diag:system8`, `testmod:workshop`, `diag:system9` in that order, and in the trace the four zones
  `diag:system8`, `testmod.build`, `testmod:workshop`, `diag:system9` close in that order once per tick.
- `TestMod_ReferencesTheTwoEngineAssembliesAModSeesAndNoOther`,
  `TestMod_DeclaresAReferenceToEconomiconCoreAndEconomiconSimAlone` and
  `TheEngineAssembliesAModSees_ShowTestModNoInternals`: the two engine assemblies and no third, and neither of
  them makes TestMod a friend. `git grep -i testmod -- src` finds nothing (exit 1).
- `InfoCommandTests.InfoJson_...` and `EconProcessTests.InfoJson_...`: the assembly list is
  `Economicon.Core` (L), `Economicon.Sim` (L), `econ` (none).

**Mutations run, to show the new tests catch what they are for** (each applied, the test run, then reverted):

| Mutation | What failed |
|---|---|
| `WorkshopModule` adds its system with no `After`/`Before` | all four order tests (the world's run order, the log lines, the zones, both module orders) |
| its `DependsOn` names `testmod:elsewhere` instead of `diag:load` | the missing-module test (the message named the wrong ID) |

**What I looked at, not only tests.** `econ diag` cannot be handed a mod from the command line until the mod
loader exists (M6), so a throwaway program under git-ignored `tmp/t9/` called `Program.Run` with
`WorkshopModule` and wrote a real run (deleted after). In its files:

- `log.jsonl`: the systems that write in tick 0, in order, are `diag:system0` to `diag:system8`,
  `testmod:workshop`, `diag:system9`. The mod's line is
  `{"world":1,"tick":0,"system":"testmod:workshop","level":"info","category":"testmod.workshop","message":"Widgets built"}` -
  the world's system ID on a line the mod wrote without naming itself.
- `trace.json`: 10,120 zones over ten ticks (10,120 = 10 x 1,012: the load's 1,000 steps, the world's ten
  zones, the mod's own and the world's around its system), and tick 0's zones around systems close as
  `diag:system0` ... `diag:system8`, `testmod.build`, `testmod:workshop`, `diag:system9`.
- `metrics.json`: `testmod:widgets` is 1 to 10 and `testmod:earnings` is 12, 35, 65 ... 395 - the mod's own
  series, sampled by the world's tick.
- `econ info --json` from the command line:
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"econ","tier":null}]}`.

### Decision: which two engine systems the mod's goes between (T9, 2026-12-09)
**Options:**
- **`diag:system8` and `diag:system9`, the load's last two.** The mod's system lands immediately between
  them: the run order is `diag:system0` ... `diag:system8`, `testmod:workshop`, `diag:system9`. Both
  constraints are honoured and the `Before` one is what moves the system at all - unconstrained, the
  schedule's tie-break by ordinal `NamespacedId` puts a `testmod:` ID after every `diag:` one, so the mod
  would run last.
- **`diag:system0` and `diag:system1`, the load's first two.** Also correct, and measured here: the run order
  becomes `diag:system0`, `diag:system2` ... `diag:system9`, `testmod:workshop`, `diag:system1`. The
  constraints are satisfied (the mod is after the first system and before the second) but the tie-break pulls
  the eight unconstrained systems in front of the mod, so the load's second system runs last. A reader of the
  trace would have to work that out before believing the placement is right.

**Sources:** `src/Economicon.Sim/SystemOrder.cs` and `src/Economicon.Sim/Schedule.cs` (Kahn's algorithm taking
the lowest ready ID, recorded in the T1 and T3 decision records above), proved by `ScheduleFixture`; the two
orders were run here, as the run orders quoted above.

**Chosen:** the last two. The same capability is proved either way, and adjacency makes the one thing this
item is about - a mod placing its work inside the engine's sequence - readable in the log and the trace
without a reader reconstructing the tie-break. The first-two order is the better illustration of the
tie-break itself, which `ScheduleFixture` already covers in `Economicon.Sim`'s own tests.

### Decision: the mod names the engine's module and systems by ID, not through its code (T9, 2026-12-09)
**Options:**
- **String IDs in `WorkshopModule`** (`diag:load`, `diag:system8`, `diag:system9`). TestMod references no
  engine assembly that holds them, which is the point of the item: a mod orders itself against the engine
  with nothing but IDs, exactly as a mod loaded from a folder will. If the engine renames a system, the world
  fails to load with a message naming the mod - the loud failure the moddability rule asks for.
- **TestMod references `Economicon.Cli` for `DiagModule.Id`.** The compiler would catch a rename, but a mod
  referencing the host's command-line assembly is not a mod, and `git grep -i testmod -- src` would stay
  clean only by luck. The real mod loader hands no engine type to a pack either.

**Sources:** `.claude/rules/moddability.md` ("Stable, namespaced identity" and "Mod input is untrusted
external data": validate at load and name the pack); goal.md *Done when*, "A mod can use it", which requires
the reference check to hold.

**Chosen:** string IDs. The load error is the check, and `World_OfTheModWithoutTheEngineModule_...` is the
test that it names the mod.

### What T9 left for the tasks after it
- `DiagWorld.Of` has an overload taking the modules, and `DiagWorld.Module` is the diag module's ID: what a
  test needs to build a world of the engine's module beside a mod's.
- `WorkshopModule` is the worked example a game repo copies: a pack with its own ID and version, one
  dependency and two constraints, reaching the world's instruments through `ModuleBuilder`.
- `EngineDescription.OfThisBuild` now lists three assemblies. A later sim assembly is added there as
  `Economicon.Sim` was, through a type it defines.

**Notes for review:**
- `testmods/TestMod/TestMod.csproj` changed - it now references `Economicon.Sim`, because a mod that declares
  a module and a system needs the module API (goal.md *Done when*, "A mod can use it").
- Two tests the guard scan lists as renamed, each because the value it reads changed:
  `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` is now
  `TestMod_ReferencesTheTwoEngineAssembliesAModSeesAndNoOther` and
  `TestMod_DeclaresAReferenceToEconomiconCoreAlone` is now
  `TestMod_DeclaresAReferenceToEconomiconCoreAndEconomiconSimAlone`: both still fail on a third engine
  assembly reaching a mod, which is the bug they were written for, and neither was loosened.
  `EconomiconCore_ShowsTestModNoInternals` is now `TheEngineAssembliesAModSees_ShowTestModNoInternals` and
  checks both engine assemblies rather than one, which is stricter.

**Tests rewritten, with the reason:**
- `TestModTests.Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem`: the
  `system` field is now `testmod:workshop`, the ID the world sets, because the mod no longer sets `workshop`
  itself (acceptance 1).
- `TestModTests.Diag_WithTestModTakingPart_WritesItsZonesBesideEveryZoneOfTheBuiltInWorkload`: the mod's
  system now runs inside the engine's `Update` phase rather than in `PreUpdate`, so the tick's first zone is
  the load's first step and not the mod's. The two assertions about where the mod's zone falls moved into
  `..._ClosesItsZoneBetweenTheTwoEngineSystemsZonesInEveryTick`, which checks it in every tick rather than in
  the first.
- `InfoCommandTests.InfoJson_...` and `EconProcessTests.InfoJson_...`: the expected assembly list gained
  `Economicon.Sim` with tier `L` (acceptance 5).

**Follow-ups:**
- `BenchmarkHost.OfThisProcess` reads the optimizer mark on `econ` and `Economicon.Core` only, and the
  measured ticks of a world scenario now run `Economicon.Sim` code as well. The gate builds every assembly in
  one configuration, so this can only miss a hand-mixed build (a Release `econ` over a Debug `Economicon.Sim`);
  adding the third anchor is one line plus the three assertions in `BenchmarkHostTests`, and earns no task
  here.
- The NativeAOT CI job greps its `info --json` for `Economicon.Core` with tier `L` alone. It would catch a
  dropped tier stamp on `Economicon.Sim` too if it compared the whole line, which `InfoCommandTests` already
  does in-process.

## T10 clean under the six analyzer rules, and the gates here, in the game repo and on CI (2026-12-09)

**What changed:** no source file. `m1-determinism-analyzers` reached `main` before this session and the
previous one merged it (`d7a2462`, `origin/main` at `b75be0f`, which also brought the empty
`Economicon.Content` project); this task is the proof that the merge left the branch clean under the six rules
and that every gate is green. The only files it writes are this entry, `plan.json` and `status.md`.

### The merge, and the three files both lanes edited
The merge kept both sides in all three:

- `src/Economicon.Cli/DiagLoad.cs:118` declares its log method with the generator's
  `[LogMessage(LogLevel.Information, "Step reached")]` (the analyzer lane's shape) on the `DiagLoad` that T7
  made internal and stripped of `RunTick` (this lane's shape).
- `testmods/TestMod/Workshop.cs:57` likewise declares `[LogMessage(LogLevel.Information, "Built {Widgets}
  widgets")]` on the workshop that T9 turned into the system `testmod:workshop`.
- `tests/Economicon.Cli.Tests/TestModTests.cs` has both lanes' tests: the generator's log-line checks and
  T9's placement checks (`..._ClosesItsZoneBetweenTheTwoEngineSystemsZonesInEveryTick`).

### Clean under the six rules
`quality/Economicon.props:102` hands `Economicon.Analyzers` to every project as an analyzer, and
`quality/Economicon.props:108` gives the determinism bans to every assembly with an `EconomiconSimTier`.
`src/Economicon.Sim/Economicon.Sim.csproj:4` and `testmods/TestMod/TestMod.csproj:5` both set tier `L`, and
`src/Economicon.Analyzers/DeterminismRule.cs:22` makes every rule `DiagnosticSeverity.Error`, so a violation
in either assembly cannot be a warning.

**That the rules really reach both assemblies, not only that the build is green** (the experiment, run in this
session and reverted; `git status` clean after each):

- `src/Economicon.Sim/AnalyzerProbe.cs` with `internal static double Rate;` → `dotnet build src/Economicon.Sim`
  failed with `error ECON0100` (a `double` field in tier L state) and `error ECON0102` (a reassignable static
  field).
- the same file in `testmods/TestMod/` → `dotnet build testmods/TestMod` failed with the same two errors,
  naming `TestMod.csproj`.

So the two assemblies are inside the rules' reach, and the green build is a real pass and not a silent skip.

**No suppression anywhere:** `grep -rn "pragma warning\|SuppressMessage\|NoWarn" src/Economicon.Sim/
testmods/TestMod/` finds nothing, and `git diff origin/main...HEAD -- quality/ .editorconfig
Directory.Build.props Directory.Packages.props global.json .github/` is empty, so this branch lowered no
severity, added no `NoWarn` and added no line to `quality/approved-exceptions.txt`.

### The gates
**1. The full gate here.** `pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build            15.1s
[ok  ] tests (all)     131.6s
[ok  ] guard scan        2.7s
GREEN in 149.5s
```

with the eleven "Notes for review" lines this goal's earlier tasks each gave a reason for (nine renamed or
removed tests in T7 and T9, and the two declared public API files) and no failure.

**2. `tradegame-game`'s gate against this worktree.** That repo on `main` at `89dfc51`, `git status
--porcelain` empty before the run. With the environment variable `EngineRoot` set to this worktree's path
**with its trailing slash** and the working directory in that repo, `pwsh -NoProfile -File scripts/check.ps1
-Full`:

```
[ok  ] build             4.4s
[ok  ] tests (all)       2.0s
[ok  ] guard scan        0.2s
GREEN in 6.6s
```

exit 0, and `git -C ../tradegame-game status --porcelain` printed nothing afterwards: **no file in that repo
changed and no commit was made there.** That it was *this* worktree's engine, not the main checkout's: the
game's `src/Game/bin/Release/net10.0/Economicon.Core.dll` is byte for byte this worktree's
`src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` (both MD5
`5FCE0D5FC1E70DA611112BE7966B9ACA`, 48,640 bytes), while the main checkout's copy is a different file
(`953D2B473BE81033161B1BF000B85640`, 47,616 bytes). The game repo references `Economicon.Core` alone, so no
`Economicon.Sim.dll` is beside it; that is the shape it had before this goal and nothing here changes it.

**3. `econ info --json`** (run here): `{"engine":"Economicon","contractVersion":0,"assemblies":
[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"econ","tier":null}]}` -
`Economicon.Sim` with tier `L`, as the *Done when* item asks.

### The gate's time, before and after the goal
Measured on the owner's PC with other M1 lanes building and testing (see *Under what load*), in a throwaway
detached worktree at each reference commit, removed afterwards. Three reference points: `d06abd0` (the commit
this branch started from, before this goal and before the analyzer lane), `b75be0f` (`origin/main` now: this
goal's work removed, the analyzer lane and `Economicon.Content` kept) and this branch's HEAD.

| | `d06abd0` (before the goal) | `b75be0f` (`main` now) | this branch |
|---|---|---|---|
| full gate, total | 179.7s | 196.7s / 192.7s | 149.5s / 134.9s |
| full gate, `tests (all)` | 167.2s | 154.0s / 164.1s | 131.6s / 126.2s |
| fast gate, total | 15.9s | 75.1s (cold), then 21.4s, 17.3s, 8.9s | 25.8s (cold), then 14.2s, 16.7s, 12.3s |
| fast gate, `tests (fast)` | 4.3s | 16.3s (cold), then 10.3s, 9.4s, 5.9s | 6.7s, 7.7s, 6.3s |

Read it as: **this goal adds no measurable gate time.** The branch's full gate is 40 to 60 s *faster* than
`main`'s in both paired runs, and its fast tier is in the same 6 to 8 s band as `main`'s warm runs; the spread
between two runs of the same commit (`main`'s fast gate ran 8.9 s and 21.4 s) is larger than any difference
between the commits, because the PC is running other lanes. The one real cost in the table is the analyzer
lane's, not this goal's: a cold fast gate pays 50 to 60 s for building the analyzer assembly and its fixture
projects' first restore, which `d06abd0` did not have. The developer loop is unchanged: every fast test stays
inside the gate's 1 s limit (the fast tier is 6 to 8 s over the whole suite).

### Under what load
Everything in this entry was measured with the other M1 lanes' worktrees active on the same PC
(`m1-jobs`, `m1-table-stores-hashing`, `m1-ci-hash-compare`, `m2-binary-format`, `m2-field-images`,
`m3-content-packs`, `m4-gpu-spike` all checked out and building or testing at times during the session). A
pass under load counts (goal.md, *Performance*); every gate run above passed, so nothing here needed a quiet
window.

### CI on the goal branch
The latest run at the branch's state before this entry, `487059e`, is **green in all four jobs**:
<https://github.com/tgg12321/economicon/actions/runs/48301880928> - `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)` and `native-aot`. The run of the merge commit itself
(`48301874064`) failed its `check (windows-latest)` job in
`Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (`held.txt` still locked by another process)
- `tests/Economicon.Quality.Tests/ScratchFolderTests.cs`, the analyzer lane's fixture-folder helper on `main`,
nothing this goal touches - and the next run of the same job on the same tree was green. The same flake hit
this branch once before (run 48257872495, recorded under T3's follow-ups): a timing test on the hosted runner.
The link for the run of this entry's own commit is appended below.

### The follow-ups this goal found, in one list
None of them is a *Done when* item left unmet; each is one line here and in the summary for the owner.

1. **The clock's resolution** (T1, T8): per-system times are quantized to 100 ns on Windows, so a system
   faster than one unit reads as one unit and a sum of such medians overstates the tick. A later child that
   wants finer grain should time a batch of a system's ticks, not one.
2. **A constraint that names one system twice** (T3): `After` and `Before` naming the same system makes a
   two-system cycle, which is a load error naming both. Harmless; nothing in the repo writes one.
3. **`SystemContext` has no public constructor** (T3, questions.md A7): a game unit-testing one of its own
   systems builds a one-system world instead of a context.
4. **The CI folder-release flake** (T3, T10): `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`
   on `windows-latest`, in `main`'s own test suite, can make a full check red for no reason.
5. **`WorldBuilder.Build()` called twice** (T4): the two worlds share one log, sampler and profiler while each
   has its own entity IDs. Nothing does it; a later child that wants a builder to be a world template should
   say what sharing a sampler means for the samples.
6. **`MaximumLiveEntityIds` under 1** (T4): fails with `EntityIdAllocator`'s own exception, whose parameter
   name is `maximumLiveIds` rather than the property the host set.
7. **`Log.Tick` is set once per system, not once per tick** (T5): a world with no systems never sets it, so a
   host line written between such a world's ticks carries the tick before.
8. **A system's zone is shorter than its timed span** (T5): the zone closes before the boundary reading that
   ends the span, so the difference is the world's own per-system work. Both numbers are honest.
9. **Two parts may share an ID** (T6): nothing checks it, because a part's ID is only ever used in a load
   error's text. A later child that keys anything by part ID should add the duplicate check.
10. **A part that throws `WorldLoadException` itself** (T6): its message is wrapped in a second one, so the
    text reads `Part '...' failed while it built: <the part's own load error>`.
11. **Two names for one system in the trace** (T7): the load's step zones are `system0` to `system9` while the
    world's zone around each is `diag:system0` to `diag:system9`.
12. **`econ diag`'s seed and entity-ID room are 1** (T7): nothing in the diag load draws or spawns. When a
    later child gives the verb something that does, those become options it needs.
13. **`-+0.0 %` in the bench text report** (T8): the sign is written by hand and then again by the format.
    Cosmetic, in code this goal did not touch.
14. **`BenchmarkHost.OfThisProcess` reads the optimizer mark on `econ` and `Economicon.Core` only** (T9):
    a world scenario now runs `Economicon.Sim` code too. The gate builds every assembly in one configuration,
    so only a hand-mixed build could slip through; the third anchor is one line plus three assertions.
15. **The NativeAOT CI job greps `info --json` for `Economicon.Core` with tier `L` alone** (T9): it would
    catch a dropped tier stamp on `Economicon.Sim` too if it compared the whole line, which
    `InfoCommandTests` already does in-process.

### The assumptions the owner reads
`work/m1-world-schedule/questions.md` holds nine, A1 to A9, and **no open question**: nothing in this goal
was parked for the owner. A1 to A4 are the plan's (how proof that needs this PC is recorded, that the spike's
code is not committed, that the analyzer clean-up is one task at the end, and that the tick comes with the
sort); A5 and A6 are the spike's and the two with a consequence he would care about (a profiler zone per
system beside the always-on timing, and the per-system time ring whose size whoever builds the world sets);
A7 is `SystemContext`'s constructor; A8 is the order extra parts are built in; A9 is how a pack joins the
diagnostics run.

### T10 done (2026-12-09)
**What changed:** this entry, `plan.json` (T10 passes) and `status.md`. No source file: the merge was already
in, and the six rules found nothing to fix.
**Evidence:** `pwsh -NoProfile -File scripts/check.ps1 -Full` - `GREEN in 149.5s`; `tradegame-game`'s
`-Full` gate against this worktree - `GREEN in 6.6s`, its `git status --porcelain` empty before and after;
CI run 48301880928 green in all four jobs; the two reverted analyzer probes above, each failing with
`ECON0100` and `ECON0102`, as the evidence that the rules reach `Economicon.Sim` and `TestMod`.
**What I looked at, not only tests:** `econ info --json` (the three assemblies and their tiers, quoted above);
`econ diag --json` run here, whose `log.jsonl` carries `"system":"diag:system0"` on its first line and
exactly the ten IDs `diag:system0` to `diag:system9` across the run, which is the world setting the log's
system that this goal built; the game repo's `Economicon.Core.dll` hashed against both engine checkouts'.
**Decisions:** none. The task had nothing to choose: the merge was in, the rules reported nothing, and every
gate passed on the first run.
**Notes for review:** none new. The eleven the check lists are T7's and T9's, each with its reason in those
entries.
**Follow-ups:** none new; the fifteen above are the goal's whole list.

### CI green at T10's commit (2026-12-09)
The run of `554f18e` ("docs: record T10, the analyzer clean-up and every gate"), the commit that closed T10,
is green in all four jobs - `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and
`native-aot`: <https://github.com/tgg12321/economicon/actions/runs/48306263945>. With run 48301880928 above
(`487059e`), that is the branch's code green on all three operating systems and under NativeAOT twice over;
`554f18e` and this entry change goal files only.

## Adversary round 1 (finish, 2026-12-09)

**Verdict: SHIP.** No finding blocks. The round ran at `cf7aca3` in its own detached worktree, where
`pwsh -NoProfile -File scripts/check.ps1 -Full` came out `GREEN in 197.3s`; it read every *Done when* item
against the code and tests rather than against this file, and it re-measured the benchmarks itself.

**Findings: none.** Every mutation it planted was killed by the existing suite: dropping `Log.System` before
a system, breaking the system tie by highest ID instead of lowest, breaking the module tie by highest ID,
sampling the metrics at the start of the tick instead of after `Publish`, letting a part's step be refused
`ApplyStructuralChanges`, dropping the cross-phase contradiction check, dropping `Log.System = ""` at the end
of a tick, and dropping the ID tie-break in the bench text report's sort. Storing the absolute timestamp
instead of the span was rejected at build time by `IDE0059`.

**What it proved independently**, beyond the tests:
- Four modules in a diamond handed to `WorldBuilder` in all 24 orders give one register order every time.
- A world of 200, 1,000 and 4,000 systems allocates **0 bytes** a tick after warm-up, with per-system time
  flat at 56 to 59 ns a system - linear in system count, no steady-state allocation at 20x the tested size.
- `econ bench engine` in Release in a quiet window, three runs: `engine:schedule-load` median 11.6 to 11.9 us
  against its 22 us budget, p99 13.7 to 14.7 against 35 us, maximum 33.9 to 59.4 us against 1 ms, 0 bytes;
  `engine:diag-load` median 60.4 to 61.0 us against 200 us, p99 63.9 to 76.9 against 400 us, maximum 137.6 to
  202.1 us against 2 ms, 0 bytes. All six scenarios ok, exit 0.
- `econ bench engine --against d06abd0b18223886a9e0b290a7b2ebb30f5167d4` re-run *after* T8 added the sixth
  scenario: exit 0, 6 passed, 0 failed, 1 not compared - `engine:diag-load` ratio 1.000 (interval 0.994 to
  1.015 at 961 permille) against a 5 % tolerance, and `engine:schedule-load` correctly reported as
  "not compared, only this build measured it" while still held to the zero-byte rule. The T7 entry above
  records the `--against` run taken before `schedule-load` existed; this one covers the item as it now stands.
- `econ diag --json` run twice in two processes: `log.jsonl` byte-identical and `metrics.json` identical.
- `git grep -i testmod -- src` finds nothing and the repo has no `InternalsVisibleTo` anywhere, so both
  `testmods/TestMod` and the throwaway test-only kind of part in `Economicon.Sim.Tests` reach the
  registration path through the public API alone.
- No process file in the diff; the `schedule-load` budget was *tightened* (50 to 22 us median, 100 to 35 us
  p99) with six measured runs behind it; `benchmarks/baselines.jsonl` gained exactly one line, a first
  baseline for a new scenario; `diag-load`'s baseline untouched; no package added; the eleven "Notes for
  review" the check lists each have a reason in this file (T6 to T9).

**Disagreements: none.** Its ten notes and three risks are all true and none is a *Done when* item left
unmet or a case the goal's own use reaches, so each is a follow-up rather than a task (workflow doc, *Keep
the goal the size it was approved at*). Two of them - `Log.Tick` on a world with no systems, and two parts
sharing an ID - are already follow-ups 7 and 9 above, found during the work; the rest are added as 16 to 24
below. No question was parked: nothing in the round needs the owner before he merges.

### The follow-ups the adversary added (16 to 24)

16. **`econ diag` does not catch `WorldLoadException`** (`src/Economicon.Cli/Program.cs:87`): a host passing
    a module with a missing dependency, a cycle or a clashing ID leaves `Program.Run` as an exception instead
    of the verb's engine-error exit code. `BenchCommand` has exactly that boundary; `diag` now lacks one.
    Unreachable from the shipped binary, which passes no mods.
17. **A world's modules and their versions are visible nowhere**: `ModuleVersion` is required of every module
    and read by nothing - no `World` member, no verb, no JSON says which modules a world was built from.
    M3's content fingerprint is the first thing that needs it, and goal.md puts that *Out*.
18. **`SystemDeclaration` accepts the default ID** (`src/Economicon.Sim/SystemDeclaration.cs:18`): the
    constructor null-checks the system but not the ID, so a system can run with the ID text `""`, which is
    also the value the world leaves in the log between ticks. Nothing in the repo writes one.
19. **The bench's second allocation pass mixes two passes' numbers**
    (`src/Economicon.Cli/ScenarioMeasurement.cs:36`): when a first pass reports non-zero bytes the second
    pass calls `Start` again, so the report carries the first pass's tick times beside the second pass's
    per-system times. Only on a scenario that has already failed its zero-byte rule.
20. **`WorldPartBuilder` exposes registration order, not run order**
    (`src/Economicon.Sim/WorldBuilder.cs:109`): parts build before the sort runs, so a part that needs to
    know which of two systems runs first (read/write conflict checks, hash ordering) works it out inside its
    own step at tick time, or `WorldPartBuilder` gains a member. The T6 record above says the same.
21. **A part cannot bring a sub-part** (`src/Economicon.Sim/WorldPartBuilder.cs:12`): there is no `AddPart`,
    so `m1-entities` wanting a component part that needs a store part is two modules, one part, or a new
    method on `WorldPartBuilder`.
22. **A legal but huge `TimedTickCapacity` gives `OutOfMemoryException`, not a load error**
    (`src/Economicon.Sim/WorldBuilder.cs:143`): the guard catches only the `int` overflow of
    systems x capacity, so 20 systems x 100,000,000 ticks asks for 16 GB and fails without a diagnostic.
    Nothing in the repo reaches it; a game sizing it the way `EngineSuite` does would pay it at world build.
23. **Per-system time includes the profiler zone's two clock reads** (for `m1-jobs`): when that lane adds the
    capture switch, every system's reported time drops by roughly two clock reads with capture off. Worth a
    line in that lane's record; goal.md leaves the zone to the agents.
24. **Every scenario's *maximum* budget blows on a loaded PC** (repo-wide, new for this goal's scenario): in
    the adversary's first two runs `engine:rng-draws` (60.9 ms), `engine:entity-ids` (13.7 ms) and
    `engine:schedule-load` (9.1 ms) all exceeded theirs, and the first two are code this goal never touched.
    `schedule-load`'s 1 ms maximum doubles as its hitch count, so a pass run while the owner games shows
    false hitches. A later lane should say what a maximum means on a shared PC.

### CI green at the reviewed commit (finish, 2026-12-09)
Run 48308410295 at `cf7aca3`, the commit the adversary reviewed, is **green in all four jobs** -
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot`:
<https://github.com/tgg12321/economicon/actions/runs/48308410295>. With runs 48301880928 (`487059e`),
48306263945 (`554f18e`) and 48308095222 (`606fe73`), that is this branch's code green on all three operating
systems and under NativeAOT four times over. The commits after `cf7aca3` change goal files only.
