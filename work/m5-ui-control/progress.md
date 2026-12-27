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

## T2 (2026-12-24): a screen copied at one point of the frame, written as bounded JSON

`ScreenCopy.Take(tree, frame, from, limit)` copies a screen into buffers it keeps
(`src/Economicon.UI/ScreenCopy.cs`, `CopiedWidget.cs`): each widget's ID, kind ID, text, logical and pixel
boxes, parent, the run its children are, and whether it is shown, disabled and focused. Nothing in the copy
points back at a widget - the three runs of text are copied into one character buffer the copy owns - so the
frame may clear and rebuild the screen while the copy is written out. `ScreenCopyJson.Write` writes it as one
object per widget inside a page carrying `frame`, `total`, `from`, `limit` and `next`.

Three new calls answer for any kind, a mod's included: `WidgetTree.TextOf` and `WidgetTree.IsEnabled`
(`WidgetTree.Reading.cs`), each asking the kind through a new `WidgetType.TextOf`/`IsEnabled` that a kind
which says nothing or cannot be turned off leaves alone, and `WidgetTree.IsShown`, which was already there as
a private walk for the focus order. `WidgetTree.ParentOf` is new too. The ID is written straight into the
copy's buffer (`WidgetTree.TheIdLengthOf` and `WriteTheIdOf`, `WidgetTree.Ids.cs`), which also removed the
`StringBuilder` `IdOf` used to derive a place with.

**Evidence.** `GREEN in 190.1s` (build 19.6s, fast tests 163.2s, guard scan 7.0s; the run before it was red on
`TextLoadRefillTests.RunTick_WithGlyphsItsAtlasCannotHold_StillDrawsTheOnesItHas`, a rendering test that
passes on its own and touches nothing this task changed - the PC was 63% busy with the owner's game). New
tests: `ScreenCopyTests` (10: every widget in the tree's order, a derived place, kind IDs, text, both boxes,
parent and the children's run, disabled, hidden inside an unchosen tab, the focused widget, and a refused copy
holding no half screen), `ScreenCopyPagingTests` (9: the default limit with `next`, the last page with none,
a starting widget, a start past the screen, three limits outside the range refused with it, a widget past the
page refused, and a child run that reaches past the page), `ScreenCopyJsonTests` (3: the golden shape, a
golden page, and the same bytes after the screen changed) and `ScreenCopyAllocationTests` (2: 0 bytes over 200
copies of a 200-widget screen, named and unnamed).

The tests were proved to bite, each break reverted after: dropping a widget's text failed 3; letting the copy
hold every widget instead of the limit failed 4; ignoring a given ID so every widget is named by its place
failed 12; keeping the tree and reading it when the copy is written failed exactly
`Write_AfterTheScreenChanged_IsTheSameBytesAsBeforeItChanged`; and building each ID as a string failed both
allocation tests.

**What I looked at, not only the tests.** The interface bench's own 2,000-widget screen (`WidgetPanels`, the
twelve widget kinds a panel), laid out at 2,560 by 1,440 at three pixels to two units, copied and written
through a throwaway explicit test and then deleted: `total 2000 from 0 limit 200 next 200`, 52,285 bytes a
page; the root `id=/ kind=engine:column n=208 box={"x":0,"y":0,"width":1706,"height":960}
px={"x":0,"y":0,"width":2559,"height":1440}`; widgets the bench names itself, such as `20 id=tip-9
kind=engine:tooltip text=tip 9`; the last page `from 1900 count 100 next` (none); and the 1,900th widget found
again by the ID the copy gives it. So a real screen of the size the goal's budget names reads in ten pages of
about 51 KB, pixel boxes are not logical boxes, and an ID round-trips.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `ScreenCopy`, `ScreenCopyJson` and the four
new `WidgetTree` members plus two new `WidgetType` virtuals, which this task exists to add.
`tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt` and `ScreenCopyPageJson.verified.txt`: new golden
files recording the JSON shape this task defines.

**Follow-ups.** `WidgetTree.cs` reached the 400-line limit, so `TextOf` and `IsEnabled` went into
`WidgetTree.Reading.cs`; the file is at 398 and the next member added to it needs another split.
`ScreenCopyJson.Write` allocates its `Utf8JsonWriter` per call - T6 asks what one answer costs and is where
that is measured and, if it matters, pooled.

### Decision: where in the frame the screen is copied and what the copy holds (T2, 2026-12-24)
**Question:** Does an agent read the screen from a copy taken at a defined point of the frame, from the live
tree under a lock against the frame, or from JSON written on the frame thread itself?
**Options:**
- *A detached copy, taken at one point and answering from itself.* What the Chrome DevTools Protocol does for
  a page: the `DOMSnapshot` domain "facilitates obtaining document snapshots with DOM, layout, and style
  information", and `captureSnapshot` "Returns a document snapshot, including the full DOM tree of the root
  node (including iframes," with "Shadow DOM in the returned DOM tree is flattened." The returned nodes are
  linked by index - `parentIndex` is "Parent node index." - and every string is an index into a "Shared string
  table that all string properties refer to with indexes." Rectangles come with it on request:
  `includeDOMRects` is "Whether to include DOM rectangles (offsetRects, clientRects, scrollRects) into the
  snapshot", and `bounds` is "The absolute position bounding box."
- *Live handles into the tree, read when the answer is written.* The other half of the same protocol: the DOM
  domain hands out ids, where "Each DOM Node is represented with its mirror object that has an `id`", and
  those ids do not outlive a rebuild - its `documentUpdated` event is "Fired when `Document` has been totally
  updated. Node ids are no longer valid." Android's UI automation reports the same shape of cost from the
  other side: its release notes record "Reduced flakiness from accessibility node staleness on certain UIs by
  periodically invalidating the accessibility cache" (2.4.0-alpha01), "Fixed `StaleObjectException`s
  occasionally being thrown while querying or waiting for objects" (2.3.0-alpha02) and "Fixed a possible NPE
  from null nodes in `UiDevice#dumpWindowHierarchy`" (2.3.0-alpha04) - three separate fixes for reading a tree
  that moved under the reader.
- *Write the JSON on the frame thread.* No source needed against it: this goal's own *Done when* says
  serialization runs off the frame thread and that a frame costs 0 bytes when nobody asks, and the frame
  budget is 13.9 ms, against the 52,285 bytes one page of the bench screen writes.
**Sources:** https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/json/browser_protocol.json
(the DOMSnapshot and DOM domains), https://developer.android.com/jetpack/androidx/releases/test-uiautomator,
https://developer.android.com/reference/androidx/test/uiautomator/UiDevice (where `dumpWindowHierarchy`
"Dumps every window's layout hierarchy to an `java.io.OutputStream` in XML format"). Measured here on the
owner's PC: 200 copies of a 200-widget screen allocate 0 bytes once warm, named or unnamed
(`ScreenCopyAllocationTests`); one page of the 2,000-widget bench screen is 52,285 bytes of JSON.
**Chosen:** the detached copy. The copy is taken at the end of the frame's layout, when every widget's box and
clip are this frame's and nothing has been rebuilt yet, which is the only point at which a whole screen is
consistent; `Take` refuses a tree with no pixels, so it cannot be taken before a layout. It holds the three
runs of text as a start and a length in one character buffer it owns, as the protocol's shared string table
does, because a field's text is a span over a buffer the player types into: holding the reference would answer
the text the screen has now and not the text it had at the frame. That is what
`Write_AfterTheScreenChanged_IsTheSameBytesAsBeforeItChanged` proves, and what the fourth break above showed a
copy keeping the tree gets wrong. Live handles were rejected on the evidence above: the engine's widget index
is exactly the id that stops meaning anything after a rebuild (`WidgetTree.Clear` hands the indexes out
again), so an agent reading through one would see the staleness those three fixes are about. Writing on the
frame thread was rejected by the goal's own budget.
**To change it later:** `ScreenCopy` and its JSON writer, and the point in the host's frame that T6 and T7
call `Take` from.

### Decision: the JSON field names and the paging form (T2, 2026-12-24)
**Question:** What are the fields of the screen's JSON called, and how does a caller page a screen that does
not fit one answer?
**Options:**
- *The engine's own bounded-answer shape: `total`, `from`, `limit`, `next`, with the page's rows beside them.*
  Already what every other bounded answer here carries: `src/Economicon.Cli/DiffReportJson.cs:28-38` writes
  `total`, `from`, the array, then `next` or null, and `tests/Economicon.Cli.Tests/DiffJson.verified.txt`
  records it as `{"total":1,"from":0,"differences":[...],"next":null}`; `src/Economicon.Cli/AnswerText.cs:22`
  reads `total` and `from` back out, so the text form of any page comes from the same two fields.
  `ServedWorld.Queries.cs:175` refuses a limit outside its range with "a limit of {limit} is outside the 1 to
  {LargestLimit} this host answers at once."
- *An opaque page token, as Google's API guidance prescribes.* AIP-158 requires "A page token, received from a
  previous `ListBooks` call." which callers "Provide this to retrieve the subsequent page", insists tokens
  "**must** be opaque (but URL-safe) strings, and **must not** be user-parseable" "because if users are able
  to deconstruct these, _they will do so_", and makes the total optional: a response "**may** provide an
  `int32 total_size` field". It also allows the plain form this engine uses - "The request definition for a
  paginated operation **may** define an `int32 skip` field to allow the user to skip results." - and says an
  oversized page size "**should** coerce down to the maximum permitted page size" rather than be refused.
- *A nested tree, each widget object holding its children as objects.* Reads most like the screen, but a page
  of it has no clean boundary: a page starting inside a subtree would have to cut a parent's `children` array
  and say so. JSON:API, asked the same question, declines to pick: "JSON API is agnostic about the pagination
  strategy used by a server," naming `page[number]`/`page[size]` and `page[cursor]` only as examples.
**Sources:** https://google.aip.dev/158, https://jsonapi.org/format/#fetching-pagination, and this repo's own
`src/Economicon.Cli/DiffReportJson.cs`, `AnswerText.cs`, `ServedWorld.Queries.cs` and
`tests/Economicon.Cli.Tests/DiffJson.verified.txt`.
**Chosen:** the engine's own shape, flat. The answer is `frame`, `total`, `from`, `limit`, `widgets`, `next`,
and each widget is `widget`, `id`, `kind`, `text`, `parent`, `firstChild`, `childCount`, `bounds`,
`pixelBounds`, `shown`, `disabled`, `focused`. A widget's children are the run of `childCount` widgets from
`firstChild`, not a list of their numbers, because a list is the one field whose size grows with the screen: a
page holding only the bench screen's root would otherwise carry 208 numbers, and a flat screen of 2,000 would
carry 1,999, which is the bounded-output rule broken from inside a bounded answer. An opaque token was
rejected: an agent reads these pages by hand while it debugs, the reason AIP-158 gives for opacity - callers
deconstructing the token - is the behaviour wanted here, and a widget number is already the engine's own
stable word for a place in the order. `kind` carries the registered `pack:name` and not the run's dense
integer, so a mod's kind means the same thing outside the run. Against AIP-158 on one point, deliberately: a
limit outside 1 to 2,000 is refused with the range rather than clamped, as `ServedWorld.Queries.cs:175`
already does, so that an agent that asked for 5,000 learns it rather than silently getting 2,000. `2,000` is
the largest because it is the size of the largest screen the repo builds, so any of them reads in one answer.
**To change it later:** `ScreenCopyJson`, the two golden files, and every script written against the shape.

## T3 (2026-12-24): each widget kind reports the state the tree answers, a mod's kind included

A kind now writes its own state into the copy of a screen: `WidgetType.WriteState(tree, widget, state)`
(`src/Economicon.UI/WidgetType.cs`), a virtual a kind with nothing of its own leaves alone, given a
`ReportedState` the copy owns and reuses (`ReportedState.cs`) with three `Write` calls - a run of text, a
whole number, a truth. `ScreenCopy.Take` asks every widget's kind for its fields and keeps them as
`CopiedField` (`CopiedField.cs`): the name and any text as a start and a length in the one character buffer
the copy already held for IDs, kinds and text, and no reference of its own, so the fields array is swept the
same way the widgets array is. A reader takes them back as `ScreenCopy.FieldCountOf` and
`ScreenCopy.FieldOf`, which answers a `ReportedField` (`ReportedField.cs`, `ReportedFieldKind.cs`) borrowing
the copy's buffer. `ScreenCopyJson` writes them as a `state` object inside each widget, empty for a kind that
reports none, so a reader finds `state` on every widget and needs no test for it.
`WidgetTree.WriteTheStateOf` (`WidgetTree.Reading.cs`) is the one call that dispatches, as `TextOf` and
`IsEnabled` already do, so a mod's kind is asked by the same path.

What each engine kind reports: a button `pressed` and, bound, the `command` it submits; a checkbox `checked`
and, bound, the `bound` property; a text widget the `bound` property and nothing when nothing bound it; a text
field and a number field `caret`, `selectionFrom` and `selectionTo`; a list and a table `selectedRow` and
`rowCount`; tabs `chosen` and `tabCount`; a line chart `series` and `points`; a bar chart `bars`. A kind's one
run of text stays the top-level `text` field rather than being reported twice: a button's label, a field's
text and a tooltip's note are already `WidgetType.TextOf`, which is the kind's own answer, so the acceptance's
"its label" and "its text" are met there. Containers (`engine:row`, `engine:column`, `engine:scroll`, which the
tree lays out itself and no kind serves) and `engine:tooltip` report no fields.

A binding is carried by the widget's own state, not by a second table on the tree: `BoundValues.Shows` sets
`TextWidget.BoundTo` and `CheckboxWidget.BoundTo`, and `Gives` sets `ButtonWidget.Submits`, each at bind time,
and the kind reports it. A command bound to a kind that is not a button is left alone rather than refused
(`WidgetTree.StateIfItHolds<T>`, new and internal): binding is not what decides which kinds a click reaches,
and refusing would have narrowed `Gives` to buttons.

`ScreenCopy.MostFieldsAKindReports` is 16, the boundary on a kind whose inputs cannot be listed because a mod
writes it: a kind reporting per row or per point is refused by its own kind ID, and the copy then holds nothing
rather than half a screen (the `Count = 0` the refused-copy rule already set).

The mod's own kind reports through the public API alone: `WarmthBarType.WriteState` writes `warmth` and
`warmest` (`testmods/TestMod.Presentation/WarmthBarType.cs`, with `WarmthBar.Warmest` made public for it).
No engine file names the mod - `grep -i "warmth\|testmod\|warmest" src/` finds only the view-model
attribute's doc example and an unrelated climate constant, both there before this task.

**Evidence.** `GREEN in 124.3s` (build 24.7s, fast tests 93.7s, guard scan 5.9s; the PC was 50% busy with the
owner's game. The run before it was red on
`ControlServerTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole`, a socket race that
passes on its own and touches nothing this task changed). New tests: `ReportedStateTests` (16: each engine kind's fields, a pressed button, a
container and an unbound label reporting none, the three bindings, a command bound to a checkbox reporting
none, and a kind past the field boundary refused by its kind ID with the copy holding nothing),
`ScreenCopyJsonTests.Write_AWidgetWhoseKindReportsNothing_CarriesAnEmptyStateObjectAndNoFields`,
`ScreenCopyAllocationTests.Take_AScreenOfEveryKindThatReportsState_AllocatesNothing` (0 bytes over 200 copies,
with every widget's fields read back so a copy reporting none could not pass), and two in
`WarmthBarTests` for the mod's kind.

The tests were proved to bite, each break reverted after: dropping `state.Write("pressed", ...)` from
`ButtonType` failed 3 state tests and the golden; holding a field's text as a span over the widget instead of
copying it into the copy's buffer failed the three binding tests and both goldens; building a string per field
name failed all three allocation tests (136,000 bytes on the stateful screen, 1,584,000 on the 200-button
one); and making the field boundary never fire failed exactly
`Take_AKindReportingMoreFieldsThanOneWidgetCarries_IsRefusedByTheIdOfThatKind`.

**What I looked at, not only the tests.** A 1,993-widget screen of 166 panels, one widget of every stateful
kind a panel, bound to a view model, laid out at 2,560 by 1,440 at three pixels to two units, copied and
printed through a throwaway explicit test since deleted. Every kind reported what it should:
`engine:button warm-0 -> pressed=false command=warm`, `engine:checkbox freezing-0 -> checked=false
bound=Freezing`, `engine:text place-0 -> bound=Place`, `engine:text-field field-0 -> caret=5 selectionFrom=5
selectionTo=5`, `engine:table table-0 -> selectedRow=1 rowCount=2`, `engine:list list-0 -> selectedRow=-1
rowCount=2`, `engine:tabs tabs-0 -> chosen=1 tabCount=2`, `engine:line-chart line-0 -> series=1 points=2`,
`engine:bar-chart bars-0 -> bars=2`, and `engine:column` and `engine:row` `(no fields)`. 2,822 fields over the
screen; one default page of 200 widgets is 54,120 bytes against T2's 52,285 before state, so the state costs
about 9 bytes a widget; the whole screen in one answer is 576,075 bytes, which is the number T6 weighs when it
measures what one answer costs.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `ReportedState`, `ReportedField`,
`ReportedFieldKind`, `WidgetType.WriteState`, `ScreenCopy.FieldCountOf`, `FieldOf` and
`MostFieldsAKindReports`, and the three binding properties, which this task exists to add.
`testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: `WarmthBar.Warmest`, which the mod's kind reports.
`tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt` and `ScreenCopyPageJson.verified.txt`: each widget
gained its `state` object, which is the change this task makes to the shape; the golden screen also binds one
label and one button now, so the goldens record a bound widget as well as an unbound one.

**Follow-ups.** A number field does not report why its text was refused (`NumberFieldWidget.Refusal`): an agent
driving one by ID in T4 sees the text it typed and not that the field turned the value down. A scroll
container reports no scroll offset, because the three containers have no `WidgetType` at all - T5 scrolls by
ID and is where that is decided. A table reports no `sortedColumn` or `sortedDirection`; T5 sorts by ID.
`ScreenCopy` keeps `_reportingKind` and `_reportingFieldAt` as fields read only inside one `Take`, which is
the one wart in the copy: a kind that stashed its `ReportedState` and wrote after the copy ended would append
to a buffer nothing points at.

### Decision: how a widget kind declares the state the tree reports (T3, 2026-12-24)
**Question:** Does a kind declare its state fields by a method that writes them into the copy, by an attribute
on its members read by reflection, or does the tree carry one fixed set of fields for every kind?
**Options:**
- *A method on the kind, writing into a builder the reader owns.* What Flutter does for its inspector:
  `void debugFillProperties(DiagnosticPropertiesBuilder properties)`, documented as "Add additional properties
  associated with the node." and given a builder that is a "Builder to accumulate properties and configuration
  used to assemble a DiagnosticsNode from a Diagnosticable object.", whose `add` is "Add a property to the list
  of properties." Subclasses extend what their base reported - "Always add properties from the base class
  first." - and the docs warn "Do not add values that have lifetime shorter than the object.", which is the
  same hazard a copy taken at one frame has. No reflection, so nothing to annotate for AOT; the cost is one
  virtual call a widget a copy.
- *An attribute on each kind's members, read by reflection.* Against this project's own
  `<IsAotCompatible>true</IsAotCompatible>` on every assembly (`quality/Economicon.props:14`, design principle
  8). The Native AOT page lists "Requires trimming, which has limitations." and "Not all the runtime libraries
  are fully annotated to be Native AOT compatible.", and the trimming page classes reflection in three bands:
  "Code with requirements: Annotated with DynamicallyAccessedMembersAttribute. Reflection is used, but types are
  known at compile time." and "Code incompatible with trimming: Marked with RequiresUnreferencedCodeAttribute.
  The code fundamentally can't be made analyzable (for example, dynamic assembly loading or complex reflection
  patterns).", with the plain advice "The best solution is to avoid reflection entirely when possible." A mod's
  kind arrives in an assembly loaded at runtime, which is the second band, and reading members per widget per
  frame would also box every value and allocate the member list.
- *One fixed set of fields on the tree, the same for every kind.* What Android's UI tree does: `UiObject2`
  offers `getClassName()` "Returns the class name of this object's underlying `View`.", `getText()` "Returns
  this object's text content.", `isChecked()` "Returns `true` if this object is checked.", `isEnabled()`
  "Returns `true` if this object is enabled." and `isSelected()` "Returns `true` if this object is selected."
  and nothing per widget class; `AccessibilityNodeInfo` adds the same fixed accessors plus escape hatches -
  `getExtras()` "Gets an optional bundle with extra data.", `getCollectionItemInfo()` "Gets the collection item
  info if the node is a collection item." and `RangeInfo`, "Information about a node's range of values." Its own
  class description concedes the limit it works around: "In other words, a custom view is free to report itself
  as a tree of accessibility node info." A fixed set would make a mod's kind report through a bag the engine
  defined, which is the moddability rule's "closed sets of content" and the reason the goal asks for the
  opposite.
**Sources:** https://api.flutter.dev/flutter/foundation/Diagnosticable/debugFillProperties.html,
https://api.flutter.dev/flutter/foundation/DiagnosticPropertiesBuilder-class.html,
https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/,
https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/fixing-warnings,
https://developer.android.com/reference/androidx/test/uiautomator/UiObject2,
https://developer.android.com/reference/android/view/accessibility/AccessibilityNodeInfo, and this repo's
`quality/Economicon.props`. Measured here on the owner's PC: 200 copies of a 200-widget screen and of a screen
of every stateful kind allocate 0 bytes once warm (`ScreenCopyAllocationTests`); the 1,993-widget screen above
reports 2,822 fields and adds about 9 bytes a widget to the JSON.
**Chosen:** the method on the kind. It is the only one of the three that costs nothing per copy - the kind
writes constants of its own and runs of state it already holds, and the three allocation tests hold it to
that - and the only one a mod reaches the same way the engine does, which is what `WarmthBarType.WriteState`
proves. Reflection was rejected on the repo's own AOT setting and on the allocation rule, not only on the
documentation: a mod's assembly is exactly the case the trimming page calls fundamentally unanalyzable. A
fixed field set was rejected because it closes the set: Android's own extras bundle and its typed info objects
are what a closed set turns into once a widget has state nobody foresaw. The one thing the chosen option gives
up is that a kind can report whatever it likes, which is why the fields are bounded at
`ScreenCopy.MostFieldsAKindReports` and a kind past it is refused by name.
**To change it later:** `WidgetType.WriteState`, `ReportedState`, `ReportedField` and the `state` object of the
JSON, every kind's override, and the two golden files.

## 2026-12-24, T4: click, move focus and type by widget ID

**What changed.** `WidgetTree.Click(id, looks, atMilliseconds)`, `Focus(id)` and `TypeInto(id, text)`
(`src/Economicon.UI/WidgetTree.Driving.cs`) drive a screen by the IDs T1 gave its widgets, and
`InputRefusal` says why an input did not reach a widget. Nothing calls a widget's handler behind the screen's
back: a click builds one `PointerFrame` and hands it to `ReportPointer`, so hit testing runs, the press takes
the focus as a real press does, and the kind's own `Clicked` answers; typing gives the widget the keyboard
first, as a press would, and then goes through `Type`, the path a typed key takes.

A click goes to the middle of **what is visible of** the widget - its pixel box cut down by the clip of every
scroll container above it - and the click lands only when hit testing at that point answers that widget, which
is how a covered widget is found. Nothing is scrolled into view first (T5 scrolls by ID): a scroll offset only
moves content at the next layout, so a widget clipped away would be driven at a point it is not at yet.

The refusals, in the order they are asked: `NoSuchWidget`, `Hidden` (the tab it sits under is not chosen),
`Disabled`, `TakesNoPointer` (a label), `Covered`. Whether a widget is turned off is read from the widget's
own state (`IsEnabled`) before anything is hit tested, because a disabled button takes no pointer and hit
testing would otherwise report it as covered and say nothing about why - the acceptance's own point. The
keyboard asks the same first three and then `TakesNoFocus`, and `TypeInto` adds `TakesNoKeyboard` for a widget
that takes the focus but reads no text (a button, a list), asked *before* the focus moves so a widget that
cannot be typed into does not take the keyboard off the one being typed in. `InputRefusal.None` from `Click`
means the click landed on that widget, which is what a host needs to read the command a click on it gives
(`ButtonWidget.Submits`): a button has no other answer to a click than the widget the report names.

**Evidence.** `GREEN in 255.1s` (build, fast tests, guard scan; the PC was busy with the owner's game).
New tests: `DrivingByIdTests` (18: a button pressed in the next tree, a checkbox turned on, a widget named by
its place, the click point at the middle of the visible part of a list in a scroll container, and each
refusal for each of the three calls), `DrivingByIdAllocationTests` (4: click, focus, type and a refused click
on a 1,000-widget screen at 2560 by 2560, 0 bytes over 200 inputs after 20 warm-up ones), and
`WarmthBarTests.Click_TheModsOwnWidgetByItsId_WarmsItToTheMiddleOfItsTrack` for the mod's own kind.

The tests were proved to bite, each break reverted after: taking the whole box instead of its visible part
failed the list test; dropping `IsEnabled` failed both disabled tests; dropping `IsShown` failed the hidden
tests (pointer and keyboard separately); dropping the hit test failed the covered test; pressing and
releasing in two frames instead of one failed the button's `pressed=true`; not focusing before typing failed
the typing test; dropping `TakesPointer` and `TakesTheKeyboard` failed the label and the button tests; and
putting the pointer at the left edge instead of the middle failed the mod's bar.

**What I looked at, not only the tests.** A five-widget screen at 2560 by 1440 (a button, a checkbox, a
field, a label and a disabled button) driven by ID and printed as the tree's JSON through a throwaway
explicit test since deleted. Before: every widget `pressed=false`, `checked=false`, the field empty with
`caret=0`. The nine inputs answered `click save -> None`, `click pause -> None`, `type name -> None`,
`click title -> TakesNoPointer`, `click stop -> Disabled`, `click ghost -> NoSuchWidget`,
`focus title -> TakesNoFocus`, `type save -> TakesNoKeyboard`, `click /1 -> None` (a place ID, which is the
checkbox and turned it back off). After: the field reads `text="Anna"` with `caret=4`, and the checkbox holds
the focus the click gave it. A button reads `pressed=true` only in the tree taken right after its own click,
which is what the next pointer report clears - the acceptance's "the next frame's tree", and the reason the
test takes the copy before anything else is driven.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `InputRefusal` and its members, and
`WidgetTree.Click`, `Focus(string)` and `TypeInto`, which this task exists to add.

**Follow-ups.** A widget clipped out of sight is refused rather than scrolled to first, which both WebDriver
and Playwright do; T5 adds scrolling by ID and is where an agent gets the second call it needs. `TypeInto`
answers `None` when the kind takes the text and declines it (a field at its longest, a number field that
refuses the value), so an agent reads the next tree to see what the field kept; `NumberFieldWidget.Refusal`
is still not reported in the tree (noted in T3 as well). The hit test the cover check costs is not counted in
`HitTests`, because `ReportPointer` starts that count after it.

### Decision: where in a widget a click by ID is put, and how typed text reaches it (T4, 2026-12-24)
**Question:** Which point of a widget does a click by ID press, how is a covered widget told apart from one
that is merely behind something, and does typing by ID hit test or focus first?
**Options:**
- *The middle of what is visible of the widget, with hit testing at that point deciding whether the click
  lands; typing focuses first and hit tests nothing.* What all three systems that drive a UI by name do.
  W3C WebDriver defines an element's "in-view center point" as the floored midpoint of the rectangle that is
  "the intersection between the element's" own rectangle and the viewport (section 12.1 Interactability), and
  Element Click (12.5.1) "scrolls into view the element if it is not already pointer-interactable, and clicks
  its in-view center point", returning "element click intercepted" when "element's container is obscured by
  another element". It defines obscured against hit testing: a pointer-interactable element is "the first
  element, defined by the paint order found at the center point". Element Send Keys (12.5.3) does no such
  check: step 7.7 is "If element is not the active element run the focusing steps for the element." Playwright
  runs "Receives Events" for `click` only - "Element is considered receiving pointer events when it is the hit
  target of the pointer event at the action point", and "when clicking at the point (10;10), Playwright checks
  whether some other element (usually an overlay) will instead capture the click at (10;10)" - while `fill`
  checks only Visible, Enabled, Editable and Not Inert, no hit target at all. UI Automator's `UiObject2.click()`
  "Clicks on this object's center", with `getVisibleCenter()` "Returns a point in the center of this object's
  visible bounds".
- *A point inside the widget's own box, without hit testing.* Cheaper by one tree walk and simpler, but it
  cannot tell a covered widget from a reachable one at all, which is a *Done when* item of this goal and the
  thing the approach section rejected calling a handler directly for.
- *Scrolling the widget into view before clicking, as WebDriver and Playwright both do.* Ruled out here, not
  on the evidence but on this engine: `ScrollTo` only sets an offset and the next **layout** moves the
  content, and a screen is laid out by its host once a frame, so a click that scrolled first would press a
  point the widget has not moved to yet. T5 gives an agent scrolling by ID as a call of its own.
**Sources:** https://www.w3.org/TR/webdriver2/ (sections 12.1, 12.5.1 and 12.5.3, read this session),
https://playwright.dev/docs/actionability, and
https://developer.android.com/reference/androidx/test/uiautomator/UiObject2. Measured here: 0 bytes over 200
clicks, focus moves and typed characters on a 1,000-widget screen (`DrivingByIdAllocationTests`).
**Chosen:** the first. The middle of the visible part is what a player's pointer would reach and what all
three systems agree on; hit testing at that point is the only way this engine can tell "covered" from
"reachable", since the whole point of injecting a pointer frame is that hit testing and focus run. Typing
follows the same two sources in not hit testing: a field under a tooltip is still typed into, as it is for a
player whose keyboard does not care what the mouse is over.
**To change it later:** `WhyThePointerCannotReach`, the `Covered` and `TakesNoPointer` members of
`InputRefusal`, and the click-point tests of `DrivingByIdTests` and `WarmthBarTests`.

### Decision: one frame or two for a click by ID (T4, 2026-12-24)
**Question:** Does a click by ID report a press frame and then a release frame, as a mouse does across two
frames, or one frame in which the button goes down and comes up?
**Options:** Two frames is what a real mouse leaves, but `ReportPointer` clears the press at the start of
every report, so the tree an agent reads after the release shows `pressed=false` and nothing of the click is
left to see. One frame is already a click the engine documents - "a press and its release inside one frame are
one click too, and that widget still reads as pressed so the frame drawn next shows it"
(`WidgetTree.Pointer.cs`) - and it leaves exactly what the acceptance asks for: the next tree shows the button
pressed and the click has fired.
**Sources:** the engine's own `ReportPointer` and the experiment above - with two frames the button's
`pressed` reads false in the next tree, which is the test `Click_AButtonById_LeavesItPressedInTheNextTree`
catching it.
**Chosen:** one frame, which is cheap to reverse: it is the one `PointerFrame` built in `Click`.

## 2026-12-24, T5: scroll and sort by widget ID, and a widget's rows in the tree

**What changed.** `WidgetTree.ScrollBy(id, notches, looks, atMilliseconds)` and
`SortBy(id, column, looks, atMilliseconds)` (`src/Economicon.UI/WidgetTree.Driving.cs`) drive a screen's
scrolling and sorting by the IDs T1 gave its widgets, through the same pointer path T4 clicks by. `ScrollBy`
builds one `PointerFrame` carrying the notches at the middle of what is visible of the widget, so
`TurnTheWheel` routes them the way a player's wheel is routed: the innermost thing at or above the point that
can still move takes them. `SortBy` finds the column's header box from the widget's own kind and clicks its
middle, so `TableWidget.ClickedAt` sorts and a second call on the same column turns the order round - nothing
calls `SortBy(column, direction)` behind the screen's back.

Two refusals were added: `TakesNoWheel`, when nothing from the widget upwards scrolls at all, and
`TakesNoSort`, when the widget shows no column header to press (a list, or a table built without a header
strip). A column number the widget does not show throws `ArgumentOutOfRangeException` naming the ID and how
many sortable columns it has. `ScrollBy` asks `NoSuchWidget`, `Hidden`, `TakesNoWheel`, then `Covered`; it
asks neither `Disabled` nor `TakesNoPointer`, because a real wheel reaches a label and a disabled button
alike and scrolls the page around them. "Covered" for the wheel means the point is over something outside the
widget's subtree: the notches go up from whatever is drawn there, so a container whose own content sits under
the point is reached through it.

Three new calls on `WidgetType`, each overridden by the engine's table and list and reachable by a mod's own
kind: `Scrolls` (whether the kind scrolls at all, which `TakeTheWheel` cannot answer without turning the
wheel), `SortableColumns` and `HeaderOfColumn` (where the header to press is), and `RowsOf`, which answers a
`WidgetRows`: the row source, the order the widget shows its rows in, and the run of that order the last
layout laid out.

A copy of a screen now carries that page of rows per widget (`src/Economicon.UI/ScreenCopy.Rows.cs`), bounded
the way the widget list is: `RowTotalOf`, `FirstRowOf`, `RowsHeldOf`, `NextRowOf`, `RowLimit`
(`DefaultRowLimit` 50, `LargestRowLimit` 500) and `CellOf`. By default a widget gives the rows its last layout
laid out (`TheRowsOnShow`); `fromRow` asks for any other page of its order, which is read cell by cell from
the source through `CellText.Written` - no row is laid out and nothing the screen shows moves. The JSON
carries it as `"rows"`, null on every widget whose content is not rows.

The tree also reports what an agent needs to read a scroll or a sort back: a scroll container's
`scrollOffset` and `scrollLimit` (the tree's own state, since a container has no kind), a table's
`scrollOffset`, `sortedColumn` and `sortedDirection`, and a list's `scrollOffset`.

**Decisions and changes along the way.** A table now answers the wheel itself, as a list already did (A6);
the list asks the table for it rather than keeping its own copy of how far the rows can go, and
`TableWidget.ScrollLimit` is what the last layout found. `ScreenCopy` and `TableWidget` passed the guard's
400-line limit once the rows went in, so each was split by responsibility into a second partial file
(`ScreenCopy.Rows.cs`, `TableWidget.Scrolling.cs`). Two near-duplicate helpers in the tests that spell a
widget's reported fields out became one, `Fields.Of`, with `Rows.Of` beside it for rows.

**Evidence.** `GREEN in 90.9s` (build, fast tests, guard scan). New tests: `ScrollingAndSortingByIdTests`
(16: a container scrolled, a widget inside one scrolling the container around it, a list and a table each
scrolled by their own wheel, a container already at its end reached and left alone, a sort putting the rows
in a column's order, a second sort turning them round, and each refusal), `RowsInTheTreeTests` (14: the rows
a table laid out with its whole total, a sorted table's order, the rows after a wheel, a page past the
visible ones that lays nothing out, the row limit and its next page, a page past the last row, a button
carrying none, a list's rows, a mod's own kind of rows and that kind scrolled, a widget where the last copy
held a table, and a copy answering after the rows changed and the screen was cleared), and
`ScrollingAndSortingByIdAllocationTests` (4: scroll by ID, sort by ID, a refused scroll and a 50-row page of
a 400-row table on a 1,000-widget screen at 2560 by 2560, all 0 bytes over 200 inputs after 20 warm-up ones).
`ScreenCopyRowsJson.verified.txt` freezes the rows JSON.

The tests were proved to bite, each break reverted after: dropping the table's own wheel failed the table
scroll test; never refusing `TakesNoWheel` failed the button test; judging "covered" by the hit widget alone
instead of walking up from it failed both container tests; pressing the widget's own middle instead of the
header's failed both sort tests; starting the rows at the top instead of the laid-out run failed both
scrolled-rows tests; reading the source's own row order instead of the widget's failed the sorted table and
both mod tests; and ignoring the row limit failed the paging test.

**A bug this found.** A copy writes over the widgets the last one held, and the row fields were only written
for a widget that had rows, so a button standing where a table stood in the copy before read as holding that
table's rows. Fixed by clearing them for every widget before its kind is asked
(`Take_AWidgetWhereTheLastCopyHeldATable_CarriesNoneOfThatTablesRows`).

**What I looked at, not only the tests.** A page holding a seven-row table and a tall filler, at 160 by 120,
driven by ID and printed as the tree's JSON through a throwaway explicit test since deleted. The table's
entry read `rows: total 7, from 0, limit 50` with `cloth/30, ale/50, iron/10` and `next: 3`, and
`sortedColumn: -1`. `sort by price -> None` left `sortedColumn: 1, sortedDirection: ascending` with
`iron/10, wool/20, cloth/30`; sorting again and then `scroll the table -> None` left
`sortedDirection: descending`, `scrollOffset: 20`, `from: 1` and `salt/70, ale/50, tin/40` - the wheel went
to the table and not to the page around it, which is what a real wheel over a table does. Asking for
`fromRow: 4, rowLimit: 2` gave `from: 4, limit: 2` with `cloth/30, wool/20` and `next: 6`, in the descending
order, while the screen still showed the same three rows. The page's own entry read
`scrollOffset: 0, scrollLimit: 200` throughout. The refusals read `sort the filler -> TakesNoSort`,
`scroll a ghost -> NoSuchWidget`, and scrolling the filler, which the page has clipped out of sight,
`-> Covered`.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `ScrollBy`, `SortBy`, the two refusals,
`WidgetRows`, the three new `WidgetType` calls, the copy's row accessors and `TableWidget.ScrollLimit`,
`HeaderCount` and `FirstRowLaidOut` - what this task exists to add.
`tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt` and `ScreenCopyPageJson.verified.txt`: each widget
gained `"rows": null`, the field this task adds; nothing else in either file moved.
`ScreenCopyRowsJson.verified.txt`: a new golden for a screen holding a table, which freezes the rows JSON.
Two tests of `ReportedStateTests` and one of `ScreenCopyJsonTests` changed their expected text because this
task adds fields to what a table, a list and every widget report.

**Follow-ups.** A sort by ID leaves the keyboard on the header it pressed, as a player's click does, so an
agent that sorts and then presses the activate key sorts the same column again; that is the engine's own
behaviour and not this task's. `ScrollBy` answers `None` for a container already at the end the wheel turns
towards, because the wheel did reach it - an agent that wants to know whether anything moved reads the
offset in the next tree. A kind that overrides `TakeTheWheel` but forgets `Scrolls` is refused
`TakesNoWheel` by ID while a real wheel still scrolls it; nothing in the repo does that, and the two calls
are documented as a pair.

## 2026-12-24, T6: the frame is never held up by a reading

**What changed.** `ScreenReads` (`src/Economicon.UI/ScreenReads.cs`) is what stands between a running frame
loop and an agent reading the screen. The frame thread calls `ServeTheFrame(screen, frame)` once a frame,
where the screen is laid out and standing still; a thread that asked for the tree has its copy taken there and
then writes the JSON itself, off the frame thread, while that frame and the ones after it carry on. The frame's
whole share of an answer is the copy T2 built; a frame nobody is waiting on costs it two reads of a flag, no
lock and nothing on the heap.

`Read(output, from, limit, fromRow, rowLimit)` answers the frame it was taken at and writes
`ScreenCopyJson`'s object to the stream the caller owns. `Drive(input)` asks for one input by widget ID and
answers an `InputAnswer`: the refusal and the frame it was applied at, which is the frame after the one that
was in flight when it asked. The input itself is a `DrivenInput` - the call on the screen, run by the frame
thread at its point - so every way T4 and T5 taught the screen to be driven by ID goes through one method and
a kind of driving a mod adds needs nothing here (A7).

One read or input is in flight at a time, in one slot an agent holds until its answer is written out. While it
holds it, the frame thread reaches for no lock at all: a loop spinning on a gate the agent needs back would
starve the very answer it is waiting for, which is the first bug the first test of this task caught.

Whatever an agent's own ask throws on the frame thread - a screen no frame laid out, a widget kind reporting
more state than one widget carries, a column no table of that widget has - is caught there and thrown again
on the thread that asked. An exception left on the frame thread would end the game's process over what one
agent asked for; the frame loop is left running and the agent is told.

**The bytes one answer costs.** 0, on both threads, after warm-up. The frame thread allocates nothing whether
it is serving or idle. The thread that asks allocated 113,920 bytes an answer at first, all of it the
`Utf8JsonWriter` a fresh answer made and the buffer it grew to the size of the screen; one writer kept and
`Reset` to each answer's stream brought that to 0. What the caller's own stream does with the bytes is the
caller's, so the figure is the mechanism's own, measured to `Stream.Null` on a 200-widget screen at 2560 by
1440 (`ScreenReadsAllocationTests`, which writes the figure into the test output so it is never guessed).

**Decisions and assumptions.** A7: an agent's input is handed to the frame as the call itself rather than as
one of five named kinds. A8: a read gives up after thirty seconds rather than waiting for a frame for ever,
the deadline `Economicon.Testing.Rendezvous` already uses for the same reason. `ScreenCopy`'s two limit checks
became `internal` so a read is refused a bad page on the thread that asked, before any frame is handed one.
`ScreenReads` is `IDisposable` because it owns the writer.

**Evidence.** `GREEN in 217.5s` (build 111.1s, fast tests 97.8s, guard scan 8.6s). New tests:
`ScreenReadsTests` (9: the frame number an answer carries, the answer written on the asking thread and not the
frame's, a frame loop going on taking frames while an answer is held half written, an input applied at the
frame after the one in flight, a click by ID showing as pressed in the next read, an unknown widget refused by
name with its frame, a screen no frame laid out throwing on the asking thread and leaving the loop serving, a
page beyond what one copy holds refused before any frame is asked, and two agents at once both answered in
full), `ScreenReadsAllocationTests` (3: an idle frame, a frame serving an agent that reads over and over, and
what one answer costs the thread that asks - all 0 bytes over 200 measured runs after 20 warm-up ones), and
`ReadingWhileTheScreenIsRebuiltTests` (the run below).

**The run.** `ReadingATreeAFrameLoopKeepsRebuilding_IsAWholeAnswerOfOneFrameEveryTime`: a frame loop that
clears its screen and builds it from nothing every frame - 60 to 199 buttons, drawn from that frame's own
seeded stream, every one laid out at a height that names the frame (`RebuiltScreen`) - against an agent
reading the tree 1,000 times from a thread of its own. Every answer is read back without allocating
(`AnswerRead`) and held to the shape the frame it names must have had: the buttons that frame's seed put on
the screen, all at that frame's height, under a root counting exactly them and nothing else holding children.
1,000 answers, 0 holding two frames, 0 out of shape, and the mechanism's own counts - answers, widgets
answered, frames, inputs - equal to what the two threads did between them. The loop served well over the
1,000 frames, because an answer takes a frame and the loop is much the faster of the two. No timing is
asserted: the goal holds every timing for the owner's PC until he lifts the pause.

**The tests were proved to bite**, each break reverted after. Writing the JSON on the frame thread instead of
the asking thread left the frame loop itself held inside the test that holds an answer half written, and the
suite stopped making progress - which is the hitch this task exists to prevent. Having the agent copy the live
screen instead of the frame taking the copy at its point failed the rebuild run outright. Answering an input
against the frame that was in flight rather than the one that applied it failed both frame-number tests.
Narrowing the frame thread's catch so an agent's failure is thrown on the frame thread failed the
unlaid-out-screen test with that exception on the loop's own thread.

**What I looked at, not only the tests.** A toolbar of two named buttons at 160 by 120, read and driven
through a throwaway test since deleted, with a real frame loop spinning beside it. The first read came back
`frame 6498, total 4` with `/` the column, `toolbar` the row counting 2 children, and `buy` and `sell` each
`40 by 20` with `pressed: false`. `click buy -> None at frame 17127`, `click nobody -> NoSuchWidget at frame
22091`, and the read after the click showed `buy` with `focused: true`, which is what a real click leaves.
`read at frame 25616, paged to 2` gave the first two widgets with `total 4` and `next: 2`. The counts came to
`frames 25953, answers 3, widgets answered 10, inputs 2, wrote on thread 38, this thread 32`: nearly 26,000
frames ran while the agent got three answers and two inputs in, and not one of them was written on the frame's
thread.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `ScreenReads` with its frame point, read,
drive and counts, `DrivenInput` and `InputAnswer` - what this task exists to add.

**Follow-ups.** `ScreenCopyJson.Write(copy, stream)` is now used only by its own test, since an answer goes
through the writer `ScreenReads` keeps; it stays as T2 declared it, the plain way for anyone holding a copy
and a stream. A second read waits for the first rather than being answered from a second copy; nothing in the
goal reads a screen from two agents at once, and a host that wanted to would add a copy per slot rather than
change the frame point. `Dispose` expects no frame or agent in flight, which is how a host shuts down.

## 2026-12-24, after T6: nothing left to work

T7 and T8 wait on `m4-control-screenshots` reaching `main` (its `ControlServer`, `HostControl` and the
`--control` command line are not there yet: checked `origin/main` this session), and T9 waits on the quiet
window the orchestrator arranges for the held timings. Every task that could be worked without them is done,
so the goal stops here until one of those arrives.

## Orchestrator note (2026-12-24): main merged in, T7 and T8 are open
- `m4-control-screenshots`, `m5-themes-text` and the charts are on `main` and merged here; the fast check is green.
- `WidgetTree.Add` takes `styleClass` and then `id`, both strings: **always name them** (`id: "buy"`), or an ID
  silently becomes a style class.
- `WidgetLooks` is gone, so `Click`, `ScrollBy` and `SortBy` no longer take it; the wheel step is the scrolling
  widget's own style, else the neutral look's.
- A disabled widget still answers no pointer but now blocks it (`BlocksPointer`), so nothing behind it is clicked.
- T7, T8: use the control server in `Economicon.Session` and the pattern `m4-control-screenshots` left in the host.
  Never show a window on the owner's PC in a test: hidden or offscreen only.

## 2026-12-24, T7: the UI methods answer from a windowed host started with --control

**What changed.** A game host showing a screen now answers six control methods: `ui:tree` reads the screen as
the JSON T2 defined, and `ui:click`, `ui:focus`, `ui:type`, `ui:scroll` and `ui:sort` drive it by widget ID as
T4 and T5 taught the screen to be driven. They live in `src/DrivenHost/ScreenControl.cs` beside the control
wiring `m4-control-screenshots` left there, compiled into the programs that compose both a window and the
serve rather than shared as an assembly, and they are registered into the serve from the presentation side:
`Economicon.Session` holds the server, no presentation project reaches it, and no headless or sim-tier
assembly reaches `Economicon.UI` (`PresentationArchitectureTests`, unchanged).

The engine's own windowed host is the host that serves them. `Economicon.RenderSmoke --host --control <folder>`
now builds `CheckScreen` (`src/Economicon.RenderSmoke/CheckScreen.cs`): a toolbar whose first button is bound
to this run's one command and whose second is turned off, a page holding three times what it shows, a field to
type in and a table of three goods showing two under a header. Every frame the run draws lays it out and
serves it at the frame point (`DrivenTicks`'s `drewAFrame`), the ones drawn while a request waits among them.
The run's world gained `CheckWorldModule`: one store of one number and the command that writes it, so a click
on the bound button has somewhere to land and nothing else moves the run's state.

The six methods are in the shipped listing (`src/Economicon.Cli/ServedScreen.cs`) with the arguments each
takes, so `econ call` reaches a hosted screen with no list of its own and refuses a misspelled method before
connecting.

**How a request is answered without the frame waiting on itself.** A control method runs on the thread that
draws, between frames, and the screen is copied at the point of a *later* frame - so a read answered where the
request runs would wait for a frame that cannot come until it returns. The request instead hands the read to a
thread of its own and draws the run's own frames until it is answered, which is the shape a screenshot already
has (`DrivenTicks.WaitForTheFile`). The frame point still takes the copy and the JSON is still written off the
frame thread; copying those bytes into the client's own writer is the whole of what the frame pays (A9).

**Decisions and assumptions.** A9: a request draws the run's frames while its answer is written off the frame
thread. A10: a click goes through a step the host hands in (`DrivenClick`), because the widget a click landed
on gives whatever command it was bound to and that is the game's own step; the other four inputs are the
screen's answer and nothing else. A11 (owner review): the check's screen is laid out and served but not drawn,
because drawing widgets needs a font pack the check loads none of. Chose `ui:` over `screen:` for the method
prefix: the goal, the design doc and the engine all call it the UI. A refusal is answered under its own name
with the first letter lowered (`takesNoSort`), read off the name rather than listed, so a reason added later
is answered by its name and never as a number nothing documents. `FixedAdvanceFace` moved from
`src/Economicon.Cli/` to `src/DrivenHost/` and is linked into econ and the check: both programs lay a screen
out in it and a fourth copy of that face was not worth writing. `HostControl.TryOpenTheArguments` became
`internal` so the screen's argument reader opens a request the same way the world's methods do.
`ServedMethods.cs` passed the 400-line guard, so the screen's methods are a type of their own
(`ServedScreen`): one type's static fields may not be split across files and be sure of their order (MA0195).

**Evidence.** `GREEN in 145.1s` (build 18.1s, fast tests 119.4s, guard scan 7.5s). New tests:
`ScreenControlTests` (19: the method names, the tree with every widget of the screen and its paging, a table's
rows and row total, the answer written off the thread that draws while the run keeps drawing, a click on the
bound button showing in the run's state after the tick that applies it, a click refused as `disabled` and as
`noSuchWidget` with the run answering onward, focus, typed text, a scroll offset and a sort each showing in
the tree read after it, every method on a host with no screen open refused by name at once, three methods
given an argument they do not take refused with which name it was and what they do take, and every refusal's
own name), `ScreenServeTests` (2: a real client over one real connection reading the tree, clicking the bound
button and seeing the click in the next read, and a client naming an argument a method does not take refused
without the connection ending), and `CallCommandTests.Call_WithNoMethod_ListsTheScreenMethods...` (6: each
method in the shipped listing with the arguments it takes).

**The tests were proved to bite**, each break reverted after. Answering on the frame thread instead of off it
deadlocked until the read's own thirty-second deadline, which is exactly the hitch this task's pumping exists
to prevent. Dropping the bound-command step from the host's click left `CommandsGiven` at 0 and the run's
state hash where it was. Skipping the unknown-argument refusal let `{"frm":0}` and `{"widget":"buy","notches":1}`
through unanswered and left `ui:scroll` complaining about a missing `notches` rather than about the `column`
that was wrong.

**What I looked at, not only the tests.** The check program started invisible with
`--host --control <folder>` and driven with the `econ` that ships, over the connection file it published.
`econ call ui:tree` came back `frame 66, total 8` with `buy` `160 by 24` carrying `"command": "Load"`,
`locked` `disabled: true`, `page` with `scrollOffset 0, scrollLimit 80`, `name` with `caret 0`, and `goods`
showing `cloth 30` and `ale 50` of three with `next: 2`. Then `ui:click --widget buy` -> `none at frame 71`,
`ui:sort --widget goods --column 1` -> `none`, `ui:type --widget name --text ale` -> `none`,
`ui:scroll --widget page --notches -1` -> `none`, `ui:click --widget locked` -> `disabled`,
`ui:click --widget ghost` -> `noSuchWidget`. The tree read after them showed `page` at `scrollOffset 48`,
`name` holding `"ale"` with `caret 3` and `focused: true`, and `goods` at `sortedColumn 1` with its rows now
`iron 10` then `cloth 30`. `host:stop` ended the run at tick 1136.

**Notes for review.** This task added none: the five the check lists are T5's and T6's.

**Follow-ups.** The check's screen is served but not drawn (A11); `m5-sample-screen` is where a drawn screen
belongs. `econ serve` does not answer the six methods yet - `ui:tree`'s own description already says a served
world answers it only where a screen was handed in, which is T8. A read and an input still share one slot, so
a second client waits for the first; nothing in the goal reads a screen from two clients at once.

## 2026-12-24, T8: econ serve answers the screen methods, with no graphics needed

**What changed.** `econ serve` now answers the six UI methods when a screen is handed in beside the modules
its world was built from. The methods are the very ones a windowed host answers:
`src/DrivenHost/ScreenControl.cs` is compiled into `econ` as well now, so there is one piece of code behind
both and not two.
A serve has no window and no frame loop, so the frames the screen is laid out and served at are the ones the
requests themselves ask for - the pumping `ScreenControl` already does for a host, where here a "frame" is the
layout and nothing else. Nothing of a renderer stands on that path, which is what makes the tree and every
input answer on a machine with no graphics driver.

The screen is handed in as `OpenScreen` (`src/Economicon.Cli/OpenScreen.cs`), a delegate taking the serve's
own map of actions to commands and the world, and answering a `DrivenScreen`
(`src/Economicon.Cli/DrivenScreen.cs`): the reads a client works through, a step that lays the screen out
and serves it at one frame, the clock the screen's frames are timed by, and the click that gives whatever
command the widget it landed on was bound to. `Program.Run` takes one beside the catalog and the views; the
`econ` binary hands in none, and a serve handed none leaves the UI methods out of its table altogether, as
it leaves out the screenshot it has no view for.

### Decision: how `econ serve` is told which presentation modules to load (T8, 2026-12-24)
**Options:**
- *A delegate handed in beside the views*, which is how presentation already reaches a serve: `OpenViews` is
  "a delegate rather than a type the engine looks for, so nothing is discovered by reflection and a view
  registers through the same host API a mod would use" (`src/Economicon.Cli/OpenViews.cs`), handed to
  `Program.Run` by the composing program (`src/Economicon.Cli/Program.cs`, the views overload) and carried to
  the verb in `VerbHost.Presentation`. A screen is the same kind of thing and goes the same way, so a game or
  a mod reaches it by the one path presentation already has.
- *Named on the command line and resolved out of the catalog*, e.g. `econ serve world.json --screen
  testmod:floor`. The catalog holds `IModule`s, which are simulation modules
  (`src/Economicon.Cli/ModuleCatalog.cs`): a presentation module is not one of them and there is no content
  system for one yet, so this would mean inventing a second registry, discovered by ID, beside the delegate
  path views already use - and views would still not be reachable that way. It also cannot be the whole
  answer: whatever named a screen would still have to build it, which is code the composing program holds.
**Sources:** `src/Economicon.Cli/OpenViews.cs` and `ServedWorld.Pictures.cs` (how a view is handed in and
opened today), `src/Economicon.Cli/ModuleCatalog.cs` (what the catalog holds and what "module" means to it),
`src/Economicon.RenderSmoke/HostSmoke.cs` (how the windowed host composes a screen over its command map), all
read this session.
**Chosen:** the delegate beside the views. It is the path presentation already takes in this program, it
needs no registry that does not exist, and it keeps the serve free of graphics: a screen handed in this way is
laid out and read and never drawn. When the mod loader lands (M6) a pack's own code will hand its screen in
through the same delegate, exactly as it will its views.

**What a click does.** A click on a bound button goes through an `ActionCommands` the serve builds over its
own submit path, so the order lands in a tick the way `world:submit-command`'s does and the run's recording
holds it; the other four inputs are the screen's answer and nothing else. Chose the serve's one client slot
over an argument of its own: a serve answers one client everywhere else in this file too.

**One set of steps against both hosts.** `tests/Economicon.Cli.Tests/ScreenMethodsByWidgetId.cs` holds the
steps and what each answer must look like, linked into the test project of each host rather than copied:
`ScreenMethodsOverAHostTests` runs them against a windowed game host and `ServedScreenTests` against
`econ serve`, so an answer that differs between the two fails on the side that differs. The methods are named
as text there, not through `ScreenControl`, because each host compiles its own copy of that wiring.

**No workflow change was needed, and why.** The CI test lives in `Economicon.Cli.Tests`, which every system
already runs: Windows and Linux in the `check-part` job through `.github/gate-cli.slnf`, and macOS in its one
job through `.github/macos-gate.slnf` (`.github/ci-machines.ps1`; macOS joins nightly and on a run started by
hand, owner 2026-12-22 and 2026-12-23). Both filters already hold `TestMod.Presentation`, whose widget kind
the served screen carries, so nothing in `.github/` changed.

**Decisions and assumptions.** `HostControl.TryOpenTheArguments` moved to `src/DrivenHost/AskedArguments.cs`,
a file of its own that every program linking this folder now links: `ScreenArguments` needs it and `econ`
cannot link `HostControl`, which is a window's ticks and screenshots. The screen and its reads stay the
caller's to give up rather than the serve's: the caller built them and is the only one that knows when
nothing is left to read them. The shared steps type into the field last, because a sort presses the table's
header and takes the keyboard with it - the read after the steps must say the field is holding it, which is
what typing leaves.

**Evidence.** `GREEN in 117.1s` (build 28.0s, fast tests 81.6s, guard scan 7.5s). New tests:
`ServedScreenTests` (4: the shared steps answered by a serve with a screen handed in; a click on the bound
button showing in a state query of the mod's own desk after the tick that applied it; the mod's own widget
kind read and driven by ID with its own state fields moving; and every UI method refused as unknown by a
serve handed no screen), `ServedScreenWithoutSdlTests` (2: the shared steps and the mod's widget answered with
SDL unloadable, and only a picture refused, with an engine error and no file written), and
`ScreenMethodsOverAHostTests` (1: the same shared steps against a windowed host).

**The tests were proved to bite**, each break reverted after. Leaving the UI methods out of the serve's table
failed all three screen tests at once with "this host serves no method named ui:tree". Counting the frames a
request asks for without serving the screen at them failed the read after five seconds with "the run drew
frames for 5 seconds and its screen served none of them", which is exactly the hitch the pumping prevents.
Not mapping the bound action to the mod's command left the click refused with "the action 'testmod:dispatch'
gives no command".

**What I looked at, not only the tests.** The shipped `econ` binary, two processes: `econ serve
scenarios/diag-load.json` in one and `econ call ui:tree` in the other came back `this host serves no method
named ui:tree` with exit code 3, which is what a serve handed no screen must say, and `econ call` with no
method listed all six (`ui:click takes --widget`, `ui:tree takes [--from], [--limit], [--fromRow],
[--rowLimit]`, and the rest) with their arguments. The trees themselves came off a real serve over a real
connection: `frame 17230, total 9` with `dispatch` `80 by 24` carrying `"command": "Dispatch"`, `locked`
`disabled: true`, `page` at `scrollOffset 0, scrollLimit 80`, `name` empty with `caret 0`, `goods` showing
`cloth 30` and `ale 50` of three with `next: 2`, and `warmth` of kind `testmod:warmth-bar` reporting
`{"warmth":0,"warmest":100}` - a state no engine kind names. After the six inputs the read showed `page` at
`scrollOffset 48`, `goods` at `sortedColumn 1` with `iron 10` first, `name` holding `"ale"` with `caret 3`
and `focused: true`, and the mod's bar warm where the click landed.

**Notes for review.** This task added none: the five the check lists are T5's and T6's.

**Follow-ups.** The `econ` binary still hands in no screen, so a served screen is reachable only from a
program that composes one; `m5-sample-screen` is where the sample's own screen belongs, and handing it to the
sample's serve is a line of that goal's work. A read and an input still share one slot on a serve as on a
host, so a second client waits for the first.

## Adversary round 1 (2026-12-24)

**Verdict: FIX FIRST**, one blocking finding. Reviewed commit `da7b46b7` on `goal/m5-ui-control`.

**Finding 1 (untested, blocking) - became T10.** `src/Economicon.UI/ScreenCopy.Rows.cs:148` clamps a table's
rows to the row limit on the rows-on-show path, which is the path every default `ui:tree` read takes
(`fromRow` defaults to `TheRowsOnShow`). Nothing in the repo tests that clamp. The adversary mutated
`Math.Min(rows.LaidOut, RowLimit)` to `rows.LaidOut` and the whole fast gate stayed green (`GREEN in 518.4s`,
`Economicon.UI.Tests` 1,602 passed): a table laying out more rows than the limit would answer with every one
of them while still reporting `"limit": 50` and `"next": null`, an unbounded answer that contradicts itself,
on the default path. Only the paged path is pinned, and only incidentally inside
`ScrollingAndSortingByIdAllocationTests`. Both host screens carry 3-row tables, so no control-API test
reaches it either. Bounded output by default is one of goal.md's *Decisions already made* and T5's third
acceptance line, so this is a task, not a follow-up. The code is correct; the task adds the test.

**The full gate was red here, on a pre-existing race, not on this goal.**
`pwsh -NoProfile -File scripts/check.ps1 -Full` came back `RED in 1,243.4s` on
`HostControlTests.Screenshot_WhileTheWorldGoesOnPublishing_AnswersTheTickItsPixelsCameFrom`, inside the nested
gate `PublicApiGateTests.Check_AfterEveryPublicApiChangeIsReverted_IsGreen` runs
(`PublicationTick Expected: greater than 7 But was: 7`). That test comes from `m4-control-screenshots`, is
unchanged by this goal and is present at the merge base `6b355fe9`; the only change this goal makes to
`src/DrivenHost/HostControl.cs` is moving `TryOpenTheArguments` out to `AskedArguments.TryOpen`, with no
behaviour change. It races a background publisher against a file write and loses under load: it passed here
on its own (`Failed: 0, Passed: 1`), and the adversary saw the same thing - red once on a 44%-busy PC,
`GREEN in 227.1s` on a clean tree, 3/3 passing when its project runs alone, with every slow project green in
Release (`Economicon.UI.Tests` 4/4, `Economicon.Cli.Tests` 257/257, `Economicon.RenderSmoke.Tests` 3/3). The
nested gate runs the fast suite four times on one tree, so it is the most loaded moment the gate has, and it
reaches that race on `main` exactly as it does here. Recorded as a follow-up against
`m4-control-screenshots`, not a task here; the full gate is run again in round 2 to confirm.

**Probes that held** (the adversary's, as evidence the suite bites): mutations killed by the suite include
dropping the covered check, reading `disabled` off the hit test instead of state, dropping `TypeInto`'s
keyboard check, dropping the half-screen `Count = 0` reset, dropping the scroll container's own state fields,
answering an input with frame-1, lifting the 16-field-per-kind cap, resolving an unknown ID to the root, not
clearing stale row state when a copy is reused, and defaulting `ui:tree`'s `fromRow` to 0. `DefaultLimit`
cannot change silently (RS0017). Four agent threads x 25 reads against a live frame loop gave 100 whole,
self-consistent answers. The JSON is byte-identical under `InvariantCulture`, `de-DE` and `tr-TR`. Its own
light timing runs (Release, PC not idle) put a 200-widget answer at 0.189 ms median / 6.46 ms max with 0 bytes
on the asking thread, and 2,000 widgets at 3.046 ms median / 49.1 ms max, all inside the 13.9 ms frame and
100 ms answer budgets; T9's owner-PC timings stay open as goal.md directs.

**Notes for review: all five accounted for.** The adversary confirmed each of the five lines
`check.ps1` reports has a reason in progress.md (the two `PublicAPI.Unshipped.txt` files under T1/T2/T3/T5/T6,
the three `.verified.txt` goldens under T2/T3/T5) and that no process file, CI file, package or test was
changed, removed, renamed or skipped: `git diff --diff-filter=DR` shows one source-file rename only.

**Follow-ups the round added** (none is a task; the goal's own use reaches none of them):
- `HostControlTests.Screenshot_WhileTheWorldGoesOnPublishing_AnswersTheTickItsPixelsCameFrom` races under
  load; a follow-up against `m4-control-screenshots`, whose test it is.
- `econ call ui:click --widget ghost` answers `{"refusal":"noSuchWidget"}` with exit code 0, so a shell
  chaining with `&&` does not notice a refused input; only a bad argument exits 3. A5 records that choice.
- `ui:scroll --notches -2147483648` wraps `notches * wheelStep` and scrolls the wrong way instead of being
  refused or saturating.
- `WidgetOf("/00")` resolves to the same widget as `WidgetOf("/0")`, so a place is not a canonical name.
- `ScreenCopyJson.Write` allocates a fresh `Utf8JsonWriter` per call (114 KB at 200 widgets, 2.17 MB at
  2,000) and is now used only by its own test; `ScreenReads` keeps a writer. T2's follow-up already names it.
- One read/input slot and one `ScreenCopy` in `ScreenReads` means two screens or two pages cannot be read at
  once, and `ScreenControl`/`ScreenArguments` hold one optional second argument per method
  (`TheSecondArgumentOf`), so the first input needing two extras rewrites that switch.
- `ScreenControl.cs`, `ScreenArguments.cs` and `AskedArguments.cs` are compiled into each composing program
  rather than shared, so a third host gets a third copy.
- The owner's *How the owner will check it* says "see it change on screen", but a served screen is laid out
  and never drawn (A11): the summary must say he sees the change in the data, not in a window.

## 2026-12-24 - T10: the row bound on a default read is pinned

Adversary round 1's only blocking finding is closed. `RowsInTheTreeTests` gains
`Take_ATableShowingMoreRowsThanTheLimitAllows_HoldsTheLimitAndSaysWhereTheNextPageStarts`: a table 61 rows
tall over a 60-row source, laid out on a screen tall enough that every one of its rows is laid out, read with
no `fromRow` at all - the path every default `ui:tree` takes. It holds the copy's default row limit, reports
the source's whole row total, starts at row 0, carries the first fifty of the laid-out run, and names row 50
as the next page. **No production change was needed:** the clamp was already right; the task was the missing
test.

**Evidence the test bites.** With `Math.Min(rows.LaidOut, RowLimit)` at `src/Economicon.UI/ScreenCopy.Rows.cs:146`
mutated to `rows.LaidOut` - the adversary's exact mutation - the test fails on two assertions at once
(`RowsHeldOf` 60 where 50 is expected, and `NextRowOf` null where 50 is expected,
`Failed: 1, Passed: 0`). The clamp was restored with `git checkout --`, so the committed diff touches the test
project only. The whole fixture is green on the code as it stands (`Failed: 0, Passed: 15`), and the fast gate
is `GREEN in 143.6s` (build 23.9s, fast tests 104.7s, guard scan 14.8s) on a PC other programs were using 56%
of. The five "Notes for review" lines are unchanged and already have their reasons under T1/T2/T3/T5/T6; this
change adds none.

**What I looked at, not only the tests.** A throwaway probe in the test project wrote the real
`ScreenCopyJson` answer for that screen and read it back as JSON: `laidOut=60`, `total=60`, `from=0`,
`limit=50`, `next=50`, 50 rows in the array, first cell `0` and last held row `49`, the whole answer 2,269
bytes. That is the bounded, self-consistent answer goal.md's *Done when* asks for ("a table gives its visible
rows, its row total and a way to page the rest") and the mutation would have turned into a 60-row answer still
claiming a limit of 50 and no next page. The probe file was deleted once read; it is in no commit.

Chose a two-whole-column source over the fixture's hand-written goods names: sixty names would be noise, and
a column whose cell is its own row number lets the test say which rows the answer held without a long string.

Only T9 is left, and it waits on the quiet window the orchestrator arranges.

## Adversary round 2 (2026-12-24)

**Verdict: SHIP**, no findings. Reviewed head `41ba3bae` on `goal/m5-ui-control`. Round 2 confirmed round 1's
one fix and swept nothing new, as *Review once per goal* directs.

**The revert probe held.** The adversary mutated `Math.Min(rows.LaidOut, RowLimit)` at
`src/Economicon.UI/ScreenCopy.Rows.cs:148` back to `rows.LaidOut` - round 1's exact mutation - in its own
worktree, and T10's new test failed on both assertions the finding named (`RowsHeldOf` 60 where 50 is
expected, `NextRowOf` null where 50 is expected; `Failed: 1, Passed: 14`). Restoring the clamp returned the
fixture to `Failed: 0, Passed: 15`. The guard round 1 asked for is in place.

**Its other three checks.** The test reads with no `from`, `limit`, `fromRow` or `rowLimit` at all, so it
lands on the rows-on-show branch that every default `ui:tree` read takes, and it pins `RowsLaidOut == 60`
first, so a later layout change cannot make the clamp assertion vacuous. `git show --stat 0c14ffcb` is one
file, `tests/Economicon.UI.Tests/RowsInTheTreeTests.cs`, +46/-0: no production change, nothing removed,
skipped, renamed or loosened. The guard scan still reports the same five notes and only those five. Its own
fast gate came back `GREEN in 200.7s` in a fresh worktree at head.

**The full gate is green here.** `pwsh -NoProfile -File scripts/check.ps1 -Full` on head `41ba3bae`:
`GREEN in 1,087.0s` (build 79.0s, all tests 904.2s, guard scan 100.0s), with the same five notes.
`HostControlTests.Screenshot_WhileTheWorldGoesOnPublishing_AnswersTheTickItsPixelsCameFrom`, the
load-sensitive race that reddened round 1's full gate, did not recur: `main`'s own fix for it (`5ea19fcc`) is
merged in here. It stays a follow-up against `m4-control-screenshots`, whose test it is. The gate was run
locally because this goal changes what the graphics card draws (`src/Economicon.UI`, the host and the render
smoke check), as the workflow doc directs.

**Risks the round named, none blocking.** That screenshot race could still flake on CI, on a shared machine.
T9's owner-PC timings are open by design and are listed in summary.md with their command and budget. Its fast
gate ran on a PC other programs were using 60% of, so the fast-test time limit was judged in the full run
rather than in its own.

**No new tasks, no disagreements, nothing parked.** The goal goes to the owner as a pull request.

## 2026-12-26 - T9 Measured on the quiet PC by tool-speed-scenes

The scene, the machine, the command (`econ bench speed-scenes`) and every number are in
`work/tool-speed-scenes/summary.md` ("The seven open measurements") and that goal's progress.md, T9. Every limit this
task states held, and the first baseline is in `benchmarks/baselines.jsonl`.
