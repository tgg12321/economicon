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
