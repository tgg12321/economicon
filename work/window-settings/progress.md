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

## 2026-12-24: Planned 9 tasks

Nine and not six to eight (plan-goal step 3): goal.md has eleven *Done when* items, and two of them can only
land after other work (the example screen waits on `m5-layout-files` reaching main, the owner's-PC timings wait
on a quiet window), so they are tasks of their own at the end rather than folded into the behavior they follow.
The other seven are vertical slices in goal.md's own order: the registry and file headless (T1, T2), window
modes against SDL (T3), the engine's settings through the host (T4), the restart (T5), the mod and determinism
proofs (T6), then the JSON commands (T7).

- **Risks first.** The two things that could stop the goal are proved inside the first task that needs them, not
  as spikes: the player's folder per system and the file's format in T1 (its first criterion is the decision
  record), and SDL's fullscreen behavior in T3, which is also where the display list and the placement rules
  are settled. T3 depends on nothing, so it can be taken early if T1 or T2 stalls.
- **Hidden windows only.** T3, T4 and T5 open windows; every one of them is hidden and unfocusable and no test
  changes a display's mode. What only a visible fullscreen window can show stays with the owner (goal.md, *How
  the owner will check it*).
- **Merge before the host.** T4 is the first task that touches `src/Economicon.Host` and T7 the first that
  touches the control API; both merge `origin/main` first (`m4-control-screenshots` and `crash-reports` are in
  the same files). T1, T2, T3 and T6 are clear of them.
- **Volumes.** T5 covers window mode, display, interface scale, bindings and language; `engine-audio` is not on
  main, so volumes are not a criterion anywhere. They join through the same registry when that goal lands.
- **Settings files this goal may change.** T7 adds a verb and a control method, so the CLI's declared public API
  file and `Economicon.Platform`'s and `Economicon.Host`'s change with the public members each task adds; T1 adds
  no project, so `Economicon.slnx` and the `.github/*.slnf` files stay as they are. Each change gets its reason
  here when it is made.
- **The last *Done when* item** (the full check green on all three systems and `tradegame-game` unchanged) is no
  task: `finish-goal` confirms the full check and the pull request's CI once, at the end.
