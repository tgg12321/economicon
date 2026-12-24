# Progress: m7-idle-game

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main` except **`m5-layout-files`**, which is in its last fixes and is
  expected today. Plan every screen as a layout file from the start; do not build a screen in code to replace later. A
  task that needs layout files is blocked with "waits on `m5-layout-files` reaching main". Put first what does not need
  them: the program and its window, the drawn world, view models, saves and slots, time away.
- **`window-settings` is being built now** (branch `goal/window-settings`): it gives the engine the player's folder, the
  settings file, window modes and the restart. This game uses that and adds no settings storage of its own, whatever
  goal.md's *Risks* says. A task that needs it is blocked with "waits on `window-settings` reaching main". Read that
  branch's `work/window-settings/plan.json` for what it will offer. `crash-reports` and `engine-audio` change the host at
  the same time; sound is out of scope here.
- `m5-ui-control` (screens read and driven by widget ID) and `m5-themes-text` are on `main`: read their `summary.md`.
- The goal needs no new mechanics and never invents any: names, texts and numbers come from `m7-idle-rules`.
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- Tests use a player folder of their own, never the real one.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.
