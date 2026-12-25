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

## 2026-12-24 — T2: the report folder and its versioned manifest

A crash now leaves a folder holding one manifest that says which shape it is, which engine wrote it, what the
run had loaded, where the error was raised, the tick, and the error with the errors inside it. The writer is
made when the guard is installed, holding the reports folder, the engine's version text and the buffer the
manifest is rendered into, so after the error the only thing asked of the dying run is the tick - and a run
that can no longer answer that costs the manifest one line, not the report.

**The names and the shape** (acceptance 1; the names are this task's to choose).
- One report is one folder, `crash-<yyyyMMdd-HHmmss>-<6 hex>`, named as T1 chose and as `RunFolder` names a
  run folder. Everything a report holds is named relative to that folder, so the owner can move it or send it
  whole; the evidence T3 adds goes in beside the manifest.
- The manifest is `crash.json` at the top of the folder. `"formatVersion": 1` is its first field, so a reader
  checks the shape before it reads anything else; it is raised when a field moves or goes.
- The manifest's fields, in order: `formatVersion`, `engine` (`name`, `build`, `contractVersion`,
  `simulationVersion`), `game`, `thread`, `tick`, `mods`, `packs`, `contentFingerprint`, `error`. The lists
  are always there, and the single values are there as `null` where a run had nothing to say, so a reader
  never has to tell a missing key from an empty one. `error` is last because it is the long one.
- `build` is the version stamped on the engine's own assembly. Nothing in this repo sets a version, so it
  reads `1.0.0+<commit>` - source link adds the commit - which is exactly what matches a report to a build.
  If the engine ever takes a real version, nothing here changes.
- **The default report location**, for a game that does not name a folder (`ReportsFolder.Default`):
  on Windows the non-roaming per-user folder, because a crash report is about this machine and must not follow
  the user to another; on macOS the user's Library Logs folder, which Apple documents as holding "log files
  for the console and specific system services" and which the Console app shows; elsewhere the XDG state
  folder, falling back to `.local/state` under the home folder, because that specification gives "actions
  history (logs, history, recently used files, ...)" as what state is for - not the cache folder, which a
  cleaner may empty, and not the data folder, which is for what the user would miss. A relative path in the
  XDG state variable is ignored, as that specification requires. Each game gets a folder of its own there,
  holding `crash-reports`, so two games on one PC never mix their reports and saves and logs can sit beside
  them later. Nothing in `src` calls it yet: T9 wires the host, and the smoke program is told its folder so
  that tests never write to the owner's own.
- **Sources** (opened this session): <https://specifications.freedesktop.org/basedir-spec/latest/>,
  <https://learn.microsoft.com/en-us/dotnet/api/system.environment.specialfolder> (which says
  `LocalApplicationData` is "for the current, non-roaming user" and does not say what either folder is on
  Unix, which is why each system is chosen here by hand), and Apple's File System Programming Guide,
  <https://developer.apple.com/library/archive/documentation/FileManagement/Conceptual/FileSystemProgrammingGuide/MacOSXDirectories/MacOSXDirectories.html>.

**What is taken before the error** (acceptance 4). `CrashFacts` is a record of text a run publishes through
`CrashGuard.Facts` as it loads things: the game's version, the modules and content packs with their versions,
and the content fingerprint. It holds no live object, so a report never walks a pack list or formats a version
in a process that is out of memory or past a lock it will never give back. Publishing is one reference written
and one read, which costs no frame and no tick. The proof is
`Write_WhenTheRunCanNoLongerBeAsked_StillHoldsEveryFactAndLeavesTheTickUnknown`: the run is made to fail on
every question after the facts were taken, and the manifest still holds the game, the mods, the packs and the
fingerprint, with `"tick": null` for the one question that is asked after the error.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 82.7s (build 8.3s, fast tests 70.6s, guard
scan 3.9s), with no new notes. 22 tests in `Economicon.Reports.Tests` and 12 in `CrashSmokeTests`.
Key tests: `Write_SaysWhichShapeTheReportIs_AndWhichEngineWroteIt`,
`Write_ForARunWithAGameAndMods_HoldsTheirVersions`,
`Write_ForARunWithContent_ListsThePacksInLoadOrderWithTheFingerprint`,
`Write_ForARunWithNoContent_LeavesTheListsEmptyAndTheGameAndFingerprintNull`,
`Write_TwiceInTheSameSecond_LeavesTwoReportsAndWritesOverNeither` (one writer, a clock that stands still),
`Write_LeavesOneFolderHoldingTheManifest`, `Facts_AfterTheRunPublishesWhatItLoaded_AreWhatItPublished`,
`StateHomeOf_WithAStateFolderThatIsNotAFullPath_IgnoresIt`, and
`Run_FailingOnAThread_LeavesAReportSayingWhichShapeItIsAndWhichEngineWroteIt`, which is the whole way from
what a run publishes to what its report holds, in a process that really crashed.

**Looked at, not only tested.** Ran the smoke program on the simulation thread and on a job worker, each with
a reports folder of its own, and read the manifests: exit code 3, the thread named, the tick 7, the game the
program's own version, the lists empty, and the job worker's stack holding the chunk that threw, the
scheduler's rethrow and the guard. Reading them is what showed that the default JSON encoder turns `+` and `<`
in a version and a stack into escapes nobody reads, which is why the manifest is written with relaxed
escaping, as `Economicon.Cli.SchemaFiles` already does.

**Routine choices** (one line each). `tick` is `null`, not `-1`, when the run could not be asked: a reader of
JSON can tell null from a number, and no tick number has to be reserved. The inner errors stay nested in
`inner` arrays, as T1 wrote them, rather than flattened into one list: an `AggregateException` is a tree, and
a flat list cannot say which error was inside which; the innermost error is still the last thing in the file,
as the acceptance asks. `VersionedId` is one type for both a pack and a module, as `Economicon.Cli` already
calls that pair; two records of the same shape would be a near-duplicate. The manifest is rendered into the
buffer before the folder is made, so a render that failed leaves nothing rather than an empty folder.

**Notes for review, with reasons.**
- `src/Economicon.Reports/PublicAPI.Unshipped.txt`: declares what a game tells the guard about itself
  (`CrashFacts`, `VersionedId`, `CrashGuard.Facts`) and where reports go by default (`ReportsFolder.Default`).

**Follow-ups noticed (not tasks).**
- `ReportsFolder.Default` has no caller in `src` yet; T9 is the one, when the host installs the guard.
- The end of the publishing path is proved in a real process for the game's version only, because the smoke
  program has no content to publish. T9, which installs the guard in a host that has content, is where a
  crashed run's own packs and fingerprint can be seen in a report.
- The manifest's buffer is 64 KB, enough for a long stack and pack list. T3 adds the run's log and the machine
  to the report; if those go in the manifest rather than beside it, that size wants checking.

## 2026-12-24 — T3: the run's own evidence in the report

A report now holds what the run itself knew: the log lines up to the crash, the machine it was on, the save it
can be sent back to, and the commands it was recording. Each goes in beside the manifest as its own file where
it is one (the log, the commands), and the manifest says what each came to, so a reader checks one small file
and then opens only what it wants.

**The manifest is written last** (a change to what T2 chose). T2 rendered the manifest before making the
folder, so a report that could not be finished left nothing behind. With evidence beside it that is no longer
reachable - a copy can fail after the folder exists - and the manifest has to say what each piece came to,
which is only known once each is written. So the folder is made, the evidence written, and the manifest put
in last: a folder holding a `crash.json` is a report that was finished, and one without is a run that died
before it could say what it had left. That marker is what T6 and T8 read a damaged report by.

### Decision: how the report gets the run's recent log (T3, 2026-12-24)
**Options:**
- *Read the written log file back.* The log hands full 64 KiB buffers to a thread of its own
  (`src/Economicon.Core/LogStreamWriter.cs:57-88`), so a line sits in `LineBuffer` until the buffer fills or
  `Flush()` is called. A report that read the file would be missing everything still buffered - which is
  exactly the lines closest to the crash, the ones worth having. Flushing first means `WaitUntilWritten`, and
  waiting on another thread is the one thing a report of a process that is out of memory or past a lock it
  will never give back must not do. The report also could not then say what it held.
- *A bounded ring in memory beside the writer.* Every byte that goes into the buffer is copied into a ring as
  it is written (`LineBuffer.Written`), and `JsonLinesLog.EndLine` tells the ring the line is whole. The
  report copies the ring under a wait it sets itself, and knows the range it got.
**Sources:** the engine's own logging path, read this session: `LogStreamWriter.cs:20-88` (16 buffers of
64 KiB, handed over when full), `LineBuffer.cs:88-104` (`HandOver`), `JsonLinesLog.cs:146-160` (`Flush` waits
for the stream). The experiment that settled it: with the report's flush of the command log removed, the
copied file held nothing at all - not even its header - which is what reading a buffered file back gets you.
**Chosen:** the ring. It is the only option that holds the lines closest to the crash, it never waits on
another thread, and it lets the manifest state the range it kept and how many lines fell off.

**What the ring costs.** `byteCapacity` bytes plus one `int` per line slot, both taken when the ring is made
and never grown: `new RecentLines(8 * 1024, 64)` is 8,448 bytes, and a 256 KiB ring of 2,048 line slots is
270,336 bytes. A line of this log runs about 110 to 130 bytes (`JsonLinesLogTests.MarketClearedLineBytes` is
121), so a 256 KiB ring holds roughly 2,000 lines. Per logged line it costs one more copy of the line's bytes
and nothing on the heap: `Log_ToALogKeepingItsRecentLinesAfterWarmUp_AllocatesNothingPerCall` measures 10,000
lines into a ring far smaller than they come to, so wrapping round its end is measured too, and asserts 0
bytes. The size is the caller's: the engine names no default, because only a host knows how much of a run's
log is worth keeping, and T9 is where that is chosen.

**A line too long for the whole ring** is dropped and counted, never written in part: half a line is not a
line a reader can parse. Making room for it empties the ring first, so the lines kept are always the last ones
that ended with nothing missing between them - which is why the manifest's range needs only two numbers and
`linesNotKept` is the difference.

**The machine** (acceptance 3) is read once, where the guard is installed and the process is still well:
reading it asks the operating system questions and, on macOS, starts `sysctl`, neither of which a dying
process can be relied on to manage. `MachineFacts.Of` reads each fact on its own, and one the machine cannot
answer - no such counter, a program that is not there, a permission refused, or an answer of nothing but
spaces - is recorded as not known while the rest are recorded all the same. The graphics device and driver
are not read at all here: only the host knows them, and only once it has made the device, so it publishes
them through `CrashGuard.Machine` the way content is published through `Facts`. A test replaces the whole
thing by setting that property, which is the one source the acceptance asks for.

**`CpuModel` moved from `Economicon.Cli` to `Economicon.Reports`** (and `Economicon.Cli` now references
`Economicon.Reports`, which T8 needs anyway). A crash report names the processor and so does a benchmark
baseline, and the engine keeps one answer to what this processor is rather than two readings of CPUID. It
cannot go in `Economicon.Core`: that assembly simulates, and what machine a run is on may never reach a
simulation. It is public there because `Economicon.Cli.Machine` uses it from outside.

**The way back** (acceptance 4). `CrashGuard.SaveWritten` is the one way a save becomes the way back, and
`CrashGuard.WorldFaulted` shuts it: after the world has faulted, nothing saved is recorded, and the last save
of a world that was well stays. The guard is told rather than asked, because asking means a question put to a
dying run; and the host finds the fault before the error reaches a thread's top, so a world can keep running
long enough to autosave in between - that save is of the broken state and is the one this refuses. The whole
way through is proved in a process that really crashed:
`Run_ThatSavedBeforeAndAfterItsWorldFaulted_NamesOnlyTheSaveFromBeforeAsTheWayBack`.

**The command log** (acceptance 5) is flushed and then copied into the report, read with sharing because the
run still holds the file open. The flush is the point: the command that brought the run down is the last one
recorded and sits in the writer's buffer, and a replay without it stops before the failure. A copy that fails
costs the replay and not the report - the manifest holds `notCopied` with the reason, which is better than a
reader wondering where the commands went.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 260.6s (build 158.5s, fast tests 89.2s,
guard scan 12.9s), with no new notes. 42 tests in `Economicon.Reports.Tests`, 92 in `Economicon.Core.Tests`,
14 in `CrashSmokeTests`. Key tests, one per acceptance:
`Log_ToALogKeepingItsRecentLinesAfterWarmUp_AllocatesNothingPerCall` and the eight `RecentLinesTests` (the
ring, its wrapping and its counting); `Write_ForARunKeepingItsRecentLog_LeavesTheLinesBesideTheManifestWithTheRangeItKept`
and `Write_ForARunWhoseRingDroppedLines_SaysHowManyItNoLongerHeld`;
`Of_WhereTheSystemCannotAnswerAFact_LeavesThatFactNotKnownAndKeepsTheRest` and
`Write_ForARunOnAMachineThatAnsweredNothing_HoldsEveryFactAsNotKnown`;
`SaveWritten_AfterTheWorldFaulted_IsNotRecordedAndTheSaveBeforeItStays`;
`Write_ForARunThatWasRecording_HoldsACommandLogThatPlaysBackToTheSameError`, which records a real world's
commands, lets the till jam, writes the report, and plays the report's own copy of the log into a fresh world
to the same error. Three of the five are also proved in a process that really crashed
(`Run_FailingAfterSomeTicks_LeavesTheRunsOwnRecentLogBesideTheManifest`,
`Run_FailingOnAThread_LeavesAReportNamingTheMachineItRanOn`, and the way-back test above).

**Looked at, not only tested.** Ran the smoke program on a job worker and on the frame thread and read the
whole report: the folder holds `crash.json` and `log.jsonl`, the manifest names the machine (Windows
10.0.26300, the owner's Ryzen 9 9950X3D at the 16 cores the agent job leaves this process, 31,800 MiB), the
way back as the save from before the fault and not the one after, and the recent log as lines 1 to 7 with
none dropped - which is the seven ticks the run really logged, taken from memory, since this program's log
writes to `Stream.Null` and no log file exists at all. Reading it is what found the memory line coming out as
`N31800 MiB`: the format string was being read as a custom format rather than `N0` and a literal. The test had
asserted only that the line held "MiB", so it had passed; it now asserts the shape.

**Proving the tests have teeth.** The replay test was run with `recording.Flush()` taken out of the report:
the copied command log held nothing and the replay failed with a byte-format error instead of the till's, so
the test fails when the flush goes.

**Routine choices** (one line each). The recent log goes in a file of its own rather than in the manifest:
it is the log's own JSON Lines, so every tool that reads a run's log reads this one, and the manifest stays
small enough to read whole. The copied command log is named `commands.ecmd`, as a run folder names it
(`Economicon.Cli.RunFiles`). The ring's mutators are internal and only `TryCopyTo` is public: a host makes a
ring and hands it to the log and the guard, and nothing else writes to it. The report's inputs were grouped
into `CrashedRun` when the command log would have made `Write` take six arguments; it also means every part
of a report describes one moment of the run rather than four reads that could disagree. `MachineFacts` holds
the processor's model, the architecture and the core count in one line, as `Machine.ToString()` already reads.

**Notes for review, with reasons.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares the ring a log keeps its recent lines in
  (`RecentLines`, `RecentLinesKept`) and the log constructor that takes one.
- `src/Economicon.Reports/PublicAPI.Unshipped.txt`: declares the machine a report names (`MachineFacts`),
  the processor reading moved here from `Economicon.Cli` (`CpuModel`), the command log a recording run
  publishes (`CommandLogBeingWritten`), and the guard's new members (`Machine`, `SaveWritten`,
  `WorldFaulted`, `LastGoodSave`, `CommandLog`, and `Install`'s ring).
- `tests/Economicon.Quality.Tests/CrashSmokeTests.cs`: `TheOneReportLeftBehind` no longer asserts the report
  folder holds exactly one file, because this task is what puts the evidence beside the manifest; it reads
  the manifest by name instead, and that the engine writes it under that name is checked in
  `Economicon.Reports.Tests`, which can see the engine's own constant.
- `tests/Economicon.Reports.Tests/Economicon.Reports.Tests.csproj`: references `Economicon.Persistence`, so
  the one test that records a real run and plays it back can build a world and a command log.

**Follow-ups noticed (not tasks).**
- The stack trace in a report still holds the path the build came from, the owner's home folder among it.
  T6 is where a report is made private, and this is one of the things it has to deal with.
- Nothing in `src` hands the guard a ring, a machine with graphics, a save or a command log yet except the
  smoke program: T9 wires the host, and that is where the sizes of the ring, the graphics device and driver,
  the real save path and the real recording are chosen.
- `Economicon.Cli.Machine` and `MachineFacts` now both describe a machine, for a baseline and for a report.
  They want different things (a baseline needs a fact or a failure; a report needs a line or "not known"),
  so they are kept apart, but a later goal that needs both in one place should look at them together.
- A report's `commandLog` says `notCopied` when the copy failed. There is nothing like it yet for the log or
  the machine, which simply read as none. T4, which is about reporting never making things worse, is where a
  report should say what it could not write.

## 2026-12-24 - T4: Keep reporting from making anything worse

A failed report can no longer hide the error a run stopped on, and no step of a report can hold the process
open. The error goes to the error output **before** the report is attempted, the report is written on a thread
of its own with the whole limit on it, and each piece of evidence has its own share and its own failure.

### Decision: how a report is kept inside its time limit (T4, 2026-12-24)
**Options:**
- *A timer armed when the crash starts, which ends the process when it fires.* Works for every step,
  including ones nothing can interrupt. Costs a second path through `Environment.Exit` (the timer's thread
  and the crashing thread both reach it, racing over who says what on the error output), and a timer the
  dying process has to be able to run - it goes through the thread pool, which a crashing run may have
  nothing left of.
- *A bound on each step, with no overall limit.* Keeps the report complete where one step is slow, but
  `Directory.CreateDirectory` on a disk that has stopped answering, and the run's own answer to "what tick did
  you reach", are calls nothing can interrupt: the whole of goal.md's five seconds could pass inside one of
  them with the process still up.
- *The report on a thread of its own, with the crashing thread waiting the whole limit for it.* Covers every
  step, interruptible or not. One way out of the process (the thread that waits is the one that exits), no
  timer, and `Thread.Join` is the one wait a dying process cannot starve, because it does not go through the
  thread pool. Costs one thread per crash, and a report given up part way leaves a folder with no manifest.
**Sources:** the runtime's own documentation for the backstop this sits beside
(https://learn.microsoft.com/en-us/dotnet/api/system.appdomain.unhandledexception, read this session: the
event does not fire for a stack overflow or an access violation, and the runtime ends the process as soon as
a handler returns) and
https://learn.microsoft.com/en-us/dotnet/api/system.environment.exit. The experiment that settled the second
option: `crash-smoke stuck-tick`, a run whose answer to the tick question never comes, ended in 5.09s with
exit code 3 and said "No report was written: it took longer than a report may take" - with no overall limit
that run would not have ended at all.
**Chosen:** the thread with the whole limit on it (`CrashGuard.SayWhatBecameOfTheReport`), with a share for
each step that runs code the engine does not own, so the report is usually still *finished* rather than given
up. The folder with no manifest is the invariant the report already had: a folder holding a manifest is a
report that was finished, and one without it is a run that died before it could say what it had left.

**The split (goal.md: complete or given up within five seconds).** `ReportTimeLimit.Default`: five seconds
for the whole report, one second for the copy of the run's recent log, one second for the run's flush of its
commands and the copy of the file. The two shares go to the two steps that run code the engine does not own -
a thread that is still logging holds the ring for one line's copy, and a recording run's flush may wait on a
writer that will never run again - and what is left, at least three seconds, is the manifest's: the folder,
the rendering and the file, which is the report itself and is worth the rest of the time. The shares are what
keep a report *complete* when one step is slow; the whole limit is what ends the process when a step nothing
can interrupt is not. Proved both ways:
`Write_ForARunWhoseFlushOfItsCommandsNeverReturns_StillLeavesTheManifestInsideTheWholeLimit` (a flush that
never returns: the manifest is there inside the whole limit and says the commands took too long) and
`Run_HeldPastTheWholeLimitByAStepNothingCanInterrupt_GivesTheReportUpAndStillEnds` (a real process whose
tick never comes: given up, exit code 3, the error still on the error output). The second is
`[Category("Slow")]`: it waits out the whole of a real report's limit, which is the point of it.

**The error before the report.** `CrashGuard.Crashed` now writes what the run stopped on first and what
became of the report second, in that order. It is what makes the error impossible to lose: the words are out
before anything that can fail, and what a run says about the error is the same whether a report was written
or not (`Run_CrashingTheSameWayWithAndWithoutAReport_EndsWithTheSameErrorAndTheSameCode`, the same crash twice
with the reports folder writable and refused). Only the last line differs, which is the line a reader needs:
where the report is, or why there is none.

**What the error output holds** is the fixed sentence and `error.Message`, not the type or the stack trace.
Both of those are strings the runtime makes on first use, and the one run that most needs these words is the
one that has no memory left to make a string with; the type and the full stack are in the report, where a run
that could write one puts them.

**No new allocation to say it gave up** (acceptance 3). `SayTheRunStoppedOn` and `SayThereIsNoReportBecause`
write in pieces - a constant, then a string the exception already holds - rather than composing a line, so
neither needs the heap. `SayingWhatARunStoppedOnAndThatThereIsNoReport_AllocatesNothing` measures 1,000 runs
and asserts 0 bytes; with the two calls replaced by one interpolated line it reads 144,000 bytes, so the test
has teeth. The out-of-memory case is then the two together: `crash-smoke out-of-memory` asks the runtime for
more memory than any machine's address space holds (`Marshal.AllocHGlobal(nint.MaxValue)`, refused at once and
costing nothing), which is a real `OutOfMemoryException` and not one this repo raised - the runtime reserves
the kind, and an error of our own making would not prove the path a real one takes.

**A second failure while the first is being reported** must not *return*. The runtime ends the process the
moment its unhandled-error handler returns, with its own exit code and its own message written over the report
still being written; dropping the second error was therefore not enough. It now waits on an event the exit is
what ends. `Run_FailingASecondTimeWhileItsReportIsWritten_LeavesOneReportOfTheFirstError` raises the second
error from the one piece of the run's own code a report runs - the flush of its commands - with a handshake so
that it really is raised while the report is being written; the report is of the first error, complete, and
nothing of the runtime's own reporting reaches the error output.

**Each piece of evidence fails on its own** (the follow-up T3 left). A log that cannot be written leaves
`recentLog` as `{"file": null, "notWritten": "<why>"}` rather than as nothing at all, which a reader could not
tell from a run that kept no log; the three cases are now distinct. The manifest is deleted if it cannot be
finished, so a folder holding one is still a report that was finished.

**The save and the folder** (acceptance 4). A report writes under its own folder and opens neither the save it
names nor the command log it copies from for writing. Proved in a unit test with both in reach
(`Write_WithASaveAndACommandLogInReach_LeavesThemUnchangedAndWritesOnlyInItsOwnFolder`) and in a real crashed
process, which now writes a real save file: `Run_WithASaveInReachOfItsReport_LeavesItByteForByteUnchangedAndWritesNowhereElse`.

**Routine choices** (one line each). A disk with nothing left on it is given to the report as a stream that
makes the file and then refuses every write (`AFullDisk`), because no real file system can be made to do that
on every system the engine builds for; the report takes how it opens a file as a parameter for that one
reason and a run leaves it as it is. A folder nowhere a report can be written is a file standing where the
folder should be, which every system refuses the same way and needs no permissions. `CrashReport` was split
when it passed the 400-line limit: the JSON is now `CrashManifest` (the shape, the rendering, the error chain)
and `CrashReport` is the folder, the evidence and the limit - the split the file's own two jobs already were.
A command log copy reports the source file's length rather than the destination's, which is the same number
and asks nothing of a stream that may be refusing everything.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 85.9s (build 9.4s, fast tests 70.3s, guard
scan 6.3s), with no new notes. 48 tests in `Economicon.Reports.Tests`, 22 in `CrashSmokeTests` (one of them
slow, run on its own: 5s). One test per acceptance:
`Write_ForARunWhoseFlushOfItsCommandsNeverReturns_StillLeavesTheManifestInsideTheWholeLimit` and
`Run_HeldPastTheWholeLimitByAStepNothingCanInterrupt_GivesTheReportUpAndStillEnds` (1);
`Write_ToADiskWithNothingLeftOnIt_SaysSoAndLeavesNoHalfWrittenManifest`,
`Run_WithNowhereToWriteAReport_StillLeavesTheErrorAndTheEngineErrorCode` and
`Run_FailingASecondTimeWhileItsReportIsWritten_LeavesOneReportOfTheFirstError` (2);
`SayingWhatARunStoppedOnAndThatThereIsNoReport_AllocatesNothing` and
`Run_WithNoMemoryLeftAndNowhereToWriteAReport_StillLeavesTheSameErrorAndTheSameCode` (3);
`Write_WithASaveAndACommandLogInReach_LeavesThemUnchangedAndWritesOnlyInItsOwnFolder` and
`Run_WithASaveInReachOfItsReport_LeavesItByteForByteUnchangedAndWritesNowhereElse` (4);
`Run_CrashingTheSameWayWithAndWithoutAReport_EndsWithTheSameErrorAndTheSameCode` (5).

**Proving the tests have teeth.** The allocation test was run with the two calls replaced by one interpolated
line: 144,000 bytes against a limit of 0. The half-manifest test was run with the deletion taken out: the
empty `crash.json` stayed and the test failed. The unwritable-folder tests were written first and failed
exactly as the task describes - the report's own error escaped to the runtime, which printed "Unhandled
exception" and chose the exit code.

**Looked at, not only tested.** Ran the smoke program four ways and read what each left: a run that could
write its report (folder with the manifest and the log, exit 3, "Its report is in ..."); one with no memory
left and nowhere to write ("Insufficient memory to continue the execution of the program." then "No report was
written: Cannot create ... because a file or directory with the same name already exists.", exit 3); one held
past the whole limit (5.09s, "No report was written: it took longer than a report may take.", a folder with
the log and no manifest); and one that failed twice while reporting (one complete report of the first error,
with the commands copied, 30 bytes, and the tick it had reached).

**Notes for review, with reasons.** None new from the gate. One settings change the work needed:
- `tests/Economicon.Reports.Tests/Economicon.Reports.Tests.csproj`: `ConcurrentGarbageCollection` off and a
  reference to `Economicon.Testing`, because this project now measures the allocation of the words a crashing
  run says, and a background collection adds bytes nobody allocated to a thread's count.

**Changed tests, with reasons.** Two smoke tests asserted the reports folder held nothing at all for a run
that left no report; a run now writes a real save file there, so they assert there is no report *folder*,
which is what they were about. `Run_ThatSavedBeforeAndAfterItsWorldFaulted_...` compares real paths now that
the save is a real file.

**Follow-ups noticed (not tasks).**
- A report given up part way leaves a folder holding the evidence and no manifest. T6 counts report folders
  to keep their number bounded and T8 reads them as JSON; both have to treat such a folder as a report that
  was never finished, not as a damaged one.
- The stack trace in a report still holds the path the build came from (T3's follow-up, still T6's).
- Nothing in `src` hands the guard a ring, a machine with graphics, a save or a command log yet except the
  smoke program; T9 wires the host.

## 2026-12-24, T5: Notice a crash that no code can catch

A run now leaves a marker file in the reports folder while it runs (`RunMarker`, `RunMarkerFile`), and every
start reads the markers it finds before writing its own (`MarkersLeftBehind`, called from `CrashGuard.Install`).
A marker whose run is gone becomes a report written from what is on disk - what the run had loaded, the machine
it was on, the engine it was running, the save it can be sent back to and the end of its log file - marked
`"uncleanExit": true` with `"error": null`, `"thread": null` and `"tick": null`, because nothing in that process
ever caught anything. A normal exit removes the marker (`CrashGuard.Dispose`) and so does a crash that managed
to write its own report, so neither leaves anything for the next start. A game reads
`CrashGuard.RunsThatDidNotEnd` (the report folder and the way back for each) and `CrashGuard.MarkersIgnored`
(a line per marker left alone and why); the smoke program prints both, which is how a start's own view of them
is seen from outside until T8 and T9 wire the CLI and the host.

### Decision: how a start tells whether the run a marker belongs to is still alive (T5, 2026-12-24)
**Options:**
- *The process id alone.* Simplest, and wrong: an id is given out again once the process that held it is
  gone, so on a machine that has been up for weeks a marker of a long-dead run looks alive (and the reverse -
  a server whose stale lock held an id later given to itself - is a reported bug in 389 Directory Server,
  pagure.io/389-ds-base/pull-request/50990). Prometheus issue 2689 and several pid-file libraries all add a
  liveness check for exactly this reason.
- *A lock the operating system drops when the process dies* (an exclusive open, or `flock`). The strongest
  answer - raw.org argues a pid file is not a lock precisely because ids are recycled - but it cannot be the
  marker itself: the marker is rewritten as the run goes on and read by the next start, and a file held open
  for writing is neither. It would mean a second file beside the marker, and it says nothing about a marker
  that arrived from another machine in a folder a game pointed at a synchronised drive.
- *The process id with the time that process started (chosen).* Both come from the operating system's own
  answer for that id, so an id given out again answers a different start time and the run is known to be gone.
  A marker also carries a fingerprint of the machine, so a marker from another machine is never read as a
  process id here.

**Sources:** https://pagure.io/389-ds-base/pull-request/50990 (a stale lock whose id was given out again),
https://github.com/prometheus/prometheus/issues/2689 (a lock removed once its process is known dead),
https://raw.org/software/programming/write-a-pid-file-in-bash/ (a pid file is not a lock).

**Chosen:** The id with the start time, and a fingerprint of the machine beside it. It needs no second file, it
works where a reports folder is shared between machines, and the one case it cannot answer - a process this one
may not ask about, because the id now belongs to the system's own - is recorded as a marker left alone rather
than reported as a crash, which is the safe way to be wrong. Reversing it would mean a lock file beside the
marker and is a change to one method (`RunMarker.IsStillRunning`).

### Decision: how the marker is kept up to date without the frame thread ever waiting (T5, 2026-12-24)
**Options:**
- *A work item on the thread pool.* No thread of its own, and what the first draft did. Measured to be the
  wrong choice here: a pool is shared with whatever else the game is doing and with whatever is going wrong,
  and the marker is the only record of a run that cannot report itself. Written up as an experiment below.
- *A thread of the marker's own (chosen).* One background thread per process, as the log's own writer already
  is (`Economicon.Core.LogStreamWriter`): it waits on an event, writes the last picture the run published, and
  ends when the marker is taken away. A publish is a reference written and an event set - no allocation, no
  wait - so a save written from the frame thread never touches a disk.

**Sources:** the experiment in this entry (a marker frozen for the whole of a 90-second wait, 1 run in 3), and
the repo's own precedent for a writer thread beside a file that must keep up with a running game.

**Chosen:** A thread of its own. It costs one background thread in a process that already runs several, and it
owes nothing to the health of the pool at the moment a run is in trouble.

### What the markers cost a frame and a tick
`AGuardWatchingARunThatIsWell_PerFrameAndPerTick_AllocatesNothing` measures 1,000 runs of what a frame and a
tick ask a guard for with a marker live on disk: 0 bytes. With `guard.SaveWritten(...)` added to the measured
work it reads 1,632,000 bytes, so the test would catch a marker published per frame.

### The defect this task found and fixed
A marker update could be lost for the rest of a run. `File.Move(..., overwrite: true)` over a file that
anything has open throws `UnauthorizedAccessException`, not `IOException`, so the first read of a marker by
anything at all - the next start's own scan, a tool, a test - aborted that write, and with writes coalesced the
marker then stayed as it was. Seen as 1 smoke run in 3 reporting a killed run with no way back; proved in
`Publish_WhileSomethingIsReadingTheMarker_StillReachesTheFile`, which fails against the old code. The write now
waits a quarter of a second for the reader to let go, and then takes the name away and moves into it; the
engine's own read of a marker shares it for replacing so that a scan never costs a live run its marker.

### Evidence
`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 131.0s (build 46.5s, fast tests 79.4s, guard scan 5.1s),
with no new notes. 77 tests in `Economicon.Reports.Tests`, 26 in `CrashSmokeTests`. The kill tests were run
six times in a row green after the fix (one in three failed before it). One test per acceptance:
`Write_AsARunStarts_LeavesOneMarkerHoldingWhatThatRunsReportIsMadeOf`,
`Publish_FromTheThreadTheRunIsOn_WritesTheMarkerOnAnotherThread` and
`AGuardWatchingARunThatIsWell_PerFrameAndPerTick_AllocatesNothing` (1);
`Run_KilledByItsProcessId_IsReportedByTheNextStartFromWhatIsOnDisk`,
`Install_AfterARunThatWasKilled_WritesAReportFromWhatThatRunLeftOnDisk` and
`Install_AfterARunThatWasKilled_PutsTheEndOfThatRunsLogInTheReport` (2);
`Run_ThatEndedProperly_LeavesNothingForTheNextStartToReport`,
`Run_ThatCrashedAndLeftAReport_LeavesNothingForTheNextStartToReport` and
`Install_TwiceAfterOneRunThatWasKilled_ReportsItOnlyOnce` (3);
`Run_KilledWhileAnotherIsStillGoing_IsTheOnlyRunTheNextStartReports`,
`Install_WhileAnotherRunIsStillGoing_ReportsNothingAndLeavesThatRunsMarkerAlone`,
`Install_WhereAMarkerCameFromARunOnAnotherMachine_LeavesItAloneAndSaysSo`,
`Install_WhereAFileIsNoMarkerThisBuildCanRead_LeavesItAloneAndSaysSo` and
`Claim_OfOneMarkerByTwoStarts_IsWonOnceAndLeavesTheOtherNothing` (4).

**Looked at, not only tested.** Started a run that waits to be killed, killed it from outside by its process
id, and ran the next start: it printed "A run did not end properly. Its report is in ..." and "The way back
from it is ...", left one report folder holding `crash.json` and `log.jsonl`, and took the marker with it. The
manifest held `uncleanExit: true`, `error: null`, `thread: null`, `tick: null`, the game's version, the
machine, the way back, and `recentLog: { file: "log.jsonl", bytes: 798 }`; the log beside it held the seven
ticks the killed run had written.

**Routine choices** (one line each). The machine a marker names is the first half of a SHA-256 of the
machine's name, not the name: a report is a file the owner may send on and the marker sits in the folder
reports go in. A start takes a marker on by moving it aside, which the operating system lets one caller win,
so two starts at once never report one run twice. `CrashManifest` and the marker share what they both hold
(`ReportJson`, `EngineBuild`) rather than each writing the pack list and the machine its own way; the engine
a report names now travels in the marker, so a report found by a later build still names the build that was
running. A marker of another machine or of a shape this build cannot read is left where it is, because it is
not this build's file to remove.

**Notes for review, with reasons.** One, and the same file earlier tasks changed:
- `src/Economicon.Reports/PublicAPI.Unshipped.txt`: the guard's new public surface - what the run writes its
  log to, the runs this start found had not ended, and the markers it left alone - which a game reads on start.

**Changed tests, with reasons.** None removed or weakened. `RunningCommand.Dispose` now waits for the program
it killed to go, because a killed program still holds its files open and a test that cleans up the folder it
was working in cannot have that; `RunningCommand.KillByProcessId` is new, which is how a test kills its own
child as anything outside it would.

**Follow-ups noticed (not tasks).**
- A marker this build cannot read, or one from another machine, is recorded at every start from then on.
  T6 bounds the number of reports; the same thought applies to such markers.
- A start that writes a report and then dies before deleting the marker it claimed leaves a `.claimed` file
  nothing reads again. Litter only: it matches no marker and no report.
- The marker holds no command log, so a report of a killed run can never be replayed. The command log of a
  recording run is in its run folder; T8 or a later goal could name it in the marker.
- The report of a run that did not end holds no time of its own beyond the stamp in its folder name.

## 2026-12-24 - T6: Keep reports private and their number bounded

Everything a report holds now passes through one place that takes private text out of it (`PrivateText`):
the temporary folder and the home folder of the person at the PC, the name they are signed in as, the name of
the machine, and any secret the run handed over (`CrashGuard.KeepOutOfReports`, for a control listener's
token). Values go through it as strings, before the manifest turns them into JSON; the log beside the manifest
and the copy of the commands go through it as bytes while they are written (`WithoutPrivateText`), because
neither is the report's own text and a run may have logged anything. A folder is replaced by a name of its own
(`<home>`, `<temp>`) rather than removed, so a report still says where a save was and a reader on that machine
puts the folder back (`ReportedPath.OnThisMachine`). The reports folder is now bounded: every start removes
the oldest reports beyond twenty and counts what it did not write (`ReportsInTheFolder`, on
`CrashGuard.Reports`), and the smoke program prints that line so it can be seen from outside a process until
econ reads the folder itself (T8).

### Decision: how a report is kept free of private text (T6, 2026-12-24)
**Options:**
- *Write only fields known to be safe.* It covers what the engine itself puts in a report and nothing else.
  Proved insufficient by looking at a real report: the stack trace of a run built in this worktree held the
  home folder of this PC for every frame, because a build leaves the file and line of its own machine in the
  assembly, and an error message from the file system quotes the path it failed on. Neither is a field anybody
  chose to write.
- *Replace the known private text in everything the report holds (chosen).* One list, read from the machine
  while the process is still well, applied to every string the manifest writes and to every byte of the
  evidence beside it. It covers the text the engine never saw coming - a stack trace, an error message, a log
  line, a mod's own version string - and it is the only approach that can say "no file of this report holds
  this" rather than "no field of it does".
- *Leave it to the runtime's own report.* .NET can write a crash dump, and Microsoft documents exactly one
  dump type, `Triage`, that "removes personal user information, such as paths and passwords"; the default,
  `Heap`, is "all memory except for mapped images". A dump is a file for a debugger, not something an agent
  or the owner reads, and the two larger types are the opposite of private.

**Sources:** https://learn.microsoft.com/en-us/dotnet/core/diagnostics/collect-dumps-crash (the dump
variables, their defaults - `DOTNET_DbgEnableMiniDump` is `0` - and what each dump type holds), and the
experiment in this entry: a real crash of `Economicon.CrashSmoke` on the frame thread, whose report held this
PC's home folder in two places before the replacement and in neither after it.

**Chosen:** Replace the known private text everywhere, with the folders named rather than cut. A field nobody
redacted is then a bug in one place instead of a hole in a list: the rule is that everything a manifest writes
goes through `PrivateText`, with no exception - the marker a run leaves is not a report and passes
`PrivateText.NothingToReplace()`, which says so where it is written.

**What .NET's own dump option does here:** documented above and left off. Nothing in the repo sets
`DOTNET_DbgEnableMiniDump`, `DOTNET_DbgMiniDumpType`, `DOTNET_DbgMiniDumpName` or `DOTNET_EnableCrashReport`
(checked by searching the repo), so the runtime writes no dump; the reasoning is in questions.md, A8.

### How many reports are kept, and why twenty
A report is the manifest - about 1.2 KB for a crash with a stack - and at most 256 KiB of the run's log
(`CrashReport.LogBytesKept`, questions.md A4), plus the copy of the command log where the run was recording.
Twenty of them is therefore at most a few megabytes of logs and the crashes of many sittings, which is far
more than anyone reads at once and little enough that nobody has to go and find them. The oldest go first, by
the stamp in the folder's name, which is the order the names sort in; the number is
`ReportsInTheFolder.HowManyAreKept` (questions.md A7).

### What is removed, and what is only counted
Only a folder whose name is one this engine writes - `crash-`, a fixed-width stamp and six hexadecimal digits
- is removed, and by the name alone, not by the manifest inside it: a run that died before it could finish its
report left a folder of this engine's all the same, and that is exactly the litter worth removing. Everything
else in the folder is counted in `Reports.NotTheEngines` and left where it is, because a game may point its
reports at a folder it keeps other things in and a report folder of a shape a later build writes must outlive
a start by an earlier one. A folder that will not go stays counted as kept, and the next start tries again.

### The defect this task found and fixed
A path the run wrote with the other separator was left absolute. The folders are read from the system, which
on Windows answers them with backslashes, and both separators are separators there: a save handed over with
forward slashes - which is what this worktree's own shell and any command line produce - matched the user name
alone and stayed an absolute path in the report. Seen by looking at a real report, not by a test; proved by
`Write_WhereTheRunNamedItsSaveWithTheOtherSeparator_StillNamesItUnderAFolder`, which fails against the code
before the fix. Each folder is now searched for with either separator, and for the byte scan also in the form
a JSON string holds it in, where every backslash is written twice.

### Evidence
`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 150.7s (build 61.6s, fast tests 78.5s, guard scan 10.4s),
with no new notes. 91 tests in `Economicon.Reports.Tests`, 28 in `CrashSmokeTests`. One test per acceptance:
`Write_ForARunWithTheNameOfThePersonAtThePcInReach_HoldsItInNoFile`,
`Write_ForARunWithItsHomeFolderInReach_HoldsItInNoFile`,
`Write_ForARunWithTheNameOfTheMachineInReach_HoldsItInNoFile` and
`Write_ForARunHoldingAControlToken_HoldsItInNoFile`, each searching every file of a report written from a run
that had that text in its log, in the message of its error and in the commands it was recording, plus
`Run_ThatCrashes_LeavesNoNameOrFolderOfThePersonAtThePcInItsReport` over what a real process leaves (1);
`Write_AReportMovedSomewhereElse_StillReadsEverythingItNames`,
`Write_WhereTheRunNamedItsSaveWithTheOtherSeparator_StillNamesItUnderAFolder` and
`Write_ForARunWithItsHomeFolderInReach_NamesItAsTheHomeFolderInstead` (2);
`TheCrashReportCode_ReachesNoTypeThatCanSendAnything` and
`TheCrashReportCode_IsBuiltAgainstNoAssemblyThatCanSendAnything`, which read the built assembly's own
metadata - every type and assembly it references - rather than the code, and each first check that the reading
really sees what the assembly reaches, so that finding nothing means nothing is there (3);
`Install_WithMoreReportsThanAreKept_RemovesTheOldestAndNoOthers`,
`Install_WithFewerReportsThanAreKept_RemovesNone`,
`Install_WithSomethingInTheFolderTheEngineDidNotWrite_CountsItAndLeavesItAlone` and
`Start_WithMoreReportsThanAreKept_RemovesTheOldestAndSaysSo` over a real process (4). Two more cover the part
of the byte scan that is easy to get wrong: `Write_WhereAPathIsSplitBetweenTwoWrites_StillReplacesIt` and
`Write_WhereTheLastBytesLookLikeTheStartOfAPath_WritesThemAllTheSame`.

**Looked at, not only tested.** Put twenty-two report folders and a folder of my own in a reports folder and
crashed `Economicon.CrashSmoke` on the frame thread into it: it printed "Reports in the folder: 20 kept, 2
removed, 1 not the engine's", left the folder of my own and the twenty newest reports alone, and wrote its own
report beside them. Its manifest named the way back under `<home>` and every frame of its stack under `<home>`
too, with no user name, home folder or machine name anywhere in either file; the log beside it was still seven
whole lines of JSON, each one parsing.

**Notes for review, with reasons.** One, and the same file earlier tasks changed:
- `src/Economicon.Reports/PublicAPI.Unshipped.txt`: the secret a run hands over
  (`CrashGuard.KeepOutOfReports`), the reader's side of a path a report names (`ReportedPath`), and what a
  start made of the reports it found (`CrashGuard.Reports`, `ReportsInTheFolder`) - all three read by a game
  or a tool outside the engine.

**Changed tests, with reasons.** None removed or weakened. Three expectations changed because this task
changes that behaviour, each now asserting the path resolves back rather than asserting a raw one:
`Install_AfterARunThatWasKilled_WritesAReportFromWhatThatRunLeftOnDisk` and
`Write_ForARunWhoseCommandLogCannotBeCopied_SaysWhyAndStillHoldsEverythingElse` in
`Economicon.Reports.Tests`, and the three save assertions in `CrashSmokeTests`.

**Routine choices** (one line each). `CrashGuard` was 2 lines over the 400-line limit, so what a run says on
its way out moved to `LastWords`, which is the one piece of it that owes nothing to the guard's state. A
report's own files now report the length they came to on disk rather than the length that went in, because a
replacement makes them shorter or longer and what the manifest says about a file should be what a reader
finds in it. The smoke program says what the tidying did only when there was something to do, so a start that
found nothing stays as quiet as it was.

**Follow-ups noticed (not tasks).**
- A marker this build cannot read, or one of another machine, is counted in `NotTheEngines` at every start and
  never removed. That is right - it is not this build's file - but a folder shared between machines collects
  them.
- A start that writes reports for runs that did not end may leave the folder holding more than twenty until
  the next start, since the tidying runs before them.
- `PrivateText.ReplacedIn` makes a string per field it changes, in a process that may be out of memory. The
  manifest's own buffer is preallocated for the same reason; this is the one part of writing a report that is
  not.
- The engine's own log writer could keep private text out of the log file itself, not only out of the copy a
  report holds. Out of this goal: the log file is the run's own and never leaves the PC on its own.

## 2026-12-24 - T7: Name the mod an error came from, and let a mod add its own lines

A crash report now says which mod an error was raised in, lists every mod its stack passed through, and
carries the lines each mod wrote about itself. A run publishes what the report needs through
`CrashGuard.ModsInTheRun`: one `ModInTheRun` per module it loaded, each with the pack's id and version, the
module's id, a type of the mod's own assembly, and the mod's own report-lines method. A module declares
those lines by overriding `IModule.WriteCrashReportLines`, which is the same public module API the base game
registers through, so nothing here is reachable only by the engine.

The manifest gained three fields, after `error`: `modThatRaisedIt` (the pack id, version and module, or
null), `modsInTheStack` (the same shape, innermost first, once each) and `modLines` (per mod: what it wrote,
how many characters were cut, and why there is no more). The format version stays 1: fields were added, none
moved or went. A report of a run that did not end writes null and two empty lists - that process is gone and
there is nobody left to ask.

### Decision: how a mod is found from an error (T7, 2026-12-24)
**Options:**
- *The assembly behind each stack frame (chosen).* `new StackTrace(error).GetFrames()`, then
  `frame.GetMethod()?.Module.Assembly`, compared against the assembly each mod's handed-over type is in. A
  pack's code is loaded into a context of its own (`src/Economicon.Mods/PackAssemblies.cs:17`), so two packs
  shipping one file are two assemblies and each is named as itself - which the loader's own tests already
  care about (`testmods/TestMod.Rebuilt.One`, `.Two`).
- *The load context each frame's assembly is in.* One step further and it would name a pack's private
  libraries too, but it makes a second project name the runtime's assembly loading, which
  `tests/Economicon.Quality.Tests/AssemblyLoadingStaysInTheLoaderTests.cs:18` keeps to the loader alone, and
  it names the pack that lent a library rather than the pack that called it. Tried first, and dropped when
  that test failed on it.
- *The module the world says was running.* `WorldFault.Module` (`src/Economicon.Sim/WorldFault.cs:13`) is
  already there and needs no stack at all, but it only knows a failure inside a tick: a mod's own thread, its
  loading and its setup would name nobody.

**Sources:** the repo's own loader and quality rule, at the lines above;
https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.stackframe.getmethod (its
`RequiresUnreferencedCode` says "Metadata for the method might be incomplete or removed. Consider using
DiagnosticMethodInfo.Create instead");
https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.diagnosticmethodinfo (the trim-safe stand-in
carries `DeclaringAssemblyName`, `DeclaringTypeName` and `Name` - names only, no assembly, so it cannot tell
two packs' copies of one file apart). The experiment: a test loads one mod file into two load contexts and
the report names each as itself
(`Write_ForAnErrorWhoseStackPassesThroughTwoMods_NamesTheOneItWasRaisedIn_AndKeepsBoth`).

**Chosen:** The assembly behind each frame, walked innermost first and through the errors inside the error,
because the engine hands a failure on wrapped in what it was doing and the raise is in the error at the
bottom of that chain. The first mod found is the one it was raised in, so one ordered list answers both
questions the task asks.

### What a trimmed build does with this
The native build games ship as loads no pack code at all: `PackCodeSet` makes no load context when
`RuntimeFeature.IsDynamicCodeSupported` is false (`src/Economicon.Mods/PackCodeSet.cs:32,59`), and such a run
refuses every pack that carries code. So a run whose frames the trimmer stripped has no mods to name, and the
walk finds nothing because there is nothing to find. That is why the one suppression below is sound.

### Evidence
`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 123.7s (build 25.2s, fast tests 91.1s, guard scan 7.0s),
with two new notes, both answered below. Nine tests in `ModsInAReportTests`, one per acceptance item:
`Write_ForAnErrorRaisedInAModsCode_NamesThePackItCameFromAndTheModule` (a module of a mod loaded from its
file, registered into a world, raising from a tick) and
`Write_ForAnErrorNoModsCodeIsIn_NamesNoMod` (1 and 2);
`Write_ForAnErrorWhoseStackPassesThroughTwoMods_NamesTheOneItWasRaisedIn_AndKeepsBoth` and
`Write_ForAnErrorWithAModsOwnErrorInsideIt_NamesTheModTheInnerOneWasRaisedIn` (3);
`Write_ForAModThatAddsItsOwnLinesThroughItsModule_HoldsThemAgainstThatMod`,
`Write_ForAModWritingMoreThanAReportHoldsOfOne_KeepsTheBoundAndSaysWhatWasCut`,
`Write_ForAModWhoseLinesNeverCome_SaysSoAndStillHoldsEverythingElse` and
`Write_ForAModThatAddsNoLines_HoldsNoneForIt` (4);
`Write_ForAModWhoseLinesThrow_RecordsItAgainstThatModAndWritesTheNextModsLines` (5).

**Looked at, not only tested.** Read the manifest of a report written from a world whose mod threw on a
tick: the stack begins `at TestMod.Throws.Jams.Now()` and `modThatRaisedIt` is
`{"id": "testthrows", "version": "1.4.0", "module": "testthrows:jamming-till"}`, with the same entry as the
one line of `modsInTheStack`. Read another whose first mod threw while writing its lines: `modLines` holds
that mod with `"notWritten": "the till has no paper"` and the next mod with its line in full, and the error
is complete beside them. Then crashed `Economicon.CrashSmoke` on the simulation thread for real: it reported
tick 7, named no mod and left both lists empty, which is what a run with no mods must leave.

**Notes for review, with reasons.** Two new:
- `src/Economicon.Reports/ModsInTheStack.cs:70`, `UnconditionalSuppressMessage` for IL2026 on
  `StackFrame.GetMethod()`: the method behind a frame is the only way to the assembly it was built from, and
  the trim-safe stand-in gives names and no assembly. A trimmed build loads no pack code, so it has no mods
  to name (see above); the justification on the attribute says so and points here.
- `tests/Economicon.Reports.Tests/Economicon.Reports.Tests.csproj:11`, `IsAotCompatible` cleared: the mod
  tests load a mod's assembly from its file and reach a type of it by name, which is what the pack loader
  does and what the trim and ahead-of-time analysers refuse. A test assembly is never trimmed and never
  published ahead of time; the loader the engine ships stays under the analysis.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: one line, `IModule.WriteCrashReportLines`, the public module
  API a mod adds its report lines through.
- `src/Economicon.Reports/PublicAPI.Unshipped.txt`: `ModInTheRun` and `CrashGuard.ModsInTheRun`, which a game
  or a host hands the run's mods over through.

**Changed tests, with reasons.** None removed, skipped or weakened. `AWorldToRecord` is now `AWorldToRun` and
takes the modules to build with, because a second test needs a world whose tick throws and not a recorded
one; `RecordedRunTests` follows the rename and is otherwise untouched. `AShortLimit` in `CrashReportTests`
names the new share of the time limit.

**Routine choices** (one line each). Gathering a mod's lines moved out of `CrashReport` into `ModsOwnLines`,
because the file would have gone past the 400-line limit. `InnerErrorsOf` moved out of `CrashManifest` into
`InnerErrors`, because the walk for a mod reads the same chain the manifest writes and neither should keep a
copy of the rule. A mod that wrote nothing, cut nothing and threw nothing gets no line in `modLines`: it is
already in the report's list of what the run had loaded.

**Follow-ups noticed (not tasks).**
- No host hands the guard its mods yet: `CrashGuard.ModsInTheRun` is published by a run, and the only run in
  this repo that installs a guard is the smoke program, which loads no packs. The host task (T9) is where a
  real game's list comes from; a game repo does it through the same property.
- A frame of a pack's private library names no mod on its own (the frame below it, the pack's own call,
  does). Covering it would mean handing over every assembly a pack loaded, which the loader already lists in
  `CodePack.Hashed`.
- A mod that holds the lines thread past its share stops the mods after it from being asked. A reader sees
  the mods that answered and the one that held it up, and nothing about the rest.

## 2026-12-24 - T8: List and read reports from econ as JSON

`econ` gained a `report` verb with two halves. `econ report list` prints every report a folder holds,
newest first, each with its id, the time its name carries, whether the run ended properly at all, the error
in one bounded line and the mod it was raised in, under a total and with `--limit` and `--skip` for paging.
`econ report read <id or folder>` prints one report whole: the manifest word for word, the records of the
run's own log up to `--log-records` (the last ones, nearest the crash), and the paths and sizes of every
other file in the folder rather than their bytes. Both print source-generated JSON with `--json` and text
without it, both draw nothing, and `--reports <folder>` points either at a game's own reports folder.

The reading side of a report folder is the engine's: `ReportOnDisk.In`, `.Named` and `.At` answer which
folders in a reports folder this engine wrote, where they are and when, and `ReportOnDisk.FormatVersion` is
the shape this build reads. `econ` opens the manifest through those and knows no file name of a report.

### Decision: how much of a manifest the verb takes apart (T8, 2026-12-24)
**Options:**
- *Pass the manifest on word for word, read five fields out of it (chosen).* `econ report read` prints the
  manifest as a nested object of its answer and takes nothing apart; the listing reads only
  `formatVersion`, `uncleanExit`, `error.type`, `error.message`, `modThatRaisedIt` and `recentLog.file`
  (`src/Economicon.Cli/WhatTheManifestSays.cs`). A field a later build adds to the manifest reaches a
  reader with nothing here changing - which T7 showed is the live case, since it added three fields to a
  shape that stayed version 1.
- *Mirror every field of the manifest in records of the verb's own.* The whole manifest as typed records
  (engine, facts, machine, the error chain, the mods, the mod lines), serialized by the generated writer
  like every other verb's answer. It reads the same from outside, and the generator proves each field is
  there; but it is the manifest's shape written down a second time, and a build whose writer gained a field
  would print a report with that field silently missing.

**Sources:** the repo's own writer of this shape (`src/Economicon.Reports/CrashManifest.cs:34`, written by
hand with `Utf8JsonWriter` because a failing process may not reflect over a type - questions.md, A2) and
T7's own change to it (progress.md, 2026-12-24), which added `modThatRaisedIt`, `modsInTheStack` and
`modLines` without raising the version;
https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonelement (a `JsonElement` is written as
the value it holds, which is what lets a generated writer carry one without reflecting over anything).

**Chosen:** Pass it on. The manifest is a file this engine writes and documents, and the verb's job is to
hand it to a reader, not to restate it; the five fields the listing needs are the only ones it reads, and
`WhatTheManifestSays` is the single place that names any of them.

### Evidence
`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 620.4s (build 237.5s, fast tests 318.8s, guard scan
63.7s; the owner's PC was 54% busy during it, so those times are the PC and not the work), run again after
the two fixes below. 23 tests in `ReportCommandTests`, 8 in `ReportOnDiskTests`, 9 in
`EconReportProcessTests` and 2 more in `WithoutSdlTests`, one acceptance item at a time:

- the verb, its help and its codes: `Report_GivenSomethingThatIsNoCommandLine_PrintsItsUsage` (ten command
  lines), `Help_NamesEveryExitCodeTheVerbsOwnUsageWrites`, the four new rows of `EveryExitCodeTests`, and
  `ReportList_WithSdlUnloadable_ListsTheReportsFolder` with
  `ReportRead_WithSdlUnloadable_ReadsInTheReportsFolder` in the project that makes SDL unloadable;
- the listing: `ReportList_WithTheReportsOfTwoRuns_PrintsTheNewestFirstWithWhatEachRunCameTo`,
  `ReportList_AskedForOneReportPastTheFirst_PrintsThatPageAndTheTotal`,
  `ReportList_WithADamagedReportAndAnUnfinishedOne_ListsThemBothAndSaysWhatIsWrong`,
  `ReportList_WithoutJson_PrintsTheTotalAndOneLineAReport`, and `ReportOnDiskTests` for the order reports
  come in and the time in a report's own name;
- the read: `ReportRead_ByTheIdOfAFinishedReport_GivesTheManifestTheWholeErrorChainTheLogAndTheOtherFiles`,
  `ReportRead_ByTheFolderOfAReportCarriedOffSomewhereElse_ReadsItThere`,
  `ReportRead_AskedForFewerLogRecordsThanTheReportHolds_GivesTheLastOfThemAndCountsTheRest`,
  `ReportRead_OfAReportTheRunNeverFinished_SaysSoAndStillNamesWhatReachedTheFolder`;
- the process tests, on the reports of real crashed processes (`Economicon.CrashSmoke` crashes, the built
  `econ` reads what it left): the nine in `EconReportProcessTests` cover an empty reports folder, two runs'
  reports, a page of them, a report folder moved elsewhere, an id no report has, a damaged manifest
  (refused on the read, still listed), a report whose run never finished it, and a manifest nothing can
  open.

**Looked at, not only tested.** Crashed `Economicon.CrashSmoke` on the simulation thread for real and read
what it left with the built `econ`. `report list` printed one line: the id, `2026-12-24 18:04:07Z` and
`System.InvalidOperationException: The till would not open on the simulation thread.`. `report read --json
--log-records 2` printed one line of JSON holding the manifest as the file has it (tick 7, thread
simulation, the stack with the home folder replaced), `log.jsonl` with its path and 798 bytes, and 7 log
records of which the last two were shown with `notShown` 5. `econ help` lists the verb with its five
options and four codes, and the formats list now names `crash.json` beside its new document.

### Two things that look found, both fixed with a test
- A folder name a shell completes ends in a separator, and the file name of such a path is nothing at all:
  `econ report read crash-20261224-180407-d0a799/` answered "no crash report". Both `Named` and `At` now
  trim that separator (`NamedOrAt_WithTheSeparatorAFolderNameMayEndWith_StillAnswersThatReport`).
- A manifest naming its log file outside the report folder would have been read from wherever that path
  reached: a report may be sent here by anyone, so a log that is not a plain file of the report's own
  folder is now not read at all and the reader is told why
  (`ReportRead_OfAManifestNamingALogOutsideTheReport_ReadsNoRecordsAndSaysSo`).

**Notes for review, with reasons.** No new ones from this task.
`src/Economicon.Reports/PublicAPI.Unshipped.txt` gained `ReportOnDisk` and its three finders: the engine's
own way to find a report on disk, which `econ` reads reports through and a game's own crash screen would
reach the same way. The manifest's shape constant moved from `CrashManifest.FormatVersion` to
`CrashManifest.Format`, which is how every writer of a file the engine ships declares its own, so that
`econ help` advertises this format beside the others (`docs/formats/crash-report-file.md`, new).

**Routine choices** (one line each). `--limit` and `--skip` over `--from`, because `econ content`'s
listings already read that way and this listing is of the same kind. One page holds twenty reports, which
is every report a folder keeps, so the usual listing is the whole of it. The last log records rather than
the first, because the run was logging up to the moment it crashed. A damaged manifest is a usage error and
one nothing can open is an engine error, as a replay this build cannot read is the first and a snapshot
that cannot be read at all is the second. A report whose run never wrote the manifest is read as ok with
`finished` false, because that is an answer about the run and not a failure of the asking. `--limit` and
`--skip` beside a read, and `--log-records` beside a listing, are refused rather than passed over, as
`econ content` refuses an option that belongs to another of its halves. The folder naming moved out of
`CrashReport` into `ReportFolderName` because reading a report's name back put that file over the 400-line
limit.

**Follow-ups noticed (not tasks).**
- The verb's JSON escapes `+` and `<` the way every other verb's `--json` does, so the manifest reads less
  plainly inside the answer than it does in the file, which is written with relaxed escaping.
- The read prints the saved path as the report holds it, with the home folder replaced; `ReportedPath`
  would turn it back into a path a reader can open, at the cost of putting the home folder on the output.
- Nothing lists the runs that are still going (their markers): a marker is not a report until a start turns
  it into one, and that is what `econ report list` is about.

## 2026-12-24 - T9: Tell a game on start that the last run crashed, and crash the sample on purpose

`origin/main` was merged first (three conflicts, all in lists: the solution and the CI project list each
gained this goal's projects beside the control tests `main` brought, and `econ`'s format list needed both
usings). Then three things.

**A crashed run leaves its marker naming the report it wrote.** Until now a run that reported itself removed
its marker, so nothing on disk told the next start that the run before it had crashed: only a run that was
killed left a trace. A crash now writes the marker one last time with the folder its report went in
(`RunMarkerFile.ItReportedItselfIn`), and a start that finds such a marker offers that report as it is and
writes no second one (`MarkersLeftBehind`). The marker gained one field, `report`; the shape stayed version
1, as T7's three fields did. A marker whose report has since been removed is left as a line in
`MarkersIgnored` naming the folder that went. Markers are also no longer counted among the things in the
reports folder the engine did not write (`RunMarkerFile.IsOne`), which otherwise made every start after a
crash say "1 not the engine's" about the engine's own file.

**The host's part.** `SimulationDriver.Crashes.cs` holds it: the simulation thread's own catch tells the
guard the world has broken before the fault is published, so a save the frame writes in between is not
recorded as a way back, and marks the failure with the thread it came from. The frame finds the fault on its
next frame, as it always did, and `CrashGuard` names the thread the mark says rather than the frame that
caught it (`ThreadAFailureCameFrom`, `CrashGuard.ThreadItCameFrom`). A chunk that threw on a worker still
wins over the mark, being the nearer thread. `StartSimulation` takes the guard; a host given none keeps the
fault for the frame exactly as before. `HowTheLastRunEnded` is the one surface a game reads on start: whether
the run before it ended badly, its report folder and the save to go back to, as the newest of the runs a
start found.

**The sample.** `--reports <folder>` installs a guard, says what the run before it came to, and runs the
whole frame thread through the guard; `--crash frame|simulation|job-worker` fails on purpose on that kind of
thread at tick 2, having saved a real world at tick 1 and told the guard
(`TheWayBack`, `CrashOnPurpose`, `TheCrashGuardOfTheSample`). The run also publishes its own version, its
packs in order and the graphics device and driver, which only a host knows. A run that names no reports
folder does none of this.

### Decision: how a start learns that the run before it crashed (T9, 2026-12-24)
**Options:**
- *The crashed run leaves its marker naming its report (chosen).* One field on a file that already exists for
  exactly this question - "did the run that wrote this end properly?" - and one branch where a start reads it
  (`src/Economicon.Reports/MarkersLeftBehind.cs:78`). It covers both kinds of bad ending through one path, so
  `CrashGuard.RunsThatDidNotEnd` and the start-up answer built on it need no second list. A clean exit still
  removes the marker, so the answer is about the last run and not about any crash ever.
- *A file in the reports folder naming the newest report a start has already offered.* No change to the
  marker, but a second piece of state with its own name, its own shape and its own removal rules, and two
  places a start has to agree with itself about what "already offered" means.
- *Read the newest report in the folder and offer it.* Nothing new on disk at all, but a game would offer the
  same crash at every start for as long as the report is kept: nothing on disk says which runs since then
  ended well.

**Sources:** the marker's own design, read in this session
(`src/Economicon.Reports/RunMarker.cs:11`, which states that a start writes one and a normal exit removes it,
and `src/Economicon.Reports/RunMarkerFile.cs:160` for where the crash path removed it); and two real runs of
the sample on this PC, which is what settled it: a run crashed on the frame thread left
`crash-20261224-185245-1f3d52` and its marker, and the next run printed "The last run crashed. Its report is
in ..." with the way back, having written no report of its own.

**Chosen:** the marker. The question it answers is the one the marker exists to answer, and the alternative
that needed no new state could not tell the last run from an older one.

### Evidence
`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 152.0s (build 59.9s, fast tests 84.6s, guard scan 7.4s;
other programs used 32% of this PC during the tests, so the 3s fast-test limit was not judged). The slow tests this
task added were run on their own: 7 in `SampleSceneCrashTests`, which crash a real hosted game.

- the host's part: `StartSimulation_WithAGuardAndAWorldThatBreaks_KeepsTheSaveFromBeforeItAsTheWayBack`
  (the way back after a crash is the save from before it), `NextFrame_AfterTheWorldBroke_FailsWithAnErrorMarkedAsComingFromTheSimulation`,
  the four `TheRunBefore_*` tests, and `NextFrame_FrameAfterFrameWithAGuardInstalled_AllocatesNothing` (0
  bytes per warmed frame with a guard installed, 10 warm-up and 64 measured frames);
- the marker: `ItReportedItselfIn_AfterTheRunWroteItsOwnReport_LeavesAMarkerNamingThatFolder`,
  `Publish_AfterTheRunReportedItself_LeavesTheMarkerNamingTheReport` (nothing the run published before the
  crash is written over it), `Install_AfterARunThatReportedItself_OffersThatReportAndWritesNoOther`,
  `Install_AfterARunWhoseOwnReportHasGone_OffersNothingAndSaysWhichFolderWent`,
  `Install_WhereARunLeftItsMarker_CountsItAsNoneOfWhatTheEngineDidNotWrite`, and in a real process
  `Run_ThatCrashed_IsOfferedByTheNextStartWithTheWayBackFromIt`;
- the hosted game: `Run_AskedToFailOnAThread_EndsWithAnEngineErrorAndAReportNamingThatThread` for the frame,
  the simulation and a job worker; `Run_AskedToFail_LeavesAReportHoldingWhatTheRunWasAndWhatItWasDrawingWith`;
  `Run_StartedAgainAfterItFailed_SaysTheLastRunCrashedAndWhereTheWayBackIs`;
  `Run_WithNoReportsFolderAtAll_DrawsItsSceneAndSaysNothingOfAnyCrash` and
  `Run_WithAGuardAndAPictureItCannotWrite_RefusesItWithNoReportAtAll` for a game that asks nothing of the
  guard and for a failure the program answers itself;
- the command line: five cases in `SampleSceneArgumentsTests`.

**Looked at, not only tested.** Crashed the sample for real on each kind of thread and read what it left.
`--crash job-worker` left a report naming thread "job worker", tick 2, game `1.0.0+c0ae97ef`, packs `sample`
and `sample.scene` at 1.0.0, machine "AMD Ryzen 9 9950X3D ... 16 logical processors" with graphics device
"NVIDIA GeForce RTX 3090" and driver "direct3d12", an error chain whose inner message was "The sample was
asked to fail on the job worker.", and the way back as the save written the tick before. Exit code 3. Started
again, the sample printed "The last run crashed. Its report is in ..." and "The way back from it is ..." and
left the folder holding that one report.

**Notes for review, with reasons.** `src/Economicon.Host/PublicAPI.Unshipped.txt` gained
`HowTheLastRunEnded` and the guard parameter on `StartSimulation`: the host's two new public surfaces.
`src/Economicon.Reports/PublicAPI.Unshipped.txt` gained `ThreadAFailureCameFrom`, which is how a thread that
keeps its failure for another to find tells the report where it came from. No suppression, no skipped test
and no loosened budget.

**A test rewritten because this task changes that behavior.**
`CrashSmokeTests.Run_ThatCrashedAndLeftAReport_LeavesNothingForTheNextStartToReport` asserted that a start
after a crash says nothing about it, which is exactly what T9 had to change; it is replaced by
`Run_ThatCrashed_IsOfferedByTheNextStartWithTheWayBackFromIt`, which asserts the new behaviour and still
asserts the old one's point, that no second report is written.
`Run_WithASaveInReachOfItsReport_LeavesItByteForByteUnchangedAndWritesNowhereElse` now ignores the marker
among the loose files, because a crashed run legitimately leaves one.

**Routine choices** (one line each). The sample's crash tick is 2, the save the tick before it, so a report
names a tick the run really reached and a crash always has a way back to offer. A run asked to fail takes no
capture clock, because the clock stops the simulation at the tick a line named and the run has to reach the
one it fails on. A run asked to fail on a job worker starts the simulation with two threads rather than one,
because a chunk can only fail on a worker where there is one to take it. `--crash` without `--reports` is
refused rather than ignored, because a run that fails with nowhere to leave its report is the opposite of
what the switch is for.

**Follow-ups noticed (not tasks).**
- `Publish_WhileSomethingIsReadingTheMarker_StillReachesTheFile` failed once in six runs of the whole fast
  suite on this PC while other programs used a third of it, and passed eight times out of eight on its own.
  Its path is unchanged by this task beyond one method being split in two, so this looks like a race in the
  test rather than in the marker; worth a look before the goal is finished.
- The sample writes its save on the simulation thread, which costs that tick the write. A game would put a
  save on a background job; the sample saves once and only when it was asked to fail, so it is the shortest
  honest demonstration rather than the shape a game should copy.
- The sample's report does not name a content fingerprint: the fingerprint lives in the content load, which
  the sample's look reading throws away. A game that keeps it publishes it in the same facts.
- Only the sample's own printed line shows what a start made of the run before it. `econ` can list and read
  the reports, but nothing asks it "did the last run end badly" - a game's crash screen is where that is
  read, and there is no game with one yet.

## 2026-12-24 - Finish: the full check on this PC

`pwsh -NoProfile -File scripts/check.ps1 -Full` was run here because the goal changed the host's frame path
(workflow doc, *Review once per goal*). It came back RED the first time on one case of T9's own test:
`SampleSceneCrashTests.Run_AskedToFailOnAThread_EndsWithAnEngineErrorAndAReportNamingThatThread("frame")`
expected the report's tick to be exactly 2 and found 4.

**A test expectation changed, with its reason.** The report's tick is the one the simulation had reached as
the report was written (`CrashGuard.Install`, `src/Economicon.Reports/CrashGuard.cs:161`). A run that fails
on the frame thread leaves its simulation advancing until the frame's view sees the tick it watches for
(`CrashOnPurpose.IfTheFrameWasAskedTo`, `tick >= TickItFailsOn`), so in Release on a busy PC the report
rightly names a later tick than the one the frame was asked to fail on. The engine promises the tick the
simulation had reached, not the frame's own; the frame case asserted a tick the code never promised. It now
asserts the tick is at least the one it fails on, and the exact assertion moved to
`Run_AskedToFail_LeavesAReportHoldingWhatTheRunWasAndWhatItWasDrawingWith`, where the simulation thread is
the one that failed and so advances no further - the one case where the tick is exact. The three cases ran
green in Release afterwards (7 of 7 in `SampleSceneCrashTests`, 20s).

## Adversary round 1 (2026-12-24)

**Verdict: FIX FIRST.** Reviewed at `bd18c855`. The review ran the fast check twice in its own worktree (RED
once on `GameHostTests.SampleSceneRecolour_HeldAtAnySpeed_...`, a test `main` brought in `c852ec44` that
passes on its own while other programs used 70% of the PC - a pre-existing load flake, not this goal's; GREEN
the second time), and the slow tier in Release: 316 of 317 passed, the one failure being
`EconProcessTests.InfoJson_...` (`jobThreads` 23 against 15, the test process and its child seeing different
processor affinity outside the agent job), also not this goal's. All seven `SampleSceneCrashTests` passed.

**Findings, and what each became.**

1. *Private text is matched case-sensitively* (`src/Economicon.Reports/PrivateText.cs:105`, `:155`, `:190`,
   `:206`). Windows paths are case-insensitive, so a home folder typed `c:\users\...` reaches the report
   verbatim; the review's probes found the lower-cased home folder in `lastGoodSave`, in a copied log line,
   and a lower-cased machine name in an error message. That is *Done when* "Private by default" unmet on the
   owner's own check path. **New task T11.**
2. *A blocked marker write is dropped for good* (`src/Economicon.Reports/RunMarkerFile.cs:238`, `:250`). When
   a reader holds the marker with `FileShare.Read` or `FileShare.None`, neither move succeeds, the picture is
   deleted and nothing retries, so the run carries a stale marker and a kill after that is reported with the
   previous way back - the defect T5's entry says it fixed. **New task T12**, with the flaky test below.
3. *`Publish_WhileSomethingIsReadingTheMarker_StillReachesTheFile` fails about 2 runs in 10 on its own*, with
   `UnauthorizedAccessException` out of the test's own read helper: Windows refuses to open a name that is
   delete-pending between the delete and the move in `ItTakesTheNameAndMovesIntoPlace`. T9's entry noticed
   this and left it; it is the same window as finding 2. **Folded into T12.**
4. *The sample's report holds no log* (`samples/SampleScene.Run/TheCrashGuardOfTheSample.cs:44`). The one
   hosted game installs the guard with no ring and logs to `Stream.Null`, so the folder the owner is told to
   open holds `crash.json` and nothing else, and "the recent log up to the crash" is proved only by the smoke
   program. **New task T13**, with the sample's missing content fingerprint.
5. *Nothing in `econ` installs a guard* (`src/Economicon.Cli`). goal.md Scope **In** names "catching
   unhandled errors in the host and in `econ run`"; the host half is done, the `econ` half was never planned
   and nothing in progress.md or questions.md says why. `econ report list` reads a default folder nothing in
   `econ` writes to. **New task T14.**

**From the notes, one more task.** A mutation that dropped `CrashGuard.ThreadItCameFrom`'s reading of the
kept mark survived the whole fast check; only the slow `SampleSceneCrashTests("simulation")` caught it.
**New task T15**, one fast test.

**The tick change was checked and stands.** The review read `docs/formats/crash-report-file.md`, which
documents the tick as the one the simulation had reached when the report was written, and found the old
"exactly 2" over-specified and the new "at least 2" right, with the exact assertion kept where the tick is
exact. Nothing papered over.

**Guardrails clean.** No protected path changed, and every "Notes for review" line (the IL2026 suppression at
`ModsInTheStack.cs:70`, `IsAotCompatible` in the Reports test project, the four `.slnf` files, the five
`PublicAPI.*.txt` files) has a reason in progress.md and hides no failure. The review adds one the guard scan
does not print: `tests/Economicon.Quality.Tests/AssemblyLoadingStaysInTheLoaderTests.cs:24` narrowed the ban
on `AppDomain.CurrentDomain` to `.Load`/`.ExecuteAssembly` so the guard could subscribe to the
unhandled-error event (reasoned in T1); it goes in the summary so the owner sees it.

**Follow-ups the review found (not tasks: the goal's own use does not reach them).**
- The manifest's preallocated 64 KiB buffer is outgrown at roughly 250 mods (measured: 54,063 bytes for 200
  mods with a 20,000-line ring and an 8-deep error chain), which would allocate in a dying process - the one
  thing that buffer exists to avoid.
- A command-log copy abandoned for taking too long goes on writing `commands.ecmd` into the report folder, so
  a reader can find a file the manifest does not name.
- `econ report read` passes a manifest through with no size bound (the listing is bounded at 160 characters).
- `CrashGuard.ModsInTheRun`, `CommandLog`, `LogFile` and `KeepOutOfReports` have no caller in the engine or
  the sample, so in this repo no real report names a mod, carries a command log or keeps a token out. T14
  covers the token in `econ serve`; the rest wait for a game.
- `ReportTimeLimit` is internal and the report's other numbers are consts: a game or mod can tune none of them.
- `CrashReport.Write` is not reentrant and says so nowhere; the guard guarantees one caller.
- Measured by the review for scale: a far-larger-than-tested report took 1,050 ms against the 5 s budget, and
  a start with 200 report folders and 50 unreadable markers took 46 ms.
- `--filter TestCategory=Slow` selected all 317 tests in `Economicon.Quality.Tests`, so the category may not
  be narrowing what several progress entries claim it narrowed; worth checking when the tier is next measured.

**The fast tier under a busy PC (2026-12-24, at finish).** Three runs of `scripts/check.ps1` after round 1:
RED, RED, GREEN in 224.9s, with other programs using 83%, 77% and 71% of this PC. Each red run failed a
different timing test that this branch never touched, and each passed on its own afterwards:
`KeyboardInputTests.PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame` (from
`main`, `e9f0e444`; 32 ms on its own) and
`ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole` ("econ serve did
not end"; 984 ms on its own). The review's own worktree saw a third, `GameHostTests.SampleSceneRecolour_...`.
Nothing of this goal's is among them, so no task here - but the fast tier has several tests from `main` whose
waits are too tight for a PC the owner is gaming on, which is worth a goal of its own.

## 2026-12-24, T11: private text is kept out whatever case it was written in

**What changed.** `PrivateText` matched the home folder, the temporary folder, the signed-in name and the
machine name by exact bytes, so anything the run handed over in another case walked straight through. The
final review's probe proved it three ways at once: a lower-cased save path named with the home folder still
in it in `crash.json`, the lower-cased home folder copied into a line of the log beside it, and a lower-cased
machine name left in an error message. Each replacement now carries whether it is matched ignoring case:
`Folder` and `Name` build theirs with `PrivateText.TheSystemIgnoresCase` (Windows and macOS, which is what
.NET compares paths by), `AlsoNever` builds a secret's ordinal, `ReplacedIn` uses each replacement's own
comparison, and the byte scan of a copied file (`Replacement.StartsAt`, `CouldStartAt`) matches a letter of
the English alphabet in either case where the replacement says so.

**Why the comparison differs by platform.** Windows and macOS answer the same folder, the same signed-in
person and the same machine whatever case they are asked for, so private text really does reach a report in a
case the engine never chose; on Linux two cases are two folders and two users, where folding would replace
ordinary words a report is wanted for and keep nothing extra out.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 184.0s (build 35.6s, fast tests 134.3s,
guard scan 14.0s), and no new "Notes for review" line. Six case-differing test cases were each proved to fail
without the fix: `Write_ForARunWithTheNameOfThePersonAtThePcInReach_HoldsItInNoFile`,
`Write_ForARunWithItsHomeFolderInReach_HoldsItInNoFile`,
`Write_ForARunWithTheNameOfTheMachineInReach_HoldsItInNoFile`,
`Write_ForARunWithItsHomeFolderInReach_NamesItAsTheHomeFolderInstead` and
`Write_WhereAPathIsSplitBetweenTwoWrites_StillReplacesIt` failed with the matching restored to ordinal bytes,
and `Write_WhereTheRunNamedItsSaveWithTheOtherSeparator_StillNamesItUnderAFolder("in another case")` failed
with the manifest's string replacement restored to ordinal, reporting the whole upper-cased path where the
report should name a folder. `Write_ForARunHoldingAControlToken_StillHoldsWhatDiffersFromItOnlyInCase` is the
guard the other way: it passes before and after, and fails if a secret is ever folded.

**What I looked at.** Not only the tests. `Economicon.CrashSmoke` was crashed on its simulation thread with
`--save` given the real save path lower-cased, and the report read back with
`econ report read <id> --reports <folder> --json`: the way back comes out named under the home folder's
stand-in, and a case-insensitive search of every file in the report folder for the signed-in name, the home
folder and this machine's name finds none of them.

**Decisions.** Recorded as A14 (case ignored where the system ignores it, a secret matched exactly) and A15
(the byte scan folds a letter of the English alphabet and nothing beyond it, measured at 166 ms against
198 ms over 1.3 MB of log - the scan's time goes on writing, not comparing). Both in questions.md.

**Follow-up noticed (not a task).** A home folder or a name whose case differs outside the English alphabet -
an accented letter, another script - still reaches the copied log, though not the manifest. Nothing in the
repo reaches it, and A15 says what it would take.

## T12 (2026-12-24): A refused marker write is kept and tried again

**What changed.** A write of the run's marker that could not be moved into place is no longer thrown away.
`RunMarkerFile` keeps the picture and the marker's own thread tries it again every 100 ms until whatever
holds the file lets go (`src/Economicon.Reports/RunMarkerFile.cs`). Nothing need be published after it, which
is the whole point: the last thing a run publishes is the one nothing comes after to put right.

**What both the dropped write and the flaky test came from.** A marker is written under another name and
moved into place. The move only succeeds while the file can be replaced, and a holder that shares `Delete`
allows that - which is why the engine's own reads and the review's probes in `FileShare.ReadWrite | Delete`
and `FileShare.Read | Delete` passed. A holder sharing `Read` or nothing allows neither the replace nor the
fallback, which takes the marker's name away and moves the new file into it, because taking the name away is
a delete and a delete needs the same access. Before this task that second failure deleted the picture and
nothing tried again, so a run carried a stale marker and a kill after it was reported with the way back from
before (adversary round 1, finding 2). The fallback is also the window the flaky test fell into: between the
delete and the move the name is delete-pending, and Windows refuses to open such a name with
`UnauthorizedAccessException`, which is not an `IOException` and so escaped the test helper's catch
(finding 3). The fix does two different things about the two: the engine keeps and retries the picture, and
the three test helpers that read a marker while a run writes it answer none for that exception as they
already do for every other read that cannot be made.

**A write that threw is not retried.** Only "could not be moved into place" is kept. A folder that cannot be
made or a disk with nothing left on it would refuse the next write the same way, and retrying would wake the
marker's thread for the whole of a run's life to no end; `Write_WhereTheReportsFolderCannotBeMade_...` still
passes.

**Tests.** `Publish_WhileTheMarkerIsHeldSoNothingMayReplaceIt_ReachesTheFileOnceTheHoldGoes`
(`FileShare.Read` and `FileShare.None`) holds the marker, publishes a new way back, waits until the write has
been tried a second time under the hold - the count comes from the file-opening seam the type already takes -
lets go, and finds the marker holding what was published. It fails on the first assertion without the fix.
`Run_KilledAfterPublishingAWayBackWhileItsMarkerWasHeld_IsReportedWithThatWayBack` proves the same through a
real killed process: a new `publish-when-told` run of `Economicon.CrashSmoke` publishes nothing until a test
tells it to, the test holds its marker shared for reading alone, tells it, waits for one write to be made
under the other name and refused, lets go, waits for the marker to hold that way back, and kills the run; the
next start's report names it. Reverted against the engine as it was at `10493e49`, that test fails with the
marker still holding the way back from before.

**Evidence.** `scripts/check.ps1` GREEN in 113.6s (build, fast tests, guard scan), twice over. One earlier run
came back RED under 79% load from other programs and the failing test was not captured; the two runs after it
were green, and `RunMarkerFileTests` (12) and `CrashSmokeTests` (29) each passed three more times in a row
afterwards, so it was a load flake of the kind round 1 already recorded, not this change.
`Publish_WhileSomethingIsReadingTheMarker_StillReachesTheFile` ran 20 consecutive times green twice (NUnit
`[Repeat(20)]`, added for the measurement and removed again).

**Looked at, not only tested.** Drove a real `publish-when-told` run by hand: held its marker from PowerShell
with `FileShare.Read`, saw the write appear under the other name and be refused, saw the marker still naming
the earlier way back while held, saw it name `the-world.esav.told` once the hold went, killed the run, and
read what the next start left with `econ report list --reports <folder> --json` and
`econ report read <id> --json`: one report, `uncleanExit` true, `lastGoodSave` the way back published under
the hold and named under the home folder's stand-in, with the run's seven log lines beside it.

**A file split the guard asked for.** `Economicon.CrashSmoke/Program.cs` went past the 400-line limit, so what
a start says about the runs before it - the four lines and the method that prints them - moved to
`WhatAStartSays.cs`. Chose moving that over splitting the places a run fails: it is the one piece of the
program that is about a start rather than about a failure, and it leaves the failure modes together.

**Follow-up noticed (not a task).** A hold that is never let go of still leaves the marker stale, and the
retry wakes every 100 ms for as long as it lasts. Nothing in the repo holds a marker that way; a bound on the
retries would need a rule for what to do when they run out, which is the owner's to want.

## 2026-12-25 - T13: the sample's own log in the report the owner opens

The visible sample now hands its crash guard a recent-log ring and logs through it, so the folder a crashed
sample leaves holds `log.jsonl` beside `crash.json` and not the manifest alone - which is the folder goal.md
tells the owner to open. `Program.Run` makes the ring (64 KiB, 512 lines) only for a run whose line named a
reports folder, gives it to `CrashGuard.Install` through `TheCrashGuardOfTheSample.InstalledFor`, and passes
it down to `SampleSceneRun.Draw`, whose `JsonLinesLog` keeps its recent lines in it. The log's stream is still
`Stream.Null`, so whatever a report holds of it came from memory, exactly as in `Economicon.CrashSmoke`. The
run writes two lines of its own - its packs are open, and its simulation is advancing on its seed - which
bracket the load a reader wants to see a crashed start reached.

The report also names the content fingerprint of what the run had loaded. The sample does a real
`ContentLoad.Of` for the look of its scene, so `TheLookOfTheScene` now also returns
`ContentFingerprint.Of(load, packs, defTypes, modules, [])` and `WhatThisRunIs` publishes it as
`CrashFacts.ContentFingerprint`; the escape in the task's third item (a one-line reason why a sample that
reads only a look cannot answer it) was not needed.

**Evidence.** `scripts/check.ps1` GREEN in 149.9s (build, fast tests, guard scan); no new "Notes for review".
`SampleSceneCrashTests` 9/9 in 28s, including the new
`Run_AskedToFail_LeavesTheRunsOwnRecentLogBesideTheManifest` (the manifest names `log.jsonl` and that file
holds both of the run's own lines) and
`Run_AskedToFailWithItsModOverItsBasePack_NamesADifferentContentFingerprint` (the same crash with the sample's
mod over its base pack reports a different fingerprint, which is what proves the number is of what that run
loaded rather than a constant). The existing "what the run was" test now also asserts the fingerprint is a
real sixteen-digit number and not nothing. `SampleCaptureTests` and `SampleControlTests` (20) and
`SampleScene.Control.Tests` (9) stayed green: the ring, the line limit and the fingerprint change nothing a
capture draws. `SampleSceneFrame_AfterTheSceneIsDrawnOnce_AllocatesNothingOnTheThreadThatDraws` now runs with
a crash guard installed and the log keeping its recent lines in a ring of the sample's own size, and still
measures 0 bytes a warmed frame.

**Looked at, not only tested.** Crashed the sample by hand
(`--capture ... --reports ... --crash simulation`) and read what it left: `crash.json` and `log.jsonl` in one
folder, thirteen log lines ending with the host stopping at tick 2, the run's own two lines among them,
`recentLog` naming the file with no lines dropped, `contentFingerprint` `0x6209E010E6047FEC`, and the same run
with `--variant modded` reporting `0xA897B641A7CF63A9` over four packs instead of two.

Chose a handful of lines at the run's own milestones over a line per tick as the smoke program writes: the
sample has a frame path that must allocate nothing, and a log line per frame or per tick would put the run's
own logging in the path the budget covers for no evidence a reader of the report needs.

**A refactor the length limit asked for.** Draw went past the 50-line method limit, so the choice of which
frame a run ends on (a window closed, a client's stop, the frame after a capture was ready) moved to
`TheFrameTheRunKeeps`. Chose moving that over the load steps above it, whose `using` lifetimes belong to Draw.

**Follow-up noticed (not a task).** `JsonLinesLog`'s per-tick line limit and the ring's size are now written
in both the sample and `GameHostTests.SampleScene`, which copies them so the frame it measures costs what the
sample's does. A game's own numbers are not the engine's to publish, so they stay copied with a comment.

## 2026-12-25 - T14: an unhandled error in econ's world verbs leaves a report

The four verbs that build and run a world in this process - `run`, `serve`, `sweep`, `diag` - now install the
same `CrashGuard` a game's host installs, when their command line names a reports folder (`--reports`), and
dispose it when they end properly. The guard goes in before any world is built, after the failures the verb
answers itself, so a failure while the content loads leaves a report too; a crash from then on writes the
report, says where it is and exits 3 (`CrashGuard.ExitCode`, the engine error of design section 9) instead of
reaching the runtime. `TheCrashGuardOfTheRun` is the one place that installs it and publishes what a report of
an econ run holds: the tick the run has reached (through `TheTickTheRunReached`, as the sample does), the
packs it loaded in order and the fingerprint of what they came out as. `call` and `bench` are untouched: one
runs no world of its own and only asks and prints, and the other has no runs folder on its command line and
measures its scenarios in a throwaway folder.

`--crash` fails such a run on purpose once its world stands (`FailOnPurpose`), which is the only way to reach
an error econ does not already answer - every failure its inputs can reach is caught and reported with an exit
code (decision A17). A crashed serve writes its connection file first and fails carrying its own control
token, so the token is one a test can read out of the file the dying serve left and look for in the report.
`ServeCommand` hands that token to `CrashGuard.KeepOutOfReports` for every serve, crash or no crash, which is
the first caller of it in the repo.

**Evidence.** `scripts/check.ps1` GREEN in 107.8s (build, fast tests, guard scan); no new "Notes for review".
The four new cases of `EconCrashProcessTests` (Slow, 1s) all pass: a crashed `econ run` leaves one report that
`econ report list --json` reads back out of the folder the run was given, with the failure as its error and no
problem reading it; a refused command line leaves no report and still exits 2 with its message; a run that
ended properly leaves no report at all; and a crashed `econ serve` leaves a report that holds the failure and
none of the token its connection file holds. That last one was checked against its own revert: handing the
guard a token one character off fails it with "Expected: no item String containing ..." - so the test catches
the wiring being dropped, not just the shape of a report.

**Looked at, not only tested.** Crashed `econ run` and `econ sweep` by hand and read what they left with
`econ report list` and `econ report read --json`: one report folder beside no run folders, `contentFingerprint`
`0x05754CAC7728ABD8`, tick 0, the machine, and the error with the stack through `FailOnPurpose.Now`. Ran
`econ diag --reports` with no crash: exit 0 and an empty reports folder, its marker gone. Crashed `econ serve`
and compared the two by eye: the connection file holds `wtbj9pcEv0dARGnzBVcyek9VZyXCyIccIyPJ4iQWYmU` and the
report's error message holds `<secret>` in its place.

**Two test changes, with their reason.** `HelpCommandTests` lists the options each verb takes and
`DiagCommandTests` asserts diag's usage line; both are rewritten because this task adds `--crash` and
`--reports` to those verbs. Neither was catching anything else.

**A file split the guard asked for.** `src/Economicon.Session/ControlServer.cs` was at 398 of its 400 lines, so
the nested `ConnectedClient` - one client's stream and the thread that answers it - moved to a file of its own
as an internal class. Chose moving that over splitting the serve itself: it is the one piece of the file that
is about a client rather than about serving, and nothing outside the server names it.

**Follow-ups noticed (not tasks).** A peered run (`econ run --peers`) gets the guard but is never told what it
is, so its report would name no packs and tick 0: peers write no run folder and `RunTheScenarioAsPeers` has no
run to ask. And the thread a crashed `econ run` reports is "thread 2", because econ's main thread has no name;
a game's host names its threads, so only econ's reads this way.

## 2026-12-25 - T15: a fast test for the thread a report names

The thread a crash report names was decided in two places - `ThreadItCameFrom` answered the thread a failure
was marked with or nothing, and `Crashed` fell back to the thread that caught it with `raisedOn ?? caughtOn` -
and neither could be asked without a process ending, so only the slow `SampleSceneCrashTests("simulation")`
covered it. The decision is now one internal function, `CrashGuard.ThreadAReportNames(error, caughtOn)`,
which answers the name the report gets; `Crashed` takes that one name and chooses nothing. Four fast tests
over it: a failure the simulation thread marked and the frame caught is named "simulation"; an unmarked
failure is named after the thread that caught it; a chunk that failed on a worker and was marked on its way
up is named "job worker", the worker being nearer the failure; and a chunk that failed on the thread that made
the call (thread 0) leaves the mark standing, since no worker was nearer.

**Evidence.** `scripts/check.ps1` GREEN in 148.6s (build, fast tests, guard scan); no new "Notes for review"
(the eleven listed are this branch's earlier ones, each already reasoned above). `CrashGuardTests` 11/11 in
59ms. Each test was checked against its own revert: dropping the reading of the kept mark fails
`ThreadAReportNames_ForAFailureTheThreadItCameFromMarked_IsThatThreadAndNotTheCatchingOne` and
`..._ForAChunkThatFailedOnTheThreadThatCalled_IsTheMarkedThread` - the mutation that survived the whole fast
check before this task - and making the worker branch unreachable fails
`..._ForAChunkThatFailedOnAWorkerAndWasMarkedToo_IsTheWorker`.

**Looked at, not only tested.** Crashed the sample for real on the simulation thread
(`--capture ... --reports ... --crash simulation`) and read what it left with `econ report list --json` and
`crash.json`: thread `simulation` at tick 2, although the frame is what caught the fault, with the error
"Simulation failed at tick 2." Exit code 3 and one report in the folder, as before.

**One project-file change, with its reason.** `src/Economicon.Core/Economicon.Core.csproj` makes its internals
visible to `Economicon.Reports.Tests`: the thread a failing chunk ran on is kept on the exception under
`JobScheduler.FailingThreadKey`, an internal constant of Core, and a test of which thread a report names has to
mark a failure the way `ChunkCall` does. The alternative - running a real scheduler until a worker's chunk
throws - is not deterministic (which thread runs which chunk is not fixed) and would be a flaky test on a PC
the owner is gaming on.

## Adversary round 2 (2026-12-25)

**Verdict: SHIP.** Reviewed at `e2deb64b`. Round 2 confirmed round 1's five findings and the T15 mutation and
swept nothing new, as the workflow doc asks. For each fix the review probed the behaviour round 1 probed, then
reverted the fix in its own worktree and showed a test of this goal's going red.

- **Finding 1, private text and case (T11, `10493e49`).** Gone. The review wrote its own probes for round 1's
  three leaks - the lower-cased home folder in `lastGoodSave`, the lower-cased home folder copied into a log
  line (checked plain and JSON-escaped), the lower-cased machine name in an error message - and added
  upper-cased and alternating case: all green. Reverting `Replacement.Comparison` to `Ordinal` and `Lowered`
  to the identity reproduces round 1's exact leak and takes six of the goal's `ReportPrivacyTests` "in another
  case" cases red. A token differing only in case is still carried, as A14 says.
- **Finding 2, a refused marker write (T12, `83a2ebc3`).** Gone in both share modes. Reverting
  `RunMarkerFile.cs` to `bd18c855` takes the review's own probes, both cases of
  `RunMarkerFileTests.Publish_WhileTheMarkerIsHeldSoNothingMayReplaceIt_ReachesTheFileOnceTheHoldGoes` and the
  killed-run test `CrashSmokeTests.Run_KilledAfterPublishingAWayBackWhileItsMarkerWasHeld_IsReportedWithThatWayBack`
  red.
- **Finding 3, the flaky test (T12).** `Publish_WhileSomethingIsReadingTheMarker_StillReachesTheFile` ran 20 of
  20 green at 274-299 ms. The review checked the helper's new `UnauthorizedAccessException` arm is an
  alignment, not a loosened check: `MarkersLeftBehind.Read` already catches that window.
- **Finding 4, the sample's log (T13, `82517d0b`).** The review crashed the real sample itself: the folder
  holds `crash.json` and `log.jsonl` with 13 lines of the run, the content fingerprint, the graphics device and
  a readable way back. Reverting the wiring to `recentLog: null` takes
  `SampleSceneCrashTests.Run_AskedToFail_LeavesTheRunsOwnRecentLogBesideTheManifest` red. The frame allocation
  test was tightened, not loosened.
- **Finding 5, a guard in econ (T14, `84feb7cf`).** The review crashed `econ run` for real (exit 3) and read the
  report back with `econ report list --json`. Reverting the install takes
  `EconCrashProcessTests.Run_AskedToFailOnPurpose_...` and `Serve_AskedToFailOnPurpose_...` red while both
  negative cases stay green.
- **T15 (`fe2666af`).** Removing the `ThreadAFailureCameFrom.Of(error)` branch from
  `CrashGuard.ThreadAReportNames` now fails two fast tests, where round 1's mutation survived the whole fast
  tier.

**Checks.** The full check was green here on `e2deb64b` first try, 1,035.1s (build 82.2s, all tests 941.6s,
guard scan 11.3s). The review's own fast run was RED then GREEN in its worktree, the red being
`ServedScreenshotTests.Screenshot_OfAModsOwnView_...` ("econ serve did not end") in a project this goal does
not touch, with other programs on 75% of the PC - the same load-flake class `aba077b4` records; it passes 3 of
3 on its own. Its Release run of the crash tests: 42 passed, 0 failed. Guard-scan notes identical to round 1
plus `src/Economicon.Session/PublicAPI.Unshipped.txt` (`ControlServer.Token.get`), reasoned in T14's entry.
No weakened check in the diff since round 1: no test removed, skipped or renamed, no budget raised, no new
suppression; the only test edits outside new tests are `DiagCommandTests` and `HelpCommandTests` expectations
for the new options.

**Follow-ups round 2 found (not tasks: the goal's own use does not reach them).**
- A hold that also refuses deletion keeps `RunMarkerFile.Remove()` from taking the marker away, so a run that
  ended properly could be reported as a crash by a later start. Identical before and after T12 (the review
  verified at `bd18c855`), so pre-existing, and T12's own entry already noted the never-released hold.
- While a hold lasts, the marker thread retries about ten times a second (a 100 ms wake with a 250 ms
  `SpinWait.SpinUntil` inside it), rewriting the `.writing` file each time. Bounded, but noisier than the
  entry's "a wake every so often" reads.
- `src/DrivenHost/HostControl.cs:46` starts a `ControlServer` for the sample and the smoke program and hands
  its token to no guard, so only `econ serve` keeps a token out. T14's acceptance says "wherever econ starts
  one", so this sits outside it; nothing logs the token today.
- `ReportPrivacyTests`'s case-differing cases are gated on `PrivateText.TheSystemIgnoresCase`, the flag the
  production path reads, so a wrong value for that flag would neutralise those cases rather than fail them.
- `ControlServer.Token` is public API now. Nothing new leaks (the connection file already holds it), but the
  token is reachable in-process by any module.
- `econ`'s own reports carry `"recentLog": null`: econ gives its guard no ring. T14 did not ask for one; the
  sample now has one.

**After the pull request's first run.** One test fault, no change to `src/`: the tests of a held marker opened the
file to keep it from being replaced, which stops nothing on Linux or macOS. `HeldMarker` holds it on every system
(there the folder denies write), and the killed run's saves moved to a folder of their own for it.
`Serving.Patience`, how long a test waits before it calls `econ serve` stuck, went from 5 to 30 seconds, as its
start-up wait is: one run timed out while this PC was short of memory, and 12 of 12 passed on their own.

## 2026-12-24 - T10, first half measured on the quiet PC; the guard's own frame cost is still open (orchestrator)

**Conditions.** `main` at `cb31560b`, Release, 23:36 to 23:46, owner away nine hours, no game, every agent paused, 3 % of
the PC in use, inside the agent job (16 logical processors), Direct3D 12. The crash runs came just after, with the agents working again.

**A report within 5 seconds: met.** `SampleScene.Run --capture <png> --reports <folder> --crash <kind>`, three runs each,
from the report's folder appearing to its last file written, and the whole process from start to exit:

| Thread | Report made, ms | Whole run, ms |
|---|---|---|
| frame | 33 / 25 / 32 | 1785 / 1148 / 1151 |
| simulation | 26 / 26 / 27 | 1147 / 1152 / 1208 |
| job worker | 30 / 26 / 28 | 1261 / 1224 / 1275 |
| `econ run --crash` | 23 / 20 / 19 | 316 / 314 / 334 |

A background task's crash is timed by `CrashSmokeTests` alone: the whole run and its report 164 ms. The step nothing can
interrupt is given up at the limit (5 s, same tests). Every report was whole and read as JSON.

**Per frame: not shown yet.** `econ bench presentation` ran three times on the commit before the goal (`bffb3ed4`) and
after it (`cb31560b`), in turn. The medians agree within 0.05 ms in every scene; the 99th percentiles of the four `host-*` scenes move
both ways by up to 0.92 ms a pair (`host-10` higher each time, `host-40` lower each time). But that command installs no
guard and writes no marker, so it only shows the goal's other changes cost nothing. What T10 asks, the installed guard's own cost,
needs the same frames timed with and without `CrashGuard.Install` in one program. T10 stays open on that.

The summary's sample command lacked the run's mode (`--window` or `--capture`), without which the program refuses it.

## 2026-12-25 - T10: the installed guard's own frame cost is timed now (held-measurements)

`GameHostTests.NextFrame_WithACrashGuardItsMarkerAndItsRing_CostsAFrameNothingMeasurable` (slow) draws the same frames of
one host with and without a guard, 1,000 of each in turns of 50, each kind first in every other pair. A guarded turn has
`CrashGuard.Install`, its marker on disk and its thread running, the frames run through `OnThread`, a save published once
a turn, and a log line on every frame kept in the 64 KB ring; a plain turn has none of that and logs the same lines to a
log without a ring. One host, not two: SDL allows one app at a time. Installing and taking off are not timed.

**A test and not a bench option:** `NextFrame_SavingAChangeOnEveryFrame_...` already times two kinds of frame by turns this
way, and it needs no new suite, budget or baseline.

**What it judges.** The added median, under 0.069 ms (1 % of a 6.9 ms frame), for up to three rounds. The 99th percentile is
printed and not judged: a busy PC moves it by more than the guard could. That a frame allocates nothing with a guard is
`NextFrame_FrameAfterFrameWithAGuardInstalled_AllocatesNothing`. A wait put into `RecentLines.LineEnded` turned it red
2 of 2 (0.178 and 0.150 ms added). It does not cover the simulation's guard, which is one null check on a failure.

**Not quiet-PC numbers.** Seven Release runs and two Debug runs with other agents working, all passing: added median -0.001 to
0.023 ms on medians of 0.031 to 0.054 ms without a guard; added 99th percentile -0.36 to 10.6 ms, which is the PC's load.

**To run on the quiet PC** (T10 stays open), three times:
`dotnet test tests/Economicon.Host.Tests -c Release --filter "FullyQualifiedName~NextFrame_WithACrashGuardItsMarkerAndItsRing" --logger "console;verbosity=detailed"`.

## 2026-12-25 - T10: measured on the quiet PC, done

Taken 2026-12-25, 03:15 to 03:32, on the owner's PC (Ryzen 9 9950X3D, Direct3D 12) in Release at `86876e76`, on processors 16 to 31,
with the owner away for 13 hours, every agent paused and the processor 0 to 1% busy before the first pass.

The guard, its marker and its log ring against the same frames without them, 1,000 frames each, three runs: -0.002, -0.002 and
0.000 ms at the median and 0.057 to 0.076 ms at the 99th percentile (0.14 ms against 0.065 to 0.09 ms). The report itself was
timed in the window before: 20 to 33 ms for each kind of thread, against 5 seconds. The presentation bench before and after the
guard is in that entry too; it never installs a guard, which is why this test exists.

**After the settings test changed (2026-12-25):** the guard-cost test compares the quietest round of each kind, over three to ten rounds, for
the reason in work/m4-frame-bench/progress.md. The 0.069 ms limit is unchanged; a guarded frame held to 0.2 ms is red.
