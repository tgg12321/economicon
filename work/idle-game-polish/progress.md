# Progress: idle-game-polish

## 2026-12-25 - Orchestrator: how to work here
- This branch starts from `goal/panel-look`, finished and on its way to `main`.
- The game can be driven hidden with `--control <folder> --player-folder <folder> --saves <folder>`; `econ call` reaches
  `ui:tree`, `ui:click`, `world:screenshot`. `.github/idle-control.ps1` drives it in CI by widget ID.
- Read *What was seen* in goal.md first; every line of it came from the running game.
- Pass `-m:8` to every build and test you start; up to five other agents share this PC. Commit before running tests that
  copy the repository. Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and
  delete only what you made.
