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
