# The build proves its own guarantees: tier stamp, banned-call tests, declared public API, NativeAOT job

## For the owner

**What changed for you:**
- Code that could make games differ between machines now fails to build
- Any change to what games and mods can use is flagged before it goes in
- GitHub builds and checks the version games will ship as, on every change

**Before you merge:**
- Nothing; already merged.

**Status: ready to merge.** All eight *Done when* items are met, the full gate is green and CI is green.
The fourth adversary round found no bug and no unmet item; its one open point, the `ECON0001` build error in
`quality/Economicon.props`, was ratified by the owner on 2026-12-05 (Q7). In the same reply he confirmed that
AOT and trim analysis is a build error for games and C# mods too (Q6), and accepted the analyzer's type-level
gap for now, to be closed at M6 with the SDK's package compatibility check (untested).

## What was built

- **Tier stamp.** Every assembly built with `<EconomiconSimTier>` carries `[assembly: SimAssembly(SimTier.L)]`
  (or `A`), generated in `quality/Economicon.props`. `SimTier` and `SimAssemblyAttribute` are new public API
  of `Economicon.Core`. An unknown tier fails the compile; a tier on a project without `Economicon.Core`
  fails with `ECON0001`.
- **`econ info --json`.** One compact JSON line (engine, contract version, each engine assembly with its
  tier), written with source-generated `System.Text.Json`. An unknown verb or argument exits 2.
- **Build tests** (`tests/Economicon.Quality.Tests`, slow tier): real projects built under the repo's real
  settings prove the two banned-symbol lists, the stamp, the unknown tier and ECON0001; the real `check.ps1`
  run on a scratch copy of the repo proves an added, removed or changed public member turns the gate red;
  the built `econ` is started as a process.
- **Declared public API.** `Economicon.Core` is checked by `Microsoft.CodeAnalysis.PublicApiAnalyzers`
  against `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` (your amendment; the hand-written lister,
  its golden file and the Verify reference built in T6 to T22 are gone).
- **NativeAOT job in CI**: publishes `econ` for linux-x64, runs `info --json` on it and on the JIT build, and
  fails unless the two outputs are byte-identical.

**See it working** (goal.md, *How the owner will check it*):

1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- info --json` prints
   `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`.
3. Add a public constant to `EngineInfo`, run `pwsh scripts/check.ps1`: red with `RS0016` naming it. Revert.
4. Add `var now = DateTime.Now;` to a method in `Economicon.Core` and build: `RS0030`. Revert.
5. This pull request's checks: three OS jobs and `native-aot`. The run on the last code commit (`5345db7`)
   is green: https://github.com/tgg12321/economicon/actions/runs/47585699306

**Numbers.** Fast gate on your PC, warm: 3.2 to 3.5 s (budget 6 s); cold compiler server: about 6 s (Q5,
which you answered). `tests (all)` in `check.ps1 -Full` on your PC: 18.0 s, of which the fast tier is about
2 s and the build-running tests the rest (budget 90 s). Hosted runners, `tests (all)` (Q4's answer asks for these): before T12 45.7 to
169.7 s; after T12 ubuntu 45.2 to 71.1 s, Windows 50.4 to 99.4 s, macOS 53.5 to 101.2 s; after T26, run
`47582980090`: ubuntu 37.3 s, Windows 50.8 s, macOS 51.8 s. The same commit swings by tens of seconds
between runs.

## Adversary

Four rounds, all FIX FIRST. Rounds 1 and 2 led to T11 to T14 and Q3 to Q5. Round 3 (at `993fa82`) found two
untested behaviours, both closed since: bare `econ` has a test (T27), and `IsAotCompatible` is set for every
project in `quality/Economicon.props` and held by the guard scan (Q6, done on `main` as `bcbd4a6`). Round 4
re-tried both mutations and each now turns the gate red.

**Final verdict (round 4, at `5345db7`): FIX FIRST**, with no bug found and every *Done when* item
re-verified as met, `tradegame-game` and CI included. Its three findings, all agreed:

1. **This summary was stale** (written before T27 and Q6's answer). Fixed: this is the rewrite.
2. **ECON0001 is outside the grant's wording.** goal.md grants `quality/Economicon.props` for the stamp and
   the analyzer wiring; the `EconomiconSimTierNeedsCore` target (9 of the 19 added lines) is a new build
   error in a file every game repo imports, built on Q3's delegated answer. The adversary probed it and
   found it correct on every reference shape. Ratify or revert: **Q7**.
3. **`Economicon.Core.csproj:4` keeps a redundant `<IsAotCompatible>` line** that was removed from `econ`'s
   project. Not changed: a follow-up below.

Disagreements: none outright. One finding was only partly agreed: round 1 said the 90 s slow-tier budget
does not hold on hosted runners; goal.md names no machine for it, so it went to Q4 (answered: your PC).

Risks it raised and could not settle:
- **The analyzer sees less than the lister it replaced.** A type is one bare line in `PublicAPI.*.txt`, so
  removing `sealed`, changing a base type, an interface list or a generic constraint, and most attribute
  changes do not fail the build. *Done when* 4 says "a public type or member ... changed"; added, removed and
  changed members and added types are proven, those type-level changes are not. Your amendment chose the
  analyzer; this is what the swap cost.
- **AOT and trim analysis is now a build error for every game and C# mod** built with the engine's settings
  (Q6's delegated answer): a mod using reflection-based serialization will not compile.
- It did not publish with NativeAOT itself (no C++ toolchain on this PC; T3 and T8 record `--warnaserror` in
  the publish's `econ.ilc.rsp`, and the `native-aot` job is green); three slow-tier runs are too few to rule
  out a flake where `DotnetBuildTests` kills a process tree while other fixtures share the compiler server;
  the public API check and ECON0001 against a package-referenced `Economicon.Core` rest on T13's one
  measurement.

## Questions

**Still open**
- **Q7** Ratify the ECON0001 target in `quality/Economicon.props`, or revert it before the merge?
  Recommended: ratify (it only adds a check; without it the same mistake fails with CS0246 pointing at a
  generated file). Reverting also deletes T13's fixture test. If ratified, goal.md's grant line is yours to
  amend.

**Answered by the orchestrating Claude session under your delegation, not by you** (reverse any of them)
- **Q1** Verify 33.8.0 fails builds without a sponsorship declaration: pinned `Verify.NUnit` 32.0.1 in
  `quality/Packages.props` on `main`. Moot now that Verify is unused; the pin is still there for you to
  confirm or remove.
- **Q3** May `quality/Economicon.props` gain the ECON0001 target: yes (T13), lines added only.
- **Q4** Does the 90 s slow-tier budget hold on hosted runners: no, it is your PC, like the 6 s. Consequence:
  nothing limits how long the CI job takes.
- **Q6** Where `IsAotCompatible` is switched on: in `quality/Economicon.props` for every project, committed
  to `main` as `bcbd4a6` and merged here; the guard scan holds the line. `econ`'s own line was removed.
- **T27** was added by that session from round 3's finding 1.

**Answered by you:** **Q5** the 6 s is the warm loop.

## Assumptions (each can be reversed)

- **A1** How the gate is proven red on an API change: a slow-tier test runs the real `check.ps1` on a scratch
  copy of the repo.
- **A2** Proof for `tradegame-game`, CI and the 6 s: the goal's commands run and recorded in progress.md, no
  test reaching outside the repo.
- **A3** Tier type: a public enum `SimTier { L, A }`, emitted as a literal so an unknown tier fails to compile.
- **A4** JSON shape: one compact line, camelCase, `assemblies` an ordered array of `{name, tier}`, `null` for
  no tier.
- **A5** `econ info` with an unknown argument exits 2 with usage on stderr; bare `econ` still prints the info
  text and exits 0.
- **A6** NativeAOT is switched on by `-p:PublishAot=true` on the publish command, not in the project; proven
  on Linux x64 only.
- **A7** Build tests live in a new `tests/Economicon.Quality.Tests` and build under git-ignored
  `tmp/quality-tests/`.
- **A8** The slow tier needs `perl` on Linux and macOS (process-group kill of a timed-out build) and `pwsh`.
- **A10** The gate test adds a constant to `EngineInfo` and removes or changes `SimTier.A` (the only public
  member no compiled code uses), running the gate with each change and again after reverting it.
- **A11** The process test lives in `Economicon.Quality.Tests` and starts `dotnet econ.dll`, not the launcher.
- **A12** The engine's own build error carries the code `ECON0001`.
- **A22** All of `Economicon.Core`'s public API is declared in `PublicAPI.Unshipped.txt`; the shipped file
  holds only `#nullable enable`. When lines move at a release is not decided.
- **History only (the code was removed by T26):** A9 (build settings Verify changed in a test project) and
  A13 to A21 (how the hand-written lister wrote constraints, nullable annotations, tuple names, re-listed
  interfaces, function pointers and by-reference members).

## Decision records (progress.md)

- **T1** Tier stamp: an `<AssemblyAttribute>` item in `quality/Economicon.props` with an enum literal; the
  SDK's documented path, and the compiler checks the tier.
- **T2** JSON without reflection: source-generated `System.Text.Json` (`EconJsonContext`).
- **T2** Finding engine assemblies under trimming: each is named through a type it defines.
- **T2** `econ` gets its own test project, `tests/Economicon.Cli.Tests`, calling `Program.Run` in-process.
- **T3** NativeAOT on the publish command line; the existing `TreatWarningsAsErrors` reaches ILCompiler as
  `--warnaserror`.
- **T4** How a test builds a project: generated under `tmp/`, referencing the built `Economicon.Core.dll`,
  errors read from console output, every build under a timeout and stopped with its children.
- **T4** Build tests live in `tests/Economicon.Quality.Tests`.
- **T8** The NativeAOT job runs on `ubuntu-latest`.
- **T7** The scratch repo copy: the files `git ls-files` lists, then `git init` and one commit, in the OS
  temp folder.
- **T7, reversed in part by T12** Build servers for the tests' builds: no reused MSBuild node; the compiler
  server is shared (T12), which halved the slow tier.
- **T11** The process test starts `dotnet econ.dll` from `Economicon.Quality.Tests` through a
  `ProjectReference`.
- **T12** A shorter timeout, a shared repo copy and a copy per gate case were measured and not taken.
- **T13** ECON0001: a target after `ResolveAssemblyReferences` that looks for `Economicon.Core` in
  `@(ReferencePath)`.
- **T26** The public API analyzer is a `PrivateAssets="all"` package reference in `Economicon.Core.csproj`;
  `PublicApiGateTests` fails if it is removed.
- **Superseded by T26 (mechanism deleted):** T6 (list the API by reflection), T14 (fixture attribute), T15
  (mutation sweep script), T16 to T22 (how the lister read and wrote each construct).

## Owner-controlled files changed under the goal's grant

- `quality/Economicon.props` (+19 lines, none changed or removed): the `AssemblyAttribute` item that stamps
  `[SimAssembly]`, and the `EconomiconSimTierNeedsCore` target (ECON0001; beyond the grant's wording, allowed
  by Q3's delegated answer).
- `.github/workflows/ci.yml` (+25 lines, none changed): the `native-aot` job.
- `src/Economicon.Core/PublicAPI.Shipped.txt` (new): `#nullable enable`.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` (new): the nine public symbols of `Economicon.Core`.
- `tests/**/*.verified.txt`: a golden file was added in T6 and deleted in T26; none remains.

The amendments to goal.md, the design doc, `.claude/rules/tests.md`, the workflow doc, the Verify pin in
`quality/Packages.props` and the `IsAotCompatible` line in `quality/Economicon.props` (with its guard-scan
rule) were made on `main` and merged in; this goal did not edit them.

## Follow-ups (none is a task)

**For you to decide**
- CI has no time limit: no `timeout-minutes` in `ci.yml`, and `check.ps1 -Full` runs the slow tier with no
  hang timeout (Q4's answer).
- `src/Economicon.Core/Economicon.Core.csproj:4` still sets `<IsAotCompatible>true</IsAotCompatible>`,
  redundant now that the shared settings do; the guard scan reads removing it as a change to analysis
  settings.
- Type-level API changes the analyzer does not see (`sealed`, base type, interfaces, constraints,
  attributes): accept, or add a check for them in a later goal.
- `quality/Packages.props` still pins `Verify.NUnit` 32.0.1; nothing references it.
- `actions/checkout@v4` and `actions/setup-dotnet@v4` print a Node.js 20 deprecation notice on every job.
- When lines move from `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt` (A22): a first-release decision.
- The analyzer's other rules (RS0022, RS0026, RS0027, RS0041, the file-format rules) are build errors in
  `Economicon.Core` too; none fires today.
- `tradegame-game` is checked by hand; a CI job could repeat it on every push. Its `Directory.Packages.props`
  takes package versions from the sibling `economicon` checkout, not from `$(EngineRoot)`.
- A copy per gate case would cut the slow tier on your PC by about half (25.0 to 12.3 s, measured before
  T26), at some risk on a busy runner (T12).

**Engine and tests**
- `EngineDescription.OfThisBuild` lists the engine assemblies by hand; a third one costs four one-line edits
  and nothing fails if it is forgotten.
- The JSON line ends with the platform's newline: byte-identical on one runner, not across OSes (M1).
- NativeAOT is proven on Linux x64 only; a trim warning inside a future package dependency is not measured.
- `PublicApiGateTests`' removed-member case depends on `SimTier.A` being unused; the first tier A assembly
  breaks it.
- The unknown-tier error and ECON0001 point at a generated file and at `quality\Economicon.props`, not at
  the project file.
- A project that reaches `Economicon.Core` only through another assembly's plain `<Reference>` still gets
  ECON0001; untested.
- No test requires `[Category("Slow")]` on a build-running test (the 1 s limit on fast tests guards it); no
  test starts the `econ` launcher.
- If the scratch copy fails to be made, NUnit also reports a `NullReferenceException` from its cleanup; a
  timed-out gate run leaves its change in the copy for later cases (not re-checked after T26).
- `DotnetBuildTests` names its timeout test after `DotnetBuild` though the code is in `Command`; a rename
  reads as a removed test to the guard scan.
- Unmeasured: the shared compiler server on macOS, and it holding a file when a scratch folder is deleted on
  Windows.
- questions.md Q1, A9 and A13 to A21 describe deleted code; they are history.

**On this PC**
- Git-ignored scratch left in the worktree under `tmp/` (`t3-aot`, `t4-linux`, `t8-aot`, `t11-linux`, `t12`,
  `t15` to `t22`, an empty `quality-tests/`), and probe folders named `econ-t16-probe` to `econ-t22-probe`
  and similar in `%TEMP%`.

**Workflow notes from the first autopilot run**
- The goal grew from 9 planned tasks to 27 numbered ones, 14 of them about the hand-written API lister that
  you then replaced with the analyzer (T23 to T25 dropped, T26 and T27 added); the *Keep the goal the size it was approved at*
  and *Build or adopt* rules came from this.
- The guard hook reads shell text for paths: it refused commands whose prose, here-strings or `jq` filters
  looked like paths, a copy to `/tmp`, and any `Directory.Build.props` under `tmp/`.
- An agent cannot cancel or re-run a CI run or read a running job's log; the macOS hang in T4 cost about 25
  minutes without data.
- T17 took five review runs, about half a million tokens.

## Check

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `5345db7`:
`[ok] build 0.9s`, `[ok] tests (all) 18.0s`, `[ok] guard scan 1.0s`, `GREEN in 19.9s`.
