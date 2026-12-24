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

## 2026-12-24 — T1: an unhandled error on any engine thread leaves a report

**What changed.** Two new projects. `src/Economicon.Reports` holds `CrashGuard` (the public surface a program
installs at start-up) and `CrashReport` (internal: the folder and the JSON file). `src/Economicon.CrashSmoke`
is a program that fails on purpose, one kind of thread per run, so a test drives a real process. `JobScheduler`
gained one public member, `ThreadOfTheFailingChunk`, and `ChunkCall` now records the thread of the failure it
keeps. `Economicon.Reports.Tests` covers the report's contents; `CrashSmokeTests` in `Economicon.Quality.Tests`
drives the child process.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 154.1s (build, fast tests, guard scan). Key
tests: `CrashSmokeTests.Run_FailingOnAThread_LeavesOneReportNamingThatThreadAndTheTick` (four cases: frame,
simulation, job worker, background task), `..._SaysWhereTheReportIs_AndNeverHandsTheErrorToTheRuntime` (four
cases), `..._HandlingItsOwnFailure_LeavesNoReportAndKeepsTheExitCodeItHad`,
`CrashReportTests` (seven), `JobSchedulerFailureTests.ThreadOfTheFailingChunk_*` (four). Each child run takes
about 65 ms, so the whole set is in the fast tier, which the first acceptance criterion asks for.

**Looked at, not only tested.** Ran the program by hand in all five modes against a scratch reports folder and
read every `crash.json`: `thread` was `frame`, `simulation`, `job worker` and `background task` in turn, `tick`
was 7 in each (the run advances seven ticks before failing, so a report of 0 is not a pass), the error type,
message and a stack trace starting in the failing chunk or lambda were all there, the exit code was 3 every
time, `handled` printed its line and exited 0 with an empty reports folder, and no Windows error window
appeared in any run.

### Decision: where the crash code lives and how an error on each kind of thread is caught (T1, 2026-12-24)

**Options — where it lives.**
- *A new project outside the simulation assemblies (chosen).* `Economicon.Core`, `.Content`, `.Sim`,
  `.Persistence` and `.Session` carry `EconomiconSimTier`, so `quality/BannedSymbols.Sim.txt` bans
  `Stopwatch`, `DateTime.UtcNow`, `Console` and `Task.Run` in them: a crash report has to stamp a wall-clock
  time, say on standard error where it went, and it is read without graphics, so none of those can hold it.
- *An existing non-simulation project.* `Economicon.Platform`, `.Render`, `.Host` and `.UI` are presentation
  (they reach SDL through `ppy.SDL3-CS`); `econ report` must read a report with no graphics started at all
  (goal.md, *Done when*, "Agents can read them"), and `Economicon.Host` is being changed by
  `m4-control-screenshots` (orchestrator note above). `Economicon.Cli` is the one program, not a library a
  game links. `Economicon.Mods` is the loader and nothing else (`AssemblyLoadingStaysInTheLoaderTests`).
- *Chosen:* `src/Economicon.Reports`, referencing only `Economicon.Core`, listed in `Economicon.slnx` and in
  all four `.github/*.slnf`, and added to `PresentationArchitectureTests.HeadlessProjects` so the build proves
  it never reaches presentation. `src/Economicon.CrashSmoke` is the same shape as `src/Economicon.RenderSmoke`,
  which is the repo's precedent for a small program in `src/` that exists so tests and the owner can watch the
  engine do one thing; `tests/` cannot hold it, because `tests/Directory.Build.props` makes every project
  there a test project with its own generated entry point.

**Options — how an error on each kind of thread is caught.** Four mechanisms, and what each reaches:
- *The process-wide unhandled-error handler* (`AppDomain.CurrentDomain.UnhandledException`). Raised for any
  thread whose stack unwound with no handler, possibly more than once, and "allows the application to log
  information about the exception before the system default handler reports the exception to the user and
  terminates the application" - so it cannot stop the process and cannot choose the exit code, and on Windows
  the default handler is a window. It is not raised for "exceptions that corrupt the state of the process,
  such as stack overflows or access violations". *Kept as the backstop* for a thread the engine did not start
  (a mod's own, a library's), where the report names the thread by its name.
- *A wrapper on each engine-started thread* (`CrashGuard.OnThread`). Catches at the top of the thread, where
  there is no caller above to hand the error to: it writes the report with the kind of thread the caller
  named, says on standard error where the report is, and calls `Environment.Exit(3)`, which "terminates an
  application immediately, even if other threads are running". *Chosen as the main path*, because it is the
  only one that both chooses the exit code and keeps the runtime's own reporting - the Windows window - out of
  it. It covers the frame loop, the simulation thread and work the engine puts on a task.
- *The unobserved-task handler* (`TaskScheduler.UnobservedTaskException`). In .NET Core "the process does not
  terminate by default. Instead, the exception is handled by the runtime after the event is raised", and the
  event comes only when the faulted task is finalized. *Left out*, see A1 below.
- *The job scheduler's rethrow.* A chunk's failure is caught on the worker in
  `ChunkCall.TryRunAChunk` and thrown again on the thread that made the call
  (`ExceptionDispatchInfo.Throw`), so it arrives inside an `OnThread` wrapper already - but with no trace of
  the thread it was raised on, which the report has to name. *Chosen:* `ChunkCall` puts the failing chunk's
  thread number on the exception's own `Data` under the gate it already takes, and
  `JobScheduler.ThreadOfTheFailingChunk` reads it back. The alternative, wrapping the failure in an exception
  of the scheduler's own, would change what `JobScheduler.Run` throws, which is a contract three test fixtures
  and every caller rest on. The write is under `_failureGate` and only for the failure that is kept, because a
  zero-allocation job may throw one exception object from several chunks at once and an exception's data is
  not made for two threads.

**Sources** (opened this session): the .NET API documentation for
<https://learn.microsoft.com/en-us/dotnet/api/system.appdomain.unhandledexception>,
<https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.taskscheduler.unobservedtaskexception>,
<https://learn.microsoft.com/en-us/dotnet/api/system.environment.exit> and
<https://learn.microsoft.com/en-us/dotnet/core/runtime-config/debugging-profiling> (which documents no crash
dump setting, so whether .NET's own dump option is worth documenting stays T6's choice). In the repo:
`src/Economicon.Core/Jobs/ChunkCall.cs`, `JobScheduler.cs`, `src/Economicon.Cli/RunFolder.cs`,
`src/Economicon.RenderSmoke/`, `quality/Economicon.Tests.props`, `quality/BannedSymbols.Sim.txt`. The
experiment: five runs of the smoke program, read above.

**Routine choices** (one line each). Exit code 3, an engine error, as design section 9 numbers them, over a
code of the guard's own. Report folder `crash-<yyyyMMdd-HHmmss>-<6 hex>` holding `crash.json`, named the way
`RunFolder` names a run folder, over a counter: two crashes in one second, in this process or another, still
get folders of their own with nothing to agree on. T2 owns the names and may change them, so the child tests
read whatever single file the folder holds rather than a name. `Utf8JsonWriter` by hand over a serializer
context: nothing reflects over a type in a process that is already failing. Inner errors as an array, so a
faulted task's `AggregateException` and an ordinary chain are written the same way, eight deep with what is
left out counted.

**Notes for review, with reasons.**
- `.github/gate-cli.slnf`, `gate-rest.slnf`, `gate-values.slnf`, `macos-gate.slnf`: the two new projects must
  build in every gate, and `GateSolutionTests` requires every project of the solution to be in the filters;
  the new test project goes in `gate-rest` and `macos-gate` only, as that test also requires no test project
  twice.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `JobScheduler.ThreadOfTheFailingChunk`, the one new
  public member, which the decision above explains.
- `src/Economicon.Reports/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`: a new project's declared API
  (`CrashGuard`, `EngineThread`); Shipped is empty, as `Economicon.Core`'s is.
- `tests/Economicon.Quality.Tests/AssemblyLoadingStaysInTheLoaderTests.cs`: the textual scan banned the token
  `AppDomain.CurrentDomain` outright, which also matches the unhandled-error event - nothing in `src` used the
  token at all, so the ban was for a future use. Narrowed to `AppDomain.CurrentDomain.Load` and
  `.ExecuteAssembly`, the current domain's own two ways of running code; the rule, that one project turns
  bytes into code, is unchanged, and `TheLoadersOwnSources_NameTheRuntimesAssemblyLoading` still passes on the
  loader's own tokens.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: `Economicon.Reports` and
  `Economicon.CrashSmoke` added to the headless list and to the list that test checks itself against, so both
  are held to the no-presentation rule rather than going unchecked.

**Follow-ups noticed (not tasks).**
- A stack trace in a report of a development build holds the absolute source paths the compiler stored, which
  include the home folder. T6 ("no home folder path") has to deal with that, and the answer is probably the
  pack-time path mapping `Directory.Build.props` already sets for a package (`ContinuousIntegrationBuild`).
- Nothing in `src` installs the guard yet: `Economicon.CrashSmoke` is its only caller. T9 wires the host, and
  the real background work the progress note lists (the render fence watcher, texture and picture writes, hot
  reload) has to go through `OnThread` there to be reported promptly.
