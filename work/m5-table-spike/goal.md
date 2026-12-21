# Table spike: ten thousand rows within the frame

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by the orchestrator from the approved epic (the owner approved writing child goals from approved epics)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Huge tables that stay smooth
**Summary:** A first working table for game screens that holds ten thousand rows while values change, scroll and sort. It is measured before the rest of the screen system is built, so a speed problem shows up early.
**You'll get:**
- Proof that a table of 10,000 changing rows is fast enough
- Sorting by any column, with ties always in the same order
- A tested base for every later screen, or an early warning

## Why
Design risk 3 says a 10,000-row table may not fit a 144 fps frame. The epic (`work/m5-game-ui-tools/goal.md`) puts the hardest case first: this child measures layout, sorting, cell text and the UI draw list on the CPU, before drawing exists. Its storage and change-tracking choices become the base `m5-layout-tree` generalizes.

## Done when
- [ ] **A table shows a row source.** Tests build a small retained widget tree holding a table over a source of rows read by index, with text, `long` and `Fixed64` columns, and check the laid-out position and text of every visible cell.
- [ ] **Only visible rows are worked on.** At the top, middle and end of 10,000 rows, and when scrolled part-way into a row, the count of rows laid out is at most the visible rows + 2. Empty sources, one row, and a source that grows or shrinks while scrolled to the end are tested.
- [ ] **Sorting is stable and follows changes.** Sorting by any column, ascending or descending, gives the order of a reference sort with ties broken the same way every time, before and after changed rows are reported.
- [ ] **Cell text is rebuilt only on change.** Tests count rebuilds: a frame with no changes rebuilds none; a reported row range rebuilds only the visible cells whose value changed; scrolling rebuilds only cells that came into view.
- [ ] **The table produces a UI draw list.** The list holds quads and glyph runs in draw order. Tests check its content for a small table, and that an unchanged tree gives the same list again.
- [ ] **`table-load` meets its budget.** `econ bench` runs the scenario in *Performance* on the owner's PC in Release: median ≤ 1 ms, 0 bytes per frame, rows laid out ≤ visible rows + 2; its JSON reports these, and its first baseline is recorded. An allocation test proves 0 bytes per warmed frame, including frames that sort.
- [ ] **The base for the next child is recorded.** `progress.md` holds decision records on widget storage, change tracking, and sorting, each comparing at least two options with measurements, and says what `m5-layout-tree` should keep or replace.
- [ ] The full gate is green in `economicon`, and in `tradegame-game` unchanged; CI is green on all three systems.

## Scope
**In:**
- In the existing `Economicon.UI`: the smallest retained widget tree a table needs, the table widget, its row source (rows by index, changed-row ranges), row virtualization, column layout, sort by a column, cell-text caching and the UI draw list.
- A fixed-advance test font through the existing `IFontFace`.
- The CPU-only `table-load` scenario with its report values, allocation test and baseline.

**Out:**
- Drawing the list on the GPU, real glyphs and the drawn `table-load` (`m5-layout-tree`).
- General flex layout, scale factor, hit testing, clipping rules, nested scroll containers (`m5-layout-tree`).
- Pointer and keyboard input, header clicks, other widgets (`m5-widgets`, `m5-keyboard-text-entry`).
- Binding to published sim data and generated view models (`m5-data-binding`); themes, layout files and text by ID.
- Filtering, multi-column sort, column resizing or reordering, rows of differing height.
- Changes to the text layout and glyph atlas beyond what a measured miss requires.

## Decisions already made
- **Extend `Economicon.UI`**: `m4-text` created it. It stays presentation with no sim tier, holds no statics of its own state, needs no window or GPU for this work, and stays AOT-compatible.
- **The table and its tree are our own** (design §10, §11): no new package.
- **Rows are read by index from a source that reports changed-row ranges**, so later children can put published data behind it without the table reading live sim state.
- **Sort order is presentation state**: sorting never changes the source.
- **Values are formatted without allocating**, invariant culture; per-culture formats are out of the epic.
- **Test content is plain data**: numbered rows and generated values from a fixed seed.

## Approach
Build the table straight through first (source, visible rows, text, draw list), get `table-load` running early, then compare storage, change-tracking and sorting options against its numbers. Rejected: building a general layout tree first (the epic puts the risk first), and waiting for GPU drawing (it would hold every M5 child behind M4).

## Performance
| Scenario | Budget |
|---|---|
| `table-load`, CPU only: one table of 10,000 rows × 8 columns (text, `long` and `Fixed64` values), 1,000 rows' values changing every frame, scrolling one row per frame, re-sorted by a changing column once per second (every 144 frames), fixed-advance test font, table area 2560×1440 logical units, at least 10,000 measured frames; timed work is layout, sorting, cell text and the UI draw list | median ≤ 1 ms; 0 bytes per frame; rows laid out ≤ visible rows + 2 |

The epic's numbers, unchanged. The scene and median are provisional: a miss is parked with its measurements while independent tasks go on, never loosened. The report also gives the 99th percentile, the maximum and the cost of a sorting frame, so a sort that would eat a 6.9 ms frame is seen now; if the maximum exceeds 6.9 ms, `progress.md` says why and what the next child should do. Busy-PC rule: a pass stands; a miss is repeated on a quieter PC before it counts. The fast tests stay under 1 s each; the full-size run is a slow check or a bench run.

## Moddability
Not applicable to this child: it is a spike proving speed, as the epic's *Moddability* section states. The table's row source and columns are public API with no engine-only path, and `m5-layout-tree` proves a mod's own table.

## Visibility
- `econ bench` reports `table-load`'s timings, allocations, visible rows, rows laid out and cell texts rebuilt as JSON.
- The draw list and laid-out rows can be read by tests without a window. The UI tree as JSON is `m5-ui-control`.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** widget storage, change tracking, how visible rows are found, the sort method and tie-break, text caching, column width rules, the draw list's shape, the row source's API, and scenario details within the fixed scene.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):** loosening a budget, re-recording an existing baseline, any departure from the design, any owner-controlled file. `table-load`'s first baseline is granted.

## Owner files this goal may change
None. Declared public API files, settings, CI and tests may change with a reason under the workflow's rules.

## Risks and unknowns
- **The table may miss 1 ms.** Text for changing cells, sorting and layout each cost hundreds of microseconds, so the first measured run comes before refinement.
- **A full re-sort may be the worst frame.** Measure sorting frames separately; compare a full sort with one that reuses the previous order.
- **Over-building.** Only what the table needs goes in the tree; general layout belongs to the next child.
- **Parallel lanes**: `m4-sample` and `m4-d3d12-frame-budget` may run beside this one. Put the scenario in its own `src/Economicon.Cli/EngineSuite.TableLoad.cs`; only append lines to shared lists (the engine suite's scenario list, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`). One lane records baselines at a time.

## How the owner will check it
1. Run the `table-load` bench command given in the summary: it exits 0 and shows the median, 0 bytes per frame and the row count within budget.
2. Read the summary's numbers for a normal frame and a sorting frame.
3. Run `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
