# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

Lanes run in parallel, up to five at a time on this PC. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- `m6-mod-loader` is running beside this goal and owns the pack manifest, `ModuleCatalog`, module loading and how
  `econ` finds modules. Follow what is on `main`; do not change those files. If a task needs what the loader adds,
  mark it blocked with "waits on m6-mod-loader reaching main" and go on with the others.
- `m5-layout-tree`, `m5-data-binding`, `m7-idle-rules` and `m4-sample` own the UI, the idle sample and the sample scene.
- The engine will be renamed later. Define package IDs and the version in one place, as goal.md asks.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait
  for it; if a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**CI layout since 2026-12-22 (owner approved):** Windows, Linux and ARM Linux run on every push; the Mac runs only on
`main`, nightly and by hand (`.github/ci-machines.ps1`). Where goal.md says "all three systems", wire the check so the
Mac runs it in that same place; the Mac result comes after the merge and is not a wait or an owner question. Say so in
the summary. Quality tests are their own CI job (`check.ps1 -Tests Engine|Quality|All`); keep added CI time small, for
example by sharing one scratch build between assertions.

## 2026-12-22 — Planned 8 tasks

The eight tasks cover the eight *Done when* items one for one, and each is a slice a mod build can be seen
doing: pack (T1), build from the packages alone (T2), the determinism rules (T3), the house style staying
behind (T4), the tier stamp (T5), the output holding no engine assembly (T6), the pack folder (T7), CI
packing and the three systems (T8).

What the reading of the repo found, and what the plan rests on:

- **Nothing in the repo packs today.** `IsPackable` appears once, as `false`, in `quality/Economicon.Tests.props`;
  no project sets a package ID and no version is defined anywhere in `src/` or `quality/`. T1 therefore
  introduces the packaging settings, the IDs and the version, and goal.md leaves all three to the agent.
- **What a mod compiles against** is `Economicon.Core`, `Economicon.Content` and `Economicon.Sim` (Sim
  references the other two), plus the two packages they expose: `Microsoft.Extensions.Logging.Abstractions`
  and `System.IO.Hashing`. `Economicon.UI` is out of reach for now: it references `Economicon.Render`, which
  brings SDL.
- **The rules reach a project through `quality/Economicon.props`**, which hands every project the determinism
  analyzer assembly, `Economicon.globalconfig`, `BannedSymbols.txt`, `BannedSymbols.Sim.txt` and
  `CodeMetricsConfig.txt`, and sets the house style (warnings as errors, code style in build, the
  documentation file, Meziantou and Roslynator). T3 and T4 are the two halves of splitting that file: what a
  mod gets and what stays the engine's.
- **The risk goal.md names first** — the third-party banned-symbol analyzer arriving in a mod's build with the
  right licence and without the modder adding it — is proved in T2, the first task that produces a green
  package, by a `DateTime.Now` refusal in a project that names no analyzer package. If it cannot travel, the
  goal is in trouble while only one task has been spent.
- **The gate-time risk** is answered by the existing fixture machinery
  (`tests/Economicon.Quality.Tests`: `ScratchFolder`, `DotnetBuild`, `FixtureProject`, `RepoCopy`), which
  already builds dozens of scratch projects. Note that `ScratchFolder` writes under the repo's own `tmp/`, so
  a project there inherits `Directory.Build.props`, `Directory.Packages.props` and `global.json`: T2 needs a
  scratch folder outside the checkout, which is new machinery and part of that task.
- **`econ content validate <pack>...`** already exists (`src/Economicon.Cli/ContentCommand.cs`), so T7 proves
  the pack folder with the tool the owner would use.

## 2026-12-22 — T1: pack the SDK and the engine assemblies a mod compiles against

`dotnet pack Economicon.slnx` now produces exactly four packages — `Economicon.Core`, `Economicon.Content`,
`Economicon.Sim` and the new `Economicon.ModSdk` — all at `0.1.0-alpha` under `AGPL-3.0-only`, and nothing
else in the solution packs.

**What changed**

- `Directory.Build.props` holds the whole packaging decision: the licence expression, the authors, the version
  (`EconomiconPackageVersion`), the list of projects that pack (`EconomiconPackedProjects`, which drives
  `IsPackable` through one `Contains` test on `MSBuildProjectName`), and `ContinuousIntegrationBuild` while
  `_IsPacking` is true.
- New `src/Economicon.ModSdk/Economicon.ModSdk.csproj`: no sources, `IncludeBuildOutput=false`, one
  `ProjectReference` to `Economicon.Sim`, so a mod names one package and gets all three engine assemblies.
  Added to `Economicon.slnx` and to `.github/macos-gate.slnf`.
- A `<Description>` on each of the three engine projects, so no package ships NuGet's placeholder.
- `tests/Economicon.Quality.Tests/ShippedPackageSettings.cs` reads the version out of the settings file;
  `ShippedPackageSettingsTests` (fast) proves the version is a form NuGet accepts, that no other build file
  declares it, and that no `.csproj` declares a package id or version of its own;
  `ShippedPackagesTests` (`Slow`) packs the solution in a `RepoCopy` once and asserts the produced set, each
  package's version, licence and description, each engine package's contents (its own dll and documentation
  and nothing more), that the SDK carries no assembly, and that no entry of any package holds a path from the
  build machine.

**Evidence**

- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~ShippedPackagesTests"` →
  `Failed: 0, Passed: 21`, 46s wall including the copy and the solution pack, so the full gate grows by under
  a minute (orchestrator note: keep added CI time small; one pack is shared by all 21 assertions).
- Red first: with no `EconomiconPackageVersion` in the settings file, `ShippedPackageSettingsTests` was
  `Failed: 2, Passed: 1`.
- `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 83.2s`.
- Looked at the packages themselves, not only the tests: unzipped `Economicon.Core` and `Economicon.ModSdk`
  from a throwaway pack and read their nuspec and file list. Core carries `lib/net10.0/Economicon.Core.dll`
  and `.xml` plus NuGet's own plumbing, one dependency (`Microsoft.Extensions.Logging.Abstractions`), and a
  `<repository>` element with the commit. ModSdk carries no `lib/` at all and one dependency group naming
  `Economicon.Sim 0.1.0-alpha`. Neither holds a `C:\Users` path in any form.

**Reasons for the "Notes for review" lines this change adds**

- `Directory.Build.props:14,17` (package version): T1's whole point is to introduce a version; it lives in one
  file so the coming rename stays mechanical.
- `src/Economicon.ModSdk/Economicon.ModSdk.csproj:9` (`NoWarn NU5128`): NU5128 fires on a package that
  declares a target framework in its dependencies and ships no assembly for it. That is exactly what a
  build-only SDK package is, and the dependency group is how a mod gets the engine; nothing is hidden.
- `.github/macos-gate.slnf` and `Directory.Build.props` (changed settings/CI files, both `open`): the filter
  must list every non-GPU project of the solution, which a gate test asserts, and the settings file is where
  the packaging properties were decided to live.

Chose to set only `PackageVersion`, not `Version`: nothing in the repo reads an assembly version (grep for
`AssemblyVersion|InformationalVersion|FileVersion|GetName()`), and a stable assembly identity keeps a mod
built against one alpha loading beside the next. One line to reverse.

### Decision: how many packages, their ids, the version scheme, and where the settings live (T1, 2026-12-22)
**Options:**
- *Ids and shape.* One fat package carrying every engine assembly, versus one package per assembly plus an SDK
  package that depends on the top of the chain. NuGet's own model is one package per assembly with dependency
  groups; the per-assembly shape lets a tool or a game repo reference `Economicon.Core` alone, and keeps the
  package id equal to the assembly id, which is what the coming rename will mechanically change. The fat
  package would need `IncludeBuildOutput` tricks and hand-written `lib/` items, and would hide which assembly
  a mod actually uses.
- *Version scheme.* A hand-set pre-release version in one property, versus deriving it from git tags with
  MinVer. MinVer (Apache-2.0, so AGPL-compatible) sets `PackageVersion`, `Version` and the assembly versions
  from the nearest tag, but it needs a tag on the commit or an ancestor and non-shallow clones
  (`fetch-depth: 0`); this repo has no tags at all, and goal.md leaves publishing out of scope, so there is
  nothing yet for a tag to mean. A new third-party package is also the owner's call. `0.1.0-alpha` is the
  form the versioning page documents (`Major.Minor.Patch[-Suffix]`, any suffix making it pre-release, `alpha`
  one of the three conventional labels) and avoids the dot-separated labels that only SemVer 2.0 clients see.
- *Where the settings live.* The root `Directory.Build.props` versus `quality/Economicon.props` (which it
  imports). `quality/` is shared with game repos through the engine's quality settings; a game repo must not
  inherit the engine's package ids or version, so the packaging block belongs to the repo root.
- *Machine paths.* `PathMap` by hand versus `ContinuousIntegrationBuild`. The documented property is the one
  the SDK wires to SourceLink and path normalization; a hand-written `PathMap` only matches when the
  separator form happens to match the OS (it silently did nothing on the first attempt here). Scoping it to
  `_IsPacking` keeps ordinary local builds debuggable, which is precisely the trade-off the SDK docs name.
**Sources:**
- https://learn.microsoft.com/en-us/nuget/concepts/package-versioning — version form, pre-release suffixes,
  SemVer 2.0-only labels, normalization.
- https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props — `ContinuousIntegrationBuild`
  "enables settings that only apply to official builds"; paths are normalized for official builds, and on a
  local machine the debugger cannot find sources when they are.
- https://github.com/adamralph/minver — what MinVer derives and what it requires (a tag, `fetch-depth: 0`).
- Experiment: packing the solution produced 21 packages at 1.0.0 and failed `NU5118` (duplicate
  `changes.json` from `Economicon.Cli`) before this change; four packages at `0.1.0-alpha` with no NuGet
  error after it.
**Chosen:** four packages, id = project name, one hand-set `0.1.0-alpha` in the root `Directory.Build.props`
alongside the licence, `IsPackable` derived from one list there, and `ContinuousIntegrationBuild` only while
packing. A tag-derived version stays open until the owner decides on publishing, and would then be one
property to replace.

## 2026-12-22 - T2: build a mod from the packages alone, outside the repository

**What changed.** The mod SDK package now carries what a mod's build is held to, and a slow fixture proves a
mod builds from the packages and nothing else.

- `src/Economicon.ModSdk/build/Economicon.ModSdk.targets`: the import NuGet puts into a mod's build. It adds
  `quality/BannedSymbols.txt` as an `AdditionalFiles`, adds `BannedSymbols.Sim.txt` when
  `$(EconomiconSimTier)` is set, and puts `RS0030` in `WarningsAsErrors`.
- `src/Economicon.ModSdk/Economicon.ModSdk.csproj`: packs that import plus the two lists into `build/`, taken
  from `quality/` where the engine itself reads them, and lets the banned-API analyzer's *analyzer* assets
  flow on (`PrivateAssets="none" IncludeAssets="analyzers"`), which is this package's whole job.
- `tests/Economicon.Quality.Tests/PackedFeed.cs`, `PackedFeedRemoval.cs`: the pack of the shipped packages,
  moved out of `ShippedPackagesTests` so one pack serves every fixture that needs it, with a `[SetUpFixture]`
  removing it at the end of the run (the fixtures run in parallel, so no one of them can own the folder).
  `PackedFeed` also copies the engine's own package dependencies into a second feed folder.
- `tests/Economicon.Quality.Tests/ModOutsideTheRepositoryTests.cs`: writes a modder's folder in the temp
  directory with its own `NuGet.config`, one package reference and two projects - a tier L module with a
  table store and a system, and a file reading `DateTime.Now` - and builds both once for the fixture.
- `tests/Economicon.Quality.Tests/ScratchFolder.cs`: a factory for a folder outside the checkout, and `Write`
  now creates subfolders.

**Evidence.** `check.ps1` GREEN in 133.1 s (build 23.7 s, fast tests 93.9 s, guard scan 13.8 s).
`ModOutsideTheRepositoryTests` and `ShippedPackagesTests`: 24 passed, 0 failed, 66 s wall.

Acceptance, each against the test that proves it:
1. outside the repository, own restore settings, no path into the checkout -
   `ModFolder_NamesNoPathIntoTheCheckout` reads every project, config, source, props, targets and asset file
   the build wrote and asserts none of them names the worktree root;
2. one package reference, a tier L module with a store and a system -
   `ModWithAStoreAndASystem_BuildsFromTheOnePackageReference`;
3. `DateTime.Now` fails with the engine's own diagnostic ID, with no analyzer package named -
   `ModReadingTheWallClock_FailsWithTheRuleTheEngineIsHeldTo` asserts the build failed, that `RS0030` is the
   only error, and that its message names `'DateTime.Now'`. `DateTime.Now` is banned only in
   `BannedSymbols.Sim.txt`, so this also proves the tier-conditioned list travels, not just the base one;
4. made once for the whole fixture - one `[OneTimeSetUp]` does the pack and both builds; see the times below;
5. slow, in the quality half - `[Category("Slow")]` on a fixture in `Economicon.Quality.Tests`.

**Added gate time.** The shared pack is about 60 s and T1 already pays it; this task adds 13 s of restore and
build on top (three assertions read those two builds, so about 4 s an assertion). Measured on the owner's PC
with other programs using 42% of it: the two fixtures together 66 s wall, `ShippedPackagesTests` alone 70 s.

**Looked at the artifact, not only the tests.** Unpacked
`Economicon.ModSdk.0.1.0-alpha.nupkg` and read its entries and its nuspec: it holds
`build/BannedSymbols.Sim.txt`, `build/BannedSymbols.txt`, `build/Economicon.ModSdk.targets` and nothing under
`lib/`, and declares `Microsoft.CodeAnalysis.BannedApiAnalyzers`
`exclude="Runtime,Compile,Build,Native,BuildTransitive"` - analyzers and nothing else. Then built a tier L
project by hand in a temp folder against that package and saw
`error RS0030: The symbol 'DateTime.Now' is banned in this project: Sim time is the tick counter`, the
engine's own wording from its own list.

**Notes for review added by this task.**
- `src/Economicon.ModSdk/Economicon.ModSdk.csproj:31,32`: the two `None Include` items that pack
  `BannedSymbols.txt` and `BannedSymbols.Sim.txt`. Packing the engine's own list files is the task; the guard
  flags them because their text names a banned-symbols file.
- `src/Economicon.ModSdk/build/Economicon.ModSdk.targets:21`: a comment naming `TreatWarningsAsErrors` to say
  why the package does *not* export it. The line changes nothing.
- `ShippedPackagesTests.ModSdkPackage_CarriesNoAssemblyOfItsOwn` renamed to
  `ModSdkPackage_CarriesTheRulesAModIsHeldTo_AndNoAssemblyOfItsOwn`: the package now has contents, so the
  test's `Is.Empty` became the list of the three files it must carry. This task is what changes that
  behaviour.

**Routine choices.** `build/` over `buildTransitive/`: a mod references this package itself. A `.targets`
over a `.props`: NuGet imports a props above the project body, where the mod has not yet declared its tier,
and the targets import is after it. `WarningsAsErrors;RS0030` over shipping a `.globalconfig` with per-rule
severities: the smallest thing that makes a banned call an error without exporting the engine's
`TreatWarningsAsErrors` house style, which T4 forbids; a `.globalconfig` is one file to add later if T3 needs
per-rule severities.

### Decision: how a build outside the repository gets the packages it needs (T2, 2026-12-22)

**Question:** the mod's folder restores `Economicon.*` from the local feed, but the engine's own dependencies
(logging, hashing, the banned-API analyzer) are not in that feed. Where do they come from without letting
anything of the machine's shadow the feed?

**Options:**
- *A private `globalPackagesFolder` plus the machine's package cache as a `fallbackPackageFolders` entry.*
  Tried first, and it silently gave the wrong answer: NuGet reads a fallback folder **before** any source, so
  a `Economicon.ModSdk 0.1.0-alpha` left in `~/.nuget/packages` by an earlier hand experiment satisfied the
  reference and the feed was never opened. The test passed its first two cases against a stale package and
  the banned-call case failed with no diagnostic at all - the worst shape of failure, because a green run
  would have meant nothing. Confirmed by reading `obj/WallClock.csproj.nuget.g.targets`, which held no import
  from the package, and `NuGetPackageFolders`, which listed the cache.
- *Name the third-party packages the feed must also carry.* Exact only until a dependency changes; the list
  would drift, and it needs the nuspec framework-group rules to be reimplemented to know which dependencies
  a given target framework actually pulls.
- *A second feed folder, filled from the engine's own restore* (chosen). `PackedFeed` reads
  `src/Economicon.Sim/obj/project.assets.json` in the copy it packed and copies the `.nupkg` of every
  resolved package out of that restore's own package folders. The mod's `NuGet.config` then clears
  `fallbackPackageFolders` entirely and names two sources, the shipped packages and these dependencies. The
  restore is hermetic: no network, no machine cache, nothing of the repository's.

**Sources:** the experiment above, run in this session: the same wall-clock project built clean under the
fallback-folder settings (exit 0, no diagnostic) and failed with `RS0030` under the two-source settings, with
nothing else changed.

**Chosen:** the second feed folder. The resolved restore is the only list that cannot drift, and it is eight
packages and twenty lines. The cost is a copy of a few megabytes into the pack folder, once a run.

### Decision: one pack for every fixture, or one per fixture (T2, 2026-12-22)

**Question:** `ShippedPackagesTests` packed its own copy of the worktree in `[OneTimeSetUp]`. T2 needs the
same packages, and so will T3, T5 and T6.

**Options:** a pack per fixture is simpler to read and each fixture owns its folder, but the pack builds the
whole solution from cold (about a minute), the quality fixtures run in parallel
(`quality/TestAssemblyInfo.cs` sets `ParallelScope.Fixtures`), and two or four cold builds of the solution at
once on a PC the owner is gaming on is minutes of gate time for no new coverage. One shared pack costs a
`Lazy<Task<PackedFeed>>` and a `[SetUpFixture]` for the teardown, because no single parallel fixture can own
the folder.

**Sources:** measured in this session: `ShippedPackagesTests` alone 70 s wall, both fixtures together 66 s -
the second fixture adds nothing but its own restores and builds.

**Chosen:** one shared pack. The `Lazy<Task<...>>` is also what keeps a second fixture from starting a pack
while the first one is running.

**Follow-ups noticed.** None for T2; T3 adds the test that a packaged list matches the engine's own file.

## 2026-12-22 - T3: travel the determinism rules from the engine's own rule files

**What changed.** A mod's build now loads the very analyzer assembly the engine compiles with, and is stamped
with its tier, so the determinism rules judge mod code exactly as they judge engine code.

- `src/Economicon.ModSdk/Economicon.ModSdk.csproj`: packs `$(EconomiconAnalyzersDir)Economicon.Analyzers.dll`
  into `analyzers/dotnet/cs/`, where NuGet looks for a C# compiler extension to load. That directory is where
  `quality/Economicon.props` sends the analyzer project's output and where it reads it from for every engine
  project, so the packed file is the engine's own, not a copy.
- `src/Economicon.ModSdk/build/Economicon.ModSdk.targets`: writes the tier stamp
  `[assembly: SimAssembly(SimTier.$(EconomiconSimTier))]` as an `AssemblyAttribute`, the same four lines
  `quality/Economicon.props` uses for the engine's own projects. Without it no determinism rule fires: each of
  them reads the tier off the compilation it is given. The tier goes in as an enum member, so a value the
  engine does not know fails the compile rather than silently meaning nothing.
- `tests/Economicon.Quality.Tests/ModOutsideTheRepositoryTests.cs`: two more projects in the modder's folder -
  a tier L one breaking all four rules at once, and a tier A one with the same float - built in the existing
  `[OneTimeSetUp]`. `ModProjectFile` takes the tier now, since the fixture writes both.
- `tests/Economicon.Quality.Tests/ShippedPackagesTests.cs`: `ModSdkPackage_CarriesTheVeryFileTheEnginesOwnBuildUses`
  compares each of the three rule files in the package byte for byte with the file at that path in the
  checkout the pack ran in.

**Evidence.** `check.ps1` GREEN in 164.4 s (build 43.6 s, fast tests 108.8 s, guard scan 11.7 s); the baseline
before the change was GREEN in 140.5 s. `ModOutsideTheRepositoryTests` and `ShippedPackagesTests`: 29 passed,
0 failed, 33 s wall (the red run before the two `src/` changes: 3 failed, 26 passed).

Acceptance, each against the test that proves it:
1. the four rules fail an out-of-repo build with the engine's own diagnostic IDs -
   `ModBreakingTheDeterminismRules_FailsWithTheRuleIdsTheEngineIsHeldTo` asserts the build failed and that the
   distinct error codes are exactly `ECON0100`, `ECON0101`, `ECON0102`, `ECON0103`;
2. the same float builds clean at tier A - `FloatingPointInATierAMod_BuildsWithNoError`;
3. the package carries the analyzer and both lists, taken from the engine's own build -
   `ModSdkPackage_CarriesTheVeryFileTheEnginesOwnBuildUses` (byte for byte, one case per file) and
   `ModSdkPackage_CarriesTheRulesAModIsHeldTo_AndNoAssemblyOfItsOwn` (the package's full contents list).

**Added gate time.** Two more builds in the shared fixture, about 3 s: 29 assertions over 33 s wall where T2
left 24 over 30 s. One project breaking all four rules rather than four projects keeps it to one restore;
the rules are independent of one another, so one failing build proves each of them travelled.

**Looked at what was built, not only the tests.** Ran the drift build through the fixture with the expected
code list replaced by a sentinel (reverted straight after, not committed) so the build output printed, and
read the four real messages a modder would see. Each is the engine's own text with the mod's own file and
line, e.g. `drift/Share.cs(5,18): error ECON0100: The property 'Of' is a float, which tier L state must not
be: a floating-point result is not the same on every machine. Use long for counts and money, Fixed64 for
prices, rates and ratios, and DMath for the rest`, and `ECON0101` naming `A Dictionary<string, long> is
enumerated`. Nothing in them points into the engine's checkout. Unpacking the nupkg by hand into a scratch
folder was not possible: writes outside the repo are blocked, and packing inside the live worktree would
overwrite the analyzer assembly other fixtures compile against. The byte-for-byte test covers what that
would have shown.

Chose `analyzers/dotnet/cs/` over a roslyn-version-specific folder: the analyzer targets netstandard2.0 and
the engine loads it unversioned itself, and a version folder is cheap to add if a future Roslyn needs one.
Chose to repeat the four-line stamp in the packed targets rather than share one file with
`quality/Economicon.props`: the props file is the engine's build and never ships, and the out-of-repo fixture
is what catches drift - renaming the attribute makes the `ECON0100`-`ECON0103` assertions fail.

**Notes for review.** This task added none: the eight lines `check.ps1` lists are T1's and T2's, unchanged
apart from one line number moving in `Economicon.ModSdk.targets`.

**Follow-ups noticed.** The stamp lands in a mod's build whatever `$(EconomiconSimTier)` says; refusing a mod
that sets no tier, with a message, is T5.

## 2026-12-22 - T4: keep the engine's house style out of a mod's build

**The split already held; this task is what makes it stay held.** Nothing in `src/` changed. The engine's
style analyzers are `PrivateAssets="all"` in `quality/Economicon.props`, so they never become package
dependencies; the SDK package ships only `build/` and `analyzers/` content and depends on exactly
`Economicon.Sim` and `Microsoft.CodeAnalysis.BannedApiAnalyzers`; the engine packages carry
`exclude="Build,Analyzers"` on their own dependencies. So the acceptance criterion that allows for a change to
the shared quality settings was not needed, and none was made.

**What it took, both halves in tests.**

1. A mod written the modder's own way builds clean - `ModInTheModdersOwnStyle_BuildsWithNoError`, a fifth
   project in the out-of-repo fixture: `own_style.harvest_tally` in snake case, a private field with no
   underscore, no documentation comment on a public type or member, and an unread field the compiler warns
   about. Each of those is a build error in the engine's own projects. The case asserts no errors, exit code
   zero, *and* `warning CS0169` in the output, so the clean build is the warning staying a warning rather than
   the SDK stopping the compiler from looking.
2. The house style is named, and neither half can drift in silence -
   `HouseStyleStaysOutOfAModsBuildTests`, one case per part of the house style run from both sides:
   `EnginesOwnBuild_IsHeldToItsHouseStyle` reads `quality/Economicon.props` and
   `ModsBuild_IsHandedNoneOfTheEnginesHouseStyle` reads the packed `build/Economicon.ModSdk.targets`, over
   `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `GenerateDocumentationFile`, `Meziantou.Analyzer`,
   `Roslynator.Analyzers`, `CodeMetricsConfig.txt` and `Economicon.globalconfig`. A part that quietly left the
   engine's own settings would otherwise make "it does not travel" true for the wrong reason.
3. The package's dependencies are the other way style could arrive -
   `ModSdkPackage_InstallsTheEngineAndTheBannedCallAnalyzer_AndNothingElse` reads the nuspec and asserts the
   whole list, so a style analyzer named here or left to flow out of an engine package fails.

**Evidence.** Fast check green in 88.1 s (build 37.2 s, fast tests 46.1 s, guard scan 4.7 s); the baseline
before any edit was green in 60.0 s. The two fixtures together: 21 passed, 0 failed, 9 s.

**Every new case was seen red, by three reverted breaches** (nothing committed; each reverted with
`git checkout --`). None of them was needed to make a test pass, so each is a mutation of working code.
(a) House style added to the packed targets plus a `PrivateAssets="none"` Meziantou reference in the csproj:
the dependency case failed, five of the seven travel cases failed, and the own-style build failed for real
with `error CS0169: The field 'harvest_tally.spare' is never used` and `error MA0048: File name must match
type name`. (b) The two analyzers added as plain `PackageReference`s in the packed targets, because (a) pushed
them in by dependency rather than by the targets file: all seven travel cases failed. (c)
`EnforceCodeStyleInBuild` and the `Roslynator.Analyzers` reference removed from `quality/Economicon.props`:
exactly those two `EnginesOwnBuild_IsHeldToItsHouseStyle` cases failed and the other five passed.

**Looked at what was built, not only the tests.** Breach (a) is also the look: it printed the errors a modder
would get if the house style did travel, over the modder's own file and line, which is what the fixture is
there to prevent.

Chose to assert from the packed package rather than from the checkout's build files: it proves what a modder
actually installs, which is the only thing that matters here. Chose to compare XML element names and attribute
values rather than the file's raw text: the packed targets names `TreatWarningsAsErrors` in a comment that
explains it does not travel, and raw-text matching would fail on that comment.

**Added gate time.** One more build in the shared out-of-repo fixture, about 2 s; the fixture's restore is
still one.

**Notes for review.** This task added none: the eight lines `check.ps1` lists are still T1's and T2's,
unchanged from the pre-change baseline.

**Follow-ups noticed.** `AnalysisLevel` (`10.0-recommended`) is arguably house style too, but is not one of the
parts T4's acceptance names, so it is not in the asserted list. Adding it would mean deciding whether a mod
should get the .NET analyzers at their recommended level at all, which is a question in its own right.

## 2026-12-22 - T5: stamp the tier from the mod project's one property, and refuse a mod without it

**What changed.** The packed targets (`src/Economicon.ModSdk/build/Economicon.ModSdk.targets`) now canonicalise
`EconomiconSimTier` into a private `_EconomiconModTier` by an ordinal match against `L`, `A` and `P`, and
everything downstream reads the canonical value: the determinism bans and the `[assembly: SimAssembly(...)]`
stamp come in for `L` and `A`, and a `P` mod gets the universal bans only and no stamp. A mod whose tier does
not canonicalise - empty, `l`, `Lockstep`, anything else - fails before `CoreCompile` with `ECON0002`, naming
the property and all three values it takes. `ECON0001` (a tier with no `Economicon.Core` reference) is the
engine's own; `ECON0002` is the next free code.

**Tests.** `ModOutsideTheRepositoryTests.ModsAssembly_CarriesTheTierItsProjectNames` reads the attribute off
the built `.dll` with `PEReader`/`MetadataReader` through a new `TierStamp.Of` helper (three cases: `L`, `A`,
and presentation, which must carry no stamp at all);
`ModOfThePresentationTier_BuildsWithNoError` builds a `P` mod holding the same floating-point state the `L`
mod is refused for; `ModNamingNoTier_FailsWithTheMessageNamingThePropertyAndItsValues` and
`ModNamingATierTheEngineDoesNotKnow_FailsWithTheSameMessage` assert the single `ECON0002` error and that its
message contains `EconomiconSimTier` and each of `L (`, `A (`, `P (`. The unknown-tier case uses `l`, so it is
also the guard on MSBuild's case-insensitive comparison.

**Evidence.** Fast check green in 66.6 s (build 15.8 s, fast tests 47.0 s, guard scan 3.7 s).
`ModOutsideTheRepositoryTests`: 12 passed, 0 failed. `HouseStyle` + `ShippedPackages` (they read the packed
targets this task changed): 39 passed, 0 failed.

**Seen red first.** Before the targets change the four new cases failed: the two stamp-reading cases for `L`
and `A` passed (so `TierStamp` reads a real stamp), the presentation case failed with
`FileNotFoundException` on `screen/bin/Debug/net10.0/Screen.dll` - tier `P` was stamped as an enum member that
does not exist, so nothing built - and both message cases failed for lack of any error.

**Looked at what was built, not only the tests.** Evaluated the packed targets directly over every tier value
(`dotnet msbuild -p:EconomiconSimTier=...` on a scratch project importing the targets, since the engine's own
`econ` CLI reports tiers only for engine assemblies it reaches by type):

```
tier 'L' -> canonical=[L] bans=[BannedSymbols;BannedSymbols.Sim] stamp=[Economicon.Core.SimTier.L]
tier 'A' -> canonical=[A] bans=[BannedSymbols;BannedSymbols.Sim] stamp=[Economicon.Core.SimTier.A]
tier 'P' -> canonical=[P] bans=[BannedSymbols]                   stamp=[]
tier 'l', '', 'Lockstep' -> error ECON0002: look does not name a determinism tier the engine knows
  (EconomiconSimTier is 'l'). Set EconomiconSimTier in the project file to L (the sim ticks this mod and
  every machine must reach the same result), A (the sim ticks it on one machine) or P (it only draws, and
  the sim never ticks it).
```

That is the message a modder reads, and it is the whole of what the build says.

**Added gate time.** Three more builds in the shared out-of-repo fixture, about 4 s; its restore is still one.

**Notes for review.** This task added none. The eight lines `check.ps1` lists are still T1's and T2's; one of
them moved from `Economicon.ModSdk.targets:32` to `:55` because this change inserted lines above it.

**Follow-ups noticed.** The engine's own projects still treat a missing tier as presentation by review
(`quality/Economicon.props`), unlike a mod, which must say so with `P`. Making the engine's own build demand
the property too would touch every project in the repository and is not something any *Done when* item needs.

### Decision: how the build tells a simulation mod from a presentation one (T5, 2026-12-22)

**Options.**
- *(a) Require the one property of every mod, with `P` for presentation.* MSBuild can read a property before
  the compile, so the failure is a build error naming the property and its values rather than anything about
  generated code. Costs the modder one line in every project, presentation mods included, and the engine's
  own convention (no property means presentation) stops holding for mods.
- *(b) Infer the tier from a reference to `Economicon.Sim`.* Needs nothing of the modder. But the repository's
  own presentation testmod references `Economicon.Sim` too
  (`testmods/TestMod.Presentation/TestMod.Presentation.csproj`), so the reference does not separate the two:
  reading a view model or a published buffer is exactly what a presentation mod does.
- *(c) An analyzer that fires when a type implements `IModule` or `ISystem` in an unstamped assembly.* It sees
  types, which MSBuild cannot, so it could tell a simulation mod from a presentation one with no property at
  all. But the analyzer travels to a mod through the same package as the determinism rules, and it would have
  to be scoped to mods only or it fires across the engine's own test projects, which register modules in
  assemblies that carry no stamp on purpose.

**Sources.** The repository itself: `testmods/TestMod.Presentation/TestMod.Presentation.csproj` (a presentation
assembly that references `Economicon.Sim`), `quality/Economicon.props:103-129` (how the engine's own projects
are stamped, and `ECON0001`), `src/Economicon.Sim/World.cs:229` (`GetSystemTier` returns null for an unstamped
assembly, which the sim treats as a test's or a tool's system). The MSBuild experiment above, plus a probe
showing that a plain `'$(X)' == 'L'` condition matches `l` while
`$([System.String]::CompareOrdinal('l', 'L'))` returns 32 (`System.String.Equals` with a comparison argument is
not resolvable from a condition: MSB4186).

**Chosen:** (a). What is at stake is not a build error but a desync: a mod the sim ticks, built with none of
the determinism rules on it and no stamp, loads and runs, and `World.GetSystemTier` reads it as a test's
system. (b) cannot see the difference at all and (c) sees it only after the compile, in the one place the
engine deliberately leaves assemblies unstamped. One line in a project file is a small price for a build that
cannot produce an unstamped simulation mod, and it is also where the modder learns the tiers exist. Matching
ordinally, rather than letting MSBuild's case-insensitive comparison through, is what keeps `l` an `ECON0002`
with the property named in it instead of a compiler error about generated assembly info.

## 2026-12-22 — T6: Leave every engine assembly out of a mod's build output

A mod's build output now holds the mod's own assembly and the modder's own libraries, and nothing of the
engine's. Two changes, both in the shipped SDK:

- `src/Economicon.ModSdk/Economicon.ModSdk.csproj`: the engine reference is `ExcludeAssets="runtime"`, which
  NuGet packs as `exclude="Runtime,Build,Analyzers"` on the `Economicon.Sim` dependency. A mod's restore
  resolves no runtime asset of the engine at all, so there is nothing to copy and nothing to name in the
  dependency file. Verified by packing the SDK and reading its nuspec: the dependency was
  `exclude="Build,Analyzers"` and is now `exclude="Runtime,Build,Analyzers"`.
- `src/Economicon.ModSdk/build/Economicon.ModSdk.targets`: `CopyLocalLockFileAssemblies` defaults to `true`.
  A mod is loaded from a folder rather than run as a program, so its output has to hold every assembly it
  needs beside it; a class library leaves package assemblies out of its output and expects the host to
  resolve them from the machine's package folder, which a game installation has no reason to have. The
  property is set only when the modder has not set it, so a mod can still turn it off.

Both tests live in `tests/Economicon.Quality.Tests/ModOutsideTheRepositoryTests.cs`, against the same
out-of-repository fixture T2 built:

- `ModsOutput_HoldsItsOwnAssemblyAndItsPrivateLibrary_AndNoEngineAssembly` — the output folder holds exactly
  `Harvest.dll` and `Tally.dll`.
- `ModsDependencyFile_NamesNoEngineAssemblyToLoad` — the `.deps.json` names no engine assembly under any
  `runtime`, `native` or `runtimeTargets` asset group.

The fixture gained a second project, `tally/Tally.csproj`, a library of the modder's own that the mod
references and calls. Without it a build that copies nothing at all would pass the output test as readily as
a build that copies the right things. The engine assembly names are derived from `PackedFeed.Packages.Keys`
rather than written out, so they track whatever this checkout ships.

Acceptance item 3 (the mod still compiles against the engine's public API) needed no new test: the whole
fixture still builds, and `HarvestModule` uses `TableStore`, `ModuleBuilder` and `ISystem`.

**Evidence.** `scripts/check.ps1` green in 50.7s (build 9.5s, fast tests 36.7s, guard scan 4.5s).
`ModOutsideTheRepositoryTests` 14 passed / 0 failed; with `ShippedPackages` and `HouseStyle`, 53 passed /
0 failed. Mutation: with `ExcludeAssets="runtime"` removed, both new tests fail — the dependency file names
`Economicon.Content.dll`, `Economicon.Core.dll` and `Economicon.Sim.dll`, and the output folder holds eight
assemblies (the three engine ones plus `Microsoft.Extensions.DependencyInjection.Abstractions.dll`,
`Microsoft.Extensions.Logging.Abstractions.dll` and `System.IO.Hashing.dll`). That last part is the proof the
exclusion travels past the engine's own packages to what they depend on, and that
`CopyLocalLockFileAssemblies` is live rather than dormant.

**Notes for review.** This task added none. The eight existing notes are T1's and T2's; two of them shifted
line number because a comment grew.

**Follow-up.** A mod's own third-party package reference (not a project reference) is not in the fixture, so
nothing proves such a package's assembly reaches the output. The same `CopyLocalLockFileAssemblies` carries
it and the mutation showed package assemblies do get copied when they are not excluded, but it is untested
from a mod's side. Worth a case in the pack-folder work (T7) if a pack layout test needs one anyway.

### Decision: how the engine stays out of a mod's build output (T6, 2026-12-22)

**Question.** A mod compiles against `Economicon.Sim`, `Economicon.Content` and `Economicon.Core`, but must
never ship a copy of them: a mod is loaded into a game that already has the engine, and a second
`Economicon.Core` beside the mod is a second engine identity the loader can bind to, whose
`Economicon.Core.TableStore` is not the running engine's `TableStore`. Where is that enforced?

**Options.**
- *(a) `ExcludeAssets="runtime"` on the SDK's reference to the engine.* NuGet writes it into the packed
  nuspec as `exclude="Runtime,…"` on the dependency and applies it down the whole graph, so a mod's restore
  never resolves an engine runtime asset. Declarative, nothing to maintain, and it is honored before any
  copying happens, which means the dependency file is clean for the same reason the folder is. The cost is
  that it is absolute: the engine's assemblies are unavailable at runtime to anything restoring the SDK,
  including a modder's own test project that wants to spin up a world. (The test-helper packages that would
  answer that are out of this goal's scope.)
- *(b) Filter the engine out of `ReferenceCopyLocalPaths` / `RuntimeCopyLocalItems` in the packed targets.*
  Keeps the runtime assets resolvable and removes them only from the copy step, so an opt-out is cheap. But
  it is an MSBuild target in shipped build logic that has to track item-group names the SDK owns, and it
  leaves `deps.json` to deal with separately: `GenerateBuildDependencyFile` reads
  `@(RuntimeCopyLocalItems)`, so the filter has to land before that task and stay there across SDK versions.
  Two mechanisms where one would do.
- *(c) Ship the engine's assemblies under `ref/net10.0/` instead of `lib/net10.0/`.* The NuGet-blessed way to
  say "compile only". But it would change what the engine's own packages are — they would stop being usable
  at runtime by anything, including the engine's own consumers and the game host — and it would mean editing
  `ShippedPackagesTests` to expect a different layout. Far wider than a mod SDK concern.

**Sources.** The SDK's own targets, read in this session:
`C:\Program Files\dotnet\sdk\10.0.405\Sdks\Microsoft.NET.Sdk\targets\Microsoft.NET.Sdk.targets:260-340`
(`GenerateBuildDependencyFile` passes `ResolvedNuGetFiles="@(NativeCopyLocalItems);@(ResourceCopyLocalItems);@(RuntimeCopyLocalItems)"`,
which is why option (b) needs ordering care). The packed nuspec of this checkout's `Economicon.ModSdk`,
read before and after the change. The mutation run above, as the measurement.

**Chosen:** (a), with `CopyLocalLockFileAssemblies=true` beside it. One declarative attribute covers both
acceptance items because it acts at restore: there is no runtime asset to copy and none to name. Turning
copy-local on is what makes the first test mean something — a class library copies no package assembly by
default, so the folder was clean by accident of an SDK default, and the test would have passed even if the
engine were being resolved. Together they say what the goal wants: copy everything the mod needs, and the
engine is not one of those things. Reversing it is one attribute, and (b) stays available if a later goal
needs engine assemblies resolvable for a modder's test project.

## 2026-12-22 — T7: Lay out a pack folder from the mod project's build

A mod project with a `pack/` folder beside it now produces an installable pack beside its build output:
`$(OutDir)pack/` holds the modder's own `pack.json` and content files at the paths they wrote them at, with
the build's assemblies added under `code/`. A `pack/` folder with no `pack.json` in it fails the build with
`ECON0003` naming the folder and the file to write. A project with no `pack/` folder lays out nothing, so a
modder's private library project (`tally/`) still builds untouched.

**Changed:** `src/Economicon.ModSdk/build/Economicon.ModSdk.targets` (the `EconomiconLayOutTheModsPack`
target), `tests/Economicon.Quality.Tests/ModOutsideTheRepositoryTests.cs` (four cases and the fixture's
`harvest/pack/`).

**Evidence.** `scripts/check.ps1` GREEN in 98.1s (build 36.9s, fast tests 56.1s, guard scan 5.1s); the
3s fast-test limit was not judged because other programs used 32% of this PC. The slow fixture:
`dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~ModOutsideTheRepositoryTests"`
→ 18 passed, 0 failed. The four new cases, each against an acceptance item:

- `ModsPackFolder_HoldsTheManifestUnchanged_TheContentFile_AndTheAssemblies` — the laid-out pack holds
  exactly `code/Harvest.dll`, `code/Tally.dll`, `data/harvest.json`, `pack.json`, and the manifest matches
  the modder's byte for byte.
- `PackTheBuildLaidOut_IsAcceptedByTheContentCheck` — `econ content validate <pack> --json` exits 0 with
  `"ok":true`, `"defsChecked":true`, `"id":"harvest"`.
- `PackFolder_AfterAContentFileIsRenamed_HoldsNoCopyUnderTheOldName` — builds, renames a content file,
  rebuilds; the pack holds only the new name.
- `ModWithAPackFolderAndNoManifest_FailsWithTheMessageNamingTheFileToWrite` — only `ECON0003`, and the
  message names `pack.json`.

**The stale-copy test is load-bearing.** With `<Delete Files="@(_EconomiconModPackStale)" />` commented out,
the rename case fails on exactly the stale file: expected `code\Renamed.dll, data\late.json, pack.json`, got
those plus `data\early.json`. Restored and re-run green.

**Looked at it by hand, not only through the tests.** Packed this checkout as `0.1.0-look` into a scratch
feed and built a mod project written by hand against it (scratch folder since removed):

- The pack came out as `code/Mod.dll`, `data/look.json`, `pack.json`, and `diff` of the manifest against the
  source said identical.
- `econ content validate <pack> --json` → `"ok":true`, `"defsChecked":true`, one pack read
  (`{"id":"look","version":"1.0.0","carriesCode":true}`), fingerprint `0xC6DFF101EB191270`.
- Renaming `data/look.json` to `data/late.json` and rebuilding left `code/Mod.dll`, `data/late.json`,
  `pack.json` — no stale copy.
- Moving `pack.json` aside gave `error ECON0003: Mod has a pack folder with no manifest in it. Write
  pack.json in '…/mod/pack/': …`.
- A first attempt wrote `"gameVersions": ">=0.1.0"` by hand and `econ` refused it with
  `malformed-game-versions` pointing at line 4, column 19 of `pack.json`. That is the manifest check doing
  its job on a hand-written file; it also confirms the copied manifest is the one being read.

### Decision: how a mod's pack folder is laid out (T7, 2026-12-22)

**Question:** where does a mod author its pack, where does the build put it, and where do the assemblies go?

**Options:**

- *(a) Author in `pack/` beside the project; mirror to `$(OutDir)pack/` with assemblies under `code/`.*
  The repo already authors a pack this way: `samples/SampleBasePack/SampleBasePack.csproj` includes
  `pack/**/*.json`, and `testmods/packs/testpack-mod-sorting-last/` keeps its assembly at
  `code/testpack.z-mod.dll`. So both halves of the convention are ones the engine's own content already
  uses, which means the loader goal meets nothing new. Measured: `econ content validate` on
  `testmods/packs/testpack-mod-sorting-last` reports only a `missing-dependency` fault and says nothing
  about the `code/*.dll`, so assemblies under `code/` do not disturb a pack read.
- *(b) Treat the pack as `Content` items the SDK already copies (`CopyToOutputDirectory`), with the
  assemblies landing in the output root as they do now.* Nothing new to write at all. But the pack would
  then be the output folder itself, mixed with `.deps.json`, `.pdb` and whatever else a build leaves, so
  "the pack" would be something the modder has to assemble by hand before installing, and a game loading
  the output folder would read build leftovers as pack files. It also gives no way to notice a renamed
  content file: `CopyToOutputDirectory` only ever adds.
- *(c) Produce an archive (`.zip`) instead of a folder.* What a modder eventually uploads, and
  `FolderPack`'s sibling already reads archives. But it is not what you iterate against — a game has to
  unpack it to load it, and a rebuild-and-reload loop through a zip is slower and harder to inspect. The
  goal asks for a folder `econ content validate` accepts; an archive step belongs to whatever publishes.

**Sources (opened this session):** `samples/SampleBasePack/SampleBasePack.csproj`;
`testmods/packs/testpack-mod-sorting-last/` and `testmods/packs/testpack-base-game/`;
`src/Economicon.Content/PackManifest.cs` and `FolderPack.cs` (the manifest is `pack.json`, and a folder's
name is only a fault label, never the pack's identity, so the layout is free to name the folder `pack`).
Measurements: the two `econ content validate --json` runs above, and the hand-built mod.

**Chosen:** (a). It is the convention the engine's own content already follows at both ends, it gives a
folder that is a pack and nothing else, and mirroring is what lets a rename be noticed at all.

### Decision: how the pack folder is kept in step with its source (T7, 2026-12-22)

**Question:** how does a rebuild make sure the pack no longer holds a file the modder renamed or deleted?

**Options:**

- *(a) Mirror: glob the destination, exclude what this build wants there, delete the rest, then copy with
  `SkipUnchangedFiles`.* Only the files that are actually stale are touched, so a pack of large art is not
  rewritten on every build. Measured: an MSBuild probe project confirmed that `Exclude` matches across path
  separators (a wanted set written with `/` against a `**/*` glob that yields `\` left the stale list
  empty), so a steady pack really does copy nothing.
- *(b) `RemoveDir` the pack folder and copy it whole each build.* Three lines and obviously correct. But
  every build rewrites every byte of the pack, which for a content mod of any size is the slowest thing in
  the build, and it churns a folder a running game may be watching.

**Sources:** the MSBuild probe above, run in this session, as the measurement.

**Chosen:** (a). Correctness here is cheap to prove with one test, and the test proves it: reverting the
`Delete` leaves exactly the renamed file behind.

**Why the manifest's own fields are left to the loader goal.** `questions.md` A1 settled this: the build
copies the modder's `pack.json` unchanged and never reads or writes a field in it, because
`m6-mod-loader` owns what those fields mean. The byte-for-byte compare in
`ModsPackFolder_HoldsTheManifestUnchanged_TheContentFile_AndTheAssemblies` is what holds the build to it —
if anything here ever started stamping a version or an ID into the manifest, that test fails.

**Notes for review:** this change added none. The eight the gate lists are T1's and T2's, already reasoned
about in their entries; the one at `Economicon.ModSdk.targets:121` is the same line as before, pushed down
by the new target.

**Follow-ups (not tasks):**

- The pack carries no `.deps.json`. Whether a game needs one to load a mod's assemblies, and whether it
  should be the build or the loader that provides it, is the loader goal's to answer (A1).
- `ECON0003`'s message prints the folder with mixed separators on Windows (`…\mod/pack/`), because the
  property is built with `/` so the same targets work on Linux and macOS. Readable, but a path-normalising
  helper would read better.

## 2026-12-22 — T8: Pack and upload on every push, and build the mod on all three systems

Every push now produces the four packages a modder installs and uploads them as the run's download, and the
three machine systems that build a mod from packages alone are held there by a test. Nothing is published to
any feed, and no workflow carries the command or the key that would publish one.

**Changed:** `.github/workflows/ci.yml` (a new `packages` job), `tests/Economicon.Quality.Tests/CiWorkflow.cs`
(new: the workflow-reading helper lifted out of `CiWorkflowTests`),
`tests/Economicon.Quality.Tests/CiWorkflowTests.cs` (two tests; its three private readers now call the helper),
`tests/Economicon.Quality.Tests/CiMachinesTests.cs` (one test).

**Evidence.** `scripts/check.ps1` GREEN in 190.0s (build 106.4s, fast tests 70.5s, guard scan 12.0s).
`dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~CiMachinesTests"`
→ 21 passed, 0 failed. The three new tests, each against an acceptance item, and each watched go red when the
thing it guards is reverted:

- `CheckWorkflow_PacksThePackagesOnEveryPush_AndUploadsThemAsADownload` — the `packages` job packs the
  solution, uploads the result, and treats an empty upload as an error. Red when `upload-artifact` is swapped
  for `download-artifact`, and red again when `if-no-files-found: error` is dropped.
- `Workflows_SendNoPackageToAnyFeed` — no workflow line outside a comment holds `nuget push`, `--api-key` or
  `NUGET_API_KEY`. Red, naming `ci.yml:200`, when a `dotnet nuget push … --api-key ${{ secrets.NUGET_API_KEY }}`
  step is added.
- `CiMachines_AndTheQualityJob_BuildAModOutsideTheRepositoryOnEverySystem` — the systems that run the quality
  half (where `ModOutsideTheRepositoryTests` lives) are exactly Windows, Linux and the Mac: Windows and Linux
  from the `quality` job's matrix, the Mac from the `check` machine that runs `All`. Red when the quality
  matrix is narrowed to Windows alone.

**What the job actually did,** not only what the tests say: run 51202986545 on this branch, job `packages`,
every step green including `Upload the packages` — and that step is set to fail on an empty folder, so a
green upload is a download with packages in it.

**Measured CI time (acceptance item 4).** The `packages` job ran **51 s** wall clock on `ubuntu-latest`
(00:03:51Z to 00:04:42Z), checkout and .NET setup included. It is a job of its own, so it runs beside the
others and adds **nothing to the run's wall clock**: the same run's `check` and `multi-peer` jobs are minutes
long (the two previous pushes on this branch ran 6m14s and 11m22s before being superseded). Locally, a pack
from a cold checkout — `artifacts/` and every `bin/Release` and `obj/Release` deleted first — took **27.3 s**
on the owner's PC and produced exactly `Economicon.Content`, `Economicon.Core`, `Economicon.ModSdk` and
`Economicon.Sim` at `0.1.0-alpha`. That cold run is why the job needs no build step before the pack: the pack
rebuilds `artifacts/Economicon.Analyzers.dll` itself.

**Why the job packs the solution and not a list of projects.** `dotnet pack Economicon.slnx` packs whatever
the solution marks packable, and `ShippedPackagesTests` already holds that set to exactly these four. A fifth
package added later ships without an edit here; one dropped by mistake is red in the gate, not silently
missing from the download.

**Why one machine and not the matrix.** A NuGet package carries the same build output whichever system packed
it, and the three systems already build and test those four projects in their own gates. Packing on three
would triple the job for three identical downloads.

**Why the Mac's third system is not a fourth machine in the quality job.** `macos-latest` joins a run only on
`main`, nightly, or when started by hand — this repo's existing CI layout, which the goal's acceptance item
names ("the place this repo's CI layout gives it"). On those runs the Mac's `check` job runs `tests: All`,
which includes the quality half, and `GateSolutionTests` keeps the quality test project inside the Mac's gate
solution filter. So the new test reads the two halves together rather than asserting a machine list.

**Notes for review:** this change added one, `.github/workflows/ci.yml : changed (CI)` — the new `packages`
job, which is this task's whole subject (goal.md, *Done when*: "CI packs them on every push and uploads
them"). The other eight the gate lists are T1's and T2's, already reasoned about in their entries.

**Follow-ups (not tasks):**

- `CiWorkflow.JobNamed` and `StepNamed` scan every workflow line per call; with 14 call sites that is a few
  milliseconds of re-reading. Caching the lines once per fixture would be tidier, not faster in any way that
  matters.
- The uploaded download expires on GitHub's default schedule. If the loader goal wants the packages to
  outlive a run, that is a retention setting and the owner's call, since it is the first step toward
  publishing.

## Adversary round 1 (2026-12-23, commit f42eaa79)

**Verdict: FIX FIRST.** Two findings, both real and both accepted as tasks (T9, T10).

**Finding 1 (bug, determinism) → T9.** A mod that names a simulation tier *and* sets
`GenerateAssemblyInfo=false` builds clean, carries no `[assembly: SimAssembly(...)]` stamp, and has every
determinism rule inert. `EconomiconModNeedsATier` only reads the project property; the stamp rides on an
`AssemblyAttribute` item, which the SDK materialises only when generated assembly info is on, and each
determinism rule reads the tier off the compilation. The adversary's two probe projects outside the repo,
identical but for that one line, gave `5 Error(s)` (including `ECON0100` twice and the banned-symbol error)
with the property on and `Build succeeded. 0 Warning(s) 0 Error(s)` with it off, with `SimAssembly` absent
from the built assembly. This defeats *Done when* 3 and 4 for a property a modder plausibly sets, and the mod
would drift in lockstep with nothing said at build time. A mechanism whose inputs cannot all be listed gets a
boundary (workflow doc), so the fix is an explicit error, not support for the combination.

**Finding 2 (untested) → T10.** The engine-wide banned list reaches a mod's build through one unguarded line
(`<AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" />`). The sim list is exercised by
`DateTime.Now`; the engine-wide one is not, and it is the only part of *Done when* 3 that reaches a tier P
mod. Deleting that line left `ModOutsideTheRepositoryTests`, `ShippedPackagesTests` and
`HouseStyleStaysOutOfAModsBuildTests` all green (57 passed): `ShippedPackagesTests` compares only the packaged
bytes of the list, and no fixture source uses a symbol from it. The rule does work today — a tier P probe
calling `GC.Collect()` and `Thread.Sleep(5)` gave `2 x error RS0030` with the engine's own wording — so this
is untested behavior a *Done when* item depends on, not a defect.

**The local full gate is red; CI is green.** `check.ps1 -Full` on this machine came back
`RED in 1,877.4s`, every failure a `System.TimeoutException` on a child process (`git add --all` stopped
after one minute, `dotnet build` after two) while the adversary's own probe builds ran beside it. The
adversary measured the same red at the merge-base `97c33a2c` (`RED in 1,599.1s`, 11 failures, the same
child-process timeouts), so it is pre-existing load flake on a busy PC and not this goal's. CI run
51205360553 on the branch head is `success` in 59m10s, which is the reference.

**Guardrails: clean.** All nine "Notes for review" lines have a reason in an entry above; no process file was
touched, no test removed, skipped or renamed to get green, no budget loosened.

**Follow-ups from round 1 (not tasks):**

- `HouseStyleStaysOutOfAModsBuildTests.EnginesOwnBuild_IsHeldToItsHouseStyle` asserts only that the property
  names appear in `quality/Economicon.props`, so `<TreatWarningsAsErrors>false</TreatWarningsAsErrors>` would
  still pass it. The engine's own build would go quiet; the existing quality tests would not.
- `CheckWorkflow_PacksThePackagesOnEveryPush_AndUploadsThemAsADownload` does not pin that the `packages` job
  carries no `if:`, so `if: github.ref == 'refs/heads/main'` would keep the test green while ending "every
  push".
- A modder can switch any rule off in their own project with `<NoWarn>ECON0100</NoWarn>` or
  `<NoWarn>RS0030</NoWarn>` — `NoWarn` beats the SDK's `WarningsAsErrors`. That is a deliberate act in the
  modder's own file, so the build is not the place to stop it; if "no unsafe mod ships" is to mean anything
  the loader needs its own check, which is `m6-mod-loader`'s.
- Naming an engine package directly alongside the SDK (`<PackageReference Include="Economicon.Core" />`)
  copies `Economicon.Core.dll` and two `Microsoft.Extensions.*` assemblies into the mod's output: the SDK's
  `ExcludeAssets="runtime"` covers only its own transitive path. *Done when* 7 holds for the supported shape,
  not this one. The loader will see the duplicate; a warning in the targets is the cheaper half.
- `RS0031` (a malformed banned-list entry) is only a warning in a mod build, so a corrupted shipped list
  would quietly stop banning.
- `_EconomiconModPackSource` and `_EconomiconModPackOut` are assigned unconditionally, so a modder cannot
  move the `pack/` folder without editing the targets.
- Child builds inherit the test host's environment, so an inherited `NUGET_PACKAGES` would shadow the
  fixture's `globalPackagesFolder`. Test hygiene; `RunningCommand.StartInfoFor` sets only
  `DOTNET_CLI_UI_LANGUAGE` and `MSBUILDDISABLENODEREUSE`.
- No `econ` verb reports an assembly's tier stamp; only the test helper `TierStamp` reads it. goal.md does
  not ask for one and the pack is visible through `econ content validate --json`.

## 2026-12-23 — T9: refuse a simulation mod that turns generated assembly info off

`<GenerateAssemblyInfo>false</GenerateAssemblyInfo>` in a mod that names tier L or A now fails the build with
`ECON0004`, before the compile, naming both properties: the one that was turned off and the one whose stamp
rode on it. Added `EconomiconModNeedsTheGeneratedAssemblyInfo` to `Economicon.ModSdk.targets` beside the
existing tier error. Two fixtures in `ModOutsideTheRepositoryTests`: `no-generated-info` (tier L, the property
off) and `screen-no-generated-info` (tier P, the property off); `ModProjectFile` grew a
`writesItsOwnAssemblyInfo` knob for the line.

**Evidence.** Red first: with the fixtures in and no error in the targets, `no-generated-info` built with exit
code 0 and no errors, so `SimulationModWritingItsOwnAssemblyInfo_FailsWithTheMessageNamingBothProperties`
failed on all three of its assertions — the defect the adversary reported, reproduced. Green after the target:
`ModOutsideTheRepositoryTests` 22 passed, `check.ps1` `GREEN in 57.7s`, no new "Notes for review" line.
`PresentationModWritingItsOwnAssemblyInfo_BuildsWithNoError` and
`ModsAssembly_CarriesTheTierItsProjectNames(PresentationNoGeneratedInfoProject, null)` hold the other side:
a tier P mod with the property off still builds and carries no stamp, which is what it carries by design.

**Looked at the message itself,** not only the assertion, by printing the build's error once from the test:
`NoGeneratedInfo names determinism tier L but has GenerateAssemblyInfo set to 'false'. The tier
EconomiconSimTier names is stamped on the assembly through the generated assembly info, and the engine reads
that stamp to know a mod is simulation code, so a mod the sim ticks cannot turn it off. Remove
GenerateAssemblyInfo (or set it to true) and write any assembly attributes of your own as AssemblyAttribute
items, or set EconomiconSimTier to P if the sim never ticks this project.` The print was removed again.

### Decision: refuse the combination, or write the stamp by a route that needs no generated assembly info (T9, 2026-12-23)
**Options:**
- *An error.* Three lines of targets, no build-time work, and the modder is told which property to put back
  and what else they can do instead. It refuses a combination that does build today, so a modder who had it
  working (with no stamp, which is the bug) has to change their project.
- *Write the stamp ourselves.* Write a small `.cs` into the intermediate folder and add it to `Compile`, the
  way the SDK's own `CoreGenerateAssemblyInfo` does, under a condition for the property being off. It
  supports the combination, but it writes a file on every build of every simulation mod, and a modder who
  turned the property off *because* they hand-write `[assembly: ...]` lines — the usual reason — and who
  wrote the tier stamp among them would then get a duplicate-attribute compile error from a file they cannot
  see. Nothing in the targets can tell a hand-written stamp from none.
**Sources:** `Microsoft.NET.GenerateAssemblyInfo.targets` in the installed SDK (10.0.405), opened in this
session: line 22 defaults `GenerateAssemblyInfo` to true, lines 57-60 run the `GenerateAssemblyInfo` target
(and through it `CoreGenerateAssemblyInfo`) only when the property is `true`, and line 199 is the
`WriteCodeFragment` that turns `@(AssemblyAttribute)` into the file. That is the whole of why the stamp
disappears, and it confirms the condition: the property is defaulted before any target runs, so anything but
`true` at execution time means no file is written.
**Chosen:** the error. The workflow doc's rule for a mechanism whose inputs cannot all be listed is a
boundary, not completeness, and this is that case: the targets cannot see what a modder's own assembly info
holds. It is also the cheaper direction to reverse — supporting the combination later only removes an error,
while taking back a silently injected stamp would break builds that had come to rely on it.

## 2026-12-23 — T10: guard the engine-wide banned list's arrival in a mod's build

`ModForcingACollectionOrSleeping_FailsWhateverTierItNames`: a tier P fixture (`collect`) calling
`GC.Collect()` and `Thread.Sleep(5)`, asserting two `RS0030` errors and that one names each call. Tier P
deliberately: the engine-wide list has to arrive with the SDK package itself rather than with a simulation
tier, and it is the only part of *Done when* 3 that reaches a mod that only draws.

**Evidence.** The test was proved against the line it guards: with
`<AdditionalFiles Include="...BannedSymbols.txt" />` deleted from `Economicon.ModSdk.targets` the build came
back clean and the test failed on all three assertions; with the line back, `ModOutsideTheRepositoryTests` 22
passed. `ShippedPackagesTests` and `HouseStyleStaysOutOfAModsBuildTests` 39 passed, `check.ps1`
`GREEN in 134.0s`, no new "Notes for review" line.

**Both tasks:** no new notes for review, no process file touched, no test removed, skipped or loosened.

## Adversary round 2 (2026-12-23, commit 885790e1)

**Verdict: SHIP.** No findings. Round 2 confirmed only round 1's two fixes, each by reverting it in the
adversary's own worktree and watching the new test fail.

- **T9 confirmed.** With `EconomiconModNeedsTheGeneratedAssemblyInfo` deleted from
  `Economicon.ModSdk.targets`, `ModOutsideTheRepositoryTests` went from 22 passed to `Failed: 1, Passed: 21`,
  the failure being `SimulationModWritingItsOwnAssemblyInfo_FailsWithTheMessageNamingBothProperties` on all
  three assertions (`Expected: not equal to 0 / But was: 0`, `Missing: < "ECON0004" >`) — the original
  symptom, so the test catches the defect itself and not a side effect. Two probes beyond the goal's own
  fixtures: tier **A** with the property off is refused with exactly `ECON0004` (the `or` branch is live),
  and every pre-existing tier L/A fixture still builds, so the target does not fire on the unset default.
- **T10 confirmed.** With the `<AdditionalFiles Include="...BannedSymbols.txt" />` line deleted,
  `ModForcingACollectionOrSleeping_FailsWhateverTierItNames` failed on all three assertions and
  `ModReadingTheWallClock_...` still passed (it rides the sim list) — the new test is now the only guard on
  that line.
- **Nothing new broken.** `f42eaa79..HEAD` touches only the targets file (+16, an additive target), the
  out-of-repo test file (+118, new fixtures and one added `TestCase`, nothing removed, skipped, renamed or
  loosened), `plan.json`, `progress.md` and `status.md`. Fast check `GREEN in 80.3s` in the adversary
  worktree, the same nine "Notes for review" lines round 1 cleared and no new one. Guardrails clean; the
  owner layer in `status.md` passes the style rules.

**The local full gate is red again, for the same reason, and it is not this goal's.** `check.ps1 -Full` on
this machine came back `RED in 1,032.5s`, all 24 failures the one shared `OneTimeSetUp` of the quality
fixture stopping on `System.TimeoutException : git add --all was stopped after 00:01:00`. Round 1 measured
the same red at merge-base `97c33a2c`. Run on its own, with nothing building beside it, the whole quality
project came back `Failed: 1, Passed: 399` — every one of the goal's 24 mod-SDK tests green, the single
failure `BaseBuildCacheTests.Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`,
again a child-process timeout, in a pre-existing CLI test this goal does not touch. CI on the branch head is
the reference.

**Follow-ups from round 2 (not tasks):**

- The T9 error keys on `GenerateAssemblyInfo` alone. A modder setting one of the SDK's other assembly-info
  properties is not covered, but none of those stops `CoreGenerateAssemblyInfo` writing the attribute, so no
  stamp is lost.
- The out-of-repo fixture now builds 13 mod projects in one `OneTimeSetUp`. Fine today; worth watching if
  more fixtures are added, since each is a real restore and build into a fresh temp folder.

## 2026-12-22 (orchestrator) — landed with the mod loader, the graphics driver goal and faster test runs

This branch carries `m6-mod-loader`, `m4-d3d12-frame-budget` and `ci-one-run-per-commit` to `main` in one run. Reasons
for the changes the guard scan lists:
- `ModOutsideTheRepositoryTests`: its manifest names its assembly, which the mod loader now requires (docs/formats/pack-code.md).
- `TestLibrary.One/Two`: an assembly version only, so no project names a package version of its own.
- `MeshSceneTests`: finish the renderer's own texel first; it was counted as a chunk of the mesh on a slow machine.
- `ci.yml`, `ci-machines.ps1`, `gate-cli.slnf`, `gate-rest.slnf` (owner, 2026-12-22): a branch is run in full on its pull
  request and not on every push; the CLI's tests have a machine of their own; restored packages are cached.
- `PublicApiGateTests` (renamed): the unchanged tree is checked once after every case, not once per case.
- `BaseBuildCacheTests`, `RepoCopyTests`, `PassBaselinesTests`: share one finished build or copy, and prove a build
  measures with one scenario instead of the whole suite: 1,374 s of tests before, about 190 s after, on the owner's PC.
