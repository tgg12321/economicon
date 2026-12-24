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

## 2026-12-24 - Planned 10 tasks

Ten rather than eight, with the reason the skill asks for: goal.md has nine *Done when* items and they cover
five separate pieces of machinery that share almost nothing - a program and its window, a drawn view on the
renderer, four screens from pack files, saves in slots, and time away - plus a settings screen, a driven CI
test on three systems, and the timing runs that the performance pause holds back. Folding any two of those
together makes a task no session finishes in one sitting, and the measurement task has to stay on its own
because it is the one the pause blocks.

**What the plan assumes about the engine underneath.** Read this session: `window-settings` T1-T6 pass on its
branch, so the player's folder, the settings registry, window modes, rebinding and the restart all come from
the engine and this game declares settings rather than storing them - goal.md's *Risks* entry about settings
storage is answered by that goal, as the orchestrator's note says. `m5-layout-files` T1-T9 and T11 pass on its
branch, so every screen is a layout file from the start and nothing is built in code to be replaced later.
`m5-ui-control`, `m5-widgets`, `m5-charts`, `m5-data-binding`, `m5-themes-text`, `m4-game-host` and `m2-saves`
are on `main`. `samples/IdleGame` already holds `CatchUp`, which runs missed ticks in slices onto the live
hash, so T5 wires the wall clock, the cap and the stop around it instead of writing it again.

**Order.** T1-T5 need nothing that is not on `main` and come first, exactly as the orchestrator's note asks:
the program and its hidden window, the drawn world, the view models and bound commands, saves, time away.
T6-T8 are the screens and carry `blocked_by` for the goals they wait on; a session clears that line itself
once the goal is on `main` (workflow doc - that is not an owner question). T9 drives the finished game by
widget ID in CI, and T10 holds every timing on the owner's PC.

**Files outside src and tests that tasks will change, each with its reason due in progress.md:** the solution
filter files under `.github/` (T1, so every gate builds the new projects), `.github/workflows/ci.yml` (T9,
the driven test on three systems) and `benchmarks/baselines.jsonl` (T10, first baselines only).

**No parked questions.** goal.md hands the agents screen layout, wording, colours, slot count, autosave
interval, the time-away cap and where settings and saves live, and says every other open choice is taken on
the recommended option and logged as an "Owner review:" assumption rather than parked. Each task that makes
such a choice opens with its decision record.
