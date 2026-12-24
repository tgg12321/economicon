# Progress: crash-reports

## Orchestrator note (2026-12-24): how to work here
- `m4-control-screenshots` changes `src/Economicon.Host` (the run-control session port and the frame loop) and reaches
  `main` soon. Plan and build the parts outside the host first (child processes that crash on purpose, the report
  writer, privacy, the `econ` commands); merge `origin/main` before the first task that changes the host, and keep that
  change small and in files of its own.
- Tests that crash on purpose must raise no Windows error window, make no sound and leave no process behind: the
  owner uses this PC. Stop only processes the test itself started, by their process id.
- A test for a full disk or for running out of memory must fake the failure (a stream or allocator that throws, a job
  limit on the child). Never fill the owner's disk or the PC's memory.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges".
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24 — Planned 10 tasks (plan-goal)

**Ten, not eight.** The goal has eleven *Done when* items over work that does not overlap: four kinds of thread to
catch, the report's contents, the unclean-exit marker, failure handling, privacy and clean-up, the mod's name, the
`econ` commands, the host's start-up answer, and the owner's-PC timings the goal puts in a last blocked task. Eight
tasks would have meant one session holding both the report's contents and its failure behaviour, or both privacy and
the commands; each of those is five acceptance criteria on its own.

**What the repo already has** (read this session, so no task has to find it again):

- No crash handling of any kind. Nothing in `src` uses the process-wide unhandled-error handler, the unobserved-task
  handler, fail-fast or the Windows error-mode calls.
- `src/Economicon.Host/SimulationDriver.cs` catches the simulation loop's exception into `_fault` and rethrows it on
  the host thread in `CheckFault`; `src/Economicon.Core/Jobs/ChunkCall.cs` keeps the lowest chunk's failure and
  rethrows it on the calling thread. Those two kinds therefore already arrive on the frame thread; a background task
  (the render fence watcher, texture and picture writes, hot reload) does not.
- `src/Economicon.Cli/RunFolder.cs` and `RunFiles.cs` hold the run-folder layout (a time-stamped folder under the runs
  folder, created with `FileMode.CreateNew`). The failure bundle (`failure.ebun`) is a binary chunked file in
  `src/Economicon.Persistence`, not a manifest, and `report.json` is written by hand rather than source-generated. The
  crash report's manifest goes through `EconJsonContext`, as the CLI's other JSON does.
- `src/Economicon.Core/JsonLinesLog.cs` writes whole lines through a background writer (`LogStreamWriter.cs`); there is
  no in-memory recent history to put in a report, which is what T3 adds.
- No last-good-save notion exists: a save path is whatever the caller passes (`SaveWriter`, `PlaySession.Saves`). T3
  adds the record of it, T9 the host's answer.
- No machine information beyond architecture, OS family, processor count and CPU model
  (`src/Economicon.Cli/Machine.cs`, CLI-side). Memory, OS version and the graphics driver are read nowhere, and
  `GpuBackend` / `GpuDevice` come from `src/Economicon.Platform/App.cs`.
- A mod cannot be found from a type today: `src/Economicon.Mods/PackAssemblies.cs` is internal and `PackCodeSet.cs`
  (line 160) maps an assembly to its pack through the load context. T7 makes that reachable.
- `Economicon.Core`, `.Content`, `.Sim`, `.Persistence` and `.Session` are simulation assemblies
  (`EconomiconSimTier`) and carry the determinism bans, so the report writer cannot live in them. T1 decides where it
  does live; a new project goes in `Economicon.slnx` and in every `.github/*.slnf`.
- Child-process tests have a pattern to follow: `tests/Economicon.Quality.Tests/EconProcessTests.cs`,
  `RunningCommand.cs` (timeout, kill on dispose) and `FixtureEcon.cs`, which stops only the process it started, by its
  process id and start time. T1 follows it, before any other crash test exists.
- Allocation tests use `src/Economicon.Testing/Allocation.cs` (`Measure`, `MeasureEveryThread`); the host's per-frame
  examples are in `tests/Economicon.Host.Tests/GameHostTests.cs`.
- `report-hotkey` has a goal and no plan, and `m4-control-screenshots` is still on its own branch. This goal therefore
  reaches `main` first and defines the report folder layout, manifest and `econ` commands that `report-hotkey` reuses
  (goal.md, *Dependencies*).

**Order.** T1 to T8 stay out of `src/Economicon.Host`, because `m4-control-screenshots` is changing it. T9 merges
`origin/main` first and keeps the host's part in files of its own (orchestrator note above). T10 is the owner's-PC
timing task, blocked as the goal requires, and the goal can merge without it.

**Risks, and where they are proved.** "Little is safe to do in a dying process" is T2's fourth criterion (a complete
manifest written while every allocation after the error fails) and all of T4. "Tests must raise no error window and
leave no process behind" is T1's fourth criterion, so it holds before any other crash test exists.

**Open choices left to the task that makes them** (goal.md, *Agents decide*): the folder and file names and the report
location (T2), how the recent log is kept (T3), the time limit's split (T4), how many reports are kept and whether
.NET's own dump option is documented (T6), and how the mod is found from an error (T7). Each is a decision record in
that task's first acceptance criterion, not an owner question.
