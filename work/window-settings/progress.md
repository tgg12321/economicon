# Progress: window-settings

## Orchestrator note (2026-12-24): how to work here
- `m5-themes-text` is on `main` (the language setting can be planned as workable). `engine-audio` and `m5-layout-files`
  are being built now: a task that needs one of them is blocked with "waits on `<goal>` reaching main".
- `m4-control-screenshots` is being merged now and changes `src/Economicon.Host` (the frame loop, the session port, the
  control server moved to `Economicon.Session`). Do the headless registry and file first, as goal.md says, and merge
  `origin/main` before the first task that touches the host or the control API.
- `crash-reports` changes the host at the same time: keep the change to the host small and in files of its own.
- **Never show or focus a window on the owner's PC, and never change its display mode:** hidden or unfocusable windows
  only. What only a visible fullscreen window can prove goes in a last task, blocked with "waits on the owner trying it".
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
