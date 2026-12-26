# Line and bar charts

## For the owner
**What changed for you:**
- Screens can show a history as lines and a comparison as bars
- Point at a chart and a small box gives the exact values
- Mods can chart their own numbers and draw their own lines
**Before you merge:**
- Look at the five chart pictures on this goal's board and say if they read well
- Timing on your PC is still waiting on your pause on heavy speed work

## Details

### What was built
Charts, end to end. The renderer can draw a line for the first time: a width in logical units, joins with no
gap at any angle, cut to the clip on all four sides, and sorted together with rectangles and text in the UI
pass. A series holds a fixed ring of up to 100,000 points, each carrying the tick it came from, and reduces
incrementally to at most two points per physical pixel column while keeping every column's minimum and
maximum. On top of that sit two widget kinds the tree lays out and hit-tests like any other,
`engine:line-chart` and `engine:bar-chart`, with axes whose ticks fall on round values, labels thinned until
none overlap and digits that are the same in every system language. Charts follow published data (one point
per new publication, never the same tick twice, bound to a property by name), answer the pointer with a note
of exact values in the first frame begun after the pointer moved, and allocate nothing per frame. A mod
builds a chart, binds it to a view model of its own, and draws a line in a widget kind of its own, all
through public API.

**How to see it working.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`
- The pictures the tests write, committed in `work/m5-charts/pictures/`: `line-chart.png`, `bar-chart.png`,
  `line-chart-tooltip.png` (the note open over a series), `bound-chart.png`, `bar-chart-bound.png`.
- The scene and its counts: `dotnet test tests/Economicon.UI.Rendering.Tests --filter "FullyQualifiedName~ChartLoadCountTests"`
  prints the full-size frame report (points held, read and drawn, segments, draw calls).
- A mod's own chart and its own line: `dotnet test tests/TestMod.Presentation.Tests`.

**The numbers.** A full-size frame of `chart-load` (16 series of 100,000 points, one point appended to each
every frame, plus 200 bars, at 2560x1440) holds 1,600,200 points, reads 232 of them, draws 80,712 in 80,496
segments and reaches the GPU in **three draw calls**, with at most 5,032 points drawn in one series against a
2,516-column plot - exactly twice the columns and not one over. A series of 100,000 points costs **1,805,024
bytes** measured (1,600,000 of history, 205,024 of reduction data, 12.8% over the history alone); sixteen are
27.5 MB. Every frame path allocates 0 bytes warmed, on the frame, upload and glyph threads.

### The review
**Round 1** (commit 2f107ee9): FIX FIRST, two findings taken as tasks - a mod could not draw a line
(`AddPolyline` was internal while `AddQuad` and `AddGlyphRun` were public), and a chart's series were drawn
over its own open note. Both fixed as T11 and T12.
**Round 2** (commit 4adee88d): **SHIP**, no findings. It reverted each fix in its own worktree and watched the
guarding test go red, followed the new sort key past the drawer into the renderer's own sort, and found no
process file, suppression, skipped or removed test or loosened budget in the diff. No disagreements were
recorded in either round.

### Assumptions made (any of these can be reversed)
Each is an `A` entry in `work/m5-charts/questions.md` with its options and reasoning. Seven are marked for
owner review.
- A1 (owner review): a chart keeps its own history, and only what it sees go by.
- A2: a chart's oldest fraction of a pixel column is held but not drawn.
- A3: axis numbers are plain digits, and thinning keeps the top and bottom ones.
- A4: an axis refuses a range it could not label honestly.
- A5 (owner review): Macs check the lines by drawing, not by the picture tests.
- A6: lines have hard edges, like everything else drawn today.
- A7: a chart works out everything it draws from the box the layout gave it.
- A8: a chart's value range follows what the plot shows, and a gap is bridged.
- A9 (owner review): a chart's lines are placed in pixels, everything else in layout units.
- A10: a bar chart shows one list of numbers, with the bars counted along the bottom.
- A11: bars take a gap from their own share of the plot, and never shrink below a unit.
- A12: a chart quietly ignores a publication it already holds.
- A13 (owner review): a widget kind is told where the pointer is over it.
- A14: the point nearest the pointer is the one nearest it along the bottom.
- A15: a chart's note opens where every other note opens.
- A16: a note shows a reading as exactly as it can be written.
- A17 (owner review): a screen refreshes its bindings with the tick it is drawing.
- A18: a bound chart records a point only where the published value moved.
- A19: a bar chart's binding is told which column of a row holds its bar.

### Decision records in progress.md
- How the reduction is kept up to date as points arrive (T1): point-anchored fixed buckets over a
  minimum/maximum pyramid, measured at 16 series of 100,000 points.
- Where ticks fall and which labels go when they do not all fit (T2).
- What form a line takes (T3): instanced segments, judged on draw calls, allocation and how slopes look.
- How a line is cut to the clip (T3): segments cut on the CPU against a scissor per batch.
- How the glyph thread should wait for its next pass (a gate fix during T3).
- How a note is drawn over a chart's lines (T12): a sort key on every draw entry, handed to the renderer,
  over walking each kind twice or reordering the drawer's loops.

### Notes for review from check.ps1, each with its reason
- `src/Economicon.Render/PublicAPI.Unshipped.txt` changed: the line primitive and the renderer's line
  settings, which are the goal's own additions.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: the two chart widget kinds, the series and axis types,
  the sort key on the three draw entries and the two layer constants, and `AddPolyline` with its room checks
  opened to mods (T11).
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed: the mod's own chart, binding and spark
  kinds.
- `tests/TestMod.Presentation.Tests/TestMod.Presentation.Tests.csproj` gained
  `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` and a reference to `Economicon.Testing`,
  because the engine's allocation measurement refuses a host that collects in the background; every other
  test project that measures allocation already has both. The guard scan gave no note for it.
No suppression, skipped, removed or renamed test, loosened budget or changed analyzer setting is in the diff.

### Still open

**Measured 2026-12-26: `chart-load` is inside every limit and its first record is stored (progress.md). Its
entries below are closed.**

**Held measurement (a deferral, not a pass), as the goal's *Performance* section allows.**
- **T10: timing `chart-load` on your PC and recording its first baseline.** Blocked on your pause on heavy
  speed work, and on the speed-measuring tool reaching the main line. Command once the pause is lifted:
  `econ bench` over the presentation suite. Budget, which may not be loosened: median at or under 1 ms, 99
  frames in 100 at or under 6.9 ms, worst frame at or under 13.9 ms, 0 bytes a frame, at most 2 points drawn
  per series per pixel column. The counts and the 0 bytes are already proved by tests; only the times are
  open.

**No questions are parked for you**: nothing in this goal needed a decision of yours beyond the
assumptions listed above.

**Follow-ups noticed and not taken as tasks** (none is reached by what this goal built):
- Up to 4 points of one series can land in a single physical pixel column as *drawn*, because the across axis
  rounds outward to round ticks while the reduction is cut from the tick span. No data is lost and the
  reduction's own limit holds.
- Each series reduces over its own tick span rather than the chart's shared range, so a chart mixing series
  of very different ages can put more than two points in one pixel column; the per-series total still stays
  within twice the column count.
- One series drawn by two charts of different widths rebuilds its buckets every frame. Nothing does this.
- A series whose tick span crosses a power-of-two multiple of the plot width re-reads its whole ring that
  frame: a probe saw median 0.224 ms with a 6.923 ms worst case, inside the stated worst-frame budget but a
  20-30x spike. Worth measuring in T10.
- Moving the pointer allocates one string per changed reading, because the note's text is a string the
  widgets goal owns. Resting is 0 bytes and is tested.
- A line chart accepts any finite value while a bar chart refuses one beyond the axis limit, so a line chart
  of such a value throws mid-frame rather than at the call.
- Exceeding the renderer's own line-segment limit throws from inside the frame; the draw list's room check
  does not cover it.
- No `econ` verb shows a chart yet: the counts are reachable through the scene's JSON and the test suite's
  chart writers. That is part of held T10, and matches how the other UI scenes sit on the main line.
- A mod cannot read the UI scale, so a mod's line takes its width in pixels; it can divide its pixel
  rectangle by its logical one to get the same ratio.
- `AddPolyline` does not drop a line the clip cannot reach, as `AddQuad` and `AddGlyphRun` drop a rectangle.
- Only two draw layers exist; a note over a note would need a third, which is one constant and one call.
- `ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole`, nothing to do
  with charts, fails when two gates run on this PC at once. It is a socket test that depends on how the two
  ends are scheduled, and it is logged in three goals now; worth a look from whoever owns the control API
  next.

### The check
- **Full gate before any chart code** (commit 6568265c): 1,106 s (18 min 26 s).
- **Full gate at finish** (commit 304b5763): **GREEN in 633 s** (10 min 33 s) - build 59.0 s, tests (all)
  567.5 s, guard scan 6.7 s, with only the three public-API notes above. The before number was taken on a busy
  PC with a nested gate failing inside it and this one on a quiet PC, so the goal's own tests, including the
  slow full-size counting run, cost the gate nothing measurable.
- **The game repo unchanged**: `scripts/check.ps1 -Full` in `../tradegame-game` pointed at this branch with
  `EngineRoot`, **GREEN in 39.5 s** (build 20.7 s, tests 17.4 s, guard scan 1.0 s), that repo's working tree
  empty before and after, and `dotnet msbuild -getProperty:EngineRoot` confirming it really built against this
  branch.
- CI runs the full gate on Windows, Linux and macOS on the pull request this summary opens. The Mac runs only
  at night.
