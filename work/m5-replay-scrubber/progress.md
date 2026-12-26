# Progress: m5-replay-scrubber

## 2026-12-25 - Orchestrator: how to work here

- This branch starts from `goal/m5-mod-dev-mode`, which holds `m5-inspector-profiler` too; both are finished, reviewed
  and on their way to main, so everything under *Dependencies* is here. Merge `origin/main` when they land.
- The tools live in `src/Economicon.DevTools` and the pack `packs/economicon.devtools`; the inspector and plots read the
  run through `StateQueries`. The tools' tree is another one after a reload: read `ToolsScreen.Tree` each frame.
- The timing on the owner's PC is a last task of its own, blocked with "the heavy timing pass waits for the quiet window
  on the owner's PC that the orchestrator arranges". With it alone open, go on to the final review.
- Decide technical questions yourself and log them as "Owner review:"; only a showstopper stops the goal.
- Do not change `tradegame-game`. `docs/agents/`, `.claude/` and `scripts/` are process files and stay as they are.
- Up to five other agents share this PC. Pass `-m:8` to every build and test you start: without it one build takes a
  helper per processor and the PC runs out of memory. A build that a test starts takes
  `DotnetBuild.AtMostTheHelpersAllowed`.
- Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and delete only what you
  made; stop and ask if it holds anything you do not recognise.

## 2026-12-26 - Planned 8 tasks

Read goal.md, the parent epic's *Decisions already made*, *Performance* and *Owner decides*, and the code the
goal touches: the recording runner (`src/Economicon.Persistence/ReplayedRun.cs`, which `econ replay` plays
through), the host's session port and simulation driver, the tools' time controls, state queries and screen,
and how the sample's program composes the tools
(`samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`).

Eight tasks, ordered as goal.md's *Approach* asks: the jump and its cancellation headless first (T1, T2), then
the host over a playback (T3), then the panel (T4), then the other tools following a jump (T5, T6), then the
sample a person opens a recording with (T7), then the timing pass (T8). Each of the eight *Done when* items is
covered: T1 the jump and its hashes, T2 the three refusals, T3 the frame going on and the read-only rule in the
engine, T4 the panel and widget-ID driving, T5 the tools following a jump with `TestMod`'s stores, T6 the
read-only rule in the tools and the zero-byte frame, T7 opening a recording in the host from a program and the
JSON an agent reads, T8 the budget. `tradegame-game`'s gate is a criterion of T7 rather than a task of its own,
since the skill leaves re-running gates to the finish.

Planning choices (each one line, as the workflow doc asks for a routine choice):

- **Where the playback lives:** `Economicon.DevTools`, over `Economicon.Host` - questions.md A1, with the
  trade-off and what a move would cost. How re-simulation is driven is left to T1's decision record.
- **The host is started over a playback** rather than a live game world being swapped for one mid-run: the
  session port binds its delegates once (`src/Economicon.Host/SessionPort.cs:6`), so a playback that owns those
  delegates can rebuild its world behind them for a backward jump, while swapping a game's own live session for
  a recording would be a second mechanism nothing in the goal asks for. Opening another recording from the panel
  is the same rebuild, so the panel still opens recordings (T4).
- **The read-only rule needs no new flag on a console entry** (`src/Economicon.Core/ConsoleEntry.cs:14` carries
  none): the refusal is raised where a command would reach the world, and the console answers that reason. T6
  records where it ended up.
- **The recording a test plays** is the `core-load` world at the size `tests/Economicon.Persistence.Tests/
  CoreLoadRuns.cs` records it at, which plays in seconds; the full 10,000 ticks belong to T8's bench scenario.

Files a task will change that `quality/protected-paths.txt` marks `open`, named in the tasks that change them:
the declared public API files of `Economicon.DevTools` and of the sample's program (T1, T4, T7). No task needs a
process file.

Follow-ups noted while planning, not tasks of this goal:
- Faster backward scrubbing through checkpoint snapshots kept in a replay (goal.md *Out*, the M2 epic's own
  follow-up): every backward jump re-simulates from the recording's first tick.
