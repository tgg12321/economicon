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

## 2026-12-25 - T4: the licence of everything in the build, and a readme

A download now carries the licence of every library in it and a readme that says how to start it and why the
system will warn about it. The build gained `licences/` - its own `LICENSE.txt` (the engine's and the game's
AGPL) and one folder per package, named exactly as the package - and `README.txt`.

Three pieces:

- **A record in the repository.** `quality/licences/` holds one folder per package with that package's
  licence text verbatim, and a `README.md` saying where each text was taken from. Nine packages reach the
  idle game's download; the decision record below says why the text has to be on record rather than taken
  out of the packages at pack time.
- **The step collects it.** `EconomiconPackLicences` asks the project which packages its publish resolved
  (`quality/Economicon.PackDependencies.targets`, one target the step injects into that publish and nothing
  else imports), copies each one's folder into the build, copies the repository's `LICENSE` to
  `licences/LICENSE.txt`, and refuses the build (`ECON0009`) naming any package with no folder on record.
  A package named after the system it was built for - `Microsoft.NETCore.App.Runtime.win-x64` - is looked up
  without that suffix, so one record covers every system's build of it.
- **The readme.** `EconomiconPackReadme` writes `README.txt` for the system the build is for: how to start
  it (double-click on Windows, `./<program>` with `chmod +x` elsewhere), what an unsigned build looks like
  on that system (SmartScreen on Windows, Privacy & Security on macOS, nothing on Linux, which checks
  nothing), and where the licences are. `EconomiconPackCheck` now names the licence and the readme among the
  pieces a folder must hold, so a build handed to it without them is refused as one without its runtime is.

Evidence: `pwsh scripts/check.ps1` GREEN in 111.1s (and in 113.5s and 89.3s on two earlier runs of the same
change). `PackedGameTests` and `ShippedLicencesTests`, 27 tests, all green, including the slow pack. The new
ones: `ThePackedFolder_HoldsTheLicenceOfTheGameAndTheEngine` (read against the repository's own file, so a
build cannot ship an older copy), `EveryAssemblyAndNativeLibrary_HasItsLicenceTextInTheBuild`,
`TheReadme_SaysHowToStartTheGameAndThatWindowsWarnsAboutAnUnsignedBuild`,
`PackingADependencyWithNoLicenceOnRecord_IsRefusedByName`,
`TheReadme_SaysHowToStartTheBuildAndWhatTheSystemWarns` over win-x64, osx-arm64 and linux-x64, and five over
`ShippedLicences` itself: a build missing a package's licence, an empty licence file, the .NET runtime's
licence gone (which takes the program file with it), and its own licence gone. Each was red first: the
refusal test failed with the target missing, the readme tests the same, and the coverage tests were written
against a build with no `licences/` in it at all.

The coverage test is the one that would catch a dependency the step did not see: it reads the build's own
dependency file, which names every assembly and native library the folder holds and the library each came
from, while the step reads what the publish resolved. Two sources, and the test is the one a reader can
check against the folder.

Looked at it myself: packed the game into `tmp` and read the folder. `licences/` holds 12 files in 164 KB -
the AGPL, the .NET MIT and its third-party notices, MIT for three .NET packages and for NVorbis, Zlib twice
for FontStashSharp, stb's dual licence for StbTrueTypeNext, and two for `ppy.SDL3-CS` (the bindings' MIT and
SDL's own Zlib). Read every one of the 12 to be sure each is licence text and not a fetch that went wrong.
Read `README.txt` in full. Started the folder with the SDK folders taken off `PATH` and `DOTNET_ROOT`
emptied: "The win-x64 build of version 1.0.0 is 85.9 MB in 260 files" and "It took 2.26 seconds from being
started to the frame it drew, on direct3d12" (85.8 MB in 247 files at T3, so the licences and the readme are
13 files and about 140 KB of the download). Did not play the folder through the control API this time:
nothing in this task touches what the game does once it starts, and T3's run of it stands.

### Decision: where the licence text of a shipped package comes from (T4, 2026-12-25)
**Options:**
- **Taken out of the packages at pack time.** Measured here on the nine packages the idle game's download
  ships: eight of them (`ppy.SDL3-CS`, both FontStashSharp packages, `StbTrueTypeNext`,
  `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions`,
  `System.IO.Hashing`, `Microsoft.NETCore.App.Runtime.win-x64`) declare `<license type="expression">` in
  their nuspec and carry no licence text at all; only `NVorbis` declares `<license type="file">` and ships
  one. So a step that harvested packages would ship text for one package in nine and would have to hold the
  SPDX texts itself for the rest - which is the other option, with a harvesting step on top.
  Worse, it would be wrong where it did work: `ppy.SDL3-CS` declares MIT and ships the SDL native library,
  whose licence is Zlib and whose text is nowhere in the package (read its file list: nine native builds of
  SDL, one `.nuspec`, one readme, no licence).
- **A record in the repository, one folder per package.** The text is in the repository, read in this
  session from each project's own licence file, and the step copies the folders of the packages a build
  resolved. A new package with no folder stops the pack by name, which is the acceptance item asking to be
  told rather than to find out from a player. The cost: a package version that changes its licence needs the
  record updated by hand, and nothing checks that - the same cost the repository already carries for which
  packages are approved at all (`quality/Packages.props`).
**Sources:**
- <https://learn.microsoft.com/en-us/nuget/reference/nuspec#license>: the `license` element takes
  `type="expression"` (an SPDX expression) or `type="file"`, and only the file form puts text in the
  package. Read with the measurement above, which is what settled it.
- The nine packages' own `.nuspec` files and file lists in the local package folder, read in this session.
- Each project's own licence file, fetched in this session at the commit its package names where there is
  one: `ppy/SDL3-CS` `LICENCE` at `442a5a2`, `FontStashSharp/FontStashSharp.Base` `LICENSE.txt` at
  `55d5212`, `nothings/stb` `LICENSE` (StbTrueTypeNext's README says the port is under stb's own "Unlicense
  or MIT, at your option" and the repository has no licence file of its own), `libsdl-org/SDL`
  `LICENSE.txt`, and for the .NET packages the `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` of the runtime
  pack the build ships.
**Chosen:** the record in the repository. It is the only option that can be right for every package, it is
the one the acceptance item describes ("a dependency with no licence on record"), and the step's refusal
makes the gap loud the first time a package is added rather than silent in a download.

### Decision: how the step learns which packages a build ships (T4, 2026-12-25)
**Options:** all three tried here against the idle game's publish.
- **The publish's resolved files** (`@(ResolvedFileToPublish)`, read for `%(NuGetPackageId)`). Names every
  file in the folder and the package it came from, but in a full publish a project reference to a project
  this repository also ships as a package carries that package's id: the run asked for licence records for
  `Economicon.Audio`, `Economicon.Core`, `Economicon.Persistence`, `Economicon.Platform`,
  `Economicon.Reports` and `Economicon.Sim`, which are the repository's own code.
- **What the publish resolved out of packages** (`@(RuntimeCopyLocalItems)`, `@(NativeCopyLocalItems)` and
  `@(RuntimePackAsset)`). The same run gave exactly the nine packages and nothing of the repository's own,
  including `SDL3.dll` under `ppy.SDL3-CS` and the runtime pack under its own name.
- **The build's dependency file** (`<program>.deps.json`), which says of every library whether it is a
  `package`, a `project` or the `runtimepack`. True to what shipped, but MSBuild has no JSON reader: a task
  built by `RoslynCodeTaskFactory` in a file with no SDK cannot reference `System.Text.Json` (tried:
  `MSB3755`, the reference is resolved against the MSBuild tools folder, where it is not, and the properties
  that would name the running runtime's folder are empty outside an SDK project).
**Sources:** the three runs above, their output read in this session; `Microsoft.NET.Publish.targets` of the
pinned SDK, read for what `ComputeResolvedFilesToPublishList` returns (nothing: it has no `Returns`, which is
why a nested build of that target came back empty).
**Chosen:** the package lists, through one target (`EconomiconPackDependencies`) that the step injects into
the publish with `CustomAfterMicrosoftCommonTargets` - a property only the step sets, so no ordinary build
imports it and the packing machine stays out of the build (T3's theme). The dependency file is used too, by
the test rather than the step: `ShippedLicences` reads it, so the two see the build through different eyes
and a file the step's lists missed is still caught.

Chose a folder per package over a file per package: `ppy.SDL3-CS` ships two things under two licences, so one
file per package could not have held both.

Chose `README.txt` written per system over one readme naming every system's warning: a Linux build that
explained SmartScreen would be telling a player about a system they are not on.

Chose to let the check refuse a folder with no licence or readme in it, which renamed
`CheckingAnEmptyFolder_NamesTheProgramTheRuntimeTheNativeLibraryAndThePacks` to
`CheckingAnEmptyFolder_NamesEveryPieceThePlayerWouldBeMissing` and added those two pieces to the two other
tests that write a folder the check accepts: the check is what says whether a folder is a build a player
could be given, and a build nobody may legally keep is not one.

Notes for review added by this change, each a file `quality/protected-paths.txt` marks `open`:
`quality/Economicon.Pack.targets` and the new `quality/Economicon.PackDependencies.targets` (the packing step
and the one target it injects, which is the task), and the 12 files of `quality/licences/` (the licence
record itself, which is the task). One test renamed, named above, with its reason.

The red check T3 saw has a reason at last. Six runs over exactly this change: four GREEN, and two RED with
the same cause, caught the second time by the stop hook, which prints the whole report instead of its tail -
"The active test run was aborted. Reason: Test host process crashed", with no test named and nothing failed.
Both reds were on a busy PC (64 per cent and 54 to 69 per cent of it in other programs); the greens were too,
so load alone does not tell the two apart.

What is known now: the fast tier is run with `--blame-hang-timeout 5m`, so a test host that is killed or dies
is reported exactly that way, and the run writes its evidence into the results folder - which `check.ps1`
removes in its `finally` whatever happened, which is why neither red left anything to read. It is not this
task's change: T3 saw it before any of this, and the two halves of the fast tier were each run three times on
their own here, with the results kept, and came back clean six times out of six (quality, then engine, Debug,
the same filters and hang timeout the gate uses).

Follow-up for the owner, because the fix is in a file only he changes: `scripts/check.ps1` should keep its
results folder when the run was not green, or copy the blame output out before removing it. Until it does,
the next red of this kind will again say only that a host died.

Follow-ups noticed, not done here: the licence coverage test reads only the build this PC packs, so the Linux
and macOS builds T5 adds are unread until that task takes it to CI (the same gap T3 left for the leak scan,
and the same fix); the .NET apphost - the program file, Microsoft's, renamed to the game - is covered by the
runtime's own MIT text rather than by a record of its own, because the apphost pack's item carries no package
id to record it under; and a folder packed twice keeps the licence folder of a dependency that has since been
dropped, which no caller does and the report does not count.

## 2026-12-25 - T5: the Linux and macOS downloads, packed and proved in CI

The `release` job no longer names a system of its own: it takes its matrix from `.github/ci-machines.ps1`,
the script that already chooses every other job's machines, which now also writes `release` (the systems to
pack, each with the extension that system puts on a program) and `builds` (how many of those downloads
reported their numbers). Windows and Linux x64 pack on every run; the Mac joins every night and in a run
started by hand, on the same events and for the same two reasons it joins the gate. The matrix row carries
the extension and not the program's name, so the game's own name stays in the workflow, which names its
project too. Every step of the job is unchanged, so the Linux and the macOS builds go through the same
archive, the same expansion into an empty folder, the same path with every `dotnet` folder taken off it, the
same one-tick start and the same new-game-save-restart-load play as the Windows build already did.

Two things the other two systems need that Windows does not: a Linux runner carries no GPU driver and no
display server, and the game draws a window into one. Both belong to the machine a player would already have
rather than to the download, so one Linux-only step installs Mesa's Vulkan driver and starts Xvfb, as the
gate action does for the tests that draw. macOS needs neither.

The new `release-numbers` job is the one place a run says how big each download is and how long each took to
draw its first frame: it downloads every packing job's run folder by pattern, and `.github/release-numbers.ps1`
prints them as one table. Red unless as many numbers files arrived as the machines job says, and unless every
one carries a size and a start time - a packing job that uploaded nothing, or a run that drew nothing, is
otherwise a table with a row quietly missing.

Evidence: `pwsh scripts/check.ps1` GREEN in 135.7s. `ReleaseNumbersTests` (5, slow because each starts pwsh:
every system reported; one system never reported; no system reported at all, where the download step leaves no
folder behind; a build reporting no size; a build reporting no start time), `ReleaseBuildStepsTests` grew
three (the matrix comes from the machines job, which is also the one that says the two systems pack on every
event and the Mac on two of them, run for all four events; Linux gets its driver and its display before the
build is started; the numbers job reports every build after a failure too) and `CiMachinesTests` holds the
release matrix and the count for every event. One more in `CiWorkflowTests`: every `needs.machines.outputs.`
name the workflow reads must be one the machines job declares. That last test was written because this change
had exactly that bug - the script wrote `release` and `builds`, the job declared neither, and an undeclared
output is not an error anywhere: the reader is handed an empty string, so the matrix would have run no job at
all. Proved it catches it by taking the two lines out again: red, then green with them back.

Looked at it myself: packed all three systems on this PC and read the folders. 260 files and 85.9 MB for
win-x64, 260 and 89.2 MB for linux-x64, 259 and 91.7 MB for osx-arm64, each with its own native library
(`SDL3.dll`, `libSDL3.so`, `libSDL3.dylib`), the same nine licence folders, a `README.txt` written for that
system (the Linux one says to `chmod +x`, the macOS one also says what Privacy & Security will ask) and 16
symbol files beside each build rather than in it. Then the whole Windows job by hand with the SDK folders off
`PATH` and `DOTNET_ROOT` emptied: archived to 36.9 MB, expanded into an empty folder, started - "The win-x64
build of version 1.0.0 is 85.9 MB in 260 files", "It took 7.32 seconds from being started to the frame it
drew, on direct3d12" - and played through, buying the workshop at tick 738, playing to 1440, carrying the slot
on to 2688, and the carried-on and live runs hashing alike at `53643aa10ad33e49`. Last, ran
`release-numbers.ps1` over that job's real run folder: it read the 110-byte numbers file and ignored the 8 KB
run report beside it, printed "win-x64 1.0.0 85.9 MB in 260 files 7.32 s to the frame it drew", and went red
on `-Expected 2` saying which one arrived.

The Linux and macOS downloads are packed but not started here: this PC has neither system. The first run on a
pull request is where they start and play, which is what this job exists for.

### Decision: on which events CI packs a download (T5, 2026-12-25)
**Options:**
- **All three systems on every run.** Every goal's pull request would prove all three downloads before it
  merged. Measured here: the whole job by hand on this PC is 226 s for win-x64 - pack 6 s (incremental; 32.2 s
  for the first pack of a system, 25.6 s and 25.3 s for the other two), the self-contained `econ` 174.2 s, the
  archive 5.4 s for 36.9 MB, the expansion 0.8 s, the start 8.4 s and the three driven runs 31.1 s. A hosted
  two-core runner runs this repository's work two to four times slower, so ten to fifteen minutes a system.
- **Windows and Linux x64 on every run, the Mac every night and by hand** (chosen).
- **All three on `main` and nightly only,** which goal.md's *Risks* offers as the answer if the packing costs
  more than a few minutes a push.
**Sources:**
- <https://docs.github.com/en/billing/concepts/product-billing/github-actions>, read in this session: Linux
  2-core $0.006, Windows 2-core $0.010 and macOS 3-core or 4-core $0.062 a minute, with "jobs that run on
  Windows and macOS runners hosted by GitHub cost more to run than jobs on Linux runners". Twelve minutes on
  each of the three is about $0.93 a push, $0.74 of it the Mac's.
- The measurements above, run in this session on the owner's PC.
- `.github/ci-machines.ps1`'s own header: hosted Macs are few, and first branches and then merges waited for
  one longer than for everything else (owner, 2026-12-22 and 2026-12-23).
**Chosen:** Windows and Linux x64 on every run, the Mac every night and by hand. The matrix's jobs run beside
each other and the run is already bounded by a 90-minute check matrix, so the second system adds no
wall-clock time to a push - the question is only minutes and queue, and both of those are the Mac's. The two
cheap systems stay on every pull request, which is the one full run a goal's branch gets and so the only
place a download can be proved before it merges. Recorded for the owner as A3 in questions.md, because the
consequence is his to reverse: a Mac-only fault in a download is found the night after a merge, not before it.

Chose one Linux step that installs the driver and starts the display over two steps, and over adding the
gate action to this job: the action runs the whole gate, which this job has no business running, and the two
commands are the machine being made ready once.

Chose `-ErrorAction SilentlyContinue` on the report's one `Get-ChildItem` over testing for the folder first:
a download whose pattern matched nothing leaves no folder, and a report of no systems is the answer there,
not a stop over a missing path.

Notes for review added by this change, each a file `quality/protected-paths.txt` marks `open`:
`.github/ci-machines.ps1` and `.github/workflows/ci.yml` (the matrix, the Linux step and the reporting job,
which are the task) and the new `.github/release-numbers.ps1` (the report itself). goal.md's *Risks* says to
keep process scripts out of `scripts/`, which is where these sit.

Follow-ups noticed, not done here: `release.json` could name the program a player starts, which would take
`IdleGame.Run` out of the workflow altogether and spare every caller the extension (the same follow-up T2
left); the licence coverage test still reads only the build this PC packs, so the two new systems' licence
folders are checked by the packing step's own refusal and not by a test over the folder - taking that test to
CI would close it; and the self-contained `econ` publish is 174 s of the 226 s job, which a cached publish or
a single `econ` artifact shared by the three jobs would cut if CI minutes ever matter more than the job
standing on its own.

Five runs of `scripts/check.ps1` over this change: four GREEN and one RED whose failing test was not captured
(the run was filtered to its summary lines, and the results folder is removed in `check.ps1`'s `finally`).
Of the earlier reds, one named `Screenshot_OfARegisteredView_WritesThatViewsPictureIntoTheRunFolder_AtTheSizeAsked`,
which says a view "left 1 sprites out of its picture in 8 tries" and only reports that while other programs
are using most of the PC - it was green on its own immediately after and in every run since. Nothing in this
change touches rendering. This is the same follow-up T4 left the owner: until `check.ps1` keeps its results
folder when a run is not green, a red of this kind says only that something failed.

The crash above came back twice in the stop hook's own runs of the gate at the end of this session, then went
green twice. Both halves of the fast tier were run on their own here with their results kept - engine 2,983
tests, quality 363 - and both passed, so it is in the combined run and not in this goal's change. Parked as
Q1: the fix is in `scripts/check.ps1`, which is the owner's. No task is blocked by it.

## 2026-12-25 - T6: the mods folder waits on the mods themselves

Merged `origin/main` first, as goal.md's *Dependencies* says to. The idle game's data mod
(`samples/IdleGameMod`) is on `main`, but the C# mod this task's second and fifth acceptance items name is
not: `samples/IdleGameCodeMod` and `samples/IdleGameCodeMod.Screens` exist only on `origin/goal/m7-idle-mods`,
a branch 113 commits ahead of `main` and not merged, and `m7-idle-mods` has no plan.json yet. Nothing in the
repository carries code and loads with the idle game - the only code-carrying packs are
`testmods/packs/testpack-mod-sorting-last` and `testpack-rebuilt-code`, both built against the test mod's own
modules. So T6 is marked blocked with "waits on `m7-idle-mods` reaching main", which goal.md says is not an
owner question, and no stand-in mod was built: a mods folder proved with a pack invented here would have to be
re-proved against the real ones, and building the idle C# mod is `m7-idle-mods`' own task.

What the task will need when it is unblocked, found while reading: `IdleGameRun.OpenThePacks` opens exactly
four roots under `IdleGameRun.BesideTheProgram` (`samples/` beside the program) and `TheContent` builds its
module list from four fixed `IModule`s with no pack code at all, so the mods folder is a change to both;
`IdleGameRun.Report()` already names every pack of the set by manifest ID, so the second acceptance item's
"the run's own report names them" needs nothing once the mods are in the set; and `NamedPacks.TheCodeOf`
(`src/Economicon.Cli/NamedPacks.cs:68`) is the one place in the repository that loads a pack's code for a run
(`LoadedCode.Of` then `PackModules.Of`, then `ModuleCatalog.With`), which is the path the game's own loader
should follow.

## 2026-12-25 - T7: the headless game checked under the build games ship as

The `native-aot` job already published `econ` - which carries the idle game's module - with NativeAOT and
compared `info`, the rules samples, the diagnostics run and the `core-load` hash trail between the two builds
of the commit. What it never did was play the game itself and compare its state. Two steps now do: one plays
`scenarios/idle-mod.json` and `scenarios/idle-restart.json` with the regular-runtime build and then with the
native binary, and one pulls the hash trail out of each of the four reports and compares the two builds'
trails per scenario. The two scenarios are named in the step rather than globbed, so a scenario of another
game added later does not silently join this check, and one of them restarts the game - a restart clears and
rebuilds every store a run has filled, which a straight run never reaches.

The trails are pulled with the same `grep -o '"hashTrail":...'` the `core-load` step uses, over the report
and not the whole file: a report also carries the times the run measured, which differ between any two runs.
Each trail is then held to `test -s`. That guard is the bug this task's own step would otherwise have had:
two reports a grep found no trail in are two identical empty files, and `cmp` of them passes while comparing
nothing.

Evidence: `pwsh scripts/check.ps1` GREEN in 113.0s. New `IdleNativeStepsTests` (6): the headless game is
published ahead of time and suppresses no trim or ahead-of-time warning; both scenarios are played by both
builds of the commit; the two builds' state hashes are compared for every scenario played; an empty trail is
refused; one of the scenarios compared really restarts the game (read out of the shipped scenario file, so
renaming the command breaks the test); and the scenarios are played before they are compared. Red first with
four of the six failing, green with the steps in.

Looked at it myself, because CI could not be asked for a branch with no pull request: published `econ` for
win-x64 with `-p:PublishAot=true` on this PC (exit 0, and not one warning of any kind in the whole publish),
then ran both scenarios with the native binary and with the regular build and compared the trails the way the
step does. `idle-mod` 362 bytes and `idle-restart` 323 bytes, both byte-identical between the two builds.
Then proved the comparison can go red: one hexadecimal digit changed in a copy of a trail made `cmp` exit 1
naming the character, and `test -s` over an empty file exited 1.

### Decision: how "no trim and no ahead-of-time warning" is held (T7, 2026-12-25)
**Options:**
- **Rely on the repository's warnings-as-errors, and test that the publish step suppresses nothing**
  (chosen). `quality/Economicon.props` sets `TreatWarningsAsErrors` and `IsAotCompatible` for every project.
- **A step that reads the publish output and fails on a line matching "warning IL".** Catches the same thing
  one step later, and only if the publish was allowed to finish.
**Sources:** the installed compiler's own targets, read in this session:
`~/.nuget/packages/microsoft.dotnet.ilcompiler/10.0.16/build/Microsoft.NETCore.Native.targets:31` defaults
`IlcTreatWarningsAsErrors` to `TreatWarningsAsErrors`, line 283 turns that into `--warnaserror` for the
compiler, and lines 287 and 288 show the only two properties that take the warnings away again -
`SuppressTrimAnalysisWarnings` and `SuppressAotAnalysisWarnings`, as `--notrimwarn` and `--noaotwarn`. The
local publish above, which emitted no warning at all.
**Chosen:** the first. A warning already fails the publish, so the one thing a check can add is that nobody
quietly takes it away: the test holds the publish step to carrying neither suppression, nor `NoWarn`, nor a
`warnaserror` of its own. Reading the log for a word would pass on a log that changed its wording.

Chose two shell loops over four and six explicit steps: the two scenarios go through exactly the same
commands, and a failure names the scenario through the paths `cmp` and `test` print.

Notes for review added by this change: `.github/workflows/ci.yml` (the two steps, which are the task), a file
`quality/protected-paths.txt` marks `open`.

Two runs of `scripts/check.ps1` over this change, the first RED and the second GREEN with nothing changed
between them but my own scratch folder being removed. The first named two failures, neither in anything this
change touches: `Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole` (the control client
read past the end of a stream) and
`Start_InATestHostThatIsThenKilled_EndsTheProgramAndWhatItStarted` (a process id file under
`tmp/quality-tests` still held by another process). Both are the same kind of red Q1 is parked for, and the
run reported 56% of this PC in use by other programs.

Follow-ups noticed, not done here: the job now plays the idle scenarios twice over - once here against the
regular build and once in the replay loop below, which records with the regular build and plays back with the
native one - and the two could share one recording if the job's minutes ever matter; and the `core-load`
trail comparison above has no `test -s` of its own, so it would pass on two reports a grep found nothing in,
which is the gap this task closed for the idle trails only.

## 2026-12-25 - T8: a second game, from its own repo, through the same step

The reuse the goal asks for is proved by a game that is not in this repository's solution at all. The tests
write a small game into a scratch folder in the shape `../tradegame-game` has - its own `Directory.Build.props`
importing `quality/Economicon.props`, its own `Directory.Packages.props` importing `quality/Packages.props`,
its own content pack, and no solution - then pack it by calling the step from that folder, naming its project
the way a line in that repo would. The packed folder is then started the way a player's machine starts one:
with every folder a dotnet was found in taken off the path and `DOTNET_ROOT` emptied. It prints the engine it
was compiled against, read out of the assembly beside it, and the one pack that travelled with it.

That second build is 215 files and 86.0 MB against the idle game's build, and it took 5.1 s to pack warm
against the idle game's 25 s, so it is the small project the goal asked for and not a second copy of the
first. For comparison, `samples/SampleScene.Run` packs clean too (288 files, 90.0 MB, 23.6 s, 10 content
packs) - tried first this session and set aside as being the bigger of the two games, not the smaller.

**A bug the task found and fixed.** The step read `EconomiconPackProject` as a path relative to its own
folder, so a game repo naming its project the way it does in every other command - `src/Game/Game.csproj`,
from the repo it is standing in - was told "there is no project there" about a project that was there. The
path is now resolved against `MSBuildStartupDirectory`, the folder the step was started in; an absolute path
is unchanged, which is what every existing caller passes. This is the one input the goal's own use reaches
that the step got wrong, so it is a fix inside the task and not a follow-up. Red first: the new pack ran from
the game's folder and failed with ECON0005 naming `Game.csproj`.

`WithoutAnSdkOnThePath` moved out of `ReleaseStartTests` into `WithoutAnSdk.OnThePath`, unchanged, because
both the release-start script's tests and the run above need the same environment.

Evidence: `pwsh scripts/check.ps1` GREEN in 101.2s, and GREEN in 347.8s on an earlier run of the same tree
while the PC was busy. All 27 tests of `PackedGameTests`, fast and slow, pass: the two new ones in
`ASecondGameFromItsOwnRepo`, `TheSharedSettings_NameNothingOfTheIdleGame`, the two cases of
`TheSettingsAGameRepoImports_DoNotImportThePackingStep`, and the idle game's own twelve unchanged.

Each new test proved able to go red, since all four were green the moment they were written:

- `ASecondGameFromItsOwnRepo` - both tests red with ECON0005 before the path fix above.
- `ThePackedFolder_StartsAndRunsWhereNoSdkIsOnThePath` - the packed `Game.exe` with
  `System.Private.CoreLib.dll` moved out of its folder, started in the same no-SDK environment, printed
  "Failed to create CoreCLR" and exited 137. Nothing on that path stands in for a runtime the build is
  missing, which is what the test is for.
- `TheSharedSettings_NameNothingOfTheIdleGame` - a line reading `# IdleGame` appended to
  `quality/CodeMetricsConfig.txt` failed the test naming that file.
- `TheSettingsAGameRepoImports_DoNotImportThePackingStep` - an import of `Economicon.Pack.targets` added to
  `quality/Packages.props` failed that case and left the other passing.

Looked at it myself, beyond the tests: packed the small game by hand with the line `docs/formats/release-build.md`
now gives, from the game's own folder with a relative path to the engine's step and no folder properties at
all, and it left `bin/pack/win-x64/` and `bin/pack/win-x64-symbols/` beside the project as the doc says;
started the packed `Game.exe` with the path scrubbed and read "Economicon contract v0, 1 pack" back with exit
0; and read `release.json` of all three builds packed this session.

**`tradegame-game` cannot be affected by what this goal changed** (the fourth acceptance item, taken as the
evidence rather than a run of that repo's gate, which is outside this repository). `tradegame-game` imports
exactly two files of the engine: `quality/Economicon.props`, from its `Directory.Build.props`, and
`quality/Packages.props`, from its `Directory.Packages.props`. `git diff main...HEAD -- quality/` is additions
only - `Economicon.Pack.targets`, `Economicon.PackDependencies.targets` and `quality/licences/**` - and
neither imported file, nor `.editorconfig`, `Directory.Build.*`, `global.json` or any other shared settings
file, is in the whole goal's diff. The two new files reach no ordinary build either: the step is a plain
`<Project>` with no `Sdk`, run by name, and the dependency targets only arrive through
`CustomAfterMicrosoftCommonTargets`, which only the step sets. `TheSettingsAGameRepoImports_DoNotImportThePackingStep`
is what keeps that true: it fails if either imported file ever names the step. And the pack test above builds
a game of exactly `tradegame-game`'s shape against these settings, so a game repo's own build is not only
unaffected but packable.

Chose a game written by the test over `samples/SampleScene.Run` for the second project: goal.md asks for "a
second small project in a test", a game outside the solution is the stronger proof that nothing of this
repository is needed, and it is the only shape that also answers the shared-settings risk this task is named
for.

Chose a program that reads the engine's name off the assembly beside it and counts the pack manifests under
its own folder, over one that makes a graphics device and draws: the packing step is what is under test, and a
device would put a GPU between the test and its answer. What the drawn frame proves is already proved by the
idle game's build in CI (T2) and by `samples/SampleScene.Run`.

Notes for review added by this change: `quality/Economicon.Pack.targets` (already noted as a quality setting),
for the one-line path fix above. No test was removed, renamed or skipped and nothing was suppressed.

Follow-ups noticed, not done here: `docs/formats/` is where the release build's doc went, and nothing indexes
that folder, so a reader finds it by name; the second game is packed for Windows only, because this PC can
start what it packs and the step's own refusals cover the other two systems (T5 packs all three in CI)
- *wrong, and done in T11: on a Linux or macOS runner that start ran nothing at all*; and
the small game's publish rebuilds the engine for `win-x64` into the worktree's own `bin/`, as the idle pack
test already does, which is a few seconds of the slow tier a shared published engine would save.

## 2026-12-25 - Adversary round 1: FIX FIRST, three bugs

Merged `origin/main` (21 commits) before the review and ran the fast check: GREEN in 334.2s. The goal touches
nothing under `src/Economicon.Render`, `src/Economicon.UI`, `src/Economicon.Host` or a shader, so the full
check was left to CI, as the workflow doc's *Review once per goal* says.

The adversary read the whole goal in its own worktree and ran the Quality project's slow tier, which the fast
check does not reach. Verdict **FIX FIRST**, three findings, all three confirmed here by reading the code:

1. **The full gate is red on HEAD** (`tests/Economicon.Quality.Tests/PackedGameTests.cs:103`).
   `ThePackedFolder_HoldsTheGamesContentPacks` asserts the packed build holds exactly four `pack.json`. The
   `origin/main` merge made in this session (75a79a3b) added a fifth pack to the idle game:
   `samples/IdleGame.Presentation/IdleGame.Presentation.csproj:49` now ships `packs/economicon.ui/**` and
   `samples/IdleGame.Run/IdleGameRun.cs:688` opens it as a fifth root. The adversary's run:
   `Failed: 1, Passed: 358, Total: 359`, expected 4 but was 5. The *Done when* item "The full gate and CI are
   green on all three systems" is not met, and the pull request's CI would be red. **Task T9.**
2. **The machine-name scan cannot be green on a hosted Linux or macOS runner**
   (`tests/Economicon.Quality.Tests/BuildMachineNames.cs:38`). `Names()` uses `Environment.UserName` as a bare
   literal needle over every byte of every shipped file. On GitHub-hosted Linux and macOS the login name is
   `runner`, which occurs as library metadata inside `SDL3-CS.dll` and `System.Text.RegularExpressions.dll`
   (`Runner _runner StackHe` in the pinned runtime pack, in the `linux-x64` and `osx-arm64` packs alike). The
   Quality tier runs `-Full` on `ubuntu-latest` on every push and pull request
   (`.github/workflows/ci.yml:388-407`) and on `macos-latest` nightly, so two of the three systems are red.
   The adversary proved it by setting the needle to `runner` over a real pack: two false hits. **Task T10.**
3. **The second game's no-SDK proof only works on Windows**
   (`tests/Economicon.Quality.Tests/PackedGameTests.cs:301`). `ASecondGameFromItsOwnRepo` always packs
   `win-x64` and then executes `Game.exe`; on the ubuntu-latest Quality job and the macOS check that is a
   Windows PE handed to `exec`, which fails with ENOEXEC. T8's note that "this PC can start what it packs" is
   true of this PC only, and this test does not run only on this PC. **Task T11.**

Findings 1 and 3 came as reproduced or reasoned-from-code claims and both check out against the files; finding
2's needle and its two hits were reproduced by the adversary over a real build. No disagreements.

The 18 guard notes all sit on `open` files (CI and quality settings) and each has its reason in the matching
task entry; the one renamed test has its reason in T4. Nothing hides a failure.

Follow-ups the adversary raised that the goal's own use does not reach (not tasks):

- `release-start.ps1`'s happy path is exercised only by the CI job; `ReleaseNumbersTests` feeds hand-written
  files in that shape, so a field renamed in one script would not redden the other.
- Packing twice into one folder keeps the licence folder of a dropped dependency and the previous system's
  native library, and the check still passes. No caller packs twice.
- `EconomiconPackSystem` accepts any `win*`/`linux*`/`osx*` identifier although the doc and the matrix name
  exactly three; a build for another would fail later, at the missing native library.
- `release.json` still does not name the program a player starts, so the workflow hard-codes `IdleGame.Run`
  plus a matrix extension (already noted three times in earlier entries).
- Nothing checks that a licence copy in `quality/licences/` still matches that package's current terms, the
  acknowledged cost of A2.

## 2026-12-25 - T9: the packed-pack check follows the game, and two packs no longer publish at once

`ThePackedFolder_HoldsTheGamesContentPacks` asserted the packed build held exactly four `pack.json`, which
the `origin/main` merge turned red by giving the idle game a fifth pack. It is now
`ThePackedFolder_HoldsEveryPackTheGameOpens`: `ThePacksTheGameOpens` names the five packs
`samples/IdleGame.Run/IdleGameRun.cs`'s `OpenThePacks` opens under `IdleGameRun.BesideTheProgram`
(`samples/economicon.ui/pack.json`, `samples/IdleGame/pack/pack.json`, and the look, screens and keys packs),
and `PacksMissingFrom` reports which of them a packed folder's file list does not hold. A sixth pack the game
gains no longer reddens the build; a pack the build is missing names itself.
`APackedFolderWithOneOfThosePacksDropped_NamesTheOneThatIsGone` is the probe for that: it takes the real
packed folder's own file list, drops the first pack out of it and asserts the check reports exactly that pack.
Reverting the helper to count `pack.json` files would make the probe fail, because a count says nothing about
which file is gone.

The reason for the rename (tests/Economicon.Quality.Tests/PackedGameTests.cs): the task changes what that
test asserts, from a number to the names, so the old name no longer describes it. The guard scan in fact
raises no note for it - the 18 notes of this goal's runs are all CI and quality settings - so the reason sits
here against a note the scan does not give rather than one it does.

**The slow tier was red for a second reason, and this fixed it too.** With the count fixed, five runs of
`dotnet test tests/Economicon.Quality.Tests -c Release --filter TestCategory=Slow` failed 3, 13, 17 and 17
tests with `The process cannot access the file ... because it is being used by another process` on
`artifacts/Economicon.Analyzers.dll` and `src/Economicon.Platform/obj/Release/net10.0/Economicon.Platform.dll`,
and with `TimeoutException` on builds that then took longer than their five minutes. The cause is
`quality/TestAssemblyInfo.cs`: the test assemblies are `[Parallelizable(ParallelScope.Fixtures)]`, and this
goal added two fixtures that each publish the engine for `win-x64` into this worktree's own `obj/` -
`APackedWindowsBuild` (T1) and `ASecondGameFromItsOwnRepo` (T8). Run in the same shift, their two compilers
write the same files. `PackedGameTests` alone was green (28 of 28, 1 m 30 s) because nothing else published
beside it; the whole tier was red because `DesktopOnlySdlRuntimesTests` and `PublicApiGateTests` publish too.
Both publishing fixtures are now `[NonParallelizable]`, the pattern the repository already uses for fixtures
that cannot share (tests/Economicon.Audio.Tests, tests/Economicon.Cli.Rendering.Tests and others). This is in
T9's scope because its fourth item is the slow tier green on this PC, and because a check that only holds on
an idle PC is wrong (docs/agents/workflow.md).

Chose `[NonParallelizable]` on the two fixtures over a build lock or a shared pre-published engine: it is two
lines, it is how this repository already serializes fixtures that cannot share a resource, and it costs the
tier nothing measurable (13 m 35 s with it, against runs of 10 m 17 s, 7 m 24 s and 19 m 51 s that failed).
A shared published engine would be faster but is a change to the packing step itself, which no *Done when*
item asks for; it stays the follow-up T8 already recorded.

Evidence, both on this PC while the owner's own programs used part of it:

- `dotnet test tests/Economicon.Quality.Tests -c Release --filter TestCategory=Slow`:
  `Passed! - Failed: 0, Passed: 360, Skipped: 0, Total: 360, Duration: 13 m 35 s`.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 296.0s`.
- The packed build itself: `APackedWindowsBuild` packs the idle game for `win-x64` and all 13 of its tests
  pass, so the five packs named above are in a real folder and not only in a list.

Follow-ups noticed, not done here: the pack names live in the test rather than in the game, so a pack the
idle game gains has to be added here as well as to its load order - the test cannot read the load order
without referencing the game's program, which the Quality tests do not do; and the two remaining heavy
fixtures that build this repository (`DesktopOnlySdlRuntimesTests`, which builds `econ` for three systems,
and `PublicApiGateTests`, which runs a whole nested check) are still parallel with each other, which is what
the tier survived before this goal and what it survives now.

## 2026-12-25 - T10: the leak scan reads what this machine wrote, and the account name as a folder

The scan over a packed build (`tests/Economicon.Quality.Tests/BuildMachineNames.cs`) read the account name as
a bare word over every one of the 264 files a build ships. On a hosted Linux or macOS runner that word is
`runner`, and two of the files hold it: `System.Text.RegularExpressions.dll` names a field `_runner`, and
SDL3-CS carries `/home/runner/work/SDL3-CS/SDL3-CS`, the path of the hosted runner that built *that package*.
Two false hits, and the Quality tier is `-Full` on `ubuntu-latest` on every push and on `macos-latest`
nightly, so the goal's "green on all three systems" could not hold. Both were read out of the real files
first (`ppy.sdl3-cs/2026.1002.1/lib/net8.0/SDL3-CS.dll` and
`microsoft.netcore.app.runtime.win-x64/10.0.16/.../System.Text.RegularExpressions.dll`), not taken from the
review on trust.

The needle changed shape twice over, because the two hits are two different mistakes:

- **It reads only what this build wrote.** The publish copies a package's assemblies and native libraries
  byte for byte out of the package cache, so those files hold the same bytes whoever packs and cannot have
  reached a name of this machine; what they do hold is the machine that built the package, which is nothing
  this build can fix. `WhatThePublishWrote` drops them, by asking the build's own dependency file which
  dependency brought each file - the same reading the licence check already does, now in
  `ShippedDependencies` so both use one copy of it. Over a real pack that is 68 of 264 files: the 13 engine
  assemblies and their documentation, the game's three, the program, the report, the readme, the licence
  texts and the five content packs. The 196 it no longer opens are the .NET runtime and the libraries.
- **The account name is a folder, not a word.** `Names` looks for `/<account>/` between separators (in both
  encodings, and with the separator written the three ways `Separations` already covered), because every leak
  of an account name is a path through a folder it names. `_runner` is not that, and neither is any of the
  ordinary identifiers an account called `runner` or `build` would otherwise find.

The author's name is no longer a special case. It was one because the bare word `Trenton` hit the company
name every assembly carries on purpose; `/Trenton/` does not, so `DeclaredAuthor`, `CoveredBy` and the
hit-by-hit scan that read around each match are gone (37 lines). This makes the scan stricter, not looser: it
no longer accepts any hit.

What the scan still catches, each as a test that is red without the fix it covers
(`tests/Economicon.Quality.Tests/BuildMachineNamesTests.cs`, fast, 6 tests, 137 ms):

- `NamedUnder_AnAssemblyHoldingThePathOfItsOwnSymbolFile_NamesThatFile` and
  `NamedUnder_ASymbolFilesSourceLinkMapOfTheCheckout_NamesThatFile`: the two leaks T3 found, in the shapes it
  found them in - the debug directory's path to the symbol file, and the source-link map with its separators
  doubled the way JSON writes them. Both name the file they are in.
- `NamedUnder_APathThroughTheHomeFolderOfTheAccountThatPacked_NamesThatFile`: a path through the home folder
  with nothing of the checkout in it, which is what the account-name needle alone catches (the package cache
  the compiler read).
- `NamedUnder_TheAccountNameAsAWordInsideAnAssembly_NamesNothing` and
  `NamedUnder_APathInsideAFileAPackageBrought_NamesNothing`: the two false hits, one per half of the fix.
  Each half was proved load-bearing by reverting it and running the six: the bare-word needle reddens the
  first of these and the home-folder test; dropping the file filter reddens the second.
- `NamedUnder_TheCheckoutWrittenAsTwoBytesACharacter_NamesThatFile`: the Windows version resource's encoding,
  which is what the first version of this scan was still red on after the plain-text hits were gone.

Over the real packed build (`PackedGameTests.APackedWindowsBuild`, 15 tests green):
`ThePackedFolder_NamesNothingOfAHostedRunnerAsTheAccountThatPackedIt` scans the whole pack as if the account
were `runner` - the probe the review asked for, green where it was two hits - and
`TheScan_ReadsWhatThisMachineCompiled_AndNotTheCopiesOfAPackage` holds the file filter to naming
`Economicon.Core.dll` and `IdleGame.Run.exe` and not the runtime or `SDL3.dll`, because a filter that
excluded everything would pass the leak scan silently.

Looked at it myself rather than only at the tests: packed the idle game by hand into `tmp/` and listed the 68
files the scan now reads (above), then read the bytes of `Economicon.Core.dll` out of that pack and out of an
ordinary build of the same project. The packed one holds neither the checkout path nor the account folder;
the ordinary one holds both. That is the needle matching a real leak and a real build in the same pair of
files.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 399.1s (other programs used 67% of this PC).
`dotnet test tests/Economicon.Quality.Tests --filter` over the scan, the packed fixture and the licence
tests: `Passed! - Failed: 0, Passed: 26`.

No settings, CI, golden or public-API file changed, so this task adds no "Notes for review" line.

Chose one shared `ShippedDependencies` over reading the dependency file a second time in the scan: the
licence check already reads it, and two readers of one file shape is the near-duplicate the code rules name.
Nothing about its behaviour changed - the licence tests pass unchanged - and `ShippedLicences` now holds only
what licences are about.

Follow-ups noticed, not done here:

- The scan matches a package's files by name alone, so a file the build itself wrote under the name of one a
  package brought would be skipped. Nothing in the repo writes such a file.
- `quality/Economicon.Pack.targets` resolves a relative `EconomiconPackFolder` against its own folder, not
  the working directory: packing by hand with a relative folder published into `samples/IdleGame.Run/tmp/`,
  where a second copy of the sample packs read as a duplicate pack ID and reddened `CommittedPackTests`. The
  tests always pass an absolute path. A relative one could be refused by name, or
  `CommittedPackTests.IsNotCommitted` could skip any `tmp/` folder and not only the repository's own.
- The fast tier failed once at the start of this session on
  `MixerMusicTests.Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAndHoldsOnlyItsBuffers` (405048 bytes
  held against a 262144 bound) while other programs used 77% of this PC, and passed on its own and in the two
  later full runs. An allocation bound that moves with what else the PC is doing is worth a look, in the audio
  goal rather than this one.

## 2026-12-25 - T11: pack the second game for the system the test runs on

The third of the adversary's three findings. `ASecondGameFromItsOwnRepo` packed for `win-x64` on every
machine and then *started what it packed*, so on the ubuntu-latest Quality job and the macOS nightly check
the one test that proves a download runs where no SDK is within reach was handing a Windows program to
`exec`. It never ran the build; it never could.

What the fixture now asks for is the system it is on. `ThisMachine` gained `PackedSystem` (`win-x64`,
`linux-x64` or `osx-arm64`, mapped from the trail it already builds, and a clear refusal for a machine
outside the three the release job packs for) and `ProgramNamed`, which adds `.exe` only on Windows. The
fixture packs with the first and looks for the program, and starts it, under the second.
`APackedWindowsBuild` still packs `win-x64` everywhere on purpose and starts nothing: what it is read for is
the files it holds and the names inside them, which any machine can pack. Its comment said "the one this
machine can also run", which was the thinking behind the bug, and now says why no machine has to run it.

The second half was the environment that start runs in. `WithoutAnSdk.OnThePath` takes every folder holding a
dotnet off the path, and on Linux and macOS that folder (`/usr/bin`, `/usr/local/bin`) is where pwsh lives
too, so `ReleaseStartTests` - four tests that run the release script through pwsh in exactly that environment
- had nothing left on the path to start. Keeping the folder was not an option: it would leave the SDK within
reach and the whole environment is the only thing those tests prove anything with. They now start
`WithoutAnSdk.Shell`, pwsh by its full path, read off the real path before it is stripped. Chose the full
path over putting the folder of the resolved pwsh back on the path: the full path is right whichever way the
operating system resolves a bare name, where re-adding a folder depends on pwsh being a symlink out of the
folder it shares with dotnet and silently re-admits a dotnet where it is not.

Tests, all in `tests/Economicon.Quality.Tests`:

- `WithoutAnSdkTests.OnThePath_StartsTheShellAndLeavesNoDotnetWithinReach` (slow): starts the shell in the
  environment and prints what `Get-Command dotnet` finds there. It printed `no dotnet`; the same command run
  against this machine's own path prints `C:\Program Files\dotnet\dotnet.exe`, so the test is red if either
  half breaks - the shell not starting, or a dotnet still being in reach.
- `WithoutAnSdkTests.FoundOnThePath_AProgramInAFolderOnIt_IsThatFilesFullPath` and
  `..._AProgramNoFolderOnItHolds_SaysSoByName` (fast): the lookup itself, over a scratch folder, so it works
  the same on all three systems.
- `ReleaseBuildStepsTests.TheSystemAMachineRunningTheseTestsPacksFor_IsOneTheReleaseJobPacksFor`: ties
  `PackedSystem` to the matrix, so a machine the release job does not pack for cannot quietly pack for
  something else.
- `ASecondGameFromItsOwnRepo` itself is the acceptance test, and on Linux and macOS it is also the one that
  was broken: 2 tests, 30 s on this PC, green.

Looked at it rather than only at the tests: packed the idle game by hand for `linux-x64` from this Windows
PC and read the folder. The program is `IdleGame.Run` with no extension, `libSDL3.so` is beside it, the
report says `{"system":"linux-x64",...}` and the readme opens with "Open a terminal in this folder and run
./IdleGame.Run". That is the step agreeing with `ProgramNamed` on the system this machine cannot itself run,
which is the part no test here can show.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 362.9s (other programs used 77% of this PC), and
again after the one rewording below. `dotnet test tests/Economicon.Quality.Tests --filter` over
`ReleaseStartTests` and `ASecondGameFromItsOwnRepo`: `Passed! - Failed: 0, Passed: 6`; over
`WithoutAnSdkTests` and the matrix test: `Passed! - Failed: 0, Passed: 4`.

No settings, CI, golden or public-API file changed, so this task adds no "Notes for review" line. The first
run of the check did add one: the guard reads `[`...`Ignore` as a skipped test, and the shell command the new
test runs said `-ErrorAction Ignore` inside a C# collection expression. Rewritten as
`try { ... -ErrorAction Stop } catch { ... }`, which is the same probe and no note - a note nobody needs is
worse than none.

Follow-ups noticed, not done here:

- `ProgramNamed` is used both for the packed program and for finding pwsh on the path. It is the same rule
  (only Windows programs carry `.exe`), but the second reading is not what its name says.
- `WithoutAnSdk.Shell` is read once when the type is first used, so a machine with no pwsh fails every test
  that touches the type with a wrapped `FileNotFoundException` rather than only the ones that start a shell.
  Nothing in the repo runs without pwsh; the gate itself is a pwsh script.

## 2026-12-26 - Adversary round 2: SHIP, the three fixes hold

Merged `origin/main` again before the round (c4ce3788, 9 commits from `goal/helper-cap`, `goal/crash-evidence`
and `goal/bind-engine-time`), because one of them touches
`tests/Economicon.Quality.Tests/DotnetBuild.cs` - the build helper this goal's packing fixtures call - and a
review of the fixes against a stale base would not have covered it. The merge was clean and the fast check
stayed green: `pwsh -NoProfile -File scripts/check.ps1` `GREEN in 322.8s`.

Round 2 was the confirming round: the adversary was given round 1's three findings, the commits that fixed
them (`cda310e8`, `b9fa3c60`, `7569014e`, `d6326640`) and the instruction to prove each fix by reverting it,
and told not to sweep again. Verdict **SHIP**, no findings. Its own `check.ps1` in its own worktree at
`d39c8542`: `GREEN in 994.8s` (slow because this worktree's slow tier was running beside it). The revert
proofs, each run by filter:

- **T9.** Re-adding round 1's `pack.json == 4` assertion over a real packed folder goes red at 5, and
  flipping `PacksMissingFrom`'s comparison reddens both the new check and the dropped-pack probe (`Failed: 3,
  Passed: 13`); restored, `Passed: 15`. The five names in the test match `IdleGameRun.OpenThePacks` line for
  line. So the fix is what removes the fault, not a rename hiding it.
- **T10, both halves.** Reverting `Names()` to the bare login reddens two of the six, one of them round 1's
  exact `_runner` false hit; dropping the publish-written filter reddens the SDL3-CS hit. The adversary also
  attacked the hole the filter opens - a filter that excluded everything would pass vacuously - by making it
  drop files the dependency file does not name, and
  `TheScan_ReadsWhatThisMachineCompiled_AndNotTheCopiesOfAPackage` went red, so the hole is closed. Over the
  real pack the scan is empty both as login `runner` and as the real login.
- **T11.** Packing for a system this PC cannot run and then starting it reproduces the Windows face of
  ENOEXEC on the one acceptance test round 1 said could never have run (`The specified executable is not a
  valid application for this OS platform`); with the fix, `Passed: 10`. Packing the fixture for `linux-x64`
  and for `osx-arm64` from this Windows PC both succeed with the right program name and native library, so
  the ubuntu Quality job and the macOS nightly have a real build to start.

The adversary confirmed no weakened check since round 1 and no process file, protected-path or
approved-exceptions change in the whole goal. No disagreements; nothing of its five notes blocks.

**The slow tier, run here beside the review:** `dotnet test tests/Economicon.Quality.Tests -c Release --filter
TestCategory=Slow` came back `Failed: 1, Passed: 363, Total: 364, Duration: 16 m 1 s`. The one failure is
`BaseBuildCacheTests.Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`, which is
`main`'s test, not this goal's: its `dotnet build Economicon.Cli` passed the 6-minute cap
`src/Economicon.Cli/BaseBuildCache.cs` gives it while the adversary was compiling the whole repository in its
own worktree. Re-run alone on the quieter PC, `--filter FullyQualifiedName~BaseBuildCacheTests` is
`Passed! - Failed: 0, Passed: 8, Total: 8, Duration: 5 m 48 s`. Eight tests in 5 m 48 s against a 6-minute
cap on one build is thin margin on a shared machine; that is a follow-up for the goal that owns
`BaseBuildCache`, not a task here.

Fixed in this session without another review (a misleading note, not a behaviour change): T9's entry said the
rename was "the one guard note this change adds", and the guard scan raises no note for it - all 18 notes of
this goal are CI and quality settings. The entry now says so.

Follow-ups round 2 added to round 1's list (none is a task: the goal's own use does not reach them):

- `ThisMachine` resolves `PackedSystem` eagerly, so on a machine outside the three CI runs on (a Linux ARM or
  an Intel Mac dev box) every Quality test that touches the type would die, not only the packing tests. CI
  never reaches it: `ubuntu-24.04-arm` runs `-Tests Engine`, which filters the Quality assembly out.
- `WithoutAnSdk.Shell` resolves pwsh once when the type loads, and its own half has no test that can fail on
  Windows; a regression there shows up only on a hosted runner.
- The leak scan now reads 68 of 264 shipped files and matches package files by name alone, so a
  build-written file sharing a package file's name would be skipped. Nothing in the repository writes one.
- T10 and T11's fixes are proved here only by transposition on Windows; the pull request's CI is their first
  real run on Linux, and the macOS half not until the nightly.

**A second load-induced red, after the pull request was opened.** The stop gate's own `check.ps1` run came
back `RED in 392.9s` on `Economicon.Audio.Tests`'
`Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAndHoldsOnlyItsBuffers`, which held 395,512 bytes over
the short track against a 262,144 budget, with other programs using 82% of this PC during the tests. That
test arrived with this session's `origin/main` merge (`tests/Economicon.Audio.Tests/MixerMusicTests.cs`, from
the audio timing work) and nothing in this goal touches audio. Run alone it passes in 2 s, and the whole fast
check re-run on a quieter PC is `GREEN in 103.6s`. Recorded as a follow-up for the goal that owns the mixer:
a byte budget judged while the machine is busy is a check that only holds on an idle PC, which the workflow
doc calls wrong. No change made here.

## 2026-12-25 - The first online run of the release job (orchestrator)

Run 51871771829 was red in `release` on Windows and Linux: "a .NET SDK is on the path". The runner puts what
`setup-dotnet` added back on the path at every step, so a path written to `GITHUB_ENV` does not keep it off. The step now
moves the SDK's folder aside, which also keeps a build that is not self-contained from finding it where the system
installs it; `ReleaseBuildStepsTests` holds the step to that. `release-numbers` was red only because no numbers arrived.
`full-size-acceptance` was red on `main`'s autosave memory test, which goes to `main` on its own with the mixer's.

## 2026-12-25 - Orchestrator: T6 can start

`goal/m7-idle-mods` (reviewed, on its way to main) and all of `main` are merged in, so T6 is open. The mods to install
are `samples/IdleGameMod` and `samples/IdleGameCodeMod` with `samples/IdleGameCodeMod.Screens`. The online release jobs
were green at `99fc2a2a` on Windows and Linux. The summary is gone until the review has seen T6. Pass `-m:8` to every
build and test you start; up to five other agents share this PC.

## 2026-12-26 - T6: mods load from a folder beside the release build

**The repository was red before the task started.** The `goal/m7-idle-mods` merge left
`src/Economicon.Cli/ServedMethods.cs` at 410 lines against the guard's 400-line limit, so `check.ps1` was
`RED in 393.1s` on the guard scan with nothing of this task written yet. Split by responsibility: the 26
`ConsoleArgument` fields moved to a new `src/Economicon.Cli/ServedArguments.cs` (201 lines) and the entries
and lookups stayed in `ServedMethods.cs` (224 lines), with 43 references renamed across nine files. A
`partial` split of the one static class was tried first and failed with MA0195 ("static field may not be
initialized yet"), because the fields reference each other across the two files; a type of their own has no
such order. `GREEN in 293.1s` after it (commit `b3ffe0f8`).

**What the task built.** Finding the mods is the engine's: `InstalledMods.Beside(programFolder)` reads a mod
folder holding a manifest of its own, or a mod folder of such folders, opens each candidate with
`FolderPack.Open` and `PackManifest.ReadFrom`, and returns the packs it found and a `ContentError` per folder
it refused. Dropping a refused mod rather than refusing to start is the game's: `IdleGameRun` hands the
installed packs to `PackSet.Open` with its own five, and on a failure blames the installed mods any fault
names, drops those and opens again, throwing only when no installed mod is to blame. The run's own report
gained `refusedMods` beside the `packs` it already named, and the program writes each refusal to its error
stream before the report, so a player watching a console sees it too.

Two scripts and a CI step prove it on a real download: `.github/release-mods.ps1` installs both sample mods
into the mods folder of an unpacked build, `release-start.ps1` gained `-Mods <pack ID>,...` and stops with
a reason when the run did not report loading one, and the `release` job unpacks a second copy of the same
archive, installs the mods into it while an SDK is still on the machine, and starts it after there is not.

**Decisions.** Recorded as `A4` in questions.md (a mod the game cannot load is skipped with a message, not a
refusal to start, with the boundary at the pack load). Routine choices, one line each: the discovery went in
`Economicon.Content` over the game, because it reads packs and returns `ContentError`s and nothing about it
is the idle game's; `IdleGameReport.RefusedMods` is an init property over a positional one, because the
record's seventeen-argument constructor and deconstruction are what every other report test reads; the C#
mod's build moved out of `idle-mods-trail.ps1` into `.github/idle-code-mod.ps1` rather than being written
twice, which took the trail script from 204 lines to 121.

**Evidence.** `check.ps1` `GREEN in 290.4s`. New tests: `InstalledModsTests` (9: no folder, an empty folder,
a one-pack mod, a mod of several packs, several mods in folder order, a mod whose manifest cannot be read, a
folder that is no pack, a file in the folder), `ModsBesideTheGameTests` (6: nothing installed, a data mod, a
mod carrying code, a mod needing one the player has not, a mod claiming the game's own pack ID, the game's
own content missing), `IdleCodeModStepsTests` (3),
`ReleaseBuildStepsTests.ReleaseJob_InstallsBothModsBesideASecondCopy_AndStartsItRequiringEachPackTheyBring`,
and the slow fixture `PackedGameTests.APackedBuildWithBothModsInstalled` (3), which packs for this machine,
installs both mods through the release job's own script and starts the build with no SDK on the path:
`Passed! - Failed: 0, Passed: 3` in 1m54s. Each was proved not to be vacuous by reversing the behaviour it
tests - the sort and the parts search in the engine (2 red), the blame list in the game (2 red), and the name
of the mods folder itself, which reddened all three of the packed fixture's tests.

**Looked at it, not only the tests.** Installed the data mod's two packs and one folder that is no mod at all
beside the development build and ran it: `packs` came back
`economicon.ui, idle, idle.keys, idle.look, idle.mod, idle.screens, idle.mod.screens` - each half of the mod
after the pack it extends, not in folder order - `refusedMods` named the folder that is no mod with what is
wrong with it, the same line went to the error stream, and the game played its 200 ticks and drew the market
screen in the mod's own look (`played: true`, 14 widgets, `idle.screens:dusk`).

**Load-induced red, twice, from one wrong assumption.** The fast check's first run was red on three tests
this task's own files broke, not on anything it built: two readme tests that hold every path in a code span
to a path that exists, which the installed layout is not, and `SamplePackNamesTests`, which lets no test file
but a sample data pack's own name that pack. Both rules are right. The readmes now describe the installed
layout in words, and `InstalledSampleMods` reads the mod's folder and the four pack IDs off disk - the data
mod found by the dependency it declares - so no test names them. `GREEN in 290.4s` after it.

**Notes for review this change adds.** `.github/idle-code-mod.ps1` (new: the one script every job builds the
C# mod through), `.github/release-mods.ps1` (new: installs both mods beside an unpacked build),
`.github/idle-mods-trail.ps1` (now calls the first instead of carrying its own copy of the restore settings),
`.github/release-start.ps1` (`-Mods`, the packs a run must report), `.github/workflows/ci.yml` (the two new
release steps and the artifact of what the modded run played); `src/Economicon.Content/PublicAPI.Unshipped.txt`
and `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` (the two new public types and the report's new
property); and the renamed test
`TrailScript_InstallsBothCommittedFolders_AndReadsThePackFromTheProjectThatLaysItOut`, whose assertions about
how the mod is built moved to `IdleCodeModStepsTests` when the build moved to its own script - nothing it
checked was dropped.

**Follow-ups (none is a task; the goal's own use does not reach them).**

- `release-mods.ps1` hard-codes the data mod's folder name, which no test holds it to: the script's own
  missing-pack check and the slow fixture catch a rename, but only when they run.
- A mod installed beside the program whose defs are wrong still fails the start, which is right, but the
  message names the pack and not the mods folder it came from. A player reading it has to know which of his
  mods declares that ID.
- `InstalledMods` searches two depths because that is what the two sample mods are. A mod of mods (a folder a
  player drops a collection into) is refused by name rather than read.

## 2026-12-26 - Adversary round 3: FIX FIRST, two bugs in T6

Rounds 1 and 2 are above. Round 2's SHIP was a confirming round over round 1's three fixes at `d39c8542`
and swept nothing new, by design - and **T6 landed after it**, because it was blocked on `goal/m7-idle-mods`
until then. No round had seen T6, and the previous session's orchestrator note said the summary stays gone
until one had. So round 3 is the thorough round over T6 and only T6 (`git diff ced9d991..HEAD`), with
T1-T5 and T7-T11 left as round 2 confirmed them.

The gate before the round: `pwsh -NoProfile -File scripts/check.ps1` `GREEN in 308.8s` at `f8862078`. The
adversary's own run in its own worktree: `GREEN in 454.7s`, plus
`--filter FullyQualifiedName~APackedBuildWithBothModsInstalled` `Passed! - Failed: 0, Passed: 3`. Verdict
**FIX FIRST**, two findings, both accepted as tasks because T6's own acceptance 4 and the goal's "mods work
in it" item depend on them.

1. **The blame loop drops innocent mods, silently.** `IdleGameRun.cs:795-796` builds `blamed` from
   `IsAbout(fault, pack.Id)`, and `IsAbout` matches `fault.Ids` - but `PackOrder` writes
   `Ids = [pack.Id, dependency.Id]` for `MissingDependency` and `DependencyVersionMismatch`. So a mod asking
   for a second mod at a version the second is not at takes **both** out, and the second - a mod of this game
   that loads perfectly well - is absent from `packs` *and* from `refusedMods`, with nothing on the error
   stream either. Proved in a test and then on the real program: with `mods/AskerMod` (needs `innocent`
   `[2.0.0,)`) and `mods/InnocentMod` (1.0.0) beside the built game, the run exits 0 with
   `packs: ['economicon.ui','idle','idle.keys','idle.look','idle.screens']` and one refusal naming `asker`
   alone. Content a player installed, gone, with nothing an agent can read saying so. **Task T12.**
2. **The visibility mechanism is untested.** T6's acceptance 4 asks for the message "with a test", and the
   tests only cover the internal `ImmutableArray<ContentError>` that `OpenThePacksAndTheModsInstalled`
   returns. Nothing tests `IdleGameReport.ToJson()`'s `refusedMods` with a non-empty list and nothing tests
   `Program`'s stderr line at all; the one test that names the JSON key asserts it is *empty*, so it passes
   trivially when the property is never filled. Proved by surviving mutation: emptying `IdleGameRun.cs:509`
   to `RefusedMods = []` left the whole fast check **`GREEN in 236.9s`**. **Task T13.**

No disagreements: both were reproduced here from the code, finding 1 end to end on a real build. The round
confirmed no weakened check, no suppression, no skipped test, no budget touched and no process file,
protected-path or approved-exceptions change in T6; every gate note has its reason in the T6 entry above
(the `.github/*` CI changes and the two `PublicAPI.Unshipped.txt` files) or in T1-T4's entries
(`quality/licences/**`, `quality/*.targets`). It also checked the `ServedMethods.cs` split dropped nothing -
all 26 `ConsoleArgument` fields and all 23 method IDs are identical once the new type's prefix is normalized
away - and that the renamed trail test lost no assertion.

**What round 3 probed and could not break** (so the next round need not): the mods folder order is ordinal
and no directory-enumeration order reaches `Packs` or `Refused` (reversing `InstalledMods.Sorted` reddens two
tests); a mod claiming the game's own pack ID cannot take the game's pack out, because only installed packs
are drop candidates, and a fault that really is the game's own empties `blamed` and throws; the loop
terminates and leaks no open pack set on either exit path; a broken dependency chain, a dependency circle, a
half-refused two-pack mod and rubbish beside a good mod all behave; and the slow packed fixture really packs,
installs both mods through `.github/release-mods.ps1` and starts the build with no SDK on the path.

**Follow-ups round 3 added** (none is a task; the goal's own use does not reach them):

- `refusedMods` has no cap, so a mods folder with thousands of entries puts a sentence each into the report
  JSON. Nothing in the repository reaches it.
- A player cannot order two independent mods: `IdleGameRun` never passes `PackSet.Open`'s `playerOrder`, so
  the order is dependency-then-ID. Right for this goal, and likely the next thing asked for.
- The packed build's generated `README.txt` (`EconomiconPackReadme` in `quality/Economicon.Pack.targets`) says
  nothing about the mods folder, so the convention reaches a player only through
  `docs/formats/release-build.md` and the sample mods' own readmes, not through the download.
- `ReleaseBuildStepsTests...InstallsBothModsBesideASecondCopy...` asserts the install step comes before the
  SDK is moved aside but not that the modded start comes after it; `release-start.ps1`'s own on-path and
  `DOTNET_ROOT` guards make that un-fakeable at runtime, so it is a test-shape note.
- `InstalledMods.Beside` opens every candidate pack twice, once there and once in `PackSet.Open`. Start-up
  only, and handing the open packs on would change `PackSet.Open`'s signature.
- `.github/idle-mods-trail.ps1` now gets `IdleGameCodeMod/screens` installed into its folder as well, because
  it delegates to `idle-code-mod.ps1`. The committed scenario names its packs, so the extra folder should be
  inert; the CI idle-mods job is where the trail's unchanged hashes will show.

**The next round is a confirming round only.** T12 and T13 are round 3's two findings; round 4 confirms those
two fixes, each with a test that fails when the fix is reverted, and sweeps nothing new.

## 2026-12-26 - T12: blame the mod at fault, not every mod a fault names

Round 3's first finding, fixed. `IdleGameRun` decided which installed mods to leave out of a load with
`IsAbout(fault, id)`, which matched `fault.Ids` - and `PackOrder` writes `Ids = [pack.Id, dependency.Id]` for
`MissingDependency` and `DependencyVersionMismatch` (`src/Economicon.Content/PackOrder.cs:158,175`). So one
mod with a bad dependency entry took the mod it named out with it, and that mod - content the player
installed, loading perfectly well - was in neither `packs` nor `refusedMods`.

`IsAbout` is now `BlamesThePack`, and it reads `Ids` only for a fault that is not one dependency entry's own
(`IsADependencyEntrysOwnFault`: `MissingDependency`, `DependencyVersionMismatch`). Those two are blamed by the
manifest they are written in - `dependency.Where.Pack` and `dependency.VersionsWhere.Pack` are the declaring
pack's ID (`src/Economicon.Content/PackManifest.cs:100-111`) - so the pack that was asked for loads on. A fault
that really is about several packs at once keeps every ID it names: a duplicate pack ID (both places are the
same ID anyway) and a dependency circle (one fault, every pack in it). A game version mismatch is unreachable
from here, because the run opens its set with no game version (`PackSet.Open(roots)`), and PackOrder's own
tests cover its shape; nothing in PackOrder changed.

Chose a fault-kind test over reading `Ids[0]` as "the pack that asked": the kind is what the contract is
written in, and `Ids` order is not promised anywhere.

**Evidence.** Fast check `GREEN in 391.7s`; it was `GREEN in 305.6s` at `f8862078` before the change, and my
change added no new line under "Notes for review". Three new tests in
`tests/IdleGame.Run.Tests/ModsBesideTheGameTests.cs`, red before the fix and green after
(`Failed: 2, Passed: 7` then `Failed: 0, Passed: 9`):

- `OpenThePacksAndTheModsInstalled_WithAModAskingForAnotherAtAVersionItIsNotAt_KeepsTheOneAskedFor` - the
  finding itself: `innocent` loads, `asker` does not, and the one refusal is written in `asker`'s manifest.
- `OpenThePacksAndTheModsInstalled_WithSomeModsTheLoadWillNotHave_DropsExactlyTheModsItBlames` - four mods
  installed, two the load will not have: the mods missing from the load are exactly the mods the refusals are
  written in, so the load and the refusals can never disagree about a mod the player installed.
- `OpenThePacksAndTheModsInstalled_WithTwoModsDependingOnEachOther_LeavesBothOutAndNamesBoth` - green before
  the fix as well as after, on purpose: it holds the blame of a fault about several packs at once where it
  was, which is what the narrower rule had to leave alone.

**Looked at it, not only the tests.** Built the game, put `mods/AskerMod` (needs `innocent` `[2.0.0,)`) and
`mods/InnocentMod` (1.0.0) beside the program and ran it for 10 ticks. It exits 0 with
`packs: ["economicon.ui","idle","idle.keys","idle.look","idle.screens","innocent"]` - `innocent` is in the load
now, where before the fix it was absent - and one line on the error stream and one entry in `refusedMods`,
both naming `asker` alone: `asker/pack.json:5:60: pack 'asker' needs pack 'innocent' at versions [2.0.0,) and
the one being loaded is 1.0.0`.

**The branch's last CI run is red on a test this branch cannot have broken.** Run 51899437465, job `check
(ubuntu-latest, Engine half)`: `Render_OverSeveralMinutesOfALoopingTrack_HoldsOnlyItsBuffersHoweverLongItPlays`
grew 4,124,072 bytes against a budget of 262,144. `git diff origin/main...HEAD` touches nothing under
`src/Economicon.Audio` or `tests/Economicon.Audio.Tests`, the same job is green on `main` at `51899885490`, and
an earlier run of this branch (`51874122643`) was green all through. The test's own commit is `1dec41e8`
"test: two memory tests that a busy machine turned red", so it is load-sensitive on a hosted runner. Left as
it is - loosening a memory budget is the owner's call, not a task's - and the pull request's next run will say
whether it holds.

**Follow-up noticed** (not a task): `MissingDependency`'s half of the rule is unreachable today, because a
pack the set has not got cannot be a pack installed beside the program. It is fixed with its twin because it
is the same rule and the same two-ID fault shape, not because a test reaches it.

## 2026-12-26 - T13: test the refusal an agent and a player actually see

Round 3's second finding, fixed. The mods a run left out reached nobody's test: the only test naming
`refusedMods` asserted it was *empty*, so emptying `IdleGameRun.Report()`'s list of them
(`samples/IdleGame.Run/IdleGameRun.cs:509`) left the whole fast check green, and `Program`'s line on the
error stream was tested nowhere at all. Three tests now stand over both.

**The run's own report, end to end** (`tests/IdleGame.Rendering.Tests/ModsRefusedInTheReportTests.cs`,
`Report_OfARunWithAModNeedingOneThePlayerHasNot_NamesItInTheRefusedModsOfItsJson`). The game is opened as its
own program opens it, with a mods folder holding one mod that needs a mod nobody installed, and the assertion
reads `refusedMods` out of `IdleGameReport.ToJson()` - the same JSON the control API and the start script read.
It lives in `IdleGame.Rendering.Tests` because opening the game asks for a GPU device and
`IdleGame.Run.Tests` makes SDL unloadable for its whole process (`IdleGameWithoutSdlTests`), so no run of the
real game can be opened there.

**What the program says** (`tests/IdleGame.Run.Tests/IdleGameReportTests.cs`). `Program.Written` went from
private to internal, which is the one production change here: what a player watching a console is told is
now tested without a device. `Written_OfARunThatRefusedAMod_NamesItOnTheErrorStreamAsWellAsInTheReport`
asserts the one line naming the mods folder and the refusal, and that the report still goes to the output;
`Written_OfARunThatRefusedNoMod_SaysNothingOnTheErrorStream` holds the silence of a build nobody installed a
mod into. `ToJson_OfARunThatRefusedAMod_CarriesEveryRefusalInRefusedMods` covers the key with a list of two,
where before only an empty one was covered.

Chose testing `Written` over driving `Program.Run` with a mods folder planted beside the test binaries: the
latter needs a GPU in the assembly that cannot have one, and a `mods` folder in a test project's own output
is a path into loading no modder has (the rendering project's own note on why it ships no mod).

**Evidence.** Fast check `GREEN in 155.7s`, and the change added no line under "Notes for review" (the list
is the same as at `63c143ac`). The mutation the finding was proved with is dead: with
`RefusedMods = []` put back at `IdleGameRun.cs:509` the new report test fails
(`Failed: 1, Passed: 0`), and passes again with it reverted (`Failed: 0, Passed: 1`, the test itself
1.02s of the 3s fast limit, measured from its own trx). `IdleGameReportTests` goes from 15 tests to 18,
all green.

**Looked at it, not only the tests.** Built the game, put `mods/ASalvageMod` (a pack needing
`nothing.installed`) beside the program and ran it for 5 ticks. It exits 0, plays the game's own five packs,
and says the same thing twice as it should: one line on the error stream, `This mod in the mods folder was not
loaded: salvage/pack.json:5:28: pack 'salvage' depends on pack 'nothing.installed', which is not among the
packs being loaded`, and that sentence as the one entry of `refusedMods` in the report.

**The branch's CI is red on the same two jobs as at T12, and for the one reason.** Run 51899437465: the
`ubuntu-latest Engine half` job fails on the audio memory test T12's entry analysed (load-sensitive on a
hosted runner, green on `main`, nothing in this branch's diff under `src/Economicon.Audio`), and
`compare-trails` fails only because that job's trail artifact never arrived - its own comparison of the three
trails that did arrive is green ("All 3 trails are the same bytes"), and the idle-mods trails match on all
three systems. Nothing new to fix here; loosening that budget stays the owner's call.

## 2026-12-26 - Adversary round 4: SHIP, round 3's two fixes hold

The confirming round over T12 and T13, and nothing else: the adversary was given round 3's two findings, the
code each fix changed and the instruction not to sweep again (T1-T5 and T7-T11 stand as round 2 confirmed
them, T6 as round 3 reviewed it). The gate here before the round: `pwsh -NoProfile -File scripts/check.ps1`
`GREEN in 269.4s` at `b325c3a0`, then status.md committed as `55767431`. The adversary's own run in its own
worktree at `55767431`: `GREEN in 143.3s`, plus
`--filter "FullyQualifiedName~APackedBuildWithBothModsInstalled"` `Passed! - Failed: 0, Passed: 3` (the real
pack, both sample mods installed and the build started with no SDK on the path). Verdict **SHIP**, no
findings.

The revert proofs:

- **T12.** Dropping `!IsADependencyEntrysOwnFault(fault) &&` from `BlamesThePack` - which is exactly the old
  `IsAbout` - reddens two of the nine `ModsBesideTheGameTests`, among them round 3's finding itself:
  `Expected: equivalent to <"asker","orphan"> But was: <"asker","innocent","orphan">`, the silent drop of
  `innocent`. Restored, `Failed: 0, Passed: 9`. The multi-pack faults were proved untouched rather than
  reasoned about: a dependency circle still blames every pack in it with the fix and without it, two mods
  claiming one ID still take each other out, and `DuplicatePackId`, `GameVersionMismatch` and
  `DependencyCycle` were each read back to the `Ids` they write.
- **T13.** Round 3's exact mutation - `RefusedMods = []` at `samples/IdleGame.Run/IdleGameRun.cs:509` - now
  reddens the **whole fast check**: `RED in 192.3s` on
  `Report_OfARunWithAModNeedingOneThePlayerHasNot_NamesItInTheRefusedModsOfItsJson`, where in round 3 the same
  mutation left it `GREEN in 236.9s`. The new fixture is in the fast tier, so CI's fast half catches it too.
  The adversary added a mutation of its own for the other half, sending the refusal line to the output stream
  instead of the error stream, and `Written_OfARunThatRefusedAMod_...` went red (`Failed: 1, Passed: 17`),
  so both the report and what a player is told are guarded.

It also confirmed that `packs` and `refusedMods` cannot disagree, by probe (a two-deep dependency chain,
rubbish beside a good mod, two mods claiming one ID) and structurally: every ID the run drops has by
construction a fault that blames it, and that fault is what goes into the refusals. No weakened check: the
two fix commits (`63c143ac`, `b325c3a0`) touch one production file each plus tests, all additions, and
`git diff $(git merge-base HEAD origin/main)..HEAD` over `.claude`, `CLAUDE.md`, `docs/agents`, `scripts`,
`quality/protected-paths.txt`, `quality/approved-exceptions.txt`, `LICENSE`, `CLA.md` and the goal's `goal.md`
is empty for the whole branch. The gate note `test removed or renamed:
TrailScript_InstallsBothCommittedFolders_AndReadsThePackFromTheProjectThatLaysItOut` has its reason in the T6
entry above and its assertions live on in `tests/Economicon.Quality.Tests/IdleCodeModStepsTests.cs`. No
disagreements.

**Follow-up round 4 added** (not a task): two mods claiming one pack ID are both dropped and the one refusal
names only the first folder, because the report line formats `ContentError.Where` and not `Also`. The
clashing ID is named, so nothing is silent, and nothing in the repository installs two mods with one ID.

**CI.** The branch's last finished run (`51899437465`) is red for the one reason T12's and T13's entries
analysed: the load-sensitive audio memory budget that arrived from `main`, green on `main`, untouched by this
branch's diff, and `compare-trails` failing only for that job's missing artifact. Loosening a memory budget is
the owner's call, so no task is added here; the run at `6c0b35d9` was still in progress when this session
ended and the pull request's own run is what judges the branch.
