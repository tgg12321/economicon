# Progress

## Orchestrator note (2026-12-22): what this builds on, and lanes beside it
**What this builds on.** `m5-layout-tree` is on `main`. This branch also holds the batch that is on its way to `main`
(0580877f: the mod loader, the mod SDK, and `m4-d3d12-frame-budget`, which split `Renderer.cs` into several files), so
line drawing is written against the code it will merge with. Merge `main` in once that batch is there.

**What waits.** Tooltip and pointer work wait for `m5-widgets` on `main`; binding waits for `m5-data-binding`, which
itself waits for `m5-widgets`. Plan them as late tasks and mark them blocked with "waits on `<child>` reaching main".
Everything else can be done now.

**Performance.** The PC has been quiet since 22:00 on 2026-12-22, so a timing run while you develop is fine, one at a
time, noting how busy the PC was. Recording baselines and adding `chart-load` to the presentation suite still wait for
`m4-frame-bench` to reach `main`: keep them as the last task, blocked with that reason, never counted as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Online checks.** From this branch on, GitHub runs the full check on the finished goal's pull request and not on
each push. A branch push starts nothing; that is intended. The local checks carry the work until then.

**Who owns what, so the lanes do not collide:**
- `m5-widgets` owns the widget registry, pointer routing, tooltip and widget files: use them after it merges.
- `m4-frame-bench` owns the presentation bench and its suite; `m7-idle-rules` owns the idle sample;
  `m6-code-fingerprint` owns the content fingerprint. Keep line code in new files in `src/Economicon.Render`.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

## Planned 10 tasks (2026-12-22)

**Why ten and not the eight goal.md sketches.** The approach's eight are kept as written; three of them are
split or stand alone because three different outside things gate them, and a single blocked task would park
work that can go on. `chart-load` with its allocation test and counts is its own task (T6) because it needs
both chart kinds finished. The tooltip (T8, waits on `m5-widgets`), binding (T9, waits on `m5-data-binding`)
and the held measurements (T10) each carry their own `blocked_by`, so whichever dependency lands first
unblocks only its own task. Everything through T7 can be worked now.

**What is on `main` and what is not.** `m5-layout-tree` is there: `WidgetTree` with `KindFor`/`IdOfKind`, a
payload per widget, `UiDrawList` (quads, then glyph runs, each under a clip index), `UiDrawer`, `UiScale`,
`TextLayout`/`TextDrawer`. `m5-widgets` (3 of 9 tasks) and `m5-data-binding` (6 of 9) are live branches, not
on `main`; `m4-frame-bench` is 1 of 10. Publications are on `main` and already carry what T7 needs:
`ViewLease.Tick` is the version marker that stops the same point being appended twice.

**Order and risk.** The two risky parts come first and inside the task that uses the answer, as the plan
skill asks. T1 opens with the reduction decision (1.6 million points read per frame if a full pass is kept).
T3 opens with the line-form decision and the shader-tool question; it needs no spike of its own, because
goal.md already names the fallback if `shadercross` cannot be built (one upright rectangle per pixel column,
no new shader) and that fallback cannot stop the goal.

**Files outside src/ these tasks will touch, each the agent's own change with a reason.** T3:
`src/Economicon.Render/PublicAPI.Unshipped.txt`, `EngineShaders`, and - only if the shader form wins -
three new committed files per shader stage under `Shaders/Compiled` (`.dxil`, `.spv`, `.msl`, the Metal file
keeping its trailing blank line). T1, T2, T4, T5: `src/Economicon.UI/PublicAPI.Unshipped.txt`. T7 and T9:
a `PublicAPI.Unshipped.txt` of its own in `testmods/TestMod.Presentation`. No process file is needed by any
task.

**Where the gate's "before" number comes from.** T1 records the full gate's time on this branch before any
chart code lands, so the summary can state it before and after. No task re-runs the gates or waits on CI:
`finish-goal` confirms the full check and CI once, at the end.

## 2026-12-23, T1: the series ring and its reduction to two points a pixel column

**What changed.** `src/Economicon.UI` gained `ChartPoint`, `ChartSeries` (with `ChartSeries.Reduction.cs`),
`ChartSeriesReport` and `ChartSeriesReportJson`. A series holds a fixed ring of points, each with the tick it
came from; appending past the end drops the oldest; `Fill` takes a whole history in one call; `Reduce` writes
the lowest and highest point of every physical pixel column into a span the caller owns; `ColumnOfTick` says
where a point belongs, so a chart can draw a reduced point at its own tick rather than at the middle of its
column. 43 tests in `tests/Economicon.UI.Tests/ChartSeries*Tests.cs`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 195.3s` (build 112.1s, fast tests 75.1s,
guard scan 7.9s). Key tests: `ChartSeriesIncrementalReductionTests` (seven cases comparing the incremental
reduction with a series filled from the whole history, after every append: seeded values, wrap-around five
times over, a spike one point wide, constant, negative, gaps between ticks, and a plot resized under it),
`Reduce_EveryColumnOfThePlot_KeepsTheLowestAndHighestPointInIt` (five plot shapes, an oracle built from the
points themselves rather than from the reduction), `Reduce_MorePointsThanThePlotHasColumns_DrawsAtMostTwoForEachColumn`
at display scales 1, 3/2 and 2, and `ChartSeriesAllocationTests` (0 bytes over 2,000 warmed frames of append
plus reduce, including a series setting a new highest value every frame).

**Tests proved, not assumed.** Every test passed first time, so each was checked by breaking the code it
covers: dropping the `+ 1` that excludes a bucket a dropped point was in failed 7 tests; losing a column's
highest point where a column covers two buckets failed `Reduce_EveryColumnOfThePlot_...` at (1536, 16) and
(300, 200) - and nothing else, which is why that test was added: the full-pass oracle shares the column walk
with the incremental one and cannot catch a fault inside it; dropping the tick ordering inside a column
failed `Reduce_PointsThatShareAColumn_DrawsThemInTickOrder`.

**Looked at it, not only the tests.** `tmp/series-look` builds 16 series of 100,000 points at a plot of 800
logical units on a display scale of 3/2 (1,200 physical pixel columns) and prints each series' JSON report:
`{"pointsHeld":100000,"pointsRead":2,"pointsDrawn":2400}` in a warmed steady frame, with at most 2 points in
any column and the drawn points falling in columns 0, 0, 1, 1, 2, 2 in order. A series of 100,000 points on a
1,200-column plot costs **1,696,224 bytes** (1.62 MiB), so sixteen of them cost 25.9 MiB - the memory count
for the summary.

### Decision: how the reduction is kept up to date as points arrive (T1, 2026-12-23)

**The problem.** Appending one point moves the whole window, so recomputing every column from the ring reads
16 x 100,000 = 1,600,000 points per frame.

**Options.**
- *Point-anchored fixed buckets, one level.* The history is cut into buckets of a whole number of ticks
  anchored at tick zero, each keeping the lowest and highest point it was given; a bucket is the widest power
  of two that still fits a column, so a column covers whole buckets. Appending touches one bucket. Reducing
  walks the live buckets. Prior art: Chart.js's min/max decimation "will preserve peaks in your data but could
  require up to 4 points for each pixel" and uPlot keeps M4 (min/max/first/last per bucket) rather than LTTB.
  Van Der Donckt et al. measure MinMax at "O(N)" time and "O(1)" memory, and list as a requirement the
  "avoidance of additional data structures scaling with data size, as maintaining and updating such structures
  is computationally infeasible".
- *A minimum/maximum pyramid.* The same grid with a level for every power of two above it, so any plot width
  is answered without a rebuild. Mr. Plotter: "Hierarchical aggregation schemes, in which bins are organized as
  a tree where each bin is the union of its children, are particularly amenable to visualization", and in
  BTrDB "the aggregates along the path from leaf to root are recomputed and placed in new nodes" at insertion
  time, which is the cost per appended point.

**Sources** (all opened in this session):
- https://www.chartjs.org/docs/latest/configuration/decimation.html (Chart.js, *Data Decimation*)
- https://github.com/leeoniya/uPlot/pull/1025 (uPlot, *3x faster linear pathbuilder*: "Decimation is disabled
  for fewer datapoints than 4x the plot pixel width", because "there's no benefit from the added complexity,
  and this negatively impacts high frequency data updates such as streaming a few thousand points")
- https://arxiv.org/abs/2304.00900 (Van Der Donckt et al., *Data Point Selection for Line Chart Visualization*,
  which also introduces "visual stability" for panning, zooming and streaming)
- https://arxiv.org/html/2106.12505v1 (Kumar, Andersen, Culler, *Mr. Plotter*, sections 2.1.2 and 2.3)

**Measurement** (`tmp/reduction-experiment`, both forms implemented and both checked equal to a full pass
every frame; 16 series of 100,000 points, one point appended to each per frame, a 1,200-column plot, 200
measured frames in the steady state; bucket width 64 ticks, 1,562 live buckets, 17 pyramid levels):

| Reduction | Points read per frame | Aggregate entries read | Total reads | Bytes per series |
|-----------|----------------------:|-----------------------:|------------:|-----------------:|
| A full pass every frame | 1,600,000 | 0 | 1,600,000 | 1,600,000 |
| Fixed buckets, one level | 32 | 25,016 | **25,048** | **1,651,612** |
| Minimum/maximum pyramid | 32 | 25,248 | 25,280 | 4,899,802 |

**Chosen: point-anchored fixed buckets, one level.** Both incremental forms cut the work by 64 times, and
their reading costs are within 1 percent of each other, because the pyramid answers a plot from the one level
whose nodes fit a column and the extra levels only feed it. What separates them is memory - the pyramid costs
3.0 times a series, 4.90 MB against 1.65 MB, which at sixteen series is 78 MB against 26 MB - and code. All
the pyramid buys is a plot resize without a rebuild, and a resize happens when a layout changes, not on the
frame path. Anchoring the buckets to the data rather than to the edge of the window is what keeps the shape
scrolling sideways instead of shimmering as the grouping shifts under it (the "visual stability" the paper
above names), and it is what makes an append touch one bucket.

**What it would cost to change.** Adding levels above the bucket array later is additive: the grid, the
column mapping and every test stay as they are, and `Resize` stops rebuilding.

**Notes for review this task added.** `src/Economicon.UI/PublicAPI.Unshipped.txt : changed (the declared
public API)` - the 44 lines the new public types need; the build is red without them. Every other note in the
check's list predates this branch.

**The full gate before any chart code.** `pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch at
commit 6568265c: **1,106.1 s (18 min 26 s)** - build 162.7 s, tests (all) 912.7 s, guard scan 30.7 s. That run
reported red, and only because this session wrote its new files into the worktree while the run's own quality
tests were checking that the worktree was clean (`Of_ACommit_LeavesNothingInTheWorktreeItRanIn_AndOneFolderInTheCache`
and `Check_AfterEveryPublicApiChangeIsReverted_IsGreen` both failed naming `ChartSeries*.cs`). Nothing on the
branch failed, and the phase times are unaffected: the chart code was written after the build phase finished,
so it was never compiled into that run. Use 1,106 s as the summary's "before" number. Lesson for the other
tasks: never write into the worktree while a gate is running in it.

**Follow-ups noticed (not tasks).**
- A series whose tick span wobbles across a power-of-two multiple of the plot width rebuilds its buckets on
  the frames it crosses, reading the whole ring. Nothing the goal reaches does that: once the ring is full at
  a steady publication rate the span is constant. Hysteresis would cost a wider bucket array.
- `Resize` allocates when the new width needs more bucket slots. It runs on a layout change, and the
  allocation test covers the frame path instead.

## 2026-12-23 - T2: axis ticks, labels and the value-to-pixel mapping

`ChartAxis` covers a range of values over a number of plot pixels, running either `Across` or `Up`. It places
its ticks on round values, maps a value to a physical pixel and back, and lays its labels out through
`TextLayout`, dropping the ones that would overlap. `ChartAxisJson` writes the whole axis as JSON so an agent
can read it without a window. New files: `ChartAxis.cs`, `ChartAxis.Labels.cs`, `AxisDirection.cs`,
`AxisTick.cs`, `AxisLabels.cs`, `ChartAxisJson.cs`; tests `ChartAxisTests`, `ChartAxisPixelTests`,
`ChartAxisLabelTests`, `ChartAxisAllocationTests`, `ChartAxisJsonTests`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 133.2s** (build 75.5 s, fast tests 54.1 s,
guard scan 3.5 s). 56 axis tests pass. Against the task's acceptance:

- *Ticks on round values, with a case each for a range of zero, across zero, very large and very small*:
  `Of_ARangeOfZero_WidensItAroundTheValueAndKeepsTheTicksRound`,
  `Of_ARangeOfZeroAtZero_GivesARangeAroundZero`, `Of_ARangeAcrossZero_PutsATickOnZero`,
  `Of_AVeryLargeRange_PutsTicksOnRoundValuesOfItsOwnSize`,
  `Of_AVerySmallRange_PutsTicksOnRoundValuesOfItsOwnSize`, plus
  `Of_ARange_StepsByOneTwoOrFiveTimesAPowerOfTen` over seven ranges and
  `Of_EveryRangeItTakes_PutsEveryTickOnAMultipleOfTheStep` over 66 ranges.
- *Labels thinned until no two overlap, measured through TextLayout, with a count of what was dropped*:
  `LayOutLabels_AnAxisAcrossANarrowPlot_ThinsTheLabelsUntilNoTwoTouch`,
  `LayOutLabels_AnUprightAxisWithNoRoomForEveryLabel_KeepsEveryNthTickAndSaysHowManyItDropped`,
  `LayOutLabels_APlotTooNarrowForEveryLabel_KeepsTheHighestTickLabelledAsWellAsTheLowest`, and
  `LayOutLabels_EveryPlotSizeAndPixelSizeItTakes_LeavesNoTwoLabelsOverlapping` over 5 plot widths x 3 pixel
  sizes x 4 targets. `AxisLabels.Dropped` is the count, and it is in the JSON as `labelsDropped`.
- *The same digits under a non-English system language*:
  `LayOutLabels_UnderASystemLanguageThatWritesADecimalCommaAndItsOwnSign_WritesTheSameDigits` sets a culture
  with a decimal comma, a point for grouping and `!` for the minus sign, and still reads `-2.0` and `-1.5`.
- *A value maps inside the plot at scales 1, 1.5 and 2, ends on the edges, reversible to within a pixel*:
  `PixelOf_EveryValueOfTheRange_FallsInsideThePlotAtTheDisplaysScale` and
  `ValueAt_ThePixelAValueFallsOn_IsThatValueToWithinAPixel`, each over 1001 values in both directions at the
  three scales through `UiScale.PixelsOf`; `PixelOf_TheEndsOfAnUprightAxis_AreTheTopAndBottomRowsOfThePlot`
  and `PixelOf_TheEndsOfAnAxisAcrossThePlot_AreItsLeftAndRightColumns`.
- *Laying out again after the range changes allocates nothing, including new maxima every frame*:
  `LayOutLabels_WhileTheRangeKeepsGrowing_AllocatesNothing` (a new range every frame, 2,000 measured frames,
  0 bytes), `LayOutLabels_AnAxisOfFractionsAcrossThePlot_AllocatesNothing` and
  `PixelOf_EveryFrameOfASeries_AllocatesNothing`.

**Looked at it, not only the tests.** `tmp/axis/look` lays six axes out through the real Syncopate face and
prints each as `ChartAxisJson`, at display scales 1, 3/2 and 2. A price that never moved (42 to 42) comes out
as 20 to 70 with 42 inside it; profit and loss (-3,200 to 9,700) as -5,000 to 10,000 with a tick on zero; a
debt of 2.5 trillion as 0 to 3 trillion stepping by 500 billion; an interest rate of 0.0125 to 0.0475 as 0.01
to 0.05 stepping by 0.01, labelled `0.01` to `0.05`. Ticks along the bottom of an 800-unit plot keep all
eleven labels; the same eleven in a 120-unit panel keep three (0, 50000, 100000) at every scale, with the
lowest on pixel 0 and the highest on the last pixel of the plot.

### Decision: where ticks fall and which labels go when they do not all fit (T2, 2026-12-23)

**Options.**
- *Round steps of 1, 2 or 5 times a power of ten, with the range rounded outwards to whole steps.* D3's
  `d3.ticks` is exactly this: "Each value is a power of ten multiplied by 1, 2 or 5", and `scale.ticks(count)`
  returns values that "are uniformly spaced, have human-readable values (such as multiples of powers of 10),
  and are guaranteed to be within the extent of the domain", with the count "only a hint".
- *Thinning by a whole step versus greedily keeping a label that clears the last one kept.* Chart.js skips by
  a whole step: `autoSkip` "automatically calculates how many labels can be shown and hides labels
  accordingly", and its implementation computes `const step = Math.ceil(calculateSpacing(...))` and then
  `skip()`, whose own doc reads "Keeps the indexes from `start` to `end`, both included, `step` apart".
  Nothing in it compares a candidate label against the last one kept.

**Sources** (all opened in this session):
- https://d3js.org/d3-array/ticks (`d3.ticks`, `d3.tickStep`)
- https://d3js.org/d3-scale/linear (`scale.ticks`)
- https://www.chartjs.org/docs/latest/axes/cartesian/ (`autoSkip`, `autoSkipPadding`, `maxTicksLimit`)
- https://raw.githubusercontent.com/chartjs/Chart.js/master/src/core/core.scale.autoskip.js (`autoSkip`, `skip`)

**Chosen: round steps of 1, 2 or 5, and thinning by a whole step, widened to a step that divides the ticks
exactly whenever one fits.** The round-step rule is settled prior art and needs no experiment. For thinning,
the uniform step is what Chart.js does and it keeps the gaps even, which is what a reader notices; the extra
rule on top is mine. Without it the kept ticks are counted from the lowest, so the highest tick - the top of
the range the chart is showing - can be the one unlabelled number on the axis. Preferring a wider step that
divides the ticks exactly keeps both ends labelled and the gaps even, at the cost of a label or two: in the
120-unit panel above, a step of 6 ticks would have fitted and a step of 5 was taken, showing 3 labels instead
of 2 and ending on 100000 rather than 60000.

**Routine choices,** one line each. Labels are formatted with `double.TryFormat` into the caller's character
buffer, invariantly, with as many decimal places as the step's power of ten is below zero: no string is made,
so nothing reaches the heap, and the digits are the same under every system language (A3). The step is held
as its mantissa and its power of ten rather than as a double, and a tick is the whole multiple of the mantissa
divided by the exact power of ten, because a power of ten below zero is not an exact double and multiplying a
rounded step would round twice. `Math.Pow` is not used anywhere: its result is not promised to be identical on
every platform, so powers of ten are built by multiplying, which is exact to 10^22. The index of a tick is
corrected against the tick values themselves after `Math.Floor`, because the quotient of two inexact doubles
can land a step out.

**Notes for review this task added.** `src/Economicon.UI/PublicAPI.Unshipped.txt : changed (the declared
public API)` - the 63 lines the new public types need (`ChartAxis`, `AxisDirection`, `AxisTick`, `AxisLabels`,
`ChartAxisJson`); the build is red without them. Every other note in the check's list predates this branch.

**Follow-ups noticed (not tasks).**
- `AxisLabels.WidestLabel` is the widest of all the axis's labels, dropped ones included, because the
  dropping was decided against that width. A chart whose widest label was dropped reserves a few pixels more
  gutter than it needs, which no reader can see.
- An upright axis thins its labels by the font's line height, which is the same for every label, so it never
  needs the widths it measures for that decision; it measures them anyway, for the gutter. Measuring only the
  widest would save a few microseconds on a layout change, not on the frame path.

## 2026-12-23 - T3: a clipped, ordered line primitive in the renderer

`IRenderer.DrawLine(pass, points, width, tint, sortKey)` draws one line of a given width through a list of
points, in any pass that draws, cut to that pass's clip and ordered among its sprites and meshes by sort key.
Each segment is one instance of a new line pipeline whose vertex shader turns the segment's two ends and its
half-width into the four corners of a quad. New files: `Shaders/Line.vert.hlsl`, `Shaders/Line.frag.hlsl` and
their six compiled forms, `LineInstance.cs`, `DrawnKind.cs`, `SpriteQueue.Lines.cs`; tests `LineTests`.

The frame's ordered items were a sprite index or the complement of a mesh index, which left no room for a
third kind, so `SpriteQueue` now carries a kind per item (`DrawnKind`) and the place each record lands in its
own stream, filled once while the frame's records are gathered. That replaced `Draw`'s running mesh counter
and the `first - _meshCount` arithmetic that assumed every mesh belongs to the Scene pass.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 126.6s** (build 15.7 s, fast tests 91.5 s,
guard scan 19.2 s). 44 line tests and all 234 render tests pass; the 43 render-smoke tests pass. Against the
task's acceptance:

- *A line of a given width through a list of points in `RenderPass.Ui`*:
  `DrawLine_AFlatLine_FillsExactlyTheBlockItsWidthCovers` and
  `DrawLine_AnUprightLine_FillsExactlyTheBlockItsWidthCovers` name the exact block of pixels each must fill,
  to the pixel, with nothing outside it.
- *Joined segments leave no gap at the join at any angle*:
  `DrawLine_TwoSegmentsMeetingAtAnyAngle_LeaveNoGapAtTheJoin` over ten pairs of angles (turns of 10, 30, 45,
  90, 135, 150 and 179 degrees, from four starting directions) asserts that every pixel of the circle of the
  line's width around the join holds ink.
- *Offscreen picture tests at display scales 1, 1.5 and 2*: the flat and upright tests run at all three, and
  `DrawLine_ASlope_InksEveryColumnAndEveryRowBetweenItsEnds` runs eight slopes (shallow, diagonal, steep and
  upright-leaning, left-to-right and right-to-left) across the three, asserting that every pixel column and
  every pixel row between the ends holds ink and that nothing is drawn outside the quad's own box. The
  interface turns logical units into pixels before the renderer sees them (`UiScale`), so a scale reaches a
  line as the pixels it was given; the tests multiply by the scale's exact ratio as the interface does.
- *Lines sort with sprites and text by sort key within the pass*:
  `DrawLine_WithAKeyBetweenTwoRectangles_ComesOutBetweenThem` draws a rectangle below the line and one above
  it and reads the three colours back at the pixels where each must win.
- *A line that leaves the clip on each of the four sides changes no pixel outside it*:
  `DrawLine_LeavingTheClipOnOneSide_ChangesNoPixelOutsideIt` once per side, plus
  `DrawLine_CrossingTheClipOnEverySide_ChangesNoPixelOutsideIt`; both count every pixel of the target outside
  the clip that is not the background and require zero, and the per-side test also requires that the part
  inside was drawn.
- *The frame report counts the segments and the draw calls the lines took*: `LineSegmentsDrawn`,
  `LineBatches` and `LineDrawCalls` on `FrameReport` and on each `PassReport`, in `ToJson` as
  `lineSegmentsDrawn`, `lineBatches` and `lineDrawCalls`, per pass and for the frame.
  `DrawLine_WithASegmentWhollyOutsideTheClip_DrawsOnlyTheRest` proves the counts say what was really drawn.
- *Nothing per frame*: `DrawLine_FrameAfterFrameWithEverySeriesMoving_AllocatesNothing` draws 16 series of 8
  segments, every point moving every frame, each under its own clip, over 16 measured frames: **0 bytes**.

**On Windows, Linux and macOS.** The acceptance asks for the picture tests inside the gate on all three. The
macOS gate checks a solution filter that leaves out every test project needing a GPU device, because macOS
creates one only on a program's main thread, where no test runs (the owner's answer to question 3 of
`m4-gpu-spike`). So the picture tests run in the gate on Windows, Linux x64 and Linux ARM64, and macOS checks
that it draws lines through `Economicon.RenderSmoke`, which owns its main thread and runs as a step of the
same job on every system: a new check draws one flat line across the whole target and reads back every pixel
of every row, inside the line and outside it. Logged as A5.

**Looked at it, not only the tests.** `tmp/t3/look` writes three pictures through the real renderer on this
PC (Direct3D 12, RTX 3090). `joins.png`: twelve joins from a 15-degree turn to a turn straight back, at
widths 2, 5, 8 and 11; every corner is solid, with no notch at any of them, and 24 segments cost **1 draw
call**. `series.png`: three series of 400 pixel columns reduced to two points a column, 2,397 segments,
**1 draw call**, the spikes one column wide all present. `clipped.png`: the same three series under a plot
they leave on all four sides, with the plot's own rectangle behind them: the ink stops exactly on the plot's
edges and the plot's background shows through, at **1 line draw call and 2 draw calls in all**.

### Decision: what form a line takes (T3, 2026-12-23)

**Options.**
- *One upright rectangle per pixel column, through the existing sprite path.* Needs no shader. Measured on
  this PC (`tmp/t3/columns`, 16 series over an 800-pixel plot, 12,800 rectangles under one clip, Release):
  **1 draw call, 1 batch, 8.4 bytes allocated per frame**, which is measurement noise. It cannot draw the
  task's own acceptance: a column has no width across the line, so a flat line of width 4 and a steep one of
  width 4 come out different thicknesses, an upright line degenerates to a single column, and a series with
  fewer points than columns comes out as steps. `DrawLine_AnUprightLine_FillsExactlyTheBlockItsWidthCovers`
  and the four steep cases of `DrawLine_ASlope_...` are the tests this form fails.
- *Thin meshes through the existing mesh pipeline.* A `Mesh` is uploaded through `Mesh.UpdateAsync` on the
  renderer's own thread and carried over the frames that follow (`IRenderer.CreateMesh`), so geometry that
  changes every frame would be re-uploaded every frame and a frame drawing a mesh still on its way skips it.
  `IRenderer.DrawMesh` is documented "Submit to Scene", and the mesh pipelines are built against the depth
  target only a Scene pass has, so a chart in the interface could not use them at all.
- *An instanced segment shader.* One instance per segment carrying its two ends, its half-width and its
  colour; the vertex shader builds the quad from the vertex's own number, as the sprite shader already does.
  This is the form the prior art describes: Rye Terrell's write-up sets `pointA` and `pointB` per instance
  with "the `divisor` to one, which indicates that this attribute has one value per instance", computes
  `xBasis = pointB - pointA` and `yBasis = normalize(vec2(-xBasis.y, xBasis.x))` and then
  `vec2 point = pointA + xBasis * position.x + yBasis * width * position.y;`, and says a whole line strip
  "complete with caps and joins" can be drawn "with a _single_ draw call".

**Whether the pinned shader tool could be built: yes, and it was.** `work/m4-gpu-spike/progress.md`, T9,
pins SDL_shadercross at commit `44d743a8035bb1fb888ffd86c3b1ec30d4ddb2a6`, SPIRV-Cross at
`f11ba9f0b21ba8fc15153d50a2a1ae31ab1cf8f7`, DXC `dxc_2026_02_20.zip` and the SDL 3.4.22 development kit, and
gives the commands. Rebuilt in this session under `tmp/t9/` with Visual Studio 2022's own CMake and Ninja.
Both archives' SHA-256 matched the pinned values exactly (`a1e8903...36151e` for DXC,
`8e2abf2...30954b` for the kit). The rebuilt tool recompiled the committed `Sprite.vert`, `Sprite.frag` and
`Mesh.vert` and all nine files came out **byte for byte equal** to the ones in git, so it is the same tool.
Building it took one clone, two downloads and about three minutes of compiling. What is kept afterwards is
`tmp/t9/tool/` (24 MB, the six files the compile needs) and `tmp/t9/build.cmd`, the commands that made it;
the sources, the downloads and the build trees, 350 MB of them, were deleted. Nothing in the repository
refers to the folder: a build compiles shaders only when it is handed the tool's path
(`-p:Shadercross=<path>`), and every machine without it builds with the committed forms as they are.

**Sources** (all opened in this session):
- https://wwwtyro.net/2019/11/18/instanced-lines.html (the instanced form, round joins, one draw call)
- https://mattdesl.svbtle.com/drawing-lines-is-hard (miter joins: "the miter length grows exponentially
  toward infinity, and causes huge artifacts in rendering", and its advice to "fall back to another join
  (i.e. bevel) when the angle is too sharp")
- `work/m4-gpu-spike/progress.md`, T9, and the tool rebuilt from it, as above
- The measurement of the column form in `tmp/t3/columns`, above

**Chosen: the instanced segment shader, with each segment's quad reaching half a width past both of its
ends.** It is the only one of the three that draws the width the caller asked for at any angle, which the
acceptance requires, and the tool that compiles it can be built and gives byte-identical output.

The join is my own and needs no instances of its own. Terrell draws round joins as extra semicircle
instances, and the miter joins the other page describes need a limit for sharp angles. Extending each
segment's quad by half a width along its own direction instead means the quad already covers the square of
the line's width centred on each end, turned to the segment's direction, and that square holds the circle of
the line's width around the end. Two segments that meet therefore both cover that circle, at any angle, with
no instance and no special case between them: the gap a join has to close is closed by each segment on its
own. `DrawLine_TwoSegmentsMeetingAtAnyAngle_LeaveNoGapAtTheJoin` is that claim as a test, and `joins.png` is
it as a picture.

### Decision: how a line is cut to the clip (T3, 2026-12-23)

**Options.**
- *Segments cut on the CPU, as sprites are.* `SpriteInstance.CutTo` cuts a sprite exactly because a sprite is
  an axis-aligned rectangle. A line is not: cutting its centre line against the clip leaves the half-width
  outside. Measured (`tmp/t3/spill`, a plot 160 by 80): a flat line one pixel inside the plot's top edge,
  every point of whose centre line is inside the plot, leaves **176 pixels** outside the plot at width 4 and
  **1,376** at width 16; a diagonal with both ends inside leaves 78 at width 8 and 368 at width 16. The
  acceptance says no pixel outside the clip may change, so this option fails it outright. Cutting the stroke
  itself gives a polygon of up to eight corners, which is no longer one instanced quad.
- *A scissor per batch.* `SDL_SetGPUScissor(SDL_GPURenderPass *render_pass, const SDL_Rect *scissor)` is a
  setter on the render pass taking one rectangle, so one draw call carries one scissor and every change of
  clip ends the batch. In the frame `DrawLine_OnceUnderEachOfManyClips_IsStillOneDrawCall` draws, that is
  **16 draw calls against 1**. The rectangle is also whole pixels of the target, while this engine's clip is
  in the pass's own world units, so lines and sprites would be cut by two mechanisms that have to agree on
  every edge.
- *The clip in each segment's own record, cut in the fragment shader.* 16 bytes more per segment (40 in all,
  the same as a sprite's record), one comparison per pixel, and nothing in the batching to say about clips.

**Sources** (opened in this session):
- https://wiki.libsdl.org/SDL3/SDL_SetGPUScissor - the signature above; the page says nothing about the
  rectangle's units or how long the state lasts, so the count rests on the signature, which takes the pass
  and one rectangle.
- The spill measurement in `tmp/t3/spill`, above, and `DrawLine_OnceUnderEachOfManyClips_IsStillOneDrawCall`.

**Chosen: the clip travels in each segment's record and the fragment shader drops the pixels outside it.**
It is exact, which the CPU cut is not, and it keeps the rule the engine already has for sprites - "a clip
never splits a batch" (T7) - which the scissor would break. The cost is 16 bytes a segment and a comparison
a pixel; the gain is that a screen of many plots is still one line draw call, which is what a chart screen
is. Reversing it later is a change to one shader and one record, with every test above unchanged.

**Routine choices,** one line each. Lines go through two pipelines, one with the depth test for the Scene
pass and one without for Overlays and Ui, mirroring exactly what the sprite queue already does, rather than
refusing the Scene pass: the second pipeline is one more call at start-up and refusing Scene would be an
arbitrary limit on a primitive meant to be general. A line carries no texture and no material, so it is not
added to `EngineShaders`: that catalogue is what a material def may name, and `PackMaterials` accepts
anything in it but `engine:sprite` as a mesh shader, so an entry there would let a mod write a material that
resolves and then draws wrong. Colour and width stay plain parameters of `DrawLine`, never constants in draw
code, so a theme sets them (goal.md, Moddability). `RendererSettings.LineSegmentsPerFrame` defaults to
65,536, which covers 16 series reduced to two points a column across a 1920-pixel plot and costs 2.6 MB of
staging and 2.6 MB on the GPU; whoever creates the renderer lowers it.

**Notes for review this task added.** `src/Economicon.Render/PublicAPI.Unshipped.txt : changed (the declared
public API)` - the 14 lines `DrawLine`, the three counts on both reports and the new setting need; the build
is red without them. The `src/Economicon.UI/PublicAPI.Unshipped.txt` note predates this task (T1 and T2).
Three assertions in `Economicon.RenderSmoke.Tests` that counted the smoke's pixel checks were changed from
four to five, because this task adds the fifth; the checks they already named are untouched and the new one
is named too. `RendererWatchingWrites`, the stand-in renderer in `Economicon.UI.Rendering.Tests`, gained
`DrawLine` passing through to the renderer behind it, because it implements `IRenderer`.

**Follow-ups noticed (not tasks).**
- Lines have no antialiasing, so a slope is drawn with hard pixel steps, as everything else this renderer
  draws is. Softening the edge is a change to the line fragment shader alone, which already has the segment's
  geometry it would need. Logged as A6.
- Where two segments of one line overlap at a join, a colour that is not opaque is blended twice and the join
  comes out darker than the line. Nothing in this goal draws a translucent line; a chart series is opaque.
- `tmp/t3/columns` measured the per-column form at 3.5 to 4.9 ms a frame for 12,800 rectangles, but that
  number is the GPU filling a great deal of overdrawn area on a loaded PC, not the CPU: at 3,200 rectangles
  it was 3.2 ms and at 800 it was 0.36 ms, which is not a straight line. It is not evidence about the frame
  budget either way; T10 takes the timings.

## 2026-12-23 - T4: the line chart as a widget on the tree

`engine:line-chart` is a widget kind like any other. `LineChartWidget` takes the box the layout gives it,
works out its plot, both axes and their labels from that box, and writes three layers into the draw list:
the plot and its grid as quads, every series as a line, the labels as glyph runs. The tree gained the kind,
`PayloadForChart`, and a case in `WriteDrawList` beside the one tables already have; **nothing of charts is
in the layout or the hit testing**, which is what the task asked. `UiDrawList` gained a line layer
(`DrawPolyline`, `AddPolyline`, `LinePoints`) between its quads and its glyph runs, and `UiDrawer` draws it
through `IRenderer.DrawLine`. `ChartStyle.Neutral` holds the colours, the line and grid widths, the label
gap, the gutters and the tick target; a series carries its own colour, given with it to `Add`.

**Evidence.** `GREEN in 100.9s` (build 57.3s, fast tests 39.8s, guard scan 3.8s), 130 tests in
`Economicon.UI.Tests`. The tests that hold each acceptance item:

- A widget like any other: `ChartWidgetTests` - `Add_AChartGrowingInARow_IsGivenTheWholeScreen`,
  `Add_AChartBesideATableInARow_SharesTheRowWithIt`, `WidgetUnder_APointOverAChart_FindsTheChart`,
  `WidgetUnder_APointOverThePartOfAChartAScrollContainerCutAway_FindsNothingOfIt`.
- Plot, grid, both axes, several series, in layers, one batch each: `ChartDrawListTests` -
  `WriteDrawList_AChartOfTwoSeries_WritesThePlotThenItsGridThenTheLinesThenTheLabels`,
  `WriteDrawList_AGridLine_SpansThePlotAcrossOrUp`; and with a real GPU,
  `ChartPictureTests.Draw_AChartOfThreeSeriesOverTheWholeScreen_DrawsEachLayerAsOneBatch` reads the frame
  report: **3 batches in the interface pass** (quads, lines, glyphs), **1 line batch and 1 line draw call**
  for three series, and the pass's segment count equal to the chart's own.
- Colour, width and spacing as parameters with neutral defaults:
  `WriteDrawList_AChartNobodyGaveAStyle_DrawsItInTheNeutralOne`,
  `WriteDrawList_AChartOfTwoSeries_DrawsEachInItsOwnColourAtTheStylesWidth`.
- Nothing outside a scroll container's clip:
  `ChartPictureTests.Draw_AChartHalfOutOfAScrollContainer_DrawsNoPixelOfASeriesBelowIt` counts **zero**
  pixels of the series colour below the container and more than zero inside it, with the plot proven to
  reach below the container so an unclipped line would show there; and
  `ChartWidgetTests.WriteDrawList_AChartHalfOutOfAScrollContainer_WritesItsLinesUnderTheContainersClipAndThePlot`.
- Allocates nothing, and the JSON report: `ChartFrameAllocationTests` - **0 bytes** over 500 measured frames
  of four full series of 2,000 points, appending to every one each frame, both for a steady chart and for
  one whose values keep rising past every tick so the axis is laid out again every frame.
  `ChartReportJsonTests` reads `pointsHeld`, `pointsRead`, `pointsDrawn` and `segments` back.
- At a fractional display scale: `ScaledChartTests` at 1, 3/2 and 2 - the series reduce to the plot's own
  pixel columns, no point lands outside them, and the line width scales.

**Looked at it.** Rendered a 400x240 chart of three 4,000-point series offscreen and read the picture:
plot, grid on the labelled ticks, labels in both gutters, three sine-like series in their own colours
sweeping the plot with no gaps at the joins and cut cleanly at the plot's right edge. The scratch fixture
that saved it is not committed.

**Decisions.** Recorded as A7 (a chart works everything out from its box, with no turn during the layout),
A8 (the value range follows the points the plot shows, and a gap is bridged) and A9, marked for owner
review (a line's points and width travel in pixels while the plot, grid and labels are placed in layout
units). Routine choices, one line each: the grid is drawn as quads rather than as lines, because an
axis-aligned rectangle through the sprite path is crisp without thinking about which half of a pixel a
line's edge falls on, and it keeps the quad layer and the line layer one batch each; each axis's own line
is the grid line at its lowest tick, which the label thinning always keeps, so no extra quads are needed;
a series of one point is written as a segment with both ends in the same place, which the renderer draws
as the round end of a line, so one reading still shows.

**Two bugs found reading the diff, each fixed with a test that fails when the fix is reverted.** A series
added after the chart's first frame kept the plot width it was built with and reduced to that width inside
the chart's buffer (`WriteDrawList_ASeriesAddedAfterAFrame_IsReducedToThePlotTheChartAlreadyHas`); every
series is now resized every frame, which costs a comparison each. A chart whose clip showed none of its
plot still wrote every segment for the renderer to throw away a pixel at a time
(`WriteDrawList_AChartWhollyOutsideItsClip_WritesNoLineAtAll`). A third was found while designing the
picture test: a label wider than its gutter was shifted to a negative offset and drawn left of the chart's
own box (`WriteDrawList_LabelsWiderThanTheirGutter_StillStartInsideTheChartsOwnBox`); it now starts at the
gutter's left edge.

**Notes for review this task added.** `src/Economicon.UI/PublicAPI.Unshipped.txt : changed (the declared
public API)` - the 82 lines `DrawPolyline`, the two new `UiDrawList` members and its five-buffer
constructor, `ChartStyle`, `ChartReport`, `ChartReportJson`, `LineChartWidget` and `WidgetTree.LineChart`
and `PayloadForChart` need; the build is red without them. The `src/Economicon.Render` note predates this
task (T3).

**Follow-ups noticed (not tasks).**
- `UiDrawList.AddQuad` and `AddGlyphRun` are public, but the new `AddPolyline` is internal, so a mod
  writing its own widget type can draw quads and text into the list but not a line. The goal's moddability
  item asks for exactly that; whatever T7 opens up should cover lines too.
- A chart whose values are beyond what an axis shows, or whose range is vanishingly narrow beside its own
  magnitude, throws out of `ChartAxis.Of` in the middle of a frame. `ChartAxis` has its own tests for both
  refusals; nothing the goal reaches gets near them, so the chart does not catch or re-word them.
- `WidgetTree.WriteDrawList` now walks every widget rather than only the tables, so drawing costs one read
  per widget of the screen. A thousand-widget screen is a thousand reads a frame, which is nothing beside
  what it draws, but if drawing ever shows up in a profile this is the place to keep a list of the widgets
  that draw.

## 2026-12-23 - T5: the bar chart

`engine:bar-chart` is a widget kind like any other, drawn by `BarChartWidget`. It takes one list of values
and a colour (`Show`), works its plot, both axes and their labels out from the box the layout gave it, and
writes the plot and its grid, then one quad per value, then the labels. A bar reaches from its value to the
zero line: up the plot for a positive value, down for a negative one, and one unit of bar for a reading of
nothing, so nothing in the list is invisible. The value axis always reaches zero, so a bar is its share of
the tallest rather than a sliver of a range that starts at 100.

**The plot, the grid and the labels moved into `ChartPlot`,** which both chart kinds own one of. It holds the
style, the tick and label buffers, works out both axes (`LayOutAxes`) and writes the grid and the labels. The
line chart's drawing lost those three jobs and kept its own: reducing the series and writing them as lines.
Nothing of the line chart's behaviour changed with the move - its 130 tests were green before the bar chart
existed.

**Evidence.** `GREEN in 239.9s` (build 133.7s, fast tests 100.9s, guard scan 5.3s) on a PC 44% busy with
other programs. The tests that hold each acceptance item:

- A widget kind that draws bars from the zero line: `BarChartDrawListTests` -
  `Add_ABarChartGrowingInARow_IsGivenTheWholeScreenAndKnownByItsOwnId`,
  `WidgetUnder_APointOverABarChart_FindsTheChart`,
  `WriteDrawList_ABarChart_WritesThePlotThenItsGridThenTheBarsThenTheLabels`,
  `WriteDrawList_APositiveAndANegativeValue_DrawsThemFromOneSharedZeroLine`,
  `WriteDrawList_EveryValuePositive_StandsEveryBarOnTheSameFoot`,
  `WriteDrawList_ValuesWellAboveZero_DrawsEachBarAsTallAsItsShareOfTheTallest`,
  `WriteDrawList_AValueOfExactlyZero_StillDrawsABarOfItsOwn`.
- 200 bars in a chart 300 logical units wide, at scales 1, 3/2 and 2: `ScaledBarChartTests` - all 200 drawn,
  **every bar at least one physical pixel wide and one tall**, every one inside the plot, and no two on top
  of each other. Reverting the one-unit floor turns three of these nine cases red.
- Ticks and labels through the same code as the line chart, in one test over both:
  `ChartLabelPlacementTests.WriteDrawList_AChartOfEitherKind_LabelsEveryGridLineAcrossThePlot(Line|Bar)`, and
  beside it `..._PlaceTheirValueTicksAlike` and `..._WriteTheSameValueLabels`, which show a line chart and a
  bar chart of the same range writing **the same grid rectangles and the same label glyphs**.
- Pictures for the owner: `WrittenChartPictureTests` writes `work/m5-charts/pictures/line-chart.png` (three
  generated series of 4,000 points) and `bar-chart.png` (24 values either side of zero) at 960x540 through
  the real font, and checks each file decodes at that size with the chart's ink in it.
- Allocates nothing: `BarChartFrameAllocationTests` - **0 bytes** over 500 measured frames of 200 bars handed
  over again every frame, both for a steady chart and for one whose values keep rising past every tick.

**Looked at it.** Opened both written pictures. The bar chart shows bars standing on the zero line, up and
down, the grid on the labelled ticks and both axes' labels; the line chart shows three series sweeping the
plot in their own colours with the labels in both gutters.

**Two defects the pictures showed, each now fixed with a test that fails when the fix is reverted.**
- The across labels did not name the bars under them: the bars filled the plot by index while the axis ran to
  a rounded number past the last bar, so the line marked 5 stood somewhere inside bar 4. Bars are now placed
  through the across axis, which counts bars (A10):
  `WriteDrawList_ABarChart_StandsEachBarAtItsOwnPlaceOnTheAxisAcross`.
- The highest value label was drawn half above the chart's own box, so the picture cut it in two. A value
  label on the plot's top or bottom edge is now kept inside the box (this is `ChartPlot`, so it fixes the
  line chart too): `WriteDrawList_AChartOfEitherKind_KeepsEvenItsHighestLabelInsideItsOwnBox(Line|Bar)`.

**Decisions.** Recorded as A10 (a bar chart shows one list, with the bars counted along the bottom) and A11
(bars take their gap from their own share and never shrink below a unit). Routine choices, one line each:
`ChartReport` is reused for bars rather than given a type of its own, because the JSON an agent reads
(`ChartReportJson`) then covers both kinds with no second writer; a bar chart holds one colour for the whole
chart rather than one per bar, because a colour per bar is a content decision no part of this goal makes; the
payload checks of the tree's three content kinds became one `ThrowIfNotOneOf`, because a third copy of the
same six lines pushed `ThrowIfNotThePayloadOf` past the length the analyzer allows.

**Notes for review this task added.** `src/Economicon.UI/PublicAPI.Unshipped.txt : changed (the declared
public API)` - the 14 lines `BarChartWidget` and its members, `ChartStyle.BarGap`, `WidgetTree.BarChart` and
`PayloadForBarChart` need; the build is red without them. The `src/Economicon.Render` note predates this task
(T3).

**Follow-ups noticed (not tasks).**
- `UiDrawList.AddPolyline` is still internal while `AddQuad` and `AddGlyphRun` are public, so a mod writing
  its own widget kind cannot draw a line into the list (noted in T4; T7 is meant to open this up).
- A bar chart of more bars than its plot has logical units still draws every bar, but bars then sit a unit or
  two from their own ticks because each takes the next free unit. Nothing in this goal reaches it: the goal's
  own case is 200 bars in 256 units of plot.
- The pictures are written on every run of the fast tier, so a run on a machine whose GPU draws a pixel
  differently leaves the two files changed in the working tree. Harmless, and it is what keeps the pictures
  the owner reads up to date.
- `Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole` (`Economicon.Cli.Tests`, nothing to
  do with charts) failed once on a run where other programs held 48% of the PC, reading past the end of the
  socket, and passed on its own and in the next whole check. A socket test that depends on how the two ends
  are scheduled is a flake waiting to happen on the owner's PC; worth a look from whoever owns the control
  API next.

## 2026-12-23 - T6: the chart-load scene, its allocation test and its counts

`ChartLoad` is the `chart-load` scene, beside `LayoutLoad` and `DrawnTableLoad` in `Economicon.Cli`: a line
chart of 16 series over a bar chart of 200 bars, three quarters of the screen to one quarter, drawn into an
offscreen target through the real font. Every ring starts full - the series are filled before the first frame,
not grown into - so every frame the scene runs drops a point to make room for the one it appends, which is the
state the budget is about. `BeforeTick` works out the next value of every charted property and of the 200 bars
(what a publication would carry); `RunTick` appends a point to every series, hands the bars over again, lays
the screen out, writes it into one draw list and draws it. `Full()` is the shape the budget names (16 series of
100,000 points at 2560x1440); `AtSize` is the same scene through the same code at a series size and target a
fast test can run. The scene is **not** registered as an `econ bench` scenario: that is held with the timing
(goal.md, *Performance*; T10).

**What the scene reports.** `LastFrameJson` gives `seriesCount`, `bars`, `plotColumns`, `pointsHeld`,
`pointsRead`, `pointsDrawn`, `mostPointsDrawnInASeries`, `segments`, `uiDrawCalls`, `glyphsDrawn` and the four
draw-list lengths, built outside the frame so a measured frame never pays for it.

**Evidence.** `GREEN in 126.6s` (build 20.6s, fast tests 99.5s, guard scan 6.5s) on a PC 45% busy with other
programs. The tests that hold each acceptance item:

- The scene exists and runs: `ChartLoadTests` (fast tier, 16 series of 2,000 points at 320x192) -
  `TheScenesShape_IsTheOneTheBudgetWasMeasuredOn` pins 16 / 100,000 / 200 / 2560x1440,
  `LastFrameJson_AfterAFrame_ReportsWhatTheChartsHeldReadAndDrew`,
  `LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull`, and `AtSize_WithFewerPointsThanASeriesNeeds_IsRefused`.
- **0 bytes per warmed frame while every series goes on growing:**
  `RunTick_FrameAfterFrameWhileEverySeriesGrows_AllocatesNothing` - 0 bytes on the frame thread and 0 on the
  upload and glyph threads over 8 measured frames, with 16 points appended every one of them.
- **At most two points a series a pixel column**, at both sizes:
  `ChartLoadTests.RunTick_AtTheReducedSize_...` and the full-size counting run
  `ChartLoadCountTests.RunTick_AtTheFullSeriesSize_DrawsAtMostTwoPointsASeriesAPixelColumn`
  (`[Category("Slow")]`). At full size: `plotColumns` 2,516, `mostPointsDrawnInASeries` **5,032**, which is
  exactly twice the columns and not one point over.
- The reduction is doing its job: `ChartLoadCountTests.RunTick_AtTheFullSeriesSize_ReadsTheArrivingPointAndTheOneItPushesOut`
  - a steady frame reads **232** points of the 1,600,200 held (two a series, plus the 200 bars it is handed).

**Looked at it.** The full-size frame's own report, read from the slow run:

```
{"frame":0,"seriesCount":16,"bars":200,"plotColumns":2516,"pointsHeld":1600200,"pointsRead":232,
 "pointsDrawn":80712,"mostPointsDrawnInASeries":5032,"segments":80496,"uiDrawCalls":3,"glyphsDrawn":68,
 "quads":221,"polylines":16,"linePoints":80512,"glyphRuns":19,"glyphs":68}
```

16 series of 100,000 points and 200 bars reach the GPU as **three draw calls** - one batch of quads, one of
line segments, one of glyphs - which is what keeping the three layers apart was for.

**Memory, measured.** `ChartSeriesMemoryTests.ChartSeries_OfAHundredThousandPoints_CostsLittleMoreThanItsPointsAlone`
measures the bytes a series really allocates rather than working them out from the layout of a point: a series
of **100,000 points reducing to 2,560 columns costs 1,805,024 bytes** - 1,600,000 of history and **205,024 of
reduction data**, 12.8% over the history itself. Sixteen of them are 27.5 MB. The test holds a series to within
a quarter more than its points alone, which is what would catch reduction data that grew with the history
rather than with the plot.

**The renderer's line budget had to be stated, not defaulted.** `RendererSettings.DefaultLineSegmentsPerFrame`
is 65,536, which its own comment says covers 16 series across a 1,920-pixel plot. The scene's plot is 2,516
pixels wide, so its frames write **80,496** segments and the default would have refused them. `UiScene.Of` now
takes the line segments a scene needs beside the sprites it needs; the two scenes that draw no lines pass
`UiScene.NoLines`, which is the one segment the renderer will not go below. One line of behaviour change in two
existing files, no change to what either scene draws.

**Decisions.** Routine choices, one line each: the scene stacks a line chart over a bar chart in the root
column at shares 3 to 1 rather than giving the bar chart a fixed height, because the shares hold at every
target size the scene runs at, so the small run is the same screen as the full one; the rings are filled with
`Fill` before the first frame rather than grown a point at a time, because a scene that grew into 1.6 million
points would spend its first 100,000 frames in a state the budget is not about; `AtSize` reduces the points a
series holds and the target, and keeps 16 series and 200 bars, because those are the scene's shape and cost
almost nothing; both charts draw in one neutral grey, because what colour a series is drawn in is a game's
decision and a load scene makes none.

**Notes for review this task added.** None. The two the check lists (`src/Economicon.Render` and
`src/Economicon.UI` declared public API) predate this task (T3 and T4/T5): this task changed no public API
file, no setting and no test.

**Follow-ups noticed (not tasks).**
- The scene is built and counted but not timed, and is not in the `presentation` suite of `econ bench`. That
  is T10, held on the owner's pause on heavy performance work.
- `ChartSeries.Resize` rebuilds its bucket array whenever the slot count changes, growing or shrinking, so a
  screen whose chart changed width every frame would allocate every frame. Nothing the goal reaches does that
  - a plot changes width when a layout changes - and the scene's one resize is inside its warm-up.
- A series whose ticks are not consecutive (the real case T7 builds: publications the frame thread skipped)
  spans more ticks per point, so its reduction window shifts more often. The scene appends a point a tick, so
  it never pays for that; worth a count of its own once T7's appending from publications exists.

## 2026-12-23 — T7: Append from publications and chart a mod's own series

**What changed.** A chart can now be fed straight from publications, and the stand-in presentation mod
charts a value of its own.

- `ChartSeries.AppendIfNewer(tick, value)` (`src/Economicon.UI/ChartSeries.cs`): records the value a
  publication carried unless the series already holds that tick or a newer one, and answers whether it
  recorded a point. This is what a frame calls with the tick and the value of the lease it is drawing, so a
  frame opened between two publications records nothing, a publication the frame thread never saw leaves no
  point, and a lease from before the world's first publication (tick -1) leaves the chart empty. The strict
  `Append`, which refuses a tick it has seen, stays for a game filling a history whose ticks it is sure of,
  and is what the new way calls once it has decided (questions.md, A12).
- `TestMod.Presentation.WarmthTrend` (237 lines): the mod's own screen for the warmth of its whole floor
  over time. It builds a line chart, adds a series of the value it publishes itself, appends one point per
  publication its own frame reads, and draws the chart into an offscreen picture — through the engine's
  public API alone, as `FloorLedger` does for a table.

**Evidence.** `GREEN in 234.4s` (build 106.2s, fast tests 113.5s, guard scan 14.7s).

- **One point a publication, never the same tick twice, each point with its own tick:**
  `ChartSeriesTests.AppendIfNewer_APublicationAfterTheNewestPoint_RecordsItAndSaysSo`,
  `..._ThePublicationItAlreadyHolds_LeavesNoSecondPoint`,
  `..._APublicationOlderThanTheNewestPoint_LeavesNoPoint`,
  `..._BeforeTheFirstPublication_LeavesNoPoint`,
  `..._PublicationsTheFrameThreadSkipped_LeaveNoPointAndKeepEachPointsOwnTick`,
  `..._AValueThatIsNotANumber_Throws`.
- **The mod's chart over real publications of its own floor:**
  `WarmthTrendTests.Record_ThePublicationsOfTheModsOwnFloor_HoldsExactlyTheValuesTheyCarriedInTickOrder`
  drives a world of the mod's floor module, subscribes the mod's own view to the publication its module
  registers, advances twelve ticks and takes each publication the way a frame thread does. The chart holds
  twelve points, each the floor's whole warmth at the end of its tick, at that publication's tick.
  `..._ThePublicationTheChartAlreadyHolds_LeavesNoSecondPoint` and
  `..._PublicationsTheFrameThreadSkipped_LeavesThoseTicksOutAndKeepsTheRestsOwnTicks` (ticks 0 and 3, no
  points for the two publications the frame thread was too busy to take).
- **Presentation state.** `WarmthTrendTests.Advance_OfAWorldTheModCharts_LeavesItsHashesAsARunNoChartReadsLeavesThem`:
  two worlds of the same seed over the same twelve ticks, one charted and one with nothing subscribed, give
  the same `StateHashNow()` and the same `FinalStateHash()` while the chart does hold its twelve points — so
  nothing of a chart is hashed or reaches the simulation. That it is never *saved* is structural and already
  tested: `PresentationArchitectureTests.PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState`
  holds `Economicon.UI`, where a series lives, to reaching neither `Economicon.Persistence` nor
  `Economicon.Sim`, so no save or snapshot can name it.
  `WarmthTrendTests.PointsHeld_AChartBuiltAfterALoad_IsNothingUntilTheGameFillsIt`: a trend built afresh over
  a world that is already twelve ticks in holds nothing until the game fills it from a history of its own.
- **A published value survives reduction:**
  `ChartSeriesReductionTests.CopyPointsTo_APointNeitherTheLowestNorTheHighestOfItsColumn_AnswersTheValueAsPublished`
  — a column of three points reduces to its lowest and highest, and the series still answers 7.25 for the
  point the reduction left out. (This one passed against T1's code as written; it is the acceptance item
  written down as a test, and it fails if reduction ever starts overwriting the ring.)
- **Nothing on the heap:** `ChartSeriesAllocationTests.AppendIfNewer_APublicationOfferedOverSeveralFrames_AllocatesNothing`
  — 0 bytes over 2,000 measured frames, each offering a publication, half of them one the series already held.

**Looked at it.** The paint test writes the mod's picture out (`warmth-trend.png`, beside the test binary;
the path is printed to the test output) and I opened it: a green line climbing left to right across the plot,
the grid and the tick labels 0, 5 and 10 along the bottom, the value labels up the left gutter, and nothing
of the series outside the plot — which
`Paint_TheModsChartOfItsOwnPublishedValue_DrawsItsLineInsideThePlotAndNowhereElse` also counts in pixels
(every pixel of the mod's own ink is inside the plot rectangle).

**Decisions.** Routine choices, one line each: the mod charts the floor's whole warmth rather than one
cell's, because it is one number a tick the mod works out from the publication it already reads and
`FloorModule.WarmthAfter` gives the test its exact expectation; the trend is a screen of its own rather than
a chart added to `FloorLedger`, because the ledger's own picture tests measure a table's layout to the pixel
and a chart beside it would move them; the trend's chart warms its glyphs up over a short history of its own,
because a chart with no history labels no axis and so asks for no glyph.

**Notes for review this task added.** One: `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` —
`WarmthTrend` is new public API of the mod, declared as a mod declares its own (the other two listed,
`Economicon.Render` and `Economicon.UI`, predate this task; `Economicon.UI`'s gained one line here,
`ChartSeries.AppendIfNewer`). No setting changed and no test was removed, renamed or skipped.

**Follow-ups noticed (not tasks).**
- The mod's trend sizes its draw list for `ChartAxis.LargestTickCount` ticks an axis rather than for the
  tick target its style asks for, which is generous by about seven times. It costs a few kilobytes once, at
  load, and it cannot be wrong; a game that cared would size for its own style.
- `WarmthTrend` repeats the font, atlas, glyph supply and draw list plumbing `FloorLedger` already has. If a
  third mod screen wants it, the three should share a small opener rather than a fourth copy.

**No task is workable after T7.** T8 (the hover tooltip) waits on `m5-widgets`, which has only a goal.md on
`main`; T9 (binding to published properties) waits on `m5-data-binding`, the same; T10 (timing and the
baseline) is held on the owner's pause on heavy performance work and on `m4-frame-bench`. Checked against
`origin/main` on 2026-12-23. status.md is `stuck` until one of those lifts.

## Orchestrator note (2026-12-23): `m5-widgets` is on `main`; merge it first
**First step: merge `origin/main`** (515a06bf or later) into this branch, before any task. It conflicts, and the
conflicts are design, not text: `m5-widgets` replaced the fixed widget kinds with a registry (`WidgetTypes.Register`,
`WidgetType` with `LayOut`, `TakesPointer` and `WriteDrawList`; one state object per widget through `StateOf<T>`),
`WriteDrawList` takes `WidgetLooks`, and `GameHost.NextFrame` moved to `GameHost.Frames.cs` with the interface's input
step in `GameHost.Input.cs`. Read `work/m5-widgets/summary.md` first.
Conflicts: `WidgetTree.cs` and two public API files. The charts become two registered `WidgetType`s like the engine's
other kinds, and `PayloadForChart` and `PayloadForBarChart` go the way `PayloadForTable` went. Then T8 is open. T9 waits
on `m5-data-binding` and T10 on `m4-frame-bench` reaching `main`.
In the `PublicAPI.Unshipped.txt` files keep both sides, minus whatever no longer exists, and let the build say what is
left. Files the merge brings in from `main`, process files included, are taken from `main` as they are. Check that no
conflict marker is left before you commit, and run `check.ps1` on the merge before going on.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## 2026-12-23 (gate fix, before T8): the glyph thread's own waiting was on the allocation count

The session opened with `check.ps1` **RED**: `ChartLoadTests.RunTick_FrameAfterFrameWhileEverySeriesGrows_AllocatesNothing`
found **24 bytes** on "the other threads" over its ten frames, on a PC 37% busy with other programs. The test
passed alone, passed as a whole fixture and passed over the whole rendering project, so it was reproducible
only under load - exactly the shape `CLAUDE.md` calls wrong ("a check that only holds on an idle PC is wrong").

**What it was.** `TextWorkThread` - the thread every text and interface scene hands its glyph work to, and one
of the two threads that count against those scenes' zero-byte rule - waited for its next pass on a
`ManualResetEventSlim`. That type spins before it blocks and creates its lock object lazily, on the thread
that first has to block for real. On a quiet PC the spin always wins and nothing is ever allocated; under
load the wait eventually blocks, and the lock object lands on the glyph thread's own allocation count. It is
one-off, so it moved the count exactly once, at whatever moment the PC first got busy - before the
measurement on a good day and inside it on a bad one.

**Measured, not guessed** (a scratch probe, now deleted): a thread whose `ManualResetEventSlim.Wait()` won its
spin a thousand times over allocated **0 bytes**; the first wait that truly blocked allocated **24 bytes**,
and the three blocking waits after it **0 bytes** each. That is the failure's number to the byte.

**The fix.** `_asked` is now an `AutoResetEvent` - a kernel event, which never allocates on a wait - and the
"a pass was asked for while this one ran" fact that `_asked.IsSet` used to carry is a `_wanted` flag written
before the event is signalled. The renderer's upload thread, the other thread these tests count, already waits
on an `AutoResetEvent` for the same job (`TextureUploads._wake`, set from inside a frame), so this is the
pattern the repo already uses on a frame path. `_idle` stays a `ManualResetEventSlim`: only setup waits on it
(`UiScene.FillTheAtlas`, `TextLoad.WriteAtlasPages`, the cached run's setup), never a measured frame, and
`ManualResetEventSlim.Set` cannot be the first to need the lock object.

### Decision: how the glyph thread should wait for its next pass (gate fix, 2026-12-23)
**Options:** (a) `ManualResetEventSlim` as it was - spins ~10 iterations before blocking, so a wake that
arrives quickly costs no syscall, but its lazy lock object is 24 bytes on this thread the first time a wait
blocks, at a moment nothing controls; (b) `AutoResetEvent` - a kernel event, `Set` and `WaitOne` are
syscalls and allocate nothing, ever; (c) keep the slim event and force the lock into existence during
construction - nothing public creates it, and the only way to force it is a wait that must block, which is a
sleep in the constructor with a race left over (the thread may not have reached its first wait yet).
**Sources:** the probe above (0 bytes spinning, 24 bytes on the first real block, 0 after); `TextureUploads`
in `Economicon.Render`, where the upload thread already waits on an `AutoResetEvent` and a frame calls
`Set` on it (`TextureUploads.Add(texture, duringFrame: true)`); `presentation:text-load` measured in Release
on this PC after the change - median **1,199,900 ns** against a baseline of 1,455,200 ns (-17.5 %), 99th
percentile **1,822,900 ns** against 2,929,900 ns (-37.8 %), **0 allocated bytes** against 0 allowed, over
1,061 frames at 2560x1440 on direct3d12.
**Chosen:** (b). The scenes wake this thread once a frame, so a syscall per frame is nothing against a 6.9 ms
budget - the measurement above is faster than the stored baseline, not slower - and a thread whose waiting is
itself on the allocation count has to wait in a way that cannot allocate at all, not one that usually
doesn't. (c) trades a real defect for a sleep and a race; (a) is the defect.

**Evidence.** `GREEN in 106.7s` (build 24.5s, fast tests 77.7s, guard scan 4.5s) on a PC **36% busy** - the
same load the red run saw.

- The test that catches it: `TextWorkThreadTests.BytesAllocated_OverPassesThatAllocateNothing_StaysWhereTheFirstPassLeftIt`
  (new, `Economicon.Cli.Tests`) - 64 passes that allocate nothing, each asked for and waited out, must leave
  the thread's reported bytes where the first pass left them. **Red at 24 bytes** against the old code and
  green against the new, in 17-38 ms, so the flake is now a test that fails in a fixed time on an idle PC
  instead of a gate that fails now and then on a busy one.
- The tests it was failing: `ChartLoadTests`, `LayoutLoadTests` and `DrawnTableLoadTests` (16 tests, all
  three scenes that use this thread) pass together, and the whole fast suite is green.

**Looked at it.** `dotnet run -c Release --project src/Economicon.Cli -- bench presentation --only presentation:text-load --json`
on this PC: `"allocatedBytes":0`, `"bytesAllowed":0`, `"hitches":0` over 1,061 frames at 2560x1440, with
21,220,000 glyphs drawn from 2 fonts on direct3d12 (RTX 3090). That count is the frame thread's own plus the
upload and glyph threads', so a real scene on the real GPU reports nothing on the thread this changed.
(`chart-load` itself has no `econ` verb yet - registering it is T10, which is held - so `text-load` is the
scene that drives this code from the CLI today.)

**Notes for review this change added.** None: no settings, golden, public API or CI file was touched, and no
test was removed, renamed or skipped. The three public-API notes the check still lists are T7's, already
explained in that entry.

**Follow-up noticed (not a task).** `Wake` resets `_idle` before it signals, and the thread sets `_idle` after
a pass when nothing more is wanted, so a wake that lands between a pass finishing and that check can leave
`_idle` set with a pass still pending, and a setup-time `WaitForThePassAskedFor` would return one pass early.
Pre-existing and narrowed by this change (the flag is now written before the signal, where `_asked.IsSet` was
written after it), and nothing but setup waits on `_idle`; settling it properly means counting passes asked
for against passes run.

## 2026-12-23 (before T8): the widget registry from `main` is merged in

`m5-widgets` had reached `main`, and the orchestrator note above said to merge it before any task. The merge
brought 142 commits and conflicted in three files, all of them the design change the note described: the
fixed widget kinds became a registry of `WidgetType` objects, each widget holding one state object
(`StateOf<T>`), and `WriteDrawList` took `WidgetLooks` instead of `TableTints`.

**How the conflicts were taken.** `WidgetTree.cs`: `main`'s whole file, plus the two chart ids
(`engine:line-chart`, `engine:bar-chart`) beside the kinds it already names. Everything else of the charts'
side there was the payload plumbing the registry replaces (`PayloadForChart`, `PayloadForBarChart`,
`PayloadOf`, `NoPayload`), or scroll code `main` had moved into `WidgetTree.Scrolling.cs`. The two
`PublicAPI.Unshipped.txt` files: both sides, minus the lines for what no longer exists (the payload methods,
the old three-colour `TableTints`, the old `Add` and `WriteDrawList`), with the build naming what was left.

**The charts are now two registered kinds** like every other kind on `main`: `LineChartType` and
`BarChartType` in `WidgetTypes`, each a leaf that lays out nothing and writes the chart it holds into the
draw list. They need the scale the screen was last laid out for, which the tree now answers as
`ScaleOfTheLastLayout` (internal): a chart reduces and draws in the pixels of its plot, so
`PixelsOf(rectangle)` alone is not enough.

**Two tests were rewritten, not removed.** `Add_AChartWidgetWithNoChart_IsRefused` and its bar-chart twin
tested the payload validation the registry deleted; `main` had already replaced the table's own version of
that test the same way. They are now
`StateOf_AChartWidgetAddedWithNoChart_ThrowsNamingTheKind` and `StateOf_ABarChartWidgetAddedWithNoChart_ThrowsNamingTheKind`,
which prove a chart widget holding nothing is refused by name - the behaviour that replaced the refusal.
`WidgetsLoad` passes `UiScene.NoLines` where the merge left it one argument short, because that scene draws
no lines.

**Evidence.** `GREEN in 140.8s` (build 55.4s, fast tests 73.2s, guard scan 12.2s) on a PC 28% busy, at the
merge commit. `tests/Economicon.UI.Tests` 867/867.

## 2026-12-23 (T8): a chart answers the pointer with the reading under it

Pointing at a line chart opens a note with the exact reading of the point nearest the pointer, one line a
series; pointing at a bar chart opens one with the exact value of the bar under it. The note is a widget of
the engine's own `engine:tooltip` kind: the screen builds it, hands it to the chart (`chart.Note`) and adds
it to the tree, and the chart kind tells it which widget it belongs to at every layout, so a screen rebuilt
never leaves a note pointing at the wrong widget. The tooltip kind opens it after its delay, places it and
draws it over everything else; the charts write only what it says.

**How a chart hears the pointer.** `WidgetType` gained one telling beside the click and the wheel:
`Hovered(tree, widget, frame)`, called by `ReportPointer` for the widget under the pointer. It runs before
anything is laid out, so the reading reaches the pixels of that same frame - the goal's "first frame begun
after the pointer moved" - whatever order the screen was built in. The decision and its alternative are
`A13` in questions.md, marked for the owner's review because it adds to the widget API every game and mod
sees.

**Which point counts as nearest** (`A14`): the one nearest along the bottom, per series, found by halving
the history rather than walking it (`ChartSeries.NearestTo`, a binary search over the ring that reads about
`log2(points)` of them and allocates nothing). The pointer's height says nothing about which reading a
player means on a history, and a chart of several lines then answers for all of them at once. Each line of
the note is a point that series really published, its own tick and its own value.

**How the note is laid out** (`A15`): by the tooltip kind, like every other note - under the widget it
belongs to and pushed back inside the screen - rather than following the pointer, because the goal says not
to write a second tooltip. The note names the tick it is reading, so it says what it is wherever it sits.
Readings are written as exactly as they can be and still read back the same (`A16`).

**Nothing allocates while the pointer rests.** A chart writes its note only when the reading under the
pointer has actually moved: the line chart keeps the point it noted per series and the bar chart the bar and
its value, so a pointer held still, or moved inside one reading, writes no string at all.
`ReportPointer_ThePointerRestingOnTheSameReading_AllocatesNothing` and its bar-chart twin measure 200 frames
of reporting the pointer and writing the whole screen, and both are at zero bytes; with the guard removed
the line chart's test fails, so the test catches exactly that.

**A crash the review of the diff found.** The axis a chart reads the pointer against is the one its last
frame drew, while the box comes from the last layout, so a frame that laid the chart out wider than it has
drawn yet asked the axis for a column outside it and threw out of the input path. The column is now cut down
to the axis's own width. `ReportPointer_AChartLaidOutWiderThanItHasDrawnYet_NotesAReadingItHasDrawn` (both
charts) fails with `ArgumentOutOfRangeException : pixel ('599') must be less than '280'` against the code
before the fix.

**Tests.** `ChartTooltipTests` (12) and `BarChartTooltipTests` (9) in `Economicon.UI.Tests`: the reading at
either edge of the plot, a pointer moved from one reading to another, a chart of two series noting one
reading a line each, a bar chart given another list under the same bar, the note drawn in the frame begun
after the pointer moved and not drawn before the delay is out, a chart with no note or nothing drawn leaving
the pointer to what is behind it, the two allocation tests and the two wider-than-drawn tests. Five more
cases in `ChartSeriesTests` cover the search itself, including a ring that has wrapped and a series holding
no point at all.

**Looked at it.** `work/m5-charts/pictures/line-chart-tooltip.png`, written by
`Draw_ALineChartThePointerRestsOn_WritesItsPictureWithTheNoteOpen`: a 960x540 chart of three generated
series on the software device, the pointer resting at the middle column, the note open at the top left with
`1845: 54.07026010124531` and the other two series' readings under it. (`chart-load` has no `econ` verb yet -
registering it is T10, which is held - so the picture is where this is seen.)

**Notes for review this task added.** One: `src/Economicon.UI/PublicAPI.Unshipped.txt` - `ChartSeries.NearestTo`,
`LineChartWidget.Note`, `BarChartWidget.Note` and `WidgetType.Hovered` are the task's new public surface, each
declared as the analyzer requires. No setting changed; the two tests the merge rewrote are named above with
their reason.

**Follow-ups noticed (not tasks).**
- Neither `chart-load` nor the test mod's trend has a note of its own, so nothing outside the tests points at
  a chart yet. A screen that wants one adds three lines; whichever goal gives `chart-load` its `econ` verb
  (T10) could add one there and show the note in the scene's own JSON.
- A note's widest line and the space around it are given when it is built, so a theme cannot set them later.
  That is the tooltip kind's own shape, not the charts'.
- The word in a note's line (`tick`) is not in it at all: the note is `<tick>: <value>`, which needs no words
  and so needs no translating. A note that wanted "tick 1845" would need text a theme or a pack supplies.

**No task is workable after T8.** T9 (binding series to published properties) waits on `m5-data-binding`,
which still has only a goal.md on `origin/main`; T10 (timing and the baseline) is held on the owner's pause
on heavy performance work and on `m4-frame-bench`, which is in the same state. Checked against `origin/main`
at 61bcbb12 on 2026-12-23. status.md is `stuck` until one of those lifts.

## Orchestrator note: count other threads after the warm-up
`ChartLoadTests` reads `BytesTheOtherThreadsAllocated` ahead of the warm-up frames. That order made three sister tests
red online with 24 bytes a background thread allocates once. Use `Allocation.MeasureEveryThread(...)` as
`LayoutLoadTests` and `DrawnTableLoadTests` on `main` do. The budget stays 0 bytes.

## 2026-12-23 — Orchestrator: data binding is merged in, T9 is workable
`goal/m5-data-binding` passed its review and is merged into this branch, both sides of every conflict kept. The wait of
T9 on it is cleared. `ChartLoadTests` now counts the other threads after the warm-up (`Allocation.MeasureEveryThread`),
still 0 bytes, so the note above is done. **Do not wait for online runs in a session**; the plan's text is fixed.

## 2026-12-23 (T9): a chart follows a published property by name

A line chart's series and a bar chart now bind to a view model's properties through the same
`BoundValues<TView>` every other widget binds through, so a screen names what a chart shows and never copies
a value into it by hand. Three bindings were added beside `Shows` and `Gives`:

- `Charts(ChartSeries, name, view.Whole)` and `Charts(ChartSeries, name, view.FixedPoint)`: the series records
  one point for each publication in which that property moved, at the tick the frame is drawing. The reader
  comes in as a method of the view model, as the text and truth readers do, so binding a series to a kind the
  view model has none of does not compile.
- `Charts(BarChartWidget, name, column, colour, view.Rows)`: one bar a row of that list property, in the
  list's own order, in the colour given at bind time.

`Refresh()` became `Refresh(long tick)` (A17, marked for the owner's review: it is the one call every screen
makes each frame). The new work is in `src/Economicon.UI/BoundValues.Charts.cs` with the two reader delegates
`BoundWhole` and `BoundFixedPoint`.

**What decides that a point is recorded** (A18): the property's version, as for every other bound widget, and
then the series' own tick guard. So a publication in which nothing moved records nothing, and a frame redrawn
over the publication before it records nothing either. A fixed-point value is converted once, where the
binding is made, through the engine's own display conversion.

**A list that shrank** (A19). `RowSource` counts the rows it reports changed, and it reports nothing about
rows it drops, so the refresh compares the source's row count as well as its report count.
`Refresh_AListThatShrankWithoutChangingTheRowsItKept_DrawsNoBarForTheRowsItDropped` fails against the code
with the report count alone, which is what that comparison is there for.

**The mod charts a property it publishes itself.** `WarmthReadings` gained a bound whole number,
`FloorWarmth` - the floor's whole warmth as the newest publication left it - and `WarmthTrend` now follows it
by name (`Follow`, then `Record(tick)`), through public API alone. `WarmthTrend.Record(tick, floor)`, which
summed the lease's rows itself, is gone: the sum moved into the view model, which is where a publication is
read. The six tests that drove it were rewritten to publish through `WarmthReadings` instead of `FloorView`;
one was added for a trend asked to record before it follows anything.

**Tests.** `BoundChartsTests` (13) in `Economicon.UI.Tests`: a series bound to a whole number and to a
fixed-point one, a publication in which nothing moved, the tick the series already holds, a history that
starts empty at bind time, a bar chart over a list that grew, shrank and stood still, a bar chart over a
whole-number column, and the three refusals (a name of another kind, a column the rows have none of, a text
column). `Refresh_FramesOfChartDataAfterWarmUp_AllocatesNothing` measures 2,000 frames of publishing a new
value and a new list of eight rows into a bound series and a bound bar chart: 0 bytes, with the ring filled
and wrapped.

**Evidence.** `GREEN in 165.8s` (build 54.8s, fast tests 106.5s, guard scan 4.6s) on a PC 40% busy, at the
task's last commit. The full check runs on CI at every push.

**Looked at it.** `work/m5-charts/pictures/bar-chart-bound.png`, written by
`Draw_ABarChartBoundToAPublishedList_WritesThePictureItsOwnValuesWouldHave`: 24 bars either side of zero at
960x540, the same shape as the hand-fed `bar-chart.png` beside it, drawn from rows a view model published and
a binding read. And `work/m5-charts/pictures/bound-chart.png`, the mod's own trend: a rising green line over
twelve ticks of its floor's warmth, filled by nothing but the binding. (`chart-load` still has no `econ` verb
- that is T10, held - so pictures are where a chart is seen.)

**Notes for review this task added.** Two: `src/Economicon.UI/PublicAPI.Unshipped.txt` - the two reader
delegates, the three `Charts` bindings and `Refresh(long tick)` in place of `Refresh()` are the task's new
public surface; and `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` - `WarmthReadings.FloorWarmth`
with its generated `Whole` reader, and `WarmthTrend.Follow` with `Record(long tick)` in place of
`Record(long, ReadOnlySpan<FloorCell>)`. Each is declared as the analyzer requires; no setting changed. The
`Economicon.Render` note was already there before this task. The six `WarmthTrendTests` tests renamed or
rewritten are named above: the behaviour they cover is unchanged, only the path the value takes into the
chart.

**Follow-ups noticed (not tasks).**
- A bound series takes its value from one property, so a chart of something computed from several of them
  still needs a view model that publishes the computed number, as the mod's floor warmth now does.
- Nothing binds a chart in `chart-load`: it appends to its series directly, which is what its allocation test
  measures. Whichever goal gives it an `econ` verb (T10) could bind one there and show it in the scene's JSON.
- `BoundValues` now holds four kinds of binding in two files. If a fifth arrives, the per-kind arrays and
  their grow-on-bind helper are the thing to look at.

## Orchestrator note (2026-12-23): final review next, without waiting online
T10 stays open as goal.md allows: list it in the summary with its command and budget. In the finish: the local full gate,
the adversary, `summary.md`, push and stop. **Do not wait for an online run**; the orchestrator opens the pull request,
reads its result and merges. The Mac runs only at night (owner, 2026-12-23), so its absence is no gap.

## Adversary round 1 (2026-12-24, commit 2f107ee9)
**Verdict: FIX FIRST.** Its own `check.ps1 -Full` run in a clean worktree was green (936.5s); the only notes
for review were the three `PublicAPI.Unshipped.txt` files, each with its reason already in progress.md. No
process file, suppression, skipped or removed test, or loosened budget in the diff. Its mutation probes held
on the bucket shift, the `AppendIfNewer` tick guard, the plot clip, line clipping on all four sides, the
culture-invariant labels and the hover path.

**Findings taken as tasks.**
- **T11 (moddability, goal gap).** `UiDrawList.AddPolyline`, `RoomForPolylines` and `RoomForLinePoints` are
  internal while `AddQuad` and `AddGlyphRun` are public, so a mod's own widget kind can draw quads and text
  but not a line. goal.md *Moddability* asks for a mod that "draws lines in its own widget type, all through
  public API"; `TestMod.Presentation` only proves building and binding a chart. Its probe: a `WidgetType`
  subclass in the mod assembly calling `AddQuad` then `AddPolyline` fails to compile with CS1061 on the
  second call alone. We had logged this ourselves twice as a follow-up (T4, T5) expecting T7 to open it up,
  and T7 did not.
- **T12 (bug).** A chart's series are drawn over its own open tooltip. `UiDrawer.Draw` runs quads, then
  lines, then glyph runs, and every UI item is submitted with sort key 0, so the `DrawnOverEverything`
  tooltip writes the last quad but still before every line. Its probe (a series flat along the top of the
  plot, pointer rested until the note opens) counted 50 series pixels inside the note's box where 0 are
  expected; the committed tooltip picture escapes it only because no line reaches that band. The note's text
  survives, because glyph runs come after lines.

**Findings recorded as follow-ups, not tasks (the goal's own use does not reach them).**
- Up to 4 points of one series can land in a single physical pixel column as *drawn*, at scales 1, 1.5 and 2,
  because the across axis rounds outward to round ticks while the reduction is cut from the tick span. The
  reduction's own limit (at most two per reduction column) holds, and no data is lost.
- Each series reduces over its own tick span rather than the chart's shared range, so a chart mixing series
  of very different ages puts more than two points in one pixel column (its probe: two 40-point series a
  million ticks apart). The per-series total stays within twice the column count.
- One `ChartSeries` drawn by two charts of different widths resizes and rebuilds its buckets every frame.
  Nothing in the repo does this and nothing stops a game from doing it.
- A series whose tick span crosses a power-of-two multiple of the plot width re-reads its whole ring that
  frame: at the budget's shape its probe saw median 0.224 ms with a 6.923 ms maximum, inside the stated
  13.9 ms maximum but a 20-30x spike. Already logged at progress.md:159; worth measuring in T10.
- Moving the pointer allocates one string per changed reading, because `TooltipWidget.Text.Text` is a
  `string` that `m5-widgets` owns. Resting is 0 bytes and is tested.
- `ChartSeries.Append` accepts any finite double while `BarChartWidget.Show` refuses a value beyond
  `ChartAxis.LargestValue`, so a line chart of such a value throws mid-frame instead of at the call. Already
  logged at progress.md:513.
- Exceeding `RendererSettings.LineSegmentsPerFrame` throws from inside the frame; the draw list's room check
  does not cover the renderer's own limit.
- No `econ` verb shows a chart: the counts are reachable through `ChartLoad.LastFrameJson` and the chart JSON
  writers in the test suite only. That is part of held T10 and matches how `widgets-load` and `layout-load`
  sit on main.

**Fixed in this session (notes, not blocking).** Two follow-up lines in this file said `AddQuad` and
`AddGlyphRun` were internal; they are public, and only `AddPolyline` is not. Corrected in place.

## Orchestrator note (2026-12-23): main merged in; T11 and T12 are next
`origin/main` (7b8f06f3, keyboard and text entry) is merged in: both goals' additions kept. The tree tells a hovered kind
first and then the kind holding the press. Do T11 and T12, in one session if they fit; the orchestrator starts the second
review round. T10 stays open as goal.md allows. **Do not wait for an online run in a session.**
`WidgetTree.Pixels.cs` is new: the merge took `WidgetTree.cs` over the 400-line limit, so its pixel mapping moved there
unchanged.

## 2026-12-24, T11: the draw list's line is a mod's to draw
`UiDrawList.AddPolyline`, `RoomForPolylines` and `RoomForLinePoints` are public, beside `AddQuad`,
`AddGlyphRun` and `RoomForQuads`, and declared in `src/Economicon.UI/PublicAPI.Unshipped.txt`. Nothing else
of the list changed: `AddPolyline` already copied its points in and already carried the current clip, so
opening it up was a visibility change and two doc lines saying a caller checks the room itself, as `AddQuad`
says.

**What proves a mod can reach it.** `testmods/TestMod.Presentation/WarmthSparkType.cs`, a `WidgetType` of the
mod's own registered beside the warmth bar and the order slip, draws a `WarmthSpark`: the floor's warmth cell
by cell as one bare line with no axis and no label, which is not a chart the engine builds. It writes a quad
and a line through the engine's public API alone. Before the change it did not compile: CS1061 on
`AddPolyline`, `RoomForPolylines` and `RoomForLinePoints`, which is exactly the adversary's probe (round 1,
T11 finding).

**Evidence.** `scripts/check.ps1`: GREEN in 380.3s (build 174.2s, fast tests 187.3s, guard scan 18.6s; the 3s
fast-test limit was not judged, other programs used 49% of this PC). Ten tests in
`tests/TestMod.Presentation.Tests/WarmthSparkTests.cs` and one in `WarmthSparkAllocationTests.cs`:
`KindFor_TheModsOwnLineKind_AnswersItBesideTheEnginesOwnKinds`,
`WriteDrawList_WarmthAcrossTheFloor_DrawsOneLineInTheModsOwnColourAndWidth`,
`WriteDrawList_WarmthRisingAcrossTheFloor_PutsItsPointsAcrossTheWidgetsPixelsColdestLowest`,
`WriteDrawList_WarmthTheSameInEveryCell_DrawsTheLineFlatAcrossTheMiddle`,
`WriteDrawList_TheSparkOnTheScreen_DrawsItsLineUnderTheSameClipAsItsBacking`,
`WriteDrawList_ASparkHalfOutOfAScrollContainer_CutsItsLineToWhatTheContainerShows`,
`WriteDrawList_FewerThanTwoReadings_DrawsTheBackingAndNoLineAtAll`,
`WriteDrawList_ADrawListWithNoRoomForTheLinesPoints_ThrowsNamingWhatTheSparkNeeds`,
`Show_MoreReadingsThanTheSparkWasBuiltFor_SaysSoRatherThanDrawingHalfOfThem`, and
`WriteDrawList_TheModsLineOverAWholeFloor_AllocatesNothing` (64 cells, 20 warm-up and 500 measured frames
with the warmths rising every frame so the whole mapping is worked out again: 0 bytes).

**What I looked at.** The placement test writes the line out as text, a row of characters a row of the
widget's pixels (visibility rule), and the frame it drew is a line rising from the bottom left to the top
right of the widget through its middle - the coldest cell on the bottom row of pixels, the warmest on the
top - which is what the kind's summary says it draws. The clip tests are the other half: the line the mod
wrote carries the same clip as its own backing quad, and a spark half out of a scroll container writes its
line under the container's shorter clip, so a mod's line is cut to what it was given exactly as an engine
chart's lines are.

**Decisions, routine.** Chose a draw-data test over a rendered picture: the acceptance allows either, the
mod's one GPU-backed harness (`WarmthTrend`) sizes its buffers for a chart exactly and commits a picture
whose pixel counts are asserted, so putting the spark on it would have rewritten that picture and its tests
for no new evidence. Chose to leave `ClipTo` internal: the tree sets the clip before a kind's
`WriteDrawList`, so a mod's line is already cut to the area the widget was given, and a public `ClipTo` takes
an absolute rectangle without intersecting, which would let a mod draw wider than the scroll container above
it allows. Chose `Show(ReadOnlySpan<long>)` over taking the published `WarmthReading` rows: the spark then
depends on no row type and a screen hands it whatever warmths it has.

**Notes for review this task added.** Two files: `src/Economicon.UI/PublicAPI.Unshipped.txt` - the three
members this task opened up, which is the task itself; and
`testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` - the mod's new spark and its widget kind. Both are
declared as the analyzer requires and no setting changed. `tests/TestMod.Presentation.Tests/*.csproj` gained
`<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` and a reference to `Economicon.Testing`,
because the engine's allocation measurement refuses a host that collects in the background; every other test
project that measures allocation already has both. The guard scan gave no note for it.

**Follow-ups noticed (not tasks).**
- A mod cannot read the UI scale: `WidgetTree.ScaleOfTheLastLayout` is internal, so the spark takes its line
  width in pixels from the mod's content rather than scaling a logical width the way the engine's chart does.
  A mod can divide its pixel rectangle by its logical one to get the same ratio.
- `AddPolyline` does not drop a line the clip cannot reach, as `AddQuad` and `AddGlyphRun` drop a rectangle:
  a widget laid out to no width still spends a line and its points, which the renderer then draws nothing of.
  Nothing in the repo lays a chart or a spark out to no width.

## 2026-12-24, T12: a note is drawn over the lines it opens over
Every entry of a draw list now carries the layer it is drawn in, as it already carried its clip and its
texture: `DrawQuad`, `DrawPolyline` and `DrawGlyphRun` each gained a `SortKey`, `UiDrawList` writes the
layer the frame is in, and `UiDrawer` hands it to the renderer, which sorts a pass from the lowest key to
the highest. `WidgetTree` puts the widgets whose kinds draw over the whole frame into
`UiDrawList.OverTheWholeFrame` (one call, in `WriteWhatIsDrawnOverEverything`); everything else stays in
`UiDrawList.TheScreen`. A tooltip's quad is therefore over the lines of the chart it opened on, not only
over its quads, and the note's text stays over its own quad because equal keys keep the order they were
given in.

### Decision: how a note is drawn over a chart's lines (T12, 2026-12-24)
**Options:** (a) a sort key on every entry, handed to the renderer, which already takes one on
`DrawRectangle`, `DrawLine` and `DrawSprite` and "draws the sprites from the lowest `Sprite.SortKey` to the
highest, equal keys in the order they were given, however it batches them" (src/Economicon.Render/IRenderer.cs:172,
192, 197). The drawer stays three straight loops and a mod's own kind that draws over everything is covered
without knowing any of this. Costs a field on three public records and the sites that build them.
(b) The list records where the over-everything layer begins in each of its three buffers and the drawer walks
each kind twice. No change to the records, but the drawer grows two passes per kind and the design assumes
there is exactly one such layer forever. (c) Reorder the drawer's three loops: impossible - a chart's lines
must be over the plot's own quad and under the note's, so no fixed order of the three kinds is right.
**Sources:** `src/Economicon.Render/IRenderer.cs` lines 165-200 (the sort key on each draw call and what the
renderer promises about order), read this session; the measurement below.
**Chosen:** (a). It puts the ordering on the entry, where the clip and the texture already are, leaves the
drawer as readable as it was, and is what the renderer's own API is shaped for. Allocation is unchanged
(the key is an `int` in an existing buffer) and the fast gate's time did not move.

**Evidence.** `scripts/check.ps1`: GREEN in 159.3s (build 37.4s, fast tests 116.3s, guard scan 5.6s; the 3s
fast-test limit was not judged, other programs used 37% of this PC). An earlier run of the same gate was RED
on `SampleSceneRecolour_HeldAtAnySpeed_MarksOneFrameAndRecoloursFromTheTargetTick(20)`, a simulation driver
timeout under load with nothing of this task in its path; it passed on its own and in the next whole gate.
New tests: `ChartTooltipTests.WriteDrawList_TheNoteOpenOverTheChart_SortsItAndItsTextOverTheChartsSeries`,
`BarChartTooltipTests.WriteDrawList_TheNoteOpenOverTheChart_SortsItAndItsTextOverTheChartsBars`, and the
pixel proof in `WrittenChartPictureTests.Draw_ALineChartThePointerRestsOn_WritesItsPictureWithTheNoteOpen`:
a fourth series laid flat at 400, above every generated reading, so its line runs along the top of the plot,
which is where the note opens (its box is 0, 0, 237 by 55). The test counts that series' own colour inside
the note's box and finds none, and counts it in the same rows right of the note and finds some, so the line
really does cross the band. **Reverted, it fails:** with the tree's one call commented out the same test
counted 167 pixels of the series inside the note's box.

The order tests the change could have broken stayed green: `UiDrawerTests`
(`Draw_AListOfQuadsAndAGlyphRun_DrawsTheQuadsInOrderAndTheGlyphsOverThem`,
`Draw_ManyQuadsAndGlyphRunsUnderOneClip_IsOneBatchPerTexture`), and the hover allocation tests
(`ChartTooltipTests.ReportPointer_ThePointerRestingOnTheSameReading_AllocatesNothing`,
`BarChartTooltipTests.ReportPointer_ThePointerRestingOnTheSameBar_AllocatesNothing`,
`TabsAndTooltipAllocationTests`) are unchanged and green: a sort key is an int in a buffer the frame already
holds.

**What I looked at.** `work/m5-charts/pictures/line-chart-tooltip.png`, rewritten by the test as the
acceptance asks: the flat line now runs across the top of the plot and stops at the note's right edge, with
the note's four readings over it. Before this change the line ran through the note.

**Notes for review this task added.** One file: `src/Economicon.UI/PublicAPI.Unshipped.txt` - the `SortKey`
on the three draw entries and the two layer constants, which is the change itself. The twenty-odd test lines
that build a `DrawQuad`, `DrawPolyline` or `DrawGlyphRun` by hand gained `UiDrawList.TheScreen`; none of
their expectations changed. `BarChartTooltipTests` names the bar colour it already used as `Ink` so the new
test can find the bars by it.

**Follow-ups noticed (not tasks).**
- The layer is reset by `StartFrame` and set once per frame by the tree, so a caller that writes a tree into
  one list twice without starting a frame between would put the second screen in the top layer. Nothing does
  this: `ThrowIfNoFrameHasStarted` and the frame loop both run a `StartFrame` first.
- Only two layers exist. A screen that wanted a note over a note (a menu over an open tooltip) would need a
  third, which is one more constant and one more call, not a new mechanism.

## Orchestrator note (2026-12-23): round 2
`origin/main` (e08d8f28, wording of the workflow only) is merged in. This is round 2: it confirms T11 and T12, each with
a test that fails when its fix is reverted, and sweeps nothing new. T10 stays open as goal.md allows. Write the summary,
push and stop; **do not wait for an online run**.

## Adversary round 2 (2026-12-24, commit 4adee88d)
**Verdict: SHIP.** Round 2 confirmed round 1's two fixes and swept nothing new, as the workflow asks. Its own
`scripts/check.ps1` in a clean detached worktree was GREEN in 409.2s (build 77.9s, fast tests 212.8s, guard
scan 113.9s; the 3s fast-test limit was not judged, other programs held 51% of this PC). The only notes for
review were the three `PublicAPI.Unshipped.txt` files, each with its reason already in this file. Nothing of
`.claude/`, `scripts/`, `CLAUDE.md`, `docs/agents/`, licensing or `quality/` is in the diff against
`origin/main`, and the branch's own code range holds no suppression, skipped or removed test, or loosened
budget.

**T11 (a mod can draw a line) - confirmed.** `AddPolyline`, `RoomForPolylines` and `RoomForLinePoints` are
public at `src/Economicon.UI/UiDrawList.cs:171,177,247` and declared in the public API file, and
`testmods/TestMod.Presentation/WarmthSparkType.cs` is a registered kind of the mod's own that really draws a
quad and a line through them. **Reverted** to `internal`, the build fails with exactly round 1's probe: five
`CS1061` errors on those three members in the mod assembly, which also proves the mod has no internals access
and is using the public API alone. Restored, the mod's 41 tests pass, 11 of them the spark's.

**T12 (a note is drawn over the lines) - confirmed.** The review followed the sort key past the drawer into
the renderer: `Renderer.DrawLine` goes through `SpriteQueue.AddLine`, which writes the key into the same array
rectangles and glyph sprites use (`src/Economicon.Render/SpriteQueue.Lines.cs:64`), and `SpriteOrder` sorts
that array stably, so lines really are ordered with quads and text. Clips are cut into each sprite at
submission, so sorting afterwards cannot part an entry from its clip. **Reverted** (the tree's one call
commented out) the picture test and both unit guards go red; it also mutated only the drawer's
`quad.SortKey` pass-through and the picture test still caught it, so the plumbing is guarded end to end, not
just the list's bookkeeping. The order tests, every draw-list test whose expectations the sort-key argument
touched, and all the allocation tests are green.

**Its notes (non-blocking, nothing to do).** `work/m5-charts/pictures/line-chart-tooltip.png` regenerates
byte-identical. `src/Economicon.Cli/TypingLoad.cs` gaining `UiScene.NoLines` is the merge fixup for the new
line-buffer argument. `UiDrawList.DrawOverTheWholeFrame()` staying internal and sticking for the frame is the
follow-up T12 already logged; it re-confirmed every caller starts a frame first.

**Its risks, recorded.** It did not run the slow tiers or the presentation suite (the local full gate below
and CI on the pull request cover those; T10 stays held). Interleaving the two layers can split a sprite batch
where a note overlaps lines, which no batch budget in the repo asserts against and which is T10's measurement
to take. Its fast-test time limit was unjudged under load.

### The full gate at finish
`pwsh -NoProfile -File scripts/check.ps1 -Full` at 4adee88d, first run: **RED in 1,352.7s** on one test,
`PublicApiGateTests.Check_AfterEveryPublicApiChangeIsReverted_IsGreen`, whose nested gate failed on
`ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole`
(`EndOfStreamException` reading past the end of the socket). Nothing of this goal is in that path: it is the
control API's socket test, and the run had the adversary's own full gate building beside it, so two gates were
on the PC at once. That is the flake already logged at progress.md:596 of this goal, and in
`work/m5-data-binding/progress.md:1107` under the same two-gates-at-once condition and in
`work/m5-keyboard-text-entry/progress.md:1213`. It passed three times out of three on its own afterwards
(890, 781, 779 ms). The gate was then run again on the quieter PC; its result is the summary's "after" number.
Re-run on the quiet PC at 304b5763: `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 633.2s**
(build 59.0s, tests (all) 567.5s, guard scan 6.7s), with only the three `PublicAPI.Unshipped.txt` notes for
review. That is the summary's "after" number, against 1,106 s before any chart code: the goal's own tests,
including the slow full-size counting run, cost the gate nothing measurable - the first number was taken on a
busy PC with a nested gate failing inside it, and this one on a quiet one.

**The game repo unchanged** (*Done when* item 8's other half, which no task owned): `scripts/check.ps1 -Full`
in `../tradegame-game` with `EngineRoot=C:/Users/Trenton/source/repos/economicon--m5-charts/`: `[ok] build
20.7s`, `[ok] tests (all) 17.4s`, `[ok] guard scan 1.0s`, **GREEN in 39.5s**, exit 0, that repo's
`git status --porcelain` empty before and after, and `dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot`
with the same variable answering this worktree's path, so it really built against this branch. It matters even
though that repo references only `Economicon.Core`: it imports `quality/Economicon.props`, which wires the
analyzers into every project it builds.

## 2026-12-25 - T10: measured on the quiet PC, still open

Taken 2026-12-25, 03:15 to 03:32, on the owner's PC (Ryzen 9 9950X3D, Direct3D 12) in Release at `86876e76`, on processors 16 to 31,
with the owner away for 13 hours, every agent paused and the processor 0 to 1% busy before the first pass.

`presentation:chart-load`: median 3.166, 3.165, 3.164 ms against 1 ms; 99th 3.32, 3.25, 3.27 against 6.9; maximum 4.19, 3.77, 3.75 against 13.9; 0 bytes. **The median misses, so the task stays open and no baseline is recorded.**

## 2026-12-25 - chart-load: where the time went, and what changed (branch `goal/speed-scenes`)

**It was bound by the frame thread.** Timed apart on the baseline (`76b5f4a3`, Release, 2560x1440, medians, a
throwaway build): laying out and writing the draw list 2.5 to 2.6 ms, queueing 0.6 to 0.7, ordering, gathering and
submitting 0.75 to 0.9, waiting for a frame in flight 0. Draining after every frame, the GPU took 0.27 ms from the
submission. So the pixels a line covers were left alone, and no picture changed.

| Change | Before | After |
|---|---|---|
| A chart axis works its two ends out once; `PixelOf` did it three times a coordinate, with loops up a power of ten | layout and list 2.64 ms | 0.64 |
| A line is one item to order and gather, not one a segment: 16 instead of 80,496 | queue 0.58, end of frame 0.35 | 0.16, 0.14 |
| The range of the reduced points is taken in locals, its ticks from the ends of the run | 0.20 ms | 0.04 |

Tried and left out, because neither moved the row: stepping the reduction's slot and column instead of dividing
(0.61 to 0.61 ms), and rounding a pixel without `Math.Round` (0.61 to 0.60).

Against the old build in alternation, five pairs on the PC other agents were using, medians in ms: old 3.753,
3.422, 3.325, 3.276, 3.240; new 0.824, 0.823, 0.767, 0.765, 0.757. **3.33 to 0.77 against 1**, 0 bytes. The quiet-PC
number is still to be taken, so T10 stays open.

## 2026-12-25 - Review of the drawing speedups: one fault fixed
An independent review drew the same random frames with the old and the new build: every picture matched but two kinds.
- **A history holding a value that is no number** was refused when its axis was made, and the cheaper range scan drew it as a dip that
  never happened. `ChartSeries.Fill` now refuses it, as `Append` does, and names its tick (three cases, the series left as it was).
- **A line past the frame's segment limit** is left out whole, where the old build kept the segments that fitted. The exception is
  the same, so this stays; `IRenderer.DrawLine` says so and a test holds it.

Follow-ups: when the sprite limit is reached inside a run of glyphs, `GlyphsDrawn` leaves out the part of the run that was drawn; the
picture is right. A run with both an unregistered font and a bad size now names the size.

## 2026-12-26 - T10: measured on the quiet PC, first record stored (branch `goal/quiet-measurements`)
Owner's PC (Ryzen 9 9950X3D, RTX graphics card on Direct3D 12), Release, 2560x1440, the agents paused and the processor
2% busy; `econ bench presentation --only presentation:<scene> --record` five times, then once more against the record.
- `chart-load`: median 0.731 to 0.809 ms (1 allowed), 99th 0.761 to 1.138 (6.9), maximum 1.419 to 2.356 (13.9), 0 bytes, at
  most 5,032 points drawn in a series over 2,516 pixel columns: 2 a column. The 3.16 ms of 2026-12-25 is gone with
  `goal/speed-scenes`.
