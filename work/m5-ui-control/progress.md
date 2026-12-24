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

## Planned 9 tasks (planning, 2026-12-23)
Read goal.md, the epic's goal.md, design section 9, `Economicon.UI`'s tree and widget types, the control API
(`ControlConnection`, `ControlMethod`, `ServedWorld.Methods.cs`, `ServedWorld.Queries.cs`), the host's injected
input, and `m4-control-screenshots`' `src/DrivenHost/HostControl.cs` on its branch for the method-registration
pattern.

**Why nine and not eight.** The goal carries four delivery surfaces the *Done when* items name separately (the
in-process API, the windowed host with `--control`, `econ serve` with no graphics, and CI on three systems),
plus the held-timings task goal.md requires to be last and blocked. The reading half splits into the copy and
its JSON (T2) and the per-kind state fields (T3) because the second needs a decision of its own about how a
kind, a mod's included, declares what it reports; the input half splits into click/focus/type (T4) and
scroll/sort/row paging (T5) because the four failure cases belong with the first and the table's row paging
with the second.

**What the plan found in the repo, which shaped it.**
- Widgets have no string ID today: `WidgetTree.Add` takes a kind, a layout and a state object, and anything
  that remembers a widget uses `WidgetHandle` (index plus serial). Reading the tree and driving it by ID both
  need an ID first, so T1 adds one before anything else. `m5-layout-files` (not on `main`) owns "every widget
  in a layout has an ID unique in its screen" and will set the same field; see questions.md A1.
- Bindings live in `BoundValues<TView>` keyed by the widget's state object, not by a tree index, so reporting
  a widget's binding means asking the bound values what they bound - an acceptance criterion of T3 rather
  than an assumption.
- `Economicon.Cli` already references `Economicon.UI` (the presentation bench suite), and
  `Economicon.Cli.WithoutSdl.Tests` already runs econ's work with SDL made unloadable, which is where T8's
  "no graphics needed" proof goes.
- `tests/Economicon.Host.Tests/WidgetScreen.cs` is a running host with a screen of widgets in front of it and
  injected input; it is the test screen the goal's *Performance* row asks for until `m5-sample-screen` exists.
- T7 and T8 are blocked on `m4-control-screenshots` reaching `main` (its `ControlServer`, `HostControl` and
  the `--control` command line), as the orchestrator note directs. T9 is blocked on a quiet window.

**Risk, planned early.** "Reading a tree while the frame changes it" is answered in T2 (a copy taken at a
defined point of the frame, from which the JSON is written) and proved in T6 (a whole answer from another
thread over a seeded run while the loop clears and rebuilds the screen). No spike of its own: the copy is the
first thing T2 builds, so the risk is settled in the task that uses the answer.
