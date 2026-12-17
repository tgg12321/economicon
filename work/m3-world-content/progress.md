# Progress

## 2026-12-12 — Planned 9 tasks

Planned from `goal.md` (approved, feature, parent `m3-content-data-mods`, child 7). The ten *Done when* items
are copied verbatim into `plan.json`'s `outcomes`; every task's acceptance criteria trace back to one of them.

**Why 9 tasks and not 8.** goal.md's *Approach* sketches ten steps and its *Risks and unknowns* asks for
registration, the builder, scenarios, references, settings, tunables and the data mod as separate tasks for
context size. Two steps were folded to keep the count at nine:

- content references in stores and components (*Approach* step 4) are already supported types —
  `TableStore` has `ContentRefCode = 3` and `ComponentLayout` accepts `ContentRef`, with
  `tests/Economicon.Sim.Tests/ContentRefInStateTests.cs` covering the round trip and the bytes — so what is
  missing is the state-hash evidence. That is one criterion, not a session, and it rides with T2, the task
  that has a system reading defs by reference anyway;
- the `core-load` budget with settings read from content is measured in T2 (goal.md's *Performance* asks for
  the budget early, with the builder task), leaving T8 the new bench scenario, its first baseline and the
  nightly job.

World settings (T4) and tunable defaults (T5) stay separate tasks even though they are one *Done when* item:
they touch different code (`WorldBuilder`'s settings versus `WorldTunables`' registered defaults, which are
fixed at `Add` time today) and the risk list asks for them apart.

**The state-query item is blocked, as goal.md says.** Checked this session: `work/m2-queries-watches/` holds
only `goal.md` (not planned, not started; the `goal/m2-queries-watches` branch has no work on it), there is no
`work/m2-control-api/` folder at all, and `git ls-tree main src/Economicon.Cli/` has no inspect, query or watch
file. T9 therefore carries `blocked_by` and is ordered last, after every task that needs nothing new
(*Approach* step 0). A blocked task is not an owner question.

**Risks placed early.** The two that could change the shape of everything else sit in T1 and T2. T1 moves def
types onto `IModule` and takes the registry out of `VerbHost` — `econ content validate` has no world, so where
the registration call runs without one is its first decision. T2 hands `WorldBuilder` a database: there are
about 38 `new WorldBuilder` sites (13 in `src/` and `testmods/`, 25 across 24 test files), and goal.md's risk
list says no committed hash trail may move, so T2's last criterion lists anything that does move with its
reason and checks `../tradegame-game` green against this worktree. The scenario format grows in T3, where a
format-2 file still reading as before is a criterion (`ScenarioFile.CheckTheFormat` refuses anything but the
current number today, so accepting both is deliberate work).

**Owner files the plan expects to change**, each narrow and with a one-line reason here when it happens:
`PublicAPI.Unshipped.txt` in `Economicon.Sim` and `Economicon.Content` (T1, T2, T5); the `.verified.*` goldens
for `econ content validate --json` (T1, T4, T5), `econ help --json` and the scenario format (T3),
`econ run --json` (T3) and `econ inspect --json` (T9); `benchmarks/baselines.jsonl` for the new scenario's
first baseline on the owner's PC only (T8); and `.github/workflows/nightly.yml` only if T8's evidence shows
the new scenario does not join the nightly bench job through the `engine` suite it already runs. No task needs
a process file.

## 2026-12-12 - T1: def types come from the modules

A module now declares its def types, and that is the only way a def type reaches the engine.
`IModule.RegisterDefTypes(DefTypeRegistry)` is a second registration call, made over a module list before
anything is loaded and with no world in sight; `ModuleDefTypes.Of(params ReadOnlySpan<IModule>)` in
`Economicon.Sim` runs it and hands back the registry those modules filled. `DefTypeRegistry`'s constructor is
now internal (`Economicon.Content` plus its tests and `Economicon.Sim`) and the registry is closed when the
pass ends, so `Add` outside the pass throws: there is no second door.

Everything that registered a def type by hand now has a module. The engine's own: `ContentReadModule` (the
four `contentread` def types `ContentReadLoad` used to register itself) and `InputFrameModule`
(`InputBindingDef` for the input benchmark). The sample base pack: `SampleModule`. The stand-in mod:
`WidgetModule`. A test pack: `BindingModule` in the window-and-input tests. `ContentReadLoad.DefTypeRegistry()`
is gone; its four callers go through `ModuleDefTypes.Of(new ContentReadModule())`.

`econ` takes its def types from the run's module catalog and nothing beside it: `VerbHost.DefTypes` is gone,
`Program.Run(args, out, err, DefTypeRegistry?)` is gone, `ContentCommand.Run` takes a non-null registry, and
`ModuleCatalog.DefTypes()` builds the catalog's modules and runs the pass over them. The eleven Cli test
files that used to hand a registry in now hand a `ModuleCatalog` of the modules whose def types they want,
which is also what let the verb's "no def types" case be written as what it really is: a run whose modules
bring none. `ModuleCatalog.OfTheEngine` is exactly that run today, so the three tests that used to pass
`null` now pass the engine catalog.

**Evidence.** `scripts/check.ps1`: `[ok] build 22.6s`, `[ok] tests (fast) 18.8s`, `[ok] guard scan 2.0s`,
`GREEN in 43.4s`. Key tests: `ModuleDefTypesTests` (five tests - the def types a module brings, a module that
brings none, two modules claiming one def type ID refused, `Add` after the pass refused, and
`DefTypeRegistry` having no public constructor at all),
`TestModDefsTests.ContentValidate_ThePacksDefsOfATypeNoModuleBrings_ReportsThatDefTypeUnknownByName` (the
mod's pack validated without `WidgetModule` in the catalog gives one `unknown-def-type` fault naming
`testmod:widget`, and exits 0 once the module is there),
`ContentValidateDefsTests.ContentValidate_WithNoModuleBringingDefTypes_ExitsZero_AndSaysTheDefsWereNotChecked`.

**Looked at through the CLI.** `dotnet run --project src/Economicon.Cli -- content validate
samples/SampleBasePack/pack --json` exits 0 with `"ok":true`, `"defsChecked":false`, one pack shown and no
errors - the same report as before the change, because the engine catalog's five modules bring no def types.
No `.verified.*` golden exists for this report (checked: `find . -name "*.verified.*"`), so none was updated.

### Decision: where a module declares its def types, when no world is being built (T1, 2026-12-12)
**Options:**
- *On `ModuleBuilder`, inside `Register`.* `ModuleBuilder` is built per world out of a world's collaborators,
  and `econ content validate` has no world at all; a pack's def types have to be known before its files can be
  read, which is before any world exists. Would mean building a throwaway world to validate a pack.
- *A second `IModule` member with a default implementation.* MS Learn gives default interface implementations
  exactly this job - adding a member to a released interface without breaking its implementors - and this
  interface has 71 implementations in the repo, almost none of which bring content. The caveat (the member is
  reachable only through the interface, and a `ref struct` implementer must declare it) does not apply here.
  Prior art: NeoForge registers content in a per-mod callback at mod-load time, before any level is loaded,
  and treats the registry as settled once registration has finished.
- *A separate registration interface a module may also implement.* Two interfaces and a type test at the
  gathering site, for no gain over an empty default body.
**Sources:** https://learn.microsoft.com/en-us/dotnet/csharp/advanced-topics/interface-implementation/default-interface-methods-versions,
https://docs.neoforged.net/docs/concepts/registries/ (both read this session); `grep -c ": IModule"` over the
repo: 71 implementations in 68 files.
**Chosen:** the second `IModule` member, `RegisterDefTypes`, with an empty default body, gathered by
`ModuleDefTypes.Of`. It matches how the engine already thinks of a module (one object that declares what it
brings), needs no change to the 71 modules that bring no content, and runs where there is no world. The
registry closing at the end of the pass is what makes "a module or not at all" true rather than a convention:
the constructor is internal to the pass's own assembly and `Add` throws afterwards, so a pack cannot sneak a
def type in later. `ModuleCatalog.DefTypes()` builds the modules a second time (once for the def types, once
for a world) rather than holding instances: the catalog's whole design is that a module is made fresh per
world, and a verb that only reads content never builds the world ones.

**Owner files changed, with reasons.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: three members a module needs to declare its def types -
  `IModule.RegisterDefTypes`, `ModuleDefTypes` and `ModuleDefTypes.Of`.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `DefTypeRegistry()` dropped (the constructor is internal
  now, so the pass is the only place a registry is made) and `DefTypeRegistry.Count` added (the CLI asks a
  registry whether any module brought a def type, which is what "the defs were not checked" means).
- Two renamed tests in the guard's notes,
  `ContentValidate_WithNoDefTypesHandedIn_ExitsZero_AndSaysTheDefsWereNotChecked` and
  `ContentRules_WithNoDefTypesHandedIn_SaysTheDefsWereNotCheckedAndListsNoRule`: nothing is handed in any
  more, so both now say `WithNoModuleBringingDefTypes`. Same assertions, same packs.

**Follow-ups.** `samples/SampleBasePack` and `testmods/TestMod` still expose `BasePack.Register` and
`WidgetPack.Register`, which the `Economicon.Content` tests use to fill a registry they own; the modules call
them. Once no test outside `Economicon.Content` needs a registry of its own, those two calls can fold into
their modules.

**Gate flakiness seen this session (follow-up, not T1's doing).** The fast gate came back red once on
`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` at 4.6s against the 3s fast limit, then
green on an immediate re-run (`[ok] tests (fast) 22.3s`, `GREEN in 34.9s`). Run on its own the test takes
67ms: it reads the 754 files under `tests/` (4.6 MB) and the first red was a cold file cache while every
other test project was hammering the same disk. Nothing in T1 touched it. Follow-up: the scan reads whole
files to ask four `Contains` questions, so it is I/O-bound by design and will sit near the limit on a busy
PC again; reading each file once into a span and testing the four names against it, or moving the test to
the slow tier, would settle it. Left alone here because it is outside this goal.

## 2026-12-14 - T2: one defs database many worlds share, read at no cost, with its references hashed

**What changed.** A world is handed the content its host loaded, and hands it on to its modules:
`WorldBuilder.Defs` (optional, defaulting to `DefDatabase.None()`) reaches every module through
`ModuleBuilder.Defs` and is kept on `World.Defs`. A module resolves the slots it starts from while it
registers and keeps the database, so its systems read defs by slot and by `ContentRef` with no lookup and no
allocation per tick, on the tick thread and on the workers a chunk job is split over. `DefDatabase.None()`
is new on `Economicon.Content` for the world that was given no content. Nothing copies the database: eight
worlds built from one load read the same def objects.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` green. Tests:
`WorldDefsTests.Build_AWorldHandedALoadedDatabase_HandsThatSameDatabaseToItsModules`,
`Build_AWorldHandedNoDefs_HandsItsModulesADatabaseOfNoDefs`,
`Build_EightCoreLoadWorldsFromOneLoadedDatabase_ReadTheSameDefObjects` (eight `core-load` worlds on one
scheduler read the same eight def objects: the databases are reference-equal and the distinct defs across all
eight worlds number exactly the eight the pack holds),
`WorldDefsAllocationTests.Advance_OfASystemReadingDefsBySlotAndByReference_AllocatesNothingOnTheTickThreadOrAnyWorker`
at 1 and 8 threads (1,000 measured ticks after 100 of warm-up, 0 bytes on the calling thread and 0 on every
worker), and
`ContentRefInStateTests.Advance_OfWorldsStockingOneOtherGood_DiffersInTheTrailAtTheStoreAndTheComponentThatHoldIt`
(a store column and an entity component each holding a reference: changing one reference in each changes the
hash of exactly those two stores at those ticks, and two runs that do not differ hash the same).

**The allocation test bites.** Adding `+ new long[1].Length` to the count the chunk job writes made it red at
both thread counts, and at 8 threads it reported bytes on the calling thread *and* on the workers; reverted
and green again. So the measurement covers real workers, not only the thread the test runs on.

### Decision: how a world and its systems get the content database (T2, 2026-12-14)
**Options:**
- *A `Defs` accessor on `SystemContext`, read per tick.* `SystemContext` is a `readonly struct` copied into
  every chunk a job runs (`src/Economicon.Sim/SystemContext.cs`), and it carries per-tick, per-system facts
  (tick, seed, system, jobs, chunk size). The database is a per-process fact, so it would ride in every copy
  for nothing, and a system would re-resolve the slots it starts from on every tick instead of once.
- *A copy of the defs per world.* What Bevy does today with assets: `Assets<T>` is a per-world resource, and
  its own design discussion records that assets must currently be **cloned** when they move between worlds,
  with handle-backed sharing proposed to fix exactly that. Eight worlds would hold eight copies of content
  nobody changes, and the count test would be eight times the defs.
- *The database handed to each module while it registers (`ModuleBuilder.Defs`), kept on `World.Defs`.* Unity
  DOTS treats content the same way: "Blob assets represent immutable binary data... Because blob assets are
  immutable, it means that you can access them safely in parallel", with no concurrency checks at all because
  read-only use is what they are for. It is also what this engine already does with a world's other
  collaborators a module needs (`Log`, `Metrics`, `Profiler` all reach systems through `ModuleBuilder`).
**Sources:** https://docs.rs/bevy_asset/ , https://github.com/bevyengine/bevy/discussions/18949 (assets are
cloned between worlds today; `Arc`-backed handles proposed), https://github.com/bevyengine/bevy/issues/11266 ,
https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/blob-assets-concept.html (all read this
session). Measurements: the eight-worlds count test, the two allocation measurements above, and the bench
numbers below.
**Chosen:** `ModuleBuilder.Defs`, kept on `World.Defs`.

What that means for each of the four questions T2 asks:

- *How a world builder, and a test that builds a world directly, is given a database.* `WorldBuilder` takes
  one through an optional `Defs` initializer; a host that loaded content sets it, and the roughly 38 places
  that build a world without content build unchanged (A1). A mod's module is handed the same database the
  base game's modules are, through the same property, so there is no path to content that only the base game
  has.
- *How a system in a world reads a def.* Its module keeps the database and resolves the slots it starts from
  inside `Register`, then the system reads `defs.Get<TDef>(slot)` or `defs.Get<TDef>(reference)`. Both are an
  array index behind a cast: no dictionary, no string, no allocation, and safe from several worlds' threads at
  once because nothing writes to the database after the load closed it.
- *What the state hash covers for a content reference.* A `ContentRef` is a dense slot in an 8-byte value, so
  a table-store column of `ContentRef` and a component holding one are hashed by the same bytes as any other
  column or component: the test above changes one reference in each and both stores' hashes change at that
  tick. Dense slots mean nothing outside a run, which is why the hash trail is only ever compared between runs
  of the same content; the string IDs travel in the ID table beside it.
- *What a world does when given no database.* It gets `DefDatabase.None()`, an empty database (A4): `Count` is
  0, every lookup by name fails and every slot read is refused. A module that needs content fails while it
  registers, with the def's name in the message, rather than reading nothing every tick.

**Speed, on this machine.** AMD Ryzen 9 9950X3D 16-Core Processor, x64, Windows, 16 logical processors, the
agent job pinned to processors 16-31. `econ bench engine --json`, Release, twice:

| | median | 99th percentile | max | bytes |
|---|---|---|---|---|
| `engine:core-load` run 1 | 1,987,700 ns | 2,305,400 ns | 2,455,400 ns | 0 |
| `engine:core-load` run 2 | 2,008,500 ns | 2,241,200 ns | 2,459,000 ns | 0 |
| stored baseline | 2,056,900 ns | 2,253,500 ns | 2,424,100 ns | 0 |
| budget (M1) | 4,000,000 ns | 6,900,000 ns | 13,900,000 ns | 0 |

`core-load` is inside its budget and on its baseline in both runs (median -3.4 % and -2.4 %, 99th percentile
+2.3 % and -0.5 %), with no hitch and nothing allocated: the field a world now carries costs it nothing per
tick.

Two plain runs of the whole suite disagreed about which *other* scenarios broke their budgets (run 1:
`hash-load`, `content-read`, `publish-load`; run 2: `content-read`, `publish-load`, `publish-load-no-view`,
`autosave-load`), which is contention on a shared PC rather than a change: the same build, minutes apart. So
the branch was judged against `main` the way the comparison is built for (`src/Economicon.Cli/BenchComparison.cs`:
both builds meet the same background load):

`econ bench engine --against main --json`, base commit `52b50e4`, 12 pairs of alternating passes in separate
processes, judged on the median pair ratio with a 5 % tolerance: **31 scenarios compared, 31 passed, 0
failed**, none outside the tolerance. `engine:core-load` is 1.0074 of `main` (interval 0.993 to 1.035; base
median 1,706,800 ns, head 1,719,500 ns), and the slowest scenario on this branch, `engine:rng-draws`, is
1.0305 (interval 1.011 to 1.070) - a scenario this task does not touch. Nothing allocated in any of the 31.
Under that load (24 full-suite passes back to back) individual runs on *both* builds break their own p99 and
maximum budgets, `core-load` included (one head run of twelve at 9,724,100 ns p99); the quiet runs in the
table above are what the budget is read from, and the pair ratios are what says the change costs nothing.

**A game repo still builds against this engine, unchanged.** In `../tradegame-game` on `main` with nothing
modified, `EngineRoot` pointed at this worktree: the gate is green (build 16.5 s, fast tests 6.8 s, guard scan
0.2 s, 23.7 s total) and `git status --short` is still empty afterwards. The override was confirmed to take
effect: `dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot` prints this worktree with the variable
set and the normal engine checkout without it. So the new world field is optional for a game that loads no
content yet (A1).

**Looked at through the CLI.** `econ run scenarios/core-load.json --json` passes with the new field in place:
exit 0, 200 ticks over 13 systems, no assertion failed and no error, and a replay written. `econ content
validate samples/SampleBasePack/pack --json` is still `"ok":true` with one pack and no fault. `econ content
ids` and `econ content def --id sample:group-001` over the same pack answer `"defsChecked":false` and "No def
'sample:group-001' is loaded: the defs of this set were not checked": the engine's own module catalog brings
no def types (T1), so the CLI reads no def of a game's pack yet. Seeing a world's content from the CLI is
T3's (a scenario naming its packs) and T9's (the state query over a loaded world); until then the eight-worlds
count test and the hash-trail test are what show the database inside a world.

**Owner files changed, with reasons.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: three members a host and a module need to reach content -
  `WorldBuilder.Defs` (get and init), `ModuleBuilder.Defs` and `World.Defs`.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `DefDatabase.None()`, the database a world runs on when
  its host loaded no content.
- No `.verified.*` golden and no committed hash trail moved: `git diff --name-only origin/main...HEAD` lists
  none, and the trail tests of worlds built without content still hash as before, because a world handed no
  database behaves exactly as it did (A1, A4).
- `benchmarks/baselines.jsonl` is untouched: nothing was re-recorded.

**Notes for review this task added.** The two `PublicAPI.Unshipped.txt` lines above. (The two renamed tests in
the notes are T1's and have their reason in T1's entry.) One existing test changed with it:
`DefDatabaseTests.Database_HasNoPublicMemberThatCouldChangeItAfterItIsBuilt` pins the list of what the
database offers, and the task adds `DefDatabase.None()` to it, so the list names it; the test's point - that
no public member can change a built database - is unchanged, since `None` is static and returns a new one.

**Follow-ups.** `StockModule` lives in the Sim tests and is the first module there that reads content; when
T3 gives a scenario its packs, the same module shape is what a scenario-driven world will want, so it may be
worth moving next to the sample pack rather than copying it.

## 2026-12-14 - T3: a scenario names the packs its world reads

A scenario file now names the content packs its world is built over, and `econ run` loads them through the
same public call a mod's pack goes through.

**What changed.**
- `ScenarioJson`/`ScenarioFile` gained `packs`, a list of pack paths, at scenario format version **3**. The
  reader accepts formats 2 and 3 (A2): `ScenarioFile.TheFormatOf` refuses anything outside that range and
  every such refusal names the range, so a file written for another engine says by itself what it would take
  to read it. A format-2 file carrying `packs` is refused, and so is an entry that names no pack.
- Each entry is resolved against the folder the scenario file itself is in, so a scenario and the packs
  beside it move together and the same file runs from any working directory.
- `ScenarioContent.LoadedFor` opens the packs with `PackSet.Open` and loads them with `ContentLoad.Of`
  (the public path, no base-only shortcut), and `ScenarioRun.Start` hands the resulting `DefDatabase` to
  `WorldBuilder.Defs`, so every module of the scenario and every system of the run reads the same database.
  A scenario naming no packs keeps `DefDatabase.None()` and runs exactly as before.
- A scenario whose packs do not load is refused with the faults themselves: `ScenarioContentException`
  carries them, `RunCommand` prints a bounded page of them (pack, file inside the pack, line) and exits with
  `ExitCode.ContentFaults` (1), the code `econ content validate` gives the same faults. With `--json` the
  refusal is a `RunRefusal` record that opens with `pass`, as `RunSummary` does.
- `ScenarioRun.cs` passed the guard's 400-line limit, so the start of a run (content, world, report files)
  moved into `ScenarioRun.Start.cs`, beside the existing `ScenarioRun.Hashes.cs`, `.Orders.cs` and `.Zones.cs`.
- `FaultListing.Of` now holds the paging loop `econ content` had inline, so the run refusal bounds its fault
  list exactly as that verb does.
- `docs/formats/scenario-file.md` documents `packs`, format 3, what a refusal leaves behind and the two new
  refusal reasons.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 96.5s** (build 58.6s, tests (fast) 34.0s,
guard scan 3.8s) on a PC also running another build. The whole CLI suite, run once in full:
**Failed 0, Passed 1211, Skipped 0** in 15 m 46 s. The tests that carry the task:
- `ScenarioPackTests.Run_WithAScenarioNamingAPack_ExitsZero_AndItsWorldReadsTheDefsOfThatPack` - a format-3
  scenario naming the sample pack, with a test module that registers its def types; the world's store holds
  the pack's def count (8) and the `Count` field of `sample:thing-002` (2), read from `builder.Defs` while
  the system registered. Catches a world built over an empty database when the scenario named packs.
- `ScenarioPackTests.Run_WithAScenarioOfTheFormatBefore_ExitsZero_AndItsWorldHoldsNoDefs` - the same
  scenario at format 2 with no `packs`: zeroes in the same store, so the old files keep working (A2).
- `ScenarioPackTests.Run_WithAScenarioNamingAPackThatIsNotThere_ExitsOne_AndSaysWhereItLookedForIt` and
  `...Run_WithAScenarioNamingAPackWithAFault_ExitsOne_AndNamesThePackTheFileAndTheLine` - exit 1 and the
  fault's pack, file and line. Catch a missing or faulty pack being swallowed or reported as a usage error.
- `ScenarioPackTests.Run_WithJsonOfAScenarioNamingAPackWithAFault_SaysWhatIsWrongFieldForField` - the new
  golden `RunRefusedJson.verified.txt`, field for field.
- `RunCommandTests` gained `Run_WithAFormatVersionOlderThanAnyThisEngineReads_ExitsTwo`,
  `Run_WithPacksInAFormatBeforeTheyExisted_ExitsTwo` and `Run_WithAPackEntryThatNamesNoPack_ExitsTwo`, and
  its existing format-refusal case moved from version 3 to version 4, since 3 is now a format this engine
  reads (the task changes that behavior).

**Looked at through the CLI.**
- `econ help --json` reports `{"name":"scenario file","formatVersion":3,"documented":"docs/formats/scenario-file.md"}`.
  The help answer is built from `ScenarioFile.Format` itself and `HelpCommandTests` compares against that
  constant, so there is no separate golden file to update (acceptance 2).
- `econ run` over a scenario naming a pack that is not there: exit **1** and
  `reading NoSuchPack/: pack-not-found: there is no folder and no archive at '...\samples\NoSuchPack' to read as a pack`.
- `econ run --json` over a scenario naming a pack holding `{ "id": "broken", `: exit **1** and
  `{"pass":false,"what":"content","message":"The packs the scenario names hold 1 fault, so no world was built.","faults":{"total":1,...,"shown":[{"stage":"reading","kind":"unclosed-object","pack":"broken","path":"pack.json","line":1,"column":1,...}]}}`.
- `econ run scenarios/diag-load.json --json` (format 2, names no pack): exit **0**, 10 ticks over 11 systems,
  no claim failed, report and replay written - unchanged by the task (acceptance 5). No committed hash trail
  or golden moved: `git diff --name-only origin/main...HEAD` lists only the new `RunRefusedJson.verified.txt`.
- A refused run leaves its run folder **empty** (no log, no report, no replay), which the format doc now says:
  the packs are loaded before anything of the run is written.
- `econ run` over a scenario naming the sample base pack with only the engine's own modules is refused with 8
  `unknown-def-type` faults, one per def, each naming the pack, file and line - the engine's modules register
  no def types (T1), so nothing says what fields those defs have. That is the intended answer (A5 below), and
  it is why the engine's own scenarios still name no pack: they will from T4, which gives the engine a def
  type and puts its world settings in the sample base pack.

**Notes for review this task added.** `tests/Economicon.Cli.Tests/RunRefusedJson.verified.txt`: a new golden,
not a changed one - it records what `econ run --json` prints when a scenario's packs hold a fault, and names
no path of the machine it ran on, so it reads the same everywhere. (The four other notes are T1's and T2's and
have their reasons in those entries.)

**Follow-ups.** Nothing in the repo reaches a pack archive (`.zip`) named by a scenario yet; `PackSet.Open`
takes one, and a test over one would cost a committed archive. A scenario's packs are not yet part of what a
replay records, so a replay of a run over packs trusts the packs beside it; that belongs with the content
fingerprint work, not here.

### Decision: how a scenario names its packs, and where load order comes from (T3, 2026-12-14)
**Options:**
- **Paths relative to the scenario file**, as build and package tools do. kustomize resolves every resource
  path relative to the directory holding the kustomization file; Cargo resolves a `path` dependency relative
  to the `Cargo.toml` it is written in. A scenario and the packs beside it then move together, and the same
  file runs from any working directory - which matters here because the engine publishes scenarios beside the
  binary and a mod ships its own in a folder of its own.
- **Paths relative to the working directory**: one less rule to explain, but a scenario that runs from the
  repo root stops running from anywhere else, and a mod's scenario could not name the mod's own pack at all.
- **Pack IDs plus a search path**, as Factorio resolves mods: the engine would have to be told where to look
  before it could read a scenario, and nothing in this engine owns a mod folder yet (M6).
- **Load order from the list**: rejected. `PackOrder.Of` already orders packs by their dependencies with an
  ordinal pack-ID tie-break, and takes a player order only when a player chose one. Letting the list order
  decide would make moving a line in a file silently change which pack's content wins.

**Sources:** kustomize resource paths, https://kubectl.docs.kubernetes.io/references/kustomize/kustomization/resource/
("File paths should be specified _relative_ to the directory holding the kustomization file"); Cargo path
dependencies, https://doc.rust-lang.org/cargo/reference/specifying-dependencies.html (a `path` dependency is
"relative to the `Cargo.toml` file it's written in"); Factorio mod structure,
https://lua-api.factorio.com/latest/auxiliary/mod-structure.html (mods are folders or zips found by the game,
identified by their own ID, with load order from `dependencies` - nothing about the order a list names them
in). In this repo: `src/Economicon.Content/PackOrder.cs:53-84` (dependency order, ID tie-break, player order
only when given) and `src/Economicon.Content/PackSet.cs:63-90`.

**Chosen:** `packs`, a list of paths to pack folders or archives, each resolved against the folder the
scenario file is in, at scenario format version 3, with load order left to `PackOrder` and no player order
handed in. The engine's own scenarios stay at format 2 and name no pack for now, because the engine's modules
register no def types; T4 is where a shipped scenario first names the sample base pack.

## 2026-12-14 - T4: the engine's own numbers for a world are a def of the base pack

The six numbers a world is built on - how wide a chunk of parallel work is, how often a store is hashed, and
how large its command, payload-byte and event rings are - are now a def type the engine brings and a pack
writes the values of. A world built over content runs on the pack's numbers; the sample data mod patches one
of them and the world runs on the patched value, with neither the host nor the engine knowing the mod is
there.

**What changed.**
- `WorldSettingsDef` (in `Economicon.Content`) holds `chunkSize`, `storeHashInterval`, `commandCapacity`,
  `commandPayloadByteCapacity`, `commandPayloadByteLimit` and `eventCapacity`, every field `required` so a
  pack that writes the def writes all of it and no field has two possible sources. Every field is `long`
  because a def file cannot hold an `int` (`DefTypeRegistry.Add` rejects the type); the int range is checked
  at the content boundary, not on any read path.
- `WorldSettingsModule` (in `Economicon.Sim`) registers the type as `engine:world-settings` under the
  reserved `engine` pack ID, through `IModule.RegisterDefTypes` - the same call a mod's module uses. It is in
  `ModuleCatalog.OfTheEngine`, so every `econ` verb and every scenario that names the engine's modules can
  bind the def.
- `WorldBuilder.Defs`'s init accessor finds the def once with the new `DefDatabase.TheOnly<TDef>()` and keeps
  it; the six settings properties return the def's value when one was found and the host's number when none
  was. The range check runs there too, so a def naming a chunk size of 0 is refused when the content is
  handed in, naming the field and saying the loaded content named it.
- `DefDatabase.TheOnly<TDef>()` scans the slots in load order and returns the single def of that type, null
  when there is none, and refuses a second one naming both by `pack:name` - "patch the one the base pack
  declares instead of adding another". T5 needs the same lookup for the tunable defaults.
- `samples/SampleBasePack/pack/defs/world.json` writes `sample:world` with all six values;
  `samples/SampleDataMod/pack/defs/changes.json` patches its `chunkSize` to 128 and leaves the rest.
- `OnePlayerSession.Over` takes the world's command payload byte limit and `PlayedWorld.Of` passes it, so a
  session's command log is sized for the world the content built and not for the builder's default.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 42.1s** (build 12.5s, tests (fast) 25.5s,
guard scan 4.1s), after three red rounds whose causes are below. The tests that carry the task:
- `WorldSettingsContentTests.Builder_HandedTheSampleBasePack_ReadsEverySettingTheDefWritesAndNotTheOnesItsHostNamed`
  and `...Build_AWorldHandedTheSampleBasePack_CarriesThePacksChunkSizeAndHashInterval` - the pack's 64/3 and
  not the host's 16/1, so a world over content runs on the pack and never on the builder's constants.
- `WorldSettingsContentTests.Build_AWorldHandedNoDefs_KeepsEverySettingItsHostNamed` - the fallback.
- `WorldSettingsContentTests.Build_AWorldWhoseContentNamesAChunkSizeOfNone_IsRefusedSayingContentNamedIt` and
  `...Builder_HandedContentHoldingTwoWorldSettingsDefs_IsRefusedNamingBoth` - the two refusals.
- `SampleDataModWorldSettingsTests.Build_AWorldHandedTheBasePackAndThenTheMod_RunsOnTheChunkSizeTheModPatchedIn`
  - base pack plus data mod gives 128. Its pair, the base pack alone giving 64, is the second test above; the
  two cannot sit in one file because `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne`
  allows only a file named for the mod to name it.
- `RunCommandTests.Run_WithAWorldSettingOnlyContentNames_ExitsTwo` - a scenario writing `chunkSize` in its
  settings block is refused by name. This is the one-source proof: `ScenarioSettingsJson` carries
  `[JsonUnmappedMemberHandling(Disallow)]` and has no field for any of the six, so no scenario can set one.
- `SampleDataModDefPrintTests.ContentDef_TheWorldSettingsTheDataModPatched_PrintsEachFieldWhereItsValueCameFrom`
  - six cases: `chunkSize` 128 from `sample.mod`, `defs/changes.json`, line 60, and the five the mod left
  alone from `sample`, `defs/world.json`, lines 10-14.
- `SimStaticStateTests` still finds no static field that could change in `Economicon.Sim.dll`.

**What I looked at, not only the tests.** `econ content validate` over the two sample packs, through the
catalog that has the sample pack's own module as well as the engine's (`SampleDataModValidateTests`), exits 0
and reports:

```
{"ok":true,"gameVersion":null,"gameVersionsChecked":false,"defsChecked":true,"packs":{"total":2,"skipped":0,
"limit":50,"shown":[{"id":"sample","version":"1.0.0","dependencies":[],"reason":"id-tie-break","follows":null,
"carriesCode":false},{"id":"sample.mod","version":"1.0.0","dependencies":[{"id":"sample","versions":null}],
"reason":"follows-dependency","follows":"sample","carriesCode":false}]},"errors":{"total":0,"skipped":0,
"limit":50,"shown":[]}}
```

Run through the shipped binary instead -
`dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json`
- it exits 0 but reports `"ok":false` with 13 `unknown-def-type` errors, every one for `sample:thing` or
`sample:group`: those types come from the sample pack's own module, which the engine does not ship and which
only a scenario or a test naming it can supply (A5, T3). **No error names `engine:world-settings`** - the
engine's own def type binds through the shipped catalog, which is the thing this task adds. And
`econ content def sample:world --json` over the two packs prints each field with the pack, file and line its
value came from, which is how an agent or a modder sees that a world's chunk size really came from the mod.
No `.verified.*` golden covers `content validate` output (those tests parse the JSON), so there was no golden
to update for it.

**No committed hash trail moved.** `git diff --stat main -- scenarios/` is empty and the only changed
`.verified.*` file on the branch is T3's `RunRefusedJson.verified.txt`: the engine's shipped scenarios name no
pack, so none of them reads a world-settings def and none of their hashes could change.

**Three red rounds and what they were.** (1) ~15 CLI tests faulted with `unknown-def-type: engine:world-settings`
- every catalog that binds defs needs the module, so it went into `ModuleCatalog.OfTheEngine` and the twelve
CLI test catalogs; three CLI tests had been using `OfTheEngine` as their "no module brings a def type"
fixture and now needed a catalog of their own. (2) `SimStaticStateTests` found the generated
`JsonSerializerContext`'s static fields and the module's `static readonly DefType` in `Economicon.Sim.dll` -
fixed by the placement decision below and by making `DefType` a property. (3) `SamplePackNamesTests` caught
`tests/Economicon.Sim.Tests/SampleContent.cs` naming `SampleDataMod` - the mod's folder and the test over it
moved to `SampleDataModWorldSettingsTests.cs`, and `SampleContent.Of(params string[] folders)` stayed generic.

**Notes for review this task added.** Two renamed CLI tests,
`ContentRules_WithNoDefTypesHandedIn_SaysTheDefsWereNotCheckedAndListsNoRule` and
`ContentValidate_WithNoDefTypesHandedIn_ExitsZero_AndSaysTheDefsWereNotChecked`: the engine's catalog now
brings a def type, so "no def types handed in" no longer describes what they set up - they are
`..._WithNoModuleBringingDefTypes_...` and assert the same behavior over a catalog of one module that
registers nothing. `src/Economicon.Content/PublicAPI.Unshipped.txt`: `WorldSettingsDef` and
`DefDatabase.TheOnly`. `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `WorldSettingsModule`, and its `DefType`
became a get-only property. (`RunRefusedJson.verified.txt` is T3's note, with its reason in that entry.)

**Departure from what T3's entry said.** T3 wrote that the engine's own scenarios would name the sample base
pack from T4. They do not, and should not: the engine ships no content pack at all (`engine` is a reserved
pack ID with no files of its own), and the sample packs are test fixtures that are not published beside the
engine's scenarios. A shipped scenario naming one would tie the engine's own runs to a fixture and move their
hash trails for no gain. A game's scenarios name the game's base pack; the engine's name none, and the
builder's numbers stand for them.

**Follow-ups.** A game's base pack is expected to write the world-settings def, but nothing yet tells a game
maker that the engine's numbers stand when it does not - that belongs with the pack-authoring documentation,
not here. `checkpointInterval`, `hashTickCapacity` and `timedTickCapacity` stay the host's and are not defs
(see the decision below); if a game ever wants them in content, they would follow the same shape.

### Decision: which world numbers become defs, where the def type lives, and what a world does without one (T4, 2026-12-14)
**Options:**
- **Which numbers.** All nine of the builder's settings, or only the ones that describe the world itself.
  Chosen: six. `checkpointInterval` is how often *a run* writes a checkpoint, and `hashTickCapacity` and
  `timedTickCapacity` size the buffers *a host reads back* (`ScenarioRun` pins both to 1) - all three are
  properties of the program driving the world, not of the world, and a mod has no business setting how often
  the host you are running under saves. Putting them in content would also give each of them two sources,
  which is exactly what the goal forbids. The six that stayed all describe the world's own shape and cost.
- **Where the def type lives.** Beside the world in `Economicon.Sim`, or beside the registry that reads it in
  `Economicon.Content`. The record and its compiler-written metadata are in Content: `[JsonSerializable]`
  emits a `JsonSerializerContext` as static fields, and `Economicon.Sim.dll` must hold no static field that
  could change (`SimStaticStateTests`, the determinism rule). The module stays in Sim, where the world is,
  with `DefType` a property and not a `static readonly` field for the same reason. Rejected: registering the
  type from `samples/SampleBasePack`'s own module, which would make the engine's own def type arrive through
  a pack and register twice whenever both modules load; and relaxing the static-state test, which is the
  owner's call and would cost the guarantee the whole simulation tier rests on.
- **What a world does when no loaded pack writes the def.** Refuse the build, or keep the numbers the host
  named. Chosen: the host's numbers stand. Every world the engine's own scenarios, benchmarks and ~38
  existing `new WorldBuilder` sites build loads no content at all, and a world that cannot be built without a
  pack would make the engine unusable without one. For a mod this is the better answer too: it patches the
  def its game's base pack ships, and where a game ships none, the engine's numbers are what it is patching
  away from. Refusing would also mean the engine could not run its own scenarios, which is where the
  departure above comes from.
- **How the def reaches the world.** Look it up on each read, or resolve it once. Resolved once, in the
  `Defs` init accessor: one O(slot count) scan in load order per builder, at the moment the host hands the
  content in, and nothing on any read path. A per-read lookup would put a database scan behind
  `world.ChunkSize`, which the tick loop reads.
- **Finding the def among many.** A new `DefDatabase.TheOnly<TDef>()` rather than a first-wins scan. A first
  wins would silently ignore a second pack's def; `TheOnly` names both and says to patch instead. This is the
  bug the second refusal test catches: a world reading the engine's settings off the first pack that wrote
  them would load a mod's patch, resolve it, and then build from somebody else's def.

**Sources:** in this repo, `src/Economicon.Content/DefTypeRegistry.cs` (the field types a def may hold - no
`int`), `src/Economicon.Testing/StaticState.cs` and `tests/Economicon.Sim.Tests/SimStaticStateTests.cs` (what
the simulation assembly may hold), `src/Economicon.Cli/ScenarioSettingsJson.cs` (the scenario's settings
block, `JsonUnmappedMemberHandling.Disallow`, no world-setting field), `src/Economicon.Sim/ScenarioRun.cs`
(hash and timed tick capacities pinned to 1), and `src/Economicon.Content/PackOrder.cs` (the load order a
patch and the def it patches are resolved in). The measurements are the tests named above; nothing here
needed a benchmark, as the resolve happens once per builder and the read path is unchanged.

**Chosen:** six settings as one `engine:world-settings` def, the record in `Economicon.Content` and the module
in `Economicon.Sim`, resolved once when the content is handed to the builder, with the host's numbers standing
when no pack wrote the def and a refusal naming the field when a pack wrote one no world can hold.

## 2026-12-14 - T5: a registered tunable starts at the value the loaded packs give it

A module still writes the range and a starting number for every tunable it registers in its own code, but
where a loaded pack gives that tunable a value, the pack's value is what the world starts at. The sample base
pack sets the engine's one tunable - how many rows one autosave load step fills - to 11 where the module's
own code says 7, and the sample data mod patches it to 23; a world built from the base pack alone starts at
11, one built from both starts at 23, and nothing in the module or the host knows the pack is there.

**What changed.**
- Two def types rather than one: `TunableDefaultWholeDef` (`engine:tunable-default-whole`) holds a
  `required string Tunable` and a `required long Value`, `TunableDefaultFixedDef`
  (`engine:tunable-default-fixed`) the same with a `required Fixed64 Value`. Both records live in
  `Economicon.Content` beside `WorldSettingsDef` and for the same reason (the `[JsonSerializable]` context is
  static fields, which `Economicon.Sim` may not hold); `EngineDefsModule` registers both through
  `IModule.RegisterDefTypes`, the call a mod's module makes.
- `TunableDefaults` (in `Economicon.Sim`) reads every def of both types once when a world is built and keys
  them by tunable ID. It refuses, naming the def a modder has to fix: text that is not a `pack:name`, and two
  defs giving one tunable a default (naming both in ID order, so the message does not depend on which was read
  first, and saying to patch or replace rather than add a second).
- `WorldTunables.Add<T>` applies the pack's value *before* it makes the slot, so a module that reads its own
  `Tunable<T>.Default` while registering - as `AutosaveLoadModule` does to fill its grid - reads the content's
  value too. A default means one thing wherever it is read. A pack value of the wrong kind, or outside the
  range the module registered, is refused naming the tunable, the def and the range; the module's own
  out-of-range default keeps the message it always had.
- `WorldBuilder.Build()` makes the `TunableDefaults` from the builder's database, so a faulty def surfaces as
  a `WorldLoadException` from the build and not from handing the content in.
- `samples/SampleBasePack/pack/defs/world.json` declares `sample:autosave-fill-step-default` giving
  `engine:autosave-fill-step` the value 11; `samples/SampleDataMod/pack/defs/changes.json` patches it to 23.
  `SampleContent.Defs` went from 9 to 10.

**Evidence.**
- `tests/Economicon.Sim.Tests/TunableDefaultContentTests.cs`, eight tests over a temp-folder pack:
  `Build_AWorldWhosePackGivesAWholeTunablesDefault_StartsItAtThePacksValueAndNotTheModulesOwn` (criterion 2,
  and it asserts the module saw the pack's value through `Tunable<T>.Default` too),
  `Build_AWorldWhosePackGivesAFixedTunablesDefault_StartsItAtThePacksValue`,
  `Build_AWorldWhosePackGivesNoDefaultForATunable_StartsItAtTheValueItsModuleRegistered`,
  `Build_APackDefaultOutsideTheTunablesRange_IsRefusedNamingTheTunableAndTheDef` (criterion 3),
  `Build_APackDefaultOfTheWrongKindOfValue_IsRefusedNamingTheTunableAndTheDef`,
  `Build_TwoDefsGivingOneTunableADefault_IsRefusedNamingBoth`,
  `Build_APackDefaultNamingSomethingThatIsNotAnId_IsRefusedNamingTheDef`,
  `Build_APackDefaultForATunableNoModuleRegistered_BuildsTheWorldAnyway`.
- Criterion 4 is `SampleTunableDefaultTests.Build_AWorldHandedTheSampleBasePack_StartsTheFillStepAtThePacksValue`
  (11, from the base pack alone) and
  `SampleDataModTunableDefaultTests.Build_AWorldHandedTheBasePackAndThenTheMod_StartsTheFillStepAtTheValueTheModPatchedIn`
  (23). Both build a real world through `WorldHost` over the committed sample packs.
- `tests/Economicon.Content.Tests/DefDatabaseTests.cs` covers the new `DefDatabase.AllOf<TDef>()`.
- `dotnet test tests/Economicon.Sim.Tests`: `Failed: 0, Passed: 864, Total: 864, Duration: 2 m 12 s` - nothing
  else in the simulation tier noticed the fill step moving from 7 to 11.

**What I looked at, not only the tests (criterion 5).** `econ content def --id sample:autosave-fill-step-default
<base pack> <mod pack> --json`, run through `Program.Run` with the engine catalog plus the sample module (the
`econ` binary alone cannot bind the sample pack's own `sample:thing` and `sample:group` types until the mod
loader exists, which is the same limit the stage-(b) CLI tests work around):

```json
{"ok":true,"defsChecked":true,"def":{"type":"engine:tunable-default-whole","id":"sample:autosave-fill-step-default",
"slot":0,"pack":"sample","file":"defs/world.json","line":16,"fields":{"total":2,"skipped":0,"limit":50,"shown":[
{"path":"tunable","kind":"text","value":"engine:autosave-fill-step","pack":"sample","file":"defs/world.json","line":23},
{"path":"value","kind":"whole","value":"23","pack":"sample.mod","file":"defs/changes.json","line":68}]}},
"errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}
```

The patched value is there with the pack, file and line it came from - a modder can see that his patch landed
without building a world. `econ content validate` over the same two packs exits 0 with
`"errors":{"total":0,...}` and both packs in load order (`sample`, then `sample.mod` by
`follows-dependency`). Both are asserted by
`SampleDataModValidateTests.ContentDef_TheTunableDefaultTheModPatched_PrintsTheModsValueAndNamesTheModAsWhereItCameFrom`
and the validate test beside it.

**Departure from criterion 5 as written.** It asks for `econ content validate` to list the defs and for "its
`.verified.*` golden" to be updated. `content validate` has no per-def listing - `ContentReport` carries the
packs, the counts and the faults, and nothing per def - so the listing part is `econ content def --id`, which
prints a def's fields with the pack, file and line each value came from; that is what is quoted above. And no
`.verified.*` golden exists for any `econ content` verb (the CLI's goldens cover `run` and the refusal JSON),
so there was none to update. The criterion's intent - the patched value visible from the CLI - is met and
tested.

**Tests the new def in the base pack made stale.** Six tests pinned what the sample packs hold, so adding a
tenth def to the base pack moved their expected counts, names and dense IDs: `SampleBasePackTests` (9 -> 10
defs), `SampleDataModTests.WhatTheSetLeaves` and the database test that reads it (the new def in declaration
order, after `sample:world`), `ScenarioPackTests.DefsOfTheSamplePack`, and the three `ContentIdsCommandTests`
(11 entries, the new def first by ID, so the page after the first and the widget's dense ID moved by one).
Every one of them is the same assertion about new content, not a loosened one - the task changes what the
sample pack contains, which is what these tests record.

**Notes for review added by this task.** `src/Economicon.Sim/PublicAPI.Unshipped.txt` gains
`EngineDefsModule.TunableDefaultWholeType` and `.TunableDefaultFixedType`: the two def type IDs are public
because a game or a mod's module needs to name the def type it is writing defs of, exactly as
`WorldSettingsType` already is.

**Follow-ups (not tasks).**
- A `Fixed64` default outside its range prints the raw step in the refusal (`4294967296` for 1.0), which a
  modder cannot read. `Fixed64` has no `ToString`, and the module-default message this one mirrors has the
  same shape, so both want one fix together once `Fixed64` can print itself.
- `tests/Economicon.Render.Tests/TextureUploadTests.cs` `Upload_AtTheSmallestPerFrameShare_...` took 3.1 s in
  one fast run on this busy PC and failed the 3 s fast-tier limit; it runs in 67 ms on its own and has nothing
  to do with content. Timing noise, but it is the second-slowest fast test and a candidate for a smaller
  texture.
- Two fast tests failed the 3 s fast-tier limit on separate runs in this session while the gate ran four
  projects at once on this busy PC, each an order of magnitude under the limit on its own:
  `TextureUploadTests.Upload_AtTheSmallestPerFrameShare_...` at 3.1 s against 67 ms, and
  `tests/Economicon.Cli.WithoutSdl.Tests/WithoutSdlTests.cs`
  `Verb_ThatDrawsNothing_RunsWithSdlUnloadable("rules","samples")` at 3.2 s against 306 ms. Both passed on
  a rerun. Neither is slow; what is brittle is measuring a per-test wall clock while the rest of the suite
  competes for the same cores. Worth a look at how the limit is measured rather than at either test.

### Decision: what def holds a tunable's default, when a pack's value is applied, and what a world does without one (T5, 2026-12-14)
**Options:**
- **One def type or one per kind of value.** One `engine:tunable-default` with an optional whole value and an
  optional `Fixed64` one, or a typed def type per kind. One def type is impossible here: a nullable value type
  is not a field a def can hold. Registering a probe def type with `long?` and `Fixed64?` fields was refused
  with "ProbeDef has a field 'whole' of type System.Nullable`1[System.Int64], which a def file cannot hold".
  The remaining single-type shapes are worse: one `Fixed64` field for both kinds caps a whole tunable at 2^31
  (Q32.32 keeps 32 integer bits), and one `long` field holding either a count or a raw step gives the same
  field two meanings a modder cannot see. Chosen: two typed def types, the kind of value being the def type.
- **One def per tunable or one def listing many.** `MergedFields` merges a record that both trees wrote field
  by field, but **replaces a list whole** (`src/Economicon.Content/MergedFields.cs:16,107`). A def holding a
  list of tunable defaults would mean a mod patching one number has to restate every other pack's numbers, and
  silently drops any it does not know about. Chosen: one def per tunable, so a patch reaches exactly the
  number it names.
- **Where the pack's value is applied.** Between the last module registering and the store being built (walk
  the slots and overwrite the defaults), or inside `WorldTunables.Add<T>` as each tunable is registered.
  Chosen: inside `Add`. `AutosaveLoadModule.Register` reads `FillStep.Default` while it registers, to fill its
  grid; applying the content later would leave a window where `Tunable<T>.Default` means the module's number
  and the store means the pack's, so the same tunable would have two values in one build. A module reading its
  own default is the normal case, not an edge: the whole point of a default is that it is what the world runs
  on until a command changes it.
- **What a world does when no loaded pack gives a registered tunable's default.** Refuse the build, or keep
  the module's registered number. Chosen: the module's number stands, for the same reason as the world
  settings in T4 - every world the engine's own scenarios and tests build loads no content at all, and the
  engine has to run without a pack. For a modder it is also the better answer: he patches the def his game's
  base pack ships, and where a game ships none, the module's number is what he is patching away from. A mod
  that wants a tunable it has no def for adds one, through the same add/patch/replace path as any def.
- **A default for a tunable no loaded module registered.** Refused, or ignored. Chosen: ignored (assumption
  A8). A pack that supports several games or several module sets legitimately carries defaults for tunables
  this run has no module for, and the def is still visible from `econ content def`, so nothing is hidden.

**Sources:**
- Experiment, this session: a throwaway def type with `long?` and `Fixed64?` fields, registered as
  `probe:tunable-default`, was refused with `The def type 'probe:tunable-default' cannot be loaded: ProbeDef
  has a field 'whole' of type System.Nullable`1[System.Int64], which a def file cannot hold. A field holds a
  whole number, a Fixed64, true or false, text, a reference of the form 'pack:name', a rule, a modifier, an
  effect, a list of those, or a nested record of those.` The probe files were deleted afterwards.
- Prior art: https://wiki.factorio.com/Tutorial:Mod_settings (read this session, last edited 3 September 2025)
  - "There are five types of mod settings: bool-setting, int-setting, double-setting, string-setting,
  color-setting". Each is its own prototype with its own typed mandatory `default_value`, and
  `minimum_value`/`maximum_value` exist only on the two numeric ones. A long-lived, heavily modded game types
  a setting by its prototype rather than by an optional field, which is the shape chosen here.
- Code read in this repo: `src/Economicon.Content/MergedFields.cs:16,107` (a list is replaced whole),
  `src/Economicon.Content/DefTypeRegistry.cs` (the field types a def may hold), `src/Economicon.Sim/Fixed64.cs`
  (Q32.32: 32 integer bits), `src/Economicon.Sim/AutosaveLoadModule.cs` (reads `FillStep.Default` during
  `Register`), `src/Economicon.Sim/WorldTunables.cs` (the range check at registration).
- `grep -rn "AddTunable" src/ samples/`: the engine and the samples register exactly one tunable,
  `engine:autosave-fill-step` (whole, 1 to 1,000,000, default 7), so "every registered tunable" in the
  criterion is that one. The `Fixed64` side is proven by the test module's `b:share` instead.

**Chosen:** one def per tunable, in two typed def types (`engine:tunable-default-whole` and
`engine:tunable-default-fixed`) declared by `EngineDefsModule`, read once per build and applied inside
`WorldTunables.Add<T>` before the slot is made, with the module's registered number standing where no pack
gives one, a refusal naming the tunable and the def where a pack's value is the wrong kind or out of range,
and a default for an unregistered tunable ignored.

## 2026-12-14 - T6: a running world shows every change the sample data mod makes

**What changed.** A world built from the sample base pack with the sample data mod loaded after it is now read
from inside the world by a system, so each of the mod's four kinds of change (add, replace, patch, remove) and
the inheritance of a patched parent are observed where a game would see them, not only in the loader's output.
One production change went with it: a `missing-reference` fault now names the def that holds the dangling
reference.

- `tests/Economicon.Sim.Tests/StocktakeModule.cs` (new): a test module that takes stock of a list of def IDs
  handed to it by its caller. It adds one table store `stocktake:things`, one row per ID, with four columns -
  `present` (0/1), `count` (whole), `rate` (`Fixed64`) and `note` (0/1 for whether the def carries note text) -
  and one Update system `stocktake:taking` that writes them every tick. The module resolves every slot once in
  the system's constructor, at registration (`int[] _slots`, `-1` where the def is absent), and the per-tick
  body only reads `defs.Get<ThingDef>(slot)` and writes the store, so it allocates nothing per tick. The module
  names no mod and no specific def: the IDs come in through its constructor, which is what keeps the base-pack
  naming rule (criterion 4) intact.
- `tests/Economicon.Sim.Tests/SampleDataModStocktakeTests.cs` (new): six tests over one world built from both
  packs. `tests/Economicon.Sim.Tests/SampleStocktakeTests.cs` (new): two tests over a world of the base pack
  alone, so the same reader proves what the pack says before the mod touches it.
- `tests/Economicon.Cli.Tests/SampleDataModScenarioTests.cs` (new) and the third column added to
  `tests/Economicon.Cli.Tests/ShelfModule.cs`: the same observation through the real `econ run` path, as a
  scenario whose assertions read the patched def's number out of a world the CLI built.
- `src/Economicon.Content/DefReferences.cs`: the `missing-reference` message now reads
  `'sample:thing-001' refers to 'sample:thing-002' in its field 'needs', and the pack 'cutter' removed it.`
  (it named only the field before). See assumption A9.
- `tests/Economicon.Cli.Tests/ScenarioPackTests.cs`: criterion 3's test - a scenario naming a pack that removes
  a def another def still refers to exits 1, names pack, file and the referring def, prints nothing on stdout,
  and leaves no file written anywhere under the runs folder (so no world was built).

**What the system reads and how the test sees it** (criterion 5, for the state-query task, T9). The store
`stocktake:things` holds one row per def ID in the order the module was given them; column 0 `present`,
column 1 `count`, column 2 `rate`, column 3 `note`. The def IDs the mod tests ask about, and what each one
proves:

| Def | What it proves | In the world |
|-----|----------------|--------------|
| `sample.mod:thing-added` | the mod's added def is there | present 1, count 2, rate 1.25 |
| `sample:thing-swap` | a replaced def has only the replacement's fields | count 5, rate 1.75, note absent |
| `sample:thing-001` | a patched def has the patched field and keeps its others | count 9 (patched), rate 0.5 (pack's) |
| `sample:thing-spare` | a removed def is gone | present 0 |
| `sample:thing-parent` | the patched parent itself | rate 3.5 |
| `sample:thing-heir` | a child inherits the patch it does not override | rate 3.5 |
| `sample:thing-own` | a child that sets the field keeps its own | rate 2.5 |

T9 can print exactly these seven defs through the query path by `pack:name` and compare the same numbers; the
world the tests build is `SampleContent.Of(BasePack.Folder, SampleDataMod folder)`, and the pack-alone values
for the first comparison are in `SampleStocktakeTests`.

**Evidence.**
- `scripts/check.ps1` green twice while building: `[ok] build 20.2s`, `[ok] tests (fast) 20.9s`,
  `[ok] guard scan 3.7s` -> GREEN in 44.8s after the reference-message change, and `[ok] build 25.1s`,
  `[ok] tests (fast) 20.4s`, `[ok] guard scan 2.9s` -> GREEN in 48.3s after the scenario tests.
- Red before green, criteria 1 and 2: with the world built from the base pack alone, the eight stocktake tests
  were Failed 5, Passed 3 - the parent's rate read 0.75 instead of 3.5, the replaced def's count 3 instead of
  5 and its rate 1.5 instead of 1.75, and its note was still there. Green with the mod loaded: Passed 8 in
  20 ms.
- Red before green, criterion 3: `Run_WithAScenarioNamingAPackThatRemovesADefStillReferredTo_NamesTheReferringDef_AndBuildsNoWorld`
  failed on the referring def alone (the pack, the file, the empty stdout and the no-files-written assertions
  already held), then passed in 189 ms after the message change.
- The two scenario tests discriminate: swapping the expected `9` and `1` makes both fail
  (`Expected: (0, <string.Empty>) But was: (1, <string.Empty>)`), so they really read the mod's patch and the
  pack's own number and not a constant.
- Key tests: `SampleDataModStocktakeTests.TakingStock_*` (six), `SampleStocktakeTests.TakingStock_*` (two),
  `SampleDataModScenarioTests.Run_WithAScenarioNamingThePackAndTheModAfterIt_*` and
  `Run_WithAScenarioNamingThePackAlone_*`, `ScenarioPackTests.Run_WithAScenarioNamingAPackThatRemovesADefStillReferredTo_*`.

**Criterion 4, the naming grep.** `git grep -il -e "SampleDataMod" -e "sample\.mod" -- src samples/SampleBasePack tests`:

```
tests/Economicon.Cli.Tests/SampleDataModDefPrintTests.cs
tests/Economicon.Cli.Tests/SampleDataModScenarioTests.cs
tests/Economicon.Cli.Tests/SampleDataModValidateTests.cs
tests/Economicon.Content.Tests/SampleDataModDatabaseTests.cs
tests/Economicon.Content.Tests/SampleDataModTests.cs
tests/Economicon.Sim.Tests/SampleDataModStocktakeTests.cs
tests/Economicon.Sim.Tests/SampleDataModTunableDefaultTests.cs
tests/Economicon.Sim.Tests/SampleDataModWorldSettingsTests.cs
```

Every hit is a test file about the mod, named after it. No engine file under `src`, no base-pack file under
`samples/SampleBasePack` and no shared test helper (`StocktakeModule`, `ShelfModule`, `SampleContent`,
`PackFolder`, `BasePack`) names the mod: the mod's folder reaches them only as a string the caller passes in.

**What was looked at, not only the tests.**
- The refusal through the real CLI path, `econ run` over a scenario naming the base pack and a pack that
  removes `sample:thing-002`:

```
Cannot run '...scenario-0.json': the packs it names hold 3 faults, so no world was built.
  references sample/defs/groups.json:8:37: missing-reference: 'sample:group-001' refers to 'sample:thing-002' in its field 'members[1]', and the pack 'cutter' removed it.
  references sample/defs/things.json:12:14: missing-reference: 'sample:thing-001' refers to 'sample:thing-002' in its field 'needs', and the pack 'cutter' removed it.
  references sample/defs/things.json:20:25: missing-reference: 'sample:thing-001' refers to 'sample:thing-002' in its field 'source.from', and the pack 'cutter' removed it.
```

- The passing run through `econ run --json` over the scenario naming the pack and the mod after it, whose two
  assertions read the mod's patched number out of the built world:

```json
{"scenario":"test:shelf","pass":true,"runId":"20261214-180000-c79ca7","ticksRun":2,"ticks":2,"systems":2,"assertions":{"total":2,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},"commands":{"submitted":0,"applied":0,"rejected":0}}
```

Both were read by running `Program.Run` in-process with the sample module in the catalogue, as T3 and T4 did.
The shipped `econ` binary still cannot load the sample packs at all - `econ content ids samples/SampleBasePack/pack`
answers with 13 `unknown-def-type` faults for `sample:thing` and `sample:group`, because `ModuleCatalog.OfTheEngine`
carries no `SampleModule`. That is the limit recorded under T3/A5, unchanged by this task.

**Notes for review.** This change added none: the fast check lists the same five notes it listed before it (the
two `ContentRules_/ContentValidate_WithNoDefTypesHandedIn_` tests removed in T1, the two
`PublicAPI.Unshipped.txt` files and `RunRefusedJson.verified.txt`), all with reasons in the T1-T3 entries.

**Follow-ups.**
- `StocktakeModule.RowOf` is a linear scan over the IDs it was asked about (seven, at registration and per
  tick). At this size it is the cheapest thing that works; a world asking about thousands of defs would want
  the slot array keyed differently. Nothing in the repo reaches that.
- The sample packs still cannot be loaded by the shipped `econ` binary (T3/A5). A sample module in the CLI's
  catalogue, or a `--module` flag, would let an agent read the mod's effect from a shell instead of a test
  host. Out of this goal's scope.

## 2026-12-14, T7: a mod reaches def types, world defs and tunable defaults through the public API alone

**What changed.** The stand-in mod now has a module that lives in a world, not only a def type that loads:
`testmods/TestMod/CatalogueModule.cs` registers a table store (`testmod:listing`, one row per widget the mod's
pack declares), a tunable (`testmod:batches-ordered`, its own default 3) and a system (`testmod:cataloguing`)
that writes three numbers per widget each tick: the widget's own `Batch`, the `Count` of the base pack's
`ThingDef` its `MadeIn` reference names, and what the tunable is set to. Slots are resolved once while the
world is built, as `ShelfModule` does, so a tick asks the database for nothing.
`testmods/TestMod/WidgetPack.cs` gained `FirstWidget` and `SecondWidget`, the two IDs the mod's own content
has. `testmods/TestMod/TestMod.csproj` references `samples/SampleBasePack` (see A10), and the two reference
pins in `tests/Economicon.Cli.Tests/TestModTests.cs` list it; they still pin that no fourth *engine* assembly
appears, which is the guardrail they were written for.

**Which criteria this task had to add.** 1 and 4 were already met by `TestModDefsTests` from T1
(`Load_ThePacksDefOfTheModsOwnType_HasTheValueItsFileWroteForEveryFieldKind`,
`...HasThePackFileAndLineOfEveryValueWrittenForIt`, `ContentValidate_...`, and the ten-case `EveryDefFault`
parity table, which reports a fault in a mod's def with pack, file and line exactly as an engine type's).
2, 3 and 5 are what this task built.

**Evidence.** Fast check GREEN in 34.3s (`[ok] build 11.0s`, `[ok] tests (fast) 19.5s`, `[ok] guard scan 3.8s`).
Key tests, all in `tests/Economicon.Cli.Tests/TestModWorldDefsTests.cs`:
- `Run_WithAScenarioNamingTheBasePackAndTheModsPack_ListsTheModsOwnDefsAndTheBaseDefsTheyName` (criterion 2):
  five assertions in the scenario file read the listing out of the built world.
- `Run_WithAScenarioNamingADataModOverTheModsPack_StartsTheModsTunableAtThePatchedValue` (criterion 3).
- `Run_WithAScenarioNamingTheBasePackAlone_ListsNothingForTheWidgetsAndTheModsOwnStartingValue`: the other
  side of both, so neither number above is one the module would have held anyway.

The three numbers are deliberately distinct - 12 from the mod's pack, 29 from the data mod's patch, 3 from the
mod's own code - so each run says where the value came from. The two widgets also point at each other's thing
(the first at `sample:thing-002`, count 2; the second at `sample:thing-001`, count 1), so a listing that
followed the wrong reference cannot hold the right pair.

**The bugs these catch.** A world that hands a mod's module a database its own defs are missing from; a
reference of a mod's def type that cannot be followed into content the mod did not bring; a patch of a
tunable's default that reaches the loaded defs but not the world built from them. Each would leave a mod
reading nothing while every load stayed green.

**Criterion 5, the naming grep.** `git grep -il -e "testmod" -- src`:

```
(no output; 0 files)
```

No engine file names the stand-in mod. The one hit anywhere outside `testmods` and `tests` is a comment in
`samples/SampleBasePack/SampleBasePack.csproj` saying the sample builds under the same determinism bans a mod
does; the sample is not the engine. `EngineSourcesNameNoModTests` keeps this true as a test.

**What was looked at, not only the tests.** The same three worlds run through `econ run --json` in-process with
the mod's modules in the catalogue (the route T3-T6 used; the shipped binary still carries no sample or mod
module, T3/A5). Asserting an impossible `-1` for all five selectors makes the report print what the world
actually held:

```
pack-only      listing/0/0 7, /0/1 2, /1/0 5, /1/1 1, /0/2 12
with-data-mod  listing/0/0 7, /0/1 2, /1/0 5, /1/1 1, /0/2 29
base-only      listing/0/0 0, /0/1 0, /1/0 0, /1/1 0, /0/2 3
```

That is the mod's own def values, the base pack's counts reached through its reference, its pack's tunable
value, the data mod's patch of it, and its own code default when none of its content is loaded. The scratch
test and its `tmp/t7` folder were deleted afterwards.

**Notes for review.** This change added none: the fast check lists the same five it listed before (the two
`...WithNoDefTypesHandedIn_` tests removed in T1, the two `PublicAPI.Unshipped.txt` files and
`RunRefusedJson.verified.txt`), each with a reason in the T1-T3 entries. The reference-pin edit in
`TestModTests.cs` is a test the task's own behaviour changed, reasoned in A10, not a weakened check: it still
pins the set exactly and still forbids a fourth engine assembly.

**Follow-ups.**
- The catalogue system has no allocation test. Its per-tick work is three span writes over cached arrays and
  nothing else, and neither of the stand-in mod's existing systems (`StockroomModule`, `WorkshopModule`) has
  one. If mod systems ever get an allocation test, all three want it together.
- `CatalogueModule.WidgetsListed()` builds its two-ID array on each of the three calls the build makes,
  because a sim-tier assembly cannot hold a static array (ECON0102). At two IDs and registration only this is
  the cheapest thing that works.

## 2026-12-14 - the gamepad tests, red because a real controller is plugged into this PC

**What happened.** The fast check went red right after T7 was committed, in an area T7 never touches: five
tests in `GamepadInputTests` and two in `InputStateJsonTests` (`tests/Economicon.Platform.WindowAndInput.Tests`).
The same tree was green twenty minutes earlier. `Get-PnpDevice -PresentOnly` lists a present HID game
controller and the failing state named it: "DualSense Wireless Controller". Both fixtures create
`new App(createGpuDevice: false, readGamepads: true)`, which reads every pad SDL reports, so the owner's pad
stood in the input state beside the injected virtual ones. Every failure was exactly one pad too many
(`GamepadCount` 1 instead of 0, 2 instead of 1, 3 instead of 2; `gamepads` holding 2 entries instead of 1, with
the real pad first in the list, so `pads[0]` read the DualSense's id, name, buttons and axes).

**The fix.** Both fixtures now count the pads they inject, on top of whatever the machine itself reports: a
first `NextFrame()` in `[OneTimeSetUp]` takes the machine's pads in and `_padsTheMachineReports` holds how many
there were, and the counts read `_padsTheMachineReports`, `+ 1` or `+ 2`. In `InputStateJsonTests` the pad is
also picked out of the JSON by the id it was plugged in under (`TheInjectedPad`) instead of by its place in the
list, and its own frame is injected after the machine's pads have arrived. Nothing was skipped, deleted or
loosened: each assertion is still exact, and all five behaviours (a pad arrives, is there only after a frame,
goes on unplug, is held per pad, and a device that is no gamepad is said once and counted never) still fail if
the engine breaks them. This is `docs/agents/workflow.md`'s own rule: "Never assume a quiet machine: a check
that only holds on an idle PC is wrong." A test that passes only while nothing is plugged into the owner's
gaming PC was wrong.

**Evidence.** `dotnet test tests/Economicon.Platform.WindowAndInput.Tests` - 175 passed, 0 failed, with the
DualSense still plugged in (before: 7 failed). `pwsh -NoProfile -File scripts/check.ps1` - GREEN in 33.9s
(build 8.1s, tests (fast) 22.6s, guard scan 3.2s), the same five pre-existing notes and no new one.

**Follow-up.** `econ`'s own headless input replay (`src/Economicon.Cli/InputFrameLoad.cs`) uses the same
`InjectedDevice` against the same real SDL, so a replay run on a PC with a controller plugged in sees that
controller in its input state too. Whether a replay should ignore the machine's own devices belongs to the
input goal, not here.

## 2026-12-14 - T8: eight worlds built from one loaded database, measured and baselined

**The scenario.** `engine:core-load-8-worlds-from-content` is the fourth variant of the eight-worlds pass. It
loads one content database once per process and hands the same `DefDatabase` to all eight worlds, which then
tick exactly the pass the three existing variants tick: 5 warm-up and 21 measured ticks, 8 threads, 1024-row
chunks, 8864 chunks a tick, the same 13 systems and the same folded state hash.

**What it loads.** The 20,000-def pack `engine:content-read` already writes for its own scenario
(`src/Economicon.Cli/ContentReadLoad.cs`), plus a one-def pack of its own
(`src/Economicon.Cli/CoreLoadWorldsContent.cs`, pack id `coreloadworlds`) holding an `engine:world-settings`
def that names the chunk size, store-hash interval, command and event capacities the three other variants were
already built with. So these worlds read their own numbers out of content instead of out of the host, which is
what the goal's *Performance* row asks the scenario to measure. That the content numbers really take effect is
visible in the report: the scenario reports `chunkCount` 8864, the chunk count those settings produce.

**Its `--json` fields.** The per-tick numbers every scenario reports (`medianNanoseconds`,
`percentile99Nanoseconds`, `maximumNanoseconds`, `hitches`, `allocatedBytes`, `bytesAllowed`) plus two counts
of its own under `counts`:

- `defsLoaded` - how many defs the database the worlds were built from holds (20001: the 20,000-def pack and
  the one world settings def).
- `defsHeldByTheWorlds` - how many *distinct* def objects all eight worlds hold between them, counted by
  reference. It is equal to `defsLoaded`, and that equality is what proves the defs are held once per process:
  were each world given a copy of its own, it would read 160,008.

**File layout.** One file per concern, matching the suite's one-file-per-scenario layout:
`CoreLoadWorldsContent.cs` (the pack it writes and the load), `EngineSuite.CoreLoadWorldsFromContent.cs` (the
scenario, its two count names, its start), `EngineSuite.CoreLoadBudgets.cs` (its budget, beside the other
core-load budgets), `CoreLoadWorlds.cs` (the `DefDatabase` parameter and the two counts),
`EngineSuite.CoreLoadWorlds.cs` (`ANewPassOf` forwards it; the three existing variants pass
`DefDatabase.None()`, the builder's own default, so their work is unchanged), `EngineSuite.cs` (the scenario
joins `Scenarios()`).

**Its budget.** 32 ms median, 55.2 ms 99th percentile, 111.2 ms maximum: eight times the owner's per-world
`core-load` budget (4 / 6.9 / 13.9 ms), because the scenario is eight of those worlds (A11).

**Numbers.** AMD Ryzen 9 9950X3D 16-Core Processor, x64, Windows, 16 logical processors, the agent job pinned
to processors 16-31 (mask 0xFFFF0000), Release, `econ bench engine --json` once the baseline was recorded:

| scenario | median | 99th percentile | maximum | bytes |
|---|---|---|---|---|
| `engine:core-load-8-worlds-from-content` | 17,516,700 ns | 17,973,000 ns | 17,973,000 ns | 0 |
| its new baseline | 17,373,100 ns | 18,082,600 ns | 18,082,600 ns | 0 |
| its budget | 32,000,000 ns | 55,200,000 ns | 111,200,000 ns | 0 |
| `engine:core-load-8-worlds-no-diagnostics` | 17,878,800 ns | 22,047,700 ns | 22,047,700 ns | 0 |
| `engine:core-load-8-worlds-capture-off` | 18,071,900 ns | 19,296,300 ns | 19,296,300 ns | 0 |
| `engine:core-load-8-worlds-capture-on` | 18,683,400 ns | 20,236,300 ns | 20,236,300 ns | 0 |
| `engine:core-load` | 1,738,700 ns | 1,928,400 ns | 2,745,200 ns | 0 |
| `engine:core-load` stored baseline | 2,056,900 ns | 2,253,500 ns | 2,424,100 ns | 0 |
| `engine:core-load` budget (M1) | 4,000,000 ns | 6,900,000 ns | 13,900,000 ns | 0 |

Eight worlds reading their settings from content cost what eight worlds reading them from the host cost - 17.5
ms against their 17.9 to 18.7 ms in the same pass - and sit at 55 % of the 32 ms median they are allowed.
`engine:core-load`, the scenario the goal says must not move, is faster than its stored baseline on the median
and the 99th percentile and inside its M1 budget on all three; its baseline was not re-recorded, and the only
line `benchmarks/baselines.jsonl` gains is the new scenario's.

**The suite's exit code, and what it was.** In that pass `econ bench engine` exited 1 on two scenarios this
change does not touch, the `engine:publish-load` pair, which were over their budgets on the owner's PC before
this task as well (see the T2 entry: both plain runs there broke `publish-load`, and the T2 verdict came from
a comparison for the same reason). The new scenario itself reads `ok` in every pass it has been run in. The
machine is not idle: `Get-Process` has `eldenring` at 11,318 s of CPU beside MSI Afterburner, two Chrome
processes and Discord - the owner is gaming, which is the normal condition here
(`docs/agents/workflow.md`: never assume a quiet machine).

So the branch was judged the way the T2 entry judges a shared PC, which is also what the nightly job does:
`econ bench engine --against main --json`, base commit `7eef0dc`, 12 pairs of alternating passes in processes
of their own, median pair ratio with a 5 % tolerance - **32 scenarios, 32 passed, 0 failed, exit 0**. The
`publish-load` pair is at parity with `main` (1.0170, interval 0.962 to 1.099, and 0.9992, interval 0.940 to
1.039), so their budget breaks are the background load and not this change. The three existing eight-worlds
variants are 0.9823, 0.9914 and 0.9819 of `main`: the `DefDatabase` parameter they now carry costs them
nothing. Nothing allocated in any of the 32.

**The first Release pass was contaminated and was re-measured.** It reported the new scenario at 44,960,900 ns
median and failed four other untouched scenarios at the same time (`engine:sweep-load` 2.3x its baseline,
`engine:publish-load` 12x, `engine:autosave-load` 20x, `engine:core-load-8-worlds-capture-on` over its
added-cost limit). goal.md's *Decisions already made* says a miss measured beside other lanes is judged by a
quieter re-measure; the re-measure put the scenario at 17,373,200 ns, level with its siblings, and the
comparison above settles it. Nothing in the change was altered between those passes.

**The baseline.** `benchmarks/baselines.jsonl` gains exactly one line - the first baseline of
`engine:core-load-8-worlds-from-content` on this machine, 17,373,100 / 18,082,600 / 18,082,600 ns - and no
existing line changes. `git diff --stat` on the file: 1 insertion, 0 deletions. That is how `--record` is
built: it records only a scenario whose baseline is missing
(`src/Economicon.Cli/BenchCommand.cs:222`, `judgement.OnlyTheBaselineIsMissing`), and a baseline is the median
of five runs in five separate processes (`src/Economicon.Cli/BaselineRecording.cs:15`). The five runs' medians
were 17,277,400 / 17,824,500 / 15,551,100 / 17,542,600 / 17,373,100 ns. They were recorded into a copy of the
file under `tmp/` first, so the committed file was only touched once the line existed; the file is written
sorted, so the new line sits between this machine's `capture-on` and `no-diagnostics` lines.

**The nightly job needs no change** - which is what A3 said the evidence would have to show.
`.github/workflows/nightly.yml:57` runs the whole `engine` suite (`econ bench engine --against "$AGAINST"
--json`), so a scenario added to `EngineSuite.Scenarios()` is in the nightly job the night it lands, with no
workflow edit, no step removed and nothing allowed to fail. The first night it lands, the 24-hour-old build it
is judged against has no such scenario; that case is already handled, and the comparison above ran straight
into it: the report's `notCompared` holds exactly one entry, `{"scenario":
"engine:core-load-8-worlds-from-content", "measuredBy": "Head", "runs": 12, "brokenBudgets": [],
"allocationFailures": [], "passes": true}`. A scenario only the judged build has is read against the zero-byte
rule, which judges it, and its own time budgets, which are reported
(`src/Economicon.Cli/ScenarioNotCompared.cs:34,40`): it allocates nothing and broke no budget in 12 runs under
that load, and the comparison exited 0.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` - GREEN (build 16.9s, tests (fast) 26.3s, guard scan
4.2s), the same five pre-existing notes and no new one. New tests, in
`tests/Economicon.Cli.Tests/CoreLoadWorldsFromContentTests.cs`:
`Scenarios_TheEnginesSuite_HoldTheContentVariantOnEightWorldsAtEightTimesCoreLoadsBudget` (the scenario's
ticks, parallel work and budget), `Scenarios_TheContentVariantBeforeAPass_HoldNoDefsAndHaveNoSystemsOrState`
(both counts are 0 and the state hashes say the pass has not run), and the slow
`BenchJson_TheContentVariant_HoldsTheDefsOnceAndLeavesTheHostSettingsState` (`bench engine --json` over the
two variants: exit 0, empty stderr, `defsLoaded` equal to `defsHeldByTheWorlds` equal to the pack's defs plus
one, the eight worlds named in `storeHashes`, and the same final state hash as the host-settings variant) -
3 passed, 0 failed, 27 s.

**What I looked at, besides the tests.** `econ bench engine --json` on the Release build, reading the new
scenario's own block: `counts` (`defsLoaded` 20001, `defsHeldByTheWorlds` 20001), `allocatedBytes` 0 of
`bytesAllowed` 0, `hitches` 0, `parallelWork` (8 threads, 1024-row chunks, 8864 chunks), the 13 systems it
reports (`engine:apply-commands`, the fold, ten visits and the churn - the same list as the other variants),
`storeHashes` naming all eight worlds (`world seed 1` to `world seed 8`), `finalStateHash`
`0x12D8BEC2D9246ADA`, and in the text report the two counts printed under the scenario
(`counted defsLoaded 20001`, `counted defsHeldByTheWorlds 20001`). `econ bench engine --against main --json`
for the comparison and `notCompared` above.

**Follow-ups.** The `engine:publish-load` pair breaks its budgets on this PC whenever the owner is playing,
on `main` as much as here. Nothing in this goal touches it; whether its budget or its measurement wants
revisiting belongs to the publication goal.

### Decision: which pack the many-worlds scenario's one database is loaded from (T8, 2026-12-14)
**Options:**
- *The `engine:content-read` bench pack plus a one-def pack of its own.* The 20,000-def pack is already
  written for a bench scenario, written where it is not already on the disk and cleaned up by the same fixture
  (`src/Economicon.Cli/BenchPackFixture.cs`), and measured at 217 to 226 ms to load, so the scenario costs a
  known one-off outside the timed ticks. 20,001 defs also makes the per-process count worth printing: a copy
  per world would read 160,008, a difference nobody can misread.
- *A pack of its own holding only the world settings def.* The smallest load, but one def says almost nothing
  about holding defs once per process - the count that proves it would be 1 against 8 - and it measures a load
  the engine never does, since any real world is built beside a game's content.
- *The sample content under `samples/`.* Closest to a game, but that content is what this goal's other tasks
  already cover end to end, it changes whenever the sample does, and a benchmark whose numbers move when
  sample content is edited is a benchmark nobody can judge.
**Sources:** `src/Economicon.Cli/ContentReadLoad.cs` (the 20,000-def pack, its folder prefix and its load),
`src/Economicon.Cli/DefsLookupLoad.cs` (how a scenario that needs defs builds them today),
`src/Economicon.Cli/BenchPackFixture.cs` (how a bench pack is written and cleaned up),
`.github/workflows/nightly.yml:50-58` with `src/Economicon.Cli/ComparisonReport.cs` and
`src/Economicon.Cli/ScenarioNotCompared.cs` (what the nightly job does with a scenario only one build has),
`src/Economicon.Cli/BenchCommand.cs` and `src/Economicon.Cli/BaselineRecording.cs` (what `--record` writes),
`benchmarks/baselines.jsonl` (the existing eight-worlds baselines), and this session's own measurements: the
five recording runs, the judged pass and the 12-pair comparison above.
**Chosen:** the first. The scenario measures what the goal asks about - eight worlds built from one loaded
database - at a size where the per-process count is unmistakable, reuses a pack the suite already writes and
cleans up, and ties the benchmark's numbers to no content another task edits.

## T10 pre-review finding 2: world settings checked as content (2026-12-17)
- An engine world-settings def with an out-of-bounds number (e.g. chunkSize 0) validated clean and was refused only at world build, naming no pack, file or def.
- Fix: the bounds now have one definition on WorldSettingsDef (Checks partial). Its Check runs through the existing ContentCheck slot of ContentLoad.Of, which `econ content validate` and a scenario's pack load now both pass, so an out-of-bounds value (base or patched by a mod) is a content error naming the pack, file, line, def and field. The world builder keeps its refusals (a host can build from code) and reuses the same bounds and messages.
- Public API (reason): ContentErrorKind.FieldOutOfRange = 58 is a new error kind modders see; WorldSettingsDef.Check is public because the CLI assembly calls it.
- Tests: WorldSettingsValidationTests (16, Cli.Tests), 15 of which fail without the CLI wiring; builder refusal tests unchanged and green. Fast check green. Finding 1 (replay of a pack-backed run) is still open, so T10 stays open.

- Re-review (Codex 20261217 wc-rereview, 2026-12-17) of the world-settings range fix: bounds match the builder, all CLI and scenario load paths run the check, tests fail if the wiring is reverted. Follow-up only: the sim test helper `SampleContent.Of` does not run `WorldSettingsDef.Check`, so a test loading a bad mod patch would see the builder's refusal rather than the content error. Test-only, no shipped path.

- Merged main (2026-12-17, conflicts resolved by Codex run 20261217-011443-wc-merge, checked by the orchestrator): FieldOutOfRange is now 59 (main took 58 for a picture error); dropped two stale Sim API lines (World.Entities, an old GridStoreImage.Of overload) that main had removed; registered `engine:core-load-8-worlds-from-content` in the expected scenario list; split ModuleBuilder's event-type members into ModuleBuilder.Events.cs to stay under 400 lines. T9's blockers (m2-queries-watches, m2-control-api) are on main, so it is unblocked. The two "removed" test notes are tests this branch dropped before the merge, not lost in it.

## T9: defs and the ID table through M2's state queries (2026-12-17)

**What changed.** The query path M2 landed now answers two more forms, and both halves of the goal's
visibility item work: `def/pack:name` reads one def with every field, `ids` reads the whole dense-ID table.
Four commits, one per layer: `StateQueryShape.Def`/`.Ids` and their parsing in Core (d6b08bc); `DefWalk` with
`DefDatabase.FieldsOf`/`IdAt` in Content (0e92ff9); `WorldStateJson.Content.cs` answering both shapes off a
live `World` in Sim (043bec9); `econ inspect --pack <folder>` reading the packs a snapshot's world was built
from, with two goldens and the docs (daa0829).

**The selector form the query path gave, and what this goal added to it.** `m2-queries-watches` landed a
grammar of seven forms over one separator (`/`), parsed in `StateQuery.ReasonItIsNotAQuery`, each form giving
a `StateQueryShape`, and one writer, `WorldStateJson.Write(World, StateQuery, Page, …)`, that every reader
goes through: the control API via `ServedWorld.Query`, `econ inspect` via
`SavedWorldStateJson.Write` → `RestoreInto` → the same writer. This goal added only two forms to that grammar
and two cases to that writer; it built no query path of its own. `def/pack:name` is modelled on
`metric/pack:name` (a kind word, then a `pack:name` ID, nothing after it). `ids` is modelled on nothing that
was there: it is the first form that is one word and names no ID, because the table it reads is the world's
whole table (A12). The one thing the snapshot half needed that the query path did not have: a snapshot holds
state and the dense IDs it was written with, never the defs those stand for, so `econ inspect` grew a
repeatable `--pack <folder>` and loads them through the same public calls a scenario uses (`PackSet.Open` +
`ContentLoad.Of`, now shared as `ScenarioContent.LoadedFrom`).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` green in 51.2s (build 25.4s, fast tests 21.3s, guard
scan 4.5s). Key tests, each failing before its cycle: `StateQueryTests` (51, the four refusal cases among
them), `DefDatabaseFieldsTests` (5, including culture-independence and an out-of-range slot),
`WorldDefQueryTests.Write_OfADefOfTheWorldsContent_PrintsItsSlotAndEveryFieldInDeclarationOrder` and its six
siblings, and in `InspectContentQueryTests`
`Inspect_OfADefOfTheWorldsPacks_PrintsEveryFieldOfItWithItsSlot`,
`Inspect_OfADefAndTheIdTableOfASnapshot_PrintsWhatTheRunningWorldAnswered` and
`Query_OfADefOfTheRunningWorld_AnswersItsFieldsThroughTheControlApi`. That last one passed with no CLI change
of any kind, which is the proof that the control API is answered through the same path. The goal asks for a
golden of a *running* world's answer: `econ inspect` only ever reads a snapshot file, so the golden is taken
of the snapshot answer and a second test compares the live run's bytes with it byte for byte, which pins both.

**What I looked at, beyond the tests.** Built a scratch pack and scenario under `tmp/` (since removed) and
ran the CLI by hand: `econ help` lists `--pack` and the widened exit-1 text, so `econ help --json` carries
them too; `econ inspect <snap> def/look:world --pack <pack>` printed 6 fields in the text shape;
`def/look:autosave-fill-step --json` printed `{"query":…,"shape":"def","def":…,"slot":0,"total":2,"from":0,
"fields":[{"path":"tunable",…},{"path":"value","kind":"whole","value":"11"}],"next":null}`; `ids --json`
printed the two stores then the two defs; the same def query without `--pack` refused with "this world was
built from no content, so it holds no defs" and exit 1; an unknown def listed what the world holds; and a
pack with an unclosed object printed `Cannot inspect '…': the packs named hold 1 fault, so no content was
read.` plus the fault line on the error stream, nothing on the output stream, exit 1.

**Notes for review this change added** (three, all legitimate):
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: the two new `StateQueryShape` members and the two new form
  constants are public grammar every caller of the query path sees.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`, `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the
  database's new readers are internal, but `SnapshotWorld.Defs` and `WorldBuilder.Defs` are public, so the
  declared API moves with them.
- `tests/Economicon.Cli.Tests/InspectDefJson.verified.txt`, `InspectIdsJson.verified.txt`: two new goldens,
  hand-checked before they were accepted (slot 3 is `sample:thing-002`'s dense ID; 2 stores + 10 defs = 12).

**Follow-ups.**
- A snapshot's `IdTable` still leaves its content section empty (`WorldSnapshot`), which is why `--pack` is
  needed at all. Filling it from `world.Defs`, and checking it against the packs named on restore, belongs to
  `m3-save-pack-changes`.
- Every `econ inspect` query refusal ends in `(Parameter 'query')`, from `ArgumentException`. Pre-existing on
  every form, not added here, but it reads like a leak in output an agent is meant to read.
- `Call_CarryingATokenThatIsNotThisRuns_SaysTheTokenWasWhatWasWrong_AndExitsWithTheEngineCode` took 3.2s
  against the 3s fast-tier limit once while the owner's game was running, and passed on the rerun. Nothing in
  this goal touches it.
- The sim test helper `SampleContent.Of` still does not run `WorldSettingsDef.Check` (noted under T10).

### Decision: where a def's fields come from when a state query asks for them (T9, 2026-12-17)
**Options:**
- *Keep the loaded `BoundDef`s and read fields off them.* Locations come free, so an answer could say pack,
  file and line per field. But the database would hold every bound def with its parsed JSON locations for the
  life of the run: on the 20,001-def pack `ContentReadLoad` already writes, that is roughly 10 MB kept alive
  to answer a question nothing in a tick asks, in a world the engine is meant to run eight of per process.
- *Serialize the def record with `JsonSerializer` and read the resulting JSON.* Nothing to keep, but
  `ContentRefJsonConverter.Write` throws by design (a dense ID means nothing outside its run), so any def
  holding a reference cannot be serialized at all, and the shape would be JSON nesting rather than the flat
  `measure.weight` paths `econ content def` already prints.
- *Keep the `JsonSerializerOptions` the database was built with and walk the record's `JsonTypeInfo` on
  demand.* One reference per database, nothing per def, the same walk `econ content def` uses so the two
  cannot drift, and references resolved through the slot table to the target's `pack:name`. No locations.
**Sources:** `src/Economicon.Content/DefPrinter.cs` (the walk this extracted, and the shape it prints),
`src/Economicon.Content/ContentRefJsonConverter.cs:…Write` (why serializing is out),
`src/Economicon.Cli/ContentReadLoad.cs` (the 20,000-def pack and what it costs to load), and
`src/Economicon.Content/DefDatabase.cs` (what the database kept before: slots and defs, no locations).
**Chosen:** the third. The walk moved to `DefWalk`, location-free, with reference naming injected as a
delegate; `DefPrinter` now maps its `DefField`s back onto locations from the bound def it still has, so
`econ content def` prints exactly what it printed before. A state query answers values, not provenance (A13).

### Decision: how a snapshot query reaches the defs a snapshot does not hold (T9, 2026-12-17)
**Options:**
- *Name the packs on the command line (`--pack <folder>`, repeatable), load them through the public content
  path, hand the database to the world the snapshot is read into.* The same calls a scenario's load makes,
  so a mod's pack is read exactly as the base pack is; a command line naming none inspects a world with no
  content, which is what a snapshot written before packs were in the scenario format actually holds.
- *Read the pack list out of the snapshot and open it from there.* A snapshot records the fingerprint, not
  where those packs lie on this machine, so this guesses paths and breaks the moment a snapshot moves
  between machines, which is most of what snapshots are for.
- *Answer def queries only on a running world and refuse them on a snapshot.* Half the goal's item, and the
  half an agent debugging a saved world most needs.
**Sources:** `src/Economicon.Persistence/WorldSnapshot.cs` (the content section of a snapshot's ID table is
deliberately empty), `src/Economicon.Cli/ScenarioContent.cs` (the load a scenario does),
`src/Economicon.Cli/SnapshotWorld.cs` (how a world is rebuilt from a snapshot), `docs/formats/state-query.md`.
**Chosen:** the first. The scenario load and the inspect load are now one function (`LoadedFrom`), the packs
are read once in `Run` so a picture query reports a faulty pack too, and faults stop the inspection and are
printed on the error stream (A14). When `m3-save-pack-changes` fills the snapshot's content section, `--pack`
becomes the way to add or check content rather than the only way to see any.

## 2026-12-17 - T10: fix the pre-review findings

Finding 2 ("bad engine world settings pass `content validate`") was already fixed and re-reviewed on
2026-12-16 (`4120eff7`, `b500898f`): `econ content validate` and `econ run` both hand `WorldSettingsDef.Check`
to `ContentLoad.Of`, and the 16 cases of `WorldSettingsValidationTests` hold the bounds. This entry is
finding 1 alone.

**Finding 1: a replay of a run over packs played back with no content.** `ReplayWorldInputs.Of` carried
nothing about the content, and `ReplayedRun.TheWorldOf` built the playback's world without `Defs`, so a
pack-backed recording replayed against an empty database: the shelf test module shelves zeroes where the run
shelved the pack's numbers, and the playback reported that as a differing checkpoint at tick 0 - the wrong
thing said about the wrong cause. Now the replay head records how many defs the run's world read, a
playback's host brings the database (`ReplayWorldHost.Defs`), and a playback whose count is not the
recording's is refused before the world is built, the way a recording of another engine version is. The
failure-bundle re-run in `econ run` hands the run's own defs in, so a pack-backed run that fails is
re-simulated over the content it ran on. The hand-off to `m3-schema-session-checks` (which owns the
fingerprint and loading packs on playback) is A15.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 32.9s (build 8.2s, fast tests 19.9s, guard
scan 4.8s). New: `tests/Economicon.Cli.Tests/ScenarioPackReplayTests.cs`, six cases - the def count a run
records over a pack and over none, a pack-backed replay reaching every checkpoint when the host brings the
pack's database, the two refusals (recording over a pack played with none, recording over none played with a
pack) naming both counts, and a packless recording still replaying clean on a host that brings nothing. Four
of the six failed before the fix, with the empty-database playback differing at tick 0 and comparing 1 of 4
checkpoints.

**Looked at it.** Built a one-def pack (the engine's own world settings) and ran a scenario over it through
`econ run`, then `econ replay` on the run's `replay.erpl`: "The replay was recorded over other content: it
records a def count of 1, and the playback has 0. Load the packs the run named and hand the content to the
playback.", with `--json` giving `{"pass":false,"what":"content","recorded":"1","here":"0",...}` and exit
code 2. The same scenario with its `packs` taken out records a def count of 0 and replays clean, exit 0.
Also saw finding 2's fix on the way: a `storeHashInterval` of 0 in that pack refused the run naming the pack,
the file, the line and the field.

### Decision: where a replay records the content its run was built over (T10, 2026-12-17)
**Options:**
- *A new chunk kind carrying the count.* Keeps the format at version 1, and a build of this version steps
  over a kind it does not know, so files written before today would still read. But a replay's head is
  "identity first so a refusal needs only the opening bytes" and a chunk is at the end of the file, so a
  content refusal would have to read the whole recording first; and the writer's two-pass chunk sizing would
  be run for a single integer.
- *A tenth world input in the head, raising the format version to 1 -> 2.* The count sits with the nine
  numbers a world is already built from, which is what it is: `WorldBuilder.Defs` is a world input like
  `EventCapacity`. `ReplayWorldInputs.Of(WorldBuilder)` stays the one place that reads a builder, and the
  writer's signature does not change. It breaks a reader of version 1, which the format doc says is exactly
  when the version is raised.
**Sources:** `src/Economicon.Persistence/ReplayFormat.cs` (the head layout and the rule for raising the
version), `docs/formats/replay-file.md`, `src/Economicon.Persistence/ReplayWriter.cs`; `git ls-files '*.erpl'
'*.ebun'` returns nothing, so no stored replay in the repo is read at version 1.
**Chosen:** the head field. A refusal still needs only the opening bytes, and the cost of the version raise
is nothing because no replay file is committed. The count alone never refuses a playback falsely; it misses
two different contents that come to the same number of defs, which the content fingerprint in
`m3-schema-session-checks` will catch (A15).

**Reasons for the "Notes for review" lines this task added.**
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: `ReplayWorldInputs.DefCount` and
  `ReplayWorldHost.Defs` are the new public surface of the fix, and `ReplayWriter.Format` is now 2.
- `tests/Economicon.Persistence.Tests/Replay.Bytes.verified.txt` and `Replay.SnapshotBytes.verified.txt`:
  the head's version byte is 02 and four zero bytes of def count stand before the first chunk - the intended
  format change, and the only difference in either file.
- `tests/Economicon.Cli.Tests/ReplayJson.verified.txt`: the `formatVersion` field of `econ replay --json` is
  now 2, for the same reason.

Chose `ReplayWorldHost.Defs` nullable with null meaning "no content" over a required `DefDatabase`: every
existing caller brings none, and `DefDatabase.None()` is already what a world with no content holds.

`ReplayedRun.cs` crossed the 400-line guard, so the refusals and the world the playback is built from moved
to `ReplayedRun.Start.cs` (one partial class, no behaviour changed).

**Follow-up (not this goal).** `m3-schema-session-checks` replaces the count with the content fingerprint and
may teach `econ replay` to load the packs a recording names; the count then becomes a cheap first check or is
dropped. Still open from T7: `tests/Economicon.Sim.Tests/SampleContent.cs` does not hand `WorldSettingsDef.Check`
to `ContentLoad.Of`, so its worlds are built from unchecked settings.

## Adversary round 1 (2026-12-17, commit 39e02448)

**Verdict: FIX FIRST.** Three findings block, all of them about what the owner can do from the command line
rather than about the mechanisms the tasks built. The adversary's probes of the mechanisms held: determinism
across thread counts (identical trails and byte-identical snapshot at `--threads 1` and `--threads 8`), the
many-worlds bench in Release (median 18.52 ms, p99 21.13 ms against a 32 / 55.2 / 111.2 ms budget,
`allocatedBytes: 0`, `defsHeldByTheWorlds: 20001` = `defsLoaded: 20001`), three mutations each caught by a
named test, out-of-range world settings refused with pack/file/line/column/def/field, and both `git grep`
claims (no engine file names the sample data mod or TestMod).

### Findings that became tasks

- **F1 → T11. The shipped `econ` cannot read the sample packs.** goal.md *How the owner will check it* item 3
  says `econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json` exits 0 listing
  the world-settings and tunable-default defs with the mod's patched values. Reproduced here: exit 1 with 13
  `unknown-def-type` faults (`sample:thing`, `sample:group`), because `SampleModule` is in no shipped catalog
  and no content verb takes a module. Owner check 5 (`inspect <run> <a def by pack:name>`) is unreachable for
  the sample packs for the same reason. The T7 follow-up recorded this as out of scope; it is not, because an
  owner check depends on it.
- **F2 → T12. A pack-backed run writes a replay the CLI can never play back.** `ReplayedRun.Start` refuses
  unless the playback's def count matches the recorded one, and neither `econ replay` nor `econ bisect` takes
  content (`--pack` exists only on `econ inspect`). `econ run <scenario naming packs>` writes a replay by
  default, so this is the goal's own use: the refusal added in `38143c33` tells the user to hand the content
  to the playback, which no verb can do. A15 defends the refusal and that still stands; what it does not
  cover is leaving no way at all to play one back.
- **F3 → T13. No shipped scenario names a pack, so owner check 2 shows nothing.** goal.md item 2 asks for
  `econ run scenarios/core-load.json --json` to exit 0 **with its world built from the packs the scenario
  names**. `scenarios/core-load.json` is still format 2 and names no packs; no committed scenario uses format
  3; and `econ run --json` never says which packs a run read. The T3 entry promised a shipped scenario would
  name the sample base pack and the T4 entry reversed it, which leaves the check vacuous.

### Findings recorded as follow-ups, not tasks

Each is true and none is reached by a *Done when* item or by the goal's own use (workflow doc, *Keep the goal
the size it was approved at*). They go to the owner in the summary.

- A scenario whose pack uses the engine's own def types must also name module `engine:defs`; the id appears in
  no document and the `unknown-def-type` fault does not hint at it.
- Two `WorldSettingsDef` defs across packs pass `econ content validate` but are refused at run time: a
  cardinality rule the validate verb cannot catch.
- No cross-field check on world settings (`commandPayloadByteLimit` above `commandPayloadByteCapacity`
  validates clean). Pre-existing shape, now reachable from content.
- A tunable default naming a tunable no loaded module registered is ignored and nothing in `content validate`
  flags it (A8's recorded decision; the silence is the follow-up).
- `InspectOptions`/`InspectCommand` build a `DefDatabase` from `--pack` in CLI code that replay, bisect and
  serve would each have to repeat; the next goal that needs content in a playback will want one helper. T12
  should extract it rather than copy it.
- `samples/SampleBasePack` now references `Economicon.Sim` and `testmods/TestMod` references the sample base
  pack, so the sample base pack is no longer an example of a code-free pack.
- `BaseBuildCacheTests` times out at its 2-minute base-build limit on a loaded machine (seen in this
  session's `check.ps1 -Full` and on the adversary's machine; passes 8/8 in isolation). Pre-existing, not
  touched by this branch, but it will flake again under the owner's "the PC is never quiet" rule.

### Notes for review from `check.ps1 -Full`

The adversary checked every line and found none that hides a failure: two renamed
`…WithNoDefTypesHandedIn_` tests (T1 removed the handed-in registry), four `PublicAPI.Unshipped.txt` files and
six goldens, each with its reason in the task entry above.

### The sample-pack name scan went over the fast-test limit (2026-12-17)

The adversary's third risk came true in this session's fast check: `NoTestFileButTheSampleDataPacksOwn_NamesOne`
took 6.3 s against the 3 s limit. The scan opens every file under `tests/` — 1,069 files, 6.5 MB — and the
opens are the whole cost, several milliseconds each on a loaded PC with a virus scanner watching. Reading them
in parallel brings all four scans in the class to 59 ms together. No expectation changed and the scan still
catches what it is for: a file under `tests/` naming the sample data pack, planted as a probe, failed the test
and named the file. Nothing was marked `[Category("Slow")]` — the test belongs in the fast tier and now fits
in it.

## T11: the shipped `econ` reads the sample packs (2026-12-17)

The owner's own content check (goal.md *How the owner will check it*, item 3) exited with faults before this
task: every def of the sample packs was "a def of a type nobody registered", because a pack's def types reach
a run only through a module of the host's catalog and `ModuleCatalog.OfTheEngine` — the catalog the shipped
binary runs with — held no module of the sample base pack. Owner check 5 (`econ inspect` of a def by
`pack:name`) failed the same way.

What changed:

- `src/Economicon.Cli/Economicon.Cli.csproj` references `samples/SampleBasePack`, so the binary knows the
  pack's def types and the pack's own `pack/**/*.json` travels into econ's output beside it.
- `ModuleCatalog.OfTheEngine` adds `() => new SampleModule()`.
- `econ content validate` now prints the defs of the def types the engine itself brings — `engine:world-settings`
  and the tunable defaults — in full, each field beside the pack, file and line the value came from
  (`EngineDefs` on `ContentReport`, `EngineDefsOf`/`TheEnginesOwnDefIds`/`WriteEngineDefs` in
  `ContentCommand.Def.cs`, `DefListing.cs`). It is a page with a total and a skip count, so the output stays
  bounded (.claude/rules/visibility.md). Only `validate` carries it; the other content verbs leave it out.

Commits: `aea75a5e` (catalog), `5fa2b0c7` (engine defs in validate), `e34fed85` (the inspect test).

### Acceptance 1: the owner's command, quoted

`dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack samples/SampleDataMod/pack`
exits **0**, and the `--json` form reports `ok: true`, `defsChecked: true`, `errors.total: 0`,
`engineDefs.total: 2`. The text form:

```
2 packs in load order
  1 sample 1.0.0 id-tie-break code:no needs:-
  2 sample.mod 1.0.0 follows-dependency sample code:no needs:sample
game versions: not checked, no game version was given
defs: read and checked against the def types this run knows
2 engine defs
sample:world engine:world-settings slot 7 at sample defs/world.json:6
6 fields
  chunkSize whole 128 at sample.mod defs/changes.json:60
  storeHashInterval whole 3 at sample defs/world.json:10
  commandCapacity whole 32 at sample defs/world.json:11
  commandPayloadByteCapacity whole 512 at sample defs/world.json:12
  commandPayloadByteLimit whole 48 at sample defs/world.json:13
  eventCapacity whole 24 at sample defs/world.json:14
sample:autosave-fill-step-default engine:tunable-default-whole slot 0 at sample defs/world.json:16
2 fields
  tunable text engine:autosave-fill-step at sample defs/world.json:23
  value whole 23 at sample.mod defs/changes.json:68
no faults
```

Both patched values show the mod's numbers and the mod as their source: `chunkSize` 64 → **128**, the fill-step
default 11 → **23**. `storeHashInterval` still names the base pack, so a reader can tell a patched setting from
an untouched one.

### Acceptance 2: the tests, and that they fail without the module

`ContentValidate_ThroughTheShippedCatalog_ExitsZero_AndReadsTheSamplePacksDefs` and
`ContentValidate_TheSampleBasePackAndTheDataMod_ListsTheWorldSettingsAndTunableDefaultWithTheModsValues`
(`tests/Economicon.Cli.Tests/SampleDataModValidateTests.cs`) run that exact verb over both packs through
`ModuleCatalog.OfTheEngine`. With `() => new SampleModule()` taken back out of the catalog (and the then-unused
`using SampleBasePack;` with it, or the build fails IDE0005 before any test runs):

```
Failed!  - Failed: 3, Passed: 2, Skipped: 0, Total: 5 - Economicon.Cli.Tests.dll (net10.0)
```

The three are these two and the inspect test below; the two that still pass are the older ones that hand in
their own catalog. The file was restored with `git checkout --`.

### Acceptance 3: inspecting a def of a world built from the pack

`tests/Economicon.Cli.Tests/ShippedCatalogSamplePackTests.cs` runs a format-3 scenario naming the sample base
pack with `--snapshot`, then `inspect (the snapshot) def/sample:thing-002 --json --pack (the pack)`, both
through `ModuleCatalog.OfTheEngine`. Looked at through the real binary, not only the test:

```
econ run (scenario) --runs ... --threads 1 --snapshot
  Ran 'scratch:sample-pack-world': 4 of 4 ticks of 1 systems, seed 5. Pass.
  World kept as world.snapshot, which econ inspect answers queries on

econ inspect (run folder)/world.snapshot def/sample:thing-002 --json --pack samples/SampleBasePack/pack
  {"query":"def/sample:thing-002","shape":"def","def":"sample:thing-002","slot":3,"total":9,"from":0,
   "fields":[{"path":"count","kind":"whole","value":"2"},{"path":"rate","kind":"step","value":"1.5000000000"},
   {"path":"enabled","kind":"truth","value":"false"},{"path":"label","kind":"text","value":"thing two"},
   {"path":"needs","kind":"reference","value":"sample:thing-001"},{"path":"steps","kind":"list","value":"0"},
   {"path":"measure","kind":"record","value":""},{"path":"measure.weight","kind":"step","value":"0.7500000000"},
   {"path":"measure.limit","kind":"whole","value":"8"}],"next":null}
```

exit 0, every kind of field including the reference printed as the name of the def it points at. A pack path
in a scenario is read relative to the scenario file, which is why the scratch scenario named the pack by
absolute path; the shipped scenario of T13 will sit where a relative name works.

### Decision: the shipped catalog, not a module flag on the content verbs (T11, 2026-12-17)

**Options:**
- *The sample base pack's module joins `ModuleCatalog.OfTheEngine`.* The owner's command line in goal.md item 3
  carries no flag, and `InspectCommand` already takes its def types from `host.Catalog.DefTypes()`, so every
  verb that reads content gets the pack's def types by the same route the engine's own `EngineDefsModule` does.
  goal.md item 2 wants `econ run` to build its world from the packs a scenario names, and T4 concluded the
  engine ships no content pack of its own, so the sample base pack is the only real pack a shipped scenario
  can name — the binary has to know it either way.
- *A `--module` flag on the content verbs.* Keeps the shipped catalog free of sample content, but puts a flag
  on the owner's command line that goal.md does not have, needs the same flag on `run`, `inspect`, `replay` and
  `bisect` to stay consistent, and still cannot load a def type the binary was not compiled against — the flag
  would only select among modules already in the catalog, which is the problem it was meant to solve.

**Sources:** the repo read this session — `ModuleCatalog.cs`, `InspectCommand`'s `host.Catalog.DefTypes()`,
goal.md items 2, 3 and 5, and T4's entry in this file.

**Chosen:** the shipped catalog. The flag buys nothing a compiled-in module does not already give, and costs a
flag on four verbs.

**What this means for a mod shipping its own def types:** nothing changes yet. Until the mod loader reads a
pack's own assembly (M6), a pack whose defs need new def types must be run by a host whose catalog holds its
module — a game's own binary builds its catalog the same way this one does. A pack of pure data over def
types someone else declared already works with the shipped binary today, which is exactly what
`samples/SampleDataMod` is.

### Acceptance 5: the data mod is still named nowhere it should not be

`git grep -l -i -E "SampleDataMod|sample\.mod" -- src/ samples/ tests/` returns ten files:

```
samples/SampleDataMod/pack/defs/changes.json
samples/SampleDataMod/pack/pack.json
tests/Economicon.Cli.Tests/SampleDataModDefPrintTests.cs
tests/Economicon.Cli.Tests/SampleDataModScenarioTests.cs
tests/Economicon.Cli.Tests/SampleDataModValidateTests.cs
tests/Economicon.Content.Tests/SampleDataModDatabaseTests.cs
tests/Economicon.Content.Tests/SampleDataModTests.cs
tests/Economicon.Sim.Tests/SampleDataModStocktakeTests.cs
tests/Economicon.Sim.Tests/SampleDataModTunableDefaultTests.cs
tests/Economicon.Sim.Tests/SampleDataModWorldSettingsTests.cs
```

No file under `src/`, no file of the sample base pack and no test helper: only the mod's own two files and
test files whose own names carry the mod's folder name, which is what `SamplePackNamesTests` allows.
`PublicAPI.Unshipped.txt` needed no line — everything added is `internal` (`DefListing`,
`ContentReport.EngineDefs` and the three methods are all in `Economicon.Cli`, which declares no public API).

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` green after each step; the last run 51.0s (build 24.9s, fast tests
21.2s, guard scan 4.9s). The 12 "Notes for review" lines are the same pre-existing ones listed above; this
task added none, and no golden covers `econ content validate --json`, so none needed re-recording.

### Follow-up noticed

`econ content validate` prints the engine's own defs for every set, including a set with none, where it prints
only the count line. Fine as it is; if a set ever holds many of them the page's skip and limit already carry it.

## T12: a playback gets the content its run read (2026-12-17)

`econ replay` and `econ bisect` now take `--pack <folder>`, once per pack, the way `econ inspect --pack` does,
and build the world they re-simulate over those defs. Changed: `ReplayOptions.cs` and `BisectOptions.cs` (the
flag), `ReplayCommand.cs`, `ReplayCommand.Bundle.cs` and `BisectCommand.cs` (the database reaches `TheHost`,
which sets `ReplayWorldHost.Defs`), `InspectCommand.cs` (rewired onto the shared helper, its own
`TheContentFaultsOf` deleted), `Verbs.cs` (the option on both verbs and what their exit codes now mean), and
new `NamedPacks.cs`. `Verbs.Named.cs` is a split, not new behavior: the two option entries pushed `Verbs.cs`
to 412 lines and the guard scan's limit is 400, so the name lookup and the per-verb accessors moved into their
own file.

### Decision: where the shared helper lives, and whether `bisect` needs the content too (T12, 2026-12-17)

**Options:** (a) a third copy of the fault-listing code in each of `replay` and `bisect`; (b) one CLI helper
over the existing `ScenarioContent.LoadedFrom`, which is already the single `DefDatabase`-building call a
scenario's packs go through; (c) push the printing into `ScenarioContent` itself.
**Sources:** read in this session - `src/Economicon.Cli/ScenarioContent.cs` (`LoadedFrom` returns
`DefDatabase.None()` for an empty list and hands back the faults), `InspectCommand.TheContentFaultsOf` (the
only existing printer), `src/Economicon.Sim/ReplayedRun.Start.cs` (the refusal compares
`host.Defs?.Count ?? 0` against the recorded count and throws `ReplayRecordedElsewhereException.OfTheContent`),
`src/Economicon.Sim/RunDivergence.cs` (`Between` compares the trails first and returns without re-simulating
when they agree, otherwise re-simulates through `ReplayedRun.Of`).
**Chosen:** (b) - `src/Economicon.Cli/NamedPacks.Read`, which loads through `ScenarioContent.LoadedFrom` and
prints the `FaultListing` on the error stream. (c) was rejected because `ScenarioContent` is the loading path
and knows nothing of a verb's streams, limit or refusal wording; (a) is the duplication the task forbids.
`inspect` now calls it, so there is one printer, not three.

**`bisect` does need the same content.** `RunDivergence.Between` re-simulates both recordings through
`ReplayedRun.Of`, which is where the def-count refusal lives, so without the packs a bisect of two runs that
really diverge is refused before it can search. Confirmed live: two 160-tick desync-demo runs over the sample
pack, bisected with no `--pack`, exit 2 with "Cannot compare the two runs: The replay was recorded over other
content...", and with `--pack samples/SampleBasePack/pack` report the split at tick 150 (`"reSimulations":2`).
Two *identical* recordings never show this, because `Between` returns early on equal trails
(`"reSimulations":0` with and without the flag) - which is why the new bisect tests use diverging runs.

One `--pack` list serves both re-simulations: two runs that can be compared at all are of the same scenario,
and a database is read-only once loaded, so the two worlds share it as many worlds of a game do (goal.md, T2).

`PublicAPI.Unshipped.txt` needed no line - `ReplayWorldHost.Defs` was already public from T10, and everything
added here (`NamedPacks`, `Verbs.Named`, the two `Packs` properties, the `defs` parameters) is `internal` in
`Economicon.Cli`, which declares no public API.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` GREEN in 45.8s (build 19.4s, fast tests 21.3s, guard scan 5.2s).
The 12 "Notes for review" lines are the same pre-existing ones; this task added none.

New tests, each red before the flag existed: `ScenarioPackReplayTests`
`Replay_OfARunOverAPack_GivenThatPack_ReachesEveryCheckpointWithNoHashDiffering` (same hash trail: `pass`,
all 5 checkpoints compared, no differing tick), `Replay_OfARunOverAPack_GivenNoPack_RefusesNamingBothCounts`
(exit 2, `what` is `content`, recorded 10 against here 0 - the refusal A15 records),
`Replay_GivenAFolderThatIsNoPack_SaysTheFaultAndReadsNoContent`; `BisectCommandTests`
`Bisect_OfTwoRunsOverAPack_GivenThatPack_NamesTheTickTheyPartWaysAt`,
`Bisect_OfTwoRunsOverAPack_GivenNoPack_RefusesNamingBothCounts`,
`Bisect_GivenAFolderThatIsNoPack_SaysTheFaultAndReadsNoContent`; `HelpCommandTests`
`Help_WithJson_GivesEveryPlaybackVerbThePackOption` covers the golden's new flag on both verbs, and
`TheBisectOptions` in the existing options golden gained `--pack`.

Looked at it through the CLI, not only the tests: `econ replay <file>` over a pack-backed run exits 2 with
`{"pass":false,"what":"content","recorded":"10","here":"0"}`; with `--pack samples/SampleBasePack/pack --json`
it exits 0 with `"pass":true, "checkpoints":5, "checkpointsCompared":5, "firstDifferingTick":null,
"finalHash":"e4f564b215f1ab88"`; with `--pack` pointing at a folder that is no pack it exits 1 with "the packs
named hold 1 fault, so no content was read." and names the manifest. The two bisect runs are quoted above.

### Follow-up noticed

A bisect takes one pack list for both runs. If a later goal ever compares runs of different pack sets (an
upgrade bisect, say), it would need a second list and a second database; nothing in the repo reaches that today.

## T13: a shipped scenario whose world is built from a pack (2026-12-17)

`scenarios/pack-load.json` is the engine's first shipped scenario that names a content pack, and every run
now says which packs its world was built from.

**What changed.** `ScenarioRun` carries the packs it loaded (`ContentRead`, a small record holding the defs,
the load order and the faults, returned by `ScenarioContent.LoadedFrom` in place of its `out` parameter).
`econ run --json` gained a `packs` field and `econ run` a `World built from ...` line, both built by
`PackListing.Of`, which moved out of `ContentCommand` so the run and `econ content validate` list packs by
the same code, in load order, bounded with `total`/`skipped`/`limit`/`shown` (visibility rule). The reason
words (`follows-dependency`, `id-tie-break`, `player-order`) are unchanged: a tool reading the output matches
on them.

**A bug the task uncovered.** `ScenarioPeers.TheWorldOf` never set `Defs`, so a peered run of a scenario
naming a pack silently played an empty world - the peers agreed with each other and with nothing else. The
packs are now read once before the first world and shared by every peer (many worlds, one database, T2), and
`RunCommand.Peers` catches `ScenarioContentException` so a group whose packs hold a fault is refused with the
same fault listing and exit code 1 a single world's run is refused with, not as a usage error.

**Which scenario names which pack, and T4.** T4 concluded the engine ships no content pack of its own and
that its scenarios should name none; that still holds for every file that was there. This task does not
change `core-load.json` or any other existing scenario: their worlds, hash trails and claims are untouched,
and their new `packs` field reads `{"total":0,...,"shown":[]}`. The new file is the exception T11's decision
already set up - the sample base pack's module is in `ModuleCatalog.OfTheEngine`, so the shipped binary knows
its def types, and the sample pack is now published under the path it has in the repository
(`samples/SampleBasePack/pack`, a `Link` on the csproj's `Content` item) so the one relative path
`../samples/SampleBasePack/pack` resolves both in a checkout and beside the binaries. It is deliberately a
*new* file and not a change to `core-load.json`: the sample pack's world-settings def is deliberately odd
(chunk size 64, store-hash interval 3, command capacity 32) and content wins over the host's numbers in
`WorldBuilder`, so naming it from the flagship determinism scenario would move that scenario's trail and tie
it to a fixture for no gain - exactly what T4 refused. The file lives in `scenarios/` and not
`scenarios/single-machine/`, so it takes the peers job and the NativeAOT replay job on CI like every other
lockstep scenario; that is what turned up the peers bug and the CI gap below.

Its claims are about the autosave grid's fill step, which the pack's `engine:tunable-default-whole` def moves
from 7 to 11 (`engine:autosave-grid/1/0` is 11, `/999999/3` is 10999992): a world built without that pack's
defs fails both. Five ticks, not the autosave scenario's two hundred, because the fill is in the grid before
the first tick - the run test measures 242 ms and stays in the fast tier.

**No trail or baseline moved** (acceptance 3). `CoreLoadTrail` builds its world in code and `benchmarks/
baselines.jsonl` comes from `BenchCommand.Scenarios.cs`, so neither sees a new scenario file; the goldens
this branch has already changed are T3's and T10's, with their reasons in those entries. The scenarios that
name no pack run exactly as before, which `CommittedScenarioTests` and the unchanged `core-load.json` run
below show.

**Notes for review this task added.** Two lines at `.github/workflows/ci.yml:265` and `:275` ("removes a line
from a CI workflow") and the `ci.yml : changed (CI)` line: the AOT replay step now derives `--pack` per
scenario from the scenario file itself with `jq`, because a recording of a world built from content is
refused without the packs (T12), so this step would have failed on the new file the day it was added. The
removed lines are the comment line and the replay command line it replaced.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` GREEN in 39.1s (build 13.0s, fast tests 20.8s, guard scan 5.2s).

New tests, each red before the change: `PackLoadScenarioTests`
`TheShippedPackLoadScenario_NamesTheSamplePackBesideTheBinary_AndClaimsTheFillItsDefGives` and
`Run_OnTheShippedPackLoadScenario_ExitsZero_AndSaysItsWorldWasBuiltFromTheSamplePack`; `ScenarioPackTests`
`Run_WithJsonOfAScenarioNamingAPack_SaysWhichPacksTheWorldWasBuiltFrom`,
`Run_WithJsonOfAScenarioNamingNoPack_SaysItsWorldWasBuiltFromNoPack`,
`Run_WithAScenarioNamingAPack_PrintsThePacksTheWorldWasBuiltFrom`,
`Run_WithPeersOfAScenarioNamingAPack_ExitsZero_AndEveryPeersWorldReadsThatPacksDefs` (slow tier, the peers
bug) and `Run_WithPeersOfAScenarioNamingAPackThatIsNotThere_ExitsOne_AndSaysWhereItLookedForIt`;
`pack-load.json` joined `CommittedScenarioTests`.

Looked at it through the CLI, not only the tests:

- `econ run scenarios/pack-load.json --json` exits 0 with `"pass":true` and
  `"packs":{"total":1,"skipped":0,"limit":20,"shown":[{"id":"sample","version":"1.0.0",...,"reason":"id-tie-break",...}]}`,
  both claims held.
- `econ run scenarios/core-load.json --json` exits 0 with `"pass":true`, 200 ticks, 13 systems and
  `"packs":{"total":0,"skipped":0,"limit":20,"shown":[]}` - unchanged apart from the new field.
- `econ run scenarios/pack-load.json` prints `Ran 'engine:pack-load': 5 of 5 ticks of 1 systems, seed 1.
  Pass.` and `World built from 1 pack: sample 1.0.0`.
- `econ run scenarios/pack-load.json --peers 2 --threads 2` prints `Ran 'engine:pack-load' as 2 peers at turn
  delay 2: ... Pass.` and `Compared 5 checkpoints of every peer's state: they agree.` - before the fix the
  peers agreed on an empty world and the claims failed.
- Recorded then replayed by hand: without `--pack` exit 2 ("it records a def count of 10, and the playback
  has 0"); with `--pack scenarios/../samples/SampleBasePack/pack` exit 0, `"pass":true`,
  `"finalHash":"e5de85b18ff25ff6"`. That is the evidence for the CI change; the `jq` line itself runs only on
  the runner (jq is not installed here), and the step it feeds is unchanged for a file that names no pack.
- `econ content validate samples/SampleBasePack/pack --json` lists the pack's world-settings and
  tunable-default fields with file and line.

### Follow-up noticed

`PackListing.Of` is handed `skipped: 0` by both the run summary and the printed line, so a run with more
packs than a page shows the first page and the total; no verb pages a run's pack list yet. Nothing in the
repo loads enough packs to reach it.

## Adversary round 2 (2026-12-17, commit e89d7cd6)

**Verdict: SHIP.** Round 2 confirmed round 1's three blocking findings and swept nothing new, as the workflow
doc says a second round must. Each fix was reverted in the adversary's own worktree and named the test that
went red for it:

- **F1 (T11) confirmed.** The owner's line ran verbatim from a clean build: `econ content validate
  samples/SampleBasePack/pack samples/SampleDataMod/pack --json` exits 0 with `"ok":true`,
  `errors.total: 0` and the two engine defs carrying the mod's values (`chunkSize` 128 and the fill-step
  default 23, each sourced to the mod's file and line). Owner check 5 passes too: inspecting a def by
  `pack:name` on a snapshot of a world built from the pack prints all nine fields, the resolved reference
  among them. Taking `() => new SampleModule()` back out of `ModuleCatalog.OfTheEngine` fails 5 of 7,
  including `ContentValidate_ThroughTheShippedCatalog_ExitsZero_AndReadsTheSamplePacksDefs` with the same 13
  `unknown-def-type` faults round 1 reported; neutralising the engine-def listing fails
  `ContentValidate_TheSampleBasePackAndTheDataMod_ListsTheWorldSettingsAndTunableDefaultWithTheModsValues`.
  Both halves of the fix are guarded.
- **F2 (T12) confirmed.** A pack-backed run plays back: the recorded replay without content exits 2 with the
  recorded and present def counts, and with the base pack handed in it exits 0, `"pass":true`, 5 of 5
  checkpoints, `finalHash e5de85b18ff25ff6`. `NamedPacks.Read` is the one helper, called from
  `ReplayCommand.cs:42`, `BisectCommand.cs:60` and `InspectCommand.cs:66`, with
  `InspectCommand.TheContentFaultsOf` gone. Passing an empty pack list instead of the verb's own fails four
  tests across replay and bisect.
- **F3 (T13) confirmed.** `scenarios/pack-load.json` is format 3 and `econ run` on it exits 0 reporting the
  one pack its world was built from; `core-load.json` still exits 0 and reports none. Three separate reverts
  (the scenario back to format 2, an empty pack listing in the run summary, and forcing an empty database in
  `ScenarioPeers.TheWorldOf`) each turn a named test red.

The adversary also re-checked that the diff since round 1 weakens no check: no test deleted or skipped, no
budget moved, and the changed test files only gained coverage or followed a signature change. Its probes of
the new content path held: wrong content handed to a playback is caught rather than silently accepted, and a
missing pack, a folder with no manifest, the same pack twice and the data mod without its base each fail
cleanly with pack, file and line.

### Round 2 notes, carried to the owner rather than fixed here

- The owner's literal check 2 (`econ run scenarios/core-load.json --json`) reports no packs by design: T4 and
  T13 kept the flagship determinism scenario off the fixture pack. The summary must point him at the
  pack-backed scenario instead, or he will run check 2 and see an empty list.
- `econ run --peers N --json` does not carry the packs field the single-world summary gained, so "every run
  says which packs its world was built from" holds of single-world runs; a peers run proves its content
  through its claims.
- `replay` and `bisect` with a faulty pack write a text fault to the error stream and exit 1, the same code as
  "hashes differ"; a reader of `--json` gets no JSON object there. Same shape as `econ inspect` today.
- A bisect takes one pack list for both runs (already a T12 follow-up); two runs over different pack sets
  cannot be compared.

## The full gate is red on a test this branch does not touch (2026-12-17)

`pwsh -NoProfile -File scripts/check.ps1 -Full` on commit `e89d7cd6` came back **RED in 827.9s** (build ok,
guard scan ok) on one test in the slow tier:

```
Serve_OfManyRequestsAtTheHeaderAndContentLimits_AnswersEachInsideThemAndRefusesEachPast
  every request is answered or refused  Assert.That(responses, Is.Not.Empty)  But was: <empty>
  Set seed: "8HKkXFIRDgy3" ... header block 257, content 65537, length error -2, as framed False,
  damaged at 1425887568 with C0
```

It reproduces on demand in 199 ms with that seed in `CsCheck_Seed` and the test's own filter.

**Not this goal's doing.** The three-dot diff of `src/Economicon.Session` and `tests/Economicon.Session.Tests`
against `origin/main` is empty: both are byte-identical to `main`. The only file this branch changed that the
control parser could see is `src/Economicon.Core/StateQuery.cs`, which the reader does not call.

**What the case is.** The drawn request is 257 header-block bytes plus 65537 content bytes, 65794 in all, and
the damage drawn is `MessageDamage.CutShort`, which cuts at `where % bytes.Length`. `1425887568 % 65794 == 0`,
so the client sends **nothing at all**. A connection that carries no bytes is not a request: the host returns
without writing, which is what the test's own remarks ask of it ("never an exception out of `Serve`, and never
a wait"). What does not hold for a message cut to nothing is the assertion that every case gets a response.
The chance of drawing it is about one in three hundred per 5,000-case run, so the slow tier is red roughly
that often; the fast boundary test, at 300 cases, a sixteenth as often.

The gate being green here is a *Done when* item, so this becomes a task (T14) rather than a follow-up. It is
not fixed in this review session: the workflow doc keeps a review session from also building. Because the fix
lands on a test's expectation and not on engine code, T14 is written so the host's behaviour on a connection
that carries no bytes is proven by a new test first, and the boundary test's claim is then stated to match it,
with every other case it draws left exactly as it is.

## T14: the control fuzz test and a message damaged down to no bytes (2026-12-17)

The boundary fuzz test asserted that every case it draws gets a response. One draw in it is not a request at
all: `MessageDamage.CutShort` cuts at `where % bytes.Length`, so a `where` that is a multiple of the message's
length leaves zero bytes, and a connection that carries no bytes is nothing for the host to answer. The claim,
not the host, was wrong.

**What was built.** `ControlConnectionTests.Serve_AConnectionCarryingNoBytes_WritesNothingBack` states what the
host does with a client that connects and closes without sending: `Serve` returns, throws nothing and writes
not one byte back. It is the behaviour `ControlRequestReader.HeaderBlockLength` already has (`ControlRequestReader.cs:120`:
a fill that reads nothing with an empty buffer returns 0 without refusing), and `ControlConnection.Serve`
(`ControlConnection.cs:53`) then writes nothing because `Refusal` is null. Written first and proved not
vacuous: making `Serve` write an error when nothing was read turns it red
(`Expected: <empty> But was: <Content-Length: 69 ... "code":-32600,"message":"probe">`).

The boundary test (`ControlRequestFuzzTests.cs:160`) now draws its bytes once and, when a damage has cut them to
nothing, asserts `Is.Empty` with "a message cut to no bytes is not a request" instead of `Is.Not.Empty`. Every
other draw still has to be answered or refused, no limit or expectation moved, and the counts afterwards
(`answered`, `refused`, and every header-block and content length round both limits) are untouched: they are
taken before the send, or only on framed draws, which are never empty.

**Evidence.** The seed that found it is green: `CsCheck_Seed=8HKkXFIRDgy3` over
`Serve_OfManyRequestsAtTheHeaderAndContentLimits_AnswersEachInsideThemAndRefusesEachPast` passes in 633 ms. It
is that seed's own draw that the new branch catches: with the branch's assertion turned round to
`Is.Not.Empty`, the same seed fails on exactly the case the gate reported, "header block 257, content 65537,
length error -2, as framed False, damaged at 1425887568 with C0". The fast gate is GREEN in 61.1s and the full
gate `pwsh -NoProfile -File scripts/check.ps1 -Full` is **GREEN in 917.8s** (build 24.7s, tests (all) 887.0s,
guard scan 6.2s).

**Looked at, not only tested.** `econ serve scenarios/core-load.json` in its own run folder, then a named-pipe
client that connected and closed having sent nothing, then `econ call world:tick` → `{"result":{"tick":0}}`,
`econ call world:step` → `{"result":{"tick":1}}`, `econ call host:stop` → exit 0 and "Served
'engine:core-load' to tick 1. Pass." The real host takes an empty connection and goes on serving.

`src/Economicon.Session` is unchanged: the decision below found the host right as it stands. No test was
removed, renamed or skipped, so the change adds no line to Notes for review.

### Decision: should a damage never empty a message, or should the test name the empty draw? (T14, 2026-12-17)

**Options:**
- *Make `MessageDamage.CutShort` never empty a message* (e.g. cut at `1 + (where % (bytes.Length - 1))`). Its
  remarks say "a damage divides by the length it is given, so the bytes handed to one are never empty", which
  is about its input, not its output; nothing in the helper promises a non-empty result. The cost is that it
  is shared by six fuzz tests (`tests/Economicon.Core.Tests/MessageDamage.cs`, used by
  `ControlRequestFuzzTests`, `PeerMessageFuzzTests`, `SessionStartClaimFuzzTests`, `CommandLogFuzzTests`,
  `FailureBundleFuzzTests`, `ReplayFuzzTests`), and for all of them zero bytes is a real input worth drawing:
  a file of no bytes is a file a replay or a bundle can be handed. `FailureBundleFuzzTests.cs:102` and
  `ReplayFuzzTests.cs:110` assert `read + refused == cases`, which holds over an empty draw because an empty
  file is refused — `FailureBundleRefusalTests.cs:151` says so directly (`IsABundle` of no bytes is false). It
  would also leave a one-byte message with no cut to make.
- *Name the empty draw in the one test whose claim it breaks.* Only the boundary test asserts a response per
  case, and only a stream has a zero-byte input that means "the client said nothing" rather than "the file is
  empty". Every other fuzz test keeps the draw, and this one keeps it too, with the expectation that is true
  of it.

**Sources:** the code read in this session: `MessageDamage.cs`, `ControlRequestReader.cs:93-130`,
`ControlConnection.cs:53-65`, the five sibling fuzz tests' assertions, `FailureBundleRefusalTests.cs:149-157`;
the gate's own failure above and the seed run that reproduces it in 177 ms.

**Chosen:** name the empty draw. The host is right — a connection carrying no bytes is not a request, and
answering one would mean writing an error to a client that asked nothing — so the test's claim is what had to
be stated correctly. Weakening the damage would quietly take the zero-byte input away from five other fuzz
tests that do want it, which is a bigger change to what the suite covers than the one wrong expectation it
would paper over.

**Follow-up noticed (not this goal's).** The first full-gate run of this session came back red on
`Economicon.Render.Tests.FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
(frame 4.333 ms against 8 × 0.614 ms of CPU to submit). It passes three times out of three on its own and the
second full gate is green: the ratio it asserts falls when the whole suite runs beside it and the CPU's part
of the frame inflates, where the number recorded with the test was 0.14 ms on an idle PC. Nothing on this
branch touches the renderer. Left for the owner: the threshold is a performance budget, so only he moves it.

## Finish: the gates at the hand-over (2026-12-17)

**Here: GREEN.** `pwsh -NoProfile -File scripts/check.ps1 -Full` on the branch head `f217f1d2` — **GREEN in
935.8s** (build 44.3s, tests (all) 885.6s, guard scan 5.9s), with the 14 "Notes for review" lines listed in
summary.md, each already carrying its reason in the task entry above.

**The game repo: GREEN, unchanged.** `../tradegame-game` on its own `main` with nothing modified, its
`scripts/check.ps1` run with `EngineRoot` pointed at this worktree: GREEN in 6.2s (build 1.9s, fast tests
4.1s, guard scan 0.2s), and `git status --short` empty afterwards.
`dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot` prints this worktree, so the override took.

**CI on the branch head: one job red, on a test this branch does not touch.** Run 50059452883 over
`f217f1d2`: `check (ubuntu-latest)`, `check (windows-latest)`, `native-aot`, `multi-peer (ubuntu-latest)` and
`multi-peer (windows-latest)` all green; `check (macos-latest)` **red**, `compare-trails` red as its
consequence, and `multi-peer (macos-latest)` cancelled by the hosted queue.

The macOS failure is a per-case stopwatch in a content fuzz test:

```
Of_AnyDefFileAtAll_BindsItOrReportsEveryFaultWithPackFileAndLine
  CsCheck.CsCheckException : Set seed: "cc_xeTOeYeN3" (0 shrinks, 1,555 skipped, 10,000 total)
  ----> NUnit.Framework.AssertionException : the load took 00:00:01.7549923 on ... (482 bytes)
```

`DefSetFuzzTests.PerCase` is a flat `TimeSpan.FromSeconds(1)` per case
(`tests/Economicon.Content.Tests/DefSetFuzzTests.cs:31`), and it is the one CI limit that does **not** read
`ECONOMICON_CI_TIMEOUT_SCALE`, which the macOS job sets to 3. One load of a 482-byte def file took 1.75 s on
the runner.

**Not this branch's doing, as far as the code goes.** `git diff origin/main` is empty for
`tests/Economicon.Content.Tests/DefSetFuzzTests.cs`, `src/Economicon.Content/DefSet.cs` and
`src/Economicon.Content/DefBinder.cs`, and for `tests/Economicon.Content.Tests/Things.cs`, the registry the
timed load is given. The same seed over the same test passes here in 42 s for all 10,000 cases (about 4 ms a
case, three hundred times under the limit); the full gate above ran it green too. The macOS `check` job on
`main`'s own head an hour earlier (run 50049561290) took 39 min and passed; this one took 45 min and its test
step 2,490 s, so the runner was slower than the one that passed.

**Not re-run, and not fixed here.** `gh run rerun` is outside the command set this session may use and needs
the owner. Scaling the per-case limit by `ECONOMICON_CI_TIMEOUT_SCALE` on CI would be the obvious fix, but it
loosens a check, which the workflow doc keeps for the owner, and this is the second review round, where the
skill adds no further tasks. It goes to the owner in the summary under *Before you merge*: one re-run of the
macOS job settles whether it is the runner or something real, and `compare-trails` goes green with it, as the
three trails that did arrive are already byte-identical.

### CI came back green on the same tree (2026-12-17)

The finish commit `7f9118a7` (goal files only — progress.md, status.md, summary.md, the epic's status.md; no
source, test or workflow file differs from `f217f1d2`) started run 50069914789, and **all eight jobs passed**:
`check` on ubuntu, windows and macos, `native-aot`, `multi-peer` on all three, and `compare-trails`. The
macOS `check` job that was red an hour earlier is green over the same code, which settles the per-case
stopwatch failure as the hosted runner and not this branch. Nothing was re-run by hand and no limit was
moved. The *Gates* item of goal.md is met in full; the summary's "needs owner" note is withdrawn, and the
flat one-second per-case limit that does not read `ECONOMICON_CI_TIMEOUT_SCALE` stays in the follow-up list.
