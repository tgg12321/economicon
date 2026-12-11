# Progress

## 2026-12-09: Planned 10 tasks

Planned from `goal.md` (approved), `docs/design/2026-12-04-engine-design.md` §9 (the `econ` verbs, exit codes,
run artifacts, hitch capture, bounded output) and §4.5 (many worlds on one pool), against the code that is on
`main` today: `Economicon.Cli` (`Program.Run` with its in-process overloads, `ExitCode`, `EconJsonContext`,
`DiagRun`'s run folder and `CreateNew` rule, `BenchCommand` and its baselines), `Economicon.Sim`
(`IModule`, `ModuleVersion`, `WorldBuilder`, `World` with per-system times, `WorldSystemTimes`) and
`Economicon.Core` (`JsonLinesLog`, `MetricSampler`, `MetricJson`, `Profiler`, `ZoneRecord`, `ChromeTrace`).

**Ten tasks, not eight.** The goal has nine *Done when* items across two formats, four verbs and three M1
lanes it waits on. Three of the ten (T8, T9, T10) exist only because the goal splits waiting work out and
*Approach* step 6 plans it last; the hitch spike is its own task because *Risks and unknowns* says so
("Plan each spike and its implementation as separate tasks", for context size). The seven unblocked tasks
each carry at most five acceptance criteria.

**Trace from tasks to outcomes** (every outcome is covered, and every task traces back):

| Outcome | Tasks |
|---------|-------|
| Module catalog and scenario files | T1 |
| Assertions by one selector | T3, T8 (entity components) |
| Run folders and the report | T2 |
| Verbs, exit codes and help | T4, T9 (sweep's codes) |
| Hitch capture | T5 (spike), T6, T9 (a zone's thread) |
| A mod can use it | T7, T9 (TestMod's sweep) |
| [waits] Sweeps | T9 |
| [waits] Benchmarks and the shipped scenario | T10 |
| Gates | no task: `finish-goal` runs the full check, the `../tradegame-game` check and CI once at the end (the plan-goal rule against tasks that only re-run gates) |

**What the lanes owe this goal** (*Approach* step 0's blocking rule, state at planning time, 2026-12-09):

- `m1-world-schedule`: **on `main`** (merged, `d844294`). The world, its per-system times, modules and the
  metric sample per tick are there.
- `m1-table-stores-hashing`: **not on `main`** yet - in flight on `goal/m1-table-stores-hashing`. The goal's
  own precondition (*Approach* step 0) is that this child and `m1-world-schedule` are both on `main` before
  work starts, so no task is pre-marked blocked for it; T1 can be built without stores, and T2 (the hash
  trail in `report.json`) and T3 (store selectors) need it. The first session of each merges `origin/main`
  first and, if the stores are still not there, marks its task blocked with "waits on
  `m1-table-stores-hashing` reaching main" per that rule.
- `m1-entities`, `m1-jobs`, `m1-acceptance`: **not on `main`**. T8, T9 and T10 carry that wait in
  `blocked_by` already, which is why `status.md` says `slowed`.

**Known API additions the tasks will need** (allowed with a reason, `quality/protected-paths.txt` marks the
declared API files `open`): `World` exposes each system's ID and phase but not its module, which
`report.json` has to attribute time by - T2 adds that accessor to `Economicon.Sim` and declares it in
`PublicAPI.Unshipped.txt`. T10 changes `.github/` for the NativeAOT `econ run` check.

**Follow-ups found while planning** (not tasks, per *Keep the goal the size it was approved at*): none yet.

## 2026-12-09: T1 - the module catalog, the one entry point and the scenario file

`econ run <scenario>` exists: it reads a scenario file, builds its world from the modules a catalog has for
the ones the file names, and runs its ticks. Everything that is not a scenario is refused before anything is
built, with exit code 2 and a message naming the file and the field or position.

**What changed**

- `src/Economicon.Cli/ModuleCatalog.cs` (public), `CatalogedModule.cs`: the modules a run may name, each as
  its ID, its version and the code that makes one. `ModuleCatalog.OfTheEngine` holds `diag:load` and
  `engine:schedule-load` and nothing else.
- `src/Economicon.Cli/Program.cs`: one entry point,
  `Run(args, output, error, time, ModuleCatalog catalog)`, which every verb that runs a scenario goes through.
  The older overloads call it with the engine's catalog, so the binary and `econ diag`'s in-process overload
  are unchanged. `run` joined the dispatch; the unknown-verb line now lists it.
- `src/Economicon.Cli/ScenarioFile.cs` with `ScenarioJson`, `ScenarioModuleJson`, `ScenarioSettingsJson`,
  `ScenarioAssertionJson` (the file's shape, read through `EconJsonContext`) and `ScenarioModule`,
  `ScenarioSettings`, `ScenarioAssertion` (the scenario itself).
- `src/Economicon.Cli/RunCommand.cs`: the verb. The world is built with the least of each instrument it can
  hold, because nothing reads them yet; T2 gives the run its folder, `log.jsonl` and `report.json`.
- `src/Economicon.Sim/ModuleVersion.cs`: `TryParse`, the one text spelling of a version read back.
- `src/Economicon.Core/NamespacedId.cs`: `ReasonItIsNotAnId` is public, so a reader of external data can say
  which part of an ID is wrong rather than only that it is wrong.
- `scenarios/diag-load.json`, published beside the binary; `docs/formats/scenario-file.md`.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.4s` (build 10.8s, fast tests 8.8s, guard scan 0.7s).
- `tests/Economicon.Cli.Tests/RunCommandTests.cs`, 36 cases: one per refusal reason
  (`Run_WithAnEmptyFile_ExitsTwo`, `Run_WithTextThatIsNotJson_ExitsTwo`,
  `Run_WithJsonThatIsNotAnObject_ExitsTwo`, `Run_WithNoFormatVersion_ExitsTwo`,
  `Run_WithAFormatVersionThisEngineDoesNotRead_ExitsTwo`, `Run_WithARequiredFieldMissing_ExitsTwo`,
  `Run_WithAFieldTheFormatDoesNotHave_ExitsTwo`, `Run_WithAFieldOfTheWrongType_ExitsTwo`,
  `Run_WithATickCountUnderOne_ExitsTwo`, `Run_WithASeedOutsideTheRangeItHolds_ExitsTwo`,
  `Run_WithNoModules_ExitsTwo`, `Run_WithAScenarioNameThatIsNotNamespaced_ExitsTwo`,
  `Run_WithAModuleIdThatIsNotNamespaced_ExitsTwo`, `Run_WithAModuleVersionThatIsNotThreeNumbers_ExitsTwo`,
  `Run_WithASettingOutOfRange_ExitsTwo`, the three assertion-shape cases), the two catalog refusals
  (`Run_WithAModuleTheCatalogDoesNotHave_ExitsTwo_NamingThatModuleAndItsVersion`,
  `Run_WithAModuleAtAVersionTheCatalogDoesNotHave_ExitsTwo_NamingBothVersions`),
  `Run_WithOneModuleRefused_RunsNoTickOfTheOtherModule` (nothing ticks before a file is accepted whole),
  `Run_WithAModsModuleInTheCatalog_RunsTheScenarioThatNamesIt`,
  `Run_WithAModsModuleThroughTheBinarysCatalog_ExitsTwo_NamingTheModuleAndItsVersion`,
  `Run_TwiceWithOneCatalog_BuildsTheModuleAgainForEachRun`, `Run_WithTheScenarioTheEngineShips_RunsIt`.
- `tests/Economicon.Sim.Tests/ModuleVersionTests.cs`: 22 cases over `TryParse`, including the round trip.
- `git grep -i testmod -- src`: no output. No engine file names TestMod; the mod reaches the path only through
  a catalog a test hands in (`ModuleCatalog` with `new TestMod.WorkshopModule()`).
- Looked at by hand, not only through the tests (`dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll`):
  - `run scenarios/diag-load.json` -> `Ran 'engine:diag-load': 10 ticks of 10 systems, seed 1.`, exit 0.
  - a file naming `testmod:mod` 2.1.0 -> `Scenario 'test:by-hand' of '...' names module 'testmod:mod' 2.1.0,
    which this program does not have. It has: diag:load 1.0.0, engine:schedule-load 1.0.0.`, exit 2.
  - the same file at `diag:load` 1.1.0 -> `... names module 'diag:load' 1.1.0, and this program has 1.0.0. A
    scenario runs on the exact version it names.`, exit 2.
  - a format-2 file carrying a field this format does not have -> `'formatVersion' is 2, and this engine reads
    format 1.`, exit 2 (the version is refused as a version, not as a strange field).
  - `"ticks": true` -> `line 6, position 15 ($.ticks): The JSON value could not be converted ...`, exit 2.
  - `frobnicate` -> `Unknown command 'frobnicate'. Commands: bench, diag, info, run`, exit 2.

### Decision: what form does the module catalog take? (T1, 2026-12-09)

**Options:** (a) A list of module *instances*, as `econ diag`'s in-process overload already takes
(`Program.Run(..., params ReadOnlySpan<IModule> mods)`): the shortest thing that works, and one instance can
register into many worlds, since every module in the repo builds its parts inside `Register`
(`src/Economicon.Cli/DiagModule.cs:48`, `testmods/TestMod/WorkshopModule.cs:49` both do
`new ...(builder.Profiler, builder.Metrics, builder.Log)`). (b) A list of *factories*, `Func<IModule>`, one
module made per world. (c) Reflection over the loaded assemblies for `IModule` implementations, as a plugin
host often does.
**Sources:** design section 4.1 ("One simulated world ... owning everything its ticks touch, so many worlds
run in one process sharing nothing mutable", mirrored in `src/Economicon.Sim/World.cs:7`); design section 4.5
and goal.md, *Performance*, row 2 (a sweep of 32 worlds on one pool, T9); `.claude/rules/determinism.md`
("No static mutable state ... All state belongs to a `World`; many worlds run in one process"); design
principle 8 and the NativeAOT job, which rule out (c) - reflection over assemblies is exactly what NativeAOT
trims away, and `IModule`'s own documentation already says nothing is found by reflection
(`src/Economicon.Sim/IModule.cs:8`).
**Chosen:** (b), factories. A sweep (T9) runs many worlds on one pool in one process; with (a), a module that
kept anything in its own object - which nothing in the repo does today, but a mod may - would silently share
it between those worlds, and that is a determinism bug no test here would catch. A factory makes the
per-world boundary explicit at the one place a module enters a run, costs one lambda per catalog entry, and
leaves `econ diag`'s instance overload untouched. The catalog calls each factory once when it is built, to
read the module's own ID and version, so a catalog entry can never disagree with the module it makes; a
version written beside the factory by hand could. (c) is out under principle 8.

### Decision: which project hosts the scenario runner and the catalog? (T1, 2026-12-09)

**Options:** (a) `Economicon.Cli`, beside `BenchCommand` and `DiagRun`. (b) `Economicon.Sim`, with the world.
(c) `Economicon.Testing`, which already holds what tests measure with.
**Sources:** design section 3's project diagram and section 5 ("Core and Sim read no wall clock ... background
threads come from the host"); `quality/BannedSymbols.Sim.txt`, which bans `Console` and the clock in
`<EconomiconSimTier>` assemblies; `src/Economicon.Cli/Program.cs:27`, where the host already hands in
`TimeProvider`; goal.md, *Agents decide* (default: `Economicon.Cli`), and *Owner decides* (a project the
diagram does not have needs the owner).
**Chosen:** (a) `Economicon.Cli`. A run reads a file, writes files and reads a clock, all of which a
simulation assembly may not do; the Cli is the host that already hands the world its clock, log and
instruments. (b) would need the ban lifted for file and console work, which is a departure from the design and
the owner's to decide. (c) is for what tests measure with, and a run is not a test. `Economicon.Sim` keeps
only what belongs to a module list: `ModuleVersion.TryParse`, beside the `ToString` it reverses.

### Decision: the scenario file's format and field names (T1, 2026-12-09)

**Options:** (a) JSON through a source-generated `System.Text.Json` context, unknown fields refused.
(b) JSON read by hand with `Utf8JsonReader`, every field pulled out field by field (what
`src/Economicon.Cli/BaselineEntry.cs:40` does for baselines). (c) TOML or YAML, which a human writes more
comfortably; both need a package.
**Sources:** https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/missing-members
(".NET 8 ... you can specify that all payload properties must exist in the POCO";
`[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]`, and a `JsonException` when a field does
not map); https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/required-properties
(the `required` modifier and `[JsonRequired]` both map to `JsonPropertyInfo.IsRequired`);
https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation ("By
default, both source generation modes ... are used if you don't specify one"; reflection-based serialization
"can break Native AOT apps");
https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonexception (`LineNumber` is "the zero-based
number of lines read before the exception", `BytePositionInLine` the bytes within that line); and an
experiment I ran this session (`tmp/t1-json-spike`, not committed) over fifteen inputs through a
source-generated context with `Disallow` and `required` set, which showed: a field the shape does not have ->
`The JSON property 'frobnicate' could not be mapped to any .NET member`, `Path` `$.frobnicate`; a nested one
-> `$.modules[0].extra`; a missing required property -> `was missing required properties including: 'name',
'seed'` naming the .NET type; a wrong type -> `Path` `$.ticks`, line and position; `-7` into a `ulong` and
`99999999999` into an `int` -> refused with the field's path; a trailing comma, a comment and a byte order
mark -> refused; and a *duplicate* field -> **accepted**, the last value winning.
**Chosen:** (a), JSON through `EconJsonContext` with `JsonUnmappedMemberHandling.Disallow` on every shape, no
package and no reflection. (c) needs a package the goal does not name, which is the owner's. (b) would give
the clearest messages but is a parser per format, and the goal says a scenario file, `report.json`, replays,
saves and bundles will all be read this way. Two things the experiment settled:
- **Required fields are checked by this code, not by `required` properties.** Every field of the shape is
  nullable, and the reader names what is missing itself (`'ticks' is missing.`), because System.Text.Json's
  own message names the .NET type and lists several fields at once - neither of which the author of a file
  can act on.
- **The format version is read first, from a `JsonDocument`, before the fields are deserialized.** Otherwise a
  file written for format 2 would be refused for the *field* that format 2 adds rather than for its version.
  Checked by hand above; the file is parsed twice, which happens once per run and has no budget.
- Field names are camelCase, as `EconJsonContext` already writes every other shape. The format is
  `formatVersion`, `name` (the scenario's own `pack:name` ID), `modules` (`id`, `version`), `seed`, `ticks`,
  `settings` (`checkpointInterval`, `hitchBudgetMicroseconds`, `hitchLimit`, `pageSize`), `assertions`
  (`hash` or `select` with `expected`, and `tick`). The hitch budget is whole microseconds, not `13.9`,
  because a tier-L number is never a `double` and `13900` has one spelling in every culture.
- A byte order mark is skipped before parsing: the experiment showed `0xEF` refused as a value, and an editor
  on Windows writes one by default into a file that is written by hand.
- A duplicate field is accepted, with the last value winning, as System.Text.Json has it. Noted as a
  follow-up below rather than a task: no reason in the goal reaches it.

### Decision: where shipped scenario files live, and how the formats carry a version (T1, 2026-12-09)

**Options for the folder:** (a) `scenarios/` at the repository root, published beside the binary.
(b) `content/scenarios/`, waiting for the content folders M3 brings. (c) Beside the baselines in
`benchmarks/`.
**Sources:** the repository's own layout rule (CLAUDE.md, *Layout*: `src/`, `tests/`, `quality/`, `scripts/`,
`work/`, `docs/`), where `benchmarks/baselines.jsonl` is the precedent for data a verb reads;
goal.md, *Done when*, item 8 and T10 (the NativeAOT CI job runs `econ run` on a shipped scenario file).
**Chosen:** (a) `scenarios/`, with an MSBuild `Content` item in `Economicon.Cli.csproj` copying it to
`scenarios/` beside the binary, so a published `econ` - the NativeAOT job's, the owner's - can be handed one
without anyone locating the repository. A mod ships its own scenarios in its own folder, which is what T7
does with TestMod. (b) invents a content folder M3 has not designed yet; (c) is for baselines a verb writes.

**How both formats carry a version:** a whole number in a field of its own, `formatVersion`, first in the file
and read before anything else (above). `report.json` carries the same field (T2), so one rule covers both and
a reader of either can refuse a format it does not know before it trusts a single field. The alternative -
a version in the file name, as `v2.json` - hides the version from anything that reads the bytes and was
rejected.

**Notes for review (reasons)**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `ModuleVersion.TryParse`, which the scenario reader
  needs to read a module list's versions and which belongs beside the `ToString` it reverses.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `NamespacedId.ReasonItIsNotAnId`, already written as
  a reason phrase for a caller to compose, now public because external data (a scenario file today, a replay,
  a save and a pack's defs later) names IDs as text and a refusal has to say which part is wrong.
- `tests/Economicon.Cli.Tests/DiagCommandTests.cs`: the unknown-verb test's expected line now lists `run`,
  because this task adds that verb to the one list the message is built from.

**Follow-ups noticed** (not tasks)

- A duplicate field in a scenario file is accepted, the last value winning, which is System.Text.Json's
  behaviour; refusing it would mean reading the object with `Utf8JsonReader` first. Nothing in the goal reaches
  it.
- `econ run` has no `--json` yet and prints one human line: T4 owns the bounded `--json` summary, T2 the run
  folder and the report, so the verb's own output is written once, there.
- A scenario cannot ask for more than one live entity ID (`RunCommand.MaximumLiveEntityIds`); no module in the
  repo spawns. T8 (entity selectors, waiting on `m1-entities`) is where a scenario would need it as a setting.
- An assertion's `tick` is carried but not yet checked against the run's tick count; T3 owns that refusal.

## 2026-12-09: T2 waits on `m1-table-stores-hashing`, and with it every remaining task

No task was worked this session. T2 is marked blocked with "waits on `m1-table-stores-hashing` reaching
main", which is exactly the case the planning entry above foresaw and `goal.md`, *Approach* step 0,
prescribes a blocked mark for.

**What was checked**

- `git branch --show-current`: `goal/m2-run-reports`, its own worktree.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 21.1s` (build 9.8s, fast tests 10.2s, guard scan 1.1s).
  The two notes for review are T1's declared-API lines, with their reasons in T1's entry above.
- CI on the branch: run 48360437203 (`docs: record T1, its decisions and the format`) is queued, not failed.
  The two older runs were cancelled by the superseding push, which *Orient* says does not count.
- `git fetch origin` then `git ls-tree -r --name-only origin/main -- src | grep -iE "store|hash"`: only
  `src/Economicon.Analyzers/HashCodeCall.cs` and `HashCodeInSimLogicAnalyzer.cs`. No store, no world hash, no
  hash trail on `main`. `origin/main` is `bdeed76` and is already merged into this branch, so there is nothing
  to merge in.
- `goal/m1-table-stores-hashing`: all nine of its tasks pass and its `status.md` reads "In final review before
  it comes to you", so the work exists but has not reached `main`. `gh pr list` shows one open pull request
  (`goal/m1-ci-hash-compare`, #12); the stores lane has none yet.

**Why T2 cannot be built now**

T2's third acceptance criterion puts "the hash trail (the world hash at every checkpoint tick and at the last
tick, each with its tick)" in `report.json`. A world has no hash on this branch: `World`
(`src/Economicon.Sim/World.cs`) exposes the seed, the systems, their phases and their times, and
`IWorldPart` (`src/Economicon.Sim/IWorldPart.cs`) names a store as a part a later child brings. The hash, its
fixed byte form and the trail ring are the stores lane's own T3, T7 and T8.

Writing a second hash here was rejected without a task: it would duplicate a finished, reviewed
implementation, and the two would have to be reconciled the moment the lane lands - against `goal.md`,
*Risks and unknowns* ("Use the shapes that shipped, not the ones guessed here, and follow the blocking rule in
*Approach*, step 0"). Building T2 without the trail and leaving the task half-done was also rejected: the
report format is read by every later M2 child and is costly to change once they build on it, and the module
attribution T2 adds to `Economicon.Sim` lands in the same files the stores lane changes.

**Every other task is unworkable too, so the goal is `stuck`**

T3 (store selectors) needs the stores themselves as well as T2. T4 depends on T2 and T3, T5 on T2, T6 on T5,
T7 on T3 and T4; T8, T9 and T10 already carry their own lane waits (`m1-entities`, `m1-jobs`,
`m1-acceptance`). Nothing in the plan has all of its `depends` passing. T5 (the hitch spike) was weighed and
left: its record has to name the report writer's flush path and the types the implementation adds, which T2
defines, so measuring now would be re-decided after T2 and the stores merge.

Per *Approach* step 0 the orchestrating session restarts the autopilot when `m1-table-stores-hashing` reaches
`main`; the first session after that merges `origin/main`, clears T2's `blocked_by` and builds it.

**Follow-ups noticed** (not tasks): none this session.

## 2026-12-09: Merged `origin/main` (m1-world-schedule, m1-table-stores-hashing, m1-ci-hash-compare, m4-gpu-spike)

- `Program.cs`: both verbs kept, `run` (this goal) and `hash-trail` (main); the unknown-verb line lists all
  five, in alphabetical order: bench, diag, hash-trail, info, run.
- `DiagCommandTests.UnknownVerb_ListsTheCommands` and the slow
  `EconProcessTests.UnknownVerb_ExitsTwo_WithTheUsageMessageOnStandardError_AndNothingOnStandardOutput`
  expect that five-verb line: the merge changes the message both of them pin. (The process test still read
  `bench, diag, info` on this branch before the merge, so T1's `run` verb had left it stale.)

## 2026-12-10: Merged `origin/main` (M1 complete, M3 content packs, defs binding, rules compile, M2 field images)

- `Program.cs`: main's `content` and `rules` verbs kept beside this goal's `run`; the unknown-verb line lists
  all seven alphabetically (bench, content, diag, hash-trail, info, rules, run). Main's `rules` usage line
  stays in its own `Rules` method.
- `DiagCommandTests.UnknownVerb_ListsTheCommands` and `EconProcessTests.UnknownVerb_...` pin that seven-verb
  line: the merge changes the message both of them check.
- `NamespacedId.ReasonItIsNotAnId`: main's form (public, takes `ReadOnlySpan<char>`) kept with this branch's
  summary; the branch's `string` entry in `PublicAPI.Unshipped.txt` is dropped, since a string converts to
  the span and every caller (scenario file, defs, hash trail sections) compiles unchanged.
- `RunCommand`: main's `WorldBuilder` now requires `Jobs` and `ChunkSize`; `run` hands its world a scheduler
  of the default job threads (profiler sized to match) and the jobs-load chunk size, as `diag` does.

## Merge hygiene (orchestrator note, 2026-12-10T16:13Z)

Three lanes merge into main in parallel. Put any new benchmark scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` partial, and keep edits to shared lists (engine suite scenario list, PublicAPI files, baselines.jsonl, .github/macos-gate.slnf) to appended lines.

## 2026-12-10: T2 - a run folder with report.json, log.jsonl and trace.json

`econ run <scenario>` now leaves a folder of its own under the runs folder it was given (`--runs`, `runs` by
default), holding `report.json` with everything the run learnt, `log.jsonl` with every line the ticks wrote,
and `trace.json` when `--trace` asked for one. The format is documented in `docs/formats/report-file.md`,
with the list of fields two runs of one scenario may differ in.

**What changed**

- `src/Economicon.Cli/RunFolder.cs`: the run folder, its ID and its files. `econ diag`'s own run folder now
  goes through it (`DiagRun`), so the ID rule and the never-overwrite rule live in one place.
- `src/Economicon.Cli/RunFiles.cs`: the three names a run folder holds.
- `src/Economicon.Cli/TickTimes.cs`: the times a report reads its median, 99th percentile and maximum off,
  as a fixed set of buckets (decision below).
- `src/Economicon.Cli/RunReport.cs`: the report writer. It writes the head before the first tick, each
  checkpoint's hash as the tick closes, and the rest when the run ends, putting its bytes on the stream
  whenever it holds 4 KiB (decision below). `MostBytesBuffered` is what it reports of itself, which T6's
  10,000-hitch test reads.
- `src/Economicon.Cli/ScenarioRun.cs`: one run of one scenario - build the world, advance a tick and record
  what it cost, finish and answer the exit code. `MetricRange.cs` is the three numbers a series comes to;
  `RunError.cs` is an engine error with its tick, system and module.
- `src/Economicon.Cli/RunCommand.cs`: the verb's command line (`--runs`, `--trace`) and its human output.
- `src/Economicon.Sim/World.cs`: `GetModule(order)`, which the report attributes a system's time by, and
  `StateHashNow()`, the world's state as one number at a tick its `HashInterval` does not hash - the run's
  last tick, and (T3) a tick an assertion names. `HashTrail.HashOfTheStoresNow` gathers the store hashes into
  a run taken once with the ring, so neither allocates.
- `docs/formats/report-file.md`: the format, its fields, how the times are taken, and what may differ.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 36.5s` (build 26.2s, fast tests 8.7s, guard scan 1.6s).
- `tests/Economicon.Cli.Tests/RunReportTests.cs`, 14 cases: the folder and its files
  (`Run_OfAScenarioThatPasses_LeavesAFolderOfItsOwnHoldingTheReportAndTheLog`,
  `Run_TwiceUnderOneClockThatStandsStill_LeavesAFolderForEachRun`), the report's head
  (`Report_OfARunThatPassed_SaysItsFormatTheEngineAndTheScenarioWithItsModulesAndSettings`), the times by
  module (`Report_OfARunThatPassed_TimesTheWholeTickAndEverySystemByItsModule`), the metrics summary, the
  trail at every checkpoint and at the last tick
  (`Report_OfARunThatPassed_HoldsTheWorldsHashAtEveryCheckpointAndAtTheLastTick`,
  `Report_OfARunWhoseLastTickIsNoCheckpoint_HoldsThatTicksHashAllTheSame`), the log's tick and system per
  line, the trace written only when asked, two runs leaving the same bytes
  (`Run_TwiceOfOneScenario_LeavesTheSameLogBytesAndTheSameReportButForWhatMayDiffer`), and the engine-error
  path (`Run_OfAModuleWhoseSystemThrows_ExitsThree_WithTheReportNamingTheTickTheSystemAndItsModule`,
  `..._TimesTheTicksThatRanAndNoMore`, `Run_OfAModuleWhoseDependencyIsMissing_ExitsTwo_AndLeavesNoReport`).
- `tests/Economicon.Cli.Tests/TickTimesTests.cs`, 14 cases over the buckets: the nearest rank, the exact
  maximum, the one-part-in-128 bound, a reading per bucket, a negative reading refused, 100,000 readings
  through a fixed set of buckets, and `Add_AfterWarmUp_AllocatesNothing`.
- `tests/Economicon.Cli.Tests/RunFolderTests.cs`, 3 cases: a folder per run under a standing clock, the ID
  naming the second, and `CreateFile_OfANameTheFolderAlreadyHolds_Throws`.
- `tests/Economicon.Cli.Tests/RunAllocationTests.cs`:
  `AdvanceTick_AfterWarmUp_AllocatesNothingOnTheThreadThatRunsTheTick` - 0 bytes a tick over 400 measured
  ticks of `diag:load` (10 systems, 100 metric series, 100 log lines a tick) with the report recording and a
  checkpoint on every tick.
- `tests/Economicon.Sim.Tests`: `StateHashNow_AtATickTheIntervalDoesNotHash_GivesWhatThatTickWouldHaveRecorded`,
  `StateHashNow_Called_LeavesTheTrailAsItWas`, `StateHashNow_AfterWarmUp_AllocatesNothing`,
  `GetModule_OfEverySystem_NamesTheModuleThatRegisteredIt`.
- Looked at by hand, not only through the tests
  (`dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll run .../scenarios/diag-load.json --runs tmp/t2/runs --trace`):
  exit 0, `Ran 'engine:diag-load': 10 of 10 ticks of 10 systems, seed 1. Pass.` and the folder it wrote.
  The folder held `log.jsonl` (1,000 lines, each with its `tick` and `system`, the first
  `{"world":1,"tick":0,"system":"diag:system0",...,"message":"Step reached"}`), `trace.json` (10,100 zones)
  and `report.json`: `formatVersion` 1, engine `Economicon` contract 0, the scenario with `diag:load 1.0.0`
  and its settings, a hash trail of tick 0 and tick 9 both `e4f564b215f1ab88` (the load registers no store of
  its own, so only the world's entity-ID store is hashed and nothing writes it), `pass` true, `tickTimes`
  median 174,079 ns with the first tick's JIT as the maximum at 12,038,600 ns, ten systems each attributed to
  `diag:load` in phase `Update`, 100 metric series in name order from `diag:system0.series0`, and no errors.

### Decision: how are the median, 99th percentile and maximum computed with bounded memory? (T2, 2026-12-10)

**Options:** (a) Keep every tick's time and sort at the end, which is what `econ bench` does
(`src/Economicon.Cli/ScenarioMeasurement.cs:61`, an array of `MeasuredTicks`): exact nearest rank, and memory
that grows with the run - 8 bytes a tick a series, so a million ticks of `core-load`'s twelve systems is
104 MB, and the run length is the scenario's to choose. (b) A log-linear histogram of fixed size, as
HdrHistogram and Prometheus' native histograms keep latencies: each power of two split into a fixed number of
buckets, so a bucket is never wider than one part in that number of the times in it, with the count bounded
by the value range and not by how many readings there are. (c) A streaming estimate of the quantiles alone:
constant memory, but what a rank-error sketch bounds is the rank and not the value, which the DDSketch
abstract below is explicit does "not preclude arbitrarily large relative errors".
**Sources** (all read this session): HdrHistogram's own page
(https://hdrhistogram.github.io/HdrHistogram/, which http://hdrhistogram.org/ is only a frameset for) - "The
memory footprint is fixed regardless of the number of data value samples recorded, and depends solely on the
dynamic range and precision chosen", "Value precision is expressed as the number of significant digits in the
value recording", and for its example of three significant digits "Value quantization within the range will
thus be no larger than 1/1,000th (or 0.1%) of any value". Prometheus' native histograms
(https://prometheus.io/docs/specs/native_histograms/) - the bucket limits are
"`(2**2**-n)**i`" for a schema *n*, "Larger schema numbers correspond to higher resolutions. Schema *n* has
half the resolution of schema *n*+1", with schema 20 "corresponding to a growth factor from bucket to bucket
of only ~1.000000661": the same powers-of-two-split-into-buckets layout, with the resolution a number the
instrument chooses. The DDSketch abstract
(https://arxiv.org/abs/1908.10693) - of the rank-error sketches, "the emphasis has been on bounding the rank
error of the sketch while using little memory", and "rank error guarantees do not preclude arbitrarily large
relative errors", which is the reason to want a bucket width stated as a share of the value. And this repo's
own nearest-rank rule and its reason
(`src/Economicon.Cli/ScenarioMeasurement.cs:95`, work/m1-measurement/progress.md, T7). Measured here: the
buckets are 7,296 longs, 58,368 bytes a series, which for `core-load`'s twelve systems and the whole tick is
759 KB whatever the run's length, against (a)'s 104 MB for a million ticks.
**Chosen:** (b), with 128 buckets a power of two and the readings under 128 ns kept exactly. A percentile is
the nearest rank over the buckets - the same rule `econ bench` follows, so a run's numbers and a benchmark's
mean the same thing - and the number reported is the longest time its bucket holds, clamped to the longest
reading, so a report never says a tick was faster than it was and is never more than one part in 128 (0.78 %)
over. The maximum is kept as it was measured, because the hitch line is judged against the worst tick. (a)
was rejected for the memory, which the goal's own `sweep-load` of 32 worlds multiplies by 32; (c) for having
no bound on the value a report would print. `econ bench` keeps (a): its tick count is fixed and small, and
its baselines are recorded against exact numbers.

### Decision: what names a run folder, and what keeps two runs apart? (T2, 2026-12-10)

**Options:** (a) The second the run started and six random hexadecimal digits, which is what `econ diag`
already writes (`src/Economicon.Cli/DiagRun.cs`, m0-diagnostics). (b) A counter of the runs already in the
folder: shorter, but two processes writing the same folder would race for a number, and a sweep of 32 worlds
would have to coordinate. (c) A GUID: no race, but folders do not sort by time and nothing about the name
says when the run was.
**Sources:** `econ diag`'s own rule, in the repository since M0; the folder's own `FileMode.CreateNew` on
every file it writes, which is what makes a collision a failure rather than a silent overwrite.
**Chosen:** (a), lifted out of `DiagRun` into `RunFolder` so both verbs share one rule and T9's sweep gets it
free. Six digits are 16.7 million names in a second. Every file is created with `CreateNew`, so even a
collision writes over nothing: it fails. (b) was rejected for the race, (c) for losing the order.

### Decision: where does the report writer write, and when does it flush? (T2, 2026-12-10)

**Options:** (a) Build the report in memory and serialize it once at the end, which is what M0's trace and
metric writers do: simplest, and the one `goal.md`, *Approach*, already rejected - M0 measured those writers
holding over three times the file size (17.6 MB for a 5.5 MB trace). (b) Stream it with `Utf8JsonWriter` on
the thread that runs the ticks, flushing whenever the writer holds a file stream's buffer: the report's
pending bytes are bounded by that buffer and one entry, whatever the run's length. (c) Stream it from a
thread of its own, as `JsonLinesLog` writes its lines (`src/Economicon.Core/LogStreamWriter.cs`), so no flush
ever lands on a tick: a thread and a queue per run, which a sweep of 32 worlds multiplies by 32.
**Sources:** M0's measurement of the log's file write on the tick thread, 476 to 630 microseconds on an idle
NVMe (work/m0-diagnostics, quoted in `goal.md`, *Risks and unknowns*); `Utf8JsonWriter.BytesPending` and
`Flush`, which is what lets a writer say how much it is holding. Measured here, on the owner's PC while other
lanes ran: 200,000 ticks of `engine:schedule-load` with a checkpoint every tick took 5.10 s and 5.73 s,
against 4.97 s and 5.11 s for the same 200,000 ticks with one checkpoint - at most 3.1 microseconds a
checkpoint for the world's hash, the trail entry and its share of the flushes. The every-tick report was
8,322,126 bytes, so about 2,032 flushes of 4 KiB, and the writer never held more than one of them.
**Chosen:** (b), with a 4 KiB bound, the buffer a `FileStream` writes in, so a flush is one write of a full
buffer. Rejected (a) for the memory the goal already rejected it for, and (c) because a flush costs a tick
3.1 microseconds at worst and only once in about a hundred checkpoints, which buys no thread and no queue -
if T5's spike finds hitch writing needs one, that is where it is decided, and `m1-jobs`' off-thread log path
is there to reuse.

**Notes for review (reasons)**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `World.GetModule`, which the report attributes each
  system's time by (the design's *Profiling*: time per module), and `World.StateHashNow`, which names the
  state of a tick the world's hash interval does not hash - the run's last tick here, and a tick an assertion
  names in T3.
- `src/Economicon.Cli/Economicon.Cli.csproj`: `InternalsVisibleTo` for `Economicon.Cli.Tests`, as
  `Economicon.Core`, `Economicon.Sim` and `Economicon.Content` already have. A host reaches a run through
  `Program.Run` and a catalog alone, so the verb's own parts - the scenario it read, the report it writes,
  the buckets its percentiles come off, the folder it writes into - stay internal and their tests reach them
  here, rather than the Cli growing a public surface for its tests.
- `tests/Economicon.Cli.Tests/RunsFolder.cs`: `report.json` joins the files the helper will delete a run
  folder with; `RunCommandTests` now gives every run a runs folder of its own under the machine's temporary
  folder, because a run that gets past the file and the catalog writes one and must not write beside the
  tests.
- `tests/Economicon.Sim.Tests/WorldHashTrailTests.cs`: the fixture is `[NonParallelizable]`, because
  `StateHashNow_AfterWarmUp_AllocatesNothing` measures allocation and `Allocation.Measure` refuses a worker
  that may run another fixture beside it.

**Follow-ups noticed** (not tasks)

- A run's log has no limit on the lines a tick may write, where `econ diag`'s has one
  (`DiagRun.LogLinesPerTick`). The scenario settings `goal.md` lists do not include one, so a mod that logs
  without limit writes a large `log.jsonl`; nothing in the goal reaches it.
- The report's `errors` holds at most one entry, because a run stops at the first engine error. The field is
  a list because a sweep reports many worlds' (T9).
- A scenario whose modules cannot build a world leaves a run folder holding an empty `log.jsonl` and no
  report: the world needs the log before it can be built, so the folder exists before the build can fail.
  Documented in `docs/formats/report-file.md`.
- `World.GetSystem(order).ToString()` allocates, so naming the module of a failed system walks the schedule
  building strings. It happens once, on failure, outside any tick.

### T2, after the first gate run: the verb takes the thread count too

The first full-suite run after T2 went red, and not on a test of this task: a fast test of the renderer and
one of the entity chunks each took over the tier's 1 s. The cause was this task's own: every `econ run` test
built a job scheduler of `JobThreads.Default`, which is 31 threads on the owner's PC, and the fixture of
about fifty such runs had the whole fast suite contending for threads no scenario of them uses.

`econ run` now takes `--threads <count>`, the option and the validation `econ diag` already has
(`Program.IsAThreadCount`, now shared), and every test of the verb gives its run the one thread that calls
it. In isolation the verb's 55 tests take 977 ms together, 6 to 70 ms each.
`Run_WithTheThreadsItIsGiven_RunsTheScenarioOnThatManyThreads` covers the option and two more cases cover a
count under one and a count that is no number. T9 still owns the worker-thread *scenario setting* and the
proof that a run gives the same hash trail with 1 and with 8 threads.

`pwsh -NoProfile -File scripts/check.ps1` after it: `GREEN in 19.3s`, then `GREEN in 35.3s`.

**Follow-up noticed** (not a task): the fast tier's 1 s per-test limit misses now and then while the owner's
game and the other lanes are on the PC, on tests nothing in this goal touches
(`DrawQuadAndReadFrame_FrameAfterFrame_AllocatesNothing` at 1.0 s,
`Remove_FromInsideAChunk_FailsSayingToRecordOnTheSystemsOwnThread(8)` at 1.1 s,
`On_ASmallTarget_ReportsTheFenceWaitMethodAndBothTimesOfEveryMeasuredFrame` at 1.2 s,
`Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn` at 1.2 s,
`Section_WrittenTwiceInOneProcess_HoldsTheSameLines` at 1.0 s - a different pair each run, and the same
suite green either side). A per-test wall-clock limit on a PC the owner games on is a check that only holds
on a quiet machine, which the workflow doc says is the wrong kind of check; whether it should be measured
some other way is the owner's call, not this goal's.

## 2026-12-10: T3 - claims about the world hash and about table-store values, through one selector

A scenario now says what its run must come to, and the run answers: `assertions` holds claims about the
world hash at a tick and about one value of the world's state at a tick, named by a selector
(`pack:name/row/field`). Every claim is in `report.json` with what was expected, what was there and whether
it held; a run whose claims all hold exits 0 and one with a claim that did not exits 1. A claim about state
the world does not have is refused before a single tick runs, naming the selector and the part that is wrong.

**What changed**

- `src/Economicon.Cli/StateSelector.cs`: the selector, `pack:name/row/field`, and the one place that says
  why a text is not one, naming the part.
- `src/Economicon.Cli/ScenarioAssertion.cs`: the file's claim, now checked as far as the file alone can - the
  selector's form, the hash's sixteen digits, the tick against the run's length.
- `src/Economicon.Cli/ScenarioAssertions.cs`: every claim resolved against the world that answers them, and
  the walk that answers the claims of a tick. `JudgedAssertion.cs` is one resolved claim and what it came
  to; `AssertedKind.cs` is which of the three kinds of value it is (a hash, a whole number, an exact
  fraction), which says how it is read from the file and written into the report.
- `src/Economicon.Cli/ScenarioFile.cs`: the claim fields are read into those forms; a claim's tick defaults
  to the run's last.
- `src/Economicon.Cli/RunReport.cs`: the `assertions` array, after `pass`.
- `src/Economicon.Cli/ScenarioRun.cs`: claims resolved before the report is opened, judged as each tick
  closes, and the exit code they earn (an engine error still wins).
- `src/Economicon.Cli/RunCommand.cs`: a refused claim exits 2 with its message, and the verb prints a page of
  the claims that did not hold and then how many there were in all.
- `src/Economicon.Sim/World.cs`: `StoreCount` and `GetStore(order)`, so whatever names state can walk a
  world's stores; `src/Economicon.Sim/TableStore.cs`: `ColumnCount` and `ColumnTypeAt` are public, which is
  how a selector knows a field is there and what type it holds.
- `docs/formats/scenario-file.md`: the selector, how an expected value of each field type is written, what a
  claim is judged against, and the two new refusal reasons. `docs/formats/report-file.md`: the `assertions`
  array and the example.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 27.7s` (build 17.9s, fast tests 7.9s, guard scan 1.9s).
  Its one note for review is T2's declared-API line, with this task's two additions reasoned below.
- `tests/Economicon.Cli.Tests/ScenarioAssertionTests.cs`, 21 cases: a claim that holds and the report entry
  it leaves (`Run_WithAClaimOnATableFieldThatHolds_ExitsZero_AndTheReportHoldsTheClaim`), one that does not
  (`..._ExitsOne_AndTheReportHoldsBothValues`), a claim at a tick of its own judged as that tick closed
  (`Run_WithAClaimAtATickOfItsOwn_JudgesItAsThatTickClosed`, `..._ThatDoesNotHold_ExitsOne`), a field of
  exact fractions read as a decimal (`Run_WithAClaimOnAFieldOfExactFractions_ReadsItsValueAsADecimal`,
  `..._ThatDoesNotHold_ExitsOne`), the world hash written from one run and claimed by the next
  (`Run_WithAClaimOnTheWorldHashTheRunReaches_ExitsZero`,
  `Run_WithAClaimOnAWorldHashTheRunDoesNotReach_ExitsOne_AndTheReportHoldsBothHashes`,
  `Run_WithAClaimOnTheWorldHashAtACheckpointTick_IsJudgedAgainstTheTrail`), a claim an engine error never
  reached (`Run_WithAClaimAtATickAnEngineErrorNeverReached_ExitsThree_AndTheClaimHoldsNoValue`), the printed
  page and total (`Run_WithMoreFailedClaimsThanAPageHolds_PrintsAPageOfThemAndTheTotal`), one case per part
  of a selector the world has to have (`Run_WithAClaimOnStateTheWorldHasNot_ExitsTwo_NamingTheSelectorAndThePart`:
  a store, a row, a field, a store that is no table), one per expected value the field cannot hold
  (`Run_WithAnExpectedValueTheFieldCannotHold_ExitsTwo_NamingTheSelector`: not a number, not even a number, a
  decimal for a field of whole numbers, a power of ten), and that such a scenario leaves no report and runs
  no tick (`..._LeavesNoReport`, `..._RunsNoTick`).
- `tests/Economicon.Cli.Tests/RunCommandTests.cs`, 12 new cases over what the file alone refuses: a selector
  of too few or too many parts, a store that is not namespaced, a row or a field that is not a whole number,
  a negative row, a hash that is not sixteen hexadecimal digits, a hash written as a hex literal, and a tick
  past the tick count or below zero.
- `tests/Economicon.Cli.Tests/RunAllocationTests.cs`:
  `AdvanceTick_WithAClaimOnEveryTick_AllocatesNothingOnTheThreadThatRunsTheTick` - 0 bytes a tick over 400
  measured ticks of a scenario that claims something of all 500 of them, half world hashes and half table
  fields.
- Looked at by hand, not only through the tests
  (`dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll run tmp/t3/diag-claims.json --runs tmp/t3/runs --threads 1`),
  a scenario claiming the hash of tick 5 (right) and of the last tick (wrong): exit 1,
  `Ran 'test:by-hand': 10 of 10 ticks of 10 systems, seed 1. Fail.`,
  `Claim 'hash' at tick 9: expected 0000000000000000, was e4f564b215f1ab88`,
  `1 of 2 claims did not hold, 1 of them listed.` The report held
  `"assertions": [{"select":"hash","tick":5,"expected":"e4f564b215f1ab88","actual":"e4f564b215f1ab88","pass":true},
  {"select":"hash","tick":9,"expected":"0000000000000000","actual":"e4f564b215f1ab88","pass":false}]`
  and `"pass": false`, with the trail's tick 5 and tick 9 both `e4f564b215f1ab88` - the same hash the claim
  was judged against. The three selector refusals by hand, through the binary's own catalog:
  `it claims 'nope:store/0/0', and the world has no store 'nope:store'. It has: engine:entity-ids.`,
  `it claims 'engine:entity-ids/0/0', and store 'engine:entity-ids' is not a table store: a selector names a
  row and a field of a table.`, each exit 2.

### Decision: what text form names one value of a world's state? (T3, 2026-12-10)

**Options:** (a) A slash-separated path of three parts, `pack:name/row/field`, as JSON Pointer names a value
inside a document: the store's ID, the row, the field. (b) A bracketed query over a root, as JSONPath writes
one (`$['testmod:stock'][1][0]`), which is the shape a general query language takes. (c) Named fields rather
than numbered ones (`testmod:stock/1/crates`), which reads better than a number.
**Sources** (both read this session): RFC 6901, JSON Pointer - "A JSON Pointer is a Unicode string ...
containing a sequence of zero or more reference tokens, each prefixed by a '/' (%x2F) character" (section 3),
with an array index as "'0', or digits without a leading '0'" (section 3), and the escaping rule that makes
the separator usable in a name: "'~' needs to be encoded as '~0' and '/' needs to be encoded as '~1' when
these characters appear in a reference token" (section 3). On a pointer that names nothing, section 7: "A
pointer that references a nonexistent value" is an error condition, and "This specification does not define
how errors are handled. An application of JSON Pointer SHOULD specify the impact and handling of each type of
error." RFC 9535, JSONPath - a query is "root-identifier segments" (section 2.1.1) beginning with `$`
(section 2.2.1), a child segment "selects zero or more children of a node" (table 1), and a selector that
names nothing is not an error: "Nothing is selected, and it is not an error, if the index lies outside the
range of the array" (section 2.3.3.2), a missing member "selects nothing if there is no such member value"
(section 2.3.1.2), and "An empty nodelist is a valid query result" (section 2.1.2). In this repo: a field
image already names a column by its number
(`src/Economicon.Sim/GridStoreImage.cs`, `GridStoreImage.Of(..., NamespacedId store, int column)`), and a
table store's columns have numbers and no names at all (`src/Economicon.Sim/TableStore.cs`: the constructor
takes `params ReadOnlySpan<Type> columnTypes`, and `ColumnTypeAt` is the only thing that names one).
**Chosen:** (a), with the nonexistent-value rule taken from JSON Pointer and not from JSONPath: a selector
that names a store, a row or a field the world has not is refused before any tick, naming the part that is
wrong, because a claim nothing can answer would otherwise read as a claim that held - exactly the mistake a
scenario exists to catch. No escaping is needed, since `/` is in neither a `pack:name` ID
(`src/Economicon.Core/NamespacedId.cs`: letters, digits, `_`, `-`, `.` and one colon) nor a whole number, so
the three parts can never be ambiguous. (b) was rejected for now: its shape is for selecting many nodes, and
`m2-queries-watches` can grow this one into it the way JSONPath's own segments do - a row becomes a range or
a star, a field becomes a list - without the scenarios written against this form having to change. (c) was
rejected because nothing registers a column name: adding one is a change to every store a module registers
and to the save format, which is not this goal's, and a mod would still have to read the number to know what
it registered.
**To change it later:** one reader (`StateSelector.ReasonItIsNotASelector`), the cases that hold it, and the
documented form.

### Decision: how is a claim's expected value written, and which claims are there? (T3, 2026-12-10)

**Options for the value:** (a) The field's own type says how it is written: a JSON whole number for a field of
counts, a JSON decimal for a field of exact fractions, read by `NumberText`, which is what a def file's
numbers are read by. (b) The raw 64 bits of the value as a whole number, which needs no decimal reader and is
exactly what the store holds - a price of 1.5 would be written `6442450944`. (c) The value as a JSON string in
the text the engine prints it in, compared as text.
**Sources:** `src/Economicon.Core/NumberText.cs`, already in the repo for exactly this job - "Every digit is
read over whole numbers, so `0.1` arrives at the same step on every machine, and a text no value can hold is
refused naming the reason rather than quietly rounded. This is the inverse of `Fixed64.ToString`: the text
that prints is the text that reads back" - with `TryParseWhole` and `TryParseFixed64` giving the reason a text
was refused (`NumberTextFault`, `SaidPlainly`); `src/Economicon.Content/DefBinding.Values.cs:133`, where a
def file's numbers go through the same reader; `src/Economicon.Core/Fixed64.Display.cs`, whose ten places are
"the fewest that gives every one of the 2⁶⁴ values its own text".
**Chosen:** (a). A claim is read as the type of the field it is about, so `{ "select": "testmod:prices/0/2",
"expected": 1.5 }` means the price a person would write, the report prints the same text back, and no claim is
rounded into holding or out of it. A value of the wrong shape for its field - text, a boolean, a decimal where
the field holds counts, a power of ten - is refused before any tick, naming the selector and what the field
holds. (b) was rejected because a scenario is written and read by hand and by a mod: a price as
`6442450944` is unreadable and a typo in it is unnoticeable. (c) was rejected because it makes every claim a
string, so the report would print counts as text too, and a reader could not tell a number from a name.
**The claims there are:** equality alone, of the world hash and of one selected value. Nothing in this goal's
own scenarios needs another: `core-load` and TestMod's scenario both say what the world must come to, which
is an equality, and the hash trail is what proves a run is the run it was. A range or a bound would be a
claim whose failure is a judgement call, and `m2-queries-watches` is where a watch over many rows is designed.
**To change it later:** one reader (`ScenarioAssertions.Expected`) and the report's writer
(`RunReport.WriteTheValue`), plus whatever scenarios had been written in the other form.

**Notes for review (reasons)**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `World.StoreCount` and `World.GetStore(int order)`,
  which is how anything that names state walks a world's stores - here to say which stores a world has when
  a selector names one it has not, and in ordinal ID order so the same number is the same store on every
  machine; and `TableStore.ColumnCount` and `TableStore.ColumnTypeAt`, which is how a selector knows a field
  is there and which type its expected value is read as. Both were already there for the engine's own use
  (`ColumnTypeAt` was internal, for field images) and are what a mod needs to be reached by a selector.

**Test changes (reasons)**

- `RunCommandTests`: the two assertion-shape cases from T1 held the placeholder selector
  `diag:widgets/0/built`, which this task gives a form; they now hold `diag:widgets/0/1`, so each still fails
  for the reason it names (both a hash and a selector; a selector with no expected value) and not for the
  selector's form, which has twelve cases of its own.

**Follow-ups noticed** (not tasks)

- A claim about a tick an engine error never reached is in the report with `actual` null and `pass` false.
  That is honest, but a reader has to know that a run which exited 3 says nothing about those ticks; whether
  the report should mark them "not reached" rather than "did not hold" is a wording question for whoever
  writes the `--json` summary (T4).
- A world's stores can be listed through `World.StoreCount` now, but no verb lists them: a scenario whose
  selector names the wrong store is told what the world has, and nothing else is. `econ inspect`
  (`m2-snapshots`) is where listing them belongs.
- Two claims about one tick are judged in the order the file wrote them, which costs a comparison delegate
  once per run at setup. A scenario of very many claims would sort them faster with keys, which nothing
  reaches.

## 2026-12-10: T4 - one table the binary dispatches by, which `econ help` prints, and `econ run --json`

Every verb of `econ` is now an entry in one table, and that table is both what `Program` looks a verb up in
and what `econ help` prints. A verb that runs and a verb help names are the same list by construction - the
drift a help text kept beside a dispatch has is no longer available. `econ run` answers in JSON too, with
both its lists bounded, and the run that broke leaves files a tool can read.

**What changed**

- `src/Economicon.Cli/Verbs.cs`: the table. One `CommandVerb` per verb - name, summary, what it takes, its
  options, the exit codes it can leave behind and the code that runs it - in ordinal order of the names, plus
  the file formats this goal defines with their versions.
- `src/Economicon.Cli/CommandVerb.cs`, `VerbOption.cs`, `VerbExit.cs`: one verb, one option, one exit code.
  `CommandVerb.Usage` is built from the name, what the verb takes and its options, so a verb's usage line and
  the help entry for it are the same text.
- `src/Economicon.Cli/VerbHost.cs`: what a verb is handed - the writers, the clock, the module catalog, and
  the things only a host knows (a mod's module, its benchmark scenario, its trail section, its def types).
  The five public `Program.Run` overloads now each fill in their own field of it and call one dispatcher.
- `src/Economicon.Cli/Program.cs`: the switch over verbs is gone. One lookup in the table, and a word the
  table has not is answered with the names it does have.
- `src/Economicon.Cli/InfoCommand.cs`, `RulesCommand.cs`, `DiagCommand.cs`: `info`, `rules` and `diag` moved
  out of `Program` into verbs of their own, so `Program` is the dispatcher and nothing else. Pure moves; the
  usage lines they print now come from the table's entry.
- `src/Economicon.Cli/HelpCommand.cs`, `HelpReport.cs`, `FileFormat.cs`: the verb. `--json` is the table
  serialized through the source-generated context; without it the same facts are printed for a person.
- `src/Economicon.Cli/JsonAnswer.cs`: how every verb ends a `--json` line - the one byte, never the writer's
  or the platform's newline. `info`, `rules`, `help` and `run` all go through it now.
- `src/Economicon.Cli/RunSummary.cs`, `RunClaims.cs`, `RunErrors.cs`, `FailedClaim.cs`: what `econ run --json`
  prints. Both lists are cut to the scenario's `pageSize` with the total beside them.
- `src/Economicon.Cli/AssertedValue.cs`: how a claimed value is written for a reader, in one place now, so
  the printed line and the JSON summary say a value the same way (it was private to `RunCommand`).
- `src/Economicon.Cli/RunCommand.cs`: `--json`, and its usage line read from the table.
- `tests/Economicon.Cli.Tests/ThrowingModule.cs`: the throwing test module moved out of `RunReportTests` so
  two test classes share it, and it now writes a log line before it throws.
- `docs/formats/report-file.md`: what the verb prints, with the summary's example, and that `econ help --json`
  lists the verb's options and exit codes.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.0s` (build 16.7s, fast tests 9.4s, guard scan 6.0s).
  Its one note for review is T2's declared-API line; this task added no note of its own.
- `tests/Economicon.Cli.Tests/HelpCommandTests.cs`, 23 cases. The two lists are one list:
  `Run_OfAVerbTheTableNames_ReachesThatVerb_AndNotTheUnknownCommandLine` (one case per entry: handed its name
  and an option no verb has, the binary answers with that verb's own usage and never the unknown-command
  line, so an entry nothing dispatches fails it) and
  `Run_OfAWordTheTableHasNot_ExitsTwo_NamingEveryVerbTheTableHas`. Then
  `Help_WithJson_ListsEveryVerbOfTheTableInItsOrder`,
  `Help_WithJson_GivesEveryVerbItsSummaryOptionsAndExitCodes` (one case per verb),
  `Help_WithJson_GivesTheRunVerbEveryOptionItTakes`,
  `Help_WithJson_ListsTheFileFormatsWithTheirVersionsAndWhereTheyAreDocumented`,
  `Help_WithoutJson_PrintsEveryVerbWithItsOptionsAndItsExitCodes`,
  `Help_WithAnOptionItDoesNotKnow_ExitsTwo_NamingItsUsage`,
  `Help_WithJson_NamesTheEngineAndItsContractVersion`, `Help_WithJson_EndsItsLineWithTheOneByte`.
- `tests/Economicon.Cli.Tests/RunSummaryTests.cs`, 7 cases:
  `Run_WithJson_SaysWhatRanThatItPassedWhereItsFolderIsAndTheCounts`,
  `Run_WithJson_AndAClaimThatDoesNotHold_ExitsOne_AndNamesTheClaimWithBothValues`,
  `Run_WithJson_AndMoreFailedClaimsThanAPage_ListsAPageAndCountsThemAll` (5 failures, page of 2),
  `Run_WithJson_AndAnEngineError_ExitsThree_AndNamesTheTickTheSystemItsModuleAndTheMessage`,
  `Run_WithoutJson_SaysTheSameFactsAsTheJsonSummary`, `Run_WithJson_EndsItsLineWithTheOneByte`,
  `RunErrors_OfMoreErrorsThanAPage_ListsAPageAndCountsThemAll`.
- `tests/Economicon.Cli.Tests/RunReportTests.cs`, 2 new cases:
  `Run_OfAModuleWhoseSystemThrows_LeavesEveryFileOfTheRunFolderCompleteJson` (the report, the trace and every
  line of the log parse whole) and
  `Run_OfAModuleWhoseSystemThrows_HoldsEveryLineWrittenBeforeTheErrorIncludingTheFailedTicks` (ticks 0 to 3
  are all in the log of a run that broke on tick 3).
- Every exit code each verb can return has a test: `econ run` 0
  (`Run_WithAScenarioOfTheEnginesOwnModules_ExitsZero_AndSaysWhatItRan`), 1
  (`Run_WithAClaimOnATableFieldThatDoesNotHold_ExitsOne_AndTheReportHoldsBothValues`), 2
  (`Run_WithAnOptionItDoesNotKnow_ExitsTwo_AndPrintsTheUsage` and the file, module and selector refusals of
  T1 and T3), 3 (`Run_OfAModuleWhoseSystemThrows_ExitsThree_...`); `econ help` 0
  (`Help_WithoutJson_...`, `Help_WithJson_...`) and 2 (`Help_WithAnOptionItDoesNotKnow_...`).
- Looked at by hand, through the binary, not only the tests
  (`dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll`):
  - `help` prints all eight verbs with their options, their meanings and their exit codes, then the two file
    formats with `format 1` and the file each is described in.
  - `help --json` lists `["bench","content","diag","hash-trail","help","info","rules","run"]` and
    `[{"name":"report.json","formatVersion":1,"documented":"docs/formats/report-file.md"},
    {"name":"scenario file","formatVersion":1,"documented":"docs/formats/scenario-file.md"}]`, exit 0.
  - `sweep` (no such verb): `Unknown command 'sweep'. Commands: bench, content, diag, hash-trail, help,
    info, rules, run`, exit 2.
  - `help --all`: `Usage: econ help [--json]. Got: econ help --all`, exit 2.
  - `run tmp/t4/claims.json --jsno`: `Usage: econ run <scenario> [--json] [--runs <folder>] [--threads
    <count>] [--trace]. Got: econ run tmp/t4/claims.json --jsno`, exit 2.
  - `run tmp/t4/claims.json --runs tmp/t4/runs --threads 1 --json` on a scenario of three wrong hash claims
    with `pageSize` 2, exit 1:
    `{"scenario":"test:by-hand","pass":false,"runId":"20261210-174636-670414","folder":"...","report":"report.json","seed":1,"ticksRun":10,"ticks":10,"systems":10,"assertions":{"total":3,"failed":3,"listed":[{"select":"hash","tick":0,"expected":"0000000000000000","actual":"e4f564b215f1ab88"},{"select":"hash","tick":5,"expected":"1111111111111111","actual":"e4f564b215f1ab88"}]},"errors":{"total":0,"listed":[]}}`
    - two of three listed, as the page size says, with the total beside them.
  - `econ` with no verb still prints what `econ info` prints.

### Decision: how do help and the dispatch share one table? (T4, 2026-12-10)

**Options:** (a) One array of entries, each holding the verb's name, its description and the function that
runs it; the dispatcher looks a name up in it and help prints the same entries. (b) Objects built per run - a
root command with its options and subcommands attached, parsed and invoked from that same tree, as
System.CommandLine works. (c) A help text kept beside the dispatch by hand, which is what the binary had
(the `Commands: bench, content, ...` line in `Program`'s unknown-verb message was written out separately
from the switch it described).
**Sources** (both opened this session): git's own `git.c` - `struct cmd_struct { const char *cmd; int
(*fn)(int, const char **, const char *, struct repository *); unsigned int option; };` with
`static struct cmd_struct commands[] = { { "add", cmd_add, RUN_SETUP | NEED_WORK_TREE }, ... }`, dispatched
by `get_builtin(s)` ("for (size_t i = 0; i < ARRAY_SIZE(commands); i++) { ... if (!strcmp(s, p->cmd)) return
p; } return NULL;") and listed from the same array by `list_builtins`, `is_builtin` and
`load_builtin_commands` - three readers, one table; that is option (a) in a shipped tool of this size.
Microsoft's System.CommandLine pages (https://learn.microsoft.com/en-us/dotnet/standard/commandline/ and
.../commandline/syntax) for option (b): a command is built up at run time
(`rootCommand.Subcommands.Add(sub1Command)`, `rootCommand.Options.Add(delayOption)`) and then
`rootCommand.Parse(args).Invoke()`; the library "lets you focus on writing your app code, since you don't
have to write code to parse command-line input or produce a help page", and an argument's name "is not used
for parsing, but it can be used for getting parsed values by name or displaying help". The pages never say
in so many words that help is generated from the parsed tree, so that part is an inference from their
examples and not a quotation.
**Chosen:** (a). A static array of `CommandVerb`, in ordinal order of the names, read by `Program.Dispatch`
and by `HelpCommand`. It needs no package (option (b) is one, which is the owner's decision, and the engine
reads no reflection-based serializer anyway, principle 8); it allocates nothing at startup, because the table
is a static readonly array rather than a tree built per process; and a verb's usage line, the help entry for
it and the name the dispatcher matches are one thing, so (c)'s drift cannot happen. (b)'s parsing was not the
point: each verb already parses its own options, and this goal needed the *list*, not another parser.
**To change it later:** one file (`Verbs.cs`) and the `HelpCommandTests` cases that hold the two lists equal;
the verbs themselves would not move.

### Assumption carried: `sweep` is not in the list yet

Done when, item 4 names `sweep` among the verbs help lists. The binary has no `sweep` verb until T9, and an
entry for a verb nothing dispatches is exactly what
`Run_OfAVerbTheTableNames_ReachesThatVerb_AndNotTheUnknownCommandLine` fails on. T9 adds the entry and the
verb together, which is the point of the table. The other three verbs the binary has and that item does not
name - `content`, `hash-trail` and `rules` - are listed, because the item's rule is "every verb the binary
has" and the parenthetical beside it was written before those verbs existed.

### Assumption carried: the error list's bound is proved at the type, not through a run

Done when, item 4 asks the bound on both printed lists to be proved "by a run with more of each than that
number". A run of `econ run` meets at most one engine error: the tick a system threw on ends the run
(`ScenarioRun.AdvanceTick` answers false and `RunCommand`'s loop stops), because the ticks after a broken one
mean nothing. So the failed-claim bound is proved through a run (5 failures, a page of 2) and the error
bound is proved at the type that applies it (`RunErrors_OfMoreErrorsThanAPage_ListsAPageAndCountsThemAll`,
5 errors, a page of 2), which is the same code path the run uses. T9's sweep is where a reader meets more
than one error in one report, and it will prove the bound end to end.

**Test changes (reasons)**

- `DiagCommandTests.UnknownVerb_ListsTheCommands` held the verb list as written-out text; it now reads
  `Verbs.Names`, because this task makes that table the only list of verbs there is, and the task adds `help`
  to it. A list written out beside the table is the drift the table exists to prevent.
- `RunReportTests.ThrowingModule` moved to a file of its own (same name, same namespace) so `RunSummaryTests`
  can use it too, and its system now writes a log line before it throws, which is what the new log test reads.

**Follow-ups noticed** (not tasks)

- `CommandVerb.Usage` is serialized into `help --json` as well, because it is a public getter. That is useful
  (a caller gets the usage line without assembling it), but it means the JSON holds the same facts twice,
  once structured and once as text. Whether to drop one is a reader's-convenience question for whoever adds
  the next verb.
- The claims a run never reached (an engine error stopped it) are in the summary's `failed` count with
  `actual` null. T3 noted that a reader has to know a run which exited 3 says nothing about those ticks; the
  summary's `ticksRun` beside `ticks` now says how far the run got, which is as far as this goal takes it.
  Marking such a claim "not reached" rather than "did not hold" is still open.
- `econ help` prints every verb in full; there is no `econ help <verb>` for one of them. Nothing in this goal
  needs it, and the list is 60 lines.

## 2026-12-10: T5 - the spike: a busy tick's zones, the ring it needs, and where a hitch is written

A throwaway prototype (`tmp/t5/Spike`, git-ignored, not committed) measured the three numbers T6 needs: how
many zones a tick of the busiest world this branch can build closes, how many a ring of each size loses, and
what writing one hitch costs the thread that ran the tick against handing it to a writer thread. It also
settled the one structural question T6 would otherwise have hit on its first test: `report.json` already has
an array open for the whole run (the hash trail), so the hitches cannot be a second one.

**The machine and what it was under**

AMD Ryzen 9 9950X3D, 16 cores / 32 threads, Windows 11 Pro 26200, .NET 10, Release build of the prototype.
The agent session runs inside the job that keeps it off the game's cores
(`scripts/agent-job.ps1`), so the prototype saw 16 logical processors, not 32. The PC was not quiet: the
processor was about 9 % busy across all cores, with Steam, a QEMU virtual machine, Chrome and a game resident.
Every number below is the median of 2,000 writes and was repeated three times; the medians moved by under 5 %
between repeats, so the load did not decide anything here.

**Zones a tick closes** (`Spike.dll zones`, 50 ticks of each world after warm-up, every tick the same count)

| World | Systems | Zones a tick | Where they come from |
|-------|---------|--------------|----------------------|
| `diag:load` (the busiest world the binary's catalog can build) | 10 | **1,010** | 100 steps a system, each a zone, plus the one the world opens around each system |
| `core-load` at the epic's size (100,000 entities, 1,108 chunks a tick, 8 worker threads) | 12 | **12** | one a system; its systems open no zone inside their chunks |

So the big world is not the busy one: `core-load` spends its tick in 1,108 parallel chunks that open no zones,
and `diag-load`, which exists to load the diagnostics, closes 84 times as many. 1,010 is the number to size
from, and all 1,010 land on the one thread that runs the systems.

**Zones one `diag:load` tick loses at a ring capacity** (`Spike.dll ring`, a fresh world per capacity)

| Capacity a thread | Closed | Held | Lost | Bytes a thread | A run on this PC (31 threads) | A sweep of 32 worlds |
|---|---|---|---|---|---|---|
| 128 | 1,010 | 128 | 882 | 4 KiB | 124 KiB | 4 MiB |
| 256 | 1,010 | 256 | 754 | 8 KiB | 248 KiB | 8 MiB |
| 512 | 1,010 | 512 | 498 | 16 KiB | 496 KiB | 16 MiB |
| 1,024 | 1,010 | 1,010 | **0** | 32 KiB | 992 KiB | 32 MiB |
| 2,048 | 1,010 | 1,010 | **0** | 64 KiB | 1.9 MiB | 62 MiB |
| 4,096 | 1,010 | 1,010 | 0 | 128 KiB | 3.9 MiB | 124 MiB |

(`ZoneRecord` is 32 bytes: a string reference, two `long`s and the thread number. The thread count is
`JobThreads.Default`, one fewer than the logical processors, which is 31 on the owner's PC and 15 inside the
agent job.)

**What a hitch costs to write** (`Spike.dll write` and `Spike.dll offthread`, 2,000 hitches each after 100
warm-up writes, three repeats; both paths flush at the 4 KiB bound `RunReport` already uses)

| Zones a hitch | Bytes a hitch | On the tick's thread (median / p99 / max) | Handed to a writer thread (median / p99 / max) |
|---|---|---|---|
| 12 (`core-load`'s tick) | 1,124 | 3.3 µs / 15.3-16.9 µs / 48.5-96.3 µs | 3.4 µs / 5.1-5.4 µs / 7.9-22.9 µs |
| 1,136 (a `diag:load` tick, ring-sized) | 100,785 | 299-317 µs / 611-658 µs / 4,529-4,796 µs | 74-103 µs / 407-420 µs / 4,850-4,997 µs |

Both paths allocate 0 bytes a hitch on the thread that writes (`GC.GetAllocatedBytesForCurrentThread` around
the measured loop, 0.0 B and 0.2 B a hitch - the 0.2 is one 64-byte object in 2,000 hitches, the measurement's
own). The writer thread never fell behind: 0 waits for a buffer over 2,000 hitches of either size, as
`LogStreamWriter`'s sixteen 64 KiB buffers predict.

### Decision: how big is the profiler's ring under hitch capture? (T5, 2026-12-10)

**Options:** (a) 1,024 zones a thread, the smallest power of two that holds the busiest measured tick.
(b) 2,048, twice the measured count rounded up to a power of two. (c) `TraceZonesPerThread`'s 16,384, which
`ScenarioRun` already uses when a trace is asked for.
**Sources:** the two tables above, measured in this session. `src/Economicon.Core/ZoneRing.cs`, read this
session: "Once full, each closed zone overwrites the oldest record, so a long run keeps its latest zones in
fixed memory and a zone costs the same from the first tick to the last" - a ring that overflows loses its
*oldest* records, which for one tick means the start of the tick. `src/Economicon.Cli/ScenarioRun.cs:40`,
`TraceZonesPerThread = 16_384`, "enough for a few hundred ticks of a world of a few dozen systems".
**Chosen:** (b), 2,048 zones a thread. (a) holds the busiest world this branch can build with 14 records to
spare - 1.4 % - so a world with one more system of `diag-load`'s shape would start losing zones, and what it
loses is the beginning of the tick, where the cause of a hitch usually is. (b) costs 64 KiB a thread, 1.9 MiB
for a run on the owner's 31 threads and 62 MiB for the 32-world sweep, which is under 0.1 % of what
`core-load`'s 100,000 entities and 65,536-row field store take, and it keeps the measured worst case at half
the ring. (c) was rejected: 16,384 is sized for a whole trace of hundreds of ticks, and a hitch needs one
tick; it would cost 15 MiB a run and 496 MiB for the sweep for records nothing reads.
**To change it later:** one constant in `ScenarioRun` and the test that holds a captured tick's zone count;
nothing outside the run reads it, because the report says how many zones a captured tick lost.

### Decision: where is a hitch written, and how does the writer flush while a world runs? (T5, 2026-12-10)

**Options:** (a) On the thread that ran the tick, as the tick closes, straight onto a stream that flushes at
the 4 KiB bound `RunReport` already holds itself to. (b) Handed to a writer thread of the hitch writer's own,
`LogStreamWriter`'s shape: the tick's thread copies the formatted bytes into a 64 KiB buffer and swaps a full
one for an empty one, and a thread of its own puts them on the file.
**Sources:** the third table above. `src/Economicon.Core/LogStreamWriter.cs`, read this session, for (b)'s
shape and its measured sizing - "M0 measured this size: a write to the stream per line or per tick costs more
than the lines themselves" (64 KiB buffers) and sixteen of them, because "with other work on every processor,
800,000 ticks waited for the writer 351 times with four buffers, 37 times with sixteen"
(work/m1-jobs/progress.md, T6). goal.md, *Risks and unknowns*, for what this has to beat: M0 measured the
log's file write on the tick's thread at 476 to 630 µs on an idle NVMe and unbounded on a slow disk.
**Chosen:** (a), on the thread that ran the tick. The reason is what the measurement shows about *when* the
cost lands: a hitch is by definition a tick that already passed the 13.9 ms budget, and writing its 1,136
zones there costs 299-317 µs, 2.2 % of that budget; at `core-load`'s 12 zones it costs 3.3 µs, which is 0.02 %.
(b) saves 225 µs of that median, but it buys nothing at the maximum - 4,850-4,997 µs against (a)'s
4,529-4,796 µs, so the worst case is the runtime and the operating system, not the file - and it costs a
thread and 1 MiB of buffers for every world, which is 32 threads and 32 MiB in the 32-world sweep design
section 4.5 calls a normal workload, against a pool that exists precisely so many worlds share threads. A
hitch is also rare by construction: the default limit keeps 64 of them in full and counts the rest, so the
cost is bounded per run and not per tick. (b) stays available and measured if a later goal finds a run where
hitch writing hurts: it is `LogStreamWriter`'s shape, and `m1-jobs` already moved the log's own file write
there.
**To change it later:** the writer the hitch goes to is one field of the capture; (b) would wrap it in the
hand-over above and change no caller. Nothing in the report's format depends on which thread wrote it.

### Decision: where in `report.json` do the hitches go, given the hash trail is already open? (T5, 2026-12-10)

`RunReport` keeps the `hashTrail` array open from before the first tick to the end of the run
(`src/Economicon.Cli/RunReport.cs`, `WriteTheHead`, `_trailIsOpen`), so a second array cannot be open beside
it: one `Utf8JsonWriter` on one stream writes one document, and a hitch arrives at an arbitrary tick.
**Options:** (a) The hitches stream to `hitches.jsonl` in the run folder as they are captured and are spliced
into `report.json`'s `hitches` array when the run ends, by copying the side file's bytes straight onto the
report's stream with each line feed turned into the comma between two entries; the side file goes when the
report is closed. (b) The hitches are kept in memory until the run ends. (c) The report's streaming section
becomes one array of per-tick entries carrying either a checkpoint hash or a hitch, so one array serves both.
**Sources:** measured in this session (`Spike.dll splice`): 10,000 hitches streamed out and spliced back in
left a 4,209,010-byte `report.json` that `JsonDocument` parses whole, with all 10,000 entries in order, the
first and last intact; the copy used a fixed 4,096-byte buffer, the report writer held 0 bytes pending at the
splice, and writing the 10,000 hitches, splicing the 4.2 MB and parsing it back took 165 ms in all, once per
run and outside every tick. The side file parses as 10,000 JSON lines on its own (checked line by line).
Two things the experiment settled about `Utf8JsonWriter`, neither of them documented in a way worth quoting:
a writer at the root refuses a second top-level object unless it is made with
`JsonWriterOptions { SkipValidation = true }`, and even then it puts a comma between them, so the hitch writer
calls `Reset()` after each line; and a writer that has written no value into an array adds no comma of its
own, which is what lets the raw bytes go on the stream behind it between `WriteStartArray` and
`WriteEndArray`.
**Chosen:** (a). It is the only one of the three that holds the goal's own bound - "the bytes the writer
buffers never exceed a fixed bound that does not depend on their number" - while the hitches are still inside
`report.json` where *Done when* puts them. (b) was rejected on the arithmetic: 10,000 hitches of the measured
100,785 bytes is 960 MiB, and M0's lesson was exactly this (its trace and metric writers held over three
times the file size, 17.6 MB for a 5.5 MB trace). (c) was rejected because `report.json`'s `hashTrail` is
shipped, tested and read by `m2-diff-bisect`, and burying the trail in a mixed array to save one temporary
file would cost every later child a format change.
**To change it later:** the splice is one method of `RunReport` and one file name in `RunFiles`; the report's
format would not move, because a reader sees the same `hitches` array either way.

### What T6 implements: the defaults, the names and the parts

**Defaults** (all four already in `ScenarioSettings`, confirmed or sized here):

| Number | Default | Why |
|--------|---------|-----|
| Hitch budget | 13,900 µs | design section 9's hitch line, unchanged |
| Hitches kept in full | 64 | 64 of the measured 100,785-byte worst case is 6.5 MB of report, under the 17.6 MB M0 saw one writer hold, and past it they are counted |
| Profiler ring under capture | 2,048 zones a thread | the decision above |
| Checkpoint interval | 100 ticks | T1's, unchanged |

**Names.** The scenario file needs no new field: `hitchBudgetMicroseconds` and `hitchLimit` are already in
`settings` (T1). `econ run` gets `--hitches` and `--no-hitches`: capture is on by default in a debug run as
the epic defines them, so the pair is what lets a Release run turn it on and a debug run turn it off. Both go
in `Verbs.cs` as `VerbOption`s, which is what `econ help` prints.

**The parts it adds:**

- `src/Economicon.Cli/HitchCapture.cs` - `internal sealed class HitchCapture : IDisposable`: the budget in
  nanoseconds, the limit, the side file's `Utf8JsonWriter`, and
  `TickClosed(long tick, long nanoseconds, Profiler profiler, ...)`, which writes the tick's zones when it is
  over budget and under the limit and counts it either way; `Captured` and `Total`.
- `src/Economicon.Cli/RunFiles.cs` - `Hitches`, `"hitches.jsonl"`: the file the hitches stream to while the
  run runs, gone when the report is closed.
- `src/Economicon.Cli/RunReport.cs` - `Hitches(HitchCapture)`: the budget, the limit, how many were captured
  and how many there were in all, then the `hitches` array spliced from the side file.
- `src/Economicon.Cli/ScenarioRun.cs` - a `HitchCapture?` field, the profiler's capacity from the ring size
  above when capture or a trace is on, `Capturing = writesTrace || capturesHitches`, and the call in
  `AdvanceTick` after the tick's own time is recorded.
- `src/Economicon.Cli/RunCommand.cs` and `Verbs.cs` - the two options.
- `src/Economicon.Core/Profiler.cs` - `ThreadCount`, `ZonesClosedOn(int thread)`, `RecordCountOn(int thread)`
  and `GetRecordOn(int thread, int index)`, because a captured tick's zones are the ones each ring closed
  during that tick, and the profiler exposes only the sum across rings today
  (`ZonesClosed`, `RecordCount`, `GetRecord(int)`). That is a declared public API change
  (`src/Economicon.Core/PublicAPI.Unshipped.txt`), which `check.ps1` notes for review; the reason is this
  line.
- `docs/formats/report-file.md` - the `hitches` section and `hitchCapture`.

**Follow-ups noticed** (not tasks)

- The ring is one capacity for every thread, and a tick's zones are not spread evenly: `diag-load` closes all
  1,010 of its zones on the thread that runs the systems, while a chunked world's workers close a few dozen
  each. A profiler whose calling thread has a larger ring than its workers would cut the 62 MiB of a 32-world
  sweep to a few MiB. That is an engine API change (`Profiler`'s constructor) that neither `m1-jobs` nor this
  goal needs, and the waste is bounded and small.
- `core-load`'s systems open no zone inside their chunks, so a hitch captured in the world the *Performance*
  table measures shows twelve zones - one a system - and not which chunk was slow. Zones inside a chunk are
  `OpenZone(string, in Chunk)`, which `ParallelDiagLoad` uses and `CoreLoadModule` does not; whether
  `core-load` should is a question for T10, where its bench scenario is built, and it would change what
  `core-load`'s own baseline measures.

## 2026-12-10: T6 - an over-budget tick in the report with the zones that were open in it

`econ run` now records every tick that goes over the scenario's hitch budget: the tick, what it took, the
profiler zones that were open in it and how many zones its rings had lost. Capture is on by default, as the
world's store access check is, and `--no-hitches` turns it off. Nothing about it allocates per tick, and the
bytes a run's writers hold do not grow with how many hitches there were.

**What changed**

- `src/Economicon.Cli/HitchCapture.cs` (new): the budget in nanoseconds, the limit, a writer of its own, and
  `TickClosed(tick, startedTimestamp, nanoseconds)`, which writes a tick over the budget with its zones
  while the capture is under its limit and counts it either way. Every tick moves the per-thread zone counts
  on, because the zones of a tick are the ones its threads closed while it ran. `CopyTheHitchesOnto` splices
  the lines of its own file onto the report's stream, each line feed becoming the comma an array wants.
- `src/Economicon.Cli/RunFiles.cs`: `Hitches`, `hitches.jsonl`, the file the hitches stream to while the run
  runs. It is spliced into `report.json` at the end and deleted with the run's dispose, so a run folder a
  reader sees never holds it.
- `src/Economicon.Cli/RunReport.cs`: `Hitches(HitchCapture?)` writes `hitchCapture` (budget, limit, captured,
  total) and the `hitches` array, whose brackets are the report writer's and whose entries are the capture's
  raw bytes. `null` and an empty array for a run that captured none.
- `src/Economicon.Cli/ScenarioRun.cs`: the capture, the profiler's ring at `HitchZonesPerThread` (2,048, T5's
  number) when hitches are captured, `Capturing = writesTrace || capturesHitches`, and
  `MostBytesBuffered` over both writers.
- `src/Economicon.Cli/RunCommand.cs`, `Verbs.cs`: `--hitches` and `--no-hitches`, which `econ help` prints.
- `src/Economicon.Core/Profiler.cs`: `ThreadCount`, `ZonesClosedOn`, `RecordCountOn` and `GetRecordOn`. The
  profiler could only answer the sum across its rings, and a hitch needs one thread's zones at a time.
- `src/Economicon.Core/Jobs/JobScheduler.cs`: `ThreadCount`, so whoever builds a profiler of a scheduler's
  chunks' zones can ask the scheduler how many threads it has.
- `docs/formats/report-file.md`: `hitchCapture`, `hitches`, what a hitch holds, and the two options.
- Test-only modules, which no engine file names: `SlowTickModule` (moves the clock on by the microseconds the
  test chose for each tick, so a tick is slow without the machine being slow) and `ChunkedZoneModule` (splits
  its work and opens a zone in each chunk).

**A bug this found and fixed**

`ScenarioRun` made its profiler for `JobThreads.Default` threads while handing the world a scheduler of
`--threads` threads. A zone opened inside a chunk is recorded under the thread that ran it, and the profiler
throws for a thread it was not made for, so `econ run --threads <more than the machine's default>` on a world
whose systems split their work would have ended as an engine error the moment hitch capture made zones
record - and capture is now on by default. The profiler is made for `jobs.ThreadCount`.
`Report_OfARunOfMoreThreadsThanTheMachinesDefault_HoldsTheZonesOfTheChunksOnEveryThread` catches it: with the
old line it exits 3 instead of 0 (checked by putting the old line back).

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 25.9s` (build 15.7s, fast tests 7.9s, guard scan 2.2s).
- Tests: `HitchCaptureTests` (11), `RunAllocationTests.AdvanceTick_WithEveryTickCapturedAsAHitch_AllocatesNothingOnTheThreadThatRunsTheTick`,
  `ChunkZoneTests.RecordsOn_EachThreadOfTheScheduler_...`, `...AThreadThatClosedMoreThanItsRingHolds_...`,
  `ZonesClosedOn_AThreadTheProfilerWasNotMadeFor_ThrowsNamingTheThread`,
  `JobSchedulerThreadTests.ThreadCount_OfASchedulerOfThatManyThreads_IsThatMany`.
- Each acceptance criterion against the test that proves it:
  1. the option, on by default, budget from the scenario -
     `Report_OfARunToldToCaptureNoHitches_...`, `Report_OfARunToldToCaptureHitches_...`,
     `Report_OfARunWhoseScenarioSetTheBudget_SaysThatBudgetAndCountsTheTicksOverIt`,
     `HelpCommandTests` (the verb's option list).
  2. a slow tick with its tick, duration and zones; ticks under the budget leave nothing -
     `Report_OfATickTheClockMadeSlowerThanTheBudget_HoldsItWithItsDurationAndItsZones`,
     `Report_OfARunWhoseEveryTickStayedUnderTheBudget_HoldsNoHitchAtAll`.
  3. zones lost - `Hitches_OfATickWhoseZonesDidNotFitTheProfilersRing_SayHowManyWereLost` (a ring of 2 and a
     tick of 5 zones: 3 lost, the latest 2 held).
  4. the limit and the bound - `Report_OfARunWithMoreHitchesThanTheLimit_...` (limits 3 and 0 over 8 hitches)
     and `MostBytesBuffered_OfARunOfTenThousandHitches_IsNoMoreThanOfARunOfAHundred` (limit 10,000; both runs
     under 8 KiB).
  5. zero bytes a tick with the report recording and hitch capture on, every tick captured -
     `AdvanceTick_WithEveryTickCapturedAsAHitch_...`, 400 measured ticks after 100 of warm-up.

**What an agent looked at, not only the tests**

A run by hand through the CLI, `diag:load` over 6 ticks with the budget at 1 microsecond, the limit at 2 and
`--threads 2`:

```
Ran 'test:hitchy': 6 of 6 ticks of 10 systems, seed 7. Pass.
```

`report.json`: `"hitchCapture": {"budgetMicroseconds": 1, "limit": 2, "captured": 2, "total": 6}`, two
hitches held, the first of them tick 0 at 8,678,600 ns with **1,010 zones and `zonesLost` 0** - exactly the
zone count T5 measured for this world, and none lost at the 2,048 ring T5 sized. Its last zone is
`{"name": "diag:system9", "thread": 0, "startNanoseconds": 5568200, "durationNanoseconds": 13600}`. The run
folder held `log.jsonl` and `report.json` and nothing else. The same scenario with `--no-hitches`:
`hitchCapture` null, `hitches` empty. `econ help --json` lists `--hitches` and `--no-hitches` under `run`.

**Notes for review this change adds**

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: the four `Profiler` members a hitch needs to read one
  thread's zones at a time, and `JobScheduler.ThreadCount` for the ring count a profiler of its chunks needs.

**Decisions**

T5's spike settled the three that mattered (the ring size, where a hitch is written, and where the hitches go
in the report); T6 implements them and adds none. Two choices it did make are below as assumptions in
questions.md (A6, A7).

**Follow-ups noticed** (not tasks)

- `--hitches` and `--no-hitches` both on one command line: the last one wins, which no test or document says.
  Every other pair of options in the binary behaves the same way, so this is the binary's rule and not this
  verb's; worth one line in the help format whenever one is written.
- A hitch's zones are read off the rings on the tick's thread, which is right while a tick is the only thing
  running. `econ sweep` (T9) runs many worlds on one pool, and each world brings a profiler of its own, so
  nothing is shared - but T9 should check that a sweep's hitches name the right threads.

## 2026-12-10: T7 - the mod ships a scenario of its own and reaches the whole run path

What changed:

- `testmods/TestMod/scenarios/stockroom.json`, the mod's own scenario file: format 1, name
  `testmod:stockroom-deliveries`, module `testmod:stockroom` 1.0.0, seed 11, ten ticks, settings of its own
  (checkpoint 5, budget 13,900 us, hitch limit 16, page size 10) and two claims on the mod's own table store
  by `testmod:` selectors - `testmod:stock/0/0` is 4 at the last tick and `testmod:stock/3/0` is 8 at tick 5.
  Nothing in it names C# code, and the mod wrote it against the documented format alone.
- `TestMod.csproj` publishes `scenarios/*.json` into `testmod/scenarios/` beside whatever binary references
  the mod, so the mod's files travel with the mod and never land among the engine's (decision below).
- `StockroomModule` registers one metric series, `testmod:crates`, through `ModuleBuilder.Metrics` - the same
  public instrument API the engine's own modules use - and its delivery system counts the crates a delivery
  brought in (10: one crate for the first shelf, two for the second, and so on). It had none before; the
  mod's other metric series belong to `WorkshopModule`, which cannot run without an engine module.
  `StockroomModule.Named` is new too, so a test names the module by the same constant the mod does.
- `docs/formats/scenario-file.md` says where a mod's scenarios live and that a scenario naming a mod's
  module runs only where a host has that module in the catalog.

Evidence:

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 40.9s` (build 23.9s, fast tests 14.5s, guard scan 2.4s).
- `tests/Economicon.Cli.Tests/TestModScenarioTests.cs`, five tests, one per acceptance item:
  `Run_WithTheScenarioTheModShips_AndTheModInTheCatalog_ExitsZero`,
  `..._AttributesTheModsSystemTimeToTheModsModule` (system `testmod:delivery`, module `testmod:stockroom`),
  `..._ListsTheModsMetricSeries` (`testmod:crates`, greatest and last 10, least 0),
  `Run_WithTheModsScenarioWhoseExpectedValueWasChanged_ExitsOne_AndNamesThatClaim`,
  `Run_WithTheModsScenario_AndTheCatalogTheBinaryRunsWith_ExitsTwo_NamingTheModAndItsVersion`.
- Red before green, measured: with the shipped file moved aside and the counter adding nothing, all five
  failed; with the file back and the counter still adding nothing, the metric test alone failed (`Expected: 10,
  But was: 0`). The existing `StockroomTests` allocation test and `RunAllocationTests` stay green, so the
  counter costs the tick nothing.
- `git grep -i testmod -- src`: no output. No engine file names the mod.

**What an agent looked at, not only the tests**

Three runs by hand at the command line. The mod's file through the `econ` binary's own catalog:

```
$ dotnet run --project src/Economicon.Cli -- run testmods/TestMod/scenarios/stockroom.json --runs tmp/t7/runs --json
Scenario 'testmod:stockroom-deliveries' of 'testmods/TestMod/scenarios/stockroom.json' names module
'testmod:stockroom' 1.0.0, which this program does not have. It has: diag:load 1.0.0, engine:schedule-load 1.0.0.
exit=2
```

The same file through a throwaway host under git-ignored `tmp/` that hands `Program.Run` a catalog of the
mod's module (eight lines, not committed), which is how a mod takes part until the mod loader exists:
`exit=0`, and its `report.json` (times trimmed):

```json
{
  "formatVersion": 1,
  "engine": { "name": "Economicon", "contractVersion": 0 },
  "run": { "id": "20261210-183841-aec5e2", "log": "log.jsonl", "report": "report.json", "trace": null },
  "scenario": {
    "name": "testmod:stockroom-deliveries", "seed": 11, "ticks": 10,
    "modules": [{ "id": "testmod:stockroom", "version": "1.0.0" }],
    "settings": { "checkpointInterval": 5, "hitchBudgetMicroseconds": 13900, "hitchLimit": 16, "pageSize": 10 }
  },
  "hashTrail": [
    { "tick": 0, "hash": "258e1bcb045b9f14" },
    { "tick": 5, "hash": "0d631ce3c1203a0d" },
    { "tick": 9, "hash": "19a577a355072972" }
  ],
  "pass": true,
  "assertions": [
    { "select": "testmod:stock/0/0", "tick": 9, "expected": 4, "actual": 4, "pass": true },
    { "select": "testmod:stock/3/0", "tick": 5, "expected": 8, "actual": 8, "pass": true }
  ],
  "tickTimes": { "ticks": 10, "medianNanoseconds": 4127, "maximumNanoseconds": 7306600 },
  "systems": [
    { "system": "testmod:delivery", "module": "testmod:stockroom", "phase": "Update", "medianNanoseconds": 1103 }
  ],
  "metrics": [{ "name": "testmod:crates", "last": 10, "least": 0, "greatest": 10 }],
  "errors": [],
  "hitchCapture": { "budgetMicroseconds": 13900, "limit": 16, "captured": 0, "total": 0 },
  "hitches": []
}
```

The mod's system time and the mod's metric series are in the report under the mod's own module and pack, with
nothing of the engine's in either list. The same file with its one expected value changed to 5:

```
Ran 'testmod:stockroom-deliveries': 10 of 10 ticks of 1 systems, seed 11. Fail.
Claim 'testmod:stock/0/0' at tick 9: expected 5, was 4
1 of 2 claims did not hold, 1 of them listed.
exit=1
```

The run folder held `log.jsonl` and `report.json` and nothing else; `log.jsonl` is empty, because the
stockroom's system writes no log lines.

### Decision: where does a mod's scenario file live, and how does it reach a run? (T7, 2026-12-10)

**Options:**
- *A folder of the mod's own, published under the mod's name* (`testmods/TestMod/scenarios/stockroom.json`
  published as `testmod/scenarios/stockroom.json`, through a `Content` item of `TestMod.csproj` with
  `CopyToOutputDirectory`). MSBuild carries a referenced project's content items into the referencing
  project's output, which is how the engine's own `scenarios/*.json` already reach `econ`'s output folder and
  the test assembly's (`src/Economicon.Cli/Economicon.Cli.csproj`, and `RunCommandTests`
  `Run_WithTheScenarioTheEngineShips_RunsIt` reads them from `AppContext.BaseDirectory`). Two packs' files
  cannot collide, and the mod's data travels with the mod's assembly, which is what a published mod will be.
- *Into the engine's `scenarios/` folder beside the engine's own.* One folder to look in, and the published
  layout is flatter - but two packs that both ship `stockroom.json` would overwrite each other silently, and
  the folder would stop saying who shipped what. The pack system (M3) keeps every pack's files under the
  pack's own folder for the same reason.
- *Not published at all: the test finds the file in the repository.* `Economicon.Content.Tests` copies
  `testmods/packs/**` that way. It would need no build wiring, but a scenario a mod ships has to be
  reachable where the mod is deployed, not only where it was built, and the engine's own scenarios already
  travel with the binary.

**Sources:** `src/Economicon.Cli/Economicon.Cli.csproj` (the engine's own `Content` item and its comment),
`tests/Economicon.Cli.Tests/RunCommandTests.cs:301-314` (the shipped-scenario test reading
`AppContext.BaseDirectory/scenarios`), `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj:30`
(the test packs copied by the test project), and the run itself: the five tests read the file from
`AppContext.BaseDirectory/testmod/scenarios/stockroom.json`, which only the mod's own project put there.

**Chosen:** the first. It costs five lines in the mod's project, matches how the pack system will lay out a
mod's files, and is the only one of the three where two mods can both ship a scenario of the same file name.

### Decision: which of the mod's modules does its scenario name, and what series does it register? (T7, 2026-12-10)

**Options:**
- *`testmod:stockroom` alone, with one metric series added to it.* The module needs no engine module, so the
  scenario names one module and the report's system and metric lists hold nothing but the mod's. Its table
  store is what the `testmod:` selector already reads in T3's tests.
- *`testmod:mod` (the workshop), which already registers two series.* It would need no new series - but it
  depends on `diag:load`, so the scenario would have to name an engine module too, the report's lists would
  mix the engine's systems with the mod's, and the module has no table store for a selector to read.
- *Both, plus `diag:load`.* Proves nothing the first does not, and makes the shipped file depend on an engine
  module's ID and version.

**Sources:** `testmods/TestMod/StockroomModule.cs`, `WorkshopModule.cs` (`DependsOn = [diag:load]`) and
`Workshop.cs` (the two series it registers); `src/Economicon.Core/MetricSampler.cs` and `MetricSeries.cs`
(a counter's sample is what the ticks since the last sample added, so the series reads 10 on a delivery tick
and 0 between two); the hand run's `report.json` above.

**Chosen:** the first, with `testmod:crates` added to the stockroom. goal.md asks for one series "if it has
none yet", and this module had none.

**Notes for review this change adds**

None. The two notes the check lists (`PublicAPI.Unshipped.txt` of Core and Sim) are T6's, with their reason
in that entry.

**Follow-ups noticed** (not tasks)

- The mod's scenario claims no world hash, only store values. A hash claim in a shipped file would have to be
  re-recorded whenever the engine's hashing changes, which is the owner's call on a golden file; T10's
  `core-load` file faces the same question.
- `log.jsonl` of this run is empty. Nothing is wrong with it - the stockroom writes no lines - but a mod
  proving the log path would need a module that logs, which `testmod:mod` does and T9's sweep could use.

## 2026-12-10 - T8: an entity's component claimed by the same selector

**What changed**

`origin/main` merged first (`m1-entities` and the M2 command work are on it; *Approach* step 0). Both
`PublicAPI.Unshipped.txt` conflicts were the union of two additive sides. Four tests of this branch were
updated for main's engine command step, which every world now runs first as `engine:apply-commands` of module
`engine:commands`: `WorldScheduleTests.GetModule_OfEverySystem_NamesTheModuleThatRegisteredIt` and
`GetModule_PastTheLastSystem_Throws`, `RunReportTests.Report_OfARunThatPassed_TimesTheWholeTickAndEverySystemByItsModule`
(11 systems now, the first the engine's) and `HitchCaptureTests.Report_OfATickTheClockMadeSlowerThanTheBudget_HoldsItWithItsDurationAndItsZones`
(the command step's zone closes first). None of them was weakened: each states the same fact about a world
that now has one more system.

Then T8 itself, in three pieces.

*The engine says what a component's values are made of.* `ComponentLayout.WhyNotHeld` already walked a
component type's fields to refuse one whose bytes a value does not fill; it now gives those fields back as
`ComponentField` (the type, the byte offset, the width, whether it is signed) in the same walk, so the one
reflection the engine does over a component type happens once at registration and never again. `Component`
carries them and adds three public members: `FieldCount`, `FieldTypeAt(int)` and
`TryReadField(EntityId, int, out long)`, which gives the field widened to 64 bits as its own type says (a
signed whole number keeps its sign, an unsigned one widens by zero, a `Fixed64` gives its step count, an
`EntityId` its bits) and false, with no value, when the entity is not alive in the world or its archetype has
not the component. `EntityTables.TryLocate` is the non-throwing lookup under it (`Locate` now calls it), so
nothing uses an exception to ask whether an entity is there.

*`EntityId.TryParse` and `EntityId.Form`.* `Parse` now calls `TryParse`, so the two cannot disagree about
what text is an ID, and the selector asks rather than catching.

*The selector names a row or an entity.* `StateSelector` carries an `EntityId?` beside its row. The middle
part of `pack:name/.../field` is a plain number for a table store's row and `slot#reuse` for a component's
entity; a `#` is what tells them apart, so no text is both. `ScenarioAssertions` splits into `OfATable` and
`OfAComponent` over one `TheStore` lookup, and `JudgedAssertion` gained `OfAComponentField` and a `Reached`
flag beside `Judged`: a claim may be reached and still hold no value, which is a claim about an entity that
was not in the world then.

*The entity bound became a scenario setting.* `ScenarioRun` had `MaximumLiveEntityIds = 1` with a comment
naming T8; it is now `settings.maximumEntities`, default 1 (the fewest an allocator is built with), least 1,
written into `report.json`'s settings block. A scenario whose modules spawn says how many it needs; one whose
modules spawn none pays for none.

**Evidence**

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 25.6s` (build 14.3s, fast tests 8.4s, guard scan 2.8s).

Tests, 36 new:

- `ComponentFieldTests` (15, `Economicon.Sim.Tests`): `FieldCount_OfAComponentOfOneWholeNumber_IsOne`,
  `FieldCount_OfAComponentOfAStruct_IsTheFieldsThatStructDeclares`,
  `FieldTypeAt_OfEachFieldOfAStruct_IsTheTypeThatFieldHolds`,
  `TryReadField_OfEachFieldOfAStruct_GivesThatFieldsOwnValue`,
  `TryReadField_OfFieldsOfEveryWidth_WidensEachAsItsOwnTypeSays` (one component of eight fields, every width
  signed and unsigned: a field read at the wrong width or signedness gives another number for at least one),
  `TryReadField_OfAFieldOfExactFractions_GivesItsStepCount`,
  `TryReadField_OfAnEntityThatWasRemoved_GivesFalseAndNoValue`,
  `TryReadField_OfAnEntityNothingEverSpawned_GivesFalseAndNoValue`,
  `TryReadField_OfAnEntityWhoseArchetypeHasNotTheComponent_GivesFalseAndNoValue`, and the two out-of-range
  cases of `FieldTypeAt` and `TryReadField`.
- `EntityIdTests` (9 more, `Economicon.Core.Tests`): `TryParse_OfTheTextAnIdPrints_GivesTrueAndAnEqualId` and
  eight cases of `TryParse_OfTextThatIsNotASlotAndAReuseCounter_IsFalseAndGivesNoId`, the same texts `Parse`
  throws for.
- `EntitySelectorTests` (15, `Economicon.Cli.Tests`): a claim on a component field that holds and one that
  does not, a claim on a second field, a claim on each of two entities, the seven refusal cases below, a
  claim on an entity the run never spawned (exit 1, `actual` null, named in the printed summary), the run
  that leaves no report, and the mod's two.
- `RunAllocationTests.AdvanceTick_WithAClaimOnAnEntitysComponentEveryTick_AllocatesNothingOnTheThreadThatRunsTheTick`:
  500 claims on one entity's component, 100 warm-up and 400 measured ticks, 0 bytes. The entity is on the
  mod's bench for the first ticks and gone later, so both the read and the look for one that is gone are
  measured.
- `RunCommandTests`: two more cases, an entity bound under one and a selector whose entity is not
  `slot#reuse`.

Each refusal, one test per part, all exit 2 before a tick runs: a component the world has not; a store that
is neither a table store nor a component, named either way (`engine:entity-ids`); a row named on a component;
an entity named on a table store; an entity no world can hand out alive; a field past the component's
fields; and a field holding an entity ID, which a claim's expected value cannot be.

**What an agent looked at, not only the tests**

A throwaway host under git-ignored `tmp/t8/` (nine lines, not committed) hands `Program.Run` a catalog of the
stand-in mod's `testmod:workbench`, whose entities carry its own two-field `testmod:order` component. The
claims are on the mod's component through the public API alone.

Four claims, the fourth on an entity the run never spawned:

```
$ dotnet run --project tmp/t8/host.csproj -- run tmp/t8/orders.json --runs tmp/t8/runs --json
{"scenario":"test:bench-of-orders","pass":false,...,"assertions":{"total":4,"failed":1,
"listed":[{"select":"testmod:order/9#1/0","tick":2,"expected":"1","actual":null}]},...}
exit=1
```

and its `report.json`, the claims and the settings block:

```json
"settings": { "checkpointInterval": 2, "hitchBudgetMicroseconds": 13900, "hitchLimit": 64,
              "pageSize": 20, "maximumEntities": 16 },
"assertions": [
  { "select": "testmod:order/0#1/0", "tick": 0, "expected": 1, "actual": 1, "pass": true },
  { "select": "testmod:order/0#1/1", "tick": 0, "expected": 0, "actual": 0, "pass": true },
  { "select": "testmod:order/2#1/0", "tick": 0, "expected": 3, "actual": 3, "pass": true },
  { "select": "testmod:order/9#1/0", "tick": 2, "expected": 1, "actual": null, "pass": false }
]
```

The first order asks for one widget and carries the tick it was placed on in its second field; the third asks
for three. With the fourth claim replaced by one about an order placed on tick 1, the same file exits 0:
`Ran 'test:bench-of-orders': 3 of 3 ticks of 2 systems, seed 11. Pass.`

The four refusals, by hand through the same host:

```
it claims 'testmod:order/0#0/0', and its entity '0#0' can never be alive in any world: a live entity's
  reuse counter is odd, and 0 is even.
it claims 'testmod:order/0#1/2', and component 'testmod:order' has fields 0 to 1, so it has no field 2.
it claims 'testmod:order/0/0', and store 'testmod:order' is an entity component: name an entity of it,
  'pack:name/slot#reuse/field', and not a row.
it claims 'nope:order/0#1/0', and the world has no store 'nope:order'. It has: engine:entity-ids,
  testmod:order.
```

all exit 2.

### Decision: how does a selector name an entity, and how is an entity claim resolved? (T8, 2026-12-10)

**Options:**

- *One selector, the middle part either a row or an entity's `slot#reuse`.* The two can never be confused,
  because `EntityId.ToString` puts a `#` in every ID it prints and a row is digits alone
  (`src/Economicon.Core/EntityId.cs`, `NumberStyles.None` in `StateSelector`); `pack:name/3#1/0` and
  `pack:name/3/0` are different claims about different kinds of store, and naming the wrong kind is refused
  with which kind that store is. One reader, one form in every message, and `m2-queries-watches` grows one
  form rather than two.
- *A second selector kind of its own* (a prefix, or a separate `selectEntity` field). Two shapes to parse,
  two to document, two to grow into the query form, and the report would carry two kinds of `select` text.
- *Name the entity by its index among the live entities.* Reads exactly like a row and means something
  different: the index of an entity changes whenever an earlier entity is removed, so the same file would
  claim about another entity after a tick that churned. Entity storage does not even expose such an index -
  rows move on every batch (`ArchetypeTable.Merge`, `RowMerge`).

**Sources:** `src/Economicon.Core/EntityId.cs` (the `slot#reuse` text form, `Parse`, and the documented rule
that a live ID's reuse counter is odd and a dead one's even); `src/Economicon.Sim/ComponentLayout.cs` (which
types a component may hold, and the reflection walk at registration); `src/Economicon.Sim/EntityTables.cs`
(`Locate` by slot with the ID in the row deciding, and rows moving on every applied batch);
`src/Economicon.Cli/ScenarioRun.cs` (`MaximumLiveEntityIds = 1` with the comment naming this task);
`docs/formats/scenario-file.md` (the selector as T3 left it); and the hand runs above.

**Chosen:** the first. What settles it is that the thing's own printed name is already unambiguous against a
row number, so one line serves both and a reader of a report never has to know which kind of store a
selector came from to read it.

On resolving an entity claim: a world has no entities before its first tick, so an entity cannot be looked
for when the file is read. What is refused up front is what the file alone can be wrong about - the store,
the kind of store, the field, and an ID no allocator can ever hand out alive (an even reuse counter, which
includes the default `0#0`). An entity the run could have spawned but did not leaves the claim reached with
no value: it does not hold, `report.json` carries `actual` as `null`, and the summary says the state was not
in the world. That is the shape a claim about a tick an engine error never reached already has, so a reader
has one rule for "no value" (questions.md, A9).

### Decision: how is a component's field read without knowing its type? (T8, 2026-12-10)

**Options:**

- *The engine says the layout and gives the field as a 64-bit number.* `ComponentLayout`'s existing walk over
  the value type's fields (already annotated `DynamicallyAccessedMembers` for the build games ship as) yields
  offset, width and signedness once at registration; a read is a slice of the entity's bytes and one
  `MemoryMarshal.Read`, so nothing reflects and nothing allocates per read. One widening rule, documented on
  the member, and `FieldTypeAt` tells a caller how to read the number back.
- *The engine hands out the field's raw bytes and the caller decodes.* No widening rule in the engine, but
  every caller would have to carry the table of which width and signedness each type is - the table
  `ComponentLayout` already owns - and a second copy of it would drift.
- *A typed read, `Component<T>.Read(entity)`, through the generic type.* What a module already uses, and
  useless here: the CLI has no `T` to name, and naming one per component type is what the design forbids
  (no closed set over types a mod could add).

**Sources:** `src/Economicon.Sim/ComponentLayout.cs` (the types a component may hold, and that sequential
layout with no padding is enforced, so a field's offset is the sum of the widths before it);
`src/Economicon.Sim/Component.cs` (`Bytes(table, rows)` and the byte form, which already reads columns where
they lie); `src/Economicon.Sim/TableStore.cs:294` (`ColumnTypeAt`, the same shape for a table's columns, which
T3's claims already use); the new `RunAllocationTests` case above, 0 bytes over 400 measured ticks.

**Chosen:** the first. It keeps the one table of component types in the one place that owns it, costs no
allocation and no reflection per read, and gives a claim the same two kinds of value a table's claim has.
A field holding an `EntityId` is read as its bits by the engine and refused by a claim, because a claim's
expected value is a JSON number and an entity ID is not one; that boundary has its own test.

**Notes for review this change adds**

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: `EntityId.Form` and `EntityId.TryParse`, so the selector can
  ask whether its middle part is an entity instead of catching what `Parse` throws.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `Component.FieldCount`, `Component.FieldTypeAt` and
  `Component.TryReadField`, which is how anything naming state as text reaches an entity's component.

Both files are also listed because the merge brought main's own additions to them.

**Follow-ups noticed** (not tasks)

- A claim cannot name a component field that holds an entity ID. Nothing in the repo has one, so the
  boundary is a refusal with a test rather than a form for writing an entity ID as an expected value; if a
  later child needs it, the form is `slot#reuse` in a JSON string and the claim's kind grows by one.
- `testmod:workbench` is the module an entity claim is proved against here. T7's shipped `stockroom.json`
  claims only table values, and nothing yet ships a scenario claiming a component; T10's `core-load` file
  could, since `engine:core-load` registers three.
- `maximumEntities` defaults to 1. Every scenario in the repo today spawns nothing, so no shipped file sets
  it; `core-load` under `econ run` (T10) will.
- `EngineSourcesNameNoModTests`' two cases took 1.2 s each on the first gate run after this session's build,
  over the fast tier's 1 s, and 77 ms on every run after it. They walk every file under `src/`, which the
  merge from main grew by about fifty, and the slow run was a cold read of files the build had just written.
  Nothing in this task touched them and the gate is green; if a CI runner with a cold cache trips them, what
  they really want is the repository's tracked files rather than a directory walk.

## 2026-12-10 - T9: many worlds on one pool, with the thread count a scenario may set

**What changed**

Three things, each with its own tests.

*A scenario says how many threads its systems may split their work across.* `settings.workerThreads` joins
the settings block, least 1, and is absent by default, which leaves the host's own count standing
(`JobThreads.Default`, one fewer than the machine's logical processors). The order is: `--threads` where the
command line gave it, else the scenario's setting, else the host's. `report.json`'s settings block now
carries `workerThreads`, and it is the count the run *really* ran on, not what the file asked for, so the
times beside it say which threads they were measured on. `econ run`'s command line moved into `RunOptions`,
a seam the sweep shares: the two verbs take the same seven options the same way and the sweep adds its own
two.

*`econ sweep <scenario> --seeds a..b`.* One world per seed of the range, every world in this process on one
`JobScheduler` the worlds share, each world into a folder named by its seed inside the sweep's run folder,
as a run folder in its own right (its own `report.json`, `log.jsonl` and, with `--trace`, `trace.json`), and
all of them into the sweep's own `report.json`. Every world runs whatever the ones before it did. The exit
code is the worst of what happened: 3 if any world's system threw, else 1 if any world's claim did not hold,
else 0; a malformed or empty seed range, a file that is not a scenario and a module the catalog has not are
all 2, refused before a world runs. `--json` prints a page of worlds with the total and `--skip` for the
next page; the text output prints the same facts and the words to type for the rest. The verb is one more
entry of the dispatch table, so `econ help` lists it and its codes by construction (A5 is now discharged).

*The zones of a captured hitch name the thread that ran them.* That was already true
(`HitchCapture.WriteTheZone` writes `zone.ThreadNumber`); what was missing was a test that could tell it
from a capture that put every zone on the calling thread. `ChunkedZoneModule` now counts its chunks per
thread as it runs them, and the test holds the hitch's chunk zones per thread against those counts, so the
claim holds however the scheduler happened to deal the chunks out.

Three smaller pieces behind them: `ReportJson` holds the blocks a run report and a sweep report say the same
way (the engine, the scenario with its settings, a hash, a set of three times), so the two reports cannot
drift apart and `RunReport` lost its own copies; `TickTimes.AddAll` merges one set of buckets into another,
which is how the sweep's own tick numbers are every tick of every world without a reading of its own per
tick; and `RunFolder.Under` makes a world's folder inside the sweep's.

`docs/formats/sweep-report-file.md` documents the aggregate with an example, and `econ help --json` lists it
as a third format with its version.

**Evidence**

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 28.6s` (build 12.0s, fast tests 11.8s, guard scan 4.8s).
The new slow tests, run on their own with the rest of their files: `Passed! - Failed: 0, Passed: 32`,
339 ms for `WorkerThreadsTests` and `SweepCommandTests` together.

Tests, 33 new:

- `WorkerThreadsTests` (6, `Economicon.Cli.Tests`): the setting taking effect and saying so in the report,
  the option beating the setting, neither given leaving the host's default,
  `Run_WithAWorkerThreadSettingUnderOne_ExitsTwo_NamingTheField`,
  `Run_OfOneScenarioOnOneThreadAndOnEight_GivesTheSameHashTrailAndTheSameClaims` (`Slow`) over a world
  whose state is a non-commutative fold of 64 chunks, so a run that combined them in another order or let
  two threads race reaches another number, another store hash and another trail, and
  `Report_OfACapturedTickOfAWorldThatSplitsItsWork_NamesTheThreadThatRanEachZone` (`Slow`).
- `SweepCommandTests` (26): one world per seed with each world's own report; exit 0 with every world passing;
  the aggregate's per-world seed, pass, final hash, failed count and tick times, with the three worlds'
  hashes unique; the sweep's own tick count being every tick of every world; a failed world not stopping the
  four after it; `Sweep_WhereOneWorldsSystemThrows_ExitsThree_WithBothCountsInTheReport` (3 worlds, 1 broke,
  2 did not hold); the broken world naming its tick, system and module; seven malformed seed ranges; five
  command lines it does not know; a file that is not a scenario; a module the catalog has not;
  `Sweep_OnOneThread_` and `Sweep_OnEightThreads_GivesEachWorldTheTrailRunGivesThatSeedAlone` (the latter
  `Slow`) over a scenario whose state depends both on the seed and on a parallel reduction; and the three
  paging tests (a page of 2 of 5 worlds, the next page by `--skip`, and the text output saying what to type).
- `TestModScenarioTests.Sweep_WithTheScenarioTheModShips_OverFourSeeds_ExitsZero_AndLeavesEveryWorldItsOwnReport`:
  the mod's own file over seeds 1 to 4 in-process, exit 0, four worlds passed, and the mod's metric series
  in each of the four worlds' own reports.

`git grep -ci testmod -- src` finds nothing still (0 files), so the mod reaches the sweep through the
catalog alone. `RunAllocationTests` stayed green (4 of 4), which is what says the shared report writers did
not put an allocation back into a tick.

**Looked at by hand, through the CLI** (not only through the tests)

A sweep of the engine's own diagnostics scenario over seeds 1 to 3 on 2 threads printed

```
Swept 'engine:diag-load' over seeds 1..3: 3 worlds of 10 ticks. Pass.
Sweep 20261210-193451-a7a4c1 written to ...\tmp\t9\runs\20261210-193451-a7a4c1
3 passed, 0 failed, 0 of them broke.
Seed 1: pass, hash e4f564b215f1ab88, 0 claims did not hold
Seed 2: pass, hash e4f564b215f1ab88, 0 claims did not hold
Seed 3: pass, hash e4f564b215f1ab88, 0 claims did not hold
```

(the engine's diagnostics load draws nothing from the seed, so its three worlds share a hash, which is
itself worth seeing). The sweep's folder held the aggregate and one folder per seed, each with its own
report and log and no leftover hitch file. The aggregate read back exactly as
`docs/formats/sweep-report-file.md` describes it, and `--json` printed one line holding the totals and the
page. The scratch folder it wrote into was under the ignored `tmp/` and has been removed.

### Decision: do a sweep's worlds run one after another on the shared pool, or side by side? (T9, 2026-12-10)

**Options:**

- *One world at a time, the whole pool each.* A world's systems split their work across every thread of the
  pool, exactly as they do under `econ run`, and the next world starts when the last one ends. Measured on
  the owner's PC in Release (the engine's diagnostics load, 200 ticks, 8 worker threads, the owner's game
  and the other lanes on the machine): a world run alone had a median tick of 36,607 ns; the eight worlds of
  one sweep of seeds 1 to 8 had medians of 43,519, 38,399, 39,935, 39,679, 37,887, 37,119, 39,423 and
  37,119 ns - every world after the first within 6 % of the solo median, and the first carrying the
  process's warm-up. So being swept costs a world next to nothing, which is what T10's "at most 1.1 times
  the sum of each world run alone" asks of `sweep-load`.
- *Many worlds at once, a calling thread each, sharing the workers.* `JobScheduler` does serve more than one
  call at a time (`TakeACall`, and `Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn`), so this
  is buildable. It would fill the pool on a scenario whose systems are mostly serial. Against it: a world's
  calling thread is thread 0 of its scheduler, which is what `Chunk.ThreadNumber` and
  `Profiler.OpenZone(name, chunk)` index by, so each world in flight needs a ring per thread of the whole
  pool - at T5's measured 64 KiB a thread, 32 worlds of 8 threads is 16 MiB of rings against 512 KiB. And a
  world's *times* would then depend on how many other worlds were in flight, which is the one thing a
  report's numbers must not depend on; T10's budget is stated against the sum of solo runs and only the
  sequential form can be held to it.

**Sources:** the engine's own `JobScheduler.Run` and `Chunk.ThreadNumber` doc comments (a chunk's thread
"may index storage a job keeps per thread; it must never reach a result"), `Profiler.OpenZone(string, in Chunk)`
(which refuses a chunk whose thread number is past the rings the profiler was made for), T5's ring
measurement in this file, and the measurement above, run in this session. Prior art: FoundationDB's
simulator, which "is able to conduct a _deterministic_ simulation of an entire FoundationDB cluster within a
single-threaded process", and whose value is that "[d]eterminism is crucial in that it allows perfect
repeatability of a simulated run, facilitating controlled experiments to home in on issues"
(https://apple.github.io/foundationdb/testing.html, read this session) - the unit of reproducibility there
is one run in one process, not many interleaved. TigerBeetle's VOPR was the other place to look; neither its
docs page nor its liveness write-up (https://tigerbeetle.com/blog/2023-07-06-simulation-testing-for-liveness/,
both read this session) says how its runs are scheduled, so nothing of it is cited here.

**Chosen:** one world at a time on the whole shared pool. It is the form in which a swept world is
*identical* to the same seed run alone - the goal's own acceptance - it costs under 6 % per world by
measurement, and it keeps the profiler's rings at one pool's worth. If a scenario of mostly serial systems
ever makes the idle workers worth having, the worlds are already independent, so running several at once is
an addition and not a rewrite.

### Decision: what shape does the aggregated report take? (T9, 2026-12-10)

**Options:**

- *Totals on the root, one row per world under it.* The shape JUnit XML has used for twenty years: a root
  carrying `tests`, `failures`, `errors`, `skipped` and `time` over all suites, each child case carrying its
  own `name` and `time` and at most one result element, and "a test passed if there isn't an additional
  result element". Read this session at https://github.com/testmoapp/junitxml and
  https://llg.cubic.org/docs/junit/ (whose schema requires `name`, `tests`, `failures` and `errors` on a
  suite and `name` on a case, and whose sample comments define the root's counts as "from all testsuites").
  Totals and rows both, with the rows the thing you read and the totals the thing you check.
- *Rows only, the reader sums them.* What `cargo nextest`'s machine-readable output gives: newline-delimited
  JSON, so aggregation is left to the consumer. Smaller to write; it makes every reader reimplement the
  counts, and a sweep's point is the one number that says whether to look further.

**Sources:** the two JUnit references above, and nextest's own docs
(https://nexte.st/docs/machine-readable/libtest-json/, which also says that format is experimental and that
"[a] JSON schema is not currently available"), all read this session.

**Chosen:** totals *and* rows, as JUnit has them: `totals` with `worlds`, `passed`, `failed` and `errored`,
`pass` beside it, `tickTimes` over every tick of every world, and `worlds` as a row per seed with its
folder, its final hash, its failed-claim count, its error count and its own three times. Two departures
from JUnit, both because this is JSON and not XML: a row carries `pass` rather than being a pass by the
absence of a child, because a reader of JSON filters on a field; and a broken world is counted in `failed`
as well as in `errored`, because it did not hold either, with both counts given so the two kinds can still
be told apart. The rows go onto the stream as their worlds finish, as `RunReport` does, so a sweep of 32
worlds buffers no more than a sweep of 1.

### Decision: where does a world of a sweep write, and what is it named? (T9, 2026-12-10)

**Options:** a folder per world named by its seed, inside the sweep's own run folder - a reader looking for
the world that broke opens the folder the seed names, the names read the same on every machine, and each
world is a run folder in its own right, so everything that reads a run folder reads one of these. Or a run
folder per world beside the sweep's, with the sweep's report naming them - each world then has a run ID of
the usual form, but the runs folder fills with 32 unrelated folders per sweep and nothing but the report
says they belong together.

**Chosen:** the first; a world's own ID is the sweep's ID and its seed folder together, so a world still
says which sweep it came from. `RunFolder.Under` is the one new member it needed, and `FileMode.CreateNew`
still means no run ever writes over another's file.

**Test changes (reasons)**

- `HelpCommandTests.Help_WithJson_ListsTheFileFormatsWithTheirVersionsAndWhereTheyAreDocumented` gained a
  third entry: this task defines the sweep's report as a format of its own, and that test is the list of the
  formats the binary has. The task changes that behavior, which is what the list is for.
- `ChunkedZoneModule` gained a per-thread chunk counter (and a parameterless constructor, so its existing
  user is untouched): the new test needs to know which thread really ran each chunk to be able to fail.
- `RunsFolder` (the test helper) now counts a world's folder under a run folder as a run folder, because a
  sweep's folder holds one per world. It still refuses to delete anything else.
- Three new tests are `[Category("Slow")]`: they each start a pool of eight threads, and a pool of eight
  beside the whole fast suite running in parallel is the contention every other `econ run` test avoids by
  asking for one thread (the T2 note above). They run in `check.ps1 -Full` and on CI at every push, with
  the same assertions; nothing was loosened. Marked after the first full-suite run put them at 1.1 to 1.7 s
  under load while they take 339 ms on their own.

**Notes for review added by this task:** none. The two notes the check lists (the two declared public API
files) are T8's and already have their reason above; this task declared no new public API.

**Follow-ups noticed** (not tasks)

- `SweepTotals.Pass` is serialized into the sweep's JSON summary inside `totals` as well as at the root, the
  same reader's-convenience duplication T4 noticed in `help --json`. One of the two could go.
- A sweep of a very wide seed range is accepted and would run until stopped. Nothing in this goal or its use
  reaches it, and a bound is a number only the owner should pick, so it is not a task; worth a word if
  sweeps ever run unattended.
- `econ sweep` runs its worlds in seed order and nothing lets a reader ask for one seed of a range again.
  `econ run` on the scenario with that seed is the way, which is what the sweep's own rows point at.

## 2026-12-10 - T10: the shipped `core-load` scenario, its two bench scenarios and the NativeAOT run check

`m1-acceptance` is on `main` (merged here at 55080ee), so T10's wait is over. What landed:

- `scenarios/core-load.json`, run by the binary's own catalog: `ModuleCatalog.OfTheEngine` now holds
  `engine:core-load 1.0.0` beside `diag:load` and `schedule:load`. 200 ticks, seed 1, 100,000 entities, eight
  worker threads, every tick a checkpoint.
- `engine:core-load-run-report`, the suite's scenario over the whole `econ run` path: the shipped file's world
  ticked by `ScenarioRun` with the report recording, `log.jsonl` written and hitch capture on, read against
  plain `core-load` of the same pass.
- `engine:sweep-load-solo` and `engine:sweep-load`, 32 worlds of seeds 1 to 32 each, 100 ticks, on the suite's
  one pool of eight: each world alone through `econ run`'s path, then the same 32 as one `econ sweep`, with the
  sweep's median world limited to 1.1x the same world run alone.
- The NativeAOT CI job runs `econ run` on the shipped file on both builds and compares their hash trails.
- `ScenarioRun` now sizes its world's archetype tables and command buffer for the entities the scenario says it
  may hold, carries its whole trail as one number (`TrailFold`) and exposes the world it ticks;
  `SweepRun.OpenedOn` sweeps on a pool somebody else keeps and reports what its worlds' ticks allocated.
  `RunMetrics` came out of `ScenarioRun`, and the core-load family's budgets out of `EngineSuite.Budgets.cs`,
  because both files passed the 400-line limit.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 33.0s (build 15.9s, fast tests 13.7s, guard scan 3.5s). New
tests: the three of `CoreLoadScenarioTests` (one slow); in `EngineSuiteTests`,
`BenchJson_TheRunReportScenario_RecordsEveryTickAtNoAllocationAndReadsAgainstCoreLoad` (slow, 40 s: 2,700
ticks of a 100,000-entity world, 0 bytes allocated on the tick thread and the eight workers) and
`Scenarios_TheSweepPair_Run32WorldsAndHoldTheSweepToATenthOverThemRunAlone`; in `SweepCommandTests`,
`SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing`; and four in
`ScenarioJudgementTests` for the 99th-percentile allowance.

**Looked at by hand**, not only through the tests:

- `econ run scenarios/core-load.json --json`: exit 0, `"ticksRun":200`, 13 systems, a 200-entry hash trail
  (tick 0 `a9ab57c90cda3651` to tick 199 `adf0535f24c8719b`), each system attributed to `engine:core-load`
  except the engine's own command step, median tick 1.794 ms, 99th percentile 2.605 ms, one captured hitch.
- The same file at `--threads 8` and at `--threads 2`: the two reports' `hashTrail` arrays are byte-identical,
  7,704 bytes each, which is what the CI step compares between the two builds.
- `econ sweep scenarios/core-load.json --seeds 1..4 --json`: exit 0, four worlds passed, seed 1's final hash
  `adf0535f24c8719b` - the same hash the solo run above left.

### The numbers (owner's PC, Release, measured while the owner's games and a VM ran)

AMD Ryzen 9 9950X3D, 16 logical processors allowed (16-31, the agent job's mask), x64, Windows. `econ bench
engine --json`, the pass of 2026-12-10T20:40Z:

| Scenario | median | 99th pct | maximum | bytes/tick |
|---|---:|---:|---:|---:|
| `engine:core-load` | 1.7065 ms | 1.9158 ms | 2.0757 ms | 0 |
| `engine:core-load-run-report` | 1.7177 ms | 1.8824 ms | 1.9411 ms | 0 |
| `engine:sweep-load-solo` (per world) | 95.57 ms | 117.75 ms | 117.75 ms | - |
| `engine:sweep-load` (per world) | 95.02 ms | 115.31 ms | 115.31 ms | - |

- The recording costs the tick **+11,200 ns of 1,706,500** (0.66 %) at the median, against the 170,650 ns it
  is allowed, and **-33,400 ns** at the 99th percentile - under plain `core-load`, within the measurement's
  own noise. Its writers never held more than **4,134 bytes** at once over 1,301 recorded ticks, which is the
  report writer's own 4,096-byte flush bound and one entry.
- The sweep's total over 32 worlds was **3.0886 s** against **3.0938 s** for the same 32 worlds run alone in
  the same pass: a ratio of **0.994**, inside the 1.1 the goal allows. Every swept world's whole trail folded
  to the same number as that seed run alone (the scenario throws on the first that does not).
- A world's 100 ticks allocate **3,743,160 bytes** on the tick thread, 119.8 MB over the 32, and the same
  within 0.02 % swept or alone. Those 100 ticks are the world filling up: the engine's entity-ID allocator
  deliberately grows its storage up to the size the world may hold rather than taking it at build
  (work/m1-rng-ids/questions.md, A9). A tick of a world already at its size allocates exactly 0 with this same
  recording on, over 1,001 ticks (`core-load-run-report` above), and a swept small world's ticks allocate
  exactly 0 (`SweptWorld_OfASeed…`). See questions.md, A15.
- Baselines newly recorded on this PC (median of five runs, `econ bench engine --record`, nothing re-recorded):
  `engine:core-load-run-report` 1,742,700 / 1,913,100 / 2,151,500 ns; `engine:sweep-load` 99,259,200 /
  239,556,200 / 239,556,200 ns; `engine:sweep-load-solo` 100,988,000 / 284,741,900 / 284,741,900 ns.
- A pass of the whole `engine` suite went from about 23 s to **31.9 s** on this PC: the pair's 66 worlds are
  about 7 s of it. Three scenarios of the pass missed their own budgets (`diag-load`'s maximum, `dmath`'s and
  `rng-draws`' 99th percentiles) while the owner's games and a VM ran; all four scenarios of this task passed
  theirs. Those three are re-measured when the PC is quiet, which is how a miss beside other work is judged
  (goal.md, *Decisions already made*).

### Decision: what does the shipped `core-load` scenario file say? (T10, 2026-12-10)

**Options:** (a) The load's own size, 200 ticks and a checkpoint every tick: 100 ticks fill the world and 100
run it at the size it churns at, and the trail is a line per tick. (b) 100 ticks, the fill alone: the shortest
run, and no tick of it is the steady-state tick every number of `core-load` is promised about. (c) A checkpoint
every 100 ticks, the engine's default: two trail entries for a 200-tick run, where CI's build-to-build
comparison wants every tick it can get, and - the deciding point - the world would then hash its stores twice
in the run instead of every tick, which is not `core-load`'s shape at all ("every store hashed every tick",
goal.md, *Performance*) and would make the run-report scenario measure different work from plain `core-load`.
**Sources:** `CoreLoadModule.FillTicks` (100 at the scenario's size) and `StartCoreLoad`'s
`HashInterval = CoreLoadHashesEveryTick` in this repository, read this session; the measurement above of the
same file at two thread counts; `CoreLoadTrail`, m1-ci-hash-compare's own section, which hashes every store
every tick for the same reason.
**Chosen:** (a). The file is the one both `econ run` and `econ sweep` are handed, the bench scenarios read it
rather than describing a world of their own, and the trail it leaves is 200 entries - the 7,704 bytes CI
compares. 8 worker threads, since that is the pool `core-load`'s budget was set on; CI overrides it with
`--threads 2`, and the trail is the same either way, measured above.

### Decision: how is what the recording costs a tick judged? (T10, 2026-12-10)

**Options:** (a) An allowance over plain `core-load` measured earlier in the same pass, at `econ bench`'s own
regression tolerances - 10 % of its median and 25 % of its 99th percentile - which is what goal.md,
*Performance* states. (b) The median alone, which is all `AddedCostLimit` judged before this task, because the
99th percentile of the diagnostics pair's difference swung from -1.2 to +7.4 ms over quiet passes
(work/m1-jobs/questions.md, Q1). (c) A plain tick budget of its own, which says nothing about the recording and
moves with the machine.
**Sources:** `ScenarioJudgement.MedianPercentOfBaseline` and `Percentile99PercentOfBaseline` (110 and 125, from
work/m1-measurement/progress.md, T1) and `AddedCostLimit`'s own doc comment, both read this session; the owner's
answer to Q1 of work/m1-jobs/questions.md; the five Release passes measured above.
**Chosen:** (a), with `AddedCostLimit` gaining an optional `PercentOfItsPercentile99` that is judged only where
a scenario names one. The diagnostics pair's reason for leaving the 99th percentile alone does not apply here:
that pair compares eight worlds against eight *other* worlds, where a swing of the machine lands on one pass
and not the other, while this pair is the same world over the same ticks with one thing changed. Measured,
the difference at the 99th percentile was **-33,400 ns** and at the median **+11,200 ns** of an allowed
170,650. The diagnostics variants keep the behaviour the owner chose: an allowance that names no share of the
99th percentile leaves it reported and judged by nothing, which a test pins.

### Decision: what does one measured tick of the sweep pair measure? (T10, 2026-12-10)

**Options:** (a) One world's whole life - built, filled, ticked, reported - so a pass is 32 of them and the
budget the goal states ("total time at most 1.1 times the sum of each world run alone") is read off the two
medians of one pass. Building a world is loading, which never happens inside a tick (docs/design, section
4.2), so the pair says its bytes are reported and judged by no rule, as the suite's two loading scenarios do.
(b) One tick of the current world, 3,200 of them a pass, with the 32 worlds built and finished inside 32 of
those ticks: the per-tick times would then be judged against a frame budget that 32 of the 3,200 ticks break
by a thousandfold, the 99th percentile would land exactly on the world builds, and the comparison would
exclude everything a sweep does per world - which is the only place a sweep can cost anything, since it adds
no per-tick code at all. (c) The whole sweep as one measured tick, which is one sample of a number the
machine moves by a tenth from run to run.
**Sources:** `ScenarioMeasurement.Of` and `.AtPercent` (nearest rank, so 32 of 3,200 ticks are the 99th
percentile exactly), `BenchmarkScenario.MayAllocate` and `PassTimeLimit.OfAPassOf`, all read this session;
T9's own measurement in this file (a swept world's median tick within 6 % of its solo median); the measured
pass above, where 32 worlds took 3.09 s either way.
**Chosen:** (a). It is the unit the goal's budget is stated in, it keeps one world alive at a time rather than
32, and the median of 32 worlds is steady where one whole sweep is one sample. What it gives up is the
zero-byte rule on the pass's own bytes; the pair reports instead what its worlds' *ticks* allocated, which is
the number the rule is about, and the exact proof of zero is `core-load-run-report`'s 1,001 ticks and the
small-size swept-world test (questions.md, A15).

### Decision: how does CI show the native build reaches the same trail? (T10, 2026-12-10)

**Options:** (a) Both builds run `econ run` on the shipped file into runs folders of their own, and the step
compares the `hashTrail` array cut out of each `report.json` with `grep -o` and `cmp` - the trail is one flat
array of a tick and a hash per entry, so one line is the whole of it. (b) Compare the whole `report.json`,
which carries the times the run measured and so differs between any two runs. (c) Add a `core-load` section to
`econ hash-trail` instead, which `m1-ci-hash-compare` already has: it compares four platforms, but it does not
run `econ run`, so nothing would test the verb, the scenario file, the catalog or the report under NativeAOT -
which is the thing this goal's item asks for.
**Sources:** `.github/workflows/ci.yml`'s existing `diag` comparison, which compares `log.jsonl` and
`metrics.json` and leaves `trace.json` alone for holding times, and `CoreLoadTrail`, read this session; the
report format in docs/formats/report-file.md; the local `grep -o`/`cmp` of the two thread counts above, 7,704
bytes each.
**Chosen:** (a), at the file's own size with `--threads 2`, since a hosted runner has four logical CPUs and a
thread count never reaches a result. It covers what (c) cannot: the scenario file parsed, the module resolved
from the binary's catalog, 200 ticks of the whole simulation tier, and `report.json` written, all in the build
games ship as.

**Notes for review (reasons)**

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `AddedCostLimit.PercentOfItsPercentile99`, the
  optional share of another scenario's 99th percentile that the goal states this child's budget as (above).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: T8's, with its reason in that task's entry; unchanged here.
- `.github/workflows/ci.yml`: the NativeAOT job gains two steps, which is the goal's own *Done when* item 8 -
  `econ run` on the shipped scenario file on both builds, and their hash trails compared.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the four lists of the suite's scenarios (every name, the
  world scenarios, the ones that may allocate, the ones that count something) each gained this task's three
  scenarios. The lists are what the suite's shape is pinned by, and this task changes that shape.

**Follow-ups noticed** (not tasks)

- A pass of the `engine` suite is now 31.9 s here, and the slow tests that run a whole pass as a process
  (`PassBaselinesTests`, `BaseBuildCacheTests`) run it on hosted runners too, where it will be minutes. The
  stuck-detector those tests read (`PassTimeLimit`) derives its limit from each scenario's budget times its
  measured ticks, and the sweep pair declares no tick budget, so the pair adds 32 x 13.8 ms x 3 to a limit its
  real cost is 3 s of. The limit still has room (a runner's pass would be about 5 minutes against 7.5), but
  the margin is thinner than it was. A scenario whose unit is a world rather than a frame has no way to tell
  the detector how long its unit may take without being judged on it.
- `econ bench` cannot be asked for one scenario, so measuring the sweep pair means running the whole suite.
- A world of the sweep pair writes a run folder under the machine's temporary folder and the suite removes
  them all on dispose, so nothing of a measured sweep can be opened afterwards. `econ sweep` itself keeps its
  folders; only the benchmark's are swept up.
- `ScenarioRun` now sizes every archetype table for every entity the scenario may hold, which is four times
  the rows `core-load`'s own bench world takes (one table per archetype, each able to hold all 100,000). It
  costs memory at build to keep a tick from ever growing a table; a world that knew how its entities spread
  over its archetypes would take a quarter of it.
- `SweepTotals.Pass` is still serialized twice (T9's note), and a sweep of a very wide seed range is still
  unbounded (T9's note).

### T10, after the first CI run: the gates it turned red, and the one it found already red

The NativeAOT job of run 48643277452 is **green**, both new steps included: "Run the core-load scenario on
both" and "The two core-load hash trails are byte-identical". The three OS jobs were red, for three separate
reasons, none of them the scenario or the sweep:

- `EconProcessTests.UnknownVerb_ExitsTwo_…` was **already red on this branch**, and only in the full tier,
  which no session of this goal had run: it holds the usage line a real `econ` process prints against a string
  written out by hand, and T4 and T9 added `help` and `sweep` to the one list that message is built from. The
  string now names all nine commands. The drift-proof version of the same check is in the fast tier
  (`DiagCommandTests`, built from `Verbs.Names`); this one runs the real process, where only a literal can say
  what it expected.
- `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` records a
  baseline for every scenario of the suite by hand and asks the pass for exit 0, so this task's three
  scenarios had to be added to it. The task adds the scenarios, which is what the list is for.
- `BaseBuildCacheTests.Of_TwoCommitsOfThisRepo_…` builds `HEAD` and `HEAD~1` and measures a pass of each:
  `HEAD~1` was 9230a35, the commit whose sweep scenario still held its worlds' ticks to "not one byte more
  than the same worlds run alone" and threw on a 20 KB difference in 119 MB (dropped in a7f2e86 for being
  the machine and not the work; questions.md, A15). It is green from the commit after that one on, and worth
  remembering: every commit has to be able to run a clean `econ bench engine` pass, because the next commit's
  CI builds it.

**The full gate here: GREEN in 350.9 s** (5 m 51 s wall, including the build). One finding on the way: the
full tier was red here for a reason that has nothing to do with the code - a leftover empty
`tmp/Directory.Build.props`, from T5's spike, which stops MSBuild walking up to the repository's own settings
and so leaves every fixture project the quality tests write under `tmp/` with no `TargetFramework` (NETSDK1013,
ten failures). Removed; it is git-ignored, so CI never had one. Anyone whose `tmp/` holds one sees the same ten
failures. The whole-suite Debug test is 3 m 36 s of the gate, and this task's 66 worlds are most of its growth;
`econ bench engine` in Release went from about 23 s to 31.9 s.

**At hand-off:** CI run 48651807188 (3a0bf98) has the NativeAOT job green again; the three OS jobs were still
queued when this session ended, on the same code the full gate here ran green. `finish-goal` confirms them.

## Adversary round 1 (2026-12-10, branch head e8b4640)

**Verdict: FIX FIRST** - one blocking finding, an untested branch; no bug in the shipped code, no guardrail
crossed. The round's own gate run was **GREEN in 370.7 s** on a quiet machine in its own worktree, and CI run
48654295018 on e8b4640 is green on all five jobs (`check` on windows, macos and ubuntu, `native-aot`,
`compare-trails`).

It killed thirteen mutations (an ignored engine error in the exit code, any module version accepted, a tick
past the run accepted, any `formatVersion` accepted, the row and field bound checks dropped, an existing run
file overwritten, the hitch limit ignored, 0 lost zones reported, the report never flushed, "every claim
holds", a system's module stripped, an assertion failure outranking an engine error in a sweep, a sweep
stopped at its first failing world, an unbounded sweep page), and confirmed by hand: trails byte-identical on
1, 3, 8 and 16 threads and with `--no-hitches` and `--trace`; a swept world's trail byte-identical to its solo
run; two runs differing only in the four documented fields; 2,000 failing claims printed in 2,048 bytes with
20 listed; every refusal exiting 2 naming its file and field; `git grep -i testmod -- src` empty; a Release
`econ bench engine` pass inside every budget at 0 bytes per tick (`core-load-run-report` +25 µs of 165 µs
allowed at the median, `sweep-load` ratio 0.992); a 2,000-tick run and a 64-world sweep at the same per-world
cost as 32.

### Finding 1 (blocking, taken as T11): the last-tick hash trail entry is covered by no test

`tests/Economicon.Cli.Tests/RunReportTests.cs:197-206` -
`Report_OfARunWhoseLastTickIsNoCheckpoint_HoldsThatTicksHashAllTheSame` runs `ScenarioOfTicks(4,
checkpointInterval: 3)`, where the last tick 3 **is** a checkpoint (3 % 3 == 0), so the
`else if (tick == _scenario.Ticks - 1)` branch in `ScenarioRun.RecordTheHash`
(`src/Economicon.Cli/ScenarioRun.cs:359-363`) never fires. Deleting that branch leaves all 907 CLI tests
green while `econ run scenarios/diag-load.json --json` loses the trail's last entry
(`[{tick:0},{tick:9}]` becomes `[{tick:0}]`). The trail's "and at the last tick" clause is a *Done when* item
of **Run folders and the report**, it is what gives every swept world its `finalHash`, and it is what CI's
`compare-trails` job and `m2-diff-bisect` read. The code is right; only the test is not.

### Notes fixed in this session (no further review)

- `docs/formats/scenario-file.md`'s example is labelled `scenarios/diag-load.json` but carried a
  `"workerThreads": 8` line the shipped file does not have, so a modder copying it got a different run. The
  line is removed; the field is still in the table below the example.
- questions.md A14 told the owner the recording costs "about a hundredth of what it is allowed"; the measured
  +11,200 ns of an allowed 170,650 ns is about a fifteenth. Corrected.

### Follow-ups from round 1 (not tasks: nothing the goal's own use reaches)

- Three unpinned defaults: changing `ScenarioSettings.DefaultHitchBudgetMicroseconds` 13,900 to 7,000,
  `DefaultCheckpointInterval` 100 to 50 or `DefaultPageSize` 20 to 5 leaves every test green, because each
  scenario in the tests sets them. Folded into T11, since 13.9 ms is design section 9's own line.
- The hitch tests use 1,000 µs (under) and 20,000 µs (over) against a 13,900 budget, so halving the
  comparison survives; a tick just under the budget would close it. Folded into T11.
- `ScenarioRun.AdvanceTick`'s `_log.Flush()` on failure is unpinned (`Dispose` flushes anyway), though the
  observable clause - every line written before the error is in `log.jsonl` - is tested and holds.
- `HitchCapture.BytesBeforeAFlush` is unpinned within one hitch: one hitch with a full ring (2,048 zones over
  9 threads) would buffer megabytes rather than 4 KiB. The goal's bound, which is independent of the hitch
  *count*, holds either way.
- `--runs` pointing at an existing **file** escapes as an unhandled `IOException` and exit 127 instead of one
  of design section 9's four codes. `econ diag` on `main` does the same and nothing in the repo or the owner's
  check steps passes such a path; one `catch` around `Dispatch` would map it.
- `settings.maximumEntities` has a lower bound but no upper one: a value near `int.MaxValue` crashes in
  `EntityCommands`' constructor with exit 127 rather than exit 2 naming the field (200,000,000 runs fine).
- `m2-queries-watches` friction: `StateSelector.ReasonItIsNotASelector` hard-codes "exactly three parts" and
  `ScenarioAssertions.Resolved` resolves every claim before tick 0, so a query or a watch over a set of
  entities has to grow both places.
- `EngineSuite.SweepLoad.SweepTheWorldOf`'s trail-equality guard only compares when all 32 solo worlds have
  run in the same pass; a future one-scenario bench pass would report the folds and compare nothing.
- `SweepTotals.Pass` is still written twice in the sweep report and a sweep over a very wide seed range is
  still unbounded (both already T9's own follow-ups).
- `econ bench engine --json` is 64 KB and grows with every scenario (pre-existing bench shape).

### The gates at round 1

**`check.ps1 -Full` here: GREEN in 301.5 s** (build 25.9 s, tests (all) 272.5 s, guard scan 3.1 s) on a quiet
PC. An earlier pass of the same code came out RED in 657.6 s for contention alone, with the adversary's own
full gate running beside it: a quality fixture's `dotnet build` hit its 60-second timeout, and the nested gate
one of those fixtures runs went red on an allocation test (-240 bytes), which failed the outer public-API
test. Neither failure names this goal's code, and the adversary's own quiet pass was green in 370.7 s. This is
the "a check that only holds on an idle PC is wrong" line read the other way: two full gates of different
goals on one PC do not fit, so a gate run beside another is re-run quiet before it counts.

Three notes for review, each with its reason already recorded: `.github/workflows/ci.yml` (the NativeAOT
`econ run` and trail-comparison steps, T10), and `PublicAPI.Unshipped.txt` of `Economicon.Core` and
`Economicon.Sim` (the members hitch capture, the selector and the shared pool's thread count added, T6, T8,
T9). CI run 48654295018 on e8b4640: green on all five jobs.

## T11 (2026-12-10): the checks the adversary's round found blind

Tests only; no file under `src/` changed (`git diff --stat` on the task: three test files, 65 lines added).

**Why the old test could not catch the branch:** it ran four ticks with a checkpoint interval of three, and
tick 3 is both the last tick and a multiple of three, so the checkpoint branch of `ScenarioRun.RecordTheHash`
put the entry in and the last-tick branch beside it never ran.

**What changed:**

- `RunReportTests.Report_OfARunWhoseLastTickIsNoCheckpoint_HoldsThatTicksHashAllTheSame` now runs
  `ScenarioOfTicks(5, checkpointInterval: 3)`, so the trail is [0, 3, 4] and tick 4 is in it by the last-tick
  branch alone. Deleting `else if (tick == _scenario.Ticks - 1)` from `ScenarioRun.RecordTheHash` makes it
  fail ("Values differ at index [2], Missing: < 4, ... >"); the branch was restored with
  `git checkout -- src/Economicon.Cli/ScenarioRun.cs` and both tests are green again.
- `SweepCommandTests.Sweep_OfAScenarioWhoseLastTickIsNoCheckpoint_GivesEachWorldTheFinalHashRunGivesThatSeedAlone`
  sweeps seeds 1 to 3 of the seed-and-sum scenario over five ticks with an interval of three and asserts
  seed 3's `finalHash` is the hash `econ run` leaves that seed alone at tick 4, with the solo trail pinned as
  [0, 3, 4]. It fails the same way with the branch deleted. `TheSeedAndSumScenario` took two optional
  parameters (`ticks`, `checkpointInterval`) for it; every existing caller keeps its three ticks and its
  interval of one.
- `RunReportTests.Report_OfAScenarioThatSetNoSettings_SaysTheRunWasMadeWithTheDocumentedDefaults` runs a
  scenario with no `settings` object at all and pins the three numbers the report says were in force -
  13,900 microseconds, a checkpoint every 100 ticks, a 20-entry page - as literals, not as the engine's own
  constants, which is what makes a change to one of them red.
- `RunSummaryTests.Run_WithJson_AndAScenarioThatSetNoPageSize_ListsTheTwentyTheFormatDocuments` proves the
  default page size by its effect: 25 claims that do not hold, 20 listed, the total 25.
- `HitchCaptureTests.Report_OfATickOverHalfTheBudgetButStillUnderIt_HoldsNoHitchAtAll` runs a tick of 13,000
  microseconds against the 13,900 budget - over half of it, under it - and asserts no hitch at all.

**Evidence (each mutation run against the three new pins):**

| Mutation | Result |
|---|---|
| `DefaultHitchBudgetMicroseconds` 13,900 to 7,000 | Failed 1, Passed 2 |
| `DefaultCheckpointInterval` 100 to 50 | Failed 1, Passed 2 |
| `DefaultPageSize` 20 to 5 | Failed 2, Passed 1 |
| `nanoseconds > _budgetNanoseconds` to `> _budgetNanoseconds / 2` | Failed 1, Passed 2 |

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 26.4 s** (build 15.6 s, tests (fast) 7.6 s, guard scan
3.1 s), with the same three notes for review this branch already carried and no new one: this task touches no
settings, no golden and no CI file. The first gate run of the session came out red on
`WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` (-240 bytes) before any
change of this task; the test passes alone and the gate was green on re-run, which is the same contention
failure T10's notes recorded on a busy PC.

**Looked at, not only tested:** `econ run tmp/t11/no-settings.json --json` by hand, a settings-free scenario
of 150 ticks of `diag:load`. It exits 0, and its `report.json` says
`"settings": {"checkpointInterval": 100, "hitchBudgetMicroseconds": 13900, "hitchLimit": 64, "pageSize": 20,
"maximumEntities": 1, "workerThreads": 1}`, `"hitchCapture": {"budgetMicroseconds": 13900, "limit": 64,
"captured": 0, "total": 0}` and a hash trail of ticks **[0, 100, 149]** - the 100-tick default interval
reaching ticks 0 and 100, and 149 in the trail as the last tick alone, which is the branch this task pinned.
The scratch folder was removed; `tmp/` is git-ignored and nothing of it is committed.

**Follow-ups noticed (none a task):**

- The default checkpoint interval is pinned by the report's echo of the settings, not by its effect: the
  cheapest effect-pin needs a run of more than 100 ticks, and 150 ticks of `diag:load` is a second of fast
  tier for a number the echo already fixes exactly. The by-hand run above is the effect, recorded rather than
  tested.
- Round 1's other follow-ups stand unchanged: `_log.Flush()` on failure is unpinned,
  `HitchCapture.BytesBeforeAFlush` is unpinned within one hitch, `--runs` on an existing file escapes as exit
  127, `settings.maximumEntities` has no upper bound, and `SweepTotals.Pass` is still written twice.

## The gates at finish (2026-12-10, branch head 4759fc3)

**`check.ps1 -Full` here: GREEN in 310.1 s** (build 23.8 s, tests (all) 282.6 s, guard scan 3.7 s). Three
notes for review, each with its reason already recorded above: `.github/workflows/ci.yml` (T10's NativeAOT
`econ run` and trail-comparison steps) and the `PublicAPI.Unshipped.txt` of `Economicon.Core` and
`Economicon.Sim` (the members hitch capture, the selector and the shared pool's thread count declare; T6, T8,
T9).

**A pre-existing allocation test is flaky in the whole-suite run.** The pass before it came out RED in 387.3 s
on one failure: `WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` measured
`withEventsToDrop - withNothingToDrop` at 240 bytes instead of 0. Alone it passes in 46 ms, the test file is
byte-identical to `main` (`git diff main...HEAD -- tests/Economicon.Sim.Tests/WorldAllocationTests.cs` is
empty), and this branch's only `src/Economicon.Sim/World.cs` change is four new public members
(`GetModule`, `StoreCount`, `GetStore(int)`, `StateHashNow`) that a failing tick's reset never calls. The
adversary's round 1 saw the same -240 bytes on the same test inside a quality fixture's nested gate while two
full gates ran side by side. Four of this goal's five full-gate passes were green on the same code, so this
is the pre-existing flake and not a regression; it is a follow-up below, not a task.

## Adversary round 2 (2026-12-10, branch head dcf908b)

**Verdict: SHIP** - no findings. Round 1's blocking finding is fixed and each follow-up T11 folded in is now
pinned; every fix held under a probe. The round re-checked round 1's findings only, as the second round does,
and ran the fast gate (GREEN in 20.0 s warm) and the whole CLI suite (911 of 911) rather than a second full
gate, since one had already run here.

What it proved by mutation, not by reading these notes:

- Deleting `else if (tick == _scenario.Ticks - 1)` from `ScenarioRun.RecordTheHash` is now red in **two**
  tests - `RunReportTests.Report_OfARunWhoseLastTickIsNoCheckpoint_HoldsThatTicksHashAllTheSame` and
  `SweepCommandTests.Sweep_OfAScenarioWhoseLastTickIsNoCheckpoint_GivesEachWorldTheFinalHashRunGivesThatSeedAlone`
  (`Failed: 2, Passed: 43` over the two classes), both on the missing tick 4.
- The swept-world `finalHash` comparison is not carried by the trail's shape: with the trail still holding
  tick 4 but `FinalHash` falling back to the last checkpoint's hash, only the sweep test fails
  (`Failed: 1, Passed: 75`), so tick 4's hash really differs from tick 3's there.
- Setting `FinalHash = 0` with the branch in place is red in
  `ScenarioAssertionTests.Run_WithAClaimOnTheWorldHashTheRunReaches_ExitsZero` over the whole 911-test suite:
  the last-tick entry is pinned in value as well as in presence.
- Each documented default changed on its own is red in the tests this file names: 13,900 to 7,000 and 100 to
  50 in `Report_OfAScenarioThatSetNoSettings_SaysTheRunWasMadeWithTheDocumentedDefaults`, 20 to 5 in that one
  and in `RunSummaryTests.Run_WithJson_AndAScenarioThatSetNoPageSize_ListsTheTwentyTheFormatDocuments`.
- The hitch budget comparison is caught loosened both ways: halved, red in
  `HitchCaptureTests.Report_OfATickOverHalfTheBudgetButStillUnderIt_HoldsNoHitchAtAll`; doubled,
  `Failed: 6, Passed: 6` in that class.
- T11 changed nothing under `src/` (`git diff` of its range against `src/` is empty) and weakened nothing:
  `TheSeedAndSumScenario`'s two new optional parameters default to the old literals, its one pre-existing
  caller is unchanged, and the single altered expectation ([0, 3] to [0, 3, 4] on a five-tick run) is
  strictly stronger. No test was deleted, renamed, skipped or loosened.
- The three notes for review still have their reasons and hide nothing: `ci.yml` is +20 lines of *added*
  check (the NativeAOT `econ run` and the `cmp` of the two trails) with no step removed and no
  `continue-on-error`; both `PublicAPI.Unshipped.txt` files are additions only.
- It looked at it running, not only tested: a settings-free 150-tick scenario through the real binary exits 0
  reporting `checkpointInterval: 100, hitchBudgetMicroseconds: 13900, pageSize: 20` with the trail
  [0, 100, 149] - tick 149 in by the last-tick branch alone - independently reproducing T11's hand-run claim.

### Notes from round 2 (non-blocking, no action)

- A **cold-cache** worktree's first fast gate came out red purely on the fast tier's one-second ceiling
  (`Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` 1.3 s, `EngineSources_NameTheStandInModNowhere`
  and `NoFileTheEngineShips_NamesATestPack` 1.5 s each); all three files are on `main` already and the warm
  re-run was green in 20.0 s. Pre-existing cold-start noise.
- `RunReportTests`' trail tests use `diag:load`, whose world hash is the same every tick, so they pin tick
  numbers and the trail's shape; the value side is carried by `ScenarioAssertionTests` and the seed-and-sum
  sweep test. Worth knowing when the next M2 child edits these tests.
- The default checkpoint interval is pinned by the report's echo of the settings plus a by-hand 150-tick run,
  not by a test that watches a trail longer than 100 ticks.
- `scenarios/core-load.json` ships `checkpointInterval: 1` over 200 ticks, so its trail has 200 entries; the
  trail is unbounded in the run length (already a T9 follow-up, and CI's trail comparison wants every entry).
