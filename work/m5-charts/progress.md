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
