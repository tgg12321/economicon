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

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 190.2s, no "Notes for review" lines.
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
