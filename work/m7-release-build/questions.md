# Questions for the owner

## A1 (T1, 2026-12-25): The packing step ships as shared build settings, not a workflow script
**Question:** Where does the packing step live, given that `scripts/` is the owner's and the step must be
reusable by a game repo and drivable from a test?
**Options:** `scripts/` is a process file in `quality/protected-paths.txt`, so every change to it needs the
owner and reddens a goal branch's check; goal.md's *Risks* says to put the step elsewhere for that reason.
`.github/` is open but is CI's own folder, which a game repo does not take from here. `quality/` is open, is
already "shared build and analyzer settings (also used by game repos)" (CLAUDE.md, *Layout*), and MSBuild
targets there are callable by `dotnet publish` from a test and from any game project that imports the
engine's settings.
**Chosen:** the step is MSBuild targets under `quality/`, invoked with a game project as its input. Which
publish shape those targets produce (plain folder, single file, trimmed), the archive format and the folder
layout stay open and are decided with measurements in T1.
**To change it later:** moving the file and the line that imports it; the tests call the step by its target
name, so a move costs a path in two places.

## A2 (T4, 2026-12-25): The licence of every library ships from a copy kept in the repository
**Question:** Where does the licence text a download carries come from - the libraries' own packages, or a
copy kept in this repository?
**Options:** Eight of the nine packages the download ships declare their licence as a name only and carry no
text, and the one that ships a native library declares the licence of its own code rather than that
library's, so taking the text out of the packages would be wrong where it worked at all. Keeping a copy in
the repository is the only way to be right for every library; it costs an update by hand when a library
changes its terms, which nothing checks.
**Chosen:** A copy per library, taken from each project's own licence file, with a note of where each came
from. The packing step refuses to build a download for a library it has no copy for, so a new library is
noticed the first time it is added rather than after a player has the build.
**To change it later:** The step reads the copies from one folder it is told the path of, so a later task
could point it somewhere else or fill that folder from the packages instead; the test that proves every file
in a build has its licence would not change.

## A3 (T5, 2026-12-25): Owner review: the Mac download is packed every night, not before a merge
**Question:** On which events does CI pack a download, given that one packing job is about ten minutes of a
hosted runner and a Mac's minutes cost about ten times a Linux runner's?
**Options:**
- **All three on every run.** Each goal's own pull request would prove all three downloads before it merges.
  Measured cost: the whole job by hand on the owner's PC is 226 s for win-x64 (pack 6 s incremental, the
  self-contained `econ` 174 s, archive 5.4 s, unpack 0.8 s, start 8.4 s, the three driven runs 31.1 s), and a
  hosted two-core runner is two to four times slower, so about ten to fifteen minutes a system. At the rates
  GitHub publishes - Linux 2-core $0.006, Windows 2-core $0.010, macOS $0.062 a minute - twelve minutes on
  each of the three is about $0.93 a push, $0.74 of it the Mac's. The Mac also brings the queue wait the
  owner moved every other Mac job off (ci-machines.ps1, owner 2026-12-22 and 2026-12-23).
- **Windows and Linux on every run, the Mac every night and by hand** (chosen). About $0.19 a push and $0.74
  a night, and the Mac's queue stays off every push. The cost: the macOS download is proven within a day of a
  merge rather than before it, so a Mac-only fault in a download reaches `main` and is found that night.
- **All three on `main` and nightly only**, which goal.md's *Risks* offers. No download would be proven
  before its own goal merged, which is the one run a goal's branch gets.
**Chosen:** the second. The three packing jobs run beside each other and the run is already bounded by a
90-minute check matrix, so the second system adds no wall-clock time to a push at all - only the Mac's
minutes and its queue are worth moving, and this repository already moved every other Mac job for exactly
those two reasons. The engine's own Mac gate still runs nightly over the same code.
**To change it later:** one line of `.github/ci-machines.ps1` moves the Mac row out of the nightly branch,
and two expected lists in `CiMachinesTests` and `ReleaseBuildStepsTests`.

## Q1 (T5, 2026-12-25): Should a failed check keep what it recorded, so the next one can be read?
**Decision:** Should a check that fails keep the files it recorded instead of deleting them?
**Why it matters:** Three times now a check has failed saying only that something crashed, with no test
named. Each time an agent spent a session re-running it instead of fixing it.
**Choices:**
- **Keep them when the check fails** (recommended): a failure can be read the first time. A failed check
  leaves a folder of files behind, which the next green check deletes.
- **Leave it as it is**: nothing changes, and the next failure of this kind again says only that something
  crashed.
**Recommendation:** The files are already written during every check and thrown away a moment later; keeping
them only when something went wrong costs nothing and is the difference between a reason and a guess.
**Question:** Should `scripts/check.ps1` keep its results folder (or copy the blame output out of it) when
the run was not green, instead of removing it unconditionally in its `finally`?
**Context:** `scripts/check.ps1:181-185`: the `finally` runs `Remove-Item -LiteralPath $resultsDir -Recurse
-Force` whatever happened, so the `--blame-hang-timeout` evidence and the per-project `.trx` files are gone
before anything is printed. What survives is the pattern match at line 188, which prints "Test host process
crashed" with no test name. Seen on T3, on T4 and twice in this session; both halves of the fast tier were
run on their own here with their results kept and came back green (engine 2,983 tests, quality 363), so the
crash is in the combined run and nothing in the goal's own change.
**Options:** Keep the folder when `$problems.Count -gt 0` and print its path; or copy only the blame files
out before removing it, which keeps the folder's size off the disk between runs. Either is a few lines in the
`finally`. `scripts/` is the owner's, so neither is an agent's to make.
**Answer:** _(owner)_

## A4 (T6, 2026-12-25): A mod the game cannot load is skipped with a message, not a refusal to start
**Question:** When a mod installed beside the program cannot be loaded, does the game start without it or
refuse to start at all?
**Options:** Refusing to start is the engine's existing behaviour for a pack list a run was given by hand,
and it is right there: whoever typed the list meant every pack in it. A player who dropped a folder into the
mods folder did not type anything, and the folder may hold a mod for an older version of the game, a mod that
needs another mod the player never installed, or a half-copied folder. Refusing to start makes one such
folder look like a broken game, and the player has no message to work from unless he reads a log. Starting
without it is what every moddable game a player would compare this to does, and the mod that was dropped is
named on the way past.
**Chosen:** The game starts with the rest and names what it dropped, both in what it prints and in the run's
own report, so a job or an agent reads it without the log. The boundary is the pack load: a mod whose
manifest cannot be read, whose dependency is not there, or whose ID the game already uses is dropped; a mod
whose packs load but whose definitions are wrong still fails the start loudly, naming the pack, file and
line, because that check runs over the whole world after the packs are one set and there is no longer one
mod to blame. Tested both ways (ModsBesideTheGameTests).
**To change it later:** One policy, in the game and not the engine: the engine reports what it refused and
the game decides. A game that wants to refuse to start throws on a non-empty refusal list instead; the engine
and every test of the search stay as they are.
