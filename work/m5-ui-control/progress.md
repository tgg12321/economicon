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
