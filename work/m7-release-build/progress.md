# Progress: a release build of the idle game

## 2026-12-25 - Orchestrator: what this starts from
- `m7-idle-game` is reviewed, its full gate is green and it is in the merge queue, so it is merged here already
  (work/m7-idle-game/summary.md says how to run it). The faster drawing and the theme font fix came with it.
- `m7-idle-mods` is still open: only the mod item waits on it.
- `m5-sample-screen` publishes its own program with NativeAOT in its last task, in progress in another branch; do not wait for it.
- The Mac runs only in runs started by hand and at night; its queue often gives none for an hour. A session cannot start one: when a
  Mac proof is all that is left, say so in `blocked_by` with the branch and commit to run, and go on.
- Tests that wait must give up on time and not on a count of frames, and hosted machines are slow and draw in software: a short limit
  there is a red check on `main`.
- Keep scratch scripts in a folder named after this goal, never at a shared name directly under `/tmp`.
