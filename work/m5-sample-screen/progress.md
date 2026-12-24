# Progress: m5-sample-screen

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main`. Every screen here is a layout file in the sample's pack; read
  `work/m5-layout-files/summary.md`, `work/m5-charts/summary.md` and `work/m5-ui-control/summary.md` first.
- Other goals change the samples, the host and the control service at the same time: `m7-idle-game`, `window-settings`,
  `engine-audio`, `crash-reports`, `m5-devtools-console`. Keep edits to shared files small and commit them on their own.
- Every `dotnet build` and `dotnet test` you run takes `-m:8`: each one otherwise starts a helper per processor and six agents
  together run this PC out of memory (owner, 2026-12-24).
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
