# Layout tree: nested rows and columns at any screen size, with the table drawn for real

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; approved by the owner 2026-12-22 (approved the epic's children together, with Claude's recommendations; reviews decisions after the fact)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Screens that fit any monitor
**Summary:** Game screens can be built from nested rows and columns that keep their shape on small and large monitors, at a text size the player picks. The big table from the last step moves into it and is drawn with real letters for the first time.
**You'll get:**
- One screen layout that holds at 1080p, 1440p and 4K
- A player setting that makes everything larger or smaller
- Areas that scroll, and big tables drawn on screen with real text
- Mods can put their own tables in their own layouts

## Why
`m5-table-spike` proved the table on the CPU with a tree that can hold one kind of widget and nothing
nested. Every later child (widgets, themes, charts, keyboard, layout files) needs a general tree: nested
rows and columns, logical units, scrolling, hit testing, and a path to the GPU. This is child 2 of the epic
(`work/m5-game-ui-tools/goal.md`, *Breakdown*), and it implements the layout part of design section 10
("Game UI").

## Dependencies
**Start after `m5-table-spike` reaches `main`.** Everything else this goal builds on is there already.

| Child | What this goal uses |
|-------|---------------------|
| `m5-table-spike` | `WidgetTree`, `TableWidget`, `RowSource`, `UiDrawList`, `DrawQuad`, `DrawGlyphRun`, `LaidOutRect` in `src/Economicon.UI`; the `engine:table-load` scenario |
| `m4-render-core` | `IRenderer`, `RenderPass.Ui`, `Sprite`, `OrthographicCamera.OverPixels`, `PassReport` |
| `m4-text` | `FontLibrary`, `GlyphSupply`, `TextLayout`, `TextDrawer` |
| `m4-platform-input` | `InputState`, `InjectedInput`, `Window.DisplayScale` |
| `m4-game-host` | `GameHost`, `ViewFrame`, `OpenView` |

Read "What `m5-layout-tree` keeps or replaces" in `work/m5-table-spike/progress.md` before planning. It is
the measured handover, and this goal follows it.

**Missing on `main`, or shaped differently from what the epic assumed. This goal closes each one:**

- **The renderer cannot clip.** There is no scissor or clip rectangle anywhere in `src/`. Scroll containers
  need one.
- **The renderer has no solid-rectangle call.** `testmods/TestMod.Presentation/FloorView.cs` draws one as a
  sprite over a white texel. The UI pass does the same.
- **The display scale does not reach a view.** Only `Economicon.Platform.Window.DisplayScale` has it, and
  `GameHost` keeps its window private. `ViewFrame` needs the scale and the target's pixel size.
- **Mouse positions are in window units, not pixels** (`m4-platform-input`, summary). Hit testing converts.
- **No display scale other than 1 has ever been exercised** (same summary).
- **`m4-frame-bench` is not finished.** It is held with the rest of the heavy performance work. The
  `presentation` suite already exists (`src/Economicon.Cli/PresentationSuite*.cs`); only the held tasks
  below wait on that child.

**Clearing a wait.** Merge `origin/main` into the goal branch first. If the dependency is still absent, mark
the task blocked with "waits on `<child>` reaching main" and go on. It is not an owner question.

## Done when
- [ ] **Nested layout is right.** Tests lay out trees of rows and columns with fixed sizes, padding, gaps, grow, shrink, alignment on both axes, minimum and maximum sizes, and compare every rectangle with hand-computed values. The cases include an empty container, content larger than its container, minimum above maximum (an error naming the widget), and nesting 1,000 levels deep without a stack overflow.
- [ ] **Three resolutions agree.** One nested screen holding a table is laid out at 1920×1080 scale 1, 2560×1440 scale 4/3 and 3840×2160 scale 2. Tests prove the same widgets, the same visible rows, and every edge equal to logical × scale within one pixel, with no gap or overlap between neighbours that touch in logical units. At a player multiplier of 1.25, sizes are 1.25 times larger and the layout reflows inside the same window.
- [ ] **Only what changed is laid out again.** Counters prove 0 widgets re-laid out when nothing changed. After one text change they cover at most that widget, its ancestors and the siblings it moves. A change that leaves the measured size alone stops at the widget. A scale change makes all built layout and cell text stale exactly once.
- [ ] **Scrolling, clipping and hit testing agree.** Tests scroll a container by offset and by injected wheel input; content outside the clip is neither drawn nor hit; nested clips intersect; the topmost widget under a point is returned at scales 1, 4/3 and 2; a point on a shared edge belongs to exactly one widget.
- [ ] **The table lives in the tree and is drawn.** Every `m5-table-spike` behaviour test holds with the table nested in a container. A picture test on the software device finds the expected cell backgrounds and glyphs, nothing outside the clip, and UI over scene content.
- [ ] **The frame path allocates nothing.** Allocation tests prove 0 bytes per warmed frame for `layout-load` and drawn `table-load` at reduced size, including frames that scroll, sort and change one text. Functional runs prove the counts in *Performance*.
- [ ] **A mod lays out its own table.** `TestMod.Presentation` shows a table over its own rows inside a container of its own, through public API only, and a test checks its rectangles and its picture.
- [ ] The full gate is green in `economicon`, and in `tradegame-game` unchanged; CI is green on all three systems. The summary states full-gate time before and after, and lists every held measurement as open.

## Scope
**In:** the general widget tree; layout containers; logical units and scale; cached layout with change
propagation; clip rectangles in the draw list and the renderer; scroll containers; hit testing; moving the
table onto the tree; drawing the UI draw list through `RenderPass.Ui`; display scale and target size on
`ViewFrame`; the `layout-load` and drawn `table-load` scenes.

**Out:** buttons and every other interactive widget, hover, press and click routing, row selection and
header clicks (`m5-widgets`); styles and text by ID (`m5-themes-text`); lines (`m5-charts`); focus
(`m5-keyboard-text-entry`); layout files, the UI tree as JSON, developer tools and live reload (later
children). Also out: wrapping rows, grids, absolute positioning, scroll bars that are dragged, smooth or
inertial scrolling, animation, rows of different heights, column resizing.

## Decisions already made
- **Keep the flat storage.** One array of structs with child spans, widgets addressed by `int`, `RectangleOf`, and build-then-lay-out. The spike measured it at 0 bytes per rebuild against 54,032 for nodes.
- **Replace the single-kind parts.** `AddTable` and the `Table` field give way to a kind tag plus a per-kind payload index. No API has shipped, so nothing old is kept.
- **Never one recursive call per widget.** Descend with an explicit stack. The spike measured recursion about three times slower, and depth must not overflow the stack.
- **Keep per-row change counts, the fixed-stride text ring and all sorting** as the spike left them. When a widget starts showing another item, compare its change count at that moment so stale text is never drawn.
- **Scale is display scale × player multiplier.** Layout is computed in logical units and turned into pixels once, at the end. The display scale comes from the host and the multiplier from the game.
- **Layout and hit testing need no window and no GPU.** They run in `Economicon.UI.Tests` with a test font.
- **Presentation rules hold.** `Economicon.UI` carries no simulation tier, holds no mutable static state, and is referenced by no headless or simulation assembly. Floats are allowed here.
- **Scroll offset is presentation state.** It is never saved or hashed.
- **Engine numbers are passed in.** Row height and wheel step come from the caller until themes supply them.
- **No new package.**

## Approach
Six to eight tasks, in this order:

1. **Tree and layout in logical units:** storage, containers, measure and arrange, against hand-computed rectangles. Decide the change-propagation scheme here, comparing at least two options by counted work.
2. **Scale and rounding,** with the three-resolution test. Round shared edges, not widths, so neighbours never gap or overlap; apply the same rule to table columns and record the choice.
3. **Cached layout and invalidation,** including "everything built is stale" on a scale change. `CellText` is fixed to one pixel size today, so it needs this.
4. **Clip, scroll containers and hit testing** on the CPU. The draw list gains the clip rectangle and the texture each entry needs.
5. **Table onto the tree,** with the spike's tests carried over.
6. **UI pass drawn:** a renderer clip, solid quads and glyph runs in painter's order, batched. Put the display scale and target size on `ViewFrame`.
7. **Scenes at small size, allocation tests, the mod's table,** and the gates.
8. **Held:** timing on the owner's PC, baselines, and scene registration (see *Performance*).

**Clipping in the renderer.** Either a scissor rectangle per batch or cutting sprites on the CPU satisfies
the tests: sprites are axis-aligned, so cutting position and `TexelRect` is exact and does not split batches.
Compare draw calls in a many-clip scene and record the choice. A scissor must reset between passes. Lines
from `m5-charts` will need the same clip, so expose it as a rectangle on the draw list, not as a detail of
glyph drawing.

**Considered and not taken:** an existing layout library (a new package, and a native one for the usual
choice); recomputing the whole tree each frame (5,000 widgets at 0.3 ms leaves no room for text).

## Performance
Budgets from the epic, on the owner's PC in Release at 2560×1440. None may be loosened.

| Scene | Load | Budget |
|-------|------|--------|
| `layout-load` | 5,000 widgets in nested rows and columns, one widget's text changing every frame; then a scale change | layout plus draw list median ≤ 0.3 ms; widgets re-laid out ≤ the changed widget, its ancestors and the siblings they move, 0 when nothing changed; no frame over 13.9 ms for the full re-layout |
| drawn `table-load` | one table of 10,000 rows × 8 columns, 1,000 rows changing each frame, one row scrolled per frame, re-sorted by a changing column once per second, real glyphs, at least 10,000 frames | median ≤ 2 ms, p99 ≤ 6.9 ms, max ≤ 13.9 ms; rows laid out and drawn ≤ visible rows + 2 |
| `engine:table-load` | the spike's CPU scenario, table now in the general tree | the tightened CPU budget it carries on `main` |

All of them: 0 managed bytes per frame after warm-up.

**Measured now:** allocation tests, every count above, and small-size functional runs of both scenes in the
test suite.

**Held until the owner lifts the pause on heavy performance work:** every timing on his PC, every baseline,
and adding scenes to the `presentation` suite of `econ bench` (which also waits on `m4-frame-bench`). These
are the last task or tasks and stay blocked with that reason. No agent runs them early, and none is ever
counted as passed.

**Merging without them.** When everything else is done this goal can finish and merge. The summary then
lists each held measurement as an open follow-up with its command and budget. That is a deferral, not a pass.

JSON output of both scenes includes widgets laid out, rows laid out and drawn, glyph runs rebuilt, and draw
calls in the UI pass.

## Moddability
A mod's presentation assembly builds containers and tables over its own `RowSource` with the same public
types the engine uses. Nothing may be `internal` that the mod's table needs. `TestMod.Presentation` proves
it. The kind tag must leave room for a kind registered by `NamespacedId`, which `m5-widgets` adds; do not
close it into a fixed enum. Write access to `UiDrawList` stays internal here: `m5-widgets` opens it with the
widget-type registry. Layout defined in pack files comes with a later child.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the measure and arrange algorithm; names and shapes of
layout properties; the change-propagation scheme; rounding rule; clip mechanism; draw-list entry layout and
batching; scroll clamping when content shrinks; whether the player multiplier is limited and to what range
(log the range as an "Owner review:" assumption).

**Owner decides (park in questions.md):** loosening any budget; a new package; a departure from the design
document. For any other significant trade-off take the recommended choice, log it in questions.md as
`A<n> (<task>, <date>): Owner review: ...`, and carry on.

## Owner files this goal may change
None. Declared public API files, project wiring, tests and settings are agent changes with a recorded reason.

**Areas this goal owns:** `WidgetTree`, layout, scrolling, hit testing and `UiDrawList` in
`src/Economicon.UI`; clipping in `src/Economicon.Render`; scale and size on `ViewFrame` in
`src/Economicon.Host`; the `layout-load` and drawn `table-load` scenes.

**Shared at the same time:** `m5-data-binding` may run in parallel. It starts in `src/Economicon.Analyzers`,
then touches `src/Economicon.Host` for events, `src/Economicon.UI` for row sources, and
`testmods/TestMod.Presentation`. Expect text conflicts in `PublicAPI.Unshipped.txt` files; keep both sides.
The four later children wait for this one.

## Risks and unknowns
- **Rounding at 4/3.** Cumulative rounding can drop a visible row or open a one-pixel gap. Task 2 settles it before anything is drawn.
- **Re-layout spreads.** One text change can move many siblings in a deep tree. The counters come with the first cached layout so the spread shows early.
- **Clips break batches.** Many small scroll areas could turn into many draw calls. Count draw calls before choosing the mechanism.
- **Compiled shaders.** If the clip needs a shader change, the compiled blobs under `src/Economicon.Render/Shaders/Compiled` must be regenerated and committed. CPU cutting avoids that.
- **Glyph page refills.** After an atlas refill a page is missing for the frames its upload takes. Table text must return without being rebuilt, and a picture test covers it.
- **Real monitors.** A display scale other than 1 is only simulated in tests. Checking a scaled monitor by eye is a follow-up.

## How the owner will check it
- `pwsh scripts/check.ps1 -Full` is green.
- The summary links pictures of the same test screen at the three resolutions, made from numbered rows and neutral colours.
- After the pause is lifted: `econ bench` shows `layout-load` and drawn `table-load` inside the budgets above.
