# Screens that fit any monitor

## For the owner
**What changed for you:**
- Screens of nested rows and columns fit any monitor
- A player setting makes everything larger or smaller
- Big tables are drawn with real letters, in areas that scroll
**Before you merge:**
- Look at the three pictures of one screen, one per monitor size

## Details

**T10 is done (2026-12-25): measured on the quiet PC, inside every budget; the numbers are the last entry of progress.md. What this
summary says below about T10 being open is from before that.**

### What was built

Game screens are now a general widget tree. A widget carries a kind named by a namespaced id and a payload
index, so rows, columns, scroll containers and tables are all added through one path and a mod can register a
kind of its own. Containers lay their children out along one axis with per-side padding, a gap, fixed sizes,
grow and shrink weights, minimum and maximum sizes on both axes and alignment on both axes; the whole descent
runs off an explicit stack over the flat widget array, so 1,000 levels of nesting lay out without a stack
overflow and nothing allocates.

Layout runs in whole logical units and becomes pixels once, at the end, through `UiScale` — an exact
numerator/denominator ratio of display scale times the player multiplier, converted in `long` whole numbers so
every machine agrees. Shared edges are rounded, not widths, so neighbours never gap or overlap at 4/3; table
column and row edges follow the same rule. One nested screen holding a table is proven identical in logical
units and correct in pixels at 1920×1080 scale 1, 2560×1440 scale 4/3 and 3840×2160 scale 2, and at a player
multiplier of 1.25 inside an unchanged window.

The layout is cached: a widget marks itself and its ancestors dirty, and a layout of an unchanged tree reports
0 widgets re-laid out. A text change reaches at most the widget, its ancestors and the siblings it moves; a
change that leaves the measured size alone stops at the widget; a scale change sweeps all built layout and all
built cell text stale exactly once. A widget whose clip changed is re-laid out even when its own box is
identical (T11), so a taller window shows more rows at the same scale.

Every draw-list entry carries the clip rectangle and the texture it needs. Scroll containers clip and offset
their content, by a set offset and by injected wheel input, nested clips intersect, and content outside a clip
is neither written to the draw list nor hit. Hit testing answers the topmost widget under a pixel at scales 1,
4/3 and 2, walking the tree in paint order and taking the last match, so content a container lets overflow is
found where it is drawn; a point on a shared edge belongs to exactly one widget.

The table is an ordinary widget laid out in the box its container gives it, with every `m5-table-spike`
behaviour carried over, and it lays out and draws at most the visible rows + 2 under a narrower, shorter clip.
The renderer gained a clip rectangle and a solid-rectangle call (sprites are cut on the CPU, so no shader blob
was regenerated), and a frame's `UiDrawList` is drawn through `RenderPass.Ui` in painter's order, batched, over
the scene. `ViewFrame` now carries the display scale and the target's pixel size.

Two scenes run at reduced size in the test suite — `layout-load` (5,000 widgets, one text change a frame, then
a scale change) and a drawn `table-load` with real glyphs — and allocation tests prove 0 managed bytes per
warmed frame, including the frames that scroll, sort, change one text and follow a scale change. Both report
their counters as JSON. `TestMod.Presentation` builds its own container holding a table over its own rows
through public API only, with hand-computed rectangles and a picture test.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1
dotnet test tests/Economicon.UI.Tests --filter "FullyQualifiedName~ScaledLayoutTests"
dotnet test tests/Economicon.UI.Rendering.Tests --filter "FullyQualifiedName~ScaledScreenPictureTests"
dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~LayoutLoadTests|FullyQualifiedName~DrawnTableLoadTests"
```

The three pictures are committed in the goal folder and are rewritten byte-identically by
`ScaledScreenPictureTests`:

- [1920×1080, scale 1](pictures/screen-1920x1080.png)
- [2560×1440, scale 4/3](pictures/screen-2560x1440.png)
- [3840×2160, scale 2](pictures/screen-3840x2160.png)

### Review

**Adversary round 1** (commit `398ee31d`): four real findings — the layout cache ignored a changed clip, there
were no pictures for the owner to look at, hit testing missed content drawn outside its box, and painter's
order in hit testing was unprotected. They became T11–T14.

**Adversary round 2** (commit `aac0f1a8`): **SHIP.** Each of the four fixes was confirmed by reverting it and
watching a named test fail, then restoring it. No disagreements were recorded: every finding of both rounds
was either fixed or carried here as a follow-up.

T15 came after round 2, from CI rather than from the review: two upload-counting tests raced on a loaded Linux
runner. Its own reverting proof is in progress.md — with a 50 ms-per-chunk staging delay that mimics a loaded
runner, the three CI failures reproduce exactly with the fix reverted and all three pass with it in place.

### Assumptions the owner can reverse

- **A1 (T3) Owner review: the player's interface-size multiplier is limited to 50–300 %**, enforced and tested
  at both ends; outside it a clear error names the value.
- **A2 (T5): scroll containers scroll up and down only**, not sideways; a scrolling row is one kind away.
- **A3 (T5): wheel scrolling is proven in two halves** — the platform's injected input in the platform suite,
  the container's response to a wheel step in the UI suite — rather than in one test that needs a window.
- **A4 (T5) Owner review: the stored `engine:table-load` baseline predates clipping and now reads 32 % high**
  on its median. The scenario is inside its budget and allocates nothing; re-recording a baseline is yours, and
  it is listed as an open measurement under T10.
- **A5 (T7): the caller tells the drawer which font the interface's text is in**, rather than the drawer
  looking one up; themes will supply it later.
- **A6 (T7): the glyph-refill picture test empties the glyph store outright** instead of overflowing it, which
  is the same state for the test and far cheaper.
- **A7 (T7) Owner review: the display scale belongs to the host, not to the offscreen target.** An offscreen
  target has no display of its own, so the host passes the scale in.

### Decisions recorded (progress.md)

- **T1 — what a widget holds so one change re-lays out only what it must:** a dirty flag per widget propagated
  to its ancestors, over a per-widget version number compared on descent; 53 times cheaper a frame on this
  goal's own tree shape (0.1 µs against 5.3 µs), measured in that session.
- **T3 — what is rounded when a logical edge falls between pixels:** round each absolute shared edge once and
  take every size as the difference of two rounded edges, over rounding widths or a running sum; the same rule
  covers table columns.
- **T3 — the scale is an exact ratio, not a float:** SDL's `float` cannot hold 4/3, so `UiScale` keeps
  numerator and denominator and converts in `long` whole numbers.
- **T4 — how far up a leaf's change reaches:** confirmed against T1's predicted counts on the real tree.
- **T5 — how a draw-list entry carries its clip and its texture:** indices into two published spans, one entry
  per distinct clip and texture a frame uses.
- **T5 — where a clip is enforced on the CPU:** the draw list drops what the clip does not reach (~1,800 ns on
  a 1,020-entry frame).
- **T5 — how a widget's clip is found:** walk the parents; trees are shallow and nothing can go stale.
- **T5 — what hit testing compares:** pixels against pixel rectangles, converting the mouse position once.
- **T6 — how a clip bounds what a table lays out:** the table intersects its area with its clip and generates
  only the rows inside it (5 rows and 15 quads where the unbounded version laid out 50 and wrote 150).
- **T7 — scissor rectangle per batch or sprites cut on the CPU:** cut on the CPU, which keeps the clip out of
  the shaders, regenerates no compiled blob and splits no batch.
- **T11 — how a changed clip is noticed:** keep the clip each widget was laid out at and compare `box ∩ clip`,
  so a mod's own kind gets it without declaring anything.
- **T13 — does hit testing follow what is drawn, or does layout refuse overflow:** follow what is drawn; a hit
  test is now one pass over the unclipped widgets (45 µs at 1,000 widgets, 0 bytes, once per input event).

### Notes for review (not failures), with their reasons

- Three `AddTable_*` tests renamed to `Add_*` — T1 replaced `AddTable` with one kind-taking `Add`; nothing they
  asserted was dropped.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed — the tree's new public surface across T1–T6 (kinds,
  `WidgetLayout`, `UiScale`, the counters, clips, scroll, hit testing, `UiDrawer`).
- `src/Economicon.Host/PublicAPI.Unshipped.txt` changed — `ViewFrame.DisplayScale` and `SizeInPixels`, which
  T7's fourth criterion asks for by name.
- `src/Economicon.Render/PublicAPI.Unshipped.txt` changed — the renderer's clip rectangle and
  solid-rectangle call.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed — the mod's own public screen (T9), and
  `FloorView.Open` no longer takes a texture because the view fills rectangles now.
- `ContainerLayoutTests` and `TableDrawListTests` expectations changed — T2 changed what a zero size means
  along a container's axis and T5 added the clip and texture each draw entry carries. No test was removed,
  skipped or loosened.

### Still open

- **T10 is held** (`passes: false`): registering both scenes in the `presentation` bench suite and measuring
  them on the owner's quiet PC. It waits on the PC being free and on `m4-frame-bench` reaching main. Every
  timing budget in goal.md's *Performance* is therefore an open measurement, as is A4's stale baseline and
  `layout-load`'s own 0.3 ms median.
- No question is parked: Q1 (merging the table spike first) was answered and is closed.

### Follow-ups (not tasks; nothing in the goal's own use reaches them)

- A screen cannot be read as a widget tree from the CLI — no `econ inspect` screen verb — so counters and
  rectangles are visible only through a bench scenario's JSON or the pictures.
- `WidgetTree` has no public `Remove` or `Clear`; the goal that puts a screen in `GameHost` will need them.
- `WriteDrawList` walks the table widgets in registration order rather than descending the tree; one table
  today, and T7's painter's order is where sibling draw order gets tested when rows and columns get
  backgrounds.
- `PayloadForTable` or `ReadItsFont` called twice over one table quietly makes a second table widget.
- `_layoutStamp` is bumped unchecked, so after 2^32 layouts `WasLaidOutAgain` is wrong for one layout.
- `UiDrawList.ClipTo` searches its clips linearly — right for the handful a frame has, wrong at hundreds.
- Only vertical scrolling is offered; a scrolling row is one kind away.
- `TableWidget` fixes its text pixel size at construction, so at scale 2 positions scale but the letter face
  does not. Text that grows with the scale is not in this goal.
- `ScaledScreenPictureTests` overwrites the committed pictures wherever it runs, so a stray run can dirty the
  worktree. Harmless (they regenerate byte-identically), but worth a guard.
- Known flakes on a loaded PC, each outside this goal: `ServedQueryTests` / `host:stop` (the `ConnectionFile`
  race from `m2-control-api`), `MeshSceneTests` mesh-upload timing (an `m4-render-core` T7 follow-up), and
  `Economicon.Quality.Tests` fixtures that build Release inside a two-minute timeout.
- The drawn `table-load`'s warm-up explores characters one tenth of its rows a frame; worth the full-sweep
  warm-up when T10 runs it at full size.

### The checks

Fast gate on the branch head: **GREEN in 115.8s** (build 60.8s, fast tests 50.9s, guard scan 4.0s), with the
seven notes above. The fast-test time limit was not judged — other programs used 24 % of this PC.

The full gate is CI's: it ran `-Full` on every machine. Local `-Full` runs on this PC came back red three times,
every failure in `Economicon.Quality.Tests` — a project this goal does not touch — and every one a
`dotnet build … --configuration Release` that a test runs inside a two-minute timeout while the owner's PC was
busy. Those fixtures pass alone on a quiet PC (13 passed, 0 failed, 11 m 25 s), so the reds are machine load.
Full-gate time before and after, taken from CI's Windows engine check because the local number is dominated by
load: **41 m 21 s before** (main, run 51150475587) against **38 m 47 s after** (this branch's head, run
51185722966) — the difference is runner variance, not the branch.

CI on the branch head `d6b61dba` is **green end to end**: both engine checks on Linux and ARM Linux, the
Windows engine check, both quality jobs, the native build, all three peer jobs, the full-size acceptance run,
`machines` and `compare-trails`. `compare-trails` passing is *Done when* 8 — all four trails arrived, three
machines plus the native build, and they agree.

`tradegame-game` pointed at this worktree with `EngineRoot`: `scripts/check.ps1 -Full` **GREEN in 11.9s**,
exit 0, with `git status --porcelain` empty there before and after.

The branch has no macOS job by design — `.github/ci-machines.ps1` adds macOS only on `main`, nightly or by
hand — so the Mac result for this goal comes from the run the merge into main starts. Nothing to wait for.
