# Downloads for three systems

## For the owner
**What changed for you:**
- A ready-to-run folder for Windows, Linux and Mac
- Every change checks each one starts, plays, saves and reloads
- Mods a player drops beside the game load in the download

**Before you merge:**
- One question is waiting for you: should a failed check keep what it recorded?
- The checks arrive red on a memory limit that came from elsewhere and needs your call
- Four decisions were made for you; reverse any you disagree with

## Details

### What was built

A packing step, shared with every game repo, that turns a game project into a folder a player unpacks
anywhere and runs: the program, the .NET runtime, the native library, the game's content packs, the licence
of everything inside, a readme and a `release.json` an agent can read. The debug symbols of the same build go
into a folder of their own. CI packs Windows and Linux on every run and macOS nightly, unpacks each archive
into an empty folder on a step with no .NET SDK reachable, starts it, plays it over the control API by widget
ID, saves, restarts, loads and uploads the result; one step reports the size and start time of all three. The
headless game is also published with NativeAOT and its state hashes compared against the regular build's, for
a straight run and a restart. A player's mods load from a `mods` folder beside the program, data mods and C#
mods alike, and a mod the game cannot load is named rather than fatal. The step packs a second game from its
own repo in a test, for whatever system the test runs on, and names nothing of the idle game.

How to see it working:

```
dotnet msbuild quality/Economicon.Pack.targets -p:EconomiconPackProject=samples/IdleGame.Run/IdleGame.Run.csproj -p:EconomiconPackSystem=win-x64
dotnet test tests/Economicon.Quality.Tests -c Release --filter TestCategory=Slow
dotnet test tests/IdleGame.Run.Tests --filter "FullyQualifiedName~ModsBesideTheGameTests"
```

`docs/formats/release-build.md` is the written form: the folder layout, the two optional output properties,
what the step refuses, and the mods folder convention.

### The final review

Four adversary rounds, recorded in progress.md. Round 1 FIX FIRST (three findings, which became T9, T10 and
T11), round 2 SHIP over those three fixes, round 3 the thorough round over T6 - the mods work, which landed
after round 2 - FIX FIRST with two findings (T12, T13), round 4 **SHIP** confirming those two with a revert
proof each: the old blame rule reddens two of the nine mod tests with round 3's exact silent drop, and round
3's `RefusedMods = []` mutation now reddens the whole fast check where it used to pass. No disagreements in
any round. No weakened check, suppression, skipped test, loosened budget or process-file change in the whole
branch.

### Assumptions (questions.md), reversible

- **A1 (T1):** the packing step lives as MSBuild targets under `quality/`, not in `scripts/`, so a game repo
  can call it and a test can drive it without touching a process file.
- **A2 (T4):** the licence text a download carries comes from a copy kept in `quality/licences/`, because
  eight of the nine packages carry no text; the step refuses to pack a library it has no copy for.
- **A3 (T5, Owner review):** Windows and Linux are packed on every run, the Mac every night and by hand -
  about $0.19 a push instead of $0.93, and the Mac's queue stays off every push, at the cost of a Mac-only
  fault reaching `main` and being found that night.
- **A4 (T6):** a mod the game cannot load is skipped with a message in what it prints and in its own report,
  and the game starts with the rest, rather than refusing to start.

### Decisions (progress.md), one line each

- **T1, the shape a build ships in:** plain self-contained folder over single file and trimmed, with the
  sizes of each measured here; trimming is out on the goal's own terms because C# mods need the metadata.
- **T3, how a build stops naming the machine that packed it:** `ContinuousIntegrationBuild=true` passed by
  the packing step alone, rather than set repository-wide.
- **T4, where licence text comes from:** the record in the repository; the only option that can be right for
  every package (A2).
- **T4, how the step learns which packages a build ships:** the real package lists through one injected
  target, not a hand-kept list.
- **T5, which events pack a download:** the three jobs run beside each other, so only the Mac's minutes and
  queue were worth moving (A3).
- **T7, holding "no trim and no ahead-of-time warning":** a warning already fails the publish, so the check
  adds that nobody can switch the setting off.
- **T12, which pack a dependency fault blames:** a test on the fault's kind, because the kind is what the
  contract is written in and the order of the IDs a fault names is promised nowhere.
- **T13, how the message is tested:** the writer is tested directly rather than driving the whole program,
  which would need a graphics device in an assembly that cannot have one.

### Notes for review in the gate output, with their reasons

All 24 are CI, licence copies, shared build settings or declared public API; none is a suppression, a skipped
test or a touched budget.

- `test removed or renamed: TrailScript_InstallsBothCommittedFolders_AndReadsThePackFromTheProjectThatLaysItOut`
  - renamed with the T6 trail script change; its assertions live on in
  `tests/Economicon.Quality.Tests/IdleCodeModStepsTests.cs` (reason in the T6 entry).
- `.github/ci-machines.ps1`, `.github/workflows/ci.yml`, `.github/idle-code-mod.ps1`,
  `.github/idle-mods-trail.ps1`, `.github/release-mods.ps1`, `.github/release-numbers.ps1`,
  `.github/release-start.ps1` - the packing, no-SDK start, driven-play and mod-install jobs this goal adds
  (T2, T5, T6).
- `quality/Economicon.Pack.targets`, `quality/Economicon.PackDependencies.targets` - the packing step itself
  (T1, T4).
- `quality/licences/**` (13 files) - the licence record A2 chose (T4).
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`, `src/Economicon.Content/PublicAPI.Unshipped.txt` -
  the declared public API of the mods-beside-the-game search (T6).

### Still open

- **Q1 (T5), parked for the owner:** should `scripts/check.ps1` keep its results folder when a run was not
  green, so a crash can be read the first time instead of re-run? Four times in this goal a failure said only
  that something crashed. `scripts/` is the owner's, so it is not an agent's to change.
- **CI is red on a budget this branch does not touch.** `tests/Economicon.Audio.Tests`'
  `Render_OverSeveralMinutesOfALoopingTrack_HoldsOnlyItsBuffersHoweverLongItPlays` fails on a hosted runner
  for memory, is green on `main`, and this branch's diff touches nothing under `src/Economicon.Audio`; its own
  commit message says it is load-sensitive. `compare-trails` then fails only because that job's artifact never
  arrived - the three trails that did arrive are the same bytes. Loosening a memory budget is the owner's
  call, so no task was added.

### Follow-ups (none is a task; the goal's own use does not reach them)

- `release.json` does not name the program a player starts, so the workflow hard-codes the idle game's
  program name plus a per-system extension.
- Packing twice into one folder keeps the dropped dependency's licence folder and the previous system's
  native library, and the check still passes. No caller packs twice.
- `EconomiconPackSystem` accepts any `win*`/`linux*`/`osx*` identifier although three are named; another would
  fail later, at the missing native library.
- Nothing checks that a licence copy still matches that package's current terms - the acknowledged cost of A2.
- `release-start.ps1`'s happy path is exercised only by the CI job, so a field renamed in one script would not
  redden the other.
- `ThisMachine` resolves the packed system eagerly, so on a machine outside the three CI runs on every Quality
  test touching the type would die; `WithoutAnSdk.Shell` resolves pwsh once at type load, with no test that
  can fail on Windows.
- The leak scan reads the build-written files only and matches package files by name, so a build-written file
  sharing a package file's name would be skipped. Nothing writes one.
- `refusedMods` has no cap, and a player cannot order two independent mods - the order is dependency then ID.
- Two mods claiming one pack ID are both dropped but the one refusal names only the first folder.
- The packed build's generated readme says nothing about the mods folder; the convention reaches a player
  only through the docs and the sample mods' own readmes.
- `InstalledMods.Beside` opens every candidate pack twice, once there and once when the set is opened.
  Start-up only.
- The audio memory budget above, and `BaseBuildCache`'s 6-minute build cap, are checks that only hold on an
  idle PC; both belong to the goals that own them.

### The check

`pwsh -NoProfile -File scripts/check.ps1` on this branch: **GREEN in 269.4s** (build 135.2s, fast tests
128.7s, guard scan 5.5s). The adversary's own run in its own worktree: **GREEN in 143.3s**, plus the slow
packed-build fixture `Failed: 0, Passed: 3`. The 3s fast-test time limit was not judged in either run because
other programs were using more than half this PC; CI's own run judges it. The full gate was not run here: this
goal changes nothing the graphics card draws.
