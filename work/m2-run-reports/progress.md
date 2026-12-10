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
