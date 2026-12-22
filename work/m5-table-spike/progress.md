# Progress

## 2026-12-21 — Planned 8 tasks

`plan.json` holds the goal's eight *Done when* items as its outcomes, copied verbatim, and 8 tasks whose
acceptance criteria trace back to them.

**Why 8.** The goal has eight *Done when* items and each is a coherent piece of behavior one session can
finish: the tree and the row source (T1), virtualization (T2), cell text (T3), change tracking (T4), the draw
list (T5), sorting (T6), the `table-load` scenario with its budget and first baseline (T7), and the handover
record with the game repo's gate (T8). Nothing needed splitting and nothing needed merging, so the plan is one
task per item and sits inside the 6 to 8 the skill asks for.

**Where the recurring pieces went.** Each mechanism carries its own decision record as its first acceptance
criterion, measured at the `table-load` size, because the skill folds a record into the task whose behavior it
proves: widget storage in T1, how visible rows are found in T2, text caching in T3, change tracking in T4, the
draw list's shape in T5, the sort method and the full-re-sort-against-reused-order comparison in T6. The
scenario, its allocation test and its first baseline are one task (T7) because a baseline may only be recorded
once and the scene must be whole before it is: recording at T5 and changing the scene at T6 would mean
re-recording, which is the owner's. T8 is small but stands on its own: it is the only task that can write what
`m5-layout-tree` keeps or replaces (it needs T7's numbers) and the only one that runs the other repo's gate,
which `finish-goal` does not cover.

**Why no spike of its own.** *Risks and unknowns* names the 1 ms budget and the cost of a full re-sort. Both
are proved inside the tasks that use the answer: the sort comparison is measured on 10,000 rows in T6, and the
whole budget in T7. Neither could stop the goal before it starts — a miss is parked with its measurements
while the other tasks go on (goal.md, *Performance*) — so neither earns a task before the behavior exists.

**Order.** T1 builds the tree, the row source and the fixed-advance test font; T2 and T3 both stand on it and
are independent of each other; T4 and T5 both stand on cell text; T6 stands on virtualization; T7 needs all of
T4, T5 and T6; T8 needs T7. Every task leaves the repo green and the table more useful than before.

**Files the plan expects to change outside `src/` and `tests/`.** `src/Economicon.UI/PublicAPI.Unshipped.txt`
(T1, T5, and T3 if `Fixed64` gains a `TryFormat`, which would also touch
`src/Economicon.Core/PublicAPI.Unshipped.txt`), and `benchmarks/baselines.jsonl` by appending one line (T7).
Each is the agent's to make with a reason in progress.md under the workflow's *Settings and test changes are
yours, with a reason*. No process file is touched and no new project is added, so the shared solution filters
stay as they are.

## 2026-12-21 — T1 decision records (written before the tree)

### Decision: How does the retained widget tree hold its widgets? (T1, 2026-12-21)
**Options:**
- **One flat array of structs, children contiguous, addressed by (first child, child count).** Building
  appends; a parent's children are one span; the whole tree is one cache-friendly run of memory; rebuilding
  reuses the array, so a steady-state frame allocates nothing. Costs: a parent must know its children before
  it can be finished, or its span patched afterwards, and a widget is addressed by index rather than by a
  reference, so nothing can hold a widget across a rebuild that moves it.
- **Reference nodes, each with a `List<T>` of children.** The usual retained-UI shape (one object per
  widget), easy to mutate in place and to hold a reference to. Costs: every node and every child list is a
  heap object, so rebuilding a screen allocates the whole tree again, and a walk is a pointer chase.

**Sources:** an experiment written and run in this session (`tmp/widget-storage`, scratch, not committed):
both options built to the same shape and walked parent-to-child, .NET 10, Release, workstation GC, on the
owner's PC (Windows 11, agents run below normal priority beside the game). Two runs agreed to within 4%.
The shape is `table-load`'s screen with each visible cell as a widget — a root, a table, a header of 8 header
cells and 60 visible rows of 8 cells, 551 widgets — and the same screen ten times as tall, 4,511 widgets.

| widgets | option | build | rebuild bytes | descent (explicit stack) | descent (recursive call) | linear sweep |
|---|---|---|---|---|---|---|
| 551 | flat struct array | 4.1 µs | **0** | 3.6 µs | 4.2 µs | 1.8 µs |
| 551 | reference nodes | 18.9 µs | 54,032 | — | 9.6 µs | not possible |
| 4,511 | flat struct array | 32.4 µs | **0** | 10.0 µs | 33.4 µs | 6.5 µs |
| 4,511 | reference nodes | 58.3 µs | 441,432 | — | 11.3 µs | not possible |

**Chosen:** the flat array of structs with child spans. At the `table-load` shape it builds 4.6× faster,
descends 2.7× faster and allocates **0 bytes** on every rebuild against 54 KB for the reference nodes — and 54 KB
a frame alone fails this goal's 0-bytes-per-frame budget, whatever the time. It also allows the linear sweep
(1.8 µs, 2.0–5.2× faster than any descent), which a tree of references cannot do at all, and that sweep is how
the table's own per-frame work over visible rows is written. The index-not-reference cost is no loss here: the
table addresses its rows by index already (goal.md, *Decisions already made*). One measurement to carry
forward for `m5-layout-tree`: a *recursive call per widget* over the flat array is the slow way to descend
(33.4 µs at 4,511 widgets, worse than the reference nodes' 11.3 µs) — the explicit stack is 3.3× faster than
the recursion on the same data, so the tree walk must not be a method call per widget.

### Decision: What does the row source's API look like? (T1, 2026-12-21)
**Options:**
- **An abstract class whose public readers validate and call protected abstract readers.** One validation
  path and one set of error messages for every source, the game's own and a mod's alike, which the
  moddability rule asks for on untrusted input. Costs: a source must derive rather than implement, and there
  is one virtual call per cell read (hundreds a frame, not thousands).
- **An interface every source implements.** Lighter and matches `IFontFace`. Costs: every implementation
  repeats the bounds checks, and a mod's source that skips them returns a wrong cell instead of an error.
- **One `Cell` value per read, holding whichever of the three kinds the column is.** One reader instead of
  three. Costs: a union struct wide enough for a `Fixed64` and a string reference is copied per cell and puts
  a managed reference in a hot struct, and text could no longer be read as a span.

**Chosen:** the abstract class, `RowSource`, with `RowCount`, `ColumnCount`, `KindOf(column)` and three
typed readers — `Text` (a `ReadOnlySpan<char>`, so no string is made), `Whole` (`long`) and `FixedPoint`
(`Fixed64`). Validation is in the sealed public readers: a row at or past `RowCount`, a column at or past
`ColumnCount`, or a read of the wrong kind throws with the index, the count and the column's kind in the
message. `IFontFace` is an interface because a face is a rasterizer we wrap around a library; a row source is
the engine's own contract with game and mod code, where one checked path is worth the virtual call.
Changed-row ranges belong to this API and are added in T4, with the change tracking that consumes them.

### Decision: What sets a column's width? (T1, 2026-12-21)
**Options:**
- **The caller gives each column a width in logical units; the x of a column is the running sum.** O(columns)
  a frame, and a mod sets widths the same way the game does.
- **Measure the widest value in the column and fit to it.** Costs: it reads every one of the 10,000 rows, so
  it breaks virtualization and the 1 ms budget outright.

**Chosen:** caller-given widths. Column resizing and reordering are out of this goal (goal.md, *Scope*), and
auto-fit cannot be done without reading rows nothing is drawing.

## 2026-12-21 — T1 done: the test font, the row source and the retained tree

**What changed**
- `FixedAdvanceFontFace` (test project): every advance is exactly the pixel size and the metrics are whole
  multiples of it, so a cell's width in a test is a whole number of characters. `BoxFontFace` stays the face
  for varied widths and real kerning.
- `RowSource` and `ColumnKind` (`Economicon.UI`): a row count, a column count, a column's kind, and a typed
  reader per kind (`Text` as a span, `Whole`, `FixedPoint`). Every public read checks the row, the column and
  the kind, and throws naming the index, the count and the kind it found.
- `WidgetTree`, `TableWidget`, `LaidOutRect`, `LaidOutCell` (`Economicon.UI`): widgets in one flat array of
  structs with each parent's children in one span, laid out in a single forward pass (a parent always sits
  before its children). A table lays out only the rows its area shows, from the scroll offset, into a cell
  buffer it reuses.

**Evidence**
- `pwsh scripts/check.ps1`: `GREEN in 71.6s` (build ok, tests (fast) ok, guard scan ok); the UI suite is
  294 tests, 0 failed.
- Tests that would catch a wrong layout: `LayOut_ATableAtTheTopOfItsRows_LaysOutEveryCellOfEveryVisibleRow`
  (the exact rectangle of all nine cells), `LayOut_ScrolledByAWholeRow_StartsAtThatRowAtTheTopOfTheArea`,
  `LayOut_ScrolledPartOfARow_PutsTheFirstRowAboveTheArea` (y of −5), `LayOut_AnAreaTallerThanTheRows_
  StopsAtTheLastRow`, `LayOut_ScrolledPastTheLastRow_LaysOutNoCell`, `LayOut_AnAreaOfManyRows_LaysOutAtMost
  TwoRowsMoreThanItShows`, `LayOut_ARepeatedLayOutOfTheSameArea_AllocatesNothing` (100 scrolled layouts,
  0 bytes), `MetricsOf_EveryGlyphOfTheFace_AdvancesExactlyThePixelSize`,
  `Of_TwoDifferentStringsOfTheSameLength_AreTheSameWidth`, and one per read check on `RowSource`.
- Looked at it, not only the tests: a scratch program (`tmp/look`, not committed) laid out the `table-load`
  shape — 10,000 rows, 8 columns of 320, row height 24, area 2560×1440 — and printed the cells as JSON. At
  scroll 0 it lays out 60 rows of 60 visible, at scroll 7 it lays out 61 with the first row's y at −7, at
  scroll 1200 it starts at row 50 with y 0, and 100 units from the end it lays out the last 5 rows and stops.
  The text and fixed-point cells read back the values their source holds ("good 50" and its price at row 50,
  "good 9995" at the end).

**Notes for review**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: the row source, the tree, the table and the two
  laid-out values are the goal's public surface (goal.md, *Done when*), so the analyzer requires each member
  there.

**Decisions**
- The three decision records above (widget storage, row source API, column widths) were written before the
  tree was built, as the task required.
- A widget's children must be added together: `AddTable` throws if another widget's children have started
  since, because the children of a parent are one span of the flat array. Chose that over keeping a child
  list per widget, which is the storage the measurement ruled out.
- A table's cell buffer is grown to the rows an area can show plus two and then reused, so scrolling and
  resizing within that area allocate nothing.
- `LayOut` requires a positive width and height: nothing in the goal lays a screen out in an empty area, and
  a clear refusal beats a silent nothing (boundary rule).

**Follow-ups (not tasks)**
- The tree holds only tables; T5 adds what a drawer needs and T2 the general descent. The experiment under
  the storage decision says that descent must not be a method call per widget.
- `WrittenRows`, the test source, takes its columns as an `object[]` and not a `params` list: a lone
  `string[]` would otherwise become the list itself and look like one column per character slot.

### Decision: How does a table find the first visible row? (T2, 2026-12-21)
**Options:**
- **Divide the scroll offset by the uniform row height.** One integer divide a frame, no state to keep and
  nothing to rebuild when the source changes size. Costs: it only works while every row is the same height,
  so `m5-layout-tree` would have to replace it to get rows of differing height.
- **Binary search a prefix array of row offsets.** Works for rows of any height, which is what
  `m5-layout-tree` would need. Costs: an `int` per row (40 KB at 10,000 rows) that has to be rebuilt whenever
  the row count or any row's height changes, and a scattered read per search step rather than one divide.

**Sources:** an experiment run on this PC (`tmp/t2-visible-rows`, not committed), Release, 10,000 rows of
height 24 in a 1440-high area, 1,000,000 lookups per option after a 100,000-lookup warm-up:

| | per frame |
|---|---|
| divide | 0.83 ns |
| binary search (14 steps) | 10.61 ns |
| rebuilding the offsets array after a size change | 1.98 µs |

**Chosen:** the divide. Both are far inside the 1 ms frame, so the numbers do not decide it; what decides it
is the 40 KB array and its 2 µs rebuild, which buy nothing while rows are all one height — and rows of
differing height are out of this goal (goal.md, *Scope*). The two sit behind the same two lines of `LayOut`,
so `m5-layout-tree` swaps the divide for a search over its own offsets without touching the cell loop; what
it would also have to add then is the invalidation that keeps that array right, which is why it is not built
here for a case nothing reaches.

## 2026-12-21 — T2 done: only the visible rows, at every scroll position

**What changed**
- `TableWidget.RowsLaidOut`: how many rows the last layout laid cells out for, so a frame's virtualization can
  be asserted and reported without dividing the cell count by a column count that may be zero.
- The scroll offset is clamped at layout, not in the setter: `ScrollOffset` takes any value and `LayOut`
  brings it inside `[0, RowCount × RowHeight − areaHeight]`, writing the clamped value back. Scrolling past
  either end now lands on the furthest valid offset instead of throwing (above the first row) or laying out
  nothing (past the last). A source that shrinks under a table scrolled to its end is pulled back in on the
  next layout, and a source shorter than the area scrolls to its top.
- A row's y is computed from its distance to the first visible row and the part-row remainder
  (`(row − firstRow) × RowHeight − ScrollOffset % RowHeight`) instead of `row × RowHeight − ScrollOffset`.
  The same number, without an intermediate that grows with the row index.

**Evidence**
- `pwsh scripts/check.ps1`: `GREEN in 53.0s` (build ok, tests (fast) ok, guard scan ok).
- `TableVirtualizationTests`, at the `table-load` shape (10,000 rows × 8 columns of 320, row height 24, area
  2560×1440, so 60 visible rows): `LayOut_AtTheTopOfTenThousandRows_LaysOutTheRowsTheAreaShows` (60 rows,
  0–59), `..._InTheMiddleOf...` (60 rows, 5000–5059), `..._AtTheEndOf...` (60 rows, 9940–9999),
  `LayOut_PartWayIntoARow_LaysOutOneRowMoreThanTheAreaShows` (61 rows, 5000–5060); each asserts
  `RowsLaidOut ≤ 62` and the first and last source row.
- Source size: `LayOut_AnEmptySource_LaysOutNoRowAndNoCell`, `LayOut_ASourceOfOneRow_LaysOutThatRow`,
  `LayOut_ASourceThatShrankWhileScrolledToTheEnd_PullsTheScrollOffsetBackIntoTheSource`,
  `LayOut_ASourceThatGrewWhileScrolledToTheEnd_KeepsLayingOutTheRowsTheAreaShows`,
  `LayOut_ASourceShorterThanTheArea_ScrollsToTheTop`.
- Clamping: `LayOut_ScrolledPastTheLastRow_LaysOutTheSameCellsAsAtTheFurthestValidOffset` and
  `LayOut_ScrolledAboveTheFirstRow_LaysOutTheSameCellsAsAtTheTop` compare the whole cell array against the
  valid offset's, with `int.MaxValue` and `int.MinValue` as the asked offsets.
- `LayOut_ARepeatedLayOutWhileTheSourceChangesSize_AllocatesNothing`: 100 frames that each shrink the source
  by a row and scroll by a row, 0 bytes.
- Looked at it, not only the tests: a scratch program (`tmp/t2-look`, not committed) laid the same shape out
  and printed each position as JSON. Top 60 rows 0–59, middle 60 rows from 5000 at y 0, 7 units into a row 61
  rows from 5000 at y −7, end 60 rows 9940–9999; `int.MaxValue` reports offset 238560 and the same last 60
  rows, `int.MinValue` reports 0 and rows 0–59; shrinking the source to 100 then 1 then 0 reports 60, 1 and 0
  rows laid out with the offset back at 0.

**Notes for review**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `RowsLaidOut` is the count this task's *Done when* item
  is asserted against, so it is public and the analyzer requires the line.
- Two tests are gone because T2 replaces the behaviour they asserted, each with a clamp test in their place:
  `ScrollOffset_SetBelowZero_Throws` (a negative offset now clamps instead of throwing) and
  `LayOut_ScrolledPastTheLastRow_LaysOutNoCell` (past the end now clamps to the furthest valid offset).

**Decisions**
- The decision record above (how the first visible row is found).
- Clamping at layout rather than in the setter: the setter does not know the area, and one clamp against the
  area and the row count covers both ends and a source that changed size, in one place. Chose that over a
  setter that clamps the low end and a layout that clamps the high end (two places, and a stale clamp
  whenever the area or the row count changes after the set).
- `RowsLaidOut` as its own counter rather than `Cells.Length / ColumnCount`: a source of zero columns would
  divide by zero, and the count a budget is written against should not be arithmetic a caller has to get right.

**Follow-ups (not tasks)**
- A table over rows of differing height needs the prefix array the decision record measured, plus the
  invalidation that keeps it right; `m5-layout-tree` is where that belongs.
- The clamp needs the area, so `ScrollOffset` is only right after a layout. If a later child wants to scroll
  and read the offset back without laying out, the table will need to remember its last area.
