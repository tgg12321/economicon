# Progress

## 2026-12-06 - Planned 8 tasks

`work/build-modes/plan.json` holds the six *Done when* items of `goal.md` as outcomes and eight tasks.

Order and why:

- **T1** first: whether the NativeAOT toolchain is on the owner's PC decides the shape of outcome 4 (goal.md,
  *Risks and unknowns*), and the same spike settles which program is "the `diag-load` benchmark" for AOT.
- **T2** then **T3** split outcome 1 in two: T2 builds the fixture-game harness (its own `.slnx`, its own
  `Directory.Build.props`, an engine `ProjectReference` by path) and proves it builds in Release; T3 adds the
  assertion that the engine it copied is optimised, researches the MSBuild property and makes it pass. The
  split keeps the MSBuild research out of the session that fights the fixture layout.
- **T4** then **T5** split outcome 3 the same way: T4 measures `TieredCompilation=false` against
  `TieredCompilationQuickJitForLoops=false` and chooses; T5 puts the choice in `quality/Economicon.props`,
  deletes the two per-project copies and covers it with a slow-tier test.
- **T6** adds the CI step (and the way of running the benchmark that outcome 5's exit code needs), **T7**
  takes the six measured runs, **T8** closes the gates.

Research the tasks need is listed in each task's `notes`, with the sources `goal.md` already cites.

## 2026-12-06 - T1: the NativeAOT `diag-load` benchmark, published and run

### Decision: which program is "the `diag-load` benchmark" for NativeAOT, and how it is published and run (T1, 2026-12-06)

**Options:**

- **`benchmarks/Economicon.Benchmarks`.** One `Main` (`Program.cs`), one pass of 10,000 ticks after 100
  warm-up ticks, printing exactly the four numbers outcome 4 asks for (`DiagLoadCost.Describe()`: median,
  99th percentile, maximum, bytes on the tick's thread and in the process). It stores and reads nothing about
  the machine it runs on, so a runner with no entry anywhere is fine. Its exit code today is
  `DiagLoadCost.IsWithinBudget`, which is the three time budgets *and* the zero-byte rule together
  (`benchmarks/Economicon.Benchmarks/DiagLoadCost.cs:23-24`), so as it stands it still judges a time: outcome
  5 needs an explicit second way of running it, which is T6's work (questions.md, A2).
- **`econ bench engine`.** It judges each scenario against the baseline stored for the machine it runs on, and
  a missing baseline is itself a failure: `ScenarioJudgement.Of` adds "the baseline for this machine is
  missing" to `Failures` (`src/Economicon.Cli/ScenarioJudgement.cs:62-67`), and `BenchCommand.ReportTheSuite`
  returns `ExitCode.ScenarioFailed` when anything failed (`src/Economicon.Cli/BenchCommand.cs:261`). On a CI
  runner that means exit 1 before any time is even looked at, unless `benchmarks/baselines.jsonl` gains a
  runner's entry - and the verb also judges the median and the 99th percentile against budget and baseline,
  which outcome 5 forbids. It would take more work to make it *not* judge a time than the benchmark program
  takes to gain one flag. One thing in its favour, checked and kept for T6:
  `BenchmarkHost.UnoptimisedAmong` counts an assembly with no `DebuggableAttribute` mark as optimised,
  "which is every assembly a NativeAOT publish compiles" (`src/Economicon.Cli/BenchmarkHost.cs:33-48`), so
  the verb would not refuse an AOT host. That is not enough to outweigh the baseline and the time judging.

**Sources (opened this session):**

- https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/ (page updated 2026-12-03): Windows needs
  "Visual Studio 2022 or later, including the **Desktop development with C++** workload with all default
  components"; Ubuntu 18.04+ needs `sudo apt-get install clang`; the page documents building with each
  platform's own toolchain and never states that a `linux-x64` binary can be published from Windows, so
  cross-OS publishing is unconfirmed. On performance it says only "Native AOT apps have faster startup time
  and smaller memory footprints" and gives no throughput comparison, which is why outcome 4 measures instead
  of citing.
- https://github.com/dotnet/dotnet-docker/blob/main/README.sdk.md and
  https://github.com/dotnet/dotnet-docker/blob/main/src/sdk/10.0/noble-aot/amd64/Dockerfile: the official
  `-aot` SDK image tags (`10.0-noble-aot` among them) are the plain SDK image plus `clang llvm zlib1g-dev`,
  and nothing else. That is the published way to get the AOT prerequisites without installing them on a
  machine.
- The ILCompiler targets of package `microsoft.dotnet.ilcompiler` 10.0.15,
  `build/Microsoft.NETCore.Native.Windows.targets` lines 125-142 (read this session): `SetupOSSpecificProps`
  shells out to `findvcvarsall.bat` and errors with "Platform linker not found" when it fails. `IlcCompile`
  depends on `$(IlcCompileDependsOn)`, which reaches that target, so **no** part of an AOT publish runs on
  Windows without the C++ toolchain - not even the managed ILC compile. Measured: `dotnet msbuild ...
  -t:IlcCompile` fails with the same error and the `native` folder under `obj` is never created.

**Chosen:** `benchmarks/Economicon.Benchmarks`, published with
`dotnet publish benchmarks/Economicon.Benchmarks -c Release -r linux-x64 -p:PublishAot=true -o <out>` and run
as the native binary `<out>/Economicon.Benchmarks`. That command is for CI's Linux runner and for the `-aot`
container described below; on this PC's Windows it fails for want of a linker, so a future session must not
run it bare here. It prints outcome 4's four numbers out of one new process
with nothing stored per machine, and outcome 5's exit code needs one addition to it (T6) rather than the
removal of two judgements from a verb whose whole purpose is to judge. This confirms questions.md A1 with the
publish and the run the acceptance asked for, and leaves A2's flag to T6.

Three things the publish showed that T6 needs:

- The project references `src/Economicon.Cli`, another `Exe`. The AOT publish handles it: both managed
  assemblies build, ILC runs ("Generating native code"), and the publish folder holds the native binary
  `Economicon.Benchmarks` (3,428,792 B) beside leftovers of the referenced `Exe` (`econ.runtimeconfig.json`,
  `econ.pdb`, the XML doc files). The binary to run is `Economicon.Benchmarks`; nothing in the folder needs
  removing.
- No trim or AOT warning anywhere: `quality/Economicon.props` sets `IsAotCompatible` and
  `TreatWarningsAsErrors`, so a warning would have failed this publish.
- A clean publish (obj and bin deleted first, NuGet cache warm) took **16.3 s** real, 11.1 s user, on this
  PC's 16 cores. For what it costs CI, the runner's own log is the evidence, not this number: the `native-aot`
  job's existing step "Publish econ with NativeAOT" took **15 s** on `ubuntu-latest` in run 47749323009. So a
  second AOT publish is seconds on the runner too, which T6 will see for itself.

### The NativeAOT toolchain on the owner's PC: not for Windows, yes through the official `-aot` container

**Windows: missing.** `dotnet publish benchmarks/Economicon.Benchmarks -c Release -r win-x64
-p:PublishAot=true -o tmp/t1/bench-aot` restored and built all three managed assemblies and then failed, exit
1:

```
Microsoft.NETCore.Native.Windows.targets(142,5): error : Platform linker not found. Ensure you have all the
required prerequisites documented at https://aka.ms/nativeaot-prerequisites, in particular the Desktop
Development for C++ workload in Visual Studio. For ARM64 development also install C++ ARM64 build tools.
```

Why: Visual Studio 2022 Community is installed but without the C++ tools. `vswhere -products * -requires
Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath` prints nothing, there is no
`VC/Tools/MSVC` folder under the installation, and the Windows 10 SDK's `Lib` folder does not exist.
Installing the "Desktop development with C++" workload is a change to the owner's machine, so it is parked as
Q1 and not done here.

**Through the official container: present, and it is the owner's own hardware.** Docker Desktop 29.4.3 (Linux
containers) and WSL2 Ubuntu 24.04 are both already on this PC. The published `-aot` SDK image carries exactly
the Linux prerequisites, so nothing is installed on the machine itself. The publish, run from a copy of the
worktree mounted at `/work` with a named volume for the NuGet cache:

```
docker run --rm -v "<repo copy>:/work" -v econ-nuget:/root/.nuget/packages -w /work
  mcr.microsoft.com/dotnet/sdk:10.0-noble-aot
  bash -c "dotnet publish benchmarks/Economicon.Benchmarks -c Release -r linux-x64 -p:PublishAot=true -o /work/aot-out"
```

`dotnet --version` in the image: 10.0.404, the same SDK as the host. Output: the three managed assemblies,
"Generating native code", `Economicon.Benchmarks -> /work/aot-out/`, exit 0.

One run of the published binary, a new process (`/work/aot-out/Economicon.Benchmarks`), exit code **0**:

```
diag-load, 10000 ticks after 100 warm-up ticks
median 50.4 us, 99th percentile 78.9 us, maximum 791.4 us; allocated 0 B on the tick's thread, 0 B in the whole process
budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met
```

The maximum is under the 2 ms budget and the tick's thread allocated zero, which is what outcome 4 asks of the
AOT binary. One JIT run in the same image, for a first look at outcome 4's 10 % comparison (not T7's
measurement - T7 takes the three and three), from `dotnet run -c Release --project
benchmarks/Economicon.Benchmarks` in the same container and mount:

```
median 52.4 us, 99th percentile 129.7 us, maximum 483.6 us; allocated 0 B on the tick's thread, 0 B in the whole process
```

NativeAOT's median is 4 % *faster* than the JIT's here, so the 10 % question in outcome 4 looks unlikely to
bite. T7 decides it on three runs each. Note for T4 and T7: that JIT run is **not** a neutral baseline - the
benchmark project still carries `TieredCompilationQuickJitForLoops=false` of its own
(`benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj:10`), so it is already one of the two settings
T4 compares. T4 strips that line locally to measure "neither".

**The plan for T7, in place of goal.md's shared-runner fallback:** measure both AOT and JIT in this image, on
this PC. It is the owner's own CPU, both sides run under the same OS and the same SDK, and `diag-load` is pure
CPU with its log going to `Stream.Null` (`DiagLoadBenchmark`), so no container filesystem is in the measured
path. That is strictly better evidence than goal.md's fallback of a shared CI runner, and better than
comparing a Linux AOT binary against a Windows JIT process. Labelled as what it is wherever the numbers
appear: *the owner's PC, inside the `mcr.microsoft.com/dotnet/sdk:10.0-noble-aot` container*. Q1 asks the
owner whether they also want Windows-native numbers.

The repo is not built inside the container directly: `git archive HEAD` is unpacked into git-ignored
`tmp/t1/repo/` and that copy is mounted, so a Linux build never writes into the worktree's `obj`/`bin` beside
a gate that may be running. Nothing outside `tmp/` and `work/build-modes/` changed.

### CI on this commit went red on a pre-existing Windows flake - new task T9

`pwsh scripts/check.ps1 -Full` is green here (`build 3.3s`, `tests (all) 33.5s`, `guard scan 0.4s`, GREEN in
37.3s). CI on the push of this commit (run 47749323009, `dc44e85`) came back: `macos-latest` success,
`ubuntu-latest` success, `native-aot` success, **`windows-latest` failure**:

```
[FAIL] tests (all)     110.5s
  Run_OfABuildThatOutlivesItsTimeout_ThrowsAndLeavesNoBuildProcessRunning: System.IO.IOException : The process
  cannot access the file '\\?\D:\a\economicon\economicon\tmp\quality-tests\b6b6f2436d1d4f59ad4e27834f9ff8e3'
  because it is being used by another process.
     at Economicon.Quality.Tests.ScratchFolder.Dispose() in \tests\Economicon.Quality.Tests\ScratchFolder.cs:line 31
```

This commit changes two markdown files under `work/build-modes/` and nothing else, so it did not cause this.
It is a race in existing code: the test kills a `dotnet build` whose grandchild `pwsh` has the scratch folder
as its working directory, waits for that grandchild to exit, and then `ScratchFolder.Dispose()` deletes the
folder in one go (`tests/Economicon.Quality.Tests/ScratchFolder.cs:31`) - on Windows the directory can still
be held for a moment after the process is gone. The previous push of this branch (run 47748342222, `de032f2`)
passed on the same code, so it is intermittent. `gh run rerun` needs the owner, so it was not re-run from
here; the next push re-ran it, and run **47750287396** on `5ee82bf` came back green on all four jobs,
`windows-latest` included, with that test's code unchanged. So: three runs of the same `ScratchFolder`, two
green and one red. A flake, not a standing failure - which is exactly why it needs fixing rather than
re-running.

It earns a task rather than a follow-up line: outcome 6 asks for CI green on three OS jobs, a coin flip does
not meet it, and T2 and T5 each add another `ScratchFolder` use on top of the same race. Appended as **T9**
at the end of plan.json, after T8, with nothing in the existing tasks changed. T8 still owns "CI green";
T9 is the fix that lets it hold.

T1's reviewer sharpened T9's acceptance in round 2, and the wording in plan.json is the sharpened one: a
bounded retry *must* still throw when the folder is held for good, so "`Dispose` did not throw" alone could be
passed by swallowing the failure. T9 therefore needs two tests - a handle released inside the retry window
(no throw, folder gone) and a handle held past it (still throws) - and its record must say that the red state
before the fix is Windows-only, since POSIX unlink succeeds with an open handle. The green Windows CI run T9
records is a sanity check, not the evidence; the two tests are, because T1 already watched two green Windows
runs on this very defect.

### What else was running, and a question T4 and T7 must answer

The merge of `main` that landed on this branch while T1 ran brought a new rule into the workflow doc: "**The
owner games on this PC while agents work.** `scripts/autopilot.ps1` runs every session inside a Windows job
that keeps it and everything it starts off the game's cores and below normal priority
(`scripts/agent-job.ps1`). Never assume a quiet machine: a check that only holds on an idle PC is wrong."

Honest about T1's own two runs: they are labelled as a first look and nothing is decided on them, but they do
not record what else was on the machine, and `pwsh scripts/agent-job.ps1 -Show` says `agents get processors
16-31 (mask 0xFFFF0000)` and `processes in the job: 0` - this is an interactive session, so it ran on all 32
processors at normal priority, not confined the way an autopilot session is.

That leaves a question T4 and T7 own, not T1: **are the measured runs taken inside the agent job or outside
it?** Inside is what an unattended session gets and is the harsher, more honest number; outside is the
quieter machine and the one a baseline in `benchmarks/baselines.jsonl` was probably recorded on. Whichever is
chosen, T4's and T7's acceptance already demand "what else was running", and that now has to include whether
the run was inside the job and which processors it had. The choice belongs in their decision records.

### Follow-ups noticed (not tasks)

- The AOT publish folder carries `econ.runtimeconfig.json`, `econ.pdb` and three XML doc files from the
  referenced `Economicon.Cli`. Harmless for a benchmark; it would matter the day a game is published AOT.

## 2026-12-06 - T2: a fixture game outside the engine's solution, built in Release

Two slow-tier tests in `tests/Economicon.Quality.Tests/GameOutsideTheSolutionTests.cs` write a game with the
shape `../tradegame-game` has and build it through its own solution in Release:

- `ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame`
- `ReleaseBuild_WithTheEngineRootGivenFromOutside_ShipsTheEngineBesideTheGame`

Both go through one helper, so T3's assertion about the engine being optimised lands in both cases at once.
`FixtureGame` writes the game: `Game.slnx` holding only `Game.csproj` (so the engine reference is one the
solution does not hold - the whole point), its own props importing the engine's shared settings, its own
packages props for central package management, and a one-file `Program` that uses `EngineInfo`.
`DotnetBuild.RunAsync` gained `params string[] arguments` so a test can pass the configuration and any
property; it now takes a solution as readily as a project.

### Decision: where the game builds the engine, so a fixture build never writes into the worktree (T2, 2026-12-06)

The fixture game references the engine by project path, so building the game builds `Economicon.Core` too.
Left alone that compiles into this worktree's `src/Economicon.Core/obj` and `bin/<configuration>` - the same
folders the gate's own build uses. Within one `check.ps1 -Full` the build finishes before the tests start, so
it is not a race inside one run; it is a race against anything else building this worktree, and it leaves the
engine's `obj` keyed to a different set of global properties (`EngineRoot`) than the gate's build left it, so
the next gate build redoes work. Both options below measured the same, so there was no reason to accept it.

**Options:**

- **Redirect the output with `ArtifactsPath` as a global property on the fixture build.** Measured here: the
  game's build with `-p:ArtifactsPath=` pointed at the scratch folder put both projects' `obj` and `bin` under
  that folder (`artifacts/obj/Economicon.Core/`, `artifacts/bin/Game/release/`), left the worktree untouched,
  took **1.18 s** cold (artifacts folder deleted first) and still showed the defect: the engine landed in
  `artifacts\bin\Economicon.Core\debug` while the game landed in `artifacts\bin\Game\release`. Against it: the
  SDK documents `ArtifactsPath` and `UseArtifactsOutput` only as properties "to your *Directory.Build.props*
  file", never as a command-line or global property, and the folder layout is given with examples rather than
  as a contract - the configuration segment is lower-case in every example and the page states no casing rule.
  A test that finds its evidence through that layout rests on undocumented behaviour, and a real game sets no
  such property.
- **Build the engine out of a `RepoCopy`.** `tests/Economicon.Quality.Tests/RepoCopy.cs` already exists for
  exactly this ("A test changes the copy and runs the real gate on it, so the worktree it runs in is never
  touched"): the worktree's tracked *and* untracked files as they are on disk, copied into a fresh git repo in
  the OS temp folder and removed on dispose - so an uncommitted edit to `quality/Economicon.props`, which is
  what T3 makes, is in the copy. 199 files; a `git archive | tar -x` stand-in for the copy took **0.12 s**,
  and the fixture game built against that copy in **1.17 s** cold, with the engine compiling into
  `<copy>/src/Economicon.Core/bin/Debug/net10.0/` and nothing written in the worktree. The game then needs no
  property a real game would not set, and its output sits in the documented `bin/<configuration>/<tfm>/`.

**Sources (opened this session):**

- https://learn.microsoft.com/en-us/dotnet/core/sdk/artifacts-output (page updated 2026-09-25): "To opt in to
  the centralized output path format, add one of the following MSBuild properties to your
  *Directory.Build.props* file"; `ArtifactsPath` is "To set a custom output location"; the layout is
  `artifacts/<Type of output>/<Project name>/<Pivot>` with the pivot "a combination of target framework
  moniker (TFM), configuration, and runtime identifier (RID). Any that aren't present are omitted". Nothing
  about the command line, global properties, or project references.
- The two measurements above, run in this session on the owner's PC.

**Chosen:** the `RepoCopy`. Same cost, an existing purpose-built helper rather than a second mechanism, no
undocumented property, and the fixture stays exactly the shape a real game has - which matters because T3 uses
it to claim that a real game gets an optimised engine. What it adds over building in place is a `git init`,
`add` and `commit` in the copy (part of `RepoCopy`) and a cold engine compile per test; both are inside the
measurement below.

### Where the fixture is written, and why the walk-up default cannot be used

The game goes in a `ScratchFolder` - `tmp/quality-tests/<guid>` under this worktree, git-ignored, removed on
dispose - and the engine it builds against is the `RepoCopy` in the OS temp folder. Under the worktree the
game inherits the worktree's `global.json`, so it builds on the same pinned SDK the gate uses, and it carries
its own `Directory.Build.props` and `Directory.Packages.props` because MSBuild walks up only as far as the
first of each: without them the worktree's own would apply and the game would not be a game repo at all.

`../tradegame-game` finds the engine by walking up for a folder holding `economicon/Economicon.slnx`. The
fixture cannot use that default as it stands: from anywhere under this worktree the walk-up lands on the
sibling `economicon` main checkout, not on this branch, so the test would measure `main`'s
`quality/Economicon.props` and would stay red after T3's fix while proving nothing about this branch. This is
questions.md A3, confirmed: the fixture writes an absolute engine root into its own props, and the second case
overrides it with `-p:EngineRoot=`, the way engine goals build `../tradegame-game`. In that second case the
game's own default points at `no-engine-here/`, so the case cannot pass unless the property is honoured.

One note for whoever works in this fixture by hand: `.claude/hooks/guard.py` blocks an agent from writing any
file called `Directory.Build.props` or `Directory.Packages.props`, including one under `tmp/`. The test
process is not hooked, so the tests are unaffected, but a by-hand copy of the fixture has to live outside the
repo (the OS temp folder is allowed) - which is where the two measurements above were taken.

### Evidence

The red states, both seen:

- `ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_...`, before `DotnetBuild` could be told a configuration:
  the build reported no error but produced Debug output, so
  `Assert.That(..., Does.Exist)` failed with "The game's Release output does not hold the engine it compiled
  against. Expected: file or directory exists".
- `ReleaseBuild_WithTheEngineRootGivenFromOutside_...`, with the `-p:EngineRoot=` argument taken back out:
  `error MSB4181: The "RestoreTask" task returned false but did not log an error.` - the game found no engine
  at all, which is what makes the case able to fail.

Green: `pwsh -NoProfile -File scripts/check.ps1 -Full` -> `build 2.0s`, `tests (all) 29.4s`,
`guard scan 0.5s`, **GREEN in 31.9s**. The two tests alone, run narrow: 4 s for both.

Looked at, not only tested: the same game written by hand outside the repo and built the way the second test
builds it printed

```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

its Release output folder held `Economicon.Core.dll`, `Economicon.Core.pdb`, `Economicon.Core.xml`, the two
logging assemblies, and `Game.exe`, and running `Game.exe` printed `Economicon contract v0` - the engine's own
`EngineInfo`, so the game really did compile against the engine. The engine had compiled into the copy's
`src/Economicon.Core/bin/Debug/` and nowhere else: `Debug` is the only folder under the copy's `bin`, which is
both the proof that the worktree is untouched and the defect T3 fixes - a Release game, a Debug engine.

### What the test costs the slow tier

Measured on the owner's PC (32 processors, this session interactive and so on all of them at normal priority,
not inside the agent job; CPU at 6 % while idle, with Steam, Scapewatch, Chrome and Docker Desktop running).
Three pairs of runs of the whole suite in Release, `--no-build`, with and without the new fixture:

| run | all tests | without `GameOutsideTheSolutionTests` | delta |
|-----|-----------|----------------------------------------|-------|
| 1 | 28.4 s | 27.6 s | +0.8 s |
| 2 | 30.4 s | 28.0 s | +2.4 s |
| 3 | 28.2 s | 27.8 s | +0.4 s |

Median +0.8 s, worst +2.4 s, against goal.md's allowance of 60 s for the goal's two fixture builds. The two
tests do about 4 s of work between them, but `quality/TestAssemblyInfo.cs` makes fixtures run in parallel, so
most of it hides behind the suite's longest fixture. For the record, the whole gate before this task was
`tests (all) 33.5s` (T1's entry) and after it is 29.4 s: run-to-run noise on this machine is larger than what
the task added, which is why the paired runs above are the measurement and the gate line is not.


### Reviewer round 1: the fixture game could be pointed at another checkout by the environment

The reviewer found a hole in case 1 and it was real. The fixture's props guarded the engine root with
`Condition="'$(EngineRoot)' == ''"`, copied from `../tradegame-game`. MSBuild reads environment variables as
properties, and the `EngineRoot` *environment variable* is this repo's own way of building a game against a
worktree (`work/m1-measurement/progress.md`, and T8 of this goal does it), so an ambient value would silently
replace the engine under test: the game would build another checkout, write into that checkout's `obj` and
`bin` - the very harm the decision above claims to prevent - and T3 would be asserting about another copy of
`quality/Economicon.props`.

Checked by hand before changing anything, in a scratch game outside the repo, with
`EngineRoot=<engine copy>/` in the environment and the game's own default pointing at `no-engine-here/`:

| the game's props | environment | command line | result |
|---|---|---|---|
| guarded | `EngineRoot=<copy>/` | - | **build succeeds** - the environment's engine was used |
| unconditional | `EngineRoot=<copy>/` | - | build fails, 1 error - the props value wins |
| unconditional | `EngineRoot=<copy>/` | `-p:EngineRoot=<copy>/` | build succeeds - a global property still wins |

So the fix is to drop the condition: the game is then immune to the environment, and case 2 keeps both its
meaning (the root arriving as a global property) and its ability to fail (without `-p:` the root stays
`no-engine-here/`).

Two changes, in commit `61bae23`:

- `FixtureGame` sets `EngineRoot` unconditionally, with the measurement above as the comment's reason.
- The test also fails unless the engine the game shipped was built **in the copy it was pointed at**
  (`<copy>/src/Economicon.Core/bin` exists), so a root leaking in from anywhere cannot pass unnoticed again.

That second assertion was seen failing: with the guard put back and an engine in the environment,
`ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_...` failed with "The game built an engine somewhere other
than the copy it was pointed at. Expected: file or directory exists". With the guard gone, both tests pass
with `EngineRoot` set in the environment, and the decoy checkout gained no `Release` folder at all - the
tests built their own copies.

The reviewer's second finding (a nit) was the hard-coded `net10.0` in `FixtureGame`, the only one in the
repo's C#: when the engine moves framework these tests fail saying the game's output holds no engine, which
is not the reason. Taken as a comment on the constant rather than a lookup, because the alternative - finding
the dll by searching `bin/Release/*` - would also pass if the build put output somewhere unexpected.


### Reviewer round 2: PASS

`GREEN in 30.8s` (`build 2.3s`, `tests (all) 28.0s`, `guard scan 0.5s`), the reviewer's own `-Full` run. It
re-derived the ambient-`EngineRoot` fix instead of taking the table above on trust (both tests pass with
`EngineRoot="C:/no-such-engine-decoy/"` in the environment, which the guarded form would have failed on),
checked the new assertion is not vacuous (`RepoCopy` copies only what git lists, so the copy's
`src/Economicon.Core/bin` exists only because the fixture build compiled the engine inside the copy), and
mutated the test to prove it can fail (dropping `-c Release` from the build arguments: `Failed: 2, Passed: 0`,
then `git checkout --` to restore).

### Follow-ups noticed (not tasks)

- **For T9:** `RepoCopy.Dispose()` (`tests/Economicon.Quality.Tests/RepoCopy.cs`) deletes its copy in one
  `Directory.Delete(recursive: true)`, the same Windows race T9 is planned to fix in `ScratchFolder.Dispose()`,
  and T2 makes it the first copy with a *compiler* running inside it. The exposure is pre-existing
  (`RepoCopyTests` already runs a gate inside a copy) and T9's acceptance names `ScratchFolder` only, so this
  is not a new task: when T9 writes the bounded retry, put it where both disposers use it. The reviewer also
  found a leaked copy from an earlier session under the OS temp folder's `economicon-quality-tests`
  (source only, no `bin`, 1.6 MB) - evidence the race is not theoretical. Left in place, not deleted.
- `FixtureProject` (a one-file class library referencing the *built* `Economicon.Core.dll`) and `FixtureGame`
  (a game referencing the engine *project*) are deliberately separate: the first exists to compile source
  against the shipped assembly, the second to exercise MSBuild's project-reference behaviour. If a third
  fixture shape appears, the three are worth one writer with a shape argument.
