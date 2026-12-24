# Progress: m5-ui-control

## Orchestrator note (2026-12-23): start with the in-process half
On `main` already: `m5-widgets`, `m5-keyboard-text-entry`, `m5-data-binding`, `m5-charts`. Order the plan so that what
needs nothing else comes first: the tree's JSON shape with paging, then input by widget ID, then `TestMod.Presentation`'s
widget, all in process.

**Not on `main` yet.** Tasks that need one of these get `blocked_by: "waits on <goal> reaching main"` and come after; the
orchestrator clears it.
- `m4-control-screenshots`, in final review: the capture and method-registration pattern the control API methods follow.
  Its branch `goal/m4-control-screenshots` can be read with `git show`, and is not to be merged in.
- `m5-layout-files`, just started: only a task that really opens a screen from a file waits on it.
- `m5-themes-text`, being finished: it removes `WidgetLooks`, so `ReportPointer` and `WriteDrawList` take no looks
  afterwards. Keep calls to those two in one place so the change stays small.

**A disabled widget.** The owner decided on 2026-12-23 that a greyed-out button, checkbox or text field blocks the pointer
from reaching what is behind it. That change is made on its own branch, not here. By goal.md a click by ID on a disabled
widget fails and says it is disabled: decide that from the widget's state, not from what the pointer hits, so it holds
before and after that change.

**How to work here.**
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges".
- Deleting files: only what you made, by absolute path, after listing it.
