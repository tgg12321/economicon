# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `m6-mod-loader` and `m6-mod-sdk` are on `main`. `m6-code-fingerprint` is reviewed and is
merging now; this branch already holds it (bc04944b). Count all three dependencies as met. Read the three
`summary.md` files first. The *Screen* item waits on `m5-layout-files` and `m5-sample-screen`: plan it as the last
task, blocked with "waits on `<goal>` reaching main".

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**The plan is fixed once written.** After planning, change only `passes` and `blocked_by` of a task, never its title
or acceptance. A task too large for one session stays open with a progress entry saying what is left.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. Only a run
started by hand, or one on `main`, has the Mac. If a task needs such a run, push, say in `questions.md` exactly
which run, set `blocked_by` and go on with other tasks. The orchestrator starts it.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Lanes beside this one:** `m5-charts`, `m5-data-binding`, `m5-keyboard-text-entry` and `m5-themes-text` own the
interface; `m4-frame-bench` owns the presentation bench. Before `check.ps1 -Full`, look for another one running and
wait. If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## 2026-12-23: planned 9 tasks

Nine and not six to eight, because the goal's *Done when* spreads one item over four separate proofs and fixes
two tasks in place:

- Item 5 (one state hash at four thread counts, on three systems, replayed, a save that loads, two peers equal)
  is five proofs over two kinds of work: a scenario with local checks (T5) and a CI run on three machines plus
  the in-process peers (T6). One task would run past a session.
- goal.md's *Decisions already made* makes the screen "its own last task"; it waits on `m5-layout-files` and
  `m5-sample-screen`, neither of which has started (goal.md only, no plan), so T9 is planned blocked.
- Item 8 (the guide) is split where the approach asks it to be: its opening steps are T1's failing test, which
  is what drives the mod's layout, and the whole arc is only runnable once T4 and T5 exist (T8).

**Risk first (step 6).** *Risks and unknowns* names the first real use of the package and the loader together.
T1 is that use, and it is the one task carrying a decision record: how a committed project outside the solution
is built from the packed SDK feed and where the tests and CI read its laid-out `pack/` from. The repository
already holds the pieces to compare (`PackedFeed`, `FixtureProject` and `BaseBuildCache` in
`tests/Economicon.Quality.Tests`, and `ModOutsideTheRepositoryTests` building 13 mod projects from a local feed
in a temp folder) against a build step committed in CI; T1 chooses between them with its own measurements.

**What each task may touch beyond `src/`, `samples/` and `tests/`.** T6 changes `.github/workflows/ci.yml` and
adds a CI script beside `.github/sample-fingerprints.ps1`; T1 and T8 write `docs/modding/code-mods.md`, which is
new. T8 may add the smallest public engine member the guide proves is missing, which changes a declared
`PublicAPI.*.txt` file. Each is the agent's own change with a one-line reason here, not a question (workflow
doc, *Settings and test changes are yours, with a reason*). No task needs a process file.

**Not in the solution.** `samples/SampleCodeMod` is deliberately outside `Economicon.slnx` and its filters -
that is outcome 1 - so the usual "a new project also goes in the solution filters" note does not apply to it.

## 2026-12-23: T1 - the sample mod builds from the SDK package alone, and a guide builds it

`samples/SampleCodeMod` is committed: a project, a module and its declaration, and a `pack/` folder with the
manifest and one content file. It is in no solution and no solution filter, has no project reference, names no
path out of its own folder and names no setting this repository's build invents. `docs/modding/code-mods.md`
takes a modder from an empty folder to that pack folder, built, and says in a heading of its own that mod code
is not sandboxed.

**Evidence.** `check.ps1` GREEN in 154.3s (build 47.2s, fast tests 103.5s, guard scan 3.6s). The slow tests
this task touches: 36 passed in 3m33s (`SampleCodeModBuildTests`, `ModdingGuideTests`,
`ModOutsideTheRepositoryTests`, `GamePublicApiTests`). Key tests: `SampleCodeMod_IsInNoSolutionOrSolutionFilter`,
`SampleCodeMod_NamesNoEngineProject`, `SampleCodeMod_NamesNoPathOutOfItsOwnFolder`,
`SampleCodeMod_NamesNoSettingOnlyThisRepositorysBuildDefines`,
`SampleCodeMod_NamesTheSdkPackageVersionTheEngineShips`, `TheGuide_SaysPlainlyThatModCodeIsNotSandboxed`,
`SampleCodeMod_BuildsFromThePackedFeedAlone`,
`PackTheBuildLaidOut_HoldsTheManifestTheContentFileAndTheAssembly`,
`PackTheBuildLaidOut_IsAcceptedByTheContentCheckAsync`, `GuidesSteps_FromAnEmptyFolder_EachSucceed`,
`GuidesSteps_LeaveThePackTheLastStepChecks`, `GuidesFiles_AreTheCommittedSample`.

**The guide's tests have teeth** (each mutation run and reverted): changing the guide's build command to a
project that does not exist reddens `GuidesSteps_FromAnEmptyFolder_EachSucceed` and
`GuidesSteps_LeaveThePackTheLastStepChecks`; changing the pack ID in the guide's manifest block reddens
`GuidesFiles_AreTheCommittedSample` and `GuidesSteps_LeaveThePackTheLastStepChecks`.

**What I looked at.** I packed this checkout (`dotnet pack Economicon.slnx -c Release`), copied the committed
mod to a folder outside the repository, pointed it at that feed and built it by hand: 8.4s, and the pack came
out as `pack/pack.json`, `pack/defs/tallies.json`, `pack/code/SampleCodeMod.dll`. `econ content validate` on it
printed `1 pack in load order / sample.code 1.0.0 id-tie-break code:code/SampleCodeMod.dll@simulation`, defs
read and checked, fingerprint `0xB4E4439873384BA9`, no faults; `--json` gave `"ok":true`,
`"carriesCode":true` and the one assembly. `econ content code` on the same folder printed
`code/SampleCodeMod.dll@simulation L loaded` with its hash, so the tier stamp and the module declaration are
both real and the loader opens it.

### Decision: how a committed mod project outside the solution is built, and where the tests and CI read its pack folder from (T1, 2026-12-23)
**Options:**
- *Build it in place in the checkout, from a feed, and read `pack/` from `samples/SampleCodeMod/bin/...`
  (a committed build step in CI).* Measured: it does not build at all. `dotnet build
  samples/SampleCodeMod/SampleCodeMod.csproj` fails with `NU1008` - this repository turns Central Package
  Management on (`Directory.Packages.props:3`), so a project inside it may not write a `Version` on a
  `PackageReference`, which is exactly what a modder's project does. Building it in place anyway would mean
  either stripping the version (and then the version a modder needs is nowhere in the sample) or giving the
  sample stopper files (`Directory.Build.props`, `Directory.Packages.props`) that only exist to fend off the
  repository - files a modder who copies the folder would carry for no reason. `quality/Economicon.props:108`
  would also stamp `[SimAssembly]` a second time over the SDK's own stamp. I confirmed the same failure from
  `tmp/` inside the repository, so no folder of the checkout escapes it.
- *Copy the committed folder out of the checkout and build it there, from the packed feed
  (`ScratchFolder.CreateOutsideTheRepository` + `PackedFeed` + `DotnetBuild`, as
  `ModOutsideTheRepositoryTests` already does for its generated fixtures); the tests read `pack/` from that
  folder's own `bin/Debug/net10.0/pack`.* Measured: 8.4s by hand for restore and build from a cold package
  folder, and `SampleCodeModBuildTests` adds about 10s to the slow tier, sharing the one `dotnet pack` of the
  run that `PackedFeed` already does for `ModOutsideTheRepositoryTests` (the pack itself is ~2 minutes and is
  paid once, not twice). Nothing of the repository sits above the copy, so "builds from the packages alone" is
  proved by construction rather than asserted.
**Sources:** the repository's own files, read in this session: `Directory.Packages.props:1-6`
(`ManagePackageVersionsCentrally`), `quality/Economicon.props:107-128` (the tier stamp and its guard),
`src/Economicon.ModSdk/build/Economicon.ModSdk.targets:86-132` (`EconomiconLayOutTheModsPack`, which writes
`$(OutDir)pack/`), `tests/Economicon.Quality.Tests/PackedFeed.cs:84-116` (one `dotnet pack` per run, shared
by every fixture) and `ScratchFolder.cs:27-32`. The NU1008 and the 8.4s build are measurements from this
session, not from memory; the NuGet docs link in the NU1008 message is the authority for the rule itself.
**Chosen:** copy out and build outside. It is the only option under which the committed project is a modder's
project rather than the repository's, it needs no CI step and no committed build output, and it reuses the
feed, the scratch folder and the build helper the SDK goal already built. The pack folder the tests read is
the one the build lays out beside the assembly, which is the folder the guide's last step checks.

**Decisions with no trade-off** (one line each, as the workflow doc allows):
- Chose the pack ID `sample.code` and the module ID `sample.code:tally` over anything longer: synthetic, with
  no game meaning, matching `sample` and `sample.mod` beside it (goal.md, *Decisions already made*).
- Chose `pack/defs/tallies.json` as the content file over a picture: the guide has to show the file's text, and
  a picture cannot be written into a page. It is the file T3's defs go into.
- Chose to make the guide itself executable - every fenced block that names a file is written, every `sh` block
  is run (`ModdingGuide`) - over a test that repeats the guide's steps in C#, which could drift from the page
  without anything going red.

**Changes with a reason, which `check.ps1` lists as notes for review:**
- `samples/SampleCodeMod/SampleCodeMod.csproj:4` (`<Nullable>enable</Nullable>`, read by the guard as an
  analysis setting): it is a plain .NET SDK property every `dotnet new` project sets, and the sample is a
  modder's project teaching normal practice; the engine's house style does not travel through the SDK package,
  so the sample has to say this for itself.

**Test changes this task needed, each the behavior changing rather than a test weakening:**
- `CommittedPackTests.PackFolders()` now leaves out a committed `pack/` folder whose project installs the mod
  SDK. That folder is what the build reads; the pack a game loads is the one the build lays out beside the
  assembly, so the committed folder names an assembly it does not hold by design. Its manifest is still read
  and checked by `Read_EveryPackCommittedInTheRepo_HasNoFault`, and the rule is derived from the project
  beside the pack, so a mod committed later is covered the day it is written.
- `PresentationArchitectureTests` gained `SampleCodeMod` in its list of simulation assemblies: the sample is
  one, and its own case in `HeadlessOrSimulationProject_ReferencesNoPresentationProject` passes.
- `ModOutsideTheRepositoryTests.RestoreOnlyFrom` moved to `RestoreSettings.FromTheFeedAlone`, unchanged, so
  the sample's build and the guide's steps use the one definition.

**Follow-ups noticed (not tasks):**
- A modder whose package cache already holds a different build of `Economicon.ModSdk 0.1.0-alpha` gets that one
  instead of the feed's, and the build fails with `CS0246` on `DeclaredModulesAttribute` rather than anything
  that names the cause. I hit this by hand before clearing the fallback folders. It is the pre-release version
  never changing, which `work/m6-mod-sdk/progress.md` (T1) already parks until the publishing decision; the
  guide does not mention it.
- `samples/SampleCodeMod` is not reached by `dotnet format Economicon.slnx` or by the gate's formatting pass,
  because it is in no solution. Nothing checks its formatting today.

## 2026-12-23: T2 - the mod's own store and the system that writes it, seen changing

`TallyModule` now registers a table store of its own, `sample.code:tallies` (one row, one `long` column), and
a system, `sample.code:tallying`, that adds the mod's own step to every row of it in `Update`. The guide's
section 3 grew with it: it is now "A module, with a store and a system", and it says what a table store and a
system are and why the tally is a `checked long` rather than a `double`. The committed file and the page's
block are the same text, which `GuidesFiles_AreTheCommittedSample` holds.

**Evidence.** `check.ps1` GREEN in 62.7s (build 11.2s, fast tests 47.7s, guard scan 3.7s), with no
note of this task's own. The slow fixture this task adds, `SampleCodeModRunTests`, is
3 of 3 passed in 1m59s (the two minutes are the one `dotnet pack` of the shared feed):
`ScenarioNamingTheModsModule_BuildsTheWorldAndTicksIt`,
`InspectOfTheRun_ShowsTheModsStoreGrowingFromTickToTick`,
`AdvanceOfAWorldHoldingTheMod_AllocatesNothingPerTick`. With `ModdingGuideTests`, `SampleCodeModTests` and
`SampleCodeModBuildTests` beside it: 18 of 18 passed.

**Zero bytes per tick.** `AdvanceOfAWorldHoldingTheMod_AllocatesNothingPerTick` measured **0 bytes** over
10,000 ticks after 100 warm-up ticks, on the owner's PC (AMD Ryzen 9 9950X3D, 16 cores / 32 logical, Windows
11 Pro 10.0.26300, .NET 10.0.16, Debug, while the PC was busy). The module it ticks comes out of the pack the
build laid out, so what was measured is the assembly a player would install.

**The tests have teeth.** The fixture was run red before the module changed: with no store of that ID,
`InspectOfTheRun_...` failed because `econ inspect` printed nothing to parse, and
`AdvanceOfAWorldHoldingTheMod_...` failed where it asks the world for the store. Afterwards, a probe that
allocated one array per tick inside the system turned the allocation test red with
"Expected: 0 / But was: 320000" (32 bytes x 10,000 ticks); the probe was reverted and the fixture is green
again.

**What I looked at.** I packed this checkout (`dotnet pack Economicon.slnx -c Release`), copied the committed
mod to a folder outside the repository, built it there by hand and ran it through `econ`:

- `econ content code <pack>`: `1 sample.code 1.0.0 / code/SampleCodeMod.dll@simulation L loaded /
  code/SampleCodeMod.dll 0x37EBF08B4AA82E9E / no faults`.
- `econ run <scenario> --snapshot` over the base pack and the mod's pack, at 3 and at 7 ticks:
  `Ran 'sample:code-mod': 3 of 3 ticks of 3 systems, seed 1. Pass.` and
  `World built from 2 packs: sample 1.0.0, sample.code 1.0.0`. The run's `report.json` lists the code it was
  played with, as one entry under `code`: pack `sample.code`, assembly `code/SampleCodeMod.dll`, hash
  `0x37EBF08B4AA82E9E` - the same hash the content check printed.
- `econ inspect <snapshot> sample.code:tallies/0/0 --pack <base> --pack <mod>`: `value 9` after 3 ticks and
  `value 21` after 7, which is the mod's step of 3 for every tick and nothing else. The same query one row
  wide under `--json` gives the row as `"columns":["long"]` with `"values":[21]`.
- `econ inspect <snapshot>` with no query: `3 stores / 0 engine:entity-ids / 1 sample.code:tallies 32 bytes
  0xBF72842227C0C1E5 / 2 sample:things`. The mod's store is hashed into the world's state like any other, with
  no work on the engine's side, which is what T5 will compare across thread counts.

Both scratch folders (`tmp/t2-feed`, `tmp/t2-look`) and the temporary mod folder outside the repository were
deleted afterwards; `tmp/` holds nothing of this task.

**Decisions with no trade-off** (one line each, as the workflow doc allows):
- Chose a store of one row with one `long` column over a wider one: T3 gives it a row per def, and a store
  shaped by a def file is T3's work, not a shape guessed here.
- Chose a step of 3 per tick over counting ticks: a tally that grew by one a tick could be the engine's own
  tick number, and nothing would say the mod's system had run.
- Chose the names `sample.code:tallies` for the store and `sample.code:tallying` for the system, beside the
  module's own `sample.code:tally`, so the three are told apart in `econ inspect` output at a glance.
- Chose two runs of one scenario at 3 and 7 ticks over one run and one snapshot: a snapshot holds the last
  tick only (`RunFiles.Snapshot`), so "changing from tick to tick" cannot be read off one of them.
- Chose to assert the exact values (9 and 21) over asserting that the second is larger: the exact numbers say
  the mod's own arithmetic ran, where a growth test would pass on any system that wrote anything at all.
- Put the allocation test in the fixture that already has the built pack rather than in a second fixture that
  would build it again. `Economicon.Mods.Tests`, where the engine's own loaded-system allocation test lives,
  cannot build a project from the packed feed: the helpers that pack and build are in `Economicon.Quality.Tests`.

**Changes with a reason** (the guard scan listed none of them, so they are here for the record; the one
note the check prints is T1's `<Nullable>enable</Nullable>` in the sample's project file)**:**
- `tests/Economicon.Quality.Tests/Economicon.Quality.Tests.csproj`:
  `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` and a project reference to
  `src/Economicon.Testing`. `Allocation.Measure` counts one thread's bytes exactly and refuses to run in a
  host that collects in the background; this is the same pair `tests/Economicon.Mods.Tests` carries for the
  engine's own loaded-system allocation test.

**Test changes this task needed, each the behavior changing rather than a test weakening:**
- `SampleCodeModBuildTests` lost its own copy-and-build code to the new `SampleCodeModBuild` helper, which
  `SampleCodeModRunTests` uses as well; its three tests and their assertions are unchanged. Its `BuildTimeout`
  field is now `CheckTimeout`, which is what it is still used for.

**Follow-ups noticed (not tasks):**
- A modder following the guide on a machine whose package folder already holds a different build of
  `Economicon.ModSdk 0.1.0-alpha` gets that one, and the build fails with `CS0246` naming
  `DeclaredModulesAttribute`. T1 noted this; I hit it again by hand this session and got past it by giving the
  scratch folder its own `globalPackagesFolder` and clearing `fallbackPackageFolders`, which is what
  `RestoreSettings` does for the tests. The guide still says nothing about it.
- `SampleCodeModBuildTests`, `SampleCodeModRunTests` and `ModdingGuideTests` each build the sample once, so a
  full run builds it three times (about 10s each) past the one shared `dotnet pack`. A pack built once and
  shared, as `PackedFeed` does with the feed, would cut that to one; not worth a task at seconds.

## 2026-12-23: T3 - the mod's own def type, its defs, and the store built from them

The mod now brings a def type of its own, `sample.code:part`, with a record (`PartDef`: `start` and `step`,
both whole numbers) and the one `[JsonSerializable]` line a def type asks of its author (`TallyDefs`). Its
pack ships two defs of that type in `pack/defs/parts.json` (`part-001` starts at 0 and steps by 3,
`part-002` starts at 10 and steps by 5), and `TallyModule` registers the def type, gives its store a row per
part and two columns (the tally and that part's own step), fills both from the defs while the world is built,
and ticks every row by its own step. The guide grew the def type (section 3), the content file (section 7) and
a last step that reads a def back (section 10); the committed files and the page's blocks are the same text,
which `GuidesFiles_AreTheCommittedSample` holds.

**`econ content` had to learn to read a pack's own def types first.** The verb took its def types from the
host's catalog alone, so the mod's pack - whose def type lives in the pack's own code - had every def of it
reported as `unknown-def-type`, and `econ content validate` on the built pack, which the guide's own step runs,
would have exited non-zero. `ContentCommand` now adds the modules the packs' code declares to the host's, the
way `NamedPacks` already does for `econ inspect` and `econ replay`, and takes both its def types and its rule
values from that list (`ContentCommand.Modules.cs`). Two things fall out of it:

- The number `econ content validate` prints as the fingerprint over a pack that carries code is now the number
  a run over the same packs takes. It was not before: a run's def types include the packs' own
  (`NamedPacks.Read`), and this verb's did not, so the two could never agree on a code pack. No test had
  caught it because the one that compares them (`ContentValidate_APackCarryingAMod_...`) built its expected
  value from the same host-only def types the verb used.
- `econ content validate` now makes the modules a code pack declares, which is the first moment that pack's own
  code runs (docs/formats/pack-code.md, "What a host can see first"). It already loaded those assemblies for
  the fingerprint. The verb that lists what a pack carries and makes no module of it is still
  `econ content code`, untouched; the guide's section 9 now says this outright instead of claiming the check
  runs no line of the pack's code, which would have been false.

**Evidence.** `check.ps1` GREEN in 123.6s (build 19.4s, fast tests 93.7s, guard scan 10.4s) with no new note,
while other programs used 44% of the PC. The slow fixtures this task touches are 21 of 21 passed:
`SampleCodeModRunTests` (now 5, with `InspectOfTheRun_ShowsEachRowStartedFromItsOwnDef` and
`ContentOfTheModsPack_ShowsItsOwnDefTypeAndItsDefsWithThePackTheyCameFrom`), `ModdingGuideTests` (now 4, with
`GuidesSteps_PrintTheModsOwnDefFromThePackTheyBuilt`), `SampleCodeModBuildTests` and `SampleCodeModTests`. The
CLI's own fast case is `ContentDef_ADefOfATypeThePacksOwnCodeBrings_PrintsItWithThatPack`, and all 369 other
`Economicon.Cli.Tests` content cases pass unchanged.

**The tests have teeth.** Each was run red first. `ContentDef_ADefOfATypeThePacksOwnCodeBrings_...` failed with
`unknown-def-type 'testmod:widget'` before the verb read the pack's code.
`InspectOfTheRun_ShowsEachRowStartedFromItsOwnDef` and
`ContentOfTheModsPack_ShowsItsOwnDefTypeAndItsDefsWithThePackTheyCameFrom` failed on a store of one row and on
a def nothing had loaded, and `AdvanceOfAWorldHoldingTheMod_AllocatesNothingPerTick` failed comparing one row
against two. The second-row assertion also holds that the two rows' numbers differ, so a module that read one
def for every row would still be caught.

**What I looked at.** I packed this checkout, copied the committed mod to a folder outside the repository,
built it there by hand and ran `econ` on what the build laid out:

- `econ content validate` over the mod's pack alone: one pack in load order, carrying
  `code/SampleCodeMod.dll@simulation`, `defs: read and checked against the def types this run knows`, and
  `no faults` - with its def type known only because its own code brought it.
- `econ content def --id sample.code:part-001`: `sample.code:part-001 sample.code:part slot 0 at sample.code
  defs/parts.json:6`, then `start whole 0` and `step whole 3` on that same line of that same file; `part-002`
  prints slot 1 with `start whole 10` and `step whole 5`.
- `econ content ids`: `2 content ids / 0 sample.code:part-001 / 1 sample.code:part-002`.
- `econ run` with a snapshot over the base pack and the mod's, at 3 and at 7 ticks:
  `World built from 2 packs: sample 1.0.0, sample.code 1.0.0`.
- `econ inspect` of that snapshot on `sample.code:tallies`, both packs named: `columns long long / 2 rows /
  0 9 3 / 1 25 5` after 3 ticks and `0 21 3 / 1 45 5` after 7. Each row is its own def's start plus its own
  def's step once a tick, and the step column holds what the def wrote.
- `econ inspect` with no query: `3 stores`, among them `sample.code:tallies 56 bytes 0x35574E02F18D7EA8` - the
  store grew from 32 to 56 bytes with its second row and second column, and is hashed into the world's state
  like any other.

**Decisions with no trade-off** (one line each, as the workflow doc allows):
- Chose the def type `sample.code:part` over `sample.code:tally`: the module is already `sample.code:tally`,
  and one string naming both a module and a def type reads as one thing in the verb's output when it is two.
- Chose two whole-number fields (`start`, `step`) over a field of every kind the loader can read: the base
  pack already exercises every kind (`ThingDef`), and this file is a page a modder copies.
- Chose to keep the store's rows fixed to the defs the module names, as `SampleModule.Rows` does, over sizing
  the store by however many defs of that type a load holds: a store's shape is what saves and state hashes are
  written against, so content must not decide it.
- Chose to put each part's step in a column of the store over a private array in the system: it is then in
  `econ inspect` beside the tally it drives, for no extra work, and the system reads only the store.
- Chose to rename `pack/defs/tallies.json` to `pack/defs/parts.json`: the file holds parts, and T2 had left it
  empty for exactly this task.
- Chose to leave the brought module out where the host's catalog already has one of that ID, rather than
  reporting a second fault for it: where a world is built from those packs that is already a fault naming the
  pack (`ScenarioCode.AlreadyHeldBy`), and this verb builds no world.

**Test changes this task needed, each the behavior changing rather than a test weakening:**
- `SampleCodeModRunTests` reads two rows instead of one and gets its expected numbers from the defs the mod
  ships (`TheParts`); its allocation test now hands the world the pack's own content, because a store whose
  rows come from defs is a store of zeros in a world built without them.
- `SampleCodeModBuildTests` expects `defs/parts.json` in the laid-out pack, the file that replaced
  `defs/tallies.json`.
- `ModdingGuideTests.GuidesSteps_LeaveThePackTheLastStepChecks` is now
  `GuidesSteps_LeaveThePackItsCheckAccepts` and finds the check by its command: the page's last step is no
  longer the check, because reading a def back comes after it.
- The four tests that handed `econ content` a def-type registry now hand it the modules that registry was
  built from (`ContentChecked`, `ContentValidateFingerprintTests`, `ContentSchemaCommandTests`,
  `ContentWriteCommandTests`). Their def types and values are the same modules' as before, so the validate
  goldens and the fingerprints they assert are unchanged.
- `PackFolder.PackCarrying` takes content files beside the code, which is what a pack carrying a mod and defs
  of that mod's own type looks like.

**Follow-ups noticed (not tasks):**
- `Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling` (a slow test of `Economicon.Cli.Tests`) fails
  on this PC at 47.0 MB against a 33.4 MB ceiling. Its test and the code it measures are identical to `main`
  and nothing of this goal touches that path, so it is not this branch's. It will fail the full check at
  finish; raising a budget is the owner's, so it is recorded here rather than changed.
- A pack's own code now brings its def types and rule values to `econ content`, because both come from the one
  module list. What a run of the verb still cannot know is a game's own catalog: `econ` has the engine's.
- The scratch folder this session built the mod in lies outside the repository, under the user folder as
  `economicon-t3-look`, and could not be deleted from here: writes outside the repo are refused. It holds
  nothing but what this session put there (a copy of the mod and its restored packages).

## 2026-12-24: T4 - a data-only pack mods the mod, and nothing of the engine's names it

`samples/SampleCodeModPatch/pack` is a pack of two files and no code at all: a manifest declaring
`sample.code.mod` and a dependency on `sample.code`, and `defs/changes.json` patching one field of one of the
mod's own defs (`sample.code:part-001`, `step` 3 to 7). The def type that def is read against is the one the
mod's own code registers, so a load that applies this patch is a load that read the mod's code first: a mod is
modded exactly the way the base game is.

**Chose to patch `step` over `start`:** the module puts each part's step in a column of its store, so one
patched field shows up twice in `econ inspect` - as the number in the store and as the growth it drove over
the run - and a module that read the def once at build and then ignored it would be caught by the second.

**Chose a pack of its own over an entry in `samples/SampleDataMod`:** that pack depends on `sample` alone and
is loaded without the code mod by seven fixtures, two shipped scenarios and both CI sample scripts; a
dependency on `sample.code` there would have broken all of them.

**Two existing tests had to follow the new pack, neither of them weakened:**

- `CommittedPackTests.PackFolders` leaves out a pack that depends on a mod laid out by its own build, the way
  it already leaves out that mod. The committed `samples/SampleCodeMod/pack` names an assembly only a build
  puts there, so it is not among the folders that sweep can hand the loader; loading a pack that needs it
  there said only `missing-dependency`, and took the two sweeps with it (one of them on
  `packs.Errors.Single()`). The patch pack's own loading is proved where that mod has been built, in
  `SampleCodeModRunTests`, whose run report shows it placed `follows-dependency sample.code`.
- `SampleCodeModRunTests` finds the patch pack by the dependency its manifest declares instead of naming it,
  because no test but a sample data pack's own may name one (`SamplePackNamesTests`). `PackRulesTrail` and
  `CommittedPackTests` already find sample data packs that way, and it costs nothing: the alternative was a
  fixture of its own, named for the pack, building the sample a fourth time.

**Nothing of the engine's or of the base pack's names the mod** (`EngineSourcesNameNoModTests`, which already
held this for the stand-in mod). The names searched for are not listed: a sample folder is taken as a modder's
mod when its project names `Economicon.ModSdk` - the same rule `CommittedPackTests` uses - and then its folder
name and its manifest's ID are the two names scanned for, so a sample mod added or renamed later is scanned
the day it is written and this file names none of them either. Its control is the same search over `samples`,
which must find them. The scan reads each file once for every name at a time, because a pass per name over
`src/` would cost the fast-test limit on a busy PC.

**Evidence.** `check.ps1` GREEN in 182.2s (build 36.5s, fast tests 117.6s, guard scan 27.9s) with no new
note, while other programs used 41% of this PC. New tests:
`SampleCodeModRunTests.RunOfThePackTheModAndThePatch_ShowsThePatchedValueInTheModsStore` (slow, 6 of 6 in that
fixture pass), and in `EngineSourcesNameNoModTests` (9 of 9)
`EngineSources_NameASampleModBuiltFromThePackage_Nowhere`,
`TheSampleBasePack_NamesASampleModBuiltFromThePackage_Nowhere` and
`TheSamplesFolder_IsWhereThatSameSearchFindsThem`.

**The tests have teeth.** The run test was red before the pack existed, with the patched run exiting non-zero.
Both new scans were run red by appending the mod's folder name to `src/Economicon.Mods/PackCode.cs` and its
pack ID to `samples/SampleBasePack/SampleModule.cs`: each failed naming that file and that line, and the
appended lines were reverted. The run test's own controls are the mod's second part, which keeps its own step
under the patch, and the unpatched run of the same length, whose tally differs.

**What I looked at.** I packed this checkout into a feed outside the repository, copied the committed mod to a
folder beside it, built it there by hand and ran `econ` on the three packs:

- `econ content validate` over the mod's pack and the patch: `2 packs in load order`, the patch
  `follows-dependency sample.code`, `code:no`, `needs:sample.code`, and `no faults`.
- `econ content def --id sample.code:part-001` over both: `start whole 0 at sample.code defs/parts.json:6` and
  `step whole 7 at sample.code.mod defs/changes.json:11` - the patch names where it came from. `part-002` is
  untouched (`step whole 5 at sample.code defs/parts.json:7`), and the same def over the mod's pack alone
  still reads `step whole 3`.
- `econ run` of a scenario over base pack, mod and patch, 7 ticks:
  `World built from 3 packs: sample 1.0.0, sample.code 1.0.0, sample.code.mod 1.0.0`. Pass.
- `econ inspect` of its snapshot on `sample.code:tallies`: `2 rows / 0 49 7 / 1 45 5`. Row 0 is 0 plus the
  patched 7 seven times and holds the patched step; row 1 is its own 10 plus its own 5 seven times.
- The store's hash moved with it: `sample.code:tallies 56 bytes 0x3D340E064A8058D3` against T3's
  `0x35574E02F18D7EA8` over the same two packs without the patch, so a patch is part of the world's state and
  not a thing read beside it.

**Follow-ups noticed (not tasks):**
- `econ run` given a scenario that names a pack folder which does not exist printed no word about that folder:
  it failed later, saying the scenario's module is one `this program does not have`. That is how the red step
  of this task read, and it would read the same to a modder who mistyped a path. The new test asserts
  `World built from 3 packs` so this task's own run cannot pass that way, but the message itself is still
  misleading. Not reached by a *Done when* item of this goal.
- The scratch folders this session used lie outside the repository, under the user folder as
  `economicon-t4-feed` (a packed copy of this checkout) and `economicon-t4-look` (the mod built from it), and
  cannot be deleted from here: writes outside the repo are refused. They hold nothing but what this session
  put there.

## 2026-12-24: T5 - one state hash over thread counts, a replay and a save

`SampleCodeModDeterminismTests` runs the built mod's scenario (the base pack and the mod's own pack, twelve
ticks, a checkpoint every tick) seven times through `econ` and compares the results:

- **Thread counts.** The same scenario at 1, 2, 8 and 32 threads, compared by the hash trail its report
  carries: the hash of every tick it ran, tick for tick. All four trails are identical and twelve entries
  long (`RunOfTheModsScenario_OnOneTwoEightAndThirtyTwoThreads_HashesEveryTickTheSame`).
- **Replay.** The recording the single-threaded run left, played back from the file alone against the two
  packs: `pass`, 12 of 12 checkpoints compared, no differing tick, and `finalHash` equal to the last hash of
  the run's own trail (`ReplayOfTheRecordingThatRunLeft_ComparesEveryCheckpointAndEndsOnTheSameHash`).
- **Save.** Five ticks with `--save`, then seven more with `--load`: the loaded run reports "Save made with 2
  packs: sample 1.0.0, sample.code 1.0.0", its tally ends where the twelve-tick run's ended (36), and its
  hash trail is exactly the twelve-tick run's ticks 5 to 11. A seven-tick run from nothing is the control and
  reads 21 (`RunLoadingASaveMadeWithTheModHalfwayThrough_CarriesTheModsStoreOnFromIt`).

**Chose a fixture of its own over four more tests in `SampleCodeModRunTests`:** that fixture measures the
bytes of one tick and must run with nothing beside it, and this one deals the tick out to thirty-two threads;
they also prove different things. The cost is one more build of the mod, which shares the one packed feed
(about 10s). Everything else is reused: `SampleCodeModBuild`, `ScratchFolder`, `Command`.

**Chose to compare the runs with each other rather than against the mod's numbers:** nothing in the new
fixture says what a part starts at or grows by, so the mod's own def file stays the one place those numbers
are written, and a change to them cannot make this fixture pass for the wrong reason.

**The scenario is written once, by `SampleCodeModScenario`** (new), which both fixtures now use; it gained
`"checkpointInterval": 1`, because a trail is what two runs of one scenario are compared by. No test
expectation changed with it: the run fixture reads store values, not hashes.

**The tests have teeth.** Each was run red by a change to what the runs do, and the change reverted:
- one thread count's run given a tick less: the trail comparison failed, printing all four trails and where
  they part;
- the replay pointed at the five-tick run's recording: failed on 5 checkpoints against 12 and on a final hash
  of `09ad35bba6eeb8d4` against `1e792d3fd0b60dfb`;
- the carried-on run with `--load` dropped: failed on all four of its claims - no "Save made with" line,
  21 against 36, 21 equal to the control, and its trail starting at tick 0 instead of tick 5.

**Evidence.** `check.ps1` GREEN in 141.1s (build 26.3s, fast tests 108.1s, guard scan 6.7s) with no new note,
while other programs used 44% of this PC. `dotnet test --filter FullyQualifiedName~SampleCodeMod`: 21 of 21
pass, the three new ones among them.

**What I looked at.** The runs above are `econ` itself, in child processes, and I read their own output: the
twelve-tick hash trail out of `report.json`, `econ replay --json` (`checkpoints`, `checkpointsCompared`,
`finalHash`), `econ inspect --json` on each snapshot, and the text `econ run` printed about the save it
loaded. The red runs printed the trails and hashes above, which is where those numbers come from. Earlier in
the session I ran `econ run`, `econ replay --json` and `econ run --save/--load` by hand over the committed
`scenarios/pack-mod-load.json` to learn what a run folder holds and what the replay summary says.

**Follow-ups noticed (not tasks):**
- **A run over content packs whose claim fails crashes `econ run`.** Reproduced by hand on this branch with no
  mod in sight: copy `scenarios/pack-mod-load.json`, change one `expected` so the claim fails, run it. The
  run bundles its first failure, and the bundling replays the recording in a world built with no packs at
  all, so `ReplayRecordedElsewhereException` comes out as an unhandled exception and a stack trace instead of
  the report saying which claim failed (`src/Economicon.Cli/ScenarioRun.Bundle.cs:91` hands the replay host
  no packs). The same thing happens to a `--load` run whose claims fail. Nothing of this goal reaches it (the
  mod's scenario carries no claims), and that file, `RunCommand.cs` and all of `Economicon.Persistence` are
  identical to `main` on this branch, so it is not this goal's and is recorded here rather than fixed.
- The scratch folders the fixtures build in lie outside the repository, under the user folder as
  `economicon-quality-tests/<id>`, and are removed by the fixtures themselves.
- **The SDL flake again, on the committed tree.** The check the session's stop gate ran came back red in
  485.5s on the rendering and UI fixtures: a control client read "end of the stream", and every fixture that
  builds an app then failed its setup with `SDL is already running in this process`, which reads as one
  undisposed app cascading through the rest. The same tree was green before the commit (345.4s) and green
  again straight after (187.4s), both with half of this PC going to other programs, and nothing of this task
  touches rendering, the UI or the control API. The same flake under load is recorded in
  `work/m5-widgets/progress.md`, where it was also not reproducible.

## 2026-12-24: T6 - two peers of the mod, and the mod built and played on every system in CI

**Two peers.** `SampleCodeModDeterminismTests.TheModsScenarioPlayedAsTwoPeers_ComparesEveryCheckpointAndThePeersAgree`
plays the built mod's scenario as two peers of one game in one process (`econ run --peers 2 --threads 2
--json`): `pass`, `peers` 2, 12 of 12 checkpoints compared, `checkpointsAgreed`, no mismatch. It went in the
determinism fixture rather than a new one: that fixture already builds the mod and writes its scenario, and
the peered run is the same question the thread sweep and the replay ask. A peered run writes no run folder,
so it is read from what it printed rather than from a report, and it cannot take `--snapshot`
(`src/Economicon.Cli/RunCommand.cs:99`), which is why it does not go through the fixture's `RunAsync`.

**The mod on three systems in CI.** A job of its own, `sample-mod`, on every machine of the run, after the
`packages` job: it downloads the packages that job packed, builds econ, and runs the new
`.github/sample-mod-trail.ps1`, which copies the committed sample out of the checkout into a folder under the
runner's temp, restores it from the packed packages and the public source alone, builds it there, writes the
scenario beside the pack the build laid out, plays twelve ticks of it and writes one file:

```
samplemod:content pack=sample/1.0.0 pack=sample.code/1.0.0 0xA5712AEC575D75A6
samplemod:tick 0 a0064c868d186a19
... one per tick ...
samplemod:tick 11 1e792d3fd0b60dfb
```

`compare-trails` then holds every machine's copy to the same bytes, with both line names required so a file
that never had them written cannot compare equal to another such file. The count is
`needs.machines.outputs.codetrails` - one per machine, none from the native build, which loads no mod code -
and the reference is the Linux x64 build's, as every other comparison's is. The mod's build is the half of
this that can fail on a system of its own: it is the one pack of this repository whose assembly a machine
compiles for itself.

### Decision: what can three machines be compared over when each builds the mod itself? (T6, 2026-12-24)
**Options:** *The whole content fingerprint, as the committed packs are compared* - measured here: impossible,
it folds in a hash over the bytes of every assembly the packs brought
(`src/Economicon.Sim/ContentFingerprint.cs:52`), and a plain `dotnet build` writes the path of the debug file
into the assembly, so two folders give two assemblies. *Build once on Linux and ship that pack to the other
two* - the whole fingerprint would compare, but then only one machine ever builds the mod. *Each machine
builds it, and what is compared is the state the run reached at every tick and the content of the load (packs,
versions, the hash over every resolved def).*
**Sources:** the experiment run in this session, in this checkout: `dotnet pack Economicon.slnx -c Release`
into a local feed, the committed sample copied into two folders of different names and built in each from that
feed alone. The pack's assembly came out hashed `a83f3aa1ce8ca57b` and `74ef7309bbff49ef`; `econ content
validate` over the base pack and each gave fingerprints `0x1E8E7BA491406561` and `0xE60FE55CEB6810D4` and the
same content hash `0xA5712AEC575D75A6`; `econ run` of the same scenario over each gave the identical
twelve-tick hash trail, ending on `1e792d3fd0b60dfb`, which is the hash T5 recorded.
**Chosen:** the third. Every system builds the mod, so a system the package does not build on fails there, and
the numbers compared are the ones the mod's code decides. That the same assembly *file* gives the same
fingerprint on every machine is already proved over a committed pack by `testmods:code-pack`, a line of the
same comparing job. Recorded for the owner as A3.

**Chose the line's last field for the content hash over a `hash=` key:** `compare-trails.ps1` accepts a
number either under `value=` or as a line's last bare field, and an existing test of it
(`CompareTrails_WhenARequiredLineLostItsFingerprintKey_ExitsRed`) holds that a line carrying `hash=` and no
`value=` has no hash. The mod's line has no honest `value=`, so it ends on its number the way the pack-rules
lines do, and nothing in the shared script changed.

**Chose a `-Sources` list over a feed folder and a switch:** the script writes the mod's `NuGet.config` from a
comma-separated list of NuGet sources, so CI passes the downloaded packages plus the public source and the
test passes the two packed feed folders and stays offline.

**Evidence.** `check.ps1` GREEN in 197.6s (build 24.3s, fast tests 57.1s, guard scan 3.9s) while other
programs used 22% of this PC. `dotnet test --filter` over `SampleCodeMod`, `SampleModTrail`,
`SampleFingerprints` and `CompareTrails`: 49 of 49 pass. New tests: the peered run above; in
`CiWorkflowTests`, `CheckWorkflow_BuildsTheSampleModFromThePackedPackagesOnEverySystem` and
`CheckWorkflow_HoldsTheSampleModsComparisonToItsLinesOnEveryMachine`; and `SampleModTrailTests` (5), which
runs the new script the way CI runs it, from the packed feed, and reads the file it wrote.

**The tests have teeth.** The peered test was run red by dropping `--peers` from its run: the solo run's JSON
has no `peers` key and the test failed on it. Both workflow tests were red before the job and the comparison
steps existed, naming the job and the step they could not find. `SampleModTrailTests` was run red by making
the script write each tick line without its hash: `SampleModTrail_WritesEveryTicksHashWithIt` failed with the
bare tick numbers it found. The change was reverted. The comparison itself was run by hand over three copies
of the file (equal: "All 3 trails are the same bytes and carry every line that was required") and over three
copies with the content hash stripped out, which came back red naming the line in each file.

**What I looked at.** The script's own output, run by hand on this PC against a feed packed here: the restore
and build of the copied sample, `econ run --json` reporting `World built from 2 packs` with
`sample.code` carrying `code/SampleCodeMod.dll` as simulation code, and the thirteen lines it wrote. The
file's bytes (`xxd`): line feeds only, no byte order mark, no carriage return. `econ run --peers 2 --threads
2 --json` over the same scenario by hand, which is where the peer numbers above come from. The first run of
the script failed because the pack path it wrote into the scenario was relative, and `econ run` said the
scenario names a module "this program does not have" - the script now roots its work folder before it writes
anything.

**Notes for review added by this task, with their reasons:**
- `.github/workflows/ci.yml` (changed, and one removed line): the new `sample-mod` job, the two comparison
  steps, and `sample-mod` added to what `compare-trails` waits for, which is the removed-and-rewritten
  `needs:` line.
- `.github/sample-mod-trail.ps1` (new): the job's own code, as `sample-fingerprints.ps1` is the fingerprint
  steps'.
- `.github/ci-machines.ps1` (changed): one comment, saying that `codetrails` now counts the files of two
  comparisons rather than one. No value changed.

**Follow-ups noticed (not tasks):**
- **`econ run` ignores a pack folder that is not there.** Seen again here, as T4 noted: the run built a world
  from no packs and failed later saying the scenario's module is one "this program does not have", rather
  than saying which pack folder it could not find. Not reached by a *Done when* item of this goal.
- The sample mod's assembly is not byte-reproducible across folders (the measurement above). Nothing in the
  goal needs it, and the engine's promise is about a pack's file rather than about a build, but a modder who
  ships two builds of one source ships two fingerprints, which a multiplayer game would read as two mods.

## 2026-12-24: T7 - the two versions of the mod the engine has to refuse

`SampleCodeModVariantTests` builds two variants of the committed sample, each the way the sample itself is
built - copied out of the checkout into a folder of its own and restored from the packages this checkout
packs, so the SDK package is the whole of what the build had - and holds the engine to refusing each:

- **The authority tier.** The copy's project declares `<EconomiconSimTier>A</EconomiconSimTier>` instead of
  `L`. It still builds and still lays out its pack (the tier is what a run is *for*, not a fault), and the
  same scenario, over the same two packs, is refused the moment a lockstep session of two peers starts:
  exit 3, `pass` false, `what` "a system of the authority tier", `found` `sample.code:tallying`, and on the
  error stream "Peer 0 runs system 'sample.code:tallying' from a tier A assembly, whose results hold on one
  machine alone, so the peers of a lockstep game cannot run that world (design section 5)." The engine reads
  the tier off the assembly the loader opened, so what it names is the mod's own system.
- **The same world alone.** The identical scenario with no `--peers` runs all four ticks, exit 0, and its
  report says `singleMachine.is` true, `singleMachine.systems` `["sample.code:tallying"]` and `why` "The
  world runs system 'sample.code:tallying' of the authority tier: its results hold on one machine." So a
  single-player game with this mod starts, and a reader of the report knows these hashes cannot be compared
  with another machine's.
- **The banned call.** The copy's tick adds a part's step through `Math.Abs` instead of its own arithmetic.
  The build fails with one error and only one, the analyzer's own:
  `TallyModule.cs(101,55): error RS0030: The symbol 'Math' is banned in this project: Use DMath in tier L,
  or FMath from Economicon.FloatMath in tier A`. Nothing of this repository was above that build, so the
  rule travelled to the modder's folder inside the package. No pack folder is laid out at all, the layout
  target running after a `Build` that never finished.

**No engine change.** Everything T7 asks for was already there (`src/Economicon.Session/PeerGroup.cs:285`,
`src/Economicon.Cli/RunCommand.Peers.cs:42`, `src/Economicon.Cli/RunReport.SingleMachine.cs:46`, the SDK
package's `BannedSymbols.Sim.txt`); the task is the proof that it holds for a modder's own assembly, which no
test in the repository covered - every existing proof of either rule is over a fixture project written to
fail, built inside the checkout, with no pack and no loader in sight.

**Choices, all routine.** *A copy of the committed sample with one line changed, over a second committed
variant project*: a variant that drifts from the sample proves nothing about the sample, and the test fails
loudly (`ReplaceOnce`) if the line it means to change is not there exactly once. *The tier changed in the
copied project file rather than passed to the build as `-p:EconomiconSimTier=A`*: the targets read the same
property either way, and the project file is where a modder writes it. *`System.Math` over `DateTime.Now` as
the banned call*: its ban message names the engine's own replacement, and the call sits in the mod's real
tick rather than in a dead class added beside it. *One fixture over two*: both variants are one build each
from the same packed feed, and `SampleCodeModBuild.VariantInAsync` is the only new seam either needed -
`InAsync` is now that call with a change that changes nothing.

**Evidence.** `check.ps1` GREEN in 100.4s (build 35.0s, fast tests 59.6s, guard scan 5.7s) while other
programs used 22% of this PC; it added no new "Notes for review" line. `dotnet test --filter` over
`SampleCodeMod` and `ModdingGuide`: 30 of 30 pass, so the `InAsync` refactor left every fixture that builds
the sample alone. The four new tests are
`BuildOfTheVariantDeclaringTheAuthorityTier_SucceedsAndLaysOutItsPack`,
`TheAuthorityTierVariantOfferedToTwoPeers_IsRefusedNamingTheModsOwnSystem`,
`TheAuthorityTierVariantRunAlone_RunsEveryTickAndItsReportSaysWhyItHoldsOnOneMachine` and
`BuildOfTheVariantCallingABannedApi_FailsWithTheEnginesOwnErrorNamingTheCall`.

**The tests have teeth.** Run red by leaving each variant unvaried (the two replacement constants set to the
text they replace, so each copy is the committed sample): the peered test failed on exit 0 and `pass` true,
the solo test on `singleMachine.is` false and a null `why`, and the banned-call test on a build that
succeeded and a pack folder that existed. Only the first test stayed green, which is right - it is the one
that says the authority-tier variant builds. The constants were put back.

**What I looked at.** Both runs and both builds by hand, outside these tests: the sample copied into a
scratch folder, its project switched to tier A, built from a feed packed in this session, and run through
the econ built beside the tests. The refusal line and the JSON above are that run's own output; the report's
`singleMachine` object and the four-entry hash trail are read from the run folder it wrote; the RS0030 line
is the by-hand build of the same copy with the tick's arithmetic routed through `Math.Abs`. The first
by-hand build failed on `DeclaredModulesAttribute` not existing, which was an earlier session's
`bin/Release/*.nupkg` left in the checkout being restored out of the machine's package cache rather than a
fresh pack - a reminder of why the fixtures pack their own
feed and point the restore at a package folder of their own.

**Follow-ups noticed (not tasks):** none new.

## 2026-12-24: T8 - the guide from an empty folder to a modded mod

The page (`docs/modding/code-mods.md`) stopped at a built pack its own check accepts. It now goes on to the
two steps the goal names: a run that loads that pack, with the mod's store printed as it changes, and a pack
carrying no code at all that patches one of the mod's defs. Two sections, and nothing else of the page moved.

- **11. Run it.** A scenario naming the mod's module and the mod's own pack folder - and nothing else, no
  base game, no engine module: the mod's store ticks in a world built from its pack alone, which is what the
  run's `World built from 1 pack: sample.code 1.0.0` says. `econ run tally.json --watch
  sample.code:tallies/0/0` then prints every change to the first part's tally with the tick and the system
  that made it, so the page shows a modder their own arithmetic without a window and without a path only the
  run knows.
- **12. Let your mod be modded.** The committed `samples/SampleCodeModPatch` as the page's own last files,
  written beside the mod's folder, and a second scenario naming both pack folders. The same watched tally
  grows by 7 a tick instead of 3.

**`--watch` over `econ inspect` for the page.** A run folder is named by the second it started and six random
digits (`src/Economicon.Cli/RunFolder.cs:25`), so no page can give a literal `econ inspect
runs/.../world.snapshot` command: the path exists only after the run. `--watch` needs no path, prints every
tick rather than one, and names the system that wrote each change, which is the mod's own. `econ inspect` over
a kept snapshot is still proved, by `SampleCodeModRunTests`, which knows the folder because it made it.

**The scenarios are the page's own files, as A2 settled.** Two of them, `tally.json` and
`tally-and-patch.json`, because `econ run` has no `--pack` and a scenario is the only place a run's packs are
named: the page cannot add a pack to a run without a second scenario, and rewriting the first one would leave
the page with two files of one name. A scenario takes no comments, which a pack's own files do, so the page
says so.

**Evidence.** `check.ps1` GREEN in 142.4s (build 57.6s, fast tests 76.9s, guard scan 7.5s) while other
programs used 28% of this PC; it added no new "Notes for review" line. `dotnet test --filter` over
`ModdingGuide`: 6 of 6 pass; over `SampleCodeMod`, `SamplePackNames` and `CommittedPack`: 34 of 34, so the
helper pulled out of `SampleCodeModRunTests` left every fixture that runs the mod alone. The new tests are
`GuidesRun_ShowsTheModsOwnStoreGrowingByItsDefsStepEveryTick` and
`GuidesRunWithThePackThatModsTheMod_ShowsThePatchedStepInTheModsStore`; each holds the run's output to the
whole four-tick block of watch lines, as one substring, so a missing, reordered or differently-numbered tick
fails.

**The tests have teeth.** Run red three ways on the page itself, each reverted: the patch pack dropped from
the second scenario's `packs` (the patched test failed, naming the mod's own steps in the output it got); the
first run's watch moved to the store's other row (the run test failed on the second part's numbers); and one
line cut from the patch pack's manifest block (the committed-files test failed). Both run tests were also red
before the tick numbering was right, which is how the page's own example output was corrected - a run counts
its ticks from 0, and the page said 1.

**One sample, not two, now covers both packs.** `GuidesFiles_AreTheCommittedSample` became
`GuidesFiles_AreTheCommittedSampleAndThePackThatModsIt` (renamed because the task widens what it checks): every
file the page writes but its own three - the restore settings and the two scenarios - must be a committed file,
byte for byte, and every file of both committed packs must be written by the page. The pack that mods the mod
is found by the dependency its manifest declares, never named, as `SamplePackNamesTests` requires; that lookup
was `SampleCodeModRunTests.ThePatchPack` and is now `ModOfTheSampleMod`, shared by the two fixtures that need
it.

**What I looked at.** The page's own two commands, run by the fixture in a folder of its own outside the
checkout, from a feed packed in this session - their whole standard output, read from the first (red) run:
`Ran 'sample.code:tally-run': 4 of 4 ticks of 2 systems, seed 1. Pass.`, `World built from 1 pack: sample.code
1.0.0`, the four watch lines growing 0 -> 3 -> 6 -> 9 -> 12 in `'sample.code:tallying'`, and `4 watch
changes`; then the same for the patched run, `World built from 2 packs: sample.code 1.0.0, sample.code.mod
1.0.0` and 0 -> 7 -> 14 -> 21 -> 28. That output is where the page's own example block comes from, copied
rather than written.

**Gaps the page worked around (follow-ups, none reached by a *Done when* item):**
- **A run folder cannot be named in advance.** The decision above: no document, and no script that is not
  reading the run's own output, can give a literal path to the snapshot a run just wrote. The smallest thing
  that would close it is an option naming the run (`econ run --run-id`), which is new command-line surface no
  item of this goal needs.
- **A scenario takes no comments**, while a pack's manifest and def files do (`ScenarioFile.Parse` reads it
  with plain `JsonDocument.Parse`). The page has to say so; a modder who writes one finds out by a refusal.
- **The pack folder's path is spelled out by hand**, configuration and target framework and all
  (`bin/Debug/net10.0/pack`). The SDK package lays the folder out and neither prints nor publishes where, so
  every scenario, script and page that names it hard-codes a build's layout.
- Carried from earlier tasks, unchanged: `econ run` says a scenario names a module it does not have rather
  than naming the pack folder it could not find; the sample mod's assembly is not byte-reproducible across
  folders.

**No task is workable after this one.** T9, the mod's screen, waits on `m5-layout-files` and
`m5-sample-screen` reaching `main`; both are on `main` as a goal.md and nothing else, so neither has been
worked yet. Every other task of the plan passes. status.md is `stuck` for that reason and not for a question:
nothing here is waiting on an answer.

## 2026-12-25 - Orchestrator: T9 can start

`goal/m5-sample-screen` (reviewed, on its way to `main` together with `goal/m7-idle-mods`) and all of `main` are merged
in, so the layout files, the mod kit's presentation half and the screen to open the mod's own from are here. How the
idle game's C# mod adds a screen of its own (`samples/IdleGameCodeMod.Screens`) is a pattern to read first.
`RestoreSettings` and `main`'s `ModRestoreSettings` were one thing twice and are one class now, and `econ content`
reads screens, looks and sounds against the def types a pack's own code brings.

Decide technical questions yourself and log them as "Owner review:". Pass `-m:8` to every build and test you start; up
to five other agents share this PC. Before deleting a folder recursively, resolve it to an absolute path, list what is
in it, and delete only what you made.

## 2026-12-25 - T9: the mod brings a screen of its own, reached from the sample screen

**What changed.** The sample C# mod now has a second half, `samples/SampleCodeMod.Screens`, built at the
presentation tier from the same SDK package and laid out as a second pack, `sample.code.screens`, that
depends on `sample.code`. The simulation half publishes what it tallies
(`TallyModule.TalliesPublished`, a two-column publication over its own store); the drawing half reads that
publication into a view model (`TallyReadings`), registers it and hands over its bindings through
`IPackScreens` (`TallyScreens`); and the screens pack's own `defs/screens.json` says in data what the screen
holds - a heading, a table of the tallied parts, a way back - and writes one button of the mod's own onto the
toolbar of the screen it is reached from. Nothing of the sample screen's program names the mod: it gained a
repeatable `--mod <pack folder>` option and one delegate seam (`Func<NamespacedId, ScreenBindings?>`) that a
pack's screens answer through.

**Why a second pack and not the mod's own.** `samples/SampleCodeMod/pack` is what the guide tells a modder to
copy and what T1 to T8 are proved against; a presentation assembly and a layout file in it would change the
one pack this goal already finished. Two packs is also what the idle game's C# mod does
(`samples/IdleGameCodeMod.Screens`), and it is what a player installs: the half that ticks and the half that
draws. The screens pack names only its own drawing assembly; the simulation assembly rides in its `code/`
folder as the library it compiles against, and the pack that declares it is the one that registers the module.

**Evidence.**
- `SampleCodeModScreenTests` (slow, 3 tests, green): the mod's screen opened from the sample screen shows the
  store its simulation half fills (the two tallied parts, 363/3 and 615/5 at tick 4); every widget the mod
  declares is in the UI tree a test reads, keyed by widget ID; and the sample screen's own tree holds the
  mod's way in beside the sample's own widgets.
- `SampleModScreenStepsTests` (7 tests, green): the CI job that builds the mod now also builds both halves,
  draws the `codemod` case with both packs named, compares it against this machine's reference and uploads it
  either way, on the machines whose references are committed and naming no system itself. Each test was
  checked for teeth by breaking the workflow five ways in turn - wrong case, missing `if-no-files-found`,
  dropped `!cancelled()`, a hand-named system, a pipe after the capture - and exactly one test went red each
  time.
- `ContentValidateLayoutPackTests` (17 tests, green): the new screens pack is a layout pack the engine's own
  tool reads, with its entry saying what the tool makes of it as committed (both packs name assemblies the
  build lays in, so the run ends in `file-not-in-pack` and publishes no screen). The first test was red
  without the entry, which is how this was found.
- **Looked at by hand on this PC**, not only through tests. The new CI script laid both packs out from the
  packed feed (`.github/sample-mod-screen.ps1`, run with the packages this checkout packs); the capture
  helper then drew the mod's screen through the real program
  (`screen-windows-x64-codemod`, 1920x1080, scale 1/1, screen `sample.code:tally`, tick 120 of 120, 5
  widgets, 55 glyphs, 4 packs, sha256 `cca0b11b...`), and the picture shows the heading, the table with
  `Tallied` and `Every step` over rows 363/3 and 615/5, and the way back. The comparison helper then held
  that picture to a local reference of it: `Same`, exact-pixels, tolerance 0, 0 of 2,073,600 pixels differ,
  exit 0 - so the whole `codemod` path through both helpers works, and what is missing is only the committed
  pictures. The sample's own screen drawn with the mod loaded shows `What the mod tallies` as the first
  button of its toolbar, beside `Step the lines` and `Hold the lines`.

**The five cases that were there already draw the same picture.** The capture helper now passes `--screen`
on every case, not only the new one, so that the report's `screen` field can be checked. Proved harmless on
this PC: the full HD capture with the option and the same capture without it are one file,
sha256 `0cce79f0d0a2db3f5dcd4a4967ef6b703b54044fb4287c2b3247153b3c09a64d` of 87,282 bytes, which is also the
value `work/m5-sample-screen/progress.md` records for this machine. Both are `PixelsDiffer` against the
committed `windows-x64` reference by `1368 of 2073600 pixels, largest channel difference 1` - the same number
that file records for this PC's graphics card against the hosted runner's software renderer, so it is this
machine and not this change.

**A dead property, found by looking.** The mod's panel declared
`"padding": { "left": 24, ... }` on an `engine:column`. The engine reads `padding` as a style field and as a
tooltip's own property, never off a widget def, so it did nothing: removing it left the capture's sha256
unchanged (`cca0b11b...` before and after), which is the proof. A sample that showed a modder a property with
no effect would be teaching the wrong thing, so it is gone. Giving columns real padding is engine surface no
item of this goal needs; it is a follow-up below.

**Wordings are written as literal text, not as `engine:ui-text`.** Tried first and abandoned, measured in this
session: a `says` wording needs a text table, a text table needs its language declared by an
`engine:ui-language` def, and only the base pack of a load may declare one. The sample screen's pack declares
none, so a screen sitting over it has no language to read labels out of, and the load refuses with `'en' is no
language any pack of this load declares`. The pack the mod sits over is what would have to change, which is
outside this task. The sample screen's own pack writes its labels as literal text for the same reason, so the
mod matches what it sits over.

**Decision record is in questions.md** as A4 to A6 (the second pack, the `--mod` option over a new variant,
and the literal wordings), each marked for owner review.

**T9 is not done: the third acceptance item needs a run only the owner can start.** The capture and the
comparison are wired, tested and proved locally, but
`.github/sample-screen-references/screen-<trail>-codemod.png` does not exist for any of the three machines, so
every `codemod` comparison step in CI is red until a run draws them. `gh workflow run` is outside the set a
session may call, `gh run download` is refused by the guard hook (both hit this session), and
`.github/ci-machines.ps1:45` adds `macos-latest` only for `schedule` and `workflow_dispatch`, so a pull
request alone can never cover all three. That is Q1, parked; T9 is `blocked_by: Q1` and status is `stuck`.
`SampleScreenReferenceTests.Cases` stays at five cases on purpose: adding `codemod` before the pictures exist
would make that test red for a reason it is not about.

**Notes for review the change added**, with the reason for each:
- `.github/sample-mod-screen.ps1` (new), `.github/sample-screen-capture.ps1`,
  `.github/sample-screen-comparison.ps1`, `.github/workflows/ci.yml`: the third acceptance item's capture and
  comparison of the mod's screen. The scan calls anything under `.github` a CI change.
- `samples/SampleCodeMod.Screens/SampleCodeMod.Screens.csproj:5` `<Nullable>enable</Nullable>`: what a
  modder's project turns on, the same line the mod's simulation half already has; the scan reads any analysis
  setting as a note.
- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt`: the two signatures this task changed, the
  screen view's new seam for what a pack binds and the pack roots taking named mods.
- `.github/workflows/ci.yml:1190`, `.github/ci-machines.ps1`, `.github/sample-mod-trail.ps1`,
  `samples/SampleCodeMod/SampleCodeMod.csproj:4`: carried from earlier tasks and earlier branches merged in,
  not touched here.

**Follow-ups noticed** (not tasks, nothing a *Done when* item reaches):
- **A column takes no padding.** `engine:column` ignores a `padding` written on it, silently. Either the
  layout should read it or the content reader should refuse the property; today a modder finds out by looking
  at a picture.
- **A screen over a pack that declares no language cannot use wordings.** The rule is right, but the refusal
  names the language rather than saying that no pack of the load declares one and which pack would have to.
- **The sample screen's program grew a third way to name packs** (`--variant`, `--content`, `--mod`). They
  compose, but a reader has to try them to learn how.

## 2026-12-26 - Orchestrator: T9's pictures, main merged in
- Run 51906762663 (dispatched, revision c4525912) drew `codemod` on all three systems. Windows and Linux are the same bytes. The three pictures and their provenance are committed and `codemod` is the sixth case of `SampleScreenReferenceTests`. T9 passes, Q1 is answered.
- That run was also red for three reasons of this branch, all fixed: `ModOfTheSampleMod` counted the mod's own screens pack as a mod of it; `DefResolvingFuzzTests` opened a data pack whose code pack it leaves out; `docs/modding/code-mods.md` still showed `TallyModule.cs` without its publication.
- main is merged in, with `goal/panel-look`: a margin or colour written on a widget kind that reads none is now a load error.
- The comparison itself is proved green only by the next CI run; the pull request covers Windows and Linux, the nightly run the Mac.

## 2026-12-26 - Finish: Adversary round 1
**Verdict: FIX FIRST.** One blocking finding, confirmed in this session; everything else is a note, a
follow-up or a risk already recorded. `scripts/check.ps1` is green (223.2s) and `scripts/check.ps1 -Full` is
green (build 113.3s, all tests 929.9s, guard scan 9.5s, GREEN in 1,052.9s); the full check ran here because
the goal changed what the graphics card draws. The adversary's own fast check in its worktree at 6f609b19 was
green in 327.7s, and the slow tests of what this goal changed were 38 passed, 0 failed.

**The blocking finding, and why it is a task.** `samples/SampleScreen.Run/SampleScreenRun.cs:281`
(`TheDrawList`) sizes the frame's draw list off the screen the run *opened on* - `view.Widgets` and
`TheChartsOf(view)`. A run started on the mod's own screen is sized for 5 widgets and no chart, so the first
frame after `sample.code:tally-back` returns to `samplescreen:main` overflows: the program logs "The draw
list has room for 54 more quads, 35 more glyph runs, 2454 more glyphs, 0 more lines and 0 more line points,
and this chart needs 10, 9, 288, 2 and 4", exits 1, and the served run disappears, so an agent driving it over
the control API gets a JSON-RPC error instead of the sample screen. This is the goal's own use and not a case
nothing reaches: `.github/sample-screen-capture.ps1:118` starts the `codemod` case on `sample.code:tally`,
which is exactly the state the button dies from, and "an agent can see it" is a guardrail of this repo. The
goal added the first way back from a small screen to a bigger one, so the path is new even though the sizing
is not, and nothing in the suite navigates away from the mod's screen. It is **T10**, with the adversary's
probe as its second acceptance item. The reverse direction is fine and was re-run: opening on the default
screen, `sample.code:to-tally` and then `sample.code:tally-back` both refuse nothing.

**Note fixed in this session** (no second review): `docs/modding/code-mods.md` ended without ever pointing a
modder at `samples/SampleCodeMod.Screens`, the other half a player installs. *Where to go next* now names it
and says why a screen is a pack of its own.

**Note checked and not a defect.** The `codemod` provenance records `arguments` without `--screen` or the two
`--mod` folders, which the adversary read as a picture that cannot be redrawn from the provenance alone. The
`obtained` paragraph of the same file already says the helper adds those two packs and the screen it opens on
to the arguments above, so the record is complete; it is split over two fields, not missing. No change.

**Follow-ups noticed by the review** (not tasks, nothing a *Done when* item reaches):
- A data-only pack can patch the mod's defs but cannot add a part: `TallyModule.Parts` fixes the store to
  `part-001`/`part-002`, so a third `sample.code:part` def is ignored in silence. Deliberate, and the module
  says why; a line in the guide would save a modder who copies it the puzzle.
- The guide's `NuGet.config` has no `<clear/>`, so a modder holding a stale `Economicon.ModSdk 0.1.0-alpha`
  in their package cache still meets the `CS0246 DeclaredModulesAttribute` failure this file already records.

**Risks carried, not findings:** the three `codemod` references were drawn at revision c4525912 and the
comparison step has never been green in CI - the pull request covers Windows and Linux, the Mac waits for a
nightly run; and the mod's assembly is not byte-reproducible across folders (A3), so the three machines agree
on the content hash and the tick trail but never on the full content fingerprint.

**`.github/workflows/ci.yml:1190` is a strengthening, not a weakening**, which settles the one note that
looked like a loosened gate: `needs: [machines, check, native-aot, idle-mods]` became
`[..., native-aot, sample-mod, idle-mods]`, so `compare-trails` now waits for this goal's new job too.

**Left on disk for the owner:** the review's scratch folder `C:\Users\Trenton\AppData\Local\Temp\econ-adv`
(about 288 MB, a feed-built copy of the mod and its captures). A session may not write outside the repository,
so neither the adversary nor this session could remove it.

## 2026-12-26 - T10: the draw list is sized for every screen of the load
**What changed.** `SampleScreenRun.TheDrawList` no longer sizes the frame's draw list off the screen the run
opened on. It now opens every screen the load published once, before the first frame, takes the most widgets,
line charts and series any of them holds, and opens the screen the line asked for again last
(`TheMostAnyScreenOfTheLoadWrites`). A run started on `sample.code:tally` is therefore sized for the sample's
own screen too, which is what the frame after `sample.code:tally-back` writes. Sizing was the only thing that
changed: a bigger list cannot change a pixel, and the frame path is untouched.

**Why that way over re-sizing when a screen opens.** The run owns one list for its whole life
(`DrawnScreen`), so re-sizing means a new list handed to the drawn screen between frames, mutable state on
the frame path, and an allocation at every screen change. Sizing once at startup costs one pass over the
load's screens before any frame and keeps the frame path as it was. A screen of the load that cannot be
opened at all now fails the run at startup rather than on the press that would have opened it - the same
message, earlier, which is what a load error of a pack should be (.claude/rules/moddability.md).

**Evidence.**
- `scripts/check.ps1` GREEN in 81.0s (build 46.8s, fast tests 26.1s, guard scan 8.0s); no note of this
  change's own.
- `SampleCodeModScreenTests`: 5 passed, 0 failed. The new
  `Screen_StartedOnTheModsScreen_DrawsTheSamplesOwnAfterTheWayBack` is red when the fix is reverted (sizing
  from the asked screen alone), with the adversary's own message: "The draw list has room for 53 more quads,
  33 more glyph runs, 3105 more glyphs, 0 more lines and 0 more line points, and this chart needs 10, 9, 288,
  2 and 4."
- The program-level screen tests over the real `Draw` path: `SampleScreenCaptureTests`,
  `SampleScreenControlTests`, `SampleScreenModChartTests`, `SampleScreenPictureTests` - 30 passed, 0 failed
  in 52s; `SampleScreenReferenceTests` 5 passed.
- Both of the data mod's paths by hand, with the modded variant loaded: `--screen samplescreen:main` exits 0
  with 18 widgets, `--screen samplescreen.mod:notes` exits 0 with 4, both with nothing on the error stream.

**What I looked at, not only the tests.** A served run started the way the mod's picture is captured -
`--control`, `--screen sample.code:tally`, both mod packs, 1920x1080, tick 20 - driven over the control API
with `econ call`: `ui:click --widget sample.code:tally-back` answered `"refusal":"none"` at frame 27,464, the
`ui:tree` after it listed the sample's own 17 widgets (`samplescreen:entries`, `samplescreen:spread`,
`sample.code:to-tally` among them), `world:tick` answered after that, and `host:stop` left the run with exit
0, 43,001 frames drawn, 276 line segments in the last one and an empty error stream. Before the fix that
click took the run away.

**The allocation number.** `Frame_OfTheModsScreenWithBothPacksLoaded_AllocatesNothing`: **0 bytes** over 8
measured frames after 16 warm-up frames, with both of the mod's packs loaded and the mod's own screen on
view, each frame ticking the world and taking what the mod's simulation side and the sample's own three
publications made. On the owner's PC (AMD Ryzen 9 9950X3D, 16 cores / 32 logical, Windows 11, NVIDIA GeForce
RTX 3090; the frame is laid out and written to the list in this test, with no device).

**Test fixture change with a reason.** `SampleScreenWithTheMod` now subscribes the sample's own view to its
three publications and takes the newest of each in `PlayOn`, as the program's host hands a frame: without
them the chart on the sample's own screen holds no point, draws no series, and a frame of it fits any list -
the fixture would have proved nothing. It also sizes a draw list through `SampleScreenRun.TheDrawList` and
draws whole frames, where before it only laid the tree out.

**Follow-ups noticed** (not tasks):
- A capture writes its provenance to `<picture>.json`, which is also the obvious name for a redirect of the
  run's own output; a run whose stdout was redirected there reports "could not write" and exits 1. Harmless
  once known, puzzling the first time.

## 2026-12-26 - Finish: Adversary round 2
**Verdict: SHIP.** Round 2 was confirmation only, on `25b52371` (the fix itself is `32557af3`), against round
1's one blocking finding. No findings. `scripts/check.ps1 -Full` is green here (build 83.0s, all tests 937.8s,
guard scan 6.0s, **GREEN in 1,026.8s**); the full check ran again because the goal changed what the graphics
card draws and T10 changed the program that draws it. The adversary's own fast check in its worktree was green
in 166.0s, and the slow screen tests of what the fix touches were 35 passed, 0 failed.

**What it confirmed, point by point.**
- The fix is really pinned: with the sizing reverted in its own worktree (signature kept, `view.Open(asked)`
  restored), `Screen_StartedOnTheModsScreen_DrawsTheSamplesOwnAfterTheWayBack` is the one failure of
  `SampleCodeModScreenTests` (4 passed, 1 failed), with round 1's own message - "The draw list has room for 53
  more quads, 33 more glyph runs, 3105 more glyphs, 0 more lines and 0 more line points, and this chart needs
  10, 9, 288, 2 and 4", thrown from `LineChartWidget.ThrowIfTheListHasNoRoom` through `ScreenView.Draw`.
  Restoring the file makes it 5 passed. The test also asserts the chart drew points and that
  `samplescreen:entries` and `samplescreen:spread` are in the tree, so it cannot pass on an empty frame.
- Round 1's own probe, re-run on the fixed branch: a served run with `--control`, `--screen sample.code:tally`
  and both mod packs answered `ui:click --widget sample.code:tally-back` with `"refusal":"none"`, listed the
  sample's own 17 widgets on the `ui:tree` after it, answered `world:tick` after that, and stopped with exit 0
  and an empty error stream.
- The paths that already worked still work: three round trips `sample.code:tally` <-> `samplescreen:main` over
  the control API, every click refusing nothing; five `--capture` runs (base, modded on
  `samplescreen.mod:notes`, modded on `samplescreen:main`, both packs on each of the two screens) all exit 0.
- The allocation test is not vacuous: injecting `GC.KeepAlive(new byte[64])` into `ScreenView.Draw` turns
  `Frame_OfTheModsScreenWithBothPacksLoaded_AllocatesNothing` red at 704 bytes; restored, it is 0 again.
- The approach is sound: `ScreenView.Open` has two call sites and the program has no pack hot-reload, so the
  load's screens are the whole set a run's frames can write; `LineChartWidget.SeriesCount` is declared by the
  def, so counting before any publication arrives cannot undercount; the frame path is byte-for-byte as it was.
- The three `codemod` reference pictures still match after the fix, so a bigger list changed no pixel.

**Note from round 2, not fixed and not a task.** The new "a screen of the load that cannot be opened fails the
run at startup" branch has no test of its own. It is reachable only through a screen whose view model does not
match the bindings `ScreenView.BindingsFor` hands it, which would have failed on the press that opened it
anyway - a timing change, not a new failure - but it does mean a modder's broken screen now stops a run that
never visits it. Follow-up, nothing a *Done when* item reaches.

**CI, read rather than waited for.** The one finished run on this branch, the dispatched 51906762663 at
revision c4525912, is red, and every red job of it is accounted for: the gate jobs (`quality`, `check`,
`check-part`) failed on the three test reasons this branch has since fixed, which is why `compare-trails` then
failed its three engine-wide steps on missing artifacts ("Expected 5 trail files, 3 arrived") rather than on
any disagreement - every file that did arrive was the same bytes. The `sample-mod` jobs failed only at
*Compare the mod's screen with its reference*, which is the step that had no reference until that very run
drew it; the pictures are committed now. **This goal's own comparison was green in that run**: *The sample
mod's trail is the same bytes* and *What the idle game printed with both mods is the same bytes* both passed
across the three systems, which is more than round 1 credited. What is still unproved in CI is the screen
comparison, on all three, and the engine-wide trail steps with the fixed tests - the pull request's own run
covers Windows and Linux, a nightly covers the Mac.

**Still on disk for the owner:** round 1's scratch folder `C:\Users\Trenton\AppData\Local\Temp\econ-adv`
(about 288 MB, a feed-built copy of the mod and its captures). No session may write outside the repository, so
neither review round could remove it. The round 2 worktree removed itself.

## 2026-12-26 - Orchestrator: combined with goal/m7-new-game-guide
- Both goals taught `econ content` to read a pack against the modules its own code declares. This goal's shape stands (the host hands in modules, not def types); from the guide it takes that the printed fingerprint counts the packs' modules, and that the assemblies are loaded once for the whole verb.
