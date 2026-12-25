# Progress: a release build of the idle game

## 2026-12-25 - Orchestrator: what this starts from
- `m7-idle-game` is reviewed, its full gate is green and it is in the merge queue, so it is merged here already
  (work/m7-idle-game/summary.md says how to run it). The faster drawing and the theme font fix came with it.
- `m7-idle-mods` is still open: only the mod item waits on it.
- `m5-sample-screen` publishes its own program with NativeAOT in its last task, in progress in another branch; do not wait for it.
- The Mac runs only in runs started by hand and at night; its queue often gives none for an hour. A session cannot start one: when a
  Mac proof is all that is left, say so in `blocked_by` with the branch and commit to run, and go on.
- Tests that wait must give up on time and not on a count of frames, and hosted machines are slow and draw in software: a short limit
  there is a red check on `main`.
- Keep scratch scripts in a folder named after this goal, never at a shared name directly under `/tmp`.

## 2026-12-25 - Planned 8 tasks

Eight tasks, in the order goal.md's *Approach* asks for: the packing step and the Windows build end to end
through the start-and-play check first (T1, T2), then what every build must carry (T3 clean of the machine
that made it with its symbols split off, T4 the licences and the readme), then the other two systems (T5),
then the mods folder (T6), the native check (T7) and the reuse proof (T8).

What the plan rests on, read this session:
- `scripts/` is a process file only the owner changes (`quality/protected-paths.txt`), so the packing step
  cannot live there; goal.md's *Risks* says the same. `quality/` and `.github/` are marked `open`, and
  `quality/` is already the settings folder game repos share (CLAUDE.md, *Layout*), so the step belongs there.
  See questions.md A1.
- `.github/idle-control.ps1` already drives the idle game over the control API by widget ID on all three
  systems, and its `-Game` takes "the published binary on its own" (its parameter block). T2 points it at the
  unpacked build rather than writing a second driver.
- `.github/workflows/ci.yml` already publishes econ and the sample scene with NativeAOT and runs the published
  binaries (the `native-aot` job), and `src/Economicon.Cli/Economicon.Cli.csproj:153` references
  `samples/IdleGame/IdleGame.csproj`, so econ is the headless idle game T7 compares. `scenarios/idle-mod.json`
  and `scenarios/idle-restart.json` are the scenarios to play.
- `tests/Economicon.Quality.Tests` is where the build-driving tests live (`DotnetBuild.cs`,
  `FixtureProject.cs`, `DesktopOnlySdlRuntimesTests.cs` which already publishes and reads the output) and
  where workflow steps are asserted (`CiWorkflow.cs`, `IdleControlStepsTests.cs`, `SampleNativeStepsTests.cs`).
  Every "a test over the workflow" criterion means one more of those.
- `samples/IdleGame.Run/IdleGameRun.cs:650` opens exactly four pack roots under `AppContext.BaseDirectory`
  with no mods folder among them, so T6 is real work in the game's own composition, not only packing.
- Nothing in the repo collects third-party licence texts today: only `src/Economicon.Cli/fonts/*/LICENSE.txt`
  are copied beside an output. T4 builds that collection, and `quality/Packages.props` is where each package's
  licence is already named in a comment.

Risks, and where each is proved: the packing step's home is settled above before any code (T1); the no-SDK run
of the control client is the first thing T2 has to make work; the CI-minutes question is measured in T5 and
decides where the three-system packing runs. None of them can stop the goal, so none gets a spike of its own.

T6 waits on `m7-idle-mods`, which is still open (the goal's *Dependencies*). Its `blocked_by` is left empty:
the session that reaches it merges `origin/main` first and, if the two mods are still not there, marks it
blocked then, as goal.md directs.
