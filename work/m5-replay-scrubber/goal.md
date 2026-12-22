# Replay scrubber: open a recorded run in the game and jump to any tick

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Jumping around inside a replay
**Summary:** Open a recorded game, play it back, pause, and jump to any moment, with all the inspection tools working on what you see. The screen stays smooth while the engine works its way to the moment you picked.
**You'll get:**
- Jump to any moment of a recorded game
- All the inspection tools work on the replay
- A progress display while it gets there

## Why
Child 13 of the epic. A bug report carries a replay; this is how a person looks at it.

## Dependencies
`m5-devtools-console`, `m5-inspector-profiler`; replays are on `main`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Opens a recording** in the host and plays, pauses and steps it with the time controls.
- [ ] **Jumps to a tick** forward and backward; the world's hash there equals the recording's. A new jump cancels one in progress.
- [ ] **The frame goes on.** Re-simulation runs off the frame thread with progress each frame; a test shows the frame thread never waits for it.
- [ ] **Problems are shown plainly:** a hash that differs from a checkpoint, a recording made with other content or another engine version, and M3's stop at a recorded hot reload each give their reason and the tick.
- [ ] **Read-only.** No command is accepted while scrubbing: command buttons and the console's changing commands are refused with that reason.
- [ ] **The tools show the replayed world:** inspector, plots and profiler view follow each jump, `TestMod`'s stores included.
- [ ] Driven by widget ID in a test without graphics; 0 bytes per warmed frame while idle on a tick.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** replay playback in the host, the scrubber screen, jumping with progress and cancellation, the failure messages.

**Out:** snapshots stored inside replays; editing or branching a replay; video export.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- Going backward re-simulates from the start, as M2 chose. Log faster scrubbing as a follow-up.
- Playback uses the same runner as `econ replay`.

## Approach
Headless jump and cancel first, against `core-load` at small size, then the host, then the screen and tools. **Rejected:** snapshots taken during playback (a real improvement, but its memory cost needs its own goal).

## Performance
| Scenario | Budget |
|----------|--------|
| Jump to tick 9,000 of a 10,000-tick `core-load` replay, 8 threads | no frame over 13.9 ms; tick median within 10 % of `core-load`'s |

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
A replay of `TestMod`'s scenario is scrubbed in a test and its stores show in the inspector.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** how a recording is chosen, the slider's behaviour, how progress shows.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- Swapping the shown world must not leave a view model holding the old one: prove it with a jump while the table is open.

## How the owner will check it
Open the recording named in the summary, drag to the middle, and look at a table there.
