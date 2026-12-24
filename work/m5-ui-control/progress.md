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

## T1 (2026-12-24): every widget has an ID, and the tree answers a lookup by it

`WidgetTree.Add` takes an ID (`src/Economicon.UI/WidgetTree.Ids.cs`, `WidgetTree.cs`). A widget added with one
carries it; a second widget of the same screen added under that ID is refused with a message naming the ID and
both widgets. A widget added without one is named by its place in the tree: which child it is of each widget
down from the root, after a leading `/`, so the root is `/` and the first child of the root's second child is
`/1/0`. `IdOf` answers either; `WidgetOf(string)` answers the widget or `NoWidget`, and a given ID may not
start with `/`, so the two can never name the same widget.

A place is derived when it is asked for and never kept, so a screen that names none of its widgets costs no
strings while nobody reads it. Lookups allocate nothing either way: a given ID is a dictionary hit, and a
place is parsed over spans and walked.

**Evidence.** `GREEN in 76.1s` (build 10.7s, fast tests 61.9s, guard scan 3.6s). New tests:
`WidgetIdTests` (14 cases: the ID carried, the duplicate refused naming both widgets, the blank and the
`/`-leading ID refused, the place derived, the same place for the same screen built twice, the place unchanged
when a sibling's state changes, both kinds of lookup, six unknown IDs, and an ID freed and retaken by a
rebuild) and `WidgetIdAllocationTests` (three lookups over a 2,000-widget screen, 0 bytes each).

The tests were proved to bite: with the child-count guard in the place walk removed, the duplicate check
disabled and `IdOf` made to ignore a given ID, four of them fail
(`Add_AnIdAnotherWidgetOfTheScreenHasAlready_IsRefusedNamingTheIdAndBothWidgets`,
`IdOf_AWidgetAddedWithAnId_IsThatId`, `WidgetOf_APlaceWithNoWidgetAtIt_IsNoWidget`,
`WidgetOf_APlaceInsideAWidgetWithNoChildren_IsNoWidget`).

**What I looked at, not only the tests.** The host's test screen, printed widget by widget through a
throwaway explicit test and then deleted: `widget 0 kind engine:column id /`, `widget 1 kind engine:tabs id
tabs`, `widget 2 kind engine:row id first-tab`, `widget 3 kind engine:row id second-tab`, and the lookups
`second-tab -> 3`, `/0/1 -> 3`, `nobody -> -1`. A widget the screen named is reachable by its name and by its
place, and an unknown ID answers no widget.

**Every screen the repo builds now names its widgets.** The interface bench scenes (`WidgetPanels`' twelve
widget kinds a panel, `BindLoad`, `ChartLoad`, `LayoutLoad`, `TableLoad`, `TypingLoad`) and the host's test
screens (`GameHostTests.WidgetResponses`, `.ModWidget`, `.TypingResponses`, `.BoundCommand`, `.ClaimedInput`,
`NavigationKeyTests`). None of these clears and rebuilds its tree, so the ID strings are setup cost and no
frame pays for them.

**Note for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetTree.Add` gained its `id` parameter
and `IdOf` and `WidgetOf(string)` are new public members, which this task exists to add.

### Decision: where a widget's ID lives and what an unnamed widget is called (T1, 2026-12-24)
**Options:**
- *An ID given when the widget is added, with a place in the tree derived for one added without.* Qt does
  this: `objectName` "holds the name of this object", defaults to an empty string, and "You can find an
  object by name (and type) using `findChild()`" - an optional explicit name the object itself carries, which
  a lookup resolves. Flutter's `Key` is the same shape for identity across a rebuild: "A new widget will only
  be used to update an existing element if its key is the same as the key of the current widget", and with no
  key "Flutter matches widgets based on their `Widget.runtimeType` and position in the tree during rebuilds"
  - that is, derivation from position is the documented fallback, not the primary.
- *Derived only, from the widget's path.* Dear ImGui does this: "Unique identifiers are hashes of the label +
  of the parent scope" and "implicitly built from the hash of multiple elements that identify the 'path' to
  the UI element". Its own FAQ reports the cost: an ID collision means "Interacting with either button will
  trigger the first one", and "USING THE SAME LABEL+ID IS THE MOST COMMON USER MISTAKE!". It also notes why
  an explicit ID matters: "Using the same ID ensures that associated state, e.g. whether the widget is
  focused, won't be lost when the label changes."
- *A name held outside the tree, in a table a screen keeps beside it.* No published API found that does this;
  every one opened keeps the name on the object or derives it from the tree.
**Sources:** https://doc.qt.io/qt-6/qobject.html#objectName-prop,
https://api.flutter.dev/flutter/foundation/Key-class.html,
https://api.flutter.dev/flutter/widgets/Widget/key.html,
https://github.com/ocornut/imgui/blob/master/docs/FAQ.md. Measured here on the owner's PC with a throwaway
explicit test over a screen of 2,000 row widgets, four children a container (since deleted): no IDs at all
627,440 bytes; every widget named by the screen 842,968 bytes, so naming costs 215,528 bytes once, about 108
bytes a widget, for the ID slot, its lookup-table entry and the doubling of each; rebuilding that named screen
136 bytes, all of it the measurement's own delegate, because `Clear` keeps the arrays and the table's
capacity; deriving the place of all 2,000 widgets once 301,072 bytes, about 150 bytes a widget, paid only when
something reads the tree.
**Chosen:** the ID in the tree, given when the widget is added, with the place derived on demand for a widget
added without one. It is what a layout file will set (one field, filled through the same call the engine's own
screens use, so a mod's widget is named by the same path - goal.md *Moddability*); it is what a rebuilt screen
keeps, because the ID is the screen's own word and not a position that moves when a sibling is added (ImGui's
collision and Flutter's keyless matching are both about that); and the bytes are affordable, 216 KB once for a
2,000-widget screen and nothing per rebuild, against 301 KB each time anything reads a screen that names
nothing. A name held outside the tree was rejected: the control API would have to be handed the table beside
the tree, and a mod's widget would be nameless unless the mod kept a table of its own. Derivation alone was
rejected because an index path breaks the moment a screen gains a widget above the one a script clicks.
