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

## Planned 9 tasks (2026-12-24)

Nine rather than the usual six to eight, because goal.md names eight *Done when* items and holds the timings
on the owner's PC in a task of their own (its *Performance* section). The split keeps each one a vertical
slice: T1-T4 need no screens at all, T5-T8 are the screens and the mod proofs, T9 is the held measurement.

- **T1-T4 first, because they need no layout files.** The orchestrator note above says to plan every tool
  screen as a layout file from the start and never to build one in code to replace later, and
  `m5-layout-files` is not on `origin/main` yet (checked at planning: no screen or layout-file loader there).
  So the registry, the console session, the tunables and the time controls come first, all headless, and the
  screens follow. T5-T8 are not pre-blocked: goal.md's *Dependencies* says the task itself merges
  `origin/main` at its start and marks itself blocked with "waits on `m5-layout-files` reaching main" only if
  layout files are still missing then. The first session to reach T5 does that check.
- **T9 is blocked from the start**, with the reason goal.md's *Performance* section gives: the owner's pause
  on heavy performance runs of 2026-12-22, plus a quiet window. It is never run early and never counted as
  passed; the goal may merge without it, with its command and budget listed as open in the summary.
- **Two assumptions logged at planning**, both headed "Owner review:" as goal.md asks - A1, the tools as an
  assembly of their own that the game's program adds (the epic's section 3 proposal); A2, the registry built
  headless with the control API moved onto it (the goal's *Approach*). Neither stops any task.
- **The risk goal.md names is inside T1.** Moving the control API onto the registry must not change any
  existing method's name or answer, so T1's last acceptance criterion is exactly that: the control API's own
  tests pass unchanged and the shipped method listing still lists each method with its arguments.
- **What this goal reads as already built** (so no task re-does it): tunables are a world mechanism already
  (`ModuleBuilder.AddTunable`, the tunable command, `world:set-tunable`), the host already has pause, resume,
  step and a queued tick rate, the six `ui:*` methods already read and drive a screen by widget ID, and
  `packs/economicon.ui` is the precedent for an engine pack of input binding defs. `TestMod` already registers
  tunables; T1 adds only its console command.
- **Settings files tasks will touch**, each with its reason at the time: `Economicon.slnx` and every
  `.github/*.slnf` (the new project, T2), `src/Economicon.DevTools/PublicAPI.Unshipped.txt` (T2 onward), and
  the control API's method listing golden if moving the methods onto the registry changes its text (T1).
