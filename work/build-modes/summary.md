# build-modes - summary for the owner

## For the owner
**What changed for you:**
- Your games' release builds now always get the fast, optimised engine
- No more start-up stutters from code compiling while the game runs
- The version games will ship as is measured and checked on every change
**Before you merge:**
- Nothing; already merged.

**Every program on the engine builds and runs the way it ships: optimised engine, no compile stalls.**
Branch `goal/build-modes`, 9 tasks, all passing. Adversary round 1: **SHIP, no findings.**

## What was built

Two one-line settings in `quality/Economicon.props`, each with the research behind it in a comment, plus the
tests and measurements that prove them:

1. **A Release game now gets a Release engine.** A game's solution holds the game's projects, so the engine
   arrives as a `ProjectReference` that solution does not list - and MSBuild strips `Configuration` from such
   a reference, so the engine built in its own default (Debug) however the game was built. Every frame and
   tick number any game measured before this was measured on an unoptimised engine.
   `ShouldUnsetParentConfigurationAndPlatform=false` in the shared props fixes it for every game and every
   `EngineRoot`, which a solution-level fix could not.
2. **No compile stalls in development runs, for every program.** `TieredCompilation=false` is now set once in
   the shared props instead of in two projects that remembered to, so a game, a mod and the engine's own tools
   all get it. On the `diag-load` benchmark it takes the worst tick from 572-688 µs to 97-147 µs and the 99th
   percentile from 138-141 µs to 62-63 µs, for about 15 ms of process start-up paid once.
3. **NativeAOT is now measured as the shipping path, native Windows**, and CI's `native-aot` job publishes and
   runs the `diag-load` benchmark as a native binary on every push, failing on a crash or an allocated byte.

17 new tests across four classes, 364 in the full tier. The gate's growth is two to four seconds depending on
the session, against an allowance of 60.

## How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full          # the whole thing, green

# a Release game outside the engine's solution gets an optimised engine (both ways of locating the engine)
dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~GameOutsideTheSolutionTests"

# every program built with the engine's settings carries the JIT setting
dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~DevelopmentJitSettingTests"

# the real game repo, against this worktree (nothing in it is changed)
$env:EngineRoot = "C:/Users/Trenton/source/repos/economicon--build-modes/"   # trailing slash matters
cd ../tradegame-game; dotnet build TradeGame.Game.slnx -c Release -t:Rebuild
# then: src/Game/bin/Release/net10.0/tradegame.runtimeconfig.json carries "System.Runtime.TieredCompilation": false
#       and the Economicon.Core.dll beside the game is the engine's Release build

# the benchmark, the way CI runs the native binary (exit code = crash or an allocated byte, never a time)
dotnet run -c Release --project benchmarks/Economicon.Benchmarks -- --allocation-only
```

CI on the branch: <https://github.com/tgg12321/economicon/actions/runs/47773989940> - four jobs green
(`check` on windows, ubuntu and macos; `native-aot` with its new benchmark step).

## Adversary verdict

**SHIP, no findings**, after one round. It worked in its own detached worktree at `7f7c062` and reproduced the
work rather than reading it: it deleted each of the two props lines in turn and watched the matching tests go
red, mutated both of T9's tests, re-built the real game repo and md5'd the dll it copied, read the CI log of
the NativeAOT step, re-checked every source the decision records cite against the SDK on this machine, and
tried three game layouts this goal never did - the engine reached transitively through a project the game's
solution *does* list, `dotnet publish` instead of `dotnet build`, and an x64 platform - all of which got an
optimised engine. Its own full gate: `GREEN in 32.7s`. **No disagreements**: nothing was recorded against it.
The three risks it raised are follow-ups below.

## Assumptions made (reverse any of these)

- **A1 - which program is "the `diag-load` benchmark"?** Chose `benchmarks/Economicon.Benchmarks` over
  `econ bench engine`, because it prints exactly the four numbers asked for and needs nothing stored about the
  machine it runs on (`econ bench` would exit 1 on a CI runner for a missing baseline, and judges the time,
  which outcome 5 forbids).
- **A2 - how can CI's exit code cover a crash and an allocated byte but not a time?** The program gained one
  flag, `--allocation-only`, used by the CI step alone; the default run still judges the full budget, so
  nothing existing was loosened.
- **A3 - how does the fixture game find the engine?** Its own props default the engine root to this worktree,
  written in when the fixture is created, and the test's second case overrides it with `-p:EngineRoot=`. The
  literal walk-up `../tradegame-game` uses would have found the sibling `economicon` checkout instead of this
  worktree and proved nothing about the branch.
- **A4 - is `TieredPGO=true` removed now that it is inert wherever tiering is off?** No: left where it is in
  `Economicon.Cli` and `Economicon.Benchmarks`, with the interaction written down instead. `TieredPGO` was out
  of T5's scope, the property is not wrong (only without effect in a program that also disables tiering), and
  removing it is a two-line follow-up no *Done when* item needs.

## Decision records in progress.md

- **T1 - which program is published AOT and how** (`benchmarks/Economicon.Benchmarks`, `dotnet publish ... -p:PublishAot=true`): two candidates weighed against what outcomes 4 and 5 each need.
- **T1 - the NativeAOT toolchain on this PC**: no Windows C++ toolchain, so no `win-x64` AOT binary; proven in the official `-aot` container, then settled by the owner as Q1 below.
- **T2 - where the fixture game builds the engine**: a `RepoCopy` outside the worktree, so a fixture build never writes into `src/Economicon.Core/obj` beside a running gate.
- **T3 - how a project reference outside the solution keeps the parent's configuration**: `ShouldUnsetParentConfigurationAndPlatform=false` in the shared props, over `SetConfiguration` metadata and listing the engine in the game's `.slnx` - the only mechanism that follows `EngineRoot` and covers every game. It also stops `Platform` being removed.
- **T4 - which JIT setting keeps a tick from stalling**: `TieredCompilation=false`, over `TieredCompilationQuickJitForLoops=false` and over neither; 40 runs across four variants, with the start-up and gate cost listed and accepted. The runtime-config docs page states the `QuickJitForLoops` default wrongly for .NET 7+, which is why the setting is written down explicitly.
- **T5 - unconditional in the props**: `Directory.Build.props` is evaluated before a project's own `PropertyGroup`, so `$(OutputType)` cannot be read there; the setting reaches every project and only one that generates a `runtimeconfig.json` carries it out.
- **T6 - the benchmark was measuring its own first `Stopwatch` call**: 40 B, under NativeAOT only, because under AOT first use allocates. One warm-up call fixes it; the JIT build never charged those bytes, which is why no existing test saw it.
- **T9 - how a scratch folder survives being held for a moment**: a bounded poll that still throws, MSBuild's own shape for the same failure, with `SpinWait.SpinUntil` because `Thread.Sleep` is banned repo-wide. Measured: 85 real delete attempts in the second, not a busy spin.
- **T9 - how long to wait**: 1 s, a negative result worth recording - this PC did not reproduce the race in 20 of 20 rounds, so the window comes from MSBuild's own published budgets (~500 ms and ~20 ms) and is deliberately about twice the longer.
- **T7 - what the AOT/JIT numbers say** (not headed "Decision" but the goal's central measurement): 13 AOT and 13 JIT runs, interleaved. Worst AOT tick 147.7 µs, 7.4 % of the 2 ms budget; 0 B on the tick's thread in 13 of 13. AOT is **1.0 % slower on the median** (58.5 against 57.9 µs), inside this PC's 6.2 % noise, so the 10 % rule is nowhere near crossed and no question is parked - and the whole process is about 8 % shorter under AOT.

## Owner-controlled files changed, both inside the grant

- **`quality/Economicon.props`** (+25 lines, nothing removed or switched off): the two settings above, each
  with a comment giving the mechanism, the source and the measured numbers.
- **`.github/workflows/ci.yml`** (+10 lines, nothing removed): two steps at the end of the `native-aot` job -
  publish the benchmark with `-p:PublishAot=true`, then run the binary with `--allocation-only` and no pipe,
  so the step fails on the binary's own exit code. The job's eight earlier checks are byte-for-byte unchanged.

## Questions still parked

**None.** Q1 (the Windows NativeAOT toolchain) was answered by the owner on 2026-12-06 - "lets just do it all
native windows for now" - the C++ workload was installed, and every measurement in the goal is native Windows.
A1-A4 above are assumptions the owner may reverse, not blockers.

## Follow-ups (one line each, none a task)

From the adversary:

- `HeldFolder`'s POSIX hold clears a directory's write bit, which **root bypasses** - so on a root POSIX runner
  (a container, a self-hosted runner) `Dispose_OfAFolderThatStaysHeld_Throws` fails on correct code and its
  partner passes vacuously. GitHub-hosted runners are non-root, so it is unseen; fix it the day a root runner
  appears, with a root check or a hold that does not use permissions.
- `DiagLoadBenchmark.cs:38`, the `Stopwatch` warm-up that keeps the AOT run at 0 B, can be deleted with the
  full gate still green - only CI's `native-aot` step catches it. A comment naming the AOT-only consequence is
  the cheap half of a fix.
- `ScratchFolderTests` releases its hold from a thread-pool `Timer` 200 ms into a 1 s window; on a two-core
  runner under thread-pool pressure the 800 ms of slack is all that keeps it green. Release from a dedicated
  thread if it ever flakes - never widen the window, which is the thing under test.

From the tasks:

- Remove the two now-inert `TieredPGO=true` lines (A4).
- Make the running process's tiering state visible to an agent: one field from
  `AppContext.TryGetSwitch("System.Runtime.TieredCompilation")` in `econ info --json` or `diag`'s metrics.
- Assert `Game.runtimeconfig.json` in `GameOutsideTheSolutionTests`, which would cover the game-repo props
  path at no extra slow-tier build (today that path is covered by `tradegame-game`'s own gate).
- PGO-optimised NativeAOT (`MibcProfilePath`) is unmeasured; worth one measurement when a game actually
  publishes, since plain AOT does not recover the 3 µs dynamic PGO may buy.
- A game that wants its engine reference at a configuration other than its own has no way to say so; nothing
  wants that today, so it stays unbuilt.
- The AOT publish folder carries `econ.runtimeconfig.json`, `econ.pdb`, three XML doc files and 15 MB of
  `.pdb`; harmless for a benchmark, relevant the day a game is packaged.
- `RepoCopy.Dispose()` now shares T9's bounded retry, so that half is done; `tmp/` is still never cleaned
  between goals (`tmp/t1/`, `tmp/t4/`, `tmp/t7/`, `tmp/t8/`, `tmp/t9/` are on disk, all git-ignored).
- A clean rebuild of `../tradegame-game` can only be forced from the engine's side while the hook refuses
  writes outside this repo; `dotnet build -t:Rebuild` from inside that repo is the other way.

## The check

```
[ok  ] build             1.1s
[ok  ] tests (all)      28.9s
[ok  ] guard scan        0.7s
GREEN in 30.7s
```

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `7f7c062`, exit 0, 364 tests. The adversary's own run in a
separate worktree at the same commit: `GREEN in 32.7s`, exit 0. `../tradegame-game`'s full gate against this
worktree: `GREEN in 2.8s`, exit 0, `git status --porcelain` in that repo empty.
