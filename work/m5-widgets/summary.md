# Buttons, lists, tabs and tooltips

## For the owner
**What changed for you:**
- Buttons, lists, tabs, checkboxes and tooltips now work on screens
- Click a heading to sort a table, click a row to pick it
- Mods can add new kinds of screen part of their own

**Before you merge:**
- A greyed-out button lets a click through to the game behind it; say if it should block it
- Speed measured on your quiet PC on 2026-12-26: inside every limit

## Details

### What was built
Six widget kinds - text, button, list, checkbox, tabs and tooltip - on a registry that a mod registers into
through the same public call the engine's own kinds use (`WidgetTypes.Register`, under a `NamespacedId`). Each
kind carries its own measure, draw and pointer answer, and the tree holds one state object per widget, so a
mod's kind needs no change inside `WidgetTree`. Pointer events route to the widget under the pointer with
hover, press, click, capture and wheel chaining; `GameHost.NextFrame` gained one input step that runs after
`Bindings.Resolve` and before `ActionCommands.SubmitWhatWasPressed`, so a click on a widget gives the game no
order while a click beside it does. The table answers header clicks (sort, then reverse) and row clicks
(selection by source row, kept through sorting and scrolling, cleared when the row goes). Every response lands
in the pixels of the first frame begun after the event, proven in a running host on the software device, and
the frame path allocates nothing. `TestMod.Presentation` registers `testmod:warmth-bar` through public API
only and a test clicks it and reads its pixels.

**Seeing it work.**

```
pwsh -NoProfile -File scripts/check.ps1                      # the fast gate: GREEN in 326.4s at this head
dotnet test tests/Economicon.UI.Tests                        # 688/688
dotnet test tests/Economicon.Host.Tests                      # 76/76
dotnet run --project src/Economicon.Cli -- bench engine --only engine:widgets-load --json
dotnet run --project src/Economicon.Cli -- bench engine --only engine:table-load --json
```

The bench JSON carries widgets laid out, glyph runs rebuilt, draw calls in the UI pass and hit tests per
frame; `work/m5-widgets/pictures/` holds the 13 numbered pictures the rendering tests write.

### The adversarial review
Round 1 (commit `96b49e8a`): **FIX FIRST**, one blocking finding - a frame carrying more than one button
transition threw the second press away, so a press begun on a widget could end up held by the game. Taken as
T10 and fixed in `WidgetTree.Pointer.cs`; the hold now mirrors the button being down at the frame's end.
Round 2 (commit `111f1c10`): **SHIP**, no findings. It reverted each half of the fix on its own and confirmed a
named test fails for each half, ran both suites in full (688/688, 76/76), and wrote six fresh probes around the
fix that all held. Nothing was disagreed with in either round.

### Assumptions (reversible; the full text is in questions.md)
Those marked *owner review* settle how screens behave in every game.

- A1 - text too wide for its box takes more lines and is clipped, never shortened.
- A2 - colours, paddings and the tooltip delay all live in one looks value, with neutral defaults.
- A3 - the test mod's own kind takes its highest value as a parameter.
- A4 (*owner review*) - pointer state reaches the widgets as a value the interface owns.
- A5 - the widget a press starts on keeps the pointer until the button comes up.
- A6 - one wheel notch moves a scroll container 48 units.
- A7 (*owner review*) - the interface gets one say over a frame's input, before the game reads any.
- A8 (*owner review*) - the wheel is bindable to an action, as a key or a button is.
- A9 (*owner review*) - a widget kind is told about a click and offered the wheel itself.
- A10 - a list is one column of rows, built on the table that already shows only what fits.
- A11 (*owner review*) - a kind can hold several children and show one of them, and can draw over the frame.
- A12 - a tooltip waits half a second, opens under what it belongs to and is pushed back inside the window.
- A13 - a frame of the pointer carries the time it happened at.
- A14 (*owner review*) - a table's column names are given when it is built, and the rows start under them.
- A15 - a first click on a header sorts smallest first and a second click turns it round.
- A16 - a click on the row already picked leaves it picked.
- A17 (*owner review*) - what a table has picked is a row number, dropped when the source no longer reaches it.
- A18 (*owner review*) - a response the interface drew is reported even when no key or button was pressed.
- A19 - a picked table row is drawn in its colour across its whole width.
- A20 - a click on the mod's own widget sets it from where the click landed.
- A21 - the widget load is a grid of panels, each one holding every kind at once.

No question is parked: questions.md holds no unanswered `Q` entry.

### Decision records in progress.md
- T1 - a widget kind is an object in a registry carrying its own measure, draw and pointer answer, over per-kind
  state arrays against a delegate table: 12.08 bytes of state per widget, and virtual dispatch per drawn widget
  measured at ratio 1.000 (interval 0.988-1.000) against the commit before the rewrite, 0 bytes per frame.
- T2 - the wheel chains: the innermost scroll area that can still scroll takes it and one at its end passes it
  out, as the web does by default (MDN, `overscroll-behavior`), over swallowing it or giving it to the outermost.
- T4 - a list is the table's own realization (visible rows + 2) and its change counts, not a copy of them.
- T5 - a tooltip's delay is half a second, read from a clock the test sets; it opens under its widget and is
  pushed back inside the window; it is written to the draw list above everything else.
- T6 - a hit test over the boxes the last layout left, over a division of the header strip; a first click sorts
  smallest first; a click on the picked row leaves it picked.
- T8 - the widget load is a grid of panels each holding every kind, over a screen of mostly containers; the draw
  list is sized by what a table cell may hold (32 characters), not by this scene's own text.
- T10 - the hold mirrors the button being down at the frame's end, one rule in both places that can see such a
  frame; no host change was needed.

### Notes for review from the full gate (each has its reason in progress.md)
- Six renamed or removed tests of the old `int Payload` and `WidgetKinds` table (T1): the payload and the kind
  table they tested no longer exist, replaced by the registry and per-widget state.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` and `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`
  changed (T1): the draw-list add methods and room properties a registered kind needs, and the test mod's kind.
- `src/Economicon.Host/PublicAPI.Unshipped.txt` changed (T3): the host's one input step.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed (T3/T7): the wheel as a bindable action.

No package, process file, budget or baseline was touched, and the guard scan was green in every run.

### The checks
Fast gate at this head: **GREEN in 326.4s** (build 166.0s, fast tests 134.0s, guard scan 26.3s).

The full gate is red on this PC, on tests this goal does not touch, and `main` is red the same way. Run four
ways today, each run failed a *different* test outside this work and every one of them passes when run alone:
the quality suite's base-build and release-packaging fixtures pass their 2-minute build ceiling
(`RED in 1,363.0s` whole, `RED in 594.6s` and `RED in 588.5s` for that half alone, the second on an idle PC), a
runs-folder teardown in the CLI tests (`RED in 324.2s`), and a content fuzz test (`RED in 709.8s`). A detached
worktree at `origin/main` fails the same quality half with 13 of the same timeouts against 8 here
(`RED in 658.3s`), the branch touches no content, quality, script or packaging file,
`tests/Economicon.Cli.Tests` alone is 2,156/2,156, the fuzz test passes with the very seed it printed, and a
cold Release build of the CLI in a fresh worktree takes 37.5s against the test's 120s ceiling - so the ceiling
is only passed when those fixtures' parallel builds starve each other. CI on this pull request settled *Done when* 8: run
51344778262 on commit `edbba1ff` is **green in every job** - Windows, Linux x64, Linux arm64 and macOS, both
gate halves, the quality job, native builds, packaging, the multi-peer and machine-comparison jobs and
full-size acceptance. The quality fixtures that time out here pass there, which is what fixes the cause on
this PC rather than in the work.

**Full-gate time, before and after.** Both sides measured on this PC today, by half, because neither side
completes: at `origin/main` the engine half is `GREEN in 713.9s` and the quality half `RED in 658.3s`
(1,372.2s together); on this branch the whole gate ran `RED in 1,363.0s`. The work adds no measurable gate
time, and the halves' own numbers swing further than the difference while the PC is busy.

### Held measurements, still open (goal.md, *Performance*; the goal merges with these open)

**Measured 2026-12-26: `widgets-load` is inside every limit and its first record is stored (progress.md). Its
entries below are closed.**

- `dotnet run --project src/Economicon.Cli -- bench engine --only engine:widgets-load --json` on the owner's
  quiet PC in Release at 2560x1440, 2,000 widgets: median <= 1 ms, p99 <= 6.9 ms, max <= 13.9 ms, 0 bytes per
  frame. Never run; T9 is blocked for exactly this.
- Registering `widgets-load` in the `presentation` suite with a baseline, which also waits on `m4-frame-bench`
  reaching main.
- Measured instead, and holding: 0 bytes per warmed frame at four times the suite's size (420 widgets,
  1280x720, 8 warm-up and 64 measured frames) on the frame, upload and glyph threads; 0 widgets re-laid out on
  a warmed frame with tooltips opening; a response in the first frame begun after the event, per widget, in a
  running host.

### Follow-ups (not tasks; nothing the goal's own use reaches)
- A disabled button answers no pointer, so a click on a greyed-out button falls through and gives the game its
  mapped order. Whether a dead button should swallow the click is the owner's call.
- A wheel notch reaches a widget as a whole number while the platform reports a fraction, so a precision
  trackpad scrolls the interface nothing while a wheel-bound game action still fires. Mouse notches are what
  the goal uses and touch is out of scope.
- The draw list's public add methods have no room check, so a mod kind that miscounts gets an array error
  rather than a message naming the kind; every engine kind checks first, as documented.
- The tree's descent stack is shared by layout, draw and hit test, so a mod kind that hit-tests from its own
  layout or draw corrupts the walk instead of being refused.
- `InputStateJson` shows a claimed frame only by omission; a `pointerTaken` field would say it outright, and no
  `econ` verb prints a screen's pointer state or the four frame-report numbers (`layout-load` has the same gap).
- Nothing calls `ReportThePointerLeft` outside tests, so a game that forgets it leaves a button pressed after
  focus loss.
- A tooltip whose own widget sits in an unchosen tab is still written to the frame.
- When a press began on the game and one frame carries its release together with a new press over a widget, the
  widget reports a click for the game's release. The adversary proved this pre-existing by running its probe
  with both halves of the T10 fix reverted; only the host telling the screen who held the press would settle it.
- Repo-wide, not this goal's: the quality suite's base-build fixtures cannot hold their 2-minute build ceiling
  when they run beside each other on this PC. Raising a ceiling or serialising them is a check change, so it is
  the owner's to decide.
