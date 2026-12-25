# Progress: report a moment

## 2026-12-25 - Orchestrator: what has landed since this goal was written
The goal dates from 2026-12-21. Everything under *Dependencies* is on `main`, and so is much it did not expect; reuse it.
- **The note box:** `m5-widgets`, `m5-keyboard-focus` and `m5-layout-files` give a real text field with the system's text input,
  focus and composition, and screens written in layout files. Do not build a note entry of its own out of raw text drawing.
- **Recent logs and bundles:** `crash-reports` already keeps a bounded ring of recent lines (`RecentLines`), a crash guard and a
  report folder. Share its parts where they fit; a crash report and a player's report should read alike to an agent.
- **Saves during play:** `m7-idle-game` (in review, not on `main`) writes saves on a thread of its own from a tick boundary's copy.
- **The developer tools** (`m5-devtools-console`) are on `main`; `m5-mod-dev-mode` is in progress.
- **Questions:** the owner answers none before the work: use F12 and a plain box, and log each choice as "Owner review:".
- Heavy timing on the owner's PC waits for a quiet window the orchestrator arranges: put it in the last task, blocked with that reason.
- Keep scratch scripts in a folder named after this goal, never at a shared name directly under `/tmp`.
