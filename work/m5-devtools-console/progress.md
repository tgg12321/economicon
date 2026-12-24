# Progress: m5-devtools-console

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main` except **`m5-layout-files`**, which is in its last two fixes and is
  expected today. Plan every tool screen as a layout file in the tools' pack from the start; do not build one in code to
  replace later. A task that needs layout files is blocked with "waits on `m5-layout-files` reaching main". Put first what
  does not need them: the registry and the control API moved onto it, a module's commands, tunables changed by command and
  replayed, time controls, history and completion by name.
- `m5-ui-control` (screens read and driven by widget ID), `m5-keyboard-text-entry` and `m5-themes-text` are on `main`: read
  their `summary.md`. A widget opened from a layout file carries its def's own ID.
- Other goals change the host and the control service at the same time: `window-settings` (settings, window modes, restart),
  `engine-audio`, `crash-reports`, `m7-idle-game`. Read `work/window-settings/plan.json` on `goal/window-settings` for the
  player's rebindable keys. Keep edits to shared files small and commit them on their own.
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. No two tasks may depend on each other in a circle. A task that proves too big stays open with a progress entry
  that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.
