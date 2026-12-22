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
