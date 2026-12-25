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

## 2026-12-25 - T1: the packing step, and a Windows build of the idle game

The step is `quality/Economicon.Pack.targets`, a plain `<Project>` (no `Sdk` attribute, so running it imports
neither Directory.Build.props nor any repo setting) with three targets: `EconomiconPack` publishes a game
project self-contained for one system, `EconomiconPackCheck` says in one message every piece a folder is
missing, and `EconomiconPackSystemFiles` turns the system into the native library and program extension to
look for, refusing anything that is not Windows, Linux or macOS. Its only inputs are
`EconomiconPackProject` and `EconomiconPackSystem` (plus `EconomiconPackFolder`, where the result goes,
which defaults to `bin/pack/<system>` beside the game project). Nothing in it names the idle game: the
program comes from the project's own `GetTargetPath`, and "the game's content" is any folder with a
`pack.json` in it.

The packed folder carries `release.json`: `{"system","version","files","bytes"}`. The version is the
informational version stamped into the game's own assembly, with the source-link `+<commit>` cut off; the
counts leave the report itself out so packing twice over one folder reports the same numbers.

Evidence: `pwsh scripts/check.ps1` GREEN. `PackedGameTests` - the fast four (an empty folder named in one
message, a folder holding every piece, a system the engine does not run on refused by name, no game project
refused) and the slow six under `APackedWindowsBuild`, which pack `samples/IdleGame.Run` for win-x64 (20 s)
and read the folder and the report. Looked at it myself: packed by hand into a temp folder, `release.json`
said `{"system":"win-x64","version":"1.0.0","files":262,"bytes":90925085}`, and
`IdleGame.Run.exe --ticks 30 --size 320x200` from inside that folder reported `"played":true`, tick 30,
packs `idle, idle.keys, idle.look, idle.screens`, backend direct3d12.

Note for review: `quality/Economicon.Pack.targets` is new. `quality/` is marked `open`, and A1 settled that
the packing step belongs there because `scripts/` is the owner's and a game repo already imports `quality/`.

Follow-ups noticed, not done here: the folder still carries 15 `.pdb` and 15 `.xml` files (T3 splits the
symbols off); `GetTargetPath` builds the project's references before the publish does, which costs a few
seconds and could be skipped if the program name were read some other way.

### Decision: what shape a release build is published in (T1, 2026-12-25)
**Options:** measured here, `samples/IdleGame.Run` for win-x64, Release, on this PC (Windows 11, .NET 10 SDK,
warm):

| shape | files | size | publish |
|-------|-------|------|---------|
| plain self-contained folder | 262 | 86.7 MB | 23 s |
| single file (`PublishSingleFile`) | 50 | 80.0 MB | 8 s |
| trimmed self-contained (`PublishTrimmed`) | 113 | 28.8 MB | 30 s |

All three start and play 60 ticks on this PC. Single file saves 6.7 MB of 86.7 (8%), because only managed
DLLs are bundled: `SDL3.dll`, the runtime's own native binaries and the 15 debug-symbol and documentation
files stay loose beside the executable. It also empties `Assembly.Location` and, with native libraries
bundled for self-extraction, unpacks into `%TEMP%/.net` at every start. Trimming saves 58 MB, and takes the
engine apart doing it: measured here it cut `Economicon.Core.dll` from 159,744 to 90,112 bytes and
`Economicon.Sim.dll` from 333,824 to 209,920, and dropped `NVorbis.dll` - the compressed-sound decoder,
which is only ever reached through a pack's content - and every `System.Reflection.Emit*` facade from the
folder. A mod's assembly is loaded at run time (`src/Economicon.Mods/PackAssemblies.cs`), so the trimmer
cannot see a single member a mod calls.

**Sources:**
- <https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview>: "Only managed DLLs are
  bundled with the app into a single executable"; "the native binaries of the core runtime itself are
  separate files"; `Assembly.Location` "Returns an empty string"; with
  `IncludeNativeLibrariesForSelfExtract` the files are extracted, on Windows "under `%TEMP%/.net`".
- <https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities>, *Dynamic assembly
  loading and execution*: "Trimming and dynamic assembly loading is a common problem for systems that support
  plugins or extensions"; "Trimming relies on seeing all assemblies at build time, so it knows which code is
  used and can't be trimmed away"; "Most plugin systems load third-party code dynamically, so it's not
  possible for the trimmer to identify what code is needed". Also "Runtime code generation via JIT, for
  example, via System.Reflection.Emit is incompatible with trimming".
- <https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/trim-self-contained>: trimming "turns off
  trim-incompatible features", and the risk is "failures at runtime, due to not being able to reliably
  analyze various problematic code patterns (largely centered on reflection use)".
- The measurements above, all run in this session.

**Chosen:** the plain self-contained folder. Trimming is out on the goal's own terms (goal.md, *Decisions
already made*: the desktop build is JIT because C# mods need it) and the numbers show why - it removes
engine code no mod author could know was gone. Single file buys 8% for an emptied `Assembly.Location`, a
per-start extraction and a build whose content and mods folders a player can no longer see beside the
program; 86.7 MB is a small download for a game either way. A folder is also the shape every later task
needs: symbols split off (T3), licences and a readme added (T4), a mods folder beside the program (T6).

**Folder layout:** what `dotnet publish` lays down and nothing moved - the program, the .NET runtime and the
native libraries at the root, and the game's content packs wherever the game's own project puts them (under
`samples/` for the idle game). A layout the step rearranged would be one every game's content items had to
agree with, and the step is meant to know nothing about a particular game.

**Archive format:** none on Windows. CI's artifact upload zips the folder itself, and that zip is the
download; a zip inside a zip only makes the owner unpack twice. Linux and macOS do need an archive from the
step, because neither a zip nor a GitHub artifact carries the executable bit, so the build would arrive
unrunnable; `.tar.gz` is what carries it. T5 measures and builds that.

Added after reading the diff: nothing proved that packing runs its own check - the four fast tests drive
`EconomiconPackCheck` directly, so dropping the call to it from `EconomiconPack` would have gone unnoticed.
`PackingAProjectWithNoEngineAndNoContent_NamesWhatThePlayerWouldBeMissing` packs a one-file program that is
not a game (no engine beneath it, no content of its own) and asserts the step names the native library and
the content it is missing; it is slow, and takes 2 s because the program is tiny.

## 2026-12-25 - T2: the Windows build run in CI from an empty folder with no SDK

The `release` job of `.github/workflows/ci.yml` packs the win-x64 build with the shared packing step, archives
it, expands the archive into an empty folder, takes every folder a `dotnet` was found in off the job's path,
and starts and plays the build there. `.github/release-start.ps1` is the step that starts it: it refuses to
run at all while an SDK is reachable or `DOTNET_ROOT` is set, times a one-tick run of the program, and prints
and writes the download's size and that time. The driven play is `.github/idle-control.ps1`, the same script
the gate's three machines already use, handed the packed program and a self-contained `econ` instead of a
runtime and two dlls - a new game by widget ID, a save, a restart, the save carried on, and the carried-on and
live hashes compared. Both artifacts are uploaded after a failed run too: the build itself and everything the
runs left.

Evidence: `pwsh scripts/check.ps1` GREEN. `ReleaseBuildStepsTests` (9 fast tests over the job: the shared
packing step and no publish of its own, an archive expanded into a folder it did not pack into, the SDK taken
off the path before anything runs, the packed program played with a client that needs no SDK, no pipe out of
either running step, both uploads after a failure, every system from the matrix) and `ReleaseStartTests` (4,
slow because each starts pwsh: an SDK on the path refused before the folder is even read, `DOTNET_ROOT`
refused, a folder the packing step never wrote, a build whose program is missing).

Looked at it myself, the whole job by hand on this PC with the SDK folder taken off `PATH` and `DOTNET_ROOT`
emptied: packed, archived to 37.2 MB, expanded into an empty folder (263 files), published `econ` self-
contained, and then `release-start.ps1` printed "The win-x64 build of version 1.0.0 is 86.7 MB in 262 files"
and "It took 6.19 seconds from being started to the frame it drew, on direct3d12", writing
`{"system":"win-x64","version":"1.0.0","files":262,"bytes":90925053,"startupSeconds":6.19,"frames":9,"tick":6}`.
`idle-control.ps1` then played the unpacked build through: the workshop bought at tick 726, the played run to
tick 1428, the saved slot carried on to tick 2682, and the carried-on and live runs hashing alike at
`06ff6c2ece2d9244`. Both scripts exited 0 with no SDK anywhere in reach.

Two bugs the hand run caught, neither of which any test would have:
- MSBuild reads a relative `EconomiconPackProject` against the targets file's own folder, not the folder
  msbuild was started in, so the obvious `-p:EconomiconPackProject=samples/...` fails with the project sitting
  right where it says. The step now passes `${{ github.workspace }}/samples/...`, and a test holds it to that.
- A Windows runner may resolve `tar` to the system's own or to the one Git ships, and the second reads
  `C:\...` as a machine to connect to. Both tar steps run in the runner's temp folder and name nothing outside
  it, which both tars read alike.

Chose a one-tick run over a field in the game's own report for the start-up time: the game draws its first
frame before its world can reach tick one, so that run is the program started, its content loaded, its device
made and a frame drawn; a report field would have cost the sample game's declared public API and every place
its report is built, for a number only CI reads.

Chose the job's environment over one step's `env:` for taking the SDK off the path: a step's own `env:` cannot
be computed from the path the runner starts with, and the start script refuses loudly if an SDK is in reach
even so, which is the check the goal item asks for rather than the filter.

The job runs on every pull request, push to main, nightly and dispatch, as the rest of this workflow does, for
one system and about ten minutes. goal.md's *Risks* asks for main and nightly only if the three-system packing
costs more than a few minutes per push; T5 decides that when it adds the other two rows to the matrix.

Notes for review added by this change: `.github/workflows/ci.yml` and `.github/release-start.ps1` (both CI,
marked `open`) - the job and the script this task is, which goal.md's *Risks* says to keep out of `scripts/`.

One red check to watch: of four runs of `scripts/check.ps1` over exactly this change, the second came back
RED and the other three GREEN, and its reason was not captured before the run's results folder was removed.
Nothing in the repo changed between that run and the greens around it, and the PC was 54 to 69 per cent busy
with the owner's own programs through all of them. Worth watching rather than explained; if it comes back,
capture the whole output.

Follow-ups noticed, not done here: the packing step could resolve a relative `EconomiconPackProject` against
`$(MSBuildStartupDirectory)`, which would spare every caller the trap above (T8 packs a second project and
will meet it); `release-start.ps1` names the program it starts, which `release.json` could carry instead so a
packed folder said what to double-click.

## 2026-12-25 - T3: the packing machine out of the build, the symbols beside it

A download now names nothing of the machine it was packed on, and its debug symbols are an artifact of their
own. Two things were leaking, both found by reading the packed bytes rather than guessing:

- every engine assembly carried the full path of its own symbol file - the checkout folder, the account name
  and all, ending in `src/Economicon.Core/obj/Release/net10.0/Economicon.Core.pdb` - in its debug directory,
  and each symbol file carried the same path again in its source-link map;
- the 15 symbol files themselves, which are the one part of a publish that names the sources it was compiled
  from, were sitting in the folder the player downloads.

The packing step passes `ContinuousIntegrationBuild=true` to the publish, which maps every path the compiler
stores onto a root of its own (`/_/src/Economicon.Core/obj/...`), and then moves every `*.pdb` out of the
packed folder into `EconomiconPackSymbolsFolder` - beside the build, never inside it - writing `symbols.json`
among them in the same shape as `release.json`, so a folder of symbols on its own still says which system and
which version it belongs to. `EconomiconPackCheck` refuses a folder that still has a symbol file in it
(`ECON0008`), so the step itself stops a build that would hand them out; the check is the same one T1 proved
the step calls. The CI job hands the step `$RUNNER_TEMP/symbols` and uploads it as
`release-<system>-symbols`, after a failed run too, as the build and the runs already were.

Evidence: `pwsh scripts/check.ps1` GREEN in 120.4s. `PackedGameTests` and `ReleaseBuildStepsTests`, 25 tests,
all green, including the slow pack. The new ones:
`ThePackedFolder_NamesNothingOfTheMachineItWasPackedOn` (reads all 247 files of a real packed build),
`ThePackedFolder_HoldsNoDebugSymbols`, `TheSymbols_ArePackedOnTheirOwn_SayingWhichBuildTheyBelongTo`,
`CheckingAFolderWithDebugSymbolsStillInIt_IsRefusedByName` and
`ReleaseJob_UploadsTheSymbolsBesideTheBuild_AndNotInsideIt`. Each was red first: the scan named 30 files, the
symbols test listed the 15 symbol files, and the check test was re-run with `ECON0008` switched off to see it
go red before it was left on.

Looked at it myself: packed the game again and started it with the SDK folders taken off `PATH` and
`DOTNET_ROOT` emptied - `release-start.ps1` printed "The win-x64 build of version 1.0.0 is 85.8 MB in 247
files" and "It took 3.87 seconds from being started to the frame it drew, on direct3d12" (86.7 MB in 262 files
before, so the symbols were 0.9 MB and 15 files of the download). `idle-control.ps1` then played that same
folder through with a self-contained `econ`: the workshop bought at tick 726, the played run to tick 1428, the
saved slot carried on to tick 2704, and the carried-on and live runs hashing alike at `b73c74ecaffe72c2`. The
symbols folder holds the 15 files and `{"system":"win-x64","version":"1.0.0","files":15,"bytes":942976}`.

### Decision: how a build stops naming the machine that packed it (T3, 2026-12-25)
**Options:** measured here on `samples/IdleGame.Run`, win-x64, Release.
- `ContinuousIntegrationBuild=true` on the publish. A build of `Economicon.Core` with it carries
  `/_/src/Economicon.Core/obj/Release/net10.0/Economicon.Core.pdb` where the plain build carries the full
  checkout path, and its symbol file maps documents from `/_/*` instead of from the checkout folder. Nothing
  else in the folder changed, and the build still starts and plays (the numbers above).
- `PathMap` set by hand to the same effect. It is the same mechanism one level down - source link's
  `DeterministicSourcePaths` is what `ContinuousIntegrationBuild` turns on, and it builds the map from the
  repository root source link already knows - so doing it by hand means writing out a root the repository
  already publishes, in the packing step, for every repository that calls it.
- `DebugType=none`, which produces no symbols at all. No paths, and no symbols artifact either, so a crash
  report from a player could never be read back to a line of the game. Ruled out by the task itself.
**Sources:**
- <https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props>, *Build-related properties*: the
  property "indicates whether a build is executing on a continuous integration (CI) server"; set to true it
  "enables settings that only apply to official builds as opposed to local builds on a developer machine. For
  example, stored file paths are normalized for official builds." And the reason not to set it everywhere:
  "on a local development machine, the debugger isn't able to find local source files if file paths are
  normalized."
- <https://github.com/dotnet/sourcelink/blob/main/docs/README.md>: "By setting `DeterministicSourcePaths` to
  true the project opts into mapping all source paths included in the project outputs" onto values that do
  not depend on where the sources sit on disk or on the operating system, and it names that property as an
  example of what `ContinuousIntegrationBuild` turns on. It says to set it "on a build/CI server, never for
  local builds", because the debugger needs the unmapped paths to find local sources. Neither page names the
  root the paths are mapped onto; `/_/` is what the build wrote here, read out of the bytes.
- The measurements above, all run in this session, and the bytes of the packed files read directly.
**Chosen:** `ContinuousIntegrationBuild=true`, passed to the publish by the packing step alone. The repository
already uses exactly this for the packages it ships (`Directory.Build.props`, under `_IsPacking`), so a
release build and a published package now hide the machine the same way; an ordinary build keeps the real
paths, which is how a debugger finds the sources on the machine that built it.

Settings changed, each as narrowly as the work allowed:
- `quality/Economicon.Pack.targets`: the packing step is the task. `ContinuousIntegrationBuild` is a property
  of the publish it drives, not of any project, so no project file or shared settings file changed and an
  ordinary build is untouched.
- `.github/workflows/ci.yml`: the release job hands the step a symbols folder and uploads it, which is the
  task's last acceptance item.

Test rewritten with a reason: `ReleaseJob_UploadsTheBuildAndWhatTheDrivenRunsLeft_AfterAFailureToo` expected
two uploads and now expects three, because this task adds the third.

Chose `symbols.json` in the same shape as `release.json` over a field in `release.json` pointing at the
symbols: a download must not name a folder outside itself, and a symbols folder that travels on its own has
to say which build it is of.

Chose the author's name as the one text the leak scan accepts over dropping it from the build: every assembly
carries the author as its company, deliberately and identically on every machine, and it happens to start
with the name of the account that packs here. The scan reads each hit in the bytes around it and accepts one
the author's name covers, in whichever encoding that hit was found - the Windows version resource holds the
company name as two bytes a character, which is how the first version of the scan was still red after the real
leaks were gone.

Follow-ups noticed, not done here: the leak scan runs only on the build this PC packs, so the Linux and macOS
builds T5 adds are read by nobody until that task takes it to CI or packs them here; and `release.json` could
carry the program a player starts, which `release-start.ps1` is still told by hand (noted at T2 too).
