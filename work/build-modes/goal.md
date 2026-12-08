# Every program on the engine builds and runs the way it ships: optimised engine, no compile stalls

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-06 by Claude from the owner's approval that day of three researched recommendations
  ("Approved for all your recommendations"); the research is summarised under *Decisions already made*
- **Repo:** economicon

## For the owner
**Name:** Games use the fast engine, no stutters
**Summary:** Two hidden problems hit every game built on the engine: a game's release build quietly got the slow, unoptimised engine, and a fresh run could stutter while code compiled. This fixes both for every game, and measures the build games will ship as.
**You'll get:**
- A game's release build always gets the fast engine
- No compile stutters in development runs
- Speed numbers for the build games will ship as, checked on every change

## Why
Two findings from `work/m0-diagnostics/summary.md` affect every game built on the engine, not only `econ`:
1. A game built in Release through its own solution gets the engine's **Debug** build. MSBuild strips the
   configuration from a project reference that is not in the solution being built (`AssignProjectConfiguration`,
   `ShouldUnsetParentConfigurationAndPlatform`; https://github.com/dotnet/sdk/issues/25973). Every frame or tick
   number a game measures today is measured on an unoptimised engine.
2. A fresh .NET process stalls a tick for 6 to 8 ms while the runtime swaps a long-running loop to optimised
   code (on-stack replacement is synchronous: https://github.com/dotnet/runtime/blob/main/docs/design/features/OnStackReplacement.md).
   Only `econ` and the benchmark carry the setting that avoids it; a game does not.
The owner chose the established practice: games ship as NativeAOT (no compiling while a player plays), and
development runs get JIT settings from the shared build settings every game imports.

## Done when
- [ ] **Optimised engine in a Release game.** A slow-tier test builds a fixture game outside the engine's
      solution (its own `.slnx`, referencing `Economicon.Core` by path the way `tradegame-game` does) with
      `-c Release` through that solution, and fails unless the `Economicon.Core.dll` it compiled against and
      copied is an optimised build (its `DebuggableAttribute` does not disable the JIT optimiser). The same
      test passes the engine location in from outside (`-p:EngineRoot=...`), as engine goals do with
      `tradegame-game`, and holds there too. The test fails on `main` before the fix (recorded in progress.md).
- [ ] `../tradegame-game` built with `dotnet build -c Release` through its `.slnx`, against this worktree,
      gets a Release `Economicon.Core` (the build output line or the dll's attribute, recorded), with no file
      in that repo changed.
- [ ] **No compile stalls in development runs, for every program.** The JIT setting that keeps a tick from
      stalling is set once in `quality/Economicon.props` for every executable built with the engine's settings,
      and the per-project copies in `Economicon.Cli` and `Economicon.Benchmarks` are gone. A slow-tier test
      shows a fixture executable built with the engine's settings carries it (its `runtimeconfig.json`). The
      decision record compares at least `TieredCompilation=false` against `TieredCompilationQuickJitForLoops=false`
      on the `diag-load` benchmark in a new process: worst tick, median, and start-up time.
- [ ] **NativeAOT is measured as the shipping path.** The `diag-load` benchmark published with NativeAOT runs
      on the owner's PC: three runs, each a new process, with median, 99th percentile, maximum and bytes
      allocated, beside three JIT runs with the chosen setting, all in progress.md. The NativeAOT maximum is
      under the `diag-load` budget (2 ms) and allocation is zero. If the NativeAOT median is more than 10 %
      slower than the JIT median, that is parked as a question with the numbers, not hidden.
- [ ] CI's NativeAOT job also publishes and runs the `diag-load` benchmark as a NativeAOT binary and fails if
      it exits non-zero. It asserts no time (shared runners are noisy); the exit code covers zero allocation
      and a crash.
- [ ] `pwsh scripts/check.ps1 -Full` is green here; `tradegame-game`'s full gate is green against this
      worktree with no file in that repo changed; CI on the goal branch is green (three OS jobs and NativeAOT).

## Scope
**In:** the shared-settings fix for the configuration a referenced engine builds in; the shared JIT setting
for development runs; the two slow-tier tests; the NativeAOT benchmark measurement and its CI step; decision
records for each.
**Out:** shipping NativeAOT builds of a game (no game build exists yet); distributing the engine as NuGet
packages (later, when the game releases on its own schedule); ReadyToRun (rejected: MonoGame's packaging
guide reports micro-stutter, and its code is re-compiled at run time:
https://docs.monogame.net/articles/getting_started/packaging_games.html,
https://learn.microsoft.com/en-us/dotnet/core/deploying/ready-to-run); the diagnostics cost model (M1,
`m1-jobs`); any change in `tradegame-game`.

## Decisions already made
- **Games ship as NativeAOT; development runs use the JIT with shared settings** (owner, 2026-12-06; design §9,
  *Shipping compilation*).
- **The fix for the Debug engine lives in the engine's shared settings, not in each game's solution.** The
  research ranked listing the engine projects in the game's `.slnx` first, but a solution cannot follow
  `EngineRoot`, which engine goals use to build the game against a worktree; the shared setting covers every
  game and every `EngineRoot`. Agents confirm the setting with the tests above and may choose another
  mechanism if the evidence shows a better one, recorded.
- Implementation choices are researched (workflow doc, *Decide with evidence*).

## Approach
Write the failing fixture tests first (they show the Debug engine and the missing setting today), then the
smallest change to `quality/Economicon.props` that makes them pass, then the measurements.

## Performance
- `diag-load` budget unchanged (median 200 µs, 99th percentile 400 µs, maximum 2 ms, 0 bytes), now also for
  the NativeAOT binary.
- Developer loop: the slow tier may grow by at most 60 s on the owner's PC for the two fixture builds.

## Moddability
No new API. A C# mod built with the engine's settings gets the same optimised engine and the same settings.

## Agents decide / owner decides
**Agents decide:** the exact property and where in `quality/Economicon.props`; which JIT setting, from the
measurements; fixture layout; how the CI step is written.
**Owner decides (park in questions.md):** any change to a budget; any package; anything that weakens a check;
the NativeAOT median being more than 10 % slower than the JIT.

## Owner files this goal may change
- `quality/Economicon.props`: add the setting that keeps a referenced engine in the parent's configuration, and the development JIT setting for executables
- `.github/workflows/ci.yml`: add the NativeAOT `diag-load` benchmark step to the `native-aot` job

## Risks and unknowns
- The configuration property is barely documented; the tests are what prove it, under both a solution build
  and a project build.
- A setting in shared props also reaches the engine's own test projects; check the gate's times.
- NativeAOT needs the C++ toolchain on the owner's PC; earlier goals published NativeAOT only in CI. If it is
  missing, say so in questions.md and measure in a CI job's output instead, clearly labelled as a shared runner.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. progress.md: the JIT and NativeAOT benchmark numbers side by side, and the decision records.
3. GitHub Actions on the goal branch: all jobs green, the NativeAOT benchmark step among them.
