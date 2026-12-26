# Downloads for three systems

## For the owner
**What changed for you:**
- A ready-to-run folder for Windows, Linux and Mac, built for you automatically
- Every change checks each one starts, plays, saves, restarts and loads again
- A packing step your own game can reuse, proved on a second little game

**Before you merge:**
- Mods inside the download still wait on the mods work; everything else is finished
- One question waits on you: should a failed check keep what it recorded?
- The Mac download is packed each night, not before every merge; you can reverse that

## Details

### What was built

A shared packing step (`quality/Economicon.Pack.targets`, plus `Economicon.PackDependencies.targets`) that
takes a game project and a system identifier and leaves a self-contained, JIT, untrimmed folder: the
program, the .NET runtime, the engine's native library, the game's content packs, a licence folder holding
the engine's licence and the text of all nine packages and both native libraries it ships, a `README.txt`
written for that system (including the unsigned-build warning), and `release.json` naming the system, the
version, the file count and the total size. The debug symbols of the same build go into a folder of their
own with `symbols.json` naming the build they belong to. The step refuses to produce a folder that is not a
build a player could run, and refuses to pack a library whose licence is not recorded.

CI packs all three systems (`.github/workflows/ci.yml`, matrix driven by `.github/ci-machines.ps1`), and for
each one unpacks the archive into an empty folder on a step with no .NET SDK on its path, starts the game,
plays it over the control API by widget ID (`.github/idle-control.ps1`): a new game, a save, a restart and
the save carried on. One step (`.github/release-start.ps1`) reports every build's size and the time from
start to first frame. The headless game is also published with NativeAOT and plays two idle scenarios, one
straight and one with a restart, with its state hashes compared against the regular build's in the same run.
Every one of those jobs and the events it runs on is asserted by tests over the workflow.

Measured on this PC: the Windows download is 85.9 MB in 260 files, 37.2 MB archived, and took 2.26 s from
being started to its first frame.

How to see it working:

```
dotnet msbuild quality/Economicon.Pack.targets -p:EconomiconPackProject=samples/IdleGame.Run/IdleGameRun.csproj -p:EconomiconPackSystem=win-x64
pwsh -NoProfile -File .github/release-start.ps1 -Folder samples/IdleGame.Run/bin/pack/win-x64
dotnet test tests/Economicon.Quality.Tests -c Release --filter TestCategory=Slow
```

`docs/formats/release-build.md` records how a game repo calls the step for its own program.

### What is not done

T6 ("Load mods from a folder beside the release build") is blocked: it needs the idle game's data mod and C#
mod, which `m7-idle-mods` has not brought to `main` (checked again this session - `work/m7-idle-mods` on
`origin/main` has no `status.md` and the mods are not in `samples/`). goal.md's *Dependencies* directs that
such a task is marked blocked rather than raised as a question. The *Done when* item "**Mods work in it**" is
therefore the one item of seven not met; the other six are.

### Adversary verdict

**Round 1: FIX FIRST**, three findings, all three confirmed and all three fixed as tasks T9, T10 and T11:
the packed-pack check asserted a frozen count of four and the `origin/main` merge gave the idle game a fifth
pack (the full gate was red); the machine-name scan used the login name as a bare needle over every shipped
byte, which can never be green on a hosted Linux or macOS runner, where the login name is `runner`; and the
second game's no-SDK proof always packed a Windows program, which dies with ENOEXEC on the ubuntu Quality
job and the macOS nightly check.

**Round 2: SHIP**, no findings. Each fix was proved by reverting it in the adversary's own worktree: the
re-added count assertion goes red at five packs, the bare needle reproduces round 1's exact false hit inside
a shipped library, and packing for a system this PC cannot run reproduces the ENOEXEC fault on the one test
round 1 said could never have run. It also attacked the hole the new file filter opens - a filter that
excluded everything would pass vacuously - and found it closed. No disagreements in either round.

### Assumptions (reversible; `questions.md` holds each in full)

- **A1:** Where the packing step lives, given that `scripts/` is yours. Chosen: shared build settings under
  `quality/`, invoked with a game project as its input, so a game repo and a test can both call it.
- **A2:** Where the licence text in a download comes from. Chosen: a copy per library kept in this
  repository, because eight of the nine packages carry no text and the ninth declares the wrong licence; the
  step refuses to build a download for a library it has no copy for. Cost: an update by hand when a library
  changes its terms, which nothing checks.
- **A3 (Owner review):** On which events CI packs a download. Chosen: Windows and Linux on every run, the Mac
  every night and by hand - about $0.19 a push against $0.93, with $0.74 of that the Mac's, and the Mac's
  queue stays off every push. Cost: a Mac-only fault in a download reaches `main` and is found that night.
  One line of `.github/ci-machines.ps1` and two expected lists reverse it.

### Decision records (progress.md holds each in full)

- A plain self-contained folder over a single file and over trimming: 86.7 MB in 262 files against 80.0 MB
  single-file (8%, for an emptied `Assembly.Location` and a per-start extraction) and 28.8 MB trimmed
  (trimming removes engine code no mod author could know was gone, and goal.md already rules JIT).
- No archive on Windows (the artifact upload zips the folder itself); `.tar.gz` on Linux and macOS, because
  neither a zip nor a GitHub artifact carries the executable bit.
- The folder layout is what `dotnet publish` lays down, nothing moved, so the step knows nothing of a
  particular game's content items.
- A one-tick run over a field in the game's own report for the start-up time.
- The job's environment over a single step's `env:` for taking the SDK off the path (a step's own `env:`
  cannot be seen by what it starts).
- `ContinuousIntegrationBuild=true` passed by the packing step alone, so the setting touches no other build.
- `symbols.json` in `release.json`'s shape over a field in `release.json` pointing at the symbols.
- The author's name accepted as the one text the leak scan tolerates, over dropping it from the build (T10
  later dropped that exception entirely, making the scan stricter).
- Licence copies in this repository over the packages' own text (A2), collected through one target injected
  into the publish; a folder per package, because one package ships two things under two licences.
- `README.txt` written per system over one readme naming every system's warning.
- The pack check refuses a folder with no licence or readme in it.
- Relying on the repository's warnings-as-errors and testing that the publish step suppresses nothing, over
  a step that greps the publish log for "warning IL" (a log can change its wording).
- Two shell loops over four and six explicit steps for the native-build scenarios.
- A game written by the test over an existing sample as the second project, reading the engine's name off
  the assembly beside it.
- `[NonParallelizable]` on the two fixtures that publish the engine, over a build lock or a shared
  pre-published engine: two lines, the pattern this repository already uses, and it costs the tier nothing
  measurable.
- One shared `ShippedDependencies` for the licence check and the leak scan, over reading the dependency file
  twice.

### Notes for review (18, none a failure)

All 18 sit on files `quality/protected-paths.txt` marks `open`, and each has its reason in its task's entry:

- `.github/ci-machines.ps1`, `.github/workflows/ci.yml` (CI): the three packing jobs, the no-SDK steps, the
  driven play, the artifact uploads, the native-build comparison, and the Mac on the nightly branch (A3).
- `.github/release-numbers.ps1`, `.github/release-start.ps1` (CI): new scripts that report each build's size
  and start time and drive the unpacked build.
- `quality/Economicon.Pack.targets`, `quality/Economicon.PackDependencies.targets` (quality settings): the
  packing step itself and the dependency list it reads.
- Eleven files under `quality/licences/` (quality settings): the licence text of each package and native
  library the download ships, with a note of where each came from (A2).

One test was renamed (`tests/Economicon.Quality.Tests/PackedGameTests.cs`): the task changed what it asserts
from a count of packs to their names. One other was renamed in T4 for the same kind of reason. No
suppression, no loosened budget, no re-recorded baseline, no process file touched - the adversary confirmed
the diff over `quality/protected-paths.txt`, `quality/approved-exceptions.txt`, `.claude/`, `scripts/`,
`CLAUDE.md`, `docs/agents/`, `LICENSE`, `CLA.md` and `goal.md` is empty.

### Still parked

- **Q1 (T5):** Should a check that fails keep the files it recorded, so the next agent can read why it
  failed, instead of deleting them unconditionally? Three times a check has failed saying only that something
  crashed, with no test named. The fix is a few lines in `scripts/check.ps1`, which is yours.

### Follow-ups (not tasks; the goal's own use does not reach them)

- `release.json` does not name the program a player starts, so the workflow hard-codes the idle game's
  program plus a per-system extension.
- `release-start.ps1`'s happy path is exercised only by the CI job, so a field renamed in one script would
  not redden the other.
- Packing twice into one folder keeps a dropped dependency's licence folder and the previous system's native
  library, and the check still passes. No caller packs twice.
- The packing step accepts any `win*`/`linux*`/`osx*` identifier although the doc and the matrix name three;
  another would fail later, at the missing native library.
- Nothing checks that a licence copy still matches that package's current terms (the acknowledged cost of A2).
- The five pack names live in the test rather than being read from the game's load order, so a pack the idle
  game gains must be added in both places.
- `ThisMachine` resolves the packed system eagerly, so on a machine outside the three CI runs on every
  Quality test touching the type would fail, not only the packing tests. CI never reaches it.
- `WithoutAnSdk.Shell` resolves pwsh once when the type loads, and its own half has no test that can fail on
  Windows.
- The leak scan reads 68 of 264 shipped files and matches package files by name alone, so a build-written
  file sharing a package file's name would be skipped. Nothing in the repository writes one.
- T10 and T11's fixes are proved here only by transposition on Windows; this pull request's CI is their first
  real run on Linux, and the macOS half not until the nightly.
- `BaseBuildCacheTests` (not this goal's code) runs eight tests in 5 m 48 s against a 6-minute cap on one of
  its builds - thin margin on a machine the owner is also using.
- `MixerMusicTests` (not this goal's code either, and new with this session's merge) judges a byte budget
  while the machine may be busy: it went red at 395,512 bytes against 262,144 with other programs using 82%
  of this PC, and passes in 2 s alone.

### Checks

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 322.8s** on `d39c8542`, after the second
  `origin/main` merge. The adversary's own run in its own worktree at the same commit: GREEN in 994.8s.
- `dotnet test tests/Economicon.Quality.Tests -c Release --filter TestCategory=Slow`: 363 of 364 passed in
  16 m 1 s. The one failure is `main`'s `BaseBuildCacheTests`, whose build passed its 6-minute cap while the
  adversary was compiling the whole repository beside it; re-run alone, `Passed! - Failed: 0, Passed: 8,
  Total: 8, Duration: 5 m 48 s`.
- The full check was left to this pull request's CI: the goal touches nothing the graphics card draws.
- No CI run exists on the branch yet; a push without a pull request starts nothing.
