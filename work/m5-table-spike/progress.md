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

## 2026-12-21 — T3 decision records (written before the cell text)

### Decision: Where does a table keep the text of its cells? (T3, 2026-12-21)
**Options:**
- **A, a ring of fixed-stride slots.** One slot of 32 characters and 32 glyphs per visible cell, addressed by
  `row % rowSlots`, so a row keeps its slot while the table scrolls and only the rows that came into view are
  rebuilt. Held bytes are fixed by the area, not by the row count. A value longer than the stride is cut to it.
- **B, a `Dictionary<(row, column), string>` cache.** The usual UI-toolkit shape (WPF's and Avalonia's item
  containers hold a string per realized cell). Every miss allocates a string, so a scrolling frame allocates.
- **C, a `Dictionary<(row, column), slot>` over one arena.** No string per miss, but a dictionary lookup per
  cell per frame and eviction to write by hand; held bytes are the arena plus the dictionary.
**Sources:** an experiment in `tmp/t3-cell-text` (not committed), all three options over the same source: the
`table-load` shape (10,000 rows × 8 columns, 2560×1440 area, row height 24, 496 visible cells), Release,
500 warm-up and 10,000 measured frames scrolling a row a frame, on this PC (the owner's, busy with the usual
background work). All three produced checksum 378464464, so they format the same text.

| Option | Per frame | Bytes a frame | Bytes held |
|--------|-----------|---------------|------------|
| A, ring of fixed-stride slots | **9.04 µs** | **0** | **162,688, whatever the row count** |
| B, dictionary of strings | 33.47 µs | 3,250 | 271,912 on the GC heap |
| C, dictionary over an arena | 29.03 µs | 0 | 162,688 arena plus a 568-entry dictionary |

**Chosen:** A. It is 3.2× faster than the next option, allocates nothing, holds the fewest bytes, and holds
the same bytes for ten thousand rows as for fifty, which is what the goal's budget is written against. B
fails the zero-allocation rule outright. The cost of A is the fixed stride: 32 characters a cell, which
covers every `long` (20) and every `Fixed64` (22) and cuts longer text. A row keeping its slot across a
scroll is also exactly what T4 needs to rebuild only the cells that changed or came into view.
`m5-layout-tree` keeps the same arrangement: a retained tree that lays out only what is visible needs one
reused buffer per visible slot however the tree is shaped, and nothing here depends on the table being the
only widget.

### Decision: Where is a `Fixed64` formatted into a buffer? (T3, 2026-12-21)
**Options:**
- **`TryFormat` on `Fixed64` in `Economicon.Core`**, next to `ToString`, which then calls it. A declared
  public API change (two lines in `PublicAPI.Unshipped.txt`).
- **Formatting from `Fixed64.Raw` inside `Economicon.UI`.** No public API change, but the ten-place
  round-half-to-even rule and its constants (`TenthPowerOfFive`, `ShiftFromTenthPowerOfFive`) are private to
  `Fixed64`, so the UI would hold a second copy of them.
**Sources:** `src/Economicon.Core/Fixed64.Display.cs` (the existing `ToString` and `TenPlacesOf`); .NET's own
answer to the same question is `ISpanFormattable.TryFormat` on every value type it formats, with `ToString`
delegating to it (`System.Int64`, `System.Decimal`), which is the shape adopted here.
**Chosen:** `TryFormat` on `Fixed64`. A table and a log must print the same value the same way, and a second
copy of the rounding rule is the one way they stop doing so. It also removes the allocation from `ToString`'s
path for every other caller. `TryFormat` writes into a buffer of its own first and copies only when the
destination fits, so a short destination is left untouched rather than half filled.

## 2026-12-21 — T3 done: every visible cell's text, built without allocating

**What changed**
- `Fixed64.TryFormat(Span<char>, out int)` and `Fixed64.LongestText` (22) in `Economicon.Core`: the ten-place
  invariant text written into a caller's buffer, with `ToString` now delegating to it over a `stackalloc`. A
  destination shorter than the text is left untouched and the call answers false.
- `CellText` (internal, `Economicon.UI`): the ring of slots the record above chose. 32 characters and 32
  glyphs a cell, `row % rowSlots` for the slot, one `TextLayout.Of` per cell at a wrap width no run can reach
  (a cell is one line). Text, `long` (invariant `TryFormat`) and `Fixed64` all go into the table's own buffers.
- `LaidOutCell` gained `TextWidth` (the value's whole width, whether or not it fits the column) and `Baseline`
  (the row's top plus the face's ascent). `TableWidget` takes a face and a pixel size, exposes
  `TextOf(cell)`, `GlyphsOf(cell)` and `CharactersPerCell`, and refuses a cell the last layout did not lay out.
  Glyph x and y are the cell's own, measured from its top left corner, so scrolling a cell does not move them.

**Evidence**
- `pwsh scripts/check.ps1`: GREEN in 68.1s (build 38.8s, fast tests 26.1s, guard scan 3.1s).
- `Fixed64DisplayTests`: `TryFormat_AValue_WritesTheSameTextAsToString` over the generated values and the
  exact halves, `TryFormat_TheLongestValueIntoABufferOfLongestText_FillsItExactly`,
  `TryFormat_ABufferOneShortOfTheText_WritesNothingAndAnswersFalse`,
  `TryFormat_UnderACultureThatWritesADecimalCommaAndItsOwnSign_IsTheSameText` (56 tests green).
- `Fixed64AllocationTests.TryFormat_AfterWarmUp_AllocatesNothing`: 0 bytes.
- `TableWidgetTests`: `TextOf_EveryVisibleCellOfTheTable_IsTheValueInInvariantText` asserts the text and width
  of all 18 cells of the six-row table, including `-12`, `long.MinValue`, a negative `Fixed64` and a
  `Fixed64` of raw 3 that prints `0.0000000007` only if the tenth place rounds half to even;
  `TextOf_EveryVisibleCellOfTheTable_HangsItsTextFromTheTopOfItsRow` the baselines;
  `GlyphsOf_ACellOfText_PutsEveryGlyphWhereItSitsInTheCell`,
  `GlyphsOf_ACellWhoseValueIsAnEmptyString_LaysOutNoGlyph`,
  `TextOf_AValueWiderThanItsColumn_KeepsTheWholeTextAndItsFullWidth`,
  `TextOf_TextLongerThanACellHolds_KeepsOnlyTheCharactersACellHolds`,
  `TextOf_ACellTheLastLayoutDidNotLayOut_ThrowsNamingTheRow` (51 table tests green).
- `TableTextAllocationTests.LayOut_AWarmedFrameThatFormatsEveryVisibleCellOfTenThousandRows_AllocatesNothing`:
  the `table-load` shape, 20 warm-up and 500 measured frames each scrolling a row and formatting all 480
  visible cells, 0 bytes.
- Looked at it, not only the tests: a scratch program (`tmp/t3-look`, not committed) laid the `table-load`
  shape out and printed the cells as JSON. 60 rows, 480 cells; the hard row reads `""` with no glyph,
  `-9223372036854775808` at width 160 in a column of 320 and of 40 alike, `-0.0000000007` for raw −3, and a
  51-character name cut to 32 (`"a name far longer than any cell "`, 25 glyphs, no glyph for a space); every
  baseline 88 (row top 72 plus ascent 16) and every glyph y 16, from the cell's own top. Scrolled 120,007
  units in, the top cell is row 5000 at y −7 with baseline 9, the bottom row 5060 at y 1433; asking for a row
  the layout did not lay out answers "The last layout laid out 61 rows from row 5000, so it did not lay out
  row 42, column 0."

**Notes for review**
- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: `Fixed64.TryFormat` and `Fixed64.LongestText` are the
  public members the decision record above chose, and the analyzer requires a line for each.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `LaidOutCell` gained two members (so its generated
  constructor and `Deconstruct` lines changed with it) and `TableWidget` gained a face and a pixel size,
  `TextOf`, `GlyphsOf` and `CharactersPerCell`. The three changed lines are edits of existing ones, not
  appends, because a record's constructor line cannot be duplicated; the seven new members are appended.

**Decisions**
- The two decision records above (where the text is kept, where a `Fixed64` is formatted).
- A1 in questions.md: a value too wide for its column is clipped, not shortened.
- Glyph positions are the cell's own (from its top left corner) rather than the tree's: a scrolled cell then
  keeps the glyphs it already had, which is what T4 rebuilds around, and a drawer adds the cell's corner once.
  `Baseline` on the cell stays in the tree's coordinates, since that is where the drawer puts the pen.
- `CellText` is its own class rather than fields on `TableWidget`: the ring's four buffers and their stride
  are one idea, and T4 adds the "has this cell changed" bookkeeping to the same place.

**Follow-ups (not tasks)**
- `CharactersPerCell` is one number for every column. A column that wants more (a long description) would
  need a stride per column; nothing in this goal's use reaches it.
- `Fixed64` does not implement `ISpanFormattable`; `TryFormat` is the signature that interface wants, so
  adding it later is a declaration, not a rewrite. Nothing in the repo formats a `Fixed64` through an
  interface yet.

## 2026-12-21 — T4 decision record (written before the change tracking)

### Decision: How does a table know which cell texts to build again? (T4, 2026-12-21)
**Options:**
- **Rebuild every visible cell, every frame** (what T3 does). No bookkeeping at all, and no way for a frame
  that changed nothing to be cheaper than one that changed everything.
- **The changed-row ranges the source reports, consumed by the layout.** The source hands the table one
  coalesced range (first row, row count) or a short list of them; the table reads the rows inside the range
  that are also on screen. Nothing is kept per row. Two faults: a second reader of the same source (a second
  table, a chart) empties the news for the first unless every reader is tracked, and a row that changed while
  it was off screen but kept its slot in the ring reads as current when it comes back, so the table shows
  stale text unless the layout also sweeps the slots.
- **A change count per row in the source**, bumped by `ReportChanged`, against the count the table stored when
  it last read that row's slot. 4 bytes a row (40 KB for 10,000). No reader clears another's news, no sweep,
  and a row's slot is compared the moment the layout reaches it.
- **One changed bit per row in the source**, cleared when a table reads the row. 1 bit a row (1.2 KB for
  10,000), but a second reader clears the first one's bit, and clearing is per reader.
**Sources:** no measurement for this exists in writing, so the evidence is an experiment run here:
`tmp/t4-change-tracking` (not committed), a 62-slot ring over a real `RowSource` of 10,000 rows by 8 columns
(480 visible cells, 2560×1440 at 24-high rows), 500 warm-up and 10,000 measured frames per strategy, each
frame scrolling a row and reporting 1,000 changed rows, with the source's reporting inside the timed region
and a text checksum per frame proving every strategy produced the same text. Release, this PC, while the
owner's game ran (the job keeps agents off its cores), so these are the numbers of a busy machine:

| Strategy | Contiguous 1,000 rows (median / mean / p99 / max µs) | Scattered every tenth row (same) | Cells formatted a frame, scattered | Bytes held |
|---|---|---|---|---|
| Rebuild all | 44.60 / 42.01 / 53.30 / 96.20 | 20.60 / 21.64 / 33.70 / 83.60 | 504 | 226,736 |
| One coalesced range | 44.70 / 40.60 / 47.90 / 99.90 | 21.10 / 22.91 / 36.70 / 63.90 | 504 | 226,736 |
| Sixteen ranges | 44.90 / 40.75 / 47.90 / 110.40 | 40.30 / 47.48 / 76.40 / 711.50 | 498.5 | 226,864 |
| Change count a row | 44.80 / 40.63 / 47.70 / 70.30 | 8.10 / 9.73 / 14.40 / 133.60 | 65.7 | 266,736 |
| Changed bit a row | 44.40 / 40.41 / 47.60 / 70.80 | 8.30 / 10.16 / 15.50 / 55.30 | 58.0 | 227,992 |

The four ways cost the same when the 1,000 changed rows are one block over the view (the view is inside the
block, so every visible cell is rebuilt however it is found). They part when the changes are scattered: per-row
marking formats 58 to 66 cells a frame instead of all 504 and runs 2.5 times faster, and the sixteen-range
list is the worst of all, twice the cost of rebuilding everything, because a range list is searched per row.
What `m5-layout-tree` keeps from this is the shape, not the numbers: a widget that holds built output per item
asks its source "has this item moved since I read it" per item, and the answer is a number the source owns.
**Chosen:** a change count a row, in `RowSource`. It is as fast as the bit (within the noise of a busy PC),
costs 40 KB for 10,000 rows where the bit costs 1.2 KB (both nothing beside the 227 KB the ring already
holds), and is the only per-row option that two readers can share, because nothing clears it. The table stores
the count it read with the row's slot and compares for inequality, so even a count that wrapped reads as
changed. A reported row whose value did not actually move is formatted into a scratch buffer and compared with
the slot's characters, so it costs the format and not the layout; `0` rebuilt is what a frame reports then.

## 2026-12-21 — T4 done: cell text is built again only where a value moved

**What changed**
- `RowSource` holds a change count per row and gains `protected void ReportChanged(int firstRow, int rows)`,
  which a derived source calls as it writes new values in. A range outside the source is refused with
  "Rows 4 to 6 were reported changed, but the source has 6 rows." The counts are bumped unchecked and compared
  for inequality, so a count that wrapped past two billion still reads as changed. `internal ChangeCountOf` is
  how a table in the same assembly reads one.
- `CellText` keeps, beside the ring of text slots, the row each slot of rows holds and the change count that
  row had when the slot was read. `MustReread(row)` claims the slot and answers whether the row's cells have
  to be read again (another row's slot, or a count that moved); `Reread(row, column)` formats the value into a
  scratch buffer, and only when those characters differ from the slot's does it write them, lay the text out
  again, stamp the cell with the layout and count it. `WidthOf` answers the width a slot already has, so a
  frame that rebuilds nothing still produces full cells.
- `TableWidget` gained `CellTextsRebuilt` (how many of the laid-out cells the last layout wrote the text of)
  and `WasRebuilt(cell)`, which refuses a cell the last layout did not lay out, like `TextOf` does.
- The slot-to-row map is sized apart from the cell buffers and reset whenever the count of slots changes: a
  slot array just made reads as holding row 0, and a different count of slots sends rows to other slots, so no
  slot can be trusted to hold the text of the row that now lands on it. A source of no columns leaves the cell
  buffers empty at every area size, which is why the two sizings are separate (it crashed when they were one).

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 95.9s (build 33.3s, fast tests 57.4s, guard scan 4.6s).
  Three earlier runs were red only on the 3-second fast-test cap, in unrelated CLI, render and determinism
  tests, while the owner's game ran; the same tests passed in the green runs before and after. Nothing was
  changed for them.
- `TableRebuildTests` (10 tests): `LayOut_TheFirstLayout_BuildsTheTextOfEveryVisibleCell` (9 of 9 cells);
  `LayOut_AFrameInWhichNothingChangedAndNothingScrolled_BuildsNoCellTextAgain` (0, text intact);
  `LayOut_AReportedRangeReachingPastTheViewAndOverUnchangedRows_BuildsOnlyTheChangedVisibleCells` (a range
  over rows 1 to 4 with one changed value inside the view and one outside it: exactly one cell, and it is the
  changed one); `LayOut_ScrolledByOneRow_BuildsOnlyTheCellsOfTheRowThatCameIntoView` (3 cells, all of the new
  row, and the rows already on screen kept their text);
  `LayOut_ARowWhoseValueChangedWhileItWasOutOfView_BuildsItsTextWhenItComesBack`;
  `LayOut_InATallerAreaThanBefore_BuildsTheTextOfEveryCellItLaysOut`;
  `LayOut_ASourceOfNoColumns_LaysOutNoCells`;
  `WasRebuilt_ACellTheLastLayoutDidNotLayOut_ThrowsNamingTheRow`;
  `ReportChanged_ARangeWhoseLastRowIsPastTheSource_ThrowsNamingTheRangeAndTheRowCount`;
  `ReportChanged_ARangeOnASourceOfNoRows_ThrowsNamingTheRangeAndTheRowCount`.
- `TableTextAllocationTests.LayOut_AWarmedFrameWithAThousandRowsReportedChanged_AllocatesNothing`: the
  `table-load` shape with a thousand rows' numbers moved and reported every frame and the view scrolled a row,
  20 warm-up and 500 measured frames, 0 bytes.
- Looked at it, not only the tests: a scratch program (`tmp/t4-table-look`, not committed) laid the
  `table-load` shape out and printed a line of JSON a frame. First layout 480 of 480 cells rebuilt; a still
  frame 0; scrolled one row 8 (the one row that came in); a thousand rows reported changed out of view 0; a
  thousand reported with sixty of them in view 300 (sixty rows times the five number columns, the three text
  columns holding the same name); a thousand reported without moving a value 0.

**Notes for review**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `RowSource.ReportChanged`, `TableWidget.CellTextsRebuilt`
  and `TableWidget.WasRebuilt` are the three members this task adds, and the analyzer requires a line for each.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` is T3's note, unchanged here.

**Decisions**
- The decision record above (where the "this row changed" news lives), and A2 in questions.md for the owner.
- Staleness is decided per row and the comparison per cell: a row is claimed once and then each of its cells
  is formatted and compared, because the source reports rows, not cells, and the format into scratch is what
  the comparison costs anyway. Chose this over a change count per cell: a count per cell would cost 8 times the
  memory in the source and tell the table nothing it does not learn from the comparison.
- `WasRebuilt` refuses a cell outside the last layout rather than answering false, the same rule `TextOf` and
  `GlyphsOf` already follow, so a caller cannot read "not rebuilt" out of a cell the table never laid out.

**Follow-ups (not tasks)**
- A row whose text is identical after a change still costs the format of all its cells. A source that reports
  far more rows than really move pays for it; nothing in `table-load` does (it moves what it reports).
- `ChangeCountOf` is internal, so only the UI assembly can read the counts. A control-API view of "how stale
  is this row" would need it public; nothing asks yet.

## 2026-12-22 — T5 done: the laid-out table written as quads and glyph runs

### Decision: What shape does the UI draw list have? (T5, 2026-12-21)
**Options:** (A) one array of commands tagged by kind, walked in order; (B) separate quad and glyph-run arrays,
each in draw order, quads before runs; (C) separate arrays plus a third array giving the interleaved draw
order; (D) separate arrays with the glyph run pointing into the text layout's own glyph buffer instead of
copying the glyphs. Measured in `tmp/t5-draw-list` (Release, 500 warm-up plus 10,000 measured frames, 540
quads / 480 glyph runs / 3,600 glyphs / 1,020 tagged commands, this PC with the owner's game running), build
and walk time in microseconds as median/mean/p99/max, two runs:

| Shape | run 1 build | run 1 walk | run 2 build | run 2 walk |
|---|---|---|---|---|
| A tagged array | 5.90/6.56/9.60/3629.10 | 2.20/2.32/4.50/21.40 | 6.40/6.85/10.50/448.20 | 2.30/2.53/4.40/18.80 |
| B split arrays | 6.60/6.66/6.90/13.50 | 1.90/1.95/2.00/5.60 | 7.10/7.78/11.10/159.30 | 2.10/2.54/4.00/1276.50 |
| C split + order array | 7.30/7.42/9.70/19.50 | 2.30/2.38/3.70/6.00 | 7.30/7.41/9.10/62.10 | 2.40/2.44/3.60/18.70 |
| D split, no glyph copy | 5.50/5.54/6.60/141.30 | 2.00/2.00/3.30/26.50 | 5.30/5.32/5.70/13.80 | 2.00/1.99/2.70/14.50 |

**Sources:** the experiment above; no measurement was taken from memory. A and B are within noise of each
other (about 8.5 to 9.2 microseconds to build and walk, roughly 1 percent of the 1 ms frame budget); C is
clearly the worst of the three and buys nothing the table needs; the glyph copy costs about 1.3 to 2
microseconds a frame (B against D). Every shape held about 260 KB and allocated nothing after warm-up.
**Chosen:** B. The GPU side `m5-layout-tree` will build needs one vertex buffer of quads and one text pass per
pixel size; separate arrays hand each pass a contiguous span with no filtering, while A would make the quad
pass skip over glyph runs. The interleaved order of C only matters once something draws over a glyph run,
which no table does: quads are the row's background and its cell boxes, under its own text.

Draw order: every quad first, per row the background then that row's cell boxes left to right, then every
glyph run in row-then-column order. A dropped or reordered item fails
`WriteDrawList_TheSmallTable_WritesEveryQuadInDrawOrder` or `…WritesEveryGlyphRunInDrawOrder`, which assert
the whole content of both arrays.

**Chose copying the glyphs into the list over pointing at the text layout's buffer** (B over D, about 1.5
microseconds a frame): the list is then a complete description of the frame, so the renderer does not have to
be handed the table's text store as well, and a table that rebuilds a cell's text mid-frame cannot change
glyphs the list already refers to.

**What changed:** `DrawQuad` (rectangle and tint), `DrawGlyphRun` (position, first glyph, glyph count, pixel
size, tint), `TableTints` (the three colours a table is given, it invents none) and `UiDrawList`, a list over
three caller-owned arrays with `StartFrame` and read-only spans. `TableWidget.WriteDrawList(list, tints)`
writes the visible rows into it and throws with all three rooms and needs when the buffers are too small.

**Evidence:** `pwsh scripts/check.ps1` — GREEN in 52.9s. 13 tests in `TableDrawListTests` (whole-content quad
and glyph-run assertions, the glyph copies, an empty cell writing no run, an identical rebuild, a scroll
moving only the rows that stayed, the three too-small-buffer messages, appending without `StartFrame`, and a
table of rows with no columns writing nothing) and
`WriteDrawList_AWarmedFrameOfTenThousandRowsWrittenToADrawList_AllocatesNothing` — 0 bytes for a warmed frame
that scrolls, changes rows and writes the list at the `table-load` size.

**Looked at it:** `tmp/t5-look` printed the real list as JSON at the `table-load` shape (2560×1440, 10,000
rows, 8 columns): 540 quads (60 rows × 9), 480 glyph runs, 3,126 glyphs; the first quads are the 2560-wide
background then the 320-wide boxes with the right tints, the first runs sit at (0,0), (320,0) and (640,0) and
decode to "Iron ore", "-2" and "0.0000000007"; the last run is at (2240,1416). Built again from the unchanged
tree the two lists are identical; after a scroll of one row every row that stayed moved up exactly 24 and only
the nine items of the row that came into view differ.

**Note for review:** `src/Economicon.UI/PublicAPI.Unshipped.txt` — the draw list's public types, which the
task requires be declared.

**Follow-ups (not tasks)**
- Three unrelated fast tests went over the 3 s limit on the first check run of the session while the owner's
  game was running (a save-reading test, a two-run replay test and a four-peer scenario, 5.3 s, 5.2 s and
  3.1 s), and all three were well under it on the immediate re-run. Timing flakes on a busy PC, not a
  regression; worth watching if they recur.
- A glyph run carries its pixel size so a renderer can batch by font atlas, but every run a table writes has
  the same one. A tree that mixes sizes would let the renderer sort by it; nothing does yet.

## 2026-12-22 — T6 done: sort by any column, stably, and right again after rows change

### Decision: How does a table sort ten thousand rows without allocating? (T6, 2026-12-22)

**Question:** Which sort builds the display order, how are ties broken, and is a sort faster from the
previous order or from the source's own?

**Options**

- *A framework sort of the index array* (`Span.Sort`, `Array.Sort`) with a comparer. Simplest, but every
  comparer-taking overload allocates: measured on 10,000 ints, 20 warm-up and 100 measured runs, a struct
  comparer costs 96 B a sort, a boxed `IComparer<int>` 64 B, `Array.Sort` with a boxed comparer 64 B. Only
  the `Comparison<int>` delegate overloads allocate 0 B, and those are a delegate call per comparison. A
  sort on the frame path has a 0-byte budget, so the comparer overloads are out from the start.
- *A hand-written stable merge sort of the index array* with a struct comparer, over keys read into arrays
  of the table's own before the sort.
- *A hand-written LSD radix sort* of the number keys (8 passes of 8 bits, the sign bit flipped so signed
  `long` sorts in unsigned order). Cannot sort text, so the table would carry two sorts.
- *An insertion sort from the previous order*, on the idea that a re-sort moves few rows.

**Sources:** measured here, no published numbers used. `tmp/t6-alloc` (allocation probe) and `tmp/t6-sort`
(the four candidates against `OrderBy`), both Release, neither committed.

**Measurements** — 10,000 rows, each of the three column kinds, 20 warm-up and 200 measured sorts, 1,000
values moved between sorts, on this PC with nothing else running. "same" sorts the column it is already
sorted by; "switch" sorts a different column from the last. Microseconds, and bytes over the measured runs:

| Kind | Sort | Case | Median | 99th | Max | Bytes |
|------|------|------|-------:|-----:|----:|------:|
| whole | merge from source order | same asc | 613 | — | — | 0 |
| whole | merge reusing the order | same asc | 151 | — | — | 0 |
| whole | radix from source order | same asc | 145 | — | — | 0 |
| whole | merge from source order | switch asc | 516 | 554 | 560 | 0 |
| whole | merge reusing the order | switch asc | 676 | 686 | 687 | 0 |
| whole | insertion reusing the order | switch asc | 1,677 | 1,727 | 2,420 | 0 |
| whole | radix from source order | switch asc | 121 | 134 | 194 | 0 |
| whole | `Array.Sort(Comparison)` | switch asc | 586 | 630 | 633 | 0 |
| whole | merge from source order | same desc | 676 | 727 | 752 | 0 |
| whole | merge reusing the order | same desc | 137 | 180 | 201 | 0 |
| whole | radix from source order | same desc | 130 | 147 | 155 | 0 |
| whole | `Array.Sort(Comparison)` | same desc | 940 | 1,349 | 1,384 | 0 |
| whole | merge reusing the order | switch desc | 693 | 821 | 822 | 0 |
| fixed | merge from source order | same asc | 596 | 615 | 632 | 0 |
| fixed | merge reusing the order | same asc | 69 | 82 | 86 | 0 |
| fixed | radix from source order | same asc | 157 | 182 | 228 | 0 |
| fixed | merge from source order | switch asc | 592 | 661 | 933 | 0 |
| fixed | merge reusing the order | switch asc | 91 | 138 | 140 | 0 |
| fixed | merge reusing the order | switch desc | 194 | 263 | 274 | 0 |
| text | merge from source order | same asc | 1,205 | 5,127 | 5,142 | 0 |
| text | merge reusing the order | same asc | 113 | 128 | 177 | 0 |
| text | insertion reusing the order | same asc | 433 | 445 | 451 | 0 |
| text | merge from source order | switch asc | 1,231 | 1,526 | 1,625 | 0 |
| text | merge reusing the order | switch asc | 1,391 | 1,817 | 1,855 | 0 |
| text | insertion reusing the order | switch asc | 2,305 | 2,901 | 3,237 | 0 |
| text | merge from source order | switch desc | 1,210 | 1,316 | 1,342 | 0 |
| text | merge reusing the order | switch desc | 1,383 | 1,548 | 1,602 | 0 |

The `fixed` "switch" rows understate a real column switch: the experiment made that column's values from the
other column's, so its order was partly the one the sort started from. The `whole` and `text` switch rows
carry the evidence instead.

Every candidate gave the identical order, and every one matched a reference `OrderBy(key).ThenBy(row)` (and
`OrderByDescending(key).ThenBy(row)` descending, and `OrderBy(text, Ordinal)` for text).

**Chosen:** one hand-written stable merge sort for all three kinds, over the array of source row numbers,
with a struct comparer and the keys read out before the sort; ties broken on the ascending source row number
whichever way the column is sorted; and the previous order reused only when the sort column, the direction
and the row count are all unchanged, otherwise the source's own order.

Why: reuse and a fresh start are each the better half of a clear split — reuse wins 4 to 9 times over when
the same column is sorted again (69–151 µs against 596–676 for numbers, 113 against 1,205 for text) and loses
by 1.3 to 2 times on a column switch (676 against 516 for numbers, 1,391 against 1,231 for text), because the
order a different column left behind is worse than no order at all for the merge's "already in order"
short-circuit. One `if` buys the better cell of both. Radix is the fastest for numbers (121–157 µs) but
cannot sort text, so taking it would mean two sorts in the table and a kind-dependent order; merge's worst
measured median, 1.39 ms for text on a column switch, is a fifth of the 6.9 ms frame and the scenario sorts
once every 144 frames. Insertion from the previous order is rejected outright: 1.7–3.2 ms on a switch, worse
than everything. The tie-break is on the row rather than on the starting order because only then is the
comparison a total order, which is what makes two sorts of the same values give the same answer however the
table got there.

**What it costs to change later:** `RowOrder` is internal and the public surface is `SortBy`, `SortedColumn`,
`SortedDirection` and `SortedRows`, so swapping in radix for the two number kinds, or dropping the reuse,
changes that one file and its own tests and nothing a game or mod touches. The tie-break is the part that
would be felt outside: a different one changes the order the table shows for tied values, and the tests state
that order row by row.

**What changed:** `SortDirection` (ascending, descending) and `RowOrder` (the permutation, the keys, the
merge sort and the two struct comparers) are new. `TableWidget` gained `SortBy`, `SortedColumn`,
`SortedDirection`, `SortedRows` and `SourceOrder`, and now walks positions in the sorted order instead of
source rows. `LaidOutCell` gained `Position`, its first field: the cell's place in the order the table shows.
`CellText` keys its slots on that position instead of on the row, because under a sort two visible rows can
land on one slot (rows 5 and 67 with 62 slots) while two visible positions never can; the row is still what
its value and change count are read by.

**Evidence:** `pwsh scripts/check.ps1` — GREEN in 47.3s. 20 tests in `TableSortTests`: the order of a
reference `OrderBy` for each of the three column kinds in both directions and over 200 generated sources
(`SortBy_AnyGeneratedSource_GivesTheOrderOfAReferenceSort`), a new table starting in the source's own order,
the source's own rows untouched by a sort, tied values in row order both ways, the identical order from
repeated sorts and from a source rebuilt from the same seed, the rows and text a layout shows before and
after a changed range moved rows across the view
(`SortBy_AfterAChangedRangeMovedRowsAcrossTheView_ShowsTheRowsAndTextOfASortOverTheNewValues`), a source that
grew under a sort, an empty source and a source of one row, and a column the source does not have. Two new
allocation tests prove the 0-byte budget at the `table-load` size:
`SortBy_AWarmedTableSortedAgainAfterItsValuesMoved_AllocatesNothing` (the reuse path) and
`SortBy_AWarmedTableSortedByEachColumnKindBothWays_AllocatesNothing` (the fresh-start path, both directions,
all three kinds). All 360 tests of `Economicon.UI.Tests` pass.

**Looked at it:** `tmp/t6-look` (not committed) printed the real table as JSON at the `table-load` shape
(2560×1440, 10,000 rows, 8 columns). Unsorted it reports no sort column and the order 0…9. Sorted ascending
on the whole-number column, whose values fall as the row rises, the order is 9999, 9998, 9997… and the first
row shown is 9999 reading "-10000"; descending it is 0, 1, 2… again. Sorted ascending on the text column the
order is 2, 5, 8, 11, 14… — every "Coal" row first, ordinal order before "Grain" and "Iron ore", ties in row
order. Sorted descending on the fixed-point column it is 9999, 9998, 9997…. Then 2,000 rows' values moved far
past the rest and were reported: the order and the visible text did not change and no cell text was rebuilt,
which is what "a reported change does not re-sort by itself" looks like; sorting again brought 1999, 1998,
1997… to the top and rebuilt all 480 visible cells. Rows laid out stayed 60 (the 60 the area shows) in every
one of the seven looks.

**Note for review:** `src/Economicon.UI/PublicAPI.Unshipped.txt` — `SortDirection`, the table's four sort
members and `LaidOutCell.Position`, which the task's public surface requires be declared.

**Test changes:** `WasRebuilt_ACellTheLastLayoutDidNotLayOut_ThrowsNamingTheRow` and
`TextOf_ACellTheLastLayoutDidNotLayOut_ThrowsNamingTheRow` are renamed to `…ThrowsNamingThePosition`, and the
first now expects "position 5" instead of "row 5": a cell is found by its position now, so that is what the
message names. The five existing `LaidOutCell` expectations gained the new first field, which equals the row
in every one of them because those tables are unsorted.

**Follow-ups (not tasks)**
- Radix for the two number kinds is 3 to 5 times faster than merge from the source's own order (121–157 µs
  against 516–676). Worth revisiting only if T7's benchmark shows the sorting frame near its budget; it would
  mean a second sort in the table, so it is not worth it otherwise.
- Text sorts on the 32 characters a cell shows (A3). Nothing in the repo has text that long in a table.

## 2026-12-22 — T7 done: the table load runs in `econ bench` and reports its frame

**What changed.** `econ bench engine --only engine:table-load` runs goal.md's *Performance* shape on the CPU
alone and reports what a frame of it costs.

- `src/Economicon.Cli/TableLoad.cs` is the load: one table of 10,000 rows by 8 columns (text, `long` and
  `Fixed64`), a 2,560 by 1,440 area, 24-unit rows (60 visible), a thousand rows' values moved and reported
  every frame, the view scrolled a row a frame, and a re-sort by a changing column and direction every 144th
  frame. A frame lays out the tree, starts the draw list and writes the table into it; the moved values and
  the scroll happen in `BeforeEachTick`, outside the frame the bench times but inside the bytes it counts, so
  the timed work is layout, sorting, cell text and the draw list and nothing that feeds them.
- `src/Economicon.Cli/EngineSuite.TableLoad.cs` makes the scenario and `EngineSuite.Budgets.cs` holds its size
  (288 warm-up frames — two sorts' worth — and 10,000 measured frames) and its budget. `EngineSuite.cs` gained
  one line: `TableLoadScenario()` appended before `SnapshotDiffScenario()`.
- `src/Economicon.Cli/FixedAdvanceFace.cs` and `TableLoadRows.cs` are the face and the row source the
  scenario measures with, beside it in the Cli.
- The report answers goal.md's *Visibility*: the harness's median, 99th percentile, maximum and bytes a frame,
  counts for `framesRun`, `sortsRun`, `visibleRows`, `rowsLaidOut`, `cellTextsRebuilt` and the sorting frames'
  own median and maximum beside the other frames', and `lastTick` with the last frame's number, whether it
  sorted, the sorted column and direction, the scroll offset, the rows it laid out, the cell texts it read
  again and the quads, glyph runs and glyphs it wrote.

**The first Release pass (the owner's PC).** AMD Ryzen 9 9950X3D, x64, Windows, the agent job's 16 logical
processors (16–31), the owner's own machine with the usual desktop running; seven passes, four of them four at
a time, then five more to record the baseline. Medians 6.4 to 6.8 µs, 99th percentiles 64.9 to 124.9 µs,
slowest frames 0.736 to 1.503 ms — every slowest frame a frame that sorted. A sorting frame's median is 332.6
to 355.7 µs, about 53 times a frame that does not sort (6.3 to 6.8 µs). 0 bytes a frame in every pass, 0
hitches, 60 rows laid out a frame (the 60 the area shows, inside the budget's visible rows + 2), 1,151,710
cell texts read again over 10,288 frames. The maximum is a fifth of design section 9's 6.9 ms frame, so
nothing here needs the next child to do anything about a frame-eating sort.

**The first baseline** is `benchmarks/baselines.jsonl`'s one new line for `engine:table-load` (median 6,500
ns, 99th percentile 67,000 ns, maximum 757,100 ns), written by `econ bench … --record` over its own five runs;
goal.md grants this first baseline. The file is kept in scenario order, so the line went in at its place and
nothing else in it changed. A pass then exits 0 with `passes: true` and the baseline comparison reading −1.5 %
on the median.

### Decision: what the provisional 99th percentile and maximum should be (T7, 2026-12-22)
**Options:** (a) the suite's convention — about 1.9x the slowest median measured and 2.5x the worst 99th
percentile (`EngineSuite.Budgets.cs`, fixed-math's record from work/m1-fixed-math/progress.md T6); (b) leave
goal.md's 1 ms median and put no figure on the 99th percentile or the maximum, as art-load does for a frame
whose shape is not a typical one.
**Sources:** the twelve Release passes above; the budgets and their records already in
`src/Economicon.Cli/EngineSuite.Budgets.cs` (diag-load, fixed-math, dmath, sprites-load, art-load);
`src/Economicon.Cli/ScenarioReport.cs` for what the baseline comparison catches that a budget does not.
**Chosen:** (a), with the median at 50 µs rather than 1.9x. The median held between 6.4 and 6.8 µs across
every pass, loaded or not, so 1.9x (12.7 µs) would be sound arithmetic; but these are frames of microseconds
sharing cores with the owner's game, and a budget is the thing no agent may loosen, while the baseline
comparison already reports a change of a few percent. 50 µs is 7.5x the slowest median: a regression of more
than seven times fails the pass outright, and anything finer is caught as a percentage against the baseline.
The 99th percentile is 300 µs (2.4x the worst measured) and the maximum 3 ms (2x the slowest frame), both of
which varied by half a pass to a pass; the maximum stays well under the 6.9 ms frame. All three may be
tightened later and none may be loosened.

**Routine choices.** The fixed-advance face and the row source sit in the Cli beside the scenario rather than
being shared with the UI tests: a source project cannot reference a test project, and the Cli must not take a
reference on `Economicon.Testing` or NUnit. The face refuses to rasterize a glyph instead of returning pixels
nothing measures, which is the boundary of a mechanism whose inputs are not all listed, with a test for that
refusal (`Rasterize_TheFaceTheTableScenariosMeasureWith_RefusesToDrawAGlyph`). The load times each frame
itself because the harness reports one median over a pass and a sort every 144th frame would hide in it; both
readings come from the same clock and `ScenarioMeasurement.Nanoseconds`'s own rule, so they can be read beside
each other. The scroll wraps after 9,941 rows because a table clamps its offset to its source, so without
wrapping a 10,000-frame pass would stop scrolling part way.

**Evidence:** `pwsh scripts/check.ps1` — GREEN in 72.2s. `TableLoadAllocationTests` proves 0 bytes over 24
warmed frames of the full-size shape with a sort every fourth frame, and that the frames really ran (frames,
sorts, cell texts read again, 60 rows laid out). `BenchTableLoadReportTests` runs the real command, parses the
JSON back and asserts the times, the bytes, every count and `lastTick` against what the pass ran:
`Bench_ATableLoadPass_ReportsItsTimesBytesAndWhatItsFramesLaidOut` and
`Bench_ATableLoadPass_ReportsWhatItsLastFrameLaidOutAndDrew`. `FixedAdvanceFaceTests` covers the face's
metrics and its refusal to draw. `EngineSuiteRegistrationTests` and `EngineSuiteTests` pin the scenario in the
suite's order, among the ones that count something, and not among the ones that may allocate.

**Looked at it:** the Release command itself, both ways. `econ bench engine --only engine:table-load` prints
`ok engine:table-load: median 6400 ns, 99th percentile 64900 ns, maximum 897500 ns, hitches 0, bytes 0`, the
two baseline lines, `produced 10288 frames of 10000 rows by 8 columns, 60 rows laid out a frame, 72 sorts,
1151710 cell texts read again`, the `last tick` object and all nine counts; `--json` gives the same numbers as
one object, which is what the report test parses.

**Notes for review:** `src/Economicon.Core/PublicAPI.Unshipped.txt` and `src/Economicon.UI/PublicAPI.Unshipped.txt`
are listed as changed by earlier tasks of this goal (T1 to T6 declared the UI's public surface and the
benchmark scenario's `LastTickJson`); T7 changed neither.

**Test changes:** `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget` and
`Scenarios_TheOthers_CountNothing` gained `engine:table-load` — the first pins the suite's scenario order, the
second the scenarios that report counts, and the task adds one of each.

**Follow-ups (not tasks)**
- A sorting frame costs about 53 times a frame that does not sort (333 µs against 6.3 µs) and is every pass's
  slowest frame. It is a fifth of the frame at 144 fps, so nothing is wrong; but if a game sorts more often
  than once a second, or the radix sort of T6's follow-up is ever wanted, this is the number to watch.
- The 99th percentile is ten times the median because 0.7 % of frames sort. A game that wants a steadier
  frame would spread a sort over frames; nothing in this goal asks for that.

## 2026-12-22 — T8 done: the handover to `m5-layout-tree`, and the game repo's full gate

### What `m5-layout-tree` keeps or replaces

**Widget storage — keep the flat array of structs with child spans; replace the descent, not the storage.**
`WidgetTree` (src/Economicon.UI/WidgetTree.cs:12) is one `Widget[]` of `(FirstChild, ChildCount, Table,
Rectangle)` with the root at index 0, children contiguous, and widgets addressed by `int`. The measurement
that says so is T1's (progress.md, *How does the retained widget tree hold its widgets?*): at the
`table-load` shape, 551 widgets, it builds in 4.1 µs against 18.9 for reference nodes and rebuilds in **0
bytes** against 54,032 — and 54 KB a frame fails this goal's zero-bytes budget whatever the time, so the
general tree cannot be nodes with child lists either. The same table says what to replace: the *recursive
call per widget* is the slow walk (33.4 µs at 4,511 widgets, worse than reference nodes' 11.3 µs), while an
explicit stack over the same array is 10.0 µs. A general tree descends parent-to-child for real, where this
goal's single table only needed the linear sweep (1.8 µs at 551), so `m5-layout-tree` writes the explicit-stack
descent and must not write a `LayOut()` that calls itself per widget. What it replaces outright is
`WidgetTree.AddTable` and the `Table` field: one `int` naming a table is a one-widget-kind stand-in, and a
general tree needs a kind tag and a per-kind payload index in its place. `RectangleOf` and the
build-then-lay-out shape stay.

**Change tracking — keep the per-row change count in the source and the fixed-stride ring; replace nothing,
add the eviction sweep.** The source owns a count a row, bumped by `ReportChanged` (`RowSource`,
src/Economicon.UI/RowSource.cs:13, `ChangeCountOf` at :59), and the consumer stores the count it read beside
the built output and compares for inequality (`CellText.MustReread`, src/Economicon.UI/CellText.cs:118). T4's
measurement is the evidence (progress.md, *How does a table know which cell texts to build again?*): with
1,000 rows changing scattered through 10,000, per-row marking formats 58–66 cells a frame instead of all 504
and runs 2.5× faster (8.1 µs median against 20.6), while a *list of sixteen ranges* is the worst of every
option measured (40.3 µs, twice the cost of rebuilding everything) because a range list is searched per row.
So `m5-layout-tree` keeps counts and must not replace them with changed-range lists however many widgets
read the source. The count, not a bit, is what lets two widgets read one source without clearing each
other's news, which is exactly the case a general tree creates (a table and a chart over the same rows). The
holding side also stays: T3's ring of fixed-stride slots addressed by `position % rowSlots`
(src/Economicon.UI/CellText.cs:208) is 9.04 µs a frame at 0 bytes against 33.47 µs and 3,250 bytes for the
dictionary-of-strings shape every mainstream toolkit uses, and holds the same 162,688 bytes for ten thousand
rows as for fifty. What must be *added* rather than replaced: today the ring is cleared whole when its slot
count changes (CellText.cs:97) and a row that changed off screen is caught because its count is compared the
moment layout reaches it; a tree whose widgets come and go needs the same comparison at the point a widget is
realized, or stale output will be drawn from a slot a different item now owns.

**Sorting — keep all of it; it is already behind a seam that costs one file to change.** One hand-written
stable merge sort over the array of source row numbers, keys read out first, ties broken on the ascending
source row number, and the previous order reused only when column, direction and row count are all unchanged
(`RowOrder`, src/Economicon.UI/RowOrder.cs:11). T6's measurement is the evidence: every comparer-taking
framework overload allocates (96 B for a struct comparer, 64 B boxed), which rules them out on a frame path
outright; reuse wins 4–9× when the same column is sorted again (69–151 µs against 596–676 for numbers, 113
against 1,205 for text) and loses 1.3–2× on a column switch, so the one `if` buys the better half of both;
radix is fastest for numbers (121–157 µs) but cannot sort text. `m5-layout-tree` should not generalize
sorting at all — it is per-source-order state, not per-widget state, and `RowOrder` is internal behind
`SortBy`/`SortedRows`, so swapping in radix for the two number kinds later touches one file and its tests.
The one thing a general tree must preserve is the tie-break on the source row rather than on the order the
sort started from: only that makes the comparison a total order, which is what makes two widgets sorting the
same values agree.

### What changes when rows differ in height, a scale factor arrives, and the list is drawn on the GPU

**Rows of different heights.** Four places assume one `RowHeight`: the first visible row is
`ScrollOffset / RowHeight` (src/Economicon.UI/TableWidget.cs:235), the slot count is
`(area.Height / RowHeight) + 2` (:223), the scroll clamp is `RowCount * RowHeight - areaHeight` (:313), and
the first row's partial offset is `ScrollOffset % RowHeight` (:239).
T2's decision record chose the divide over a running sum knowing this, and recorded that both were far inside
the frame so the numbers did not decide it. With variable heights all three become a prefix sum over heights:
the clamp and the first visible row need a cumulative-height array (O(rows) to build, binary search per
frame) or an estimate plus correction, which is the one piece of this goal's layout that a general tree
genuinely replaces rather than keeps. The ring itself survives untouched — `position % rowSlots` does not
care what a row's height is, as long as the slot count covers the tallest run the area can show, so the slot
count becomes `area.Height / smallestRowHeight + 2` and the held bytes grow with the ratio of tallest to
shortest row, not with the row count.

**A scale factor.** Every coordinate here is an `int` in one logical unit that is also one device pixel:
`LaidOutRect(int X, int Y, int Width, int Height)` and `DrawQuad` carry no scale, and `CellText` is built for
exactly one `_pixelSize` fixed at construction (CellText.cs:34), with each cell's cached width measured by
the face at that size. So a scale change is not a transform at draw time: it changes the glyphs and every
cached width, which means the whole ring is rebuilt — which the existing `EnsureRoomFor` path already does
when the slot count changes, and which the per-row change counts cannot detect, because nothing about the
rows moved. `m5-layout-tree` therefore needs an explicit "the scale changed, everything built is stale"
invalidation beside the per-row comparison, and must decide whether widths round per column (columns stay
aligned, total width drifts) or by running sum (total exact, column widths vary by a pixel). Nothing in this
goal forces that choice; it is a real one and belongs with the general tree.

**Drawn on the GPU.** The draw list was already shaped for it, which is why T5 chose split arrays over a
tagged command array: quads in one contiguous span and glyph runs in another hand a vertex pass and a text
pass each a span with no filtering, and a glyph run carries its `PixelSize` so a renderer can batch by atlas
(src/Economicon.UI/DrawGlyphRun.cs:22). The measurement behind that is T5's: the split array and the tagged
array are within noise (about 8.5–9.2 µs to build and walk, ~1 % of the frame), so the shape was chosen for
what the GPU side needs, not for CPU speed. Three things change at the GPU. First, the glyph *copy* becomes
the question it was already measured as: copying costs 1.3–2 µs a frame against pointing into the text
layout's own buffer, and it was taken so the list is a complete description of a frame; if the renderer
uploads glyph positions straight from the ring instead, that 1.5 µs comes back and the list stops being
self-contained. Second, the items carry no clip rectangle and no texture or atlas id — a table clipped to a
scroll container, which this goal's *Scope* excludes, needs one or the other, either per quad or as a scissor
command the split arrays currently have nowhere to put. Third, `UiDrawList` writes into caller-owned arrays
with `StartFrame`; drawing on the GPU means those arrays are, or feed, a mapped upload buffer, so the array
the list writes into becomes the renderer's, and the "whole list rebuilt every frame" shape this goal measured
(0 bytes, identical lists from an unchanged tree) is what makes that safe.

### The game repo's full gate

Run at 2026-12-22T04:11Z from `C:\Users\Trenton\source\repos\tradegame-game` (clean, on `main` at `ea0ed96`):

```
$env:EngineRoot = 'C:/Users/Trenton/source/repos/economicon--m5-table-spike/'
pwsh -NoProfile -File scripts/check.ps1 -Full
```

`[ok] build 7.2s`, `[ok] tests (all) 3.4s`, `[ok] guard scan 0.1s`, **GREEN in 10.7s**, no "Notes for review".
The machine is the owner's PC: AMD Ryzen 9 9950X3D, Windows 11 (10.0.26300), x64, inside the agent job's 16
logical processors, with the owner's desktop running as usual.

The engine really was this worktree: `src/Game/obj/Game.csproj.nuget.dgspec.json` resolves to
`economicon--m5-table-spike`, and the `Economicon.Core.dll` in `src/Game/bin/Release/net10.0/` is from this
run and contains `TryFormat`, the `Fixed64` member T3 added on this branch. `git status --porcelain` in
`tradegame-game` is empty before and after, so no file in that repo changed; only ignored `bin/` and `obj/`
were written. The game repo's `scripts/check.ps1` forwards to the engine checkout it finds by walking up, so
the gate script and `quality/` came from `../economicon` (clean, on `main` at `deb38a0c`) — `diff -r` says
that checkout's `quality/` and `scripts/check.ps1` are byte-identical to this worktree's, and this branch
changes neither, so the run is the same gate either way.

**No failure to attribute.** The run was green, so no new task and no follow-up is owed under this task's
third criterion.

**Routine choice.** Pointed the engine with the `EngineRoot` environment variable rather than `-p:EngineRoot=`
on a hand-written `dotnet build`: `Directory.Build.props` documents the property as the override,
environment variables reach MSBuild as properties, and this way the repo's own `scripts/check.ps1 -Full` is
what ran, which is what the task asks for. The limit is recorded above: `Directory.Packages.props` finds the
engine by walking up rather than through `EngineRoot`, so package versions came from `../economicon`, which
this branch does not change.

**Evidence here:** `pwsh -NoProfile -File scripts/check.ps1` — GREEN in 38.5s, with the two
`PublicAPI.Unshipped.txt` notes earlier tasks explained. This task changes no code.

**Follow-ups (not tasks)**
- `Directory.Packages.props` in `tradegame-game` imports the engine's `quality/Packages.props` through its own
  walk-up expression instead of `$(EngineRoot)`, so `-p:EngineRoot=` or `$env:EngineRoot` points the *code* at
  a worktree but leaves package versions coming from `../economicon`. Harmless whenever a branch does not
  change package versions, and this one does not; a branch that bumps a package would be gated against the
  wrong versions. One line in that file would fix it, and it is the owner's repo to change.
- The run leaves `tradegame-game`'s `obj/` restored against this worktree. The owner's next build there
  without `EngineRoot` set restores again on its own; nothing to undo.


## Adversary round 1 (2026-12-22)

**Verdict: FIX FIRST.** Reviewed commit `f0d50e8f` on `goal/m5-table-spike`. The reviewer swept the whole
goal, wrote probe tests in its own worktree and ran mutations against the committed suite. Its probes that
held are worth recording: the visible-rows + 2 bound never broke over row heights 1/7/20/24/37/1000 x area
heights 1/19/24/25/100/143/1440/1450 x row counts 0/1/2/61/10,000 x offsets including `int.MinValue`,
`int.MaxValue` and partial-row offsets; a 4,000-step random walk of scroll, change, sort and resize matched a
freshly built table in `SortedRows`, `RowsLaidOut`, every `LaidOutCell` and every cell's text, so no cell went
stale; three bench runs gave byte-identical counts (1,151,710 cell texts over 10,288 frames, 72 sorts, 60 rows
laid out, 540 quads / 480 glyph runs / 3,420 glyphs) with only the timings moving; scaled shapes stayed at 0
bytes with the median tracking visible cells, not row count (50,000x8 -> 7.9 us, 200,000x8 -> 7.9 us,
50,000x32 -> 32.9 us); and a modder reached the table through the public API alone. It confirmed A5: the
budget was tightened, nothing loosened, and `baselines.jsonl` gained exactly one appended line.

**Findings and what each became**

1. *A source that grows allocates on the frame path* (bug, `RowOrder.EnsureRoomFor` / `ReadTheNumberKeys`,
   `RowSource.ReportChanged`). The arrays are reallocated at exact size on every growth instead of doubling,
   so one added row a frame reallocates all three every frame: 7,964,752 bytes over 100 growing frames
   unsorted, 15,926,728 sorted, against the engine's "nothing allocates per frame". The committed guard
   `LayOut_ARepeatedLayOutWhileTheSourceChangesSize_AllocatesNothing` is named for size changes but only
   shrinks, so the growing half was never measured. Confirmed by reading the code this session.
   -> **task T9**.
2. *The sort's row tie-break is unguarded on the reuse path* (untested, *Done when* "ties broken the same way
   every time, before and after changed rows are reported"). Removing `left.CompareTo(right)` from both
   comparers leaves all 362 UI tests green, because every committed sort that starts from a non-identity order
   either switches column (which resets the order to identity) or uses all-distinct values. -> **task T10**.
3. *The grown-source guard on the reuse fast path is unguarded* (untested). Dropping
   `&& _rowCount == _rows.RowCount` leaves all 362 tests green while a sort after the source grew returns an
   order missing the new rows. -> **task T10**.
4. *The visible-rows + 2 slack is unguarded for area heights that are not a whole number of rows* (untested).
   Every committed virtualization test lays out 1440 at row height 24, so `RowsBeyondTheArea = 1` leaves all
   362 tests green although the layout then writes past `_cells`. The bound itself holds on this code (the
   sweep above). -> **task T10**.
5. *The full gate and CI* (goal item). Half of this is answered and half is open:
   - **Engine full gate: green.** `pwsh -NoProfile -File scripts/check.ps1 -Full` run here this session at
     2026-12-22T04:20Z: `[ok] build 45.5s`, `[ok] tests (all) 1,658.5s`, `[ok] guard scan 7.9s`, **GREEN in
     1,712.0s**, with only the two declared-public-API notes T7 already explains. The reviewer's own red run
     was its interference (nested `dotnet build` timeouts on the busy PC, plus leftovers of its killed run
     under `tmp/quality-tests/` tripping `CommittedPackTests`'s duplicate-pack-id check); its goal-side tests
     were green in Release. So the engine half of the item is met and now has its evidence.
   - **CI: one job red, not this goal's code.** Run 50970723521 on `f0d50e8f`: seven jobs green (both
     `multi-peer` sets, `native-aot`, `full-size-acceptance`, `check (ubuntu-latest)`, `check (macos-latest)`),
     `check (windows-latest)` red on
     `ServedRoundTripTests.Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut`
     (`Expected: less than or equal to 5000000 But was: 108503296`). Nothing in this diff touches the control
     path, that test passes in the green local full run, and `main`'s recent failures were runner acquisition,
     so this reads as an environment-sensitive budget test on a hosted runner. `gh run rerun` is outside the
     allowed command set, so no re-run was forced: T9 and T10 push fresh commits, which start a fresh run, and
     the next `finish-goal` session checks it at step 1. If it reproduces there it becomes a task of its own
     rather than a loosened budget.

**Fixed in this session (a NOTE, no second review owed).** `TableLoadRows`'s doc comment claimed every row's
values are made from the row and from how often it moved; the three text columns actually hold one of two
goods' names by row parity and never move, so a reported change rebuilds no text cell and a text sort is
nearly all ties. The comment now says so. The behaviour is unchanged on purpose: changing the text values
would move the numbers the first baseline records.

**Follow-ups (not tasks)**
- The `table-load` text columns never change, so the scenario understates a real screen's text-rebuild work
  by up to three columns in eight. Changing them re-records the baseline, which is the owner's call.
- A3's 32-character clip has no boundary test (31/32/33 characters, and two values differing only past
  character 32).
- The bench's scroll offset is always a whole number of rows, so `table-load` never reaches the partial-row
  case its tests cover.
- `UiDrawList.AddQuad`, `AddGlyphRun` and the `RoomFor` members are internal, so a mod can read a draw list
  but not write one. Fine under this goal's *Moddability* ("not applicable"); `m5-layout-tree` should decide
  whether a mod writes its own list.
- `Maximum: 3 ms` in `EngineSuite.Budgets.cs` sits about twice the slowest frame measured on a PC the owner
  games on; a busier machine could brush it.
- The merge sort's "already in order" early exit is a pure optimisation no test pins.
- `CommittedPackTests.PackFolders()` scans `tmp/`, so leftovers of an interrupted test run turn the whole
  gate red with a confusing duplicate-pack-id failure. Pre-existing and not this goal's, but it cost the
  reviewer a gate run and would cost the owner one.
- A sorting frame grows with row count (15.5 ms maximum at 200,000 rows against 0.74 ms at 10,000). Fine at
  this goal's 10,000-row shape; a later screen that sorts a far bigger table in one frame misses 6.9 ms, and
  the handover record does not mention splitting a sort across frames. `m5-layout-tree` should.

**No disagreements.** Every finding above is accepted as stated, except that finding 5's engine half is
answered by the green full run recorded here rather than by a change.

**The fast gate and a gaming PC.** Four `scripts/check.ps1` runs in this session went red purely on the
3-second fast-test cap, each time on a different set of unrelated graphics, content and CLI tests (5, 5, 2
then 1 of them), while the owner's games ran; the fifth was GREEN in 64.7s. `QueuedMesh_SurvivesMidFrameDrain`,
the last one left, runs in 1s on its own (`dotnet test tests/Economicon.Render.Tests --filter
FullyQualifiedName~QueuedMesh_SurvivesMidFrameDrain` -> 4 passed in 1s), so this is contention inside the
agent job's cores, not a regression: no test this goal touches was ever among them, and the Release full gate
was green. Worth a follow-up for the owner: those few tests spawn processes or a device and are the ones that
brush the cap on a busy PC.

## 2026-12-22 — T9: the table's per-row arrays grow geometrically

**The bug the review found.** Every array a table keeps one entry per row in was sized to the row count
exactly, so a source that gains a row between frames reallocated all of them on every frame: `RowOrder`'s
`_order` and `_merging` (`EnsureRoomFor`), its `_numbers` (`ReadTheNumberKeys`), its `_texts` and
`_textLengths` (`ReadTheTextKeys`), and `RowSource`'s `_changeCounts` (`ReportChanged`). The committed
allocation test only ever shrank its source (`LayOut_ARepeatedLayOutWhileTheSourceChangesSize_AllocatesNothing`
counts down from 10,000), and shrinking never trips a `Length < rowCount` guard, so the whole growing
direction was unmeasured. A growing source is the ordinary case for a sim-fed table, so this broke the
per-frame zero-allocation rule on the path the goal exists for.

**The fix.** Each of those arrays now doubles instead, the way `WidgetTree._widgets` already does
(`int.Max(rowCount, length * 2)`, in `RowOrder.RoomFor` and inline in `RowSource.ReportChanged`). A separate
used length was already in place and did not change: `RowOrder._rowCount` bounds every span it hands out
(`Current()` returns `_order.AsSpan(0, _rowCount)`), `_merging` and `_numbers` are only read over
`[0, rowCount)`, and `_textLengths[row]` bounds each text key, so room past the row count is never read.
`Array.Resize` zero-fills the room it adds to `_changeCounts`, which is exactly what `ChangeCountOf` already
answered for a row no report had covered, so the counting semantics are unchanged.

**Which arrays grow with what (the audit acceptance asked for).**
- *With the row count* (now geometric): `RowOrder._order`, `_merging`, `_numbers`, `_texts`, `_textLengths`;
  `RowSource._changeCounts`.
- *With the visible cells* (already bounded by the area, so a growing source never touches them):
  `TableWidget._cells` (`rowSlots * columns`), and `CellText`'s `_characters`, `_glyphs`, `_lengths`,
  `_glyphCounts`, `_widths`, `_builtBy`, `_slotRows` and `_slotChangeCounts` (all `rowSlots`-sized). These
  grow only when the area gets taller, which is not a per-frame event.
- *Not on the frame path at all*: `WidgetTree._widgets` and `_tables` grow in `AddTable` (setup);
  `UiDrawList`'s three arrays are `readonly` and the caller's, and `WriteDrawList` checks room rather than
  growing.

**Measured, over 100 frames that each add one row to a 10,000-row source** (the new
`LayOut_ARepeatedLayOutWhileTheSourceGrows_AllocatesNothing` cases, which report the new row changed each
frame so the change counts grow too, and take the one doubling frame before the measurement starts):

| Case | Before | After |
|------|--------|-------|
| Unsorted | 12,069,600 bytes | 0 |
| Sorted by a number column | 20,113,200 bytes | 0 |
| Sorted by a text column | 80,424,800 bytes | 0 |

**Evidence.** `dotnet test tests/Economicon.UI.Tests` -> 365 passed (362 before, +3 cases), including the
existing `...ChangesSize_AllocatesNothing`, `TableTextAllocationTests` and the sorting-frame test.
`pwsh -NoProfile -File scripts/check.ps1` -> **GREEN in 45.9s** (`build 9.3s`, `tests (fast) 32.7s`,
`guard scan 3.9s`), with only the two declared-public-API notes T7 already explains and this task adds none.
The bench is unchanged in every count and still allocates nothing:
`econ bench engine --only engine:table-load --json` -> `passes true`, median 6,800 ns (+4.6 % on the 6,500 ns
baseline), 99th 75,700 ns (+13.0 %), maximum 808,800 ns, **0 bytes**, and `produced 10288 frames of 10000 rows
by 8 columns, 60 rows laid out a frame, 72 sorts, 1151710 cell texts read again` — byte-identical to the three
runs T7 recorded. I looked at that JSON, not only at the tests.

**Two runs on a busy PC, as before.** The first gate run of this session went red on the 3-second fast-test cap
alone, on `FaultedWorldDeterminismTests.Advance_AfterRestoringAWorldThatFaulted_HashesEveryTickLikeAWorld
ThatNeverFailed(8)` (3.4s), and the first bench run reported a 3,581,900 ns maximum. Both are the contention
already recorded above: that test file runs in 196 ms on its own (`dotnet test
tests/Economicon.Persistence.Tests --filter FullyQualifiedName~FaultedWorldDeterminismTests` -> 4 passed in
196 ms), and the second bench run passed at a 808,800 ns maximum with identical counts. Nothing was loosened.

**Routine choice.** Chose `int.Max(rowCount, length * 2)` over a shared growth helper: five other places in the
repo (`WidgetTree`, `ValueTable`, `DefBinding`, `SnapshotChunkIndex`, `SnapshotChunkReader`) already write that
expression inline, and a helper for one line used in two files would be the abstraction the code-quality rule
tells us not to add.

**CI.** Run 50989511789 on `e1534ab1` was still queued when this task started, so the older red
`check (windows-latest)` was not acted on (a newer run is in progress). This task's push starts another.

**Follow-up noticed.** A source that shrinks and then grows again keeps the change counts its old rows had, so
a row number reused for a different thing reads as changed once rather than as new. Unchanged by this task and
harmless for a table (it rebuilds the text either way); worth saying out loud if a later screen ever treats a
change count as news about a particular thing rather than about a row number.

## 2026-12-22 — T10: the three unpinned behaviours now have tests that die with them

Review round 1 found three behaviours the suite did not hold: each could be removed and all 362 UI tests
stayed green. Each now has a test, and each test was proved by making exactly that change, running it, and
reverting.

**The row tie-break.** `SortBy_TheSameColumnAgainOverChangedValues_BreaksTiesByTheRow` (four cases: the text
and whole-number columns, each direction). A source of 200 rows over 12 values, so every tie group is long;
sorted, every value rewritten, the change reported, sorted again on the same column and direction, compared
with `OrderBy(...).ThenBy(row => row)`. The second sort reuses the order the first left behind, so without
the tie-break the stable merge keeps each tie group in the order the *previous* values ranked it.
The new generator mixes the row into the stepped state before the remainder (`Stepped(state + row)`), which is
what makes the two generations fall into different tie groups; the linear key the review warned about
(`row * prime % values`) gives both generations the same groups, where the previous order and the row order
agree and the tie-break costs nothing.
Mutation: `return order != 0 ? order : left.CompareTo(right)` → `return order` in `RowOrder.ByNumber`
(line 234) and `RowOrder.ByText` (line 247). Both removed: all four cases fail. Only `ByText`: the two text
cases fail, the two number cases pass. Only `ByNumber`: the reverse. Each comparer is pinned on its own.

**The grown-source guard on the reuse fast path.**
`SortBy_TheSameColumnAfterTheSourceGrew_OrdersEveryRowExactlyOnce`. Sort 5 rows, grow the source to 200, sort
the same column the same way again with no layout in between (a layout would rebuild through `Current()` and
never reach the fast path), then assert the order is 200 long and holds `0..199` once each.
Mutation: drop `&& _rowCount == _rows.RowCount` from `reuseTheOrder` in `RowOrder.SortBy`. The reused order
is five rows long inside a buffer grown to 200, the identity fill is skipped, and the sort runs over 195
entries that were never written: the test fails on `Order()` (`Expected: 1, But was: 0`).

**The two rows of slack past the area.**
`LayOut_PartWayIntoARowOfAnAreaThatIsNotAWholeNumberOfRows_LaysOutTwoRowsMoreThanTheAreaShows`, at 1450 and
143 pixels high (60 rows and 10 over, 5 rows and 23 over) with the scroll offset 23 into a row, which is the
deepest a 24-high row goes. Each lays out two rows more than the area holds whole: 62 and 7.
Mutation: `RowsBeyondTheArea = 2` → `1` in `TableWidget`. Before this task that change left all 362 tests
green while the layout wrote past `_cells`; now both new cases fail with `IndexOutOfRangeException`, which is
the write the review predicted. Every other virtualization case is a whole number of rows high (1440 is 60
exactly), where the deepest offset needs only one row of slack, so none of them could ever see it.

**A comment corrected.** `SortBy_ASourceOfManyEqualValuesSortedAgainAndAgain_GivesTheIdenticalOrderEveryTime`
claimed its third sort starts from a non-identity order left by the switch to another column. It does not:
switching column makes `reuseTheOrder` false and the order is refilled as identity, so stability alone
reproduces the source order there and the tie-break is never exercised. The comment now says that, and points
at the test above as the one that does exercise it.

**Evidence.** `pwsh scripts/check.ps1` GREEN in 91.2s (build 51.3s, tests fast 35.8s, guard scan 4.1s); the
UI suite is 372 tests, 0 failed (362 before T9, 365 after it, 372 with T10's seven cases). The two
"Notes for review" lines are the public-API files earlier tasks in this goal changed; their reasons are in
those tasks' entries.

**Routine choice.** Wrote the second generation over the same arrays `WrittenRows` already holds, rather than
building a second source: the table under test has to be the one that sorted the first generation, since the
whole point is the order it kept. One line, no new helper type.


## Adversary round 2 (2026-12-22)

**Verdict: SHIP.** Reviewed commit `e5b9fd73` on `goal/m5-table-spike`. A confirmation round only: round 1 was
the thorough sweep, so this round re-ran round 1's own mutations against the committed suite and swept nothing
new. All four of round 1's code findings are confirmed fixed, each by a test that goes red when the fix is
reverted.

1. *A source that grows allocates on the frame path* (round 1 finding 1, task T9). Reverting `RowOrder.RoomFor`
   to exact sizing and `RowSource.ReportChanged`'s resize to `rowCount` turns all three cases of
   `LayOut_ARepeatedLayOutWhileTheSourceGrows_AllocatesNothing` red at 12,069,600 bytes unsorted, 20,113,200 on
   a number column and 80,424,800 on a text column over 100 growing frames - byte-identical to the "Before"
   column T9's entry records. On the current code all three are 0 bytes. The reviewer probed further than the
   committed test: 5,000 consecutive growing frames (10,000 -> 15,000 rows, a row added and reported each
   frame) allocate 240,072 / 400,096 / 1,600,120 bytes in total, all of it in the single doubling frame and
   nothing on the other 4,999.
2. *The sort's row tie-break on the reuse path* (finding 2, task T10). Removing `left.CompareTo(right)` from
   both `RowOrder.ByNumber` and `RowOrder.ByText` turns all four cases of
   `SortBy_TheSameColumnAgainOverChangedValues_BreaksTiesByTheRow` red (text and whole, both directions).
3. *The grown-source guard on the reuse fast path* (finding 3, task T10). Dropping
   `&& _rowCount == _rows.RowCount` turns `SortBy_TheSameColumnAfterTheSourceGrew_OrdersEveryRowExactlyOnce`
   red on its `Order()` assertion, with the other 371 tests green - that test is the only thing holding it.
4. *The visible-rows + 2 slack* (finding 4, task T10). Setting `RowsBeyondTheArea` to 1 turns both cases of
   `LayOut_PartWayIntoARowOfAnAreaThatIsNotAWholeNumberOfRows_LaysOutTwoRowsMoreThanTheAreaShows` (1450 px and
   143 px) red with `IndexOutOfRangeException` - the write past `_cells` round 1 predicted, now caught instead
   of silent.

**What round 1 had cleared, re-checked.** The whole UI suite is 372 passed, 0 failed, 0 skipped (362 at round 1
plus 3 from T9 and 7 from T10). `econ bench engine --only engine:table-load --json` gives counts byte-identical
to round 1 in every field (1,151,710 cell texts over 10,288 frames, 72 sorts, 60 rows laid out, 540 quads /
480 glyph runs / 3,420 glyphs, 0 bytes, `passes: true`); its first run read median +58.5% against baseline
because this session's full gate was running beside it, and the immediate re-run gave median 6,600 ns against
the 6,500 ns baseline (+1.5%), p99 69,300 against 67,000 (+3.4%), maximum 961,900 ns, 0 bytes. Geometric growth
hands out no room past the used count: every span is bounded by `_rowCount`, not by array length, and
`Array.Resize` zero-fills what it adds to `_changeCounts`, so a newly grown row still reads 0. The diff since
round 1 weakens no check: no test removed, skipped or loosened, no budget raised, no suppression added.

**No new findings and no disagreements.** The round's notes are non-blocking and recorded as follow-ups below.

**Follow-ups from round 2 (not tasks)**
- A doubling frame for a text-sorted table costs about 1.5 MB in that one frame, and `char[room *
  CharactersPerCell]` reaches the large-object heap at these sizes. Amortised to nothing over thousands of
  frames and inherent to geometric growth, but a very large table that keeps growing takes an occasional
  allocation hitch there. `m5-layout-tree` should know this when it sizes its own buffers.
- Round 2 measured the doubling frame in bytes, not in frame time; at 10,000 rows it sits inside the existing
  maximum.
- The fast gate's duration-cap flakes recurred (nine unrelated recording, determinism, render-device and CLI
  serve tests) while the full gate ran beside it; each passes in seconds alone. Already logged under T9 as a
  follow-up for the owner.
