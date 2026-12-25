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

## 2026-12-25 - Planned 10 tasks

Ten rather than the usual six to eight, because the goal has seven *Done when* items and four of them each need a
slice of their own that leaves the repo green: the evidence collection (T2), the bounds and release paths (T3),
the offline CLI (T6) and the restore proof (T7) cannot be folded into one another without a task of eight or
nine criteria. The two recurring pieces are folded in as the skill asks: the 0-bytes-per-frame allocation test
sits in T4, where the idle path first exists, and the format doc sits in T1 with the bundle it describes. T10 is
only the heavy timing pass, which the orchestrator parks for a quiet window on the owner's PC.

What the plan starts from, read this session:
- `src/Economicon.Reports` (from `crash-reports`): the reports folder, the folder-name ids, the privacy filter,
  `RecentLogCopy`, `ReportOnDisk`, the manifest-written-last rule, and the twenty-report clean-up. A moment
  report reuses all of it, so an agent reads a crash and a moment the same way.
- `GameHost.TryCaptureFrame` / `TryCaptureView` (`src/Economicon.Host/GameHost.Pictures.cs`): the asynchronous
  capture, one in flight, told on the capture's own thread, naming the submitted frame and the shown tick.
- `WorldSnapshot.Of` / `WriteTo` and `SaveWriter.Write` with `SaveContents` (`src/Economicon.Persistence`): the
  tick-boundary copy and the save path, already public.
- `RecentLines` (`src/Economicon.Core`): the bounded ring the crash guard installs on `JsonLinesLog`, so
  retention needs no new logging path.
- `InputBindings.Action` / `ActionState.WasPressed` (`src/Economicon.Platform`): a press that does not repeat.
- `DevelopmentTools` and `ToolsScreen` (`src/Economicon.DevTools`, `packs/economicon.devtools`): the pattern for
  an engine pack of layout files opened over a game's own screen, taking the keyboard while it is open. The note
  box follows it instead of drawing text by hand.
- `econ report list|read` (`src/Economicon.Cli/ReportCommand*.cs`, `ReportListed`, `ReportOptions`): the command
  family to extend rather than add.

Routine choices, with the reason in one line each: the moment bundle goes in the same reports folder as a crash
report and through the same `econ report` verbs, because the goal's own requirement is that an agent finds and
reads them the same way and the folder, ids and clean-up already exist; the note box is a pack of layout files
rather than hand-drawn text, because `m5-widgets` and `m5-layout-files` landed after this goal was written and a
data mod can then restyle it.
