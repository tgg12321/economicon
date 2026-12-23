# The package modders build with

## For the owner
**What changed for you:**
- A mod builds from one package, with no engine source
- Code that would drift two players apart fails on the modder's PC
- Every build lays out a mod folder the game can load

**Before you merge:**

## Details

### What was built

One SDK package plus the three engine packages a mod compiles against (`Economicon.Core`, `Economicon.Sim`,
`Economicon.Content`), all at one version (`0.1.0-alpha`, declared once in `Directory.Build.props`) and under
`AGPL-3.0-only`. The SDK package carries the determinism analyzer and both banned-symbol lists taken from the
very files the engine builds with, and props/targets that: canonicalise the mod's one `EconomiconSimTier`
property, stamp `[assembly: SimAssembly(...)]` for a simulation mod, turn the determinism rules into errors,
refuse a simulation mod that names no tier, an unknown tier, or one that turns generated assembly info off,
keep every engine assembly out of the mod's output while the reference stays compile-only, and lay out a
`pack/` folder (the modder's own manifest, content, assemblies) that `econ content validate` accepts. The
engine's house style (warnings as errors, code style in build, documentation file, style and metrics
analyzers) does not travel. CI packs the packages on every push and uploads them as an artifact; nothing is
published.

**To see it working:**

- `dotnet pack Economicon.slnx -c Release` — the four packages appear under `artifacts/package/release`.
- `dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~ModOutsideTheRepository"`
  — builds 13 real mod projects in a temp folder outside the repository, from a local feed only.
- `dotnet run --project src/Economicon.Cli -- content validate <the pack folder> --json` — the laid-out pack.

### Adversary review

- **Round 1** (commit `f42eaa79`): FIX FIRST, two findings, both accepted as tasks. T9: a simulation mod with
  generated assembly info turned off built clean with no tier stamp and every determinism rule inert. T10:
  the engine-wide banned list arrived through one line nothing tested.
- **Round 2** (commit `885790e1`): **SHIP**, no findings. Both fixes confirmed by reverting each in the
  adversary's own worktree and watching only the new test fail, plus two probes the goal's fixtures did not
  cover (tier A with the property off is refused; the target never fires on the unset default).
- **Disagreements:** none. Every finding was accepted.

### Assumptions (questions.md)

- **A1 (T7):** who writes the pack's declaration file — the build copies the modder's own manifest unchanged
  and never reads or writes a manifest field, so no task waits on the mod-loader goal.

### Decisions (progress.md)

- **T1:** four packages, id = project name, one hand-set `0.1.0-alpha` in `Directory.Build.props` beside the
  licence, `IsPackable` derived from one list there; a tag-derived version waits on the publishing decision.
- **T2:** a second feed folder holding the resolved restore (eight packages, twenty lines), because the
  resolved list is the only one that cannot drift from what a mod really needs.
- **T2:** one packed feed and one built fixture set for the whole test fixture, not one per test.
- **T5:** require the one tier property of every mod, `P` included, so a mod the sim ticks can never build
  unstamped.
- **T6:** `ExcludeAssets="runtime"` on the SDK reference with `CopyLocalLockFileAssemblies=true` beside it, so
  the clean output folder is proved rather than an accident of an SDK default.
- **T7:** mirror the mod's content folder into `pack/`, the convention the engine's own content follows.
- **T7:** the pack target deletes what no longer has a source, so a renamed content file leaves no stale copy.
- **T9:** refuse `GenerateAssemblyInfo=false` in a simulation mod with an error, rather than injecting the
  stamp ourselves: the targets cannot tell a hand-written stamp from none, and an error is the cheaper
  direction to reverse.

### Notes for review (not failures), with their reasons

- `Directory.Build.props:14,17` (package version) — introducing a version is T1's whole point, and it lives in
  one file so the coming rename stays mechanical.
- `Economicon.ModSdk.csproj:9` (`NoWarn NU5128`) — that warning fires on exactly what a build-only package is:
  a dependency group with no assembly of its own.
- `Economicon.ModSdk.csproj:37,38` (the two banned-symbol list files) — packing the engine's own list files is
  the task; the guard flags them because their text names a banned-symbols file.
- `Economicon.ModSdk.targets:137` — a comment naming `TreatWarningsAsErrors` to say why the package does not
  export it. The line changes nothing.
- `.github/macos-gate.slnf` (CI) — the filter must list every non-GPU project, which a gate test asserts.
- `.github/workflows/ci.yml` (CI) — the new `packages` job, which is a *Done when* item.
- `Directory.Build.props` (build settings) — where the packaging properties were decided to live.
- One test renamed: `ModSdkPackage_CarriesNoAssemblyOfItsOwn` became
  `ModSdkPackage_CarriesTheRulesAModIsHeldTo_AndNoAssemblyOfItsOwn`, because the package now has contents and
  the empty-list assertion became the list of the three files it must carry.

No test was removed, skipped or loosened, no budget changed, no analyzer suppressed, no process file touched.

### Parked questions

None. Nothing in this goal was a creative choice or a guardrail.

### Follow-ups (not tasks)

- The uploaded packages expire on GitHub's default artifact schedule; longer retention is the first step
  toward publishing and so the owner's call.
- A modder can switch any rule off in their own project with `NoWarn`. That is a deliberate act in their own
  file; if "no unsafe mod ships" is to mean anything, the loader goal needs its own check.
- Naming an engine package directly beside the SDK copies that engine assembly into the mod's output; the
  supported shape (the SDK alone) does not. A warning in the targets is the cheaper half.
- A malformed shipped banned-list entry (`RS0031`) is only a warning in a mod build, so a corrupted list would
  quietly stop banning.
- The pack folder's source and destination are fixed, so a modder cannot move it without editing the targets.
- Two assertions are weaker than they look: the house-style test only checks that property names appear in the
  engine's settings file, and the CI test does not pin that the packaging job carries no branch condition.
- No `econ` verb reports an assembly's tier stamp; only a test helper reads it.
- The out-of-repo fixture now builds 13 mod projects in one setup; worth watching if more are added.
- A mod's own third-party package reference is not in the fixture, so nothing proves such a package's assembly
  reaches the output.
- `ECON0004` is a build-time boundary only: a mod shipped prebuilt with no stamp still loads as presentation
  code, which the mod-loader goal must catch.

### Checks

- `pwsh -NoProfile -File scripts/check.ps1` (adversary worktree, commit `885790e1`): **GREEN in 80.3s**.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on this PC: **RED in 1,032.5s**, all 24 failures the one
  shared fixture setup stopping on `git add --all was stopped after 00:01:00`. Round 1 measured the same red
  at merge-base `97c33a2c`, so it is pre-existing child-process timeout flake on a busy PC. Run on its own,
  the whole quality project came back `Failed: 1, Passed: 399` — every mod-SDK test green, the one failure
  another child-process timeout in a pre-existing CLI test this goal does not touch.
- CI on the branch head (`00f02f94`): **success**, all 14 jobs, the packaging job among them.
