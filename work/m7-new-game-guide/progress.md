# Progress: m7-new-game-guide

## 2026-12-25 - Orchestrator: how to work here

- `m7-idle-game` and `m6-mod-sdk` are on main. A screen's mouse, keys and typing go through
  `src/Economicon.UI/ScreenInput.cs`, the way `samples/IdleGame.Run` sets it as its input step; use it in the starter.
- `m7-release-build` and `m7-idle-mods` are finished or nearly so and not yet on main: the starter should not need them.
  Do not change `tradegame-game`.
- `docs/agents/`, `.claude/` and `scripts/` are process files and stay as they are.
- Up to five other agents share this PC. Pass `-m:8` to every build and test you start: without it one build takes a
  helper per processor and the PC runs out of memory. A build that a test starts takes
  `DotnetBuild.AtMostTheHelpersAllowed`.
- Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and delete only what you
  made; stop and ask if it holds anything you do not recognise.
