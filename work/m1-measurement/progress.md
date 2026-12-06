# Progress

## 2026-12-06: Planned 20 tasks

Read goal.md, the parent epic (`work/m1-core-sim-runtime/goal.md`, still a draft), design sections 2, 3, 9, 11
and 12, the rules in `.claude/rules/` (performance, tests), `scripts/check.ps1`, `quality/`, the CI workflow,
`src/Economicon.Cli`, `benchmarks/Economicon.Benchmarks`, `testmods/TestMod`, the five allocation tests and
the three `TestHostTests`, `m0-diagnostics`' summary, plan, questions and its T16 entry (how allocation tests
were made exact), and `../tradegame-game`'s build files.

- **Order.** The first risk first: T1 measures how far `diag-load`'s numbers move between runs, quiet and
  disturbed, and settles how a baseline is taken and whether 10 % and 25 % hold. Then the helper, start to
  finish: its spike (T2), the new project (T3, which is also the early check that `Economicon.Testing` builds
  under the shared settings and that `tradegame-game` still builds), the loud failure (T4), the five M0 tests
  moved (T5) and TestMod's test (T6). Then the verb's two remaining spikes (T7 timing and keeping scenarios
  apart, T8 machine identity), and the verb from the inside out: a scenario measured (T9), the machine (T10),
  the baseline file (T11), the judgement (T12), the verb (T13), `diag-load` in its suite (T14), errors (T15),
  `--json` (T16), recording (T17), TestMod's scenario (T18). Last, the numbers on the owner's PC (T19) and the
  final proof (T20).
- **Spikes and implementations are separate tasks** (goal.md, *Risks*: context size). A spike commits its
  record, not its prototype (A3). The smaller choices (where the scenario API lives, the file's format, the
  JSON shape, the command line) are the first criterion of the task that builds them.
- **Owner files.** Only the declared API files are granted. T3 creates
  `src/Economicon.Testing/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`; T4 adds lines there; T9 and
  possibly T18 add lines to the `PublicAPI.Unshipped.txt` of the assembly that holds the scenario API. The CI
  workflow is not granted and is not needed: the NativeAOT job already publishes `econ`.
- **Found while planning.**
  - `git grep -n GetAllocatedBytes -- tests` also finds a comment in each of the three `TestHostTests.cs`
    files. T5 rewords the comments; the tests in them stay.
  - A sixth allocation test, `DiagLoadBenchmarkTests.Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`,
    reads no counter itself (the old benchmark program does, outside `tests/`), so it is not one of the five
    and stays as it is.
  - Two of the five tests hand the measured code a running tick number, and all five assert on what the
    measured runs did. The helper's call has to fit them without an assertion changing (T2's third criterion).
  - `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` and
    `TestMod_DeclaresAReferenceToEconomiconCoreAlone` hold TestMod to `Economicon.Core`. goal.md asks that
    TestMod itself adds a scenario, so a scenario API outside Core would change what those tests expect, which
    is the owner's. T9's record has to weigh that.
  - The verb's tests run in a Debug build (fast gate), a Release build (full gate) and on three CI runners.
    They are exact only with a fake clock (A4), and goal.md's default for a Debug build (measure nothing, exit
    2) must not stop them, without the code detecting a test (T7's third criterion, T15).
  - A mod's scenario is handed to `econ` in-process until M6, so "a process per scenario" cannot simply be
    chosen for it (T7).
  - The unknown-verb message lists the commands, so two existing tests' expected text changes when `bench` is
    added (T13 says so), as in M0.
  - Nothing in CI runs `bench` on the NativeAOT binary. T16 runs it once in the Docker image and records it.
  - macOS is reached only through CI: T8 decides from sources, T10's test runs on the macOS job.
  - `../tradegame-game/Directory.Packages.props` imports `quality/Packages.props` from the main `economicon`
    checkout whatever `EngineRoot` says. This goal adds no package, so it does not matter here.
- **Baseline at `a70caa9`, owner's PC, before any change:** `check.ps1 -Full`: `build 2.1s`,
  `tests (all) 22.8s`, `guard scan 0.3s`, `GREEN in 25.2s`. `check.ps1` straight after: `build 1.0s`,
  `tests (fast) 1.9s`, `guard scan 0.3s`, `GREEN in 3.2s`. .NET SDK 10.0.404. The summary states the full
  gate's time before and after (goal.md, *Performance*); there is no new limit.
- **plan.json has a `notes` field per task** (the outcome it serves, granted owner files, traps), as in the
  M0 goals; it is guidance, not part of the contract.
- Four planning assumptions are logged in questions.md (A1 to A4). Nothing is parked for the owner.
