# Report a moment

## For the owner
**What changed for you:**
- Press F12 in a game, type a short note, and you get a report
- Each report keeps the picture, the recent logs and the saved game
- An agent can list your reports and look inside the one you mean

**Before you merge:**
- Say whether F12 is the key you want; it is data, so changing it costs no code
- Say whether the plain note box with submit and cancel is the look you want
- The smooth-frame measurements are still to come, in a quiet window on your PC

## Details

### What was built

One press of a bound action collects a moment of a running game into a portable folder: a PNG of the window
as it stood before the note box opened, the recent lines of the run's structured log, a save of the world
copied at a tick boundary, the note typed into a plain box, and a versioned JSON manifest written last and
whole, so a folder holding the manifest is a finished report and one without it is not listed. The engine
gained `Economicon.Moments` (the request, the collection of evidence, the note box and the bundle writer) over
`Economicon.Reports` (the folder, the ids, the privacy filter and the housekeeping the crash report already
had), a `report` command family in `econ` for finding, listing and reading bundles offline, a narrow bounded
recent-log retention on `JsonLinesLog`, and platform text-input events for the box. Reports are bounded by
explicit host configuration and released on refusal, cancellation, failure and shutdown. Nothing blocking runs
on the frame thread: the picture goes through the existing asynchronous capture boundary, the world is copied
on the simulation thread, and PNG encoding, save compression, JSON serialization and file writing all happen
off the frame.

The feature is reached by the public API only. The engine names no sample, game or test mod; an architecture
test holds that. A data mod moves the key through ordinary pack ordering, `TestMod.Presentation` asks for a
report through the same surface and its own drawing appears in the decoded pixels, and two independently
configured hosted worlds each produce a complete report.

### How to see it working

From the repository root. The sample drives the whole flow unattended with `--report-a-moment`: the pack's
own key is pressed, the note typed, the submit control clicked, and the run waits for the bundle.

```
dotnet run --project samples/SampleScene.Run -c Release -- --capture tmp/hand/base/scene.png \
  --seed 1 --tick 5 --size 640x360 --variant base --reports tmp/hand/base/reports \
  --report-a-moment "the figures stood in a row and the ground went dark"
dotnet run --project samples/SampleScene.Run -c Release -- --capture tmp/hand/modded/scene.png \
  --seed 1 --tick 5 --size 640x360 --variant modded --reports tmp/hand/modded/reports \
  --report-a-moment "the modded figures stood in a row"
econ report list --reports tmp/hand/base/reports --json
econ report read <the id the listing gave> --reports tmp/hand/base/reports --json
econ help report
```

The binding is data: `packs/economicon.moments/defs/keys.json` binds `economicon.moments:report-a-moment` to
keyboard `F12`, and a mod moves it by patching that def. The sample run with no arguments and the key pressed
by hand is the owner's own path.

Restoring a report's save needs the modules the state was made of, so it is done by a program carrying that
game's modules: `tests/SampleScene.Control.Tests` (`SampleSceneMomentTests`) restores the sample's own bundle
end to end. The engine CLI's own chain is proved in T7 against an engine-module save and is written out in
`docs/formats/moment-report-file.md`. Running the sample's save through `econ run ... --load` refuses, which
is the right answer and is what a reader who brings the wrong modules gets:
`The save is not of this world's modules: 'sample:scene' 1.0.0 is in the save and not in this world`.

**The artifact.** `work/report-hotkey/sample-report/` holds the base run's whole bundle, the sample's own
capture of the same run beside it, and a README of what is in each. In the bundle's picture: two columns of
the scene's eight figures in the top left of a dark 640 by 360 window with the tick `5` in the corner, and no
box. In the run's own capture a few frames later: the box over the scene with the note in its field, `SUBMIT`
and `CANCEL` under it, and the line saying where the report went. The restored state stands at tick 6 with
the scene's eight figures in it; the log's thirteen lines carry the run's own.

### The adversary's verdict

**Round 1 (`ced03aec`): FIX FIRST.** Two blocking bugs on the goal's own use, plus a red full gate.
- F1: report folders were ordered by the whole folder name, and the kind word sits in front of the stamp, so
  every moment folder sorted after every crash folder whatever its stamp - housekeeping deleted the newest
  crash reports once twenty moments existed, and the listing was no longer newest first. Fixed as T11.
- F2: a world copy belonging to an already-ended request became the next report's save, so a manifest could
  assert an older state was the state behind the picture. Fixed as T12.
- The full gate was red: the sample's content test counted one pack fewer than the sample now loads. Fixed as
  T13.

**Round 2 (`94074d1b`): SHIP.** No findings. It reverted each fix in its own worktree and confirmed the named
test goes red: T11's mixed-folder housekeeping test (three assertions) and both the listing and the CLI paging
tests; T12's four pieces each red on their own revert, including the end-to-end press/cancel/press/submit
probe with the stale save back; T13's two sample cases red on round 1's message exactly. It also held that the
edge round 1 flagged is no worse - a copy that never comes back still leaves later reports publishing without
a save and with the reason - and that the owner-facing text round 1 called untrue is now true.

**Nothing disagreed with**, in either round. Both of round 1's findings reproduced.

### Assumptions (reverse any of them)

- **A1, Owner review:** which key starts a report? F12, declared as ordinary binding data in an engine pack.
- **A2, Owner review:** how does the note box look? A plain field over the middle of the screen with submit
  and cancel, built from layout files so the look is data.
- **A3, Owner review:** where does a report you ask for live? Beside the crash reports, in the same folder,
  named with the word "moment" in front, read by the same commands. The folder on disk is still named after
  crashes, which reads oddly; renaming it is one line and can wait.
- **A3 also:** a note is at most 256 characters, which is what the engine's box holds; a longer one is refused
  rather than cut short.
- **A4:** a stage that fails costs its own piece of evidence and the report is still published, naming why;
  only a failure of the folder or the manifest ends the request and removes the folder.
- **A5:** losing the window's focus while a report is being collected changes nothing; the report keeps
  collecting and is there when the player comes back.
- **A6:** a second press while a report is open is refused with the reason and queues nothing.
- **A7:** one listing shape covers both kinds, each filling its own fields, so nothing that already reads a
  crash listing has to change.
- **A8:** a run hands its control token to its moment requests as it does to its crash guard, so no bundle can
  carry it; proved by a test that scans a complete bundle for the run's token.

### Decisions recorded

- **T1:** the moment report lives beside the crash report in `Economicon.Reports`' folder, ids, privacy filter
  and housekeeping, with its own library for the coordination and the bundle writer, rather than a report
  system of its own or one kind covering both.
- **T2:** the world's state is copied through the handshake `SimulationDriver` already has for a state hash,
  which keeps the simulation's types out of the frame layer, rather than a new boundary.
- **T3:** the bound a press is counted against is also the bound on the copies and buffers in flight, so one
  number the host configures covers the work and the memory.
- **T4:** the surface a game collects a report through lives in its own library a game composes, as the
  development tools already are, rather than inside the host.
- **T5:** the box shows where the report went in a second state of its own, so ordinary input routing comes
  back the moment the note is submitted.
- **T6:** the listing adds the moment's fields beside the crash's rather than nesting each kind, so the shape
  stays additive; `kind` is the one lowercase word the folder name and the manifest both use.
- **T7:** the restore tests sit beside the crash report's own replay test, over the world and till that
  project already has, and the missing module a reader is refused by is a mod assembly's.
- **T8:** a public `AskForAReport` over a mod-facing interface or an event, because a game and a mod call it
  the same way; the second game lives in the mod's own test project, the only one allowed to reach the mod.
- **T9:** the three-system case lives in `Economicon.Host.Tests`, whose `Main` runs each case on the process's
  own main thread, because a `GameHost` on macOS must be made on the starting thread.
- **T11:** report folders are compared by the stamp in the name, with the name itself only as a tie-break,
  rather than renaming the folders to put the stamp in front - the name is the id every reader already holds.
- **T12:** the one copy in flight is tracked by the request it was asked for, rather than by a generation
  number or a queue, because one copy is in flight by design and the request is the identity at hand.

### Notes for review, with their reasons

Eleven lines, each with its reason in progress.md; none is a weakened check, a loosened budget or a
re-recorded baseline, and no process file was touched.

- `samples/SampleScene.Run/SampleScene.Run.csproj:30-31`, two `<Compile Remove>` lines dropped: those files
  became the sample's screen defs and are compiled in every build, because the note box's screen is no longer
  the development tools' alone. The release build without the tools has its own test project, which passes.
- `.github/macos-gate.slnf`, `gate-cli.slnf`, `gate-values.slnf`, `gate-rest.slnf` changed: CI builds from
  these, and the new projects had to join them.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`, `src/Economicon.Moments/PublicAPI.{Shipped,Unshipped}.txt`,
  `src/Economicon.Reports/PublicAPI.Unshipped.txt`, `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`
  changed: the declared public API, which had to name the new surfaces a game and a mod call.

### Still open, parked and follow-up

**T10, the timing pass, is open and is this goal's one unfinished task.** It waits for the quiet window on the
owner's PC that the orchestrator arranges, with all the other goals' waiting measurements. The command is
Release on the owner's PC with the visible 2560x1440 sample and the representative snapshot world; the budget
is no frame over 13.9 ms through capture, note entry and bundle writing, the existing 6.9 ms p99 held, the
screenshot stage inside its upstream one-second bound, and the existing snapshot tick and allocation budgets
met - with no baseline re-recorded and no budget loosened. Every other goal of this stretch reviewed and
opened its pull request the same way. The allocation half is already proved: the warmed idle report path
allocates exactly 0 managed bytes per frame, and the warmed logging path still allocates nothing with bounded
retention installed.

**Nothing is parked for the owner.** No task was ever blocked on an answer; the two choices goal.md leaves to
him are taken with its own placeholders and recorded as A1 and A2.

**Follow-ups (not tasks; none is reached by the goal's own use):**
- A note over 256 characters submitted through the public `Submit` ends the request at the manifest stage and
  removes the folder, so the picture, save and log go with it. The engine's own box cannot make one; a mod
  could. A refusal before the evidence is discarded, or a documented clip, would be kinder.
- The press frame does real file I/O (`Directory.CreateDirectory`, under the bound) and builds the box's
  widget tree. The decision record argues for it and it is one frame per report; T10 measures it.
- `MomentReportLimits.RecentLogBytes` and `RecentLogLines` validate nothing, unlike `Outstanding` and
  `EvidenceWait`.
- Moment reports are cleaned up only at the next start of the game, so one long sitting grows the folder. The
  goal's own list of bounds does not include it.
- A report taken while the previous report's box still stands its six seconds captures that box in the
  picture. A test asserts exactly this; correct by the letter, surprising to a player.
- A third report kind would need six places edited together. The flat listing shape is A7's on purpose.
- A copy in flight that is never collected (the simulation stopped or faulted) leaves every later report of
  that run publishing with no save and the reason. Nothing in the repo stops or faults a simulation under a
  report; T12 left this exactly as it was.
- `MomentRequests.KeepOutOfReports` has no caller outside the tests.
- The sample's own `--capture` picture of a `--report-a-moment` run shows the box still standing, because the
  run ends before the box's six seconds are up. Nothing is wrong with the bundle.
- `dotnet run --project src/Economicon.Cli -- report read ...` hung past five minutes once, straight after a
  Release build of the sample, while the same command against the built `econ.dll` answered at once. Looks
  like `dotnet run`'s build step, not the verb.
- The copy-ownership half of T12's fix is behaviour-neutral hardening: the `_stateTold` guard closes the
  scenario on its own, and no input distinguishes them. Worth knowing if either half is ever simplified away.
- A refused copy that also looks older than the picture reports the age rather than its real reason. The save
  is absent and the reason non-empty either way, so only the wording is at stake, and nothing in the repo
  reaches it.
- The new older-copy refusal is a behaviour change for a third-party `CopyTheState` that hands over a snapshot
  behind the drawn publication: it now gets no save, with a reason. Nothing in the repo does this and the
  format document states the rule.

### The checks

- `pwsh -NoProfile -File scripts/check.ps1` at the final commit: **GREEN in 497.7s** (build 211.5s, fast
  tests 267.5s, guard scan 18.4s). The fast-test time limit was not judged: other programs used 89% of this
  PC during the tests.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` at T13: **GREEN in 1,241.2s** (build 99.4s, tests 1,121.7s,
  guard scan 20.0s) - the first green full gate on the branch, run because the goal changed what the card
  draws.
- A second `-Full` at finish came back red on one test,
  `PublicApiChangeTests.Check_AfterEveryPublicApiChangeIsReverted_IsGreen`, which runs a whole check inside a
  check and timed out at its 15-minute bound while three checks ran on this PC at once. Re-run alone it
  passed in 5 m 1 s, a third of that bound. A contention flake, not the work.
- `dotnet run --project tests/Economicon.Host.Tests -c Release`: exit 0 - the three-system starting-thread
  case, the way CI runs it, decoding the PNG and restoring the save rather than checking files exist.
- `../tradegame-game`, `scripts/check.ps1 -Full` against this engine: GREEN in 61.0s, with
  `git status --porcelain` empty there before and after. No file in that repo was changed.
- CI has not run on the branch (it runs on pull requests); the pull request this summary opens starts it, and
  nothing merges until it is green.
