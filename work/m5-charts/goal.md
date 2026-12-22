# Charts: line and bar charts that stay smooth with 100,000 points per line

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; approved by the owner 2026-12-22 (approved the epic's children together, with Claude's recommendations; reviews decisions after the fact)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Line and bar charts
**Summary:** Game screens can show a history as lines and a comparison as bars, with a scale, labels and a small box of exact values under the mouse. Charts keep up while new points arrive all the time.
**You'll get:**
- Line charts with many lines and very long histories
- Bar charts, including values below zero
- Exact values when you point at a chart
- Mods can chart their own numbers

## Why
A trade game is read through prices and stocks over time, and the plots in `m5-inspector-profiler` and the
chart in `m5-sample-screen` both stand on this goal. It is child 8 in the epic's *Breakdown*
(`work/m5-game-ui-tools/goal.md`). The M4 epic left line drawing in the renderer to it.

## Dependencies
**Start after `m5-layout-tree` reaches `main`.** Reduction, axes and lines need nothing more. The tooltip
waits for `m5-widgets`, and binding for `m5-data-binding`.

| Child | What this goal uses |
|-------|---------------------|
| `m4-render-core`, `m4-meshes-materials` | `Renderer`, `RenderPass.Ui`, `SpriteQueue`, `SpriteOrder`, `MeshPipeline` as the model for a second pipeline, `EngineShaders`, `ShaderDescription`, `CompiledShader`, `FrameReport` |
| `m4-text` | `TextLayout` and `TextDrawer` for labels |
| `m5-layout-tree` | the tree with its open kind tag, clip rectangle on the draw list, display scale on `ViewFrame` |
| `m5-widgets` | the widget-type registry, pointer routing, tooltip placement |
| `m5-data-binding` | property lookup by name, list properties, publication versions |

Names from the three `m5` goals are not final while this is written. Read their summaries and
`src/Economicon.UI/PublicAPI.Unshipped.txt` first, and use what merged.

**Missing on `main`, or shaped differently from what the epic assumed. This goal closes each one:**

- **The renderer cannot draw a line.** The sprite shader (`src/Economicon.Render/Shaders/Sprite.vert.hlsl`) draws upright rectangles only. A sloped line needs its own geometry.
- **Clipping does not cover lines.** `m5-layout-tree` clips rectangles and text. A sloped line must be cut to the plot area as well, on all three graphics backends.
- **History cannot travel in a publication.** A publication is a whole copy, so 16 × 100,000 points would be copied every tick. The history has to live on the presentation side.
- **No machine keeps the shader compiler.** Compiled forms (`.dxil`, `.spv`, `.msl`) are committed in `Shaders/Compiled` and the build recompiles only when given a `shadercross` path. `work/m4-gpu-spike/questions.md` (A13) and its `progress.md` (T9) record how to build the tool from pinned commits, under git-ignored `tmp/`.

**Clearing a wait.** Merge `origin/main` into the goal branch first. If the dependency is still absent, mark
the task blocked with "waits on `<child>` reaching main" and go on. It is not an owner question.

## Done when
- [ ] **The renderer draws lines.** Width is in logical units, joined segments leave no gap at any angle, and lines sort with sprites and text in the UI pass. Offscreen picture tests cover flat, upright, steep and shallow lines at scales 1, 1.5 and 2, on all three systems in CI.
- [ ] **Lines stay in their plot.** A test draws lines that leave the plot on every side and finds no changed pixel outside it, also when the chart sits partly outside a scroll area.
- [ ] **Reduction is exact where it matters.** Each series gives at most two points per pixel column, and every column's minimum and maximum survive. A seeded test compares the incremental result with a full pass after every append, over wrap-around, resize, spikes one point wide, and empty, one-point, constant and negative series.
- [ ] **Axes read correctly.** Ticks fall on round values, labels never overlap, and digits are the same in every system language. Cases: a range of zero, a range across zero, very large and very small values.
- [ ] **Bars are correct.** Bars start at zero, go down for negative values, and 200 bars fit a narrow chart without one vanishing.
- [ ] **Charts follow published data and answer the pointer.** A line chart appends one point per new publication and never the same one twice; a bar chart shows a list property. The hover tooltip gives the exact values of the nearest point or bar in the first frame begun after the pointer moved. `TestMod.Presentation` charts a series of its own through public API only.
- [ ] **The frame path allocates nothing.** An allocation test on `chart-load` at reduced size proves 0 bytes per warmed frame while every series grows. Counts give points held, points drawn, segments and draw calls.
- [ ] The full gate is green in `economicon`, and in `tradegame-game` unchanged; CI is green on all three systems. The summary states full-gate time before and after, and lists every held measurement as open.

## Scope
**In:** line drawing in `src/Economicon.Render`; the series store and its reduction; axes and labels; the
line chart and bar chart as registered widget types; the hover tooltip; binding; `chart-load`.

**Out:** pie, scatter, area, stacked and any other chart type; zoom, pan and range selection; two value
axes; logarithmic scales; calendar dates on an axis; animation; smoothed curves; dashed lines; saving a
chart; plots in the dev tools (`m5-inspector-profiler`); charts named in layout files (`m5-layout-files`).

## Decisions already made
- **Two points per pixel column, minimum and maximum.** The epic fixes the limit. Keeping both extremes means a price spike never disappears.
- **The renderer knows lines, not charts.** `Economicon.Render` gets a line primitive. Series, axes and bars are in `Economicon.UI`.
- **Bars are sprites.** They are upright rectangles and need nothing new.
- **Charts are widgets like any other,** registered under IDs such as `engine:line-chart`, with no special case in the tree.
- **A chart is presentation state.** Its history is never saved, hashed or sent to the simulation, so it starts empty after a load unless the game fills it.
- **Values are floats or doubles here,** converted from the simulation's numbers after publication. The tooltip shows the value as published, not the reduced one.
- **No new package.** All of this is our own code (epic *Decisions already made*).

## Approach
Eight tasks:

1. **Series store and reduction,** without a window.
2. **Axis ticks, labels and the value-to-pixel mapping,** without a window.
3. **Line primitive in the renderer,** with clipping, order and picture tests.
4. **Line chart** on the tree: plot area, axes, several series.
5. **Bar chart.**
6. **Hover tooltip and pointer handling.** Waits for `m5-widgets`.
7. **Binding, the mod's chart, `chart-load` at small size, allocation tests** and the gates. Binding waits for `m5-data-binding`.
8. **Held:** timing, baselines and scene registration (see *Performance*).

**Where history lives.** The recommendation taken: a chart series owns a fixed ring on the presentation side.
When a publication with a new version arrives, the value of its bound property is appended. Publications the
frame thread skipped leave no point, so at high speed the chart samples ticks instead of recording each one.
Store the tick with each point, so spacing on the axis stays true. A game that needs every tick, or a history
from before the screen opened, can fill the ring in one call. Log this as an "Owner review:" assumption.

**Reduction.** Appending one point moves the whole window, so a full pass per frame reads 1.6 million points.
Compare at least two incremental forms: fixed buckets of whole points that keep their boundaries while the
window slides, and a pyramid of minimum and maximum. Buckets tied to points, not to the window's edge, also
stop the line from shimmering as it scrolls. Record the choice with counts of points read per frame.

**Lines.** Compare three forms: an instanced segment shader, thin meshes through the existing mesh pipeline,
and one upright rectangle per pixel column joining its minimum and maximum. The last needs no shader and suits
dense series, but sparse series and slopes look stepped. If a shader is needed, compile all three forms with
the pinned tool, commit them unedited (Metal files end in a blank line, which must stay), and let the existing
shader checks compare them. Clip by cutting segments on the CPU, or by a scissor per batch: choose by draw-call
count and record it.

**Considered and not taken:** drawing every point (1.6 million segments a frame); publishing history (copies
it each tick); a charting package.

## Performance
Budget from the epic, on the owner's PC in Release at 2560×1440. It may not be loosened.

| Scene | Load | Budget |
|-------|------|--------|
| `chart-load` | 16 line series of 100,000 points, one point appended to each every frame, plus a bar chart of 200 bars | median ≤ 1 ms, p99 ≤ 6.9 ms, max ≤ 13.9 ms; 0 bytes per frame; at most 2 points drawn per series per pixel column (a count) |

**Measured now:** allocation tests, the point, segment and draw-call counts at full series size where no
timing is taken, and a small-size functional run of the scene in the test suite.

**Held until the owner lifts the pause on heavy performance work:** every timing on his PC, every baseline,
and adding `chart-load` to the `presentation` suite of `econ bench` (which also waits on `m4-frame-bench`,
held for the same reason). These are the last task or tasks and stay blocked with that reason. No agent runs
them early, and none is ever counted as passed.

**Merging without them.** When everything else is done this goal can finish and merge. The summary then
lists each held measurement as an open follow-up with its command and budget. That is a deferral, not a pass.

Memory is a count to state in the summary: bytes per series of 100,000 points, with its reduction data. JSON
output includes points held, points read, points drawn, segments, and draw calls in the UI pass.

## Moddability
A C# mod builds a chart, adds series bound to its own view model, and draws lines in its own widget type,
all through public API. `TestMod.Presentation` proves it with a published value of its own. Colours, line
width and spacing are parameters with neutral defaults, never written into draw code, so a theme can set
them. Data mods reach charts when `m5-layout-files` names widgets in files.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the line form and joins; clipping method; reduction
structure; ring size default; tick placement; label format and thinning; tooltip layout and which point counts
as nearest; how a gap in a series is marked; whether the value range follows the visible points; neutral
colours for series.

**Owner decides (park in questions.md):** loosening the budget; a new package; a departure from the design
document. For any other significant trade-off take the recommended choice, log it in questions.md as
`A<n> (<task>, <date>): Owner review: ...`, and carry on.

## Owner files this goal may change
None. Declared public API files, project wiring, tests and settings are agent changes with a recorded reason.

**Areas this goal owns:** the line primitive in `src/Economicon.Render` and its shaders; new chart, series and
axis files in `src/Economicon.UI`; `chart-load`.

**Shared at the same time:**
- `m5-widgets` owns the registry, pointer routing and tooltip. Use them after it merges; do not edit its files or write a second tooltip.
- `m5-themes-text` gives widgets their styles. Chart colours stay plain parameters; whichever of the two goals merges second adds the chart style entry.
- `m5-data-binding` owns property lookup. Use it; do not write a second one.
- `m5-keyboard-text-entry` does not touch charts. A chart takes no keyboard focus here.
- Any other goal that changes `Renderer`, `SpriteQueue` or `FrameReport`: keep line code in new files and touch those with small edits.
- Keep both sides of `PublicAPI.Unshipped.txt` conflicts. Put the mod's part in its own file in `testmods/TestMod.Presentation`.

## Risks and unknowns
- **Lines differ slightly between backends.** Use the tolerance the existing picture tests use, and test positions through draw data as well as pixels.
- **Shader tool.** Building it takes time and network access. If it cannot be built, take the form that needs no shader, record the visible difference, and log it as "Owner review:".
- **Changing range.** A new maximum rescales the value axis and re-lays out labels. Check the allocation test with a series that keeps setting new maxima.
- **Batches.** Lines, bars and labels interleaved by order can break batching. Draw a chart in layers: grid, bars or lines, then labels.
- **Pixel columns at a fractional scale.** Reduce in physical pixels, not logical units, or the count limit fails at scale 1.5.

## How the owner will check it
- `pwsh scripts/check.ps1 -Full` is green.
- The summary links test pictures of a line chart and a bar chart with generated values, one of them with the tooltip open.
- After the pause is lifted: `econ bench` shows `chart-load` inside the budget above.
