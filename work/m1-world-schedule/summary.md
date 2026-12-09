# A world that runs in a set order

## For the owner
**What changed for you:**
- The game world now exists and moves forward one step at a time
- Mods add their own parts and say where they run, no list to edit
- You can see what each part of a step cost, down to the part

**Before you merge:**
- Nine decisions I made are listed below; reverse any you disagree with

## Details

### What was built

`Economicon.Sim`, the assembly that owns a running world. A **module** has a stable ID, a version and the IDs
of the modules it needs, and adds its parts by hand in `Register(ModuleBuilder)` - no reflection, no generated
tables. `WorldBuilder` takes modules in any order, registers them in dependency order with ties broken by
module ID, and builds a `World`. A **system** carries an ID, one of the six phases
(`ApplyCommands → PreUpdate → Update → PostUpdate → ApplyStructuralChanges → Publish`) and before/after
constraints naming other systems by ID; `ApplyStructuralChanges` is reserved for the engine. One tick runs the
phases in order and each phase's systems one after another on the calling thread, in the single order the
constraints allow, with the lowest ID first wherever they leave a choice. Every listed load error is thrown by
`WorldBuilder` before any world exists, with every ID involved in its message, and returns no world: a missing
dependency, a dependency cycle, a duplicate module ID, a duplicate system ID, a constraint cycle, a constraint
naming an unregistered ID, a constraint the phase order contradicts, and a system registered in the engine's
phase.

The world is handed everything it needs by its host - the seed, the host's `TimeProvider`, the log, the metric
sampler, the profiler, and the entity-ID capacity - and `Economicon.Sim` reads no wall clock and holds no
mutable static state. Each system gets a `SystemContext` with the tick, the seed and its own ID; before each
system runs, the world sets the log's tick and system for it, from text held since world build. At the end of
`Publish` the world samples its metrics for that tick. It times every system on every tick from raw
`TimeProvider` timestamps into its own flat ring, never through profiler zones, so timing survives a bench run
with profiler capture off. A public registration path lets a later child add a new kind of part, a per-system
declaration and an engine step at a fixed point of a phase, from its own files, without touching `World`,
`WorldBuilder` or `ModuleBuilder`; `Economicon.Sim.Tests` declares a throwaway test-only part kind through it.
`DiagLoad` and `econ diag` now run as a world; `econ bench` gained `engine:schedule-load` (200 empty systems
over the five phases) and reports each system's ID, phase and per-tick median, 99th percentile and maximum in
its JSON. `testmods/TestMod` declares a `testmod:` module against the public API alone, depending on the
engine's diag module and placing its system between two of that module's by ID.

**How to see it working:**

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run --project src/Economicon.Cli -- info --json
dotnet run --project src/Economicon.Cli -- diag --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --against d06abd0b18223886a9e0b290a7b2ebb30f5167d4
```

`info --json` lists `Economicon.Sim` with tier `L`; `diag --json` writes a `log.jsonl` whose every line carries
the running tick and the ID of the system that wrote it; `bench engine --json` carries a `systems` array for
both world scenarios (10 and 200 entries) and `null` for the four that run no world.

### The adversary's verdict

**SHIP**, round 1, at `cf7aca3`, with **no blocking findings** and no disagreements. It ran the full gate in
its own worktree (`GREEN in 197.3s`), killed every mutation it planted (eight, including the tie-break
direction for both systems and modules, the metric-sampling point, and the log's system), proved one register
order over all 24 orders of a four-module diamond, measured **0 bytes** a tick at 200, 1,000 and 4,000 systems
with per-system time flat at 56 to 59 ns a system, re-ran `econ bench engine` three times in Release in a
quiet window (every scenario inside budget at 0 bytes, exit 0), re-ran `--against` the merged `main` commit
after the sixth scenario existed (exit 0, `diag-load` ratio 1.000), and confirmed `econ diag --json` is
byte-identical across two processes. Its ten notes and three risks are all true but none is a *Done when* item
left unmet or a case this goal's own use reaches, so each is a follow-up below rather than a task.

### The assumptions you can reverse

Nine, recorded in full in `work/m1-world-schedule/questions.md` as A1 to A9. No question is waiting on you.

1. **A1** - Proof that needs this PC or the build server is recorded output in the notes, not a test.
2. **A2** - The spike's throwaway code is not committed; its notes and numbers are.
3. **A3** - The analyzer clean-up was one task at the end, held until that lane landed.
4. **A4** - The tick that runs comes together with the ordering, so the 12-system fixture is proved at once.
5. **A5** - Every part of the world is timed twice (always-on timing plus a profiler zone), so the timeline
   shows where a step went.
6. **A6** - The world keeps each part's recent times in a fixed block, sized by whoever builds the world.
7. **A7** - Only the world can make the small packet of facts a part is handed each step; a game testing one
   of its own parts builds a one-part world.
8. **A8** - Each extra piece a pack brings is built once, in a fixed order, seeing the ones before it.
9. **A9** - A pack joins the diagnostics run the same way it joins any world (modules replaced the old
   hand-in).

### The decision records

Each is written out in `progress.md` with its options, sources and reasons.

- **How a system is declared** (T1): an interface with `Run(in SystemContext)`, not a delegate - 200 systems
  are 200 instances of one class, so the delegate's reason to exist did not hold; the call costs the same.
- **How `Register` reaches the world's instruments** (T1): properties on `ModuleBuilder`, not a second type.
- **How a module's version is written** (T1): `ModuleVersion`, three numbers, no comparison operators
  (version ranges are out of scope).
- **How the world numbers its ticks** (T1): `Advance()` takes nothing; `World.Tick` is the next tick's number
  and also how many ticks have run, so no caller can disagree with the log.
- **The exception load errors use** (T1): one public sealed `WorldLoadException` from `WorldBuilder.Build`
  alone, its message carrying the IDs, rather than a type per failure.
- **Per-system time storage, and the zone** (T1, built in T5): one timestamp per boundary into one flat
  tick-major ring, plus a profiler zone per system.
- **The sort** (T1, extended in T3): Kahn with the lowest ID first, per phase, over arrays held in ID order
  with constraints resolved by binary search - not DFS, which gives *a* valid order rather than *the* order.
- **How the modules are put in order** (T2): the same scan over an ID-sorted array, no dictionary or hash set
  anywhere in the load path.
- **A module's failure is always wrapped** (T2) so the message names the module's ID.
- **The public part path** (T1, built in T6): a part is an object its module owns, built in a second pass,
  that can add steps and reach the registered systems - not an untyped bag on the system declaration.
- **How a host hands a world its own things** (T4): `required` init properties, so the parallel lanes each add
  an optional property without changing any existing member.
- **The world is handed its log, sampler and profiler, never makes them** (T4): the host owns what it
  disposes.
- **`ApplyStructuralChanges` is the engine's phase** (T1, T3), for `m1-entities`' command buffers.
- **How a mod takes part in `econ diag`** (T7): modules replaced `DiagWorkload` - the engine's own load goes
  in through the same door a mod uses.
- **The diag load's names** (T7): one pack, `diag:load`, holding `diag:system0` to `diag:system9`.
- **The old benchmark program drives the same world** (T7); removing it is out of scope.
- **How `econ bench` learns a scenario's systems and times** (T8): `Economicon.Core` gains one type carrying
  times and no statistics, and `Economicon.Sim` gains the one path every world scenario reports through.
- **The bounded text report** (T8): three systems named; the JSON carries all of them.
- **Where the mod's system goes** (T9): between two adjacent engine systems, so the log and the trace read
  without reconstructing the tie-break.
- **The mod names the engine by ID, not through its code** (T9): the load error is the check.

### Notes for review from the full gate

`check.ps1 -Full` lists eleven, each with its reason in `progress.md`:

- Nine tests removed or renamed, all because this goal changed the value, order or API they read: four
  `DiagLoad.RunTick` tests (T7 - the world, not the load, now sets the log's tick and system and samples the
  metrics, so these became world tests), two `econ diag` log-context tests (T7 - the log's `system` field is
  now always the running system's ID, never absent), one diag metric-name test (T7 - the metric names moved
  with the systems into the engine module) and two TestMod reference tests (T9 - TestMod now references
  `Economicon.Sim` as well as `Economicon.Core`, which is the item being proved). None was loosened, deleted
  or skipped; each was rewritten against the new behaviour, and the adversary checked exactly this.
- Two declared public API files changed (`Economicon.Core` and `Economicon.Sim`), which is where every new
  public member of this goal is written down.

Also for the record, not a gate note: the `engine:schedule-load` budget was **tightened** from the goal's
provisional 50 µs median / 100 µs 99th percentile to 22 µs / 35 µs on six measured runs, and
`benchmarks/baselines.jsonl` gained exactly one line - a first baseline for the new scenario on this PC.
`engine:diag-load`'s baseline was not re-recorded; it was judged against the `main` commit this branch merged
and came out at ratio 1.000 against a 5 % tolerance.

### Speed, and under what load

Release on this PC, in a quiet window, three runs: `engine:schedule-load` median 11.6 to 11.9 µs against its
22 µs budget, 99th percentile 13.7 to 14.7 against 35 µs, maximum 33.9 to 59.4 µs against 1 ms, **0 bytes**;
`engine:diag-load` median 60.4 to 61.0 µs against 200 µs, 99th percentile 63.9 to 76.9 against 400 µs, maximum
137.6 to 202.1 µs against 2 ms, **0 bytes**. All six scenarios ok, exit 0. The goal adds no measurable gate
time: the full gate is 135 to 150 s on this branch against 193 to 197 s on `main`, and the fast tier stays in
the same 6 to 8 s band. Everything else in `progress.md` was measured with the other M1 lanes' worktrees
building on the same PC.

### Questions still parked

None.

### Follow-ups

Twenty-four, listed in full in `progress.md`. The ones a later lane should read first:

1. The clock quantizes per-system times to 100 ns on Windows, so a system faster than one unit reads as one.
2. A world's modules and their versions are visible nowhere - M3's content fingerprint needs that.
3. `WorldPartBuilder` exposes registration order, not run order, and has no `AddPart`, so a part that needs
   either works around it or that type gains a member (both recorded in T6's record).
4. `SystemDeclaration` accepts the default (empty) ID, whose text is also what the log holds between ticks.
5. `econ diag` does not catch `WorldLoadException`, where `econ bench` has that boundary.
6. A legal but huge per-system time capacity runs out of memory instead of giving a load error.
7. Every scenario's *maximum* budget blows on a loaded PC, including two scenarios this goal never touched -
   and that maximum doubles as the hitch count, so a pass run while you game shows false hitches. A later lane
   should say what a maximum means on a shared PC.
8. When `m1-jobs` adds its capture switch, every system's reported time drops by about two clock reads.
9. Two parts may share an ID with nothing checking it; a part throwing a load error has its message wrapped
   twice; `MaximumLiveEntityIds` under 1 reports the allocator's own parameter name; a constraint naming one
   system twice reads as a two-system cycle; the diag trace holds two names for one system; `econ diag`'s seed
   and entity-ID room are both 1; the bench text report can print `-+0.0 %`; `BenchmarkHost.OfThisProcess` and
   the NativeAOT CI grep each check one assembly where they could check all; and `main`'s own
   `ScratchFolderTests` folder-release test can flake on the hosted Windows runner.

### The checks

`pwsh -NoProfile -File scripts/check.ps1 -Full` here: **GREEN in 248.9s** - build 31.3s, tests (all) 213.0s,
guard scan 4.6s, with the eleven notes above and no failure. Green in `../tradegame-game` built against this
worktree with no file in that repo changed. CI at the reviewed commit `cf7aca3` green in all four jobs
(`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`):
<https://github.com/tgg12321/economicon/actions/runs/48308410295>.
