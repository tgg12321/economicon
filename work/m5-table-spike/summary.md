# Huge tables that stay smooth

## For the owner
**What changed for you:**
- A table of 10,000 rows holds a frame with room to spare
- Sorting by any column, ties in the same order every time
- A speed check that fails if a later change slows the table

**Before you merge:**
- Two choices are marked for your review below; you can reverse either one
- Run the table speed check in the details to watch it for yourself

## Details

### What was built

A first working table in the engine's presentation layer, measured on the CPU before anything draws it.
`Economicon.UI` gained a retained widget tree (a flat array of structs with child spans), a public `RowSource`
that answers rows by index and reports changed-row ranges, a `TableWidget` that lays out only the rows its area
shows, a cell-text ring that formats text, `long` and `Fixed64` values into its own buffers without
allocating, a `RowOrder` that sorts by any column with a stable merge sort, and a `UiDrawList` of quads and
glyph runs in draw order. A fixed-advance test font behind the existing `IFontFace` makes every width in the
tests an exact number of units.

How to see it working:

```
# the load and its numbers as JSON (Release, the owner's PC)
dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:table-load --json

# the tests that pin the layout, the text, the sort and the draw list
dotnet test tests/Economicon.UI.Tests
```

`engine:table-load` is goal.md's *Performance* shape: one table of 10,000 rows by 8 columns of text, `long`
and `Fixed64` values, a 2,560 by 1,440 area with 24-unit rows (60 visible), a thousand rows' values moved and
reported every frame, the view scrolled a row a frame, and a re-sort by a changing column every 144th frame,
over 10,000 measured frames after 288 of warm-up.

### The numbers

Twelve Release passes on the owner's PC (AMD Ryzen 9 9950X3D, Windows 11, inside the agent job's 16 logical
processors, the owner's desktop running as usual): median 6.4 to 6.8 µs against the 1 ms the goal asked for,
99th percentile 64.9 to 124.9 µs, slowest frame 0.736 to 1.503 ms, and every slowest frame a frame that
sorted. A sorting frame's median is 332.6 to 355.7 µs, about 53 times a frame that does not sort. 0 bytes a
frame in every pass, 0 hitches, 60 rows laid out a frame (the 60 the area shows, inside the visible rows + 2
bound), 1,151,710 cell texts rebuilt over 10,288 frames. The slowest frame is a fifth of design §9's 6.9 ms
frame, so nothing here asks the next child to split a sort across frames at this size.

The first baseline is one appended line in `benchmarks/baselines.jsonl` (median 6,500 ns, 99th percentile
67,000 ns, maximum 757,100 ns), which goal.md grants. The budget in `EngineSuite.Budgets.cs` was **tightened**
from the provisional 1 ms to a median of 50 µs, a 99th percentile of 300 µs and a maximum of 3 ms (A5).

### The final review

**Adversary round 1** (commit `f0d50e8f`): FIX FIRST, four code findings, which became tasks T9 and T10. Its
probes that held: the visible rows + 2 bound never broke over row heights 1/7/20/24/37/1000 × area heights
1/19/24/25/100/143/1440/1450 × row counts 0/1/2/61/10,000 × offsets including `int.MinValue` and
`int.MaxValue`; a 4,000-step random walk of scroll, change, sort and resize matched a freshly built table in
every sorted row, laid-out cell and cell text; three bench runs gave byte-identical counts; and a modder
reached the table through the public API alone.

**Adversary round 2** (commit `e5b9fd73`): **SHIP.** A confirmation round only. All four of round 1's findings
are confirmed fixed, each by a test that goes red when the fix is reverted:

- Reverting the geometric growth puts `LayOut_ARepeatedLayOutWhileTheSourceGrows_AllocatesNothing` at
  12,069,600 / 20,113,200 / 80,424,800 bytes over 100 growing frames; the current code is 0 bytes, and 5,000
  consecutive growing frames allocate only in the single doubling frame.
- Removing the row tie-break from either comparer reddens all four cases of
  `SortBy_TheSameColumnAgainOverChangedValues_BreaksTiesByTheRow`.
- Dropping the grown-source guard reddens `SortBy_TheSameColumnAfterTheSourceGrew_OrdersEveryRowExactlyOnce`,
  with the other 371 tests green.
- Setting `RowsBeyondTheArea` to 1 reddens both area heights of
  `LayOut_PartWayIntoARowOfAnAreaThatIsNotAWholeNumberOfRows_LaysOutTwoRowsMoreThanTheAreaShows` with an
  index-out-of-range, the write past the cell array round 1 predicted.

Round 2 re-checked what round 1 had cleared: 372 UI tests green, bench counts byte-identical in every field,
and no span handed out past the used row count after the growth change. **No disagreements** in either round.

### Assumptions (reverse any of them)

- **A1** (T3): a value too wide for its column is clipped, not shortened with dots; a hard limit of 32
  characters a cell stays, which is the storage record's fixed stride.
- **A2** (T4, *Owner review*): the source counts how often each row changed, rather than handing out
  consumable ranges, so any number of tables can read one source (40 KB for 10,000 rows).
- **A3** (T6): a text sort compares the 32 characters a cell can show, so values alike that far tie; nothing
  in the repo puts text that long in a column.
- **A4** (T6): a reported value change does not re-sort by itself; the caller sorts again when the order
  matters, which takes the fast reuse path.
- **A5** (T7, *Owner review*): `table-load`'s budget is tightened from the provisional 1 ms to 50 µs median,
  300 µs 99th percentile and 3 ms maximum. Nothing was loosened; only the owner may loosen these.

### Decision records in progress.md

- **Widget storage** (T1): a flat array of structs with child spans over reference nodes with child lists —
  4.6× faster to build at the `table-load` shape and allocation-free once warm.
- **The row source's API** (T1): an abstract `RowSource` with `RowCount`, `ColumnCount`, `KindOf(column)` and
  three typed readers, over an interface with generic accessors.
- **Column widths** (T1): caller-given widths, over a measured-content rule; resizing is out of scope.
- **Finding the first visible row** (T2): divide the scroll offset by a uniform row height, over a binary
  search over row offsets; both are far inside the frame, so readability and what the next child needs decided
  it.
- **Cell-text storage** (T3): one reused character slot per visible cell, over a cache keyed by row and column
  — 3.2× faster, fewest bytes held, allocates nothing.
- **Where `Fixed64` is formatted** (T3): a `TryFormat` on `Fixed64` in `Economicon.Core` (a declared public API
  change), so a table and a log print the same value the same way.
- **Change tracking** (T4): a change count per row in `RowSource`, over consumable ranges and over one bit a
  row — the only option two readers can share; 58 to 66 cells formatted a frame where ranges format all 504.
- **The draw list's shape** (T5): separate quad and glyph-run arrays with a draw order, over one array of
  commands tagged by kind, because the GPU side needs one vertex buffer and one text pass.
- **Sorting** (T6): one hand-written stable merge sort over the array of source row numbers for all three
  column kinds, with the row number as the tie-break, and a reuse fast path when the column and direction are
  unchanged (69–151 µs against 516–1,231 µs for a full sort).
- **The provisional 99th percentile and maximum** (T7): the suite's convention, with the median at 50 µs
  rather than 1.9× the slowest measured, because these are frames of microseconds sharing cores with the
  owner's game.
- **Growing geometrically** (T9): `int.Max(rowCount, length * 2)` inline, over a shared growth helper.

### What `m5-layout-tree` keeps or replaces

Recorded in full in progress.md (T8), with each claim pointing at the measurement in this goal that supports
it, plus what changes when rows differ in height, a scale factor arrives and the list is drawn on the GPU.

### Notes for review (not failures)

- Two `PublicAPI.Unshipped.txt` lines: the table's public surface in `src/Economicon.UI` (T1, T5) and
  `Fixed64.TryFormat` in `src/Economicon.Core` (T3). Both are declared public API additions this goal's own
  *Done when* items require; the reasons are in the T1, T3 and T5 progress entries.
- One test comment corrected in `TableSortTests` (T10): it claimed a switched column starts from a non-identity
  order, where switching column resets the order to identity. The test itself is unchanged.
- One doc comment corrected in `src/Economicon.Cli/TableLoadRows.cs` (round 1): it claimed every row's values
  are made from the row and from how often it moved, where the three text columns hold one of two goods' names
  by row parity and never move. The behaviour is unchanged on purpose — changing the text values would move the
  numbers the first baseline records.

No test was removed, skipped or loosened, no budget raised and no suppression added anywhere in this goal.

### Questions still parked

None. Every `Q` entry has an answer; the five `A` entries above are assumptions, not open questions.

### Follow-ups (not tasks)

- `table-load`'s three text columns never change, so the scenario understates a real screen's text-rebuild work
  by up to three columns in eight. Changing them re-records the baseline, which is the owner's call.
- A3's 32-character clip has no boundary test (31/32/33 characters, and two values differing only past
  character 32).
- The bench's scroll offset is always a whole number of rows, so `table-load` never reaches the partial-row
  case the tests cover.
- `UiDrawList.AddQuad`, `AddGlyphRun` and the `RoomFor` members are internal, so a mod can read a draw list but
  not write one. Fine under this goal's *Moddability* ("not applicable"); `m5-layout-tree` should decide
  whether a mod writes its own list.
- `Maximum: 3 ms` sits about twice the slowest frame measured on a PC the owner games on; a busier machine
  could brush it.
- The merge sort's "already in order" early exit is a pure optimisation no test pins.
- A doubling frame for a text-sorted table costs about 1.5 MB in that one frame, on the large-object heap at
  these sizes. Amortised to nothing and inherent to geometric growth, but a very large table that keeps growing
  takes an occasional allocation hitch there.
- A sorting frame grows with row count (15.5 ms maximum at 200,000 rows against 0.74 ms at 10,000). Fine at
  this goal's shape; a later screen that sorts a far bigger table in one frame misses 6.9 ms, and the handover
  record does not mention splitting a sort across frames. `m5-layout-tree` should.
- `CommittedPackTests.PackFolders()` scans `tmp/`, so leftovers of an interrupted test run turn the whole gate
  red with a confusing duplicate-pack-id failure. Pre-existing, not this goal's, but it cost the reviewer a
  gate run.
- A few unrelated graphics, content and CLI tests brush the fast gate's 3-second per-test duration cap while
  the owner's games run; each passes in about a second alone. They spawn processes or a device. Pre-existing
  and not this goal's, but worth the owner knowing.
- `tradegame-game`'s `Directory.Packages.props` imports the engine's `quality/Packages.props` through its own
  walk-up expression instead of `$(EngineRoot)`, so pointing that repo at a worktree leaves package versions
  coming from `../economicon`. Harmless for a branch that does not change package versions, and this one does
  not. One line in that file would fix it, and it is the owner's repo to change.

### The checks

- **The game repo**, unchanged: `pwsh -NoProfile -File scripts/check.ps1 -Full` in `../tradegame-game` with
  `EngineRoot` pointed at this worktree, 2026-12-22T04:11Z — `[ok] build 7.2s`, `[ok] tests (all) 3.4s`,
  `[ok] guard scan 0.1s`, **GREEN in 10.7s**, no notes, and `git status --porcelain` empty before and after.
- **The engine's full gate**: `pwsh -NoProfile -File scripts/check.ps1 -Full` on commit `1e9ffd14`, 2026-12-22T08:30Z -
  `[ok] build 50.1s`, `[ok] tests (all) 1,192.9s`, `[ok] guard scan 3.1s`, **GREEN in 1,246.1s**, with only the
  two declared-public-API notes above. Two earlier attempts this session went red and neither was this goal's
  code: the first had this session's own progress commit land mid-run (`BaseBuildCacheTests` compared the sha
  it started with against the new head) plus a served-world CLI test; the second timed out two
  `Economicon.Quality.Tests` cases that spawn a nested build and a nested gate. Run alone, the nested-gate case
  fails only because the nested fast gate trips its 3-second per-test duration cap on five unrelated render
  tests (7.1s, 6.6s, 5.6s, 5.2s, 3.0s) while the owner's games run. No failure in any attempt touched the
  table, and the third attempt, on a stable head, was green.
- **CI**: run 50996295706 on commit `1e9ffd14`, the branch head: **all nine jobs green** -
  `check` on windows, ubuntu and macos, `multi-peer` on all three, `native-aot`, `full-size-acceptance` and
  `compare-trails`. Round 1 had seen `check (windows-latest)` red on
  `ServedRoundTripTests.Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut`, a budget
  test on a hosted runner that nothing in this diff touches; it did not reproduce here, so no task was owed.
