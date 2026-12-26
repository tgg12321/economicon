# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `m7-idle-rules`, `m6-mod-loader`, `m6-mod-sdk` and `m6-code-fingerprint` are on `main`. Read
their `summary.md` files first. The screen parts (restyling a screen, the code mod's screen, driving widgets by ID)
wait on `m7-idle-game`, `m5-themes-text` and `m5-data-binding`: plan them last, blocked with "waits on `<goal>`
reaching main". Everything headless is workable now.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**The plan is fixed once written.** After planning, change only `passes` and `blocked_by` of a task, never its title
or acceptance. A task added later goes at the end of the list. A task too large for one session stays open with a
progress entry saying what is left.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. Only a run
started by hand, or one on `main`, has the Mac. If a task needs such a run, push, say in `questions.md` exactly
which run, set `blocked_by` and go on with other tasks. The orchestrator starts it.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Lanes beside this one:** `m6-sample-mod` is building `samples/SampleCodeMod` from the SDK package outside the solution
and its test harness for that: read its branch (`goal/m6-sample-mod`) before building your own, and reuse what
`ModOutsideTheRepositoryTests` on `main` already gives. `m5-data-binding`, `m5-keyboard-text-entry` and `m5-themes-text`
own the interface; `m4-frame-bench` owns the presentation bench. Before `check.ps1 -Full`, look for another one running
and wait. If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## Planned 8 tasks (2026-12-23)

Eight tasks, the top of the 6-to-8 band, because the goal has four separable bodies of work (the files-only
mod, the mod with code headless, the whole-game checks over both, and the screen work) and the screen work
cannot be worked at all yet.

**What the dependencies actually look like on `main` (checked this session against `origin/main`).** Present:
`m7-idle-rules` (`samples/IdleGame` plus `samples/IdleGameMod`, `scenarios/idle-mod.json`), `m6-mod-loader`
(`src/Economicon.Mods`, `econ content code`), `m6-mod-sdk` (the four packages, `ModOutsideTheRepositoryTests`)
and `m6-code-fingerprint` (the code part of the fingerprint on saves, replay heads and session claims).
Missing: `m7-idle-game`, `m5-themes-text`, `m5-data-binding`, `m5-ui-control`, `m5-layout-files` - no summary
on `main` and, for the last four, no planned goal folder either. So **T7 and T8 are planned blocked**; the
other six are workable now. `m5-mod-dev-mode` is also missing, so the *Risks and unknowns* item about editing
the data mod showing live is not checkable this goal; it does not hold the goal.

**Two things the engine does not yet give a mod, found while planning.**
1. *No console.* There is no in-game console on `main` (`m5-devtools-console` is not planned), and the control
   API's method table is assembled by the host in `src/Economicon.Cli/ServedWorld.Methods.cs` - a module cannot
   add to it. The goal's *Decisions already made* say what a mod cannot reach is an engine defect to fix with a
   test, so T4 fixes it there rather than waiting. T4's first criterion is the decision record.
2. *Themes and language are not in content yet.* Both arrive with `m5-themes-text`, which is why the data mod's
   restyle and its language sit in T7 rather than in T1.

**The lane beside this one.** `goal/m6-sample-mod` is building `samples/SampleCodeMod` from the SDK package
outside the solution with its own build harness (`SampleCodeModBuildTests`, `RestoreSettings`,
`docs/modding/code-mods.md`). T2 reads that branch before building its own and reuses the harness if it has
reached `main`, or `ModOutsideTheRepositoryTests` if it has not; that choice is inside T2's decision record.

**Where a built mod's pack comes from** is T2's other open end: a scenario and CI's cross-machine comparison
both need the pack on disk, and the repository's precedent is a committed built assembly
(`testmods/packs/testpack-rebuilt-code`, pinned hash compared byte for byte on three systems). T2 decides
between that and building in the test and CI step; T5 then uses whatever T2 chose.

**Files outside `src/` and `tests/` the tasks are expected to touch,** each the agent's own with a reason:
`.github/ci.yml` and `.github/sample-fingerprints.ps1` or `.github/sample-validation.ps1` under T5 (the new
scenario and its cross-machine lines), and `src/Economicon.Sim/PublicAPI.Unshipped.txt` under T4. No task needs
a process file.

## T1 (2026-12-23): the data mod is the example a modder copies

The mod the rules goal shipped is now a folder a modder can be handed: a readme beside its pack, and three
tests that hold it to being files alone and the readme to being true.

**What changed.** `samples/IdleGameMod/README.md`, new: what the mod is, its two files, the four operations a
data mod has (add, replace, patch, remove), the one command that checks it, the one that plays it, and the
four steps to make it your own. `tests/Economicon.Quality.Tests/IdleGameModPackTests.cs`, new: the committed
manifest says it carries no code and declares no assembly; no file anywhere under the folder opens with the
two bytes a PE image opens with, read over the bytes rather than the extension so a renamed assembly is found
too; every path the readme names leads somewhere; the readme names both of the mod's own files and both
commands. `tests/Economicon.Cli.Tests/IdleGameModValidateTests.cs`, new: the readme's first command through
the shipped binary - the game's pack with the mod over it - exits 0, reads the defs, lists the two packs in
load order with the mod following the game it depends on, and reports neither as carrying code.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 71.4s, no "Notes for review" lines.
`IdleGameModPackTests` 5 passed, `Economicon.Cli.Tests --filter IdleGameMod` 3 passed.

**What I looked at, not only the tests.**
- `econ content validate samples/IdleGame/pack samples/IdleGameMod/pack --json` by hand: `ok` true,
  `defsChecked` true, no errors, `idle` then `idle.mod` with `reason` `follows-dependency` and `follows`
  `idle`, both `carriesCode` false, both with no assemblies.
- `econ run scenarios/idle-mod.json`: "Ran 'idle:play-the-mod': 400 of 400 ticks of 7 systems, seed 7. Pass."
  and "World built from 2 packs: idle 1.0.0, idle.mod 1.0.0". Every claim of the file passed.
- The report's own numbers, to check which row is whose rather than trusting a comment: `econ content ids`
  over the two packs gives the content slots (plate 2, gem 7, ore 12; pressworks 4, cutter 6, digsite 11), and
  `DefDatabase.AllOf<TDef>` (src/Economicon.Content/DefDatabase.cs:165) walks slots in order, so the stores'
  rows are plate, gem, ore and pressworks, cutter, digsite. The run's `idle:kinds/1/0` is 2 cutters standing
  and `idle:sales/1` is 136 gems sold for 7,825 coins: the mod's own workshop making and selling the mod's own
  good. Nothing but the mod's recipe makes a gem.

### Decision: does this goal's data mod grow out of the game's existing mod, or is a second folder added? (T1, 2026-12-23)
**Options:**
- *Grow the mod the rules goal shipped.* Read this session: `samples/IdleGameMod/pack/defs/changes.json`
  already adds a good, a recipe, a workshop kind and an upgrade, replaces four defs whole, patches four more
  (a price ceiling among them) and removes four; `tests/IdleGame.Tests/IdleGameModTests.cs` already proves
  each of those and that the fingerprint differs with the mod on; `scenarios/idle-mod.json` already plays it
  for 400 ticks with every claim passing. What the goal asks for and the folder did not have was the readme,
  the files-only proof, and the validate run. The restyle and the language cannot be built at all yet
  (`m5-themes-text` is not on `main`), so they wait for T7 whichever folder they land in.
- *Add a second data mod folder beside it.* Would duplicate all of the above, and two sample data mods that
  both depend on `idle` change what `CommittedPackTests` records as the committed load order
  (tests/Economicon.Quality.Tests/CommittedPackTests.cs:30, where the idle packs' places are already
  explained by which mod sorts ahead of which). It buys nothing: the goal wants one data mod to read.

**Sources:** the files above, all opened in this session; the two runs quoted under *What I looked at*.

**Chosen:** grow the existing mod, which is what assumption A1 proposed at planning time and what the folder
on disk supports. T1 added only what was missing.

### Decision: where does the scenario that runs the data mod live? (T1, 2026-12-23)
**Options:**
- *Move it into the mod's folder* (`samples/IdleGameMod/scenarios/`), which is what the sample data mod does
  (`samples/SampleDataMod/scenarios/pack-and-mod.json`) and what `src/Economicon.Cli/Economicon.Cli.csproj:43`
  describes as the place for "the scenarios a sample pack ships of its own". The readme would then name only
  the mod's own files. Against it: `.github/peered-scenarios.ps1:34` walks a folder and plays **every file
  directly in** `scenarios/` as 2 and 4 peers, and `src/Economicon.Cli/Economicon.Cli.csproj:22` says the same
  ("every file directly in scenarios/ is also played as peers and replayed by the NativeAOT build"). Moving
  the file out of that folder drops it from the peer sweep - a check weakened to tidy a path, which is the
  owner's call, not mine.
- *Leave it at `scenarios/idle-mod.json`.* The readme names one file the game ships rather than one of the
  mod's own. The precedent is already there: `scenarios/pack-mod-load.json` is an engine-tree scenario over
  the sample data mod's pack (tests/Economicon.Cli.Tests/SampleDataModShippedScenarioTests.cs:34).

**Sources:** `.github/peered-scenarios.ps1`, `src/Economicon.Cli/Economicon.Cli.csproj`,
`samples/SampleDataMod/scenarios/pack-and-mod.json`, all read this session.

**Chosen:** leave it where it is. Keeping the mod's run in the peered sweep is worth more than a tidier path
in a readme, and the readme's run command names a file that ships beside the game anyway, so a modder still
types one command and nothing of his own. If T4's work on "no game or engine file names either mod" wants the
file moved, the peer sweep has to be taught the new folder in the same change.

**Follow-ups noticed (not tasks).**
- The readme says a code mod "has its own example"; that example is T2's and the readme does not link it yet.
  Worth a line once T2 lands.
- `IdleGameModScenarioTests` explains which store row is which good in prose. The rows are right (checked
  above), but a reader has to trust the comment. A `econ inspect` over a saved run would show the IDs; not
  worth a task.

## T2 (2026-12-23): the idle game's mod with code, built outside the solution

`samples/IdleGameCodeMod/` is a modder's project: in no solution, naming no project, path or setting of this
repository, installing one package. A build of it produces the pack `idle.code`, and the game's own tools
accept that pack beside the game's.

**What changed.** `samples/IdleGameCodeMod/`, new: `IdleGameCodeMod.csproj` (framework, implicit usings, tier
L, the one `Economicon.ModSdk` reference), `SalvageModule.cs` (the module, which registers after the game's
own `idle:game`), `DeclaredModules.cs` (the one line the loader reads), `pack/pack.json` (carries code, names
`code/IdleGameCodeMod.dll` as simulation), `pack/defs/goods.json` (the mod's own good, in the game's def
type), and `README.md`. `tests/Economicon.Quality.Tests/IdleGameCodeModProjectTests.cs`, new: the project is
in no solution and no solution filter, names no project reference, no parent-folder path and no setting only
this repository defines, installs the kit alone at the version `Directory.Build.props` ships, the manifest
says it carries code and names the assembly the build lays in, and every path and command the readme names
leads somewhere. `tests/Economicon.Quality.Tests/IdleGameCodeModBuildTests.cs`, new (slow): the committed
folder copied outside the checkout, restored from the packed feed alone, built, and then read - the pack holds
its manifest byte for byte, its content file and its assembly under `code/`, nothing in the folder names a
path into the checkout, `econ content validate` accepts both packs, and `econ content code` names the mod's
assembly loaded at tier L with a hash of its bytes. `tests/Economicon.Quality.Tests/ModRestoreSettings.cs`,
new: the restore settings both mod fixtures write, lifted out of `ModOutsideTheRepositoryTests` rather than
copied.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 108.6s, no "Notes for review" lines.
`IdleGameCodeModProjectTests` 7 passed; `IdleGameCodeModBuildTests` 5 passed; the slow fixtures this change
touches (`ModOutsideTheRepositoryTests`, `GamePublicApiTests`, `IdleGameCodeModBuildTests`) 34 passed in 59s.

**What I looked at, not only the tests.** I did the readme's own steps by hand, in a folder outside the
checkout, with nuget.org left in the source list as the readme tells a modder to leave it:

- `dotnet pack Economicon.slnx -c Debug -o <feed>` produced the four packages, `Economicon.ModSdk` among them.
- `dotnet build` in the copied folder restored in 340 ms and wrote `pack/` beside the output holding exactly
  `code/IdleGameCodeMod.dll`, `defs/goods.json` and `pack.json`.
- `econ content validate samples/IdleGame/pack <built pack>`: "2 packs in load order", `idle` then
  `idle.code 1.0.0 follows-dependency idle code:code/IdleGameCodeMod.dll@simulation needs:idle`, defs read
  and checked, fingerprint `0x1B929A6CDAF9BF89`, no faults.
- `econ content code` over the same two: "1 code pack", `code/IdleGameCodeMod.dll@simulation L loaded`, hashed
  `0x1430A1F6CD321004`.
- `econ content def --id idle.code:scrap`: the mod's good at slot 13, its seven fields each pointing back at
  `idle.code defs/goods.json`, so the pack's data is read as the game's own is.
- A scenario of my own over the two packs ran 40 ticks and reported `run.code` naming the mod's assembly with
  the same hash. To check the module is really made rather than only loaded, I pointed its `DependsOn` at a
  module that does not exist and ran again: "Module 'idle.code:salvage' depends on module 'idle:nothing',
  which is not among the modules the world is built from." The mod's module is registered, and only when the
  scenario names it among the world's modules - a pack's code is added to the catalogue, and the host still
  chooses what the world is built from (`src/Economicon.Cli/ScenarioCode.cs:51`). T3 and T5 build on that.

**One line for each "Notes for review" entry.** The check found none. Two existing tests changed, each
because this task adds a project and a pack:

- `PresentationArchitectureTests`: `IdleGameCodeMod` added to the list of projects held apart from
  presentation. It is a new simulation-tier project, and the list exists so a new one cannot go unchecked.
- `CommittedPackTests`: the two sweeps that *open* every committed pack now skip a pack whose code a build
  lays in. Its manifest is still read by the sweep above them. See the decision record below.

### Decision: what the mod with code is built against, and where its pack is read from (T2, 2026-12-23)
**Options:**

- *The kit alone, with the game reached by ID.* `Directory.Build.props:15` lists what the engine packs:
  `Economicon.Core`, `Economicon.Content`, `Economicon.Sim`, `Economicon.ModSdk`. `IdleGame` is not among
  them, so no feed can carry the game's assembly; a mod that wanted it would need a `Reference` with a
  `HintPath` into a game installation, which for this sample means a path into the checkout - the one thing
  the goal item forbids. What the mod gives up is the game's own constants: it names `idle:game` and
  `idle:good` as strings rather than as `IdleModule` or `IdlePack` members. The kit's own design already
  takes this shape: `src/Economicon.ModSdk/Economicon.ModSdk.csproj:19` references the engine with
  `ExcludeAssets="runtime"`, because a copy of an assembly beside a mod is a second one the loader can bind
  to, whose types are not the running host's.
- *The game's assembly beside the mod.* Gives compile-time names for the game's modules, stores and def
  types, and would catch a renamed store at build time instead of at load. It costs the game a package of its
  own (a game repo would have to pack and version its API), and until it has one the reference can only be a
  path, which is what this task's second item exists to prevent. Nothing in the repo does it: every committed
  mod that is held up as a mod (`testmods/`) sits in this solution and uses project references, which is
  exactly the shortcut this sample must not take.
- *Where the pack is read from.* The kit lays the pack out at the build output's `pack/`
  (`src/Economicon.ModSdk/build/Economicon.ModSdk.targets`, `EconomiconLayOutTheModsPack`), mirroring the
  committed `pack/` folder and adding the assemblies under `code/`. So the committed folder is a *source*
  pack: its manifest names an assembly that is not there until a build has run, and
  `PackManifest.AssemblyNotInThePackFault` (`src/Economicon.Content/PackManifest.cs:167`) refuses it. The
  tests therefore read the pack where the build writes it, never where it is committed, and the committed
  sweep that opens every pack skips it for the same reason.

**Sources:** the files above, all opened in this session; `work/m6-mod-sdk`'s fixture
`tests/Economicon.Quality.Tests/ModOutsideTheRepositoryTests.cs`, which is the shape this test follows; and
the hand runs quoted under *What I looked at*, which are the measurement: the restore took 340 ms and the
build 2.3 s against a feed holding the four packages and nothing else.

**Chosen:** the kit alone, with the game named by ID, and the pack read where the build lays it. It is the
only option that meets the goal item ("built outside the engine's source from the mod kit alone") and the
only one a modder can follow today, since the game ships no package. If a game ever packs its own API, a mod
adds that one package reference and the strings become members; nothing else here changes.

**Follow-ups noticed (not tasks).**

- `econ content validate` checks defs against the def types the *host's* modules register
  (`src/Economicon.Cli/ContentCommand.cs:78`, where the load is built before the pack's code is touched), so
  a code mod that brings a def type of its own cannot have its own defs checked by this tool. This mod's
  content is in the game's def types, so nothing here is blocked. Worth a look if a later mod brings a type.
- `GamePublicApiTests`'s own words call what it sweeps "every simulation project committed beside the engine
  under samples", which is now a mod as well as a game. The sweep is right either way; the sentence is stale.

## 2026-12-23 - T3: the C# mod's store, its system and its own command

**What changed.** The mod now adds something to a world instead of only loading into one.
`samples/IdleGameCodeMod/SalvageModule.cs` registers a salvage yard: a table store `idle.code:heap` of one
row and two whole counts (scrap on the heap, scrap taken off it), a system `idle.code:salvaging` that writes
it every tick, and a command `idle.code:take-scrap` the game has not got.
`samples/IdleGameCodeMod/SalvagingSystem.cs` is the tick's work (the town throws scrap on the heap at a steady
rate, whatever the player does, so the store changes every tick of every run).
`samples/IdleGameCodeMod/TakeScrapAction.cs` is the order, which checks before it writes: an order for none,
for less than none, or for more than the heap holds is refused with `idle.code:not-in-the-heap` and changes
nothing. `samples/IdleGameCodeMod/Haul.cs` is its payload, in the engine's byte format, so a host or a script
can send the order without this assembly. The readme gained the three new files and a section saying what the
mod adds and how to see the heap through `econ inspect`.

`tests/Economicon.Quality.Tests/IdleGameCodeModBuildTests.Running.cs`, new: four cases over the pack the
existing fixture builds, so the gate pays for the feed and the restore once.
`tests/Economicon.Quality.Tests/ModdedWorld.cs`, new: a world of the game's pack and the built pack, made the
way a host makes one (packs read for content, the mod's module made from the code its pack carries), naming
no type of the mod.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 95.3s, no "Notes for review" lines.
`IdleGameCodeModBuildTests` 9 passed in 7s (the five pack cases of T2 and the four new ones):
`Run_OfTheGamesPackAndTheMod_WritesTheModsStoreEveryTick`,
`Command_OfTheModsOwn_TakesTheScrapItAsksForOutOfTheHeap`,
`Command_AskingForMoreScrapThanTheHeapHolds_IsRefused_AndChangesNothing`,
`WarmedTick_OfAWorldOfTheGameAndTheMod_AllocatesNothing`.

**The allocation number.** 0 bytes over 100 measured ticks after 100 warm-up ticks, on the calling thread, in
a world of the game's pack and the built mod with one worker thread. Machine: AMD Ryzen 9 9950X3D (16 cores),
32 GB, Windows 11 10.0.26300, Debug build, with the owner's other programs using a third to a half of the PC
during the pass.

**What I looked at, not only the tests.** I built the mod by hand from a packed feed, in a folder outside the
checkout, and ran the game's own tools over it:

- `econ run` over a scenario naming both packs, with the snapshot kept: "Ran 'idle:play-the-code-mod': 7 of 7
  ticks of 8 systems, seed 7. Pass. World built from 2 packs: idle 1.0.0, idle.code 1.0.0" - eight systems,
  which is the game's five plus the mod's one and the engine's own.
- `econ inspect` on that snapshot for `idle.code:heap`, with both packs named: "store idle.code:heap,
  columns long long, 1 row, 0 21 0" - 21 units after 7 ticks, and 0 taken. At 13 ticks the same query answers
  39, which is the store changing from tick to tick.
- The same run with the order for ten units: the heap ends at 20 and the tally at 10.
- The same run with an order for a million: "commands {submitted 1, applied 0, rejected 1}" and
  "rejectedCommands [{tick 6, slot 0, type 'idle.code:take-scrap', reason 'idle.code:not-in-the-heap'}]",
  with the heap at the 30 the ticks put there and nothing taken.

**Decisions.** Chose a store of one row over one row per good: the mod cannot enumerate the game's goods
without the game's assembly (`DefDatabase.AllOf<TDef>` is generic over the def type, and the game ships no
package), so a row per good would have to be a count the mod guesses. Recorded as A3 in questions.md: the
mod's one rate stays a constant in its code rather than data, with the engine gap that forces it written down
below. Two settings changed, each because this task measures a tick of the mod's world:
`tests/Economicon.Quality.Tests/Economicon.Quality.Tests.csproj` gained
`<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` and a reference to `Economicon.Testing`,
which `Economicon.Testing.Allocation` needs to give an exact count; the fixture is `[NonParallelizable]` for
the same reason. The check found no "Notes for review" lines for either.

**Follow-ups noticed (not tasks).**

- **A failing scenario that loads content packs crashes instead of reporting its failure.** `econ run` bundles
  the first failure by replaying the run (`src/Economicon.Cli/ScenarioRun.Bundle.cs:91`), and that playback is
  given the world's defs and rules but no pack list, so its content fingerprint says "packs: none" and
  `ReplayedRun.RefuseUnlessRecordedHere` throws `ReplayRecordedElsewhereException`. Reproduced on the
  committed `idle-mod` scenario with one claim changed to fail, so it is nothing to do with code mods: every
  scenario that fails with packs loaded dies with a stack trace instead of saying what broke. Not in any
  *Done when* item, so not a task here, but it blinds anyone debugging a scenario of this goal and breaks the
  "errors say where" rule.
- `econ content validate` cannot check a def of a type only a pack's own code brings (noted under T2, and now
  the reason for A3). A mod that wants its numbers in data needs this.
- A mod's module cannot read a store another module registered: `ModuleBuilder` hands back only the stores the
  module itself adds, and `WorldPartBuilder` gives a part the world's systems but not its stores. So this
  mod's heap stands beside the game's stock rather than drawing on it. Nothing in this goal needs it; a mod
  that wanted to tax the game's coins would.

## 2026-12-23 - T4: the mod's own command asked from outside, and no engine or game file naming a mod

**What changed.** A module can now register **console commands**, and a world being served answers them from
outside the process it runs in. `src/Economicon.Sim/ConsoleCommandDeclaration.cs` is what a module declares
(an ID, one line saying what asking does, and what answers it); `ConsoleAnswer` is what comes back, said or
refused; `RegisteredConsoleCommand` is what a host reads the list back as; `WorldConsole` holds the registry
and refuses an ID a second module registers; `ModuleBuilder.AddConsoleCommand` and
`World.ConsoleCommandCount` / `GetConsoleCommand` / `RunConsoleCommand` are the public surface. A console
command answers the world between ticks and cannot change it: a write from one is refused by the world's own
store access check, which lets a store be written only by the system that declared the write
(`src/Economicon.Sim/SystemStoreAccess.cs:290`), so the engine's one mutation path needed nothing added to
hold.

On the CLI side `world:console` is a new served method (`src/Economicon.Cli/ServedWorld.Console.cs`): given a
command and an argument it answers what the module says; given no command it lists every console command the
world's modules registered with what each does; a command no module registered, and an argument the module
refuses, come back as refusals naming the command, with the engine's usual exit code 3.

The idle game's C# mod gained `samples/IdleGameCodeMod/YardReport.cs`: `idle.code:yard` says what the heap
holds, how much the run has taken off it, and whether the haul the caller names could be taken now - the
question worth asking before sending `idle.code:take-scrap`, which the tick refuses if the heap is short. An
argument that is not a whole number of units above zero is refused with what a haul is, and nothing changes.
The readme gained the file and a section with the three commands to type.

**An engine defect this found and fixed.** `econ serve` could not serve any world whose module comes off a
pack's code - which is every world with a code mod in it. `econ run` reads the code its scenario's packs carry
into the catalog before it looks the modules up (`ScenarioCode.AddedTo`, `src/Economicon.Cli/RunCommand.cs:65`);
serve did not, so it refused the scenario with "this program does not have" before a run folder existed.
`ServeCommand` now does the same and carries the loaded code's hashes and load cost into the run, so a served
run's fingerprint names the mod's assembly as a run's does. Covered by
`Console_OfAModuleThePacksOwnCodeBrought_IsAnsweredByAServeOfThatScenario`, which fails without the fix
("No world was ever served out of ...").

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 349.8s, one "Notes for review" line (below).
`IdleGameCodeModBuildTests` 12 passed in 53s - the five pack cases of T2, the four of T3 and
`Console_OfTheModsOwnCommand_IsAnsweredByTheModFromOutsideTheRunningGame`,
`Console_WithAnArgumentTheModRefuses_IsRefusedNamingTheCommand_AndTheWorldDoesNotMove`,
`Console_WithNoCommandNamed_ListsTheModsOwnCommandAndWhatItMeans`. `WorldConsoleCommandTests` 7 passed
(listing, the module's own answer, a refusal and its reason, the world unmoved by one, an unregistered
command, two modules sharing an ID failing the load, and a write from a console command refused).
`ServedConsoleTests` 5 passed. `IdleGameModsNamedByNoGameOrEngineFileTests` 12 passed: four names
(`idle.mod`, `idle.code`, `IdleGameMod`, `IdleGameCodeMod`) swept over `src/` and over
`samples/IdleGame/`, each with a case pointing the same search at a folder that does name them.

**What I looked at, not only the tests.** I made a pack carrying the stand-in mod's assembly by hand, served
it with the `econ` built in this worktree - whose catalog has no module of that mod - and asked it:

- `econ call world:console`: `{"tick":0,"count":1,"commands":[{"command":"testmod:lane","means":"Says how
  many crates have gone down the lane you name."}]}` - the list, with the module's own words.
- `econ call world:console --command testmod:lane --argument 0` after one step:
  `{"tick":1,"command":"testmod:lane","says":"lane 0 has taken 1 crates"}`.
- The same for lane 9: exit 3 and "console command 'testmod:lane' refused '9': '9' is no lane of the desk:
  the desk has three lanes." - the module's reason, with the command named in front of it.
- `--command testmod:nonsense`: exit 3 and "'testmod:nonsense' is no console command of this world: it
  registers testmod:lane."

The idle mod's own command is asked by exactly these commands in the three cases above, which assert the
answer text, the refusal and the list; the mod itself is built from the packed feed there, which is too slow
to do by hand in a session.

### Decision: how a mod's console command is reached while no game has a console of its own (T4, 2026-12-23)
**Options:**

- *A registry on the module API, reached through the control API (chosen).* Prior art does it this way.
  Factorio's `remote.add_interface(name, functions)` is one global registry any script calls by name with
  `remote.call(interface, function, ...)`, which hands the caller the value the mod returned, and it refuses
  a second interface of the same name outright ("If the name matches any existing interface, an error is
  thrown") - the duplicate rule `WorldConsole.Add` now keeps. Paper's command API registers a Brigadier tree
  once per server and the console is one more sender on the same tree; a bad argument is a
  `CommandSyntaxException` whose message goes back to the sender in red rather than a crash, which is the
  shape `ConsoleAnswer.Refuses` takes. Our own design doc already asks for exactly this: section 4.6 lists
  console commands among what `IModule.Register` adds, and section 9 says the in-game console runs "the same
  command registry as the CLI". Cost: a declared public engine API, 41 lines of it.
- *No registry: a mod ships its console command as a sim command type and callers send bytes.*
  `world:submit-command` already exists and would need nothing. But it answers where the order landed, not
  what the mod says; a caller must know the payload's byte layout; and a question that only reads the world
  (what is on the heap?) would have to be a state change to be askable at all, which design section 4.7
  reserves commands for.
- *A new `econ` verb that loads a world and runs the command over it.* Reaches a saved world, not a running
  one, so the goal item ("a run of the game ... from outside the running game") would still not be met, and
  it would duplicate the serve path a console client already uses.

**Sources:** `lua-api.factorio.com/latest/classes/LuaRemote.html` and the Paper command API pages
(`docs.papermc.io/paper/dev/command-api/basics/{registration,arguments-and-literals,executors,exceptions}/`),
both read in this session; `docs/design/2026-12-04-engine-design.md:200` and `:452`;
`src/Economicon.Sim/SystemStoreAccess.cs:290` for what stops a console command writing a store; the hand runs
quoted above.

**Chosen:** the registry, with `world:console` on the control API as the way in. It is what the design doc
already names, the only option that answers with the mod's own result from a running game, and the registry
an in-game console will read when one is built - at which point nothing here changes but the client.

**Decisions.** Chose two arguments (`--command` and `--argument`) over one typed console line
(`--line "idle.code:yard 20"`): a caller sending JSON gives two fields rather than quoting a string the host
splits, and `world:submit-command` next to it already takes `command` plus its payload. The cost is that
`command` names a console command to one method and a command type to another, which `CallCommandTests` now
says apart by method. Chose to keep a console command read-only rather than letting it submit a command for
the caller: the world refuses the write either way, and a mod that wants a change submits the order it
already has.

**Reason for the one "Notes for review" line.** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: the
console command registry is a public engine API a mod must be able to reach, so its 41 entries are declared
there (the acceptance item asks for exactly this).

**Follow-ups noticed (not tasks).**

- `econ sweep` has the serve bug this task fixed: `SweepCommand.cs:33` calls `RefuseWhatItHasNot` on the
  catalog it was handed, with no `ScenarioCode.AddedTo` before it, so a sweep of a scenario whose module
  comes off a pack is refused the same way a serve was. Nothing in this goal sweeps a modded scenario; T5
  will say whether it needs one.
- A console command is reached only through a served world. `econ inspect` over a snapshot cannot ask one,
  because a snapshot carries state and not a world's modules; if an agent ever wants to ask one without a
  serve, that is the gap to close.

## 2026-12-24 - T5: both mods in one world, at four thread counts and on three systems

**What changed.** The C# mod ships a scenario of all three packs at once:
`samples/IdleGameCodeMod/both-mods.json` names the game's pack, the data mod and its own pack by paths
relative to itself (`pack`, `../IdleGame/pack`, `../IdleGameMod/pack`), so the file runs unchanged wherever
the three folders sit side by side. It plays 2,000 ticks with the game's rules checked every tick
(`checkInterval: 1`), gives nine orders - three standing sell orders, three workshops, an upgrade and two of
the C# mod's own `idle.code:take-scrap` - and ends on seven claims: the mod's heap and what has been taken
out of it, the data mod's own workshop kind with its cost curve, the gems its recipe made and sold, and the
coins the run holds.

`IdleGameCodeModBuildTests.WithIdleGameMod.cs` runs it: the fixture lays the three packs out as a player's
install has them (`IdleGame/pack`, `IdleGameMod/pack`, `IdleGameCodeMod/pack` with the mod kit's own layout),
copies the committed scenario in byte for byte and hands it to the `econ` built beside the tests. Six cases:
the run with its claims, the content check over the three packs, one hash at 1, 2, 8 and 32 worker threads, a
replay of the recording on a thread count it was not recorded on, a hundred thousand bot ticks of that world,
and a warmed tick of it allocating nothing. `ModdedWorld` now takes a pack list and a thread count and
advances a world with a bot playing it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 228.7s, four "Notes for review" lines
(below). `IdleGameCodeModBuildTests` 18 passed in 30s - the twelve of T2 to T4 and the six here. What the
cases printed:

- `Run_OfTheScenarioTheModShips_EndsOnOneHash_AtOneTwoEightAndThirtyTwoThreads`: all four end on
  `b9157e3eea5fa87b`.
- `Replay_OfTheRunOfThatScenario_EndsOnTheHashTheRunEndedOn`: 21 of 21 checkpoints compared, final hash the
  run's own.
- `Bot_PlayingAHundredThousandTicksOfThatWorld_NeverLetsItGoBackwards`: 100,000 ticks, 300,000 units
  salvaged (three a tick, never once fewer than the tick before), 16,653 restarts, 0 commands refused, the
  four rules checked on every one of the 100,000 ticks.
- `WarmedTick_OfAWorldOfTheGameAndBothMods_AllocatesNothing`: 0 bytes over 100 measured ticks after 100
  warm-up ticks.

**What I looked at, not only the tests.** I ran the CI script by hand in this worktree
(`pwsh -NoProfile -File .github/idle-mods-trail.ps1 -Econ src/Economicon.Cli/bin/Debug/net10.0/econ.dll
-Work tmp/t5 -Out tmp/t5/trail.txt -Configuration Debug`): it packed the solution, built the mod from the
feed alone, laid the three packs out and ran the scenario, exit 0 with all seven claims held. Then by hand
over its install: `econ run ... --threads 1|2|8|32` gave `b9157e3eea5fa87b` four times, and
`econ replay <the 1-thread recording> --pack ... --threads 8` answered
`"checkpointsCompared":21,"finalHash":"b9157e3eea5fa87b","firstDifferingTick":null`. The trail it wrote is
1,289 bytes, line feeds only and no byte order mark, and `.github/compare-trails.ps1 -Required
"idle:both-mods"` accepts it. `econ content ids` over the three packs lists all fourteen defs of the load,
which is where I read the rows the scenario's claims name.

**The CI file changed, and why.** `.github/workflows/ci.yml` gains one job, `idle-mods`, over the same
machines the check job uses (Windows, Linux x64, Linux ARM64, and macOS on `main` and on a run started by
hand, as `.github/ci-machines.ps1` has it), and `compare-trails` gains one step comparing what they wrote.
A job of its own because nothing else in CI needs what this needs: the mod is built the way a modder builds
it, which is a pack of the whole solution into a feed and a restore from it, three or four minutes a machine
that the check job should not wait for. The step's count is the `codetrails` output - one file per machine
and none from the native build, which refuses a pack that carries code - and `-Required "idle:both-mods"`
names the trail's own line, so files that never had a line appended cannot compare equal and pass.
`.github/idle-mods-trail.ps1` is the new script the job runs; it writes only the run's own results (the final
hash, every checkpoint, and what each claim found) and no timings, which differ between machines by design.

**An engine defect this found and fixed.** A run over content packs whose claim failed could not write its
failure bundle: `ScenarioRun.BundleTheFirstFailure` plays the run's own replay again, and the host it built
for that playback named the defs and rules of the run but not the fingerprint of the content they came from,
so `ReplayedRun.RefuseUnlessRecordedHere` refused the playback as recorded over other content ("packs: none")
and the verb left an unhandled exception and exit -532462766 where the failed claim should have been. Every
scenario with a `packs` list reaches it, this goal's among them - a claim of the scenario above failing in CI
would have been reported as a crash. `ScenarioRun.Bundle.cs` now passes `Content = Fingerprint`, and
`Run_OverAPackWhoseClaimFails_BundlesTheFailure_AndSaysNoMoreThanTheClaim` fails without it.

### Decision: where a code mod's own scenario file lives (T5, 2026-12-23)
**Options:**

- *Beside the pack, in the mod's own folder (chosen).* The mod's folder is what a modder copies and what the
  readme describes, and `IdleGameCodeModBuildTests.CopyTheCommittedMod` already carries everything in it but
  `bin/` and `obj/` into the modder's folder, so the scenario travels with the mod with no build file naming
  it. Its paths are relative to itself, which is what `docs/formats/scenario-file.md:57` says a scenario's
  pack paths are, so the committed file and the copy in an install resolve the same three folders.
- *In a `scenarios/` folder under the mod, as `samples/SampleDataMod` and `testmods/TestMod` have it.* The
  convention, and it does not work here: `src/Economicon.Cli/Economicon.Cli.csproj:43` publishes every
  `samples/*/scenarios/*.json` beside the binary, naming no sample folder, and
  `CommittedScenarioTests.EveryCommittedScenario` then sweeps whatever arrives there. This scenario names a
  pack the mod kit only lays out at build time, so from beside the binary it cannot be loaded at all, and
  excluding it from that glob would put the mod's name in an engine file, which the goal forbids and
  `IdleGameModsNamedByNoGameOrEngineFileTests` fails on.
- *In the repository's own `scenarios/` folder.* Worse than the above for the same reason, and that folder is
  swept by the multi-peer CI job (`.github/peered-scenarios.ps1`) and by
  `EveryScenarioRecordedAndReplayedTests`, neither of which can build a mod.
- *Written by the test, as the runs of T2 to T4 write theirs.* No committed file, so nothing a modder or the
  owner can run by hand, and the goal item asks for a scenario file.

**Sources:** `docs/formats/scenario-file.md:57` on how pack paths resolve; `src/Economicon.Cli/Economicon.Cli.csproj:43`
and `tests/Economicon.Cli.Tests/CommittedScenarioTests.cs:63` for what the glob publishes and what sweeps it;
the two gate failures the `scenarios/` folder caused in this session (`CommittedScenarioTests` and
`PackAndModScenarioTests.OfBothPacks`, which takes the one sample scenario and found two).

**Chosen:** `samples/IdleGameCodeMod/both-mods.json`, beside the pack and the readme. It is the only place
that is a committed, runnable file, travels with the mod, and leaves no engine or game file naming the mod.

**Decisions.** Chose to pack the whole solution in the CI script over packing the four projects the mod kit
needs: `PackedFeed` does the same thing for the fixture, so one command is right in both places, and a
package the kit gains later needs no change here. Chose to write the run's checkpoint hashes and claim values
as the compared file rather than `econ run --json` itself: the JSON carries each tick's nanoseconds, which no
two machines agree on. Chose to have the script write three empty MSBuild files in the modder's folder
(`Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props` turning central package
management off): MSBuild and NuGet walk every ancestor folder for them, so a work folder given inside a
repository would build the mod under that repository's settings - a runner's temp folder is outside one, and
this is what let me run the script here. What the mod may name of this checkout is still held to by
`ModdersFolder_AfterTheRestore_NamesNoPathIntoTheCheckout`, which builds outside it.

**Reasons for the "Notes for review" lines.** `.github/idle-mods-trail.ps1` and `.github/workflows/ci.yml`
changed: the CI job and script above, which the acceptance item asks for. `ci.yml:682` "removes a line from a
CI workflow" is that same job: `compare-trails`'s `needs` gained `idle-mods`, which the scan reads as the old
line removed. `src/Economicon.Sim/PublicAPI.Unshipped.txt` is T4's console command registry, with its reason
in T4's entry.

**Follow-ups noticed (not tasks).**

- The soak's greedy bot starts the run over 16,653 times in 100,000 ticks, one restart every six ticks. The
  game's own soak (`BotSoakTests`) only asks that it restarts at all, so nothing says whether that rate is
  what the data mod's cheaper curves are meant to give. A balance question for whoever tunes the mod, not a
  defect: every rule held on every tick.
- `econ sweep` still has the serve bug T4 fixed (noted there); nothing in T5 sweeps a modded scenario.
- The CI job pays for a whole-solution pack on each machine. If more goals need a built mod in CI, packing
  once in a job of its own and uploading the feed as an artifact would save that three to four minutes a
  machine.

## 2026-12-24 - T6: saves and fingerprints with both mods on

**What changed.** Four of the idle game's stores keep one row per def, in the content's own order, and nothing
in the state said which def a row was for. Each now carries a last column naming it: `idle:prices` the good,
`idle:kinds` the workshop kind, `idle:upgrades` the upgrade and `idle:restarts` the restart, written once as
the world is built (`IdleModule.NameTheDefOfEachRow`, `IdleModule.TheRowsOfEachDef`) and never again. Appended,
so every field index a scenario claim or a test already used is the index it was. Two test files hold the goal
items: `tests/IdleGame.Tests/IdleGameModSaveTests.cs` (the refusal, and that each row names its own def) and
`tests/Economicon.Quality.Tests/IdleGameCodeModBuildTests.SavesWithIdleGameMod.cs` (the four items end to end
over the built C# mod). `ModdedWorld` now also takes the fingerprint of its load, which is what a peer of that
world claims at the start of a shared game.

**Why the game and not the engine.** The engine's rule for a missing pack is `m3`'s, which the owner approved:
a pack is gone only when the saved state still *refers* to content it held, and a pack nothing needs may be
uninstalled (`src/Economicon.Sim/ContentRemap.cs:181`, and its own goal item "Removing an unused pack still
permits loading"). The idle game's state referred to content by row position alone, so there was nothing for
that rule to find - and the data mod adds one good, recipe, workshop kind and upgrade and removes one of each,
so the stores either side of it have exactly the same number of rows. A save made with the mod loaded into a
world without it with no word at all, and the game broke its own `idle:prices-in-band` rule on the next tick.
Design section 4.3 already required the fix: state refers to content by dense integer ID "and every snapshot
therefore carries the table that maps them back to `pack:name`". The game carried the numbers and not the
table. The options are in questions.md, A5.

**The four acceptance items, and what proves each.**

1. *A mod missing.* `Save_OfBothMods_ReadWithoutTheDataMod_IsRefused_NamingThatPack`: exit 3, nothing loaded,
   and the message names the pack and every def of it the state still holds. The rule that applies is the one
   above - design section 6, the load is refused with a list of exactly what is missing - and it applies
   because the state now names that content. Without the C# mod the refusal is the save head's module check
   instead (`Save_OfBothMods_ReadWithoutTheCodeMod_IsRefused_NamingTheModuleThatIsGone`), naming
   `idle.code:salvage`, which names the pack.
2. *Carries on where it left off.* `SaveOfAWorldOfBothMods_LoadedAndPlayedOn_ReachesTheHashOfAWorldThatNeverStopped`
   takes a world of all three packs a bot has played 48 ticks of, saves it, reads it back into a world of the
   same three packs and ticks both once: same tick, same final state hash.
   `Run_ContinuedFromASaveOfBothMods_TakesEveryCheckpointTheUnbrokenRunTook` does it through `econ run`: the
   shipped scenario cut at tick 1,600 with `--save`, carried on with `--load`, and every checkpoint the
   continued run took is the unbroken run's, from the tick of the save onwards.
3. *Fingerprints differ.* One case per cause: the data mod's content changed (one cost base, 400 to 401) moves
   the value and the content hash and leaves the pack list alone; its version changed (1.0.0 to 1.0.1) moves
   the value and the pack list; and a save made with one build of the C# mod, read over a second build of the
   same sources, reports the pack whose code moved with both hashes and is not refused for it
   (`Save_OfBothMods_ReadOverARebuildOfTheCodeMod_SaysThatPacksCodeMoved`). A version change moves the content
   hash too, because the canonical form a load is hashed over carries each def's pack version; the pack list
   is what says plainly which version is loaded.
4. *Peers whose mods differ.* Two worlds of the same three packs less one, handed to `PeerGroupBuilder` with
   the fingerprint each of them loaded. Without the data mod the peers' stores are identical and the start is
   refused over the content, naming `idle.mod`
   (`Peers_OfTheGameWithAndWithoutTheDataMod_AreRefusedBeforeTheirFirstTick_NamingThatPack`). Without the C#
   mod the group is refused one step earlier still, over the store the other peer holds and this one has not,
   `idle.code:heap`. Neither peer runs a tick.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 92.1s, the same four "Notes for review"
lines T4 and T5 gave and no new one. `IdleGameCodeModBuildTests` 27 passed (the 21 of T2 to T5 and the six
here); `IdleGame.Tests` 118 passed, the three of `IdleGameModSaveTests` among them.

**What I looked at, not only the tests.** Over the install `.github/idle-mods-trail.ps1` built in `tmp/t6`
(the pack, the mod built from the feed alone, the three packs side by side), by hand:

- `econ run without-the-data-mod.json --load halfway.esav` printed `Packs that are gone: 1 (idle.mod).
  Content that is gone: 3 (idle.mod:cutter (1 in state), idle.mod:gem (1 in state), idle.mod:sharper-saws
  (1 in state))`, then `Nothing was loaded. 1 pack missing: idle.mod` and the three names with their counts.
  Before the change the same command loaded the save without a word and the run broke a rule on its first
  tick.
- `econ run without-the-code-mod.json --load halfway.esav` printed `The save is not of this world's modules:
  'idle.code:salvage' 1.0.0 is in the save and not in this world.`
- The shipped scenario run whole ends at tick 1999 on `99036c8d9d3f19a6` with all seven claims held; cut at
  1,600 and carried on, every checkpoint of the second leg (1600, 1700, 1800, 1900) is the whole run's.
- The whole run's hash moved from T5's `b9157e3eea5fa87b` to `99036c8d9d3f19a6`: the four new columns are
  state, so they are in the hash. Nothing compares against a recorded idle hash - the CI trail compares one
  machine against another, not against a committed baseline - so this is a new number and not a broken one.

### Decision: where to make the idle game's saves honest (T6, 2026-12-24)
**Options:**

- *A content reference in each store the game keeps a row per def for (chosen).* Four appended columns, each
  written once at world build and never touched by a tick. A save then carries those `pack:name` entries in
  its ID table, and the engine's existing rule refuses a load over content any of them is gone from, with the
  precise list design section 6 promises. Honours design 4.3 without touching the engine, changes no existing
  test's expectation, and makes each store readable on its own through `econ inspect`.
- *The engine refuses any save whose pack list has lost a pack.* Shorter, and it would cover every game
  however it lays out state. Reverses `m3`'s approved rule that a pack nothing needs may be uninstalled, and
  takes the precise list of missing content away behind a refusal from the head, so the six cases of
  `SampleDataModSaveTests` would be rewritten. Reopening an approved engine rule is not this goal's.
- *One side table naming every def the rows stand for.* One store instead of four columns, and no duplication
  across the four stores whose rows are goods. Rejected: a reader of `idle:prices` would have to cross-
  reference another store to learn what row 2 is, where the column is right there
  (.claude/rules/visibility.md).

**Sources:** `src/Economicon.Sim/ContentRemap.cs:181` and its comment for the rule `m3` settled;
`docs/design/2026-12-04-engine-design.md` sections 4.3, 6 and 7 for what a snapshot must carry, what a load
with a different pack list does, and what the fingerprint covers; `docs/formats/save-file.md` lines 133 to 159
for what a save is refused on and what a rebuilt mod is not refused for; the run above, which loaded a save
into the wrong content before the change and is refused after it.

**Chosen:** The four columns. Thirty lines of the game's own module, no engine rule reopened, and the goal
item met by the engine's existing behaviour rather than by a new rule.

**Decisions.** Chose to append the columns rather than insert them: every field index a committed scenario
claim and every test already uses stays the index it was, and nothing but the hash moves. Chose to write them
at registration rather than from a system: the content of a world never changes under it, a tick must not pay
for them, and a save read into the world rewrites the column to this run's numbers for the names the save
gave them. Chose to take `ModdedWorld`'s fingerprint in its constructor, while the pack set is open, because
that is the only place it can be taken (`ContentFingerprint.Of`).

**Notes for review.** This task added none: the four lines the check lists are T4's and T5's, with their
reasons in those entries.

**Follow-ups noticed (not tasks).**

- `econ run --load` answers a save whose modules this build has not with exit 2, the usage code, where
  `docs/formats/save-file.md` says a save a build cannot work with earns 3. The message is right and names
  the module. Both that case and a file that is not a save at all arrive as one exception type, and two cases
  of `RunSaveTests` expect 2 today, so telling them apart is a change of its own.
- A run started from a save takes no checkpoint at its own last tick and judges none of its claims: both are
  worked out as `scenario.Ticks - 1`, the last tick of a run that starts at nothing, which a run starting at
  the save's tick never reaches (`ScenarioRun.Hashes.cs:37`, `ScenarioFile.cs:257`). A continued run's
  checkpoints up to that tick are right, which is what T6 compares.
- A scenario cannot name an order for a tick past its own count, so a run cut in two cannot carry its
  remaining orders into the second leg: the orders have to fall in the leg that reaches them. An order a
  continued run does hold is never submitted either, because `ScriptedCommands.SubmitThoseAfter` matches the
  world's tick exactly and a tick already behind the load stops the queue.
- The columns catch content that is *gone*. A pack list that changed but still loads (a pack added) remaps
  each row's reference to the same name, while the game still reads the row by its index, so the two can
  disagree. An invariant that each row's reference is the def at that index would catch it loudly; nothing in
  this goal's use reaches it.

## 2026-12-25, merge of goal/m7-idle-game: one developer console, main's

Main now holds the reviewed developer console (work/m5-devtools-console), which gave modules a way to register
console commands of their own. T4 of this goal had built another. Main's is the one that stays; T4's registry
(`ConsoleCommandDeclaration`, `ConsoleAnswer`, `WorldConsole`, `World.RunConsoleCommand` and the rest, 41 public
API lines) is gone, and `src/Economicon.Sim` and `src/Economicon.Core` are now main's exactly.

**What T4 needed and main had.** A serve answers a module's command by its own name over the control connection,
with the arguments the module declared.

**What main lacked, and the smallest extension that gives it.** `econ call` knew only the names built into the
binary, so a mod's command could not be called or listed from a shell (a follow-up of main's own goal). Now:

- `world:console` takes no command any more. It answers a page of the console commands the world's modules
  registered, each with its name, what it does and what it takes, paged as `world:tunables` is.
- `econ call <command> --<argument> <value>`: a name the binary does not hold is looked up in that listing, and
  from there the call is read and sent as any other. Chose this over sending unknown names through unread: the
  world's own declaration is what says which values are numbers and which arguments there are.
- A refusal printed by `econ call` names what was asked, so a mod's reason is always read with its command. With
  no world served, an unknown name is a usage error, as before.

The mod's command is now `econ call idle.code:yard --units 20`, and answers fields rather than a sentence. The
stand-in mod keeps main's `testmod:crates`; this goal's `testmod:lane` asked the same question and is gone.
`econ serve` reading the code its scenario's packs carry (T4's fix) is kept beside main's views, screen and
crash guard.

**Tests, ported.** None of T4's proofs was dropped:

- `WorldConsoleCommandTests`: the module's own answer; a refusal with its reason that leaves the world as it stood
  (two tests, now one); and a write from a console command refused, all through main's `GetConsoleCommand(..).Runs`.
  The listing and two modules sharing a name were already covered by main's tests, which ask for more. Asking for
  a command nobody registered is no longer a call on the world: `ConsoleRegistryTests` (`IndexOf_ANameNoEntry...`)
  and `ServedConsoleTests` hold it.
- `ServedConsoleTests`: all five, by the command's own name. New: a value or argument the module did not declare
  is refused, and a command past the first page of the listing is found.
- `IdleGameCodeModBuildTests.Console`: all three. The bad argument is now two, a haul of 0 that the mod refuses
  itself and words where it declared a number.
- `CallCommandTests` needs no value of its own for `world:console`, so it is main's file unchanged.

## 2026-12-25 - Orchestrator: T7 and T8 can start
`goal/m7-idle-game` is merged here with its five screens, layout files, themes and texts, and the driving of widgets by ID. It is not
on `main` yet: it is getting two more tasks (T16, T15), a shared engine connection from a window's real input to a screen and a visible
window. Neither changes the screens' files. Do not build either here. The orchestrator merges them in before this goal's final gate,
so a finished goal still waits on `m7-idle-game` reaching main before it merges.

## 2026-12-25, T7: the data mod restyles a screen and adds a language

**What changed.** The mod grew a second pack, `samples/IdleGameMod/screens`, which carries no code either: it
patches the thirteen widgets of the game's market screen to carry a style class of its own, declares six
styles for that class under the game's own theme, declares German beside the game's English, and words four of
the market screen's lines in it. The game's program grew a repeatable `--mod <folder>` option, whose folders
are loaded as packs after its own four, and now declares the engine's language setting after its content load,
so the language a run is worded in is the player's own choice over the languages the packs brought rather than
a constant in the game's code (`GameScreens.Language` is gone).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 186.4s, with the same "Notes for review"
lines as before this task and no new one. New tests: `IdleGameModScreensTests` (3, on a GPU device) draws the
market screen with and without the mod and counts the pixels of each look's own button face and table fill;
`IdleGameModValidateTests` (3 new) reads the same restyle out of `econ content validate` and `econ content
def` with no game and no window; `IdleGameModPackTests.Readme_OfTheMod_SaysHowAScreenIsRestyledAndALanguageAdded`;
`IdleGameArgumentsTests` (2 new) and `IdleGameFailureTests` (1 new) for the option and for a mod folder with no
pack in it.

**What I looked at, not only the tests.** The game's own program, started by hand with both of the mod's packs:

- `IdleGame.Run --ticks 2 --screen idle.screens:market --mod samples/IdleGameMod/pack --mod
  samples/IdleGameMod/screens` reports `packs: idle, idle.keys, idle.look, idle.mod, idle.screens,
  idle.mod.screens` and a market screen of 14 widgets with 184 glyphs drawn.
- With `economicon:language` set to `de` in the player folder's `settings.json`, the same line reports
  `language: de` and the screen reads `Markt`, `Münzen: 0`, `Eine Einheit bringt 12.0017567396`, `Eine Einheit
  verkaufen`, with `Switch selling on its own` and the four buttons that leave the screen still in English:
  the mod's four wordings in use and every other line fallen back to the game's own language. `glyphsPending`
  was 0, so the font the theme names has the umlaut.
- `econ content def --id idle.screens:sell` over the four packs prints `styleClass text market at
  idle.mod.screens defs/look.json:19`; over the game's packs alone the field is not there at all.

### Decision: how a mod restyles one screen rather than the whole look (T7, 2026-12-25)
**Options:**

- *A style class on that screen's widgets, with the mod's styles declared for it (chosen).* A theme styles each
  widget kind once, so the mod patches the market screen's widgets to carry `"styleClass": "market"` and
  declares styles for that class; the engine lays a class style over the plain style of the kind field by
  field (`ThemeLibrary.Resolve.cs:102` and `RecordTheSlot`), so each entry names only what it changes. Exactly
  one screen changes, which is what the goal asks for, and both halves are visible in `econ content def`.
- *Patching the game's own styles.* One entry per colour and no widget patches at all, which is what the
  engine's own committed theme mod does (`testmods/packs/testpack-themes-mod/defs/themes.json`). Rejected for
  this goal: a style belongs to a theme and a widget kind, not to a screen, so patching the table style
  restyles the workshops and the upgrades screens too - the goal asks for one screen.
- *A theme of the mod's own.* The cleanest file, and nothing patched at all, but the theme in use is one per
  run, so it would restyle every screen and need a theme setting the game has not got.

**Sources:** `src/Economicon.UI/StyleDef.cs:33` and `WidgetDef.cs:82` for what a class is;
`src/Economicon.UI/ThemeLibrary.Resolve.cs:85-165` for a class style being laid over the plain style of its
kind, read in this session; `tests/Economicon.UI.Rendering.Tests/ThemeModPictureTests.cs` for a mod's colour
counted in a drawn picture, which is where this task's pixel evidence comes from.

**Chosen:** The style class. One screen, nothing of the game's own look touched, and a run without the mod
draws the game's own colours on the same screen (`Frame_OfTheMarketScreenWithTheDataMod_...`).

**Decisions.** Chose a repeatable `--mod` option over a folder the game searches (questions.md, A7) and the
engine's language setting over a row on the settings screen (A8). Chose to assert the restyle on the button
face rather than on the table's row fill, because a table's header strip is styled by the engine's own `header`
class whatever class the table carries, so the game's fill is still on the screen behind the headers; the row
fill is asserted as present with the mod and absent without it. Chose to hold the mod's layout-pack entry in
`ContentValidateLayoutPackTests.IdleGameMod.cs`, a file of that class named after the mod, because no file but
a sample pack's own may name it and that table is found on disk, not listed.

**Notes for review.** `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: one line removed, the
`GameScreens.Language` constant, because the language a run is worded in is the player's setting now and no
code of the game names one. The other lines the check lists are earlier tasks', with their reasons in those
entries.

**Test changes, with their reasons.** `CommittedPackTests.TheOrderWithTheSamplesDataMods` modelled a data
pack's place by its ID alone; a pack whose ID sorts ahead of the pack it depends on (`idle.mod.screens` ahead
of `idle.screens`) is held back behind it by the loader, so the model now places a pack's dependencies first
and takes the later of the two places. `ContentValidateLayoutPackTests`'s table was split so a sample mod's
entry lives in the file named after it. `ScreensFromThePackTests` reads the game's own language off a constant
of its own now that the game holds none.

**Follow-ups noticed (not tasks).**

- A player cannot pick the language from inside the game: the settings screen has no row for it
  (questions.md, A8), and `econ settings set` cannot set it either, because that run declares the engine's own
  settings and loads no game pack - the same gap the game's window size has.
- A mod cannot restyle the header strip of one screen's table. The strip is styled by the class `header` of
  the table kind, resolved without the table's own class (`WidgetTree.Styling.cs:126`,
  `TableWidget.Styling.cs:9`), so a mod that wants it restyles every table in the game. The readme says so
  plainly. Composing the two classes would be an engine change to how a style is resolved.
- `Run_WithAModFolderThatHoldsNoPack_NamesThatFolderAndWritesNothing` passed the first time it ran: the pack
  loader already answered a folder with no pack in it, and the option only adds folders to its list. It is kept
  as the proof that a player's own typed path is refused before a window is opened.

## 2026-12-25, T8: a pack's presentation side, loaded and resolved

**The task was split.** T8 was planned as "give the C# mod a screen of its own and drive both mods' widgets by
ID". Nothing of that was reachable: the engine listed a pack's presentation assembly and never opened it
("only simulation assemblies are read", docs/formats/pack-code.md), there was no way for an assembly to say
what interface it brings, and `Economicon.ModSdk` shipped the simulation half alone, so a mod could not
compile a presentation assembly at all. The *Done when* item "a screen bound to its own view model" cannot be
met without that groundwork, so it is this T8 and the screen itself is the new T9, with the driven test by
widget ID and the warmed-frame allocation count. No item of goal.md was dropped.

**What changed.**

- `LoadedCode.Of(packs, without, draws: true)` loads a pack's presentation assemblies beside its simulation
  ones; a headless run still leaves every one of them closed and lists the reason. A presentation assembly is
  held to no tier stamp, because the simulation never ticks it (the mod kit's tier P).
- `PackScreens.Of(code)` is the presentation half of `PackModules.Of(code)`: it reads
  `[assembly: DeclaredScreens(typeof(YourScreens))]` and makes exactly those types, in load order, refusing a
  declaration that cannot be used with the pack, the file and the reason. Four refusal kinds, each with a
  scenario in `LoaderRefusalsTests`: `assembly-declares-no-screens`, `declared-screens-unusable`,
  `screens-id-outside-its-pack`, `screens-threw-when-made`.
- `IPackScreens` is what a declared type implements: its own ID under its pack, `Register(ViewModelTypes)`,
  `Subscribe(World)`, `TakeTheNewest()` and `Bindings(TextLibrary)`. Every one of those is a call the idle
  game already makes for its own screens (`TheViewModelsTheScreensRead`, `GameReadings.Subscribe`,
  `ScreenBindings.Of`), so a mod's screens go the way the game's do.
- `Economicon.ModSdk` now carries `Economicon.Mods` beside `Economicon.Sim`, compile only, which brings the
  interface library, the renderer, the window and the engine's sound with it. `Economicon.Audio`,
  `Economicon.Platform`, `Economicon.Render`, `Economicon.UI` and `Economicon.Mods` are packed packages now,
  each with its own description.
- A presentation assembly is in no content fingerprint, even where the host loaded one (see the bug below).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 122.9s. Slow tests of the kit, run here
because they are what the kit change is about: `ShippedPackagesTests`, `HouseStyleStaysOutOfAModsBuildTests`,
`IdleGameCodeModBuildTests`, `ModOutsideTheRepositoryTests`, `IdleGameCodeModProjectTests`,
`CommittedPackTests` - 126 passed in 50s. New tests: `PackScreensTests` (6), `LoadedCodeTests`
(`Of_APackNamingAPresentationAssembly_LoadsItForAHostThatDrawsAndReportsNoTierForIt`), `PackModulesTests`
(`Of_ALoadAHostThatDrawsTook_BringsTheModulesOfItsSimulationAssembliesAlone`), `CodeFingerprintTests`
(`Fingerprinted_OfAPackWhosePresentationHalfAHostThatDrawsLoaded_IsWhatAHeadlessRunHashes`),
`LoaderRefusalsTests` (4 scenarios), `ModOutsideTheRepositoryTests`
(`ModOfThePresentationTier_CompilesAgainstTheInterfaceForAPacksScreens`,
`ModTheSimTicks_NamesNoPresentationAssemblyOfTheEngine`).

**A bug this task introduced and fixed.** Loading a presentation assembly put its bytes in the pack's hashed
files, so a game window and `econ run` over the same packs took two different content fingerprints: a save
made in the window would have refused to load in econ, and two players could not have shared a session
because one of them drew it. `LoadedCode.Fingerprinted` now leaves out every file the manifest names as
presentation (a private library a pack carries is in no manifest and is still hashed, because the simulation's
own assembly may be built on it). The test above fails when the filter is reverted.

**What I looked at, not only the tests.** `econ content code` over a pack carrying both halves, built by hand
from the stand-in mods: it reports `code/TestMod.dll@simulation L loaded`, `code/TestMod.Presentation.dll@
presentation skipped: this assembly runs in the presentation, and a run loads only the code the simulation
runs`, and one hashed file - the simulation assembly. That is the headless answer, unchanged, which is what
the fingerprint fix is about.

### Decision: where the contract between a game and a pack's screens lives (T8, 2026-12-25)
**Options:**

- *`Economicon.Mods`, the mod loader, with a reference to `Economicon.UI` added (chosen).* The contract names
  `ViewModelTypes` (presentation) and `World` (simulation) in one interface, because a mod's screens register
  the first and read their numbers out of the second.
- *`Economicon.UI`, with a reference to `Economicon.Sim` added.* Fails
  `PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState`, whose reason is that no type of
  presentation may name the world or its stores however the code is written.
- *A new engine project referencing both.* A presentation project in `src/`, so held to the same rule and
  failing it for the same reason.

**Sources:** `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:88-92` and `:264-271` for the
rule and its reason; `tests/Economicon.Session.Tests/LayerDependencyTests.cs:19-23` for the headless stack the
loader is not part of; `src/Economicon.UI/ViewModelTypes.cs:7-10`, which already says a mod's own code
registers its view models through the same call; `testmods/TestMod.Presentation/TestMod.Presentation.csproj`
for the halves a mod's presentation side already references. All read in this session.

**Chosen:** the loader. Nothing headless references it (`Economicon.Cli` and its own tests only), so no
headless host gains the interface library, and it is the one engine project the rules allow to name both
halves. Recorded for the owner as A9, because the one package the kit is now hands the drawing half to every
mod, a mod the simulation ticks included.

**Decisions.** Chose to return `IPackScreens` instances from `PackScreens.Of` rather than makers as
`PackModules.Of` does: the identity has to be read off the made object either way, so making it twice would
run a mod's constructor twice. Chose to keep `testmods/TestMod.BadScreens` and `testmods/TestMod.ScreensThrow`
out of `PresentationProjects` in the architecture test, with the reason in that file: those rules load an
assembly by name, and referencing a stand-in mod would put it in the default context, which is what the
loader's own tests go to lengths to avoid. Chose to have the packed feed read `Economicon.Mods`'s resolved
restore rather than `Economicon.Sim`'s, since the kit's graph now runs from there.

**Notes for review, with their reasons.** `src/Economicon.Mods/PackCode.cs:274` and `:291`: two
`UnconditionalSuppressMessage` for trimming, the same pair the module half already carries two files above,
because a type declared by an assembly loaded at run time from a pack was never seen by a trimmer. The
`.github/gate-*.slnf` and `macos-gate.slnf` changes add the two new stand-in mod projects, which
`GateSolutionTests` requires of every project of the solution. `Directory.Build.props`,
`ShippedPackagesTests` and `HouseStyleStaysOutOfAModsBuildTests` record the five newly packed packages and the
kit's second dependency. The public API files of `Economicon.Content`, `Economicon.Mods` and
`TestMod.Presentation` declare the new members; the other lines the check lists are earlier tasks'.

**Follow-ups noticed (not tasks).**

- `econ content validate` still reads a pack's screens against the engine's view models alone
  (`src/Economicon.Cli/ContentCommand.cs:107`), so a mod's own view model is not among them and a layout file
  binding to it is reported as naming a view model nothing registered. The loader can now resolve those view
  models; wiring them into the verb means loading a set's code before its defs, which is a reordering of that
  command. Until then a mod's screen bindings are checked by a game's own load, not by the tool.
- A pack's presentation assembly is not listed with what it declares anywhere on the CLI: `econ content code`
  says it was skipped, because that verb is headless. A verb that lists the screens a pack brings would need
  the same code-before-defs ordering.

## 2026-12-25 - Orchestrator: T8 and T9 swapped back
The session split T8 and wrote the new half under T8's number, which edits an existing task and stops the autopilot. The original task,
word for word, is T8 again and open; the half that was built (a pack's presentation side, loaded and shipped in the kit) is **T9** and
passes. Entries and commits of 2026-12-25 that say T8 mean T9. A split adds a new number and leaves the old text alone.

## 2026-12-25 - T8: the C# mod's own screen, and both mods' widgets driven by ID

**What changed.** The C# mod now brings a screen of its own, and a game drives a pack's screen through the
bindings that pack handed it. Three parts:

- *The engine.* `ScreenBindings` gained `Refresh`, `Reword` and `Clicked`, forwarding to the `BoundValues`
  inside it. A game holds one handle per screen on view, whatever view model it reads, so the same three calls
  drive its own screens and a pack's.
- *The mod.* `samples/IdleGameCodeMod.Screens` is the mod's drawing half (tier `P`, the kit's own word for
  presentation): a publication `idle.code:the-heap` on the ticked half, a view model `SalvageReadings` that
  subscribes to it, `SalvageScreens` handing the game the view model and fresh bindings of it, and
  `DeclaredScreens.cs` naming it. The pack the build lays out carries both assemblies; the layout the screen
  is read from is a **second pack**, `idle.code.screens`, committed as files beside it.
- *The game.* `IdleGame.Run` loads the code its packs carry (`LoadedCode.Of(packs, draws: true)`), registers
  each pack's view models through `ViewModelTypes`, subscribes each pack's screens to the world, takes their
  newest publication once a frame, and reads the session's command types off the world instead of listing the
  game's own - so a mod's order is carried by the session that was built for it. `GameScreens` opens a screen
  with a pack's bindings when the view the layout names is a pack's.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 184.1s`. New tests:
`BothModsOnTheGamesScreensTests` (3, slow, in the rendering project), `ScreenBindingTests` (2),
`ScreenLookTests` (1), `IdleGameCodeModProjectTests` (tier of each half, both halves' sources and manifest),
`IdleGameCodeModBuildTests` (the pack's four files, both assemblies in `econ content code`, the mod's screen in
`econ content validate`), `ContentValidateLayoutPackTests` (the screens pack on disk). Slow suites run here:
`Economicon.Quality.Tests` slow (390, green after the fixes below), `IdleGame.Rendering.Tests` slow (11).

**The allocation number.** 0 bytes over 32 measured frames after 32 warm-up frames, on the frame thread, with
both mods loaded and the mod's own screen in front of the player
(`Frame_WithBothModsOnAndTheCodeModsScreenOpen_AllocatesNoBytesOnTheFrameThread`). Machine: AMD Ryzen 9
9950X3D (16 cores), 32 GB, NVIDIA GeForce RTX 3090, Windows 11 10.0.26300, Debug build, Direct3D 12.

**What I looked at, not only the tests.** I built the mod by hand from a packed feed, in `tmp/t8` with the
repository's own build settings cut off, and ran the game's own tools and then the game over it:

- `econ content validate` over the game's two packs and the mod's two: 4 packs in load order (`idle`,
  `idle.code`, `idle.screens`, `idle.code.screens`), 6 screens, the last of them `idle.code:salvage at
  idle.code.screens defs/screens.json:21 view idle.code:salvage-view`, and "no faults".
- `econ content code` over the same: `code/IdleGameCodeMod.dll@simulation L loaded`,
  `code/IdleGameCodeMod.Screens.dll@presentation skipped`, one hashed file - the ticked assembly alone.
- The game's own program, 40 ticks on the mod's screen with both mods installed: 9 packs, `screen
  idle.code:salvage`, 7 widgets, 64 glyphs drawn and 0 pending, the heap table one row reading `117 0` at tick
  39 - three units a tick and nothing taken - and the two buttons leading to the game's workshops and to the
  market screen the data mod restyled.
- The same program on the game's own workshops screen: 16 widgets, among them
  `idle.code:workshops-to-salvage engine:button 'The salvage yard' opens idle.code:salvage`. The mod's button
  sits on the game's screen and leads to the mod's.

**A bug this task found and fixed.** The mod's first shape put its screen and wording defs in the pack that
carries its code. Every headless run of that pack then refused the whole load with 14 `unknown-def-type`
faults: a run that plays the simulation and draws nothing registers no screen def type. The layout moved to a
second pack, `idle.code.screens`, exactly as the data mod's screens already are
(`samples/IdleGameMod/screens/pack.json` says the same), and the readme now tells a modder to do that. The
bot, command and scenario cases over the built pack fail again if the defs are moved back.

**Notes for review this change adds.** `src/Economicon.UI/PublicAPI.Unshipped.txt` and
`samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the three new `ScreenBindings` members, the new
`GameScreens` constructor and `ScreensOfAPack`, declared because the build checks every public member against
those files. No test was removed, skipped or loosened.

**Flake seen twice, not reproduced.** Two runs of the fast tier (one standalone, one inside
`PublicApiGateTests`) died with "test host process crashed" while the PC was running a packed-feed build
beside them; both fixtures pass on their own and the gate has been green four times since, including that
nested one. Nothing in this change touches the crashed tier; recorded here in case it returns.

**Follow-ups (not tasks).** `GameScreens` refreshes a pack's screen only once the game's own readings have
published (`_readings.ShownTick > NothingPublished`), which is right for this game, where every publication
follows the same world tick, but a game whose packs publish before it does would want the gate per bindings.
`tests/IdleGame.Rendering.Tests` now links 17 helper files from `Economicon.Quality.Tests` so it can build a
mod from the packed feed; if a third project needs them they belong in a shared test project.

### Decision: how a game drives the screen a pack brought (T8, 2026-12-25)
**Options:**

- *Three forwarding members on `ScreenBindings` (chosen).* `ScreenBindings` is already the type-erased handle a
  screen is opened with, and `ScreenLibrary.Open` takes one; adding `Refresh`, `Reword` and `Clicked` lets a
  game keep exactly one field for the screen on view, with no branch on whose view model it is.
- *More members on `IPackScreens`.* The pack would have to be asked to refresh the screen, which means the
  game holds the pack and the bindings and keeps them in step; and `Bindings` makes a fresh `BoundValues` per
  opening, so a second opening through the pack would double-bind the widgets of the first.
- *A generic `BoundValues<TView>` field per view model.* Needs the game to know every view model type a pack
  might bring, which is the opposite of what a pack is.

**Sources:** `src/Economicon.UI/ScreenBindings.cs:18-74` (the handle and what it already erases),
`src/Economicon.UI/BoundValues.cs` (`Refresh`, `Reword`, `Clicked`), `src/Economicon.Mods/IPackScreens.cs`
(`Bindings` returning a fresh set), `samples/IdleGame.Presentation/GameScreens.cs:201-240` (the one field a
screen is opened and driven through). All read in this session.

**Chosen:** the three members. The widest part of it is three one-line forwards and three declared public API
lines; reversing it means moving the calls back behind a generic field, which is a day's work at most.

### Decision: where a two-project mod's pack and its layout live (T8, 2026-12-25)
**Options:**

- *The pack in the project at the end of the reference chain, the layout in a second pack beside it (chosen).*
  The kit lays out `$(MSBuildProjectDirectory)/pack/` with `$(OutDir)*.dll` under `code/`, and only the
  drawing half's output holds both assemblies, so that is the project that can lay out a pack naming both. The
  layout cannot ride in it, because a headless load of that pack registers no screen def type and refuses
  every def of one.
- *The pack in the ticked half, with a content-only reference the other way.* A circular project reference:
  the drawing half already names the ticked one for its publication ID.
- *One pack with the layout in it, loaded only by a game that draws.* Would make the mod's pack unloadable by
  `econ run`, `econ inspect` and every bot and save case of this goal - the headless half of the mod's own
  tests.

**Sources:** `src/Economicon.ModSdk/build/Economicon.ModSdk.targets:17-28` (the tier the kit demands and the
pack it lays out), `samples/IdleGameMod/screens/pack.json` (the data mod's reason for two packs, in the file),
`samples/IdleGameScreens/pack.json` (the game's own), and the 14 faults the one-pack shape produced in
`IdleGameCodeModBuildTests` this session. All read or run in this session.

**Chosen:** two packs. It is what the game and the data mod already do, it keeps the headless tools working on
the mod, and a player installs two folders instead of one - which the readme now says.

## Adversary round 1 (2026-12-25, commit 8a104d78): FIX FIRST

**Verdict:** FIX FIRST, two blocking findings. The review also re-ran the fast check on a saturated PC and hit a
test-host crash in `tests/IdleGame.Rendering.Tests`; the fast check run in this session before the review was
green (`tests (fast)` 119.3s).

**Findings that became tasks:**

- *Finding 1 (goal, `.github/idle-mods-trail.ps1:48,117,120-122`).* The `idle-mods` CI job - the goal's own proof
  of *Together* and of "CI green on all three systems" - cannot pass anywhere. T8 moved the code mod's pack into
  `samples/IdleGameCodeMod.Screens/pack`, and the T5 trail script still copies only `samples/IdleGameCodeMod`,
  builds `IdleGameCodeMod.csproj` and reads the pack from that project's output, where the kit lays out no pack
  (no `pack/` folder beside it, so `EconomiconLayOutTheModsPack` never runs). The script throws, and
  `compare-trails -Required "idle:both-mods"` then has nothing to compare. Nothing in the suite runs the script.
  Reproduced by running it exactly as CI does. Accepted: **T10**.
- *Finding 2 (untested, `tests/Economicon.Quality.Tests/IdleGameModsNamedByNoGameOrEngineFileTests.cs:25-27`).*
  The test behind "No game or engine file names either mod, checked by a test" sweeps only `src/` and
  `samples/IdleGame`, so the game's five other folders (`IdleGame.Run`, `IdleGame.Presentation`,
  `IdleGameScreens`, `IdleGameLook`, `IdleGameKeys`) are unguarded - exactly where a hard-coded `idle.code` path
  or the mod's button written into the game's own screens pack would hide. The property holds today, but by
  review rather than by the check. Accepted: **T11**.

**Found by the full check in this session (`check.ps1 -Full`, RED in 2,798.0s), not by the adversary:**

- `DefResolvingFuzzTests.Of_TheSamplePacksWithAFileGarbled_LoadsThemOrReportsEveryFaultWithPackFileAndLine`
  fails: the committed `samples/IdleGameCodeMod.Screens/pack/pack.json` names `code/IdleGameCodeMod.dll`, which
  exists only after a build, and the fuzz test sweeps the sample packs as committed. Same cause as finding 1 (the
  pack moved in T8). Accepted: **T12**.
- `Check_AfterEveryPublicApiChangeIsReverted_IsGreen` timed out at 15:00, and the run ended with a test-host
  crash, both while the adversary's own gate saturated the PC (150-196 `dotnet` processes). The T8 entries record
  the same rendering crash twice. Accepted: **T13**, to confirm on a quiet PC or fix.

**Notes the round settled (no task):** the `ModOutsideTheRepositoryTests.cs:49` "skips or retries a test" note is a
false positive - the guard pattern matches the assembly-name list `["Economicon.Audio", "Economicon.Platform",
...]`, and no test in that file is ignored, skipped or retried. Every other guard note already has its reason in a
T5, T7 or T8 entry, and the adversary confirmed the two `PackCode.cs` trimming suppressions hide no real defect.

**Follow-ups the round raised (not tasks, for the summary):** the save of a build whose code mod is gone exits 2
where `docs/formats/save-file.md` says 3 (already a T6 follow-up); `GameScreens.Draw` refreshes a pack's screen
only after the game's own readings publish; a second code mod with a def type of its own cannot be validated by
`econ content validate`; a mod's module cannot read a store another module registered; appended content
references catch content that is gone but not a pack that is added and shifts def slots; two players who each
build the code mod in their own folders get different code fingerprints (A6), reversible with `PathMap` in the kit.

## 2026-12-25 - T10: the both-mods CI job builds the project the pack now lives in

The idle-mods job's script (`.github/idle-mods-trail.ps1`) was pointed at the half of the C# mod the
simulation ticks, which is not the half the pack is authored in since T8 moved it: it copied one committed
folder out, built `IdleGameCodeMod.csproj` and looked for a pack beside that build, where the kit lays out
none. It now copies both committed folders side by side under their own names, builds
`IdleGameCodeMod.Screens/IdleGameCodeMod.Screens.csproj` (the half at the end of the reference chain, whose
one build produces both assemblies) and reads the pack from that project's output. The install is unchanged:
the built pack goes under the folder the shipped scenario sits in, which is what the scenario's own `pack`
resolves to.

**Test first, and one check that keeps the script and the fixtures in step.** The mod's layout - its two
folder names, the project a modder builds, the pack path under that project, and the trail line the run
writes - now lives in one place, `tests/Economicon.Quality.Tests/IdleGameCodeModLayout.cs`.
`IdleGameCodeModBuildTests` takes its three constants and its built-pack path from it, and the new
`IdleModsTrailTests.TrailScript_InstallsBothCommittedFolders_AndReadsThePackFromTheProjectThatLaysItOut`
holds the script's text to the same names. Written first and red against the old script ("Expected: String
containing `'IdleGameCodeMod.Screens'`"); pointing the script back at the old project and the old pack path
reddens it again (checked by mutation, then reverted). So moving the pack a third time fails a test in
seconds instead of only a CI job.

Two checks in `CiWorkflowTests` close the other half of the job, the comparison:
`CheckWorkflow_HoldsTheBothModsComparisonToItsLineOnEveryMachineThatLoadsModCode` (the `-Required
"idle:both-mods"` line and the machine count, both of which the comparison would otherwise pass without) and
`CheckWorkflow_ComparesTheFilesTheBothModsJobUploads_AgainstOneOfThem` (the one name the producing job, the
download and the reference have to agree on). Removing the `-Required` argument from ci.yml reddens the
first; checked by mutation and reverted.

**Evidence.** Fast check GREEN in 372.8s (the PC was 87% busy, so the 3s fast-test limit went unjudged).
The script run exactly as CI runs it - `dotnet build src/Economicon.Cli -c Release` then the script with
`-Econ src/Economicon.Cli/bin/Release/net10.0/econ.dll` - exited 0 and wrote a 29-line, 1,289-byte trail:
`idle:both-mods final value=0x99036c8d9d3f19a6`, 21 checkpoints from tick 0 to tick 1,999, and the seven
claims the scenario makes, every one of them at the value it claims (`idle.code:heap/0/0 found=5890`,
`idle:coins/0/0 found=49026`). Three copies of that file through `.github/compare-trails.ps1 -Expected 3
-Reference "idlemods-linux-x64.txt" -Required "idle:both-mods"` exited 0: "All 3 trails are the same bytes
and carry every line that was required." That is the whole chain of acceptance items 1 and 2, run here.

Chose holding the script by its text over running it in a test: a run of it packs the solution and restores
from a feed, which took about twelve minutes on this PC - far too slow for the fast tier, and a slow test of
it would be a second copy of what the CI job already does. The text check costs 11 ms and fails on exactly
the change that broke the job.

No new "Notes for review": `.github/idle-mods-trail.ps1 : changed (CI)` was already listed before this task,
from T5.

The two slow cases that read the built pack through the moved helper -
`Build_OfTheCommittedMod_FromTheKitsFeedAlone_Compiles` and
`ModsPack_HoldsItsManifestUnchanged_ItsContentFile_AndItsAssemblyUnderCode` - were run on their own and pass.

## 2026-12-25 - T11: the sweep for a mention of either mod now covers every folder of the game

"No game or engine file names either mod" was checked over `src/` and `samples/IdleGame` only, so the game's
five other folders were held to it by review rather than by the check - and they are where a shortcut would
actually sit: a hard-coded path to the code mod belongs to the host that loads packs
(`samples/IdleGame.Run`), and the mod's own button written into the game instead of patched in from the mod
belongs to a pack of defs (`samples/IdleGameScreens`).

`IdleGameModsNamedByNoGameOrEngineFileTests` now sweeps all six: `IdleGame`, `IdleGame.Run`,
`IdleGame.Presentation`, `IdleGameScreens`, `IdleGameLook` and `IdleGameKeys`. They are a table of folder and
a piece of text of that folder's own (`class IdleGameRun`, `"id": "idle.look"`), and both sweeps are driven
from it: `TheGamesOwnFolders_NameNeitherMod` over every folder and every one of the four names a mod is
known by (24 cases), and `TheGamesOwnFolders_OfWhatEachOfThemHolds_AreAmongTheLinesSearched` over the same
table (6 cases), so a folder added to the game cannot be swept without saying what proves the sweep reached
it. Pairing per folder rather than one case for all of them is what makes a folder that moved or emptied
fail: the old single pairing of the game's module would have passed with five folders unread.

**Evidence.** 37 cases in the fixture, all passing; the fast check GREEN in 624.8s (the PC was 73% busy).
A line naming a mod planted in each of the five folders that were not swept before - `idle.code` in
`samples/IdleGame.Run/GameContent.cs`, `IdleGameCodeMod` in `samples/IdleGame.Presentation/GoodRow.cs`,
`idle.mod`, `IdleGameMod` and `idle.code` in the manifests of the screens, look and keys packs - failed
exactly five cases, one per folder, and nothing else; reverted afterwards.

Two tests were renamed and widened rather than added beside the old ones:
`TheGamesOwnProjectAndPack_NameNeitherMod` and `TheGamesOwnProjectAndPack_OfItsOwnModule_AreAmongTheLinesSearched`
became the two above. The task changes what they check - the game is six folders, not one - and a second
fixture over the same property would be a near-duplicate of it. No behaviour was dropped: the game's own
folder and the text that proved the search reaches it are both still cases of the new tables.

## 2026-12-25 - T12: the committed code-mod pack now passes the sample-pack sweeps

**The sweep changed; the manifest and the committed layout did not.** The fuzz sweep over the committed
sample packs (`DefResolvingFuzzTests.TheSamplePacks`) took every folder copied beside the tests to be a pack
of files alone. Since T8 one of them is not: the C# mod's folder holds the pack the mod kit lays out, whose
manifest names two assemblies under `code/` that only a build produces. Opening it reported
`file-not-in-pack` before a single byte was garbled, so the sweep failed on a pack that is not a pack as it
stands. Changing the manifest would have meant a mod that does not declare its code, and committing the
assemblies would have meant build output in the repository, so the sweep is what was wrong: it now leaves
out a folder whose manifest names assemblies, which is the rule `CommittedPackTests.IsNotLaidOutByABuild`
already states for the same reason, read off the manifest bytes because the folder is all that is copied.
The same helper also leaves out a folder holding no manifest at all - build output an earlier layout left
behind, which is how the fault was first met here: `samplepacks/IdleGameCodeMod/pack` from before T8 moved
the pack, empty and still on disk, read as a pack with no manifest.

Nothing names a mod: the helper asks the manifest what it declares, so a code-carrying sample pack added
later is left out the day it is written and a data pack added later is fuzzed the day it is written.

**What the sweep leaving a pack out is now held to.** `CommittedPackTests` excluded packs a build lays out
and nothing said the exclusion covered anything: an assembly committed beside the pack's files, or a manifest
that stopped naming one, would have turned every sweep over committed packs into a sweep of all of them
while still reading as skipping one.
`ReadFromItsOwnFolder_EveryCommittedPackABuildLaysOut_NamesAnAssemblyUnderCodeItHasNot` now reads each such
folder through `FolderPack.Open` and `PackManifest.ReadFrom` - the engine's own reader - and requires one of
them to report `file-not-in-pack` for a path under `code/`. It names no mod: the path after `code/` is left
out of the expectation, which `SamplePackNamesTests` requires.

**Evidence.** Fast check GREEN in 243.7s (the PC was 82% busy), no new notes for review.
`Of_TheSamplePacksWithAFileGarbled_LoadsThemOrReportsEveryFaultWithPackFileAndLine` passes in 10s, where it
failed before the change on the two faults above.
`ReadFromItsOwnFolder_EveryCommittedPackABuildLaysOut_NamesAnAssemblyUnderCodeItHasNot` passes, and fails
when the case is reverted: with `carriesCode` and `assemblies` cut from the committed manifest it read
`samples/IdleGameCodeMod.Screens/pack: read clean` and the case failed; reverted afterwards.
The built pack is unchanged and still accepted - `ModsPack_HoldsItsManifestUnchanged_ItsContentFile_AndItsAssemblyUnderCode`,
`ContentCheck_OfTheBuiltPackBesideTheGamesPack_AcceptsBoth` and
`ContentCode_OfTheBuiltPack_NamesTheModsAssemblyLoaded_WithAHashOfItsBytes` were run on their own and pass.

**Looked at it with the tool.** `econ content validate samples/IdleGame/pack samples/IdleGameScreens
samples/IdleGameCodeMod.Screens/pack --json` ends 1 and reports exactly one fault:
`file-not-in-pack` at `pack/pack.json:9:15`, "this pack names 'code/IdleGameCodeMod.dll' as an assembly it
carries but holds no file there". That is the fault the sweep now leaves out and the new case pins, said by
the tool a player would run, with the pack, file, line and column.

**Follow-up.** `samples/IdleGameCodeMod.Screens/screens` is a pack of files alone, but
`CommittedPackTests.IsNotLaidOutByABuild` leaves it out of the load-order sweep too, because it reads the
projects beside the pack folder rather than the pack's own manifest. So `idle.code.screens` has no place in
`TheOrderTheCommittedPacksLoadIn`. Nothing is wrong today - the pack loads, and the mod's build tests read it
beside the built pack - but the order sweep covers one committed pack less than it reads as covering.

**Seen while finishing T12, for T13.** The fast check crashed a test host once on a clean tree, between two
green runs of the same tree minutes either side of it: GREEN in 243.7s at 82% of the PC busy, RED in 496.6s
with "the active test run was aborted, test host process crashed" at 90% busy, GREEN in 241.0s at 83% busy.
The build alone took 255.1s in the failing run against 28.8s in the green one after it, so the crash landed
in the run where the PC was most loaded and everything in it took longest. Nothing was uncommitted in any of
the three. Which project's host died is not in the check's output, which is the first thing T13 needs.

## 2026-12-25 - T13: the full check is green on this PC, and the test-host crash was a real bug

**The crash is real, and it is an access violation in mesh upload.** Three runs of
`tests/IdleGame.Rendering.Tests` on its own caught it on the first one, with the stack the gate never shows:

```
Fatal error. 0xC0000005
   at SDL.SDL3.SDL_CreateGPUBuffer(SDL_GPUDevice*, SDL_GPUBufferCreateInfo*)
   at Economicon.Render.MeshBuffer`1[MeshVertex]..ctor(App, Int32, Boolean)
   at Economicon.Render.MeshVersion..ctor(App, Mesh, MeshGeometry)
   at Economicon.Render.Mesh+<>c__DisplayClass17_0.<UpdateAsync>b__0()
   at System.Threading.ThreadPoolWorkQueue.Dispatch()
```

`Mesh.UpdateAsync` makes a replacement's GPU buffers on the thread pool, and nothing waited for one in
flight: `Renderer.Dispose` joined its own watcher thread but not the pool, and `Mesh.Dispose` skipped its
"run frames until the replacement completes" guard exactly when uploads had stopped. A host releases the
renderer and then the `App` the device was opened through (`GameHost.Release`), so a preparation that the
pool had not yet run reached `SDL_CreateGPUBuffer` on a released device: an access violation kills the
process with no code of ours running, which is why the gate only ever said "test host process crashed" and
could not say in which project. Load does not cause it; load decides whether the pool thread is late enough
for the device to be gone first, which is why six agent sessions on the PC brought it out.

**The fix.** `Renderer.Dispose` now stops uploads and waits for every replacement already making its buffers
before it releases anything (`StopPreparingMeshes`, the first statement of `Dispose`). Preparation is pool
work that waits for no frame - prepare the geometry, make the buffers, hand the version to the uploader - so
the wait ends on its own. `Mesh.UpdateAsync` counts its preparation before starting the task and clears the
count in the task's `finally`, under the lock the shutdown stops uploads inside, so a replacement cannot
start between the shutdown stopping uploads and its wait. `UploadsStopped` moved from the end of `Dispose`
to that lock; nothing outside `Dispose` can observe the difference, and the queued version is still released
by `_uploads.Dispose()` as before.

**Evidence.** `Shutdown_WhileAReplacementIsBeingPrepared_WaitsForItBeforeReleasingTheDevice` holds a
preparation at the `BeforeMeshPreparation` seam, starts the shutdown on another thread and requires it not to
return. Red before the fix on exactly that line ("the renderer released the device while a replacement was
still making its buffers"; the shutdown returned inside 300 ms), green after. It asserts the handshake rather
than provoking the access violation, because a test that reproduced the crash would kill the host it runs in.
The whole of `Economicon.Render.Tests` is green: 319 cases in 2 m 24 s.

**`check.ps1 -Full` on this PC: GREEN in 1,450.9 s** (build 94.0 s, tests 1,343.7 s, guard scan 13.1 s),
with other programs using **61%** of the PC throughout - five other agent sessions were working in their own
worktrees and could not be stopped, so "nothing else loading it" was never available; green under that load
is the stronger result. No new notes for review.

**Three runs of the drawing tests.** `tests/IdleGame.Rendering.Tests`, slow tier included, after the fix:
80 of 80 passing three times - 203.9 s (others 68%), 225.6 s (others 72%), 210.6 s (others 70%). Before the
fix the same three runs were 459.0 s **aborted after 6 tests** (others 63%), 418.8 s green, 191.2 s green.

**The two red full runs, and what they were.** Run 1 was RED in 1,740.3 s with 91 failures, all in
`Economicon.Cli.Rendering.Tests`, while a second worktree ran its own `check.ps1 -Full`. Ninety of them were
"SDL is already running in this process", cascading from the one real failure:
`FrameLoad_InEitherStartupVariant_DrawsTheWholeSceneAndNamesTheVariant(False,"base")` threw from
`Mesh.Dispose`, which runs in `FrameLoad.Dispose` before `_host.Dispose()`, so the host's SDL was never
released and every later fixture in that host refused to open one. Run 2 was RED in 1,201.2 s (others 57%)
with no test failure at all and only the aborted host - the access violation above. Each half of the gate's
test step passed on its own meanwhile, with blame on: the engine half 15,286 cases in 37 projects in 5 m 47 s,
the quality half 788 cases in 12 m 46 s, and `Economicon.Cli.Rendering.Tests` alone 110 of 110, the test that
failed in run 1 passing in 187 ms.

**`Check_AfterEveryPublicApiChangeIsReverted_IsGreen` is inside its limit.** It passed, and its limit is the
five minutes `RepoCopy.CheckTimeout` gives the nested gate it starts: passing is proof the gate came back
inside them, because `RunningCommand.WaitAsync` kills the program and throws when they run out. Its recorded
duration of 7 m 56 s is not that limit - it is the last case of its fixture, so the trx also carries the
fixture's one-time teardown, which deletes a whole copy of the repository (NUnit books one-time phases
against a case, as run 1's "OneTimeSetUp: SetUp" lines show). The three cases before it, each running a
nested gate of its own, took 67.2 s, 41.8 s and 21.3 s. Nothing to change.

**Looked at it with the tool.** `econ bench presentation --json --only presentation:frame-load` draws 10,240
measured frames on the real device (direct3d12, NVIDIA GeForce RTX 3090) and ends 0, reporting
`"meshUpdateFinished": true`, `"newMeshesDrawn": 16` and `"meshesPending": 0` on the last tick: replacements
are prepared, queued and published, and the renderer shuts down after them. Its time budgets fail on this PC
at 61-70% load (median 7.75 ms against 6.9 ms) and its baseline for this machine is unrecorded; neither is
touched here - a baseline is recorded on a quiet machine and only by the owner.

**Notes for review.** T13 added none.

**Follow-ups.**
- `FrameLoad.Dispose` releases its GPU resources before `_host.Dispose()`, so a resource that refuses to be
  released leaves the host's SDL open and every later fixture in that test host fails to open one: run 1's
  single real failure was reported as 91. Disposing the host whatever the resources do would keep the gate's
  output honest about which test actually failed.
- `FrameLoad.DrawUntilTheGpuHasEverything` bounds its drain at 4,096 frames rather than at progress. With the
  view closed those frames cost almost nothing, so a thread pool starved by other work can be outrun by them,
  which is how run 1's mesh was still pending when it was disposed. Waiting on the upload rather than counting
  frames would end that.
- `check.ps1` reports a crashed test host without naming the project, because it reads trx files and a host
  that dies writes none. The raw `dotnet test` output names the assembly and `--blame` names the test; that
  file is the owner's.

**A second flake the gate caught at the end of T13, fixed.** The stop gate's own fast run went red on
`ProgramsLeftRunningTests.Start_InATestHostThatIsThenKilled_EndsTheProgramAndWhatItStarted` with
`IOException: The process cannot access the file 'killed-starter.pid' because it is being used by another
process`, at the line that reads the file. The helper waited for the pid file to *exist* and then read it at
once; on Windows a file that exists is not yet one this process may open, because something else can still
hold a file it has just seen appear - a virus scanner above all - and 60% of the PC in use widens that window.
The number itself was never at risk: the fixture writes it under another name and moves it into place whole.
`TheProgramNamed` now waits on the file being readable, the way it already waited on it existing, and says
which of the two gave out ("stayed held by another process") instead of blaming a program that started fine.
`Thread.Sleep` is banned here ("wait on a real condition"), so the wait is a `SpinWait.SpinUntil` over the
read, like the one above it.

No test was added for it: the change is to the fixture's own plumbing, and a test of it would have to hold a
file open to watch a helper retry. The fault itself was not reproduced on demand - the fixture passes three
times out of three on its own, before and after - so the evidence is the stack above and the mechanism it
names. Fast check GREEN in 140.8s afterwards (the PC was 62% busy), with no new notes for review.

## Adversary round 2 (2026-12-25, commit 76116e11): SHIP

**Verdict:** SHIP, no findings. Round 2 confirmed only round 1's four fixes, each by reverting it to its exact
pre-fix source and seeing a named test go red:

- *Finding 1, the both-mods CI trail.* `git checkout 8a104d78 -- .github/idle-mods-trail.ps1` reddens
  `IdleModsTrailTests.TrailScript_InstallsBothCommittedFolders_AndReadsThePackFromTheProjectThatLaysItOut` on
  three of its five legs. The round also ran the job verbatim as `ci.yml` does: exit 0, a 29-line trail,
  `World built from 3 packs: idle 1.0.0, idle.code 1.0.0, idle.mod 1.0.0`, and the final hash
  `0x99036c8d9d3f19a6` - bit-identical to T10's run in a different worktree, so the same code and the same mods
  gave the same number in two folders. Three copies through `compare-trails.ps1 -Required "idle:both-mods"`
  exited 0.
- *Finding 2, the sweep over every folder of the game.* With one mod mention planted in each of the five
  folders round 1 named, the new fixture fails exactly five cases, one per folder, and nothing else; with the
  same five plants and round 1's version of the fixture restored, it passes all 12. The two tests the task
  removed are the two it renamed and widened (4 cases to 24, 1 to 6).
- *Item 3, the committed code-mod pack.* Removing the `IsAPackOfFilesAlone` guard reddens the fuzz sweep with
  the exact round-1 message (`pack/pack.json:9:15: file-not-in-pack`), and writing `"carriesCode": false` into
  the pack reddens the new guard over the exclusion. Of the five `samples/*/pack` folders only this one names
  assemblies, so the narrowing lost no pack the sweep was fuzzing.
- *Item 4, the mesh/device race.* Reverting `Mesh.cs`, `Renderer.Meshes.cs` and `Renderer.cs` to `8a104d78`
  reddens `Shutdown_WhileAReplacementIsBeingPrepared_WaitsForItBeforeReleasingTheDevice` on its own line, and
  only that test, out of 319. The round also checked the fix for a shutdown deadlock (the upload queue is
  unbounded, so a preparation waits on no frame) and found none. `tests/Economicon.Render.Tests` 319 of 319
  green with the fix in.

`ec90b3da` having no test of its own was judged acceptable, not a finding: a bounded retry inside a test
fixture's helper that changes no asserted behaviour and still fails loudly.

**The round swept the round 1 to HEAD diff for a weakened check** and found none: no test removed but the two
renamed and widened, no `Ignore` or `Explicit`, no new suppression, no budget raised, no baseline re-recorded,
and the Notes-for-review list byte-identical to the one round 1 settled.

**`check.ps1 -Full` at HEAD in this session: GREEN in 1,069.6s** (build 131.9s, tests 930.7s, guard scan
7.0s), with the same notes. The round's own fast check was GREEN in 191.9s in its worktree.

**Follow-ups the round raised (not tasks, for the summary):** `IdleModsTrailTests` pins the script by five
literal strings, so a break outside those names would again show only in CI; `DefResolvingFuzzTests`'
`IsAPackOfFilesAlone` also skips a folder with no manifest at all, wider than the stale-build-output reason it
was added for; and T12's own follow-up stands, that `samples/IdleGameCodeMod.Screens/screens` is a pack of
files alone but sits outside `CommittedPackTests.TheOrderTheCommittedPacksLoadIn`.

## 2026-12-25 - Orchestrator: main merged in after the review

`main` had fixed the shutdown under a mesh preparation (T13) on its own (`fix: wait for the meshes being prepared`), as
it had the pid file a test reads too early. `main`'s version of both stays, with its tests; this branch's go.
