# Crash reports: what happened when a game stops unexpectedly

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-23, drafted by Claude; the owner approved adding it the same day ("Yes go ahead", to sound, fullscreen with saved settings, and crash reports) and reviews decisions after the fact
- **Parent:** none
- **Repo:** economicon

## For the owner
**Name:** Crash reports
**Summary:** When a game crashes, it leaves a report on the player's PC saying what went wrong and what led up to it. On the next start the game can offer the report and the last good save. Nothing is ever sent anywhere by itself.
**You'll get:**
- A folder with the error, recent log and versions
- A way back to the last good save
- Mods named when they were involved
- Reports an agent can list and read

## Why
`report-hotkey` covers a game that is still running. A crash takes its evidence with it, and on a player's PC nobody is watching.

## Dependencies
Logging, saves, replays, failure bundles and the game host are on `main`. `report-hotkey` shares the report idea: whichever
of the two reaches `main` second uses the first one's folder layout, manifest and `econ` commands instead of a second set.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **An unhandled error leaves a report.** An exception on the frame thread, the simulation thread, a job worker and a background task each end the game with a complete report and a non-zero exit code.
- [ ] **It holds the evidence:** the full error with its inner errors, the thread and tick, the recent log up to the crash, engine, game and mod versions, packs in order with the content fingerprint, system, processor, memory, graphics device and driver, and the path of the last good save.
- [ ] **A crash no code can catch is noticed too.** After a native crash, a kill or a power cut, the next start sees that the last run did not end properly and makes a report from what is on disk. A normal exit never does.
- [ ] **Writing it cannot make things worse.** It works with a full disk, an unwritable folder, a second failure while reporting and an out-of-memory error, always finishes within a set time, and never overwrites a good save. A failure to report never hides the original error.
- [ ] **The way back.** The host tells a game on start that the last run crashed, with the report and the last good save, so the game can offer it. The state after a crash is never saved as a good save.
- [ ] **Reproducible where it can be.** When the run was recording, the report holds the command log, and a test replays it to the same error.
- [ ] **Mods are named.** An error raised in a mod's code names the mod and its version; `TestMod.Throws` or a sibling proves it.
- [ ] **Private by default.** Nothing is sent anywhere. Reports hold no user name, home folder path, machine name or access token: a test looks for each. Old reports are removed beyond a set number.
- [ ] **Agents can read them:** `econ` lists and reads reports as JSON without starting graphics, a damaged one included.
- [ ] 0 bytes per warmed frame and per tick while nothing is wrong.
- [ ] The full check is green on all three systems, and `tradegame-game`'s check passes unchanged.

## Scope
**In:** catching unhandled errors in the host and in `econ run`; the unclean-exit marker; the report folder and manifest; clean-up; the start-up answer to the game; the JSON commands; tests that crash real child processes.

**Out:** sending reports, a crash window's look or wording, carrying on after a crash, native memory dumps beyond what .NET can already write, screenshots of the crash.

## Decisions already made
- The report is local. Sending one is a player's own act and a later goal.
- A faulted world is not trusted: the way back is the last good save, never a new save of the broken state.

## Approach
Child processes that crash on purpose first, one for each kind of thread; then the report writer, the marker, privacy,
the mod's name, the start-up answer and the commands. Reuse the failure bundle of `econ run` where it fits. **Rejected:** a
separate watcher program beside every game (another thing to ship, and one that security software dislikes).

## Performance
| Scenario | Budget |
|----------|--------|
| No crash | 0 bytes per frame and per tick; the marker is written off the frame thread |
| A crash | the report is complete or given up within 5 seconds |

Measured now: allocation tests, every count, and small functional runs in the test suite. Timings on the owner's PC go
in the last task, blocked with "waits on a quiet window the orchestrator arranges"; they are never run early and never
counted as passed. The goal can merge without them when everything else is done, and its summary lists them as open with
command and budget.

## Moddability
A mod can add its own lines to a report through its module, bounded in size and time, and a throw from it is recorded and skipped.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** folder and file names, how many reports are kept, how the mod is found from an error, the time limit's split, whether .NET's own dump option is documented.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other open
choice take the recommended option and log it as an assumption headed "Owner review:" (owner, 2026-12-22: "if you hit
blockers just go with your recommendation").

## Risks and unknowns
- Little is safe to do in a dying process: allocate and open what the report needs beforehand where possible.
- Tests that crash processes must not raise Windows error windows on the owner's PC or leave processes behind.

## How the owner will check it
Run the sample with the crash switch named in the summary, open the folder it leaves, and start it again.
