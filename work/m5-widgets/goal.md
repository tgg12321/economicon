# Widgets: buttons, lists, tabs, tooltips and checkboxes that answer the mouse on the next frame

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; approved by the owner 2026-12-22 (approved the epic's children together, with Claude's recommendations; reviews decisions after the fact)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Buttons, lists, tabs and tooltips
**Summary:** Game screens get the parts players click on: buttons, lists, tabs, checkboxes and tooltips. Everything answers the mouse on the very next picture, and mods can add parts of their own.
**You'll get:**
- Buttons, lists, tabs, checkboxes and tooltips for game screens
- Tables you can sort by clicking a heading, with a row you can select
- A visible answer to every click on the next picture
- Mods can add new kinds of screen parts

## Why
After `m5-layout-tree` a screen can be laid out and drawn but nothing in it can be used. This goal adds the
widgets and the pointer routing that themes, charts, keyboard use, binding and layout files all stand on. It
is child 3 in the epic's *Breakdown* (`work/m5-game-ui-tools/goal.md`) and implements the widget list of
design section 10, except the table (done), chart, text field and number field.

## Dependencies
**Start after `m5-layout-tree` reaches `main`.** Everything else this goal builds on is there already.

| Child | What this goal uses |
|-------|---------------------|
| `m5-layout-tree` | the general tree with its kind tag, layout in logical units, scroll containers, hit testing, clipping, the drawn UI pass, display scale on `ViewFrame` |
| `m5-table-spike` | `TableWidget.SortBy`, `SortedColumn`, `SortedDirection`, `SortedRows` |
| `m4-platform-input` | `InputState` (`MouseX`, `MouseY`, `WheelY`, `WasMouseButtonPressed`, `WasMouseButtonReleased`, `IsMouseButtonHeld`, `Frame`), `InjectedInput` |
| `m4-game-host` | `GameHost.NextFrame`, `OpenView`, `ViewFrame.Respond()`, `HostFrameReport` |

Names from `m5-layout-tree` are not final while this is written. Read its summary and
`src/Economicon.UI/PublicAPI.Unshipped.txt` first, and use what merged.

**Missing on `main`, or shaped differently from what the epic assumed. This goal closes each one:**

- **A click on the UI would also give a game order.** `GameHost.NextFrame` resolves bindings and calls `ActionCommands.SubmitWhatWasPressed` before any view draws. A mouse button bound to a map command therefore fires even when a button on screen covers the map. The UI must see input between the pump and that submission, and be able to claim the pointer.
- **Two sources of press state.** `InputState` holds a whole frame's presses, so a press and its release can fall in one frame. That is still one click, and the pressed look must still be shown.
- **Mouse positions are in window units.** `m5-layout-tree` supplies the conversion. Do not convert twice.

**Clearing a wait.** Merge `origin/main` into the goal branch first. If the dependency is still absent, mark
the task blocked with "waits on `m5-layout-tree` reaching main" and go on. It is not an owner question.

## Done when
- [ ] **Every widget exists and is tested without a window.** Text, button, list, tabs, tooltip and checkbox are built, laid out, given injected pointer states and checked by state and by draw list. Cases: an empty list, a list longer than its box, one tab, a disabled button, text wider than its box, a tooltip at each screen corner (kept inside the window).
- [ ] **Pointer events go to the right widget.** Tests cover hover enter and leave, press, release inside and outside, press and release in one frame, a drag off and back, the pointer leaving the window, losing window focus while pressed, the wheel over nested scroll areas (the innermost that can still scroll takes it), and a widget removed while hovered or pressed.
- [ ] **The table answers clicks.** A click on a header sorts by that column and a second click reverses it. A click on a row selects it; the selection stays with the same source row through sorting and scrolling, and clears if the row goes.
- [ ] **Each response is in the next frame's pixels.** In a running host on the software device, a test per widget injects the event and finds the change (hover, pressed, checked, new tab, new sort order, selected row, scrolled list) in the first frame begun after it. `ViewFrame.Respond()` marks that frame.
- [ ] **The UI claims what it uses.** A test maps a mouse action to a command: over a widget that takes pointer input the click gives no order, beside it the click does. The wheel behaves the same. With no UI open the host behaves exactly as before.
- [ ] **A mod registers its own widget type.** `TestMod.Presentation` registers one by `NamespacedId`, with its own measure, draw and pointer handling, through public API only. A test clicks it and checks its pixels. Registering an ID twice is an error naming the ID and both registrants; asking for an unknown ID names it and lists what exists.
- [ ] **The frame path allocates nothing.** An allocation test on `widgets-load` at reduced size proves 0 bytes per warmed frame with hover moving and tooltips opening. Counts show hover re-lays out no widget unless its size changes.
- [ ] The full gate is green in `economicon`, and in `tradegame-game` unchanged; CI is green on all three systems. The summary states full-gate time before and after, and lists every held measurement as open.

## Scope
**In:** the six widgets; pointer routing and claiming; table header clicks and row selection; readable state
of each widget; the widget-type registry; the draw-list access a registered type needs; `widgets-load`.

**Out:** keyboard, focus, text and number fields (`m5-keyboard-text-entry`); themes, styles, text by ID and
icons (`m5-themes-text`); binding by name and a button's command (`m5-data-binding`); charts (`m5-charts`);
the UI tree as JSON (`m5-ui-control`, which reads the state this goal exposes); widgets in files
(`m5-layout-files`). Also out: selecting several rows, drag and drop, context menus, drop-down lists,
windows that move, sliders, animation, column resizing, filtering, touch and gamepad.

## Decisions already made
- **"Next frame" means the first frame begun after the event.** Pointer handling runs before that frame's layout and drawing, not after it.
- **Widget state is presentation state.** Hover, press, scroll offset, chosen tab, selection and sort order are never saved, hashed or sent to the simulation.
- **A click changes the widget at once; the game changes at a tick.** A widget shows its own response immediately and the command's effect when it is published.
- **Lists show only visible rows.** The list uses the table's realization (visible rows + 2) and its change counts, not a copy of them.
- **Looks are plain values in one place.** Colours, sizes and the tooltip delay are parameters with neutral defaults, held where `m5-themes-text` can replace them. No widget has a colour written into its draw code.
- **Tooltip delay is time, not frames,** read from a clock the test can set.
- **Types are registered by `NamespacedId`,** engine widgets through the same registry as a mod's. A registry is built when the game starts and is an object, never a static.
- **No new package.** No reflection.

## Approach
Six to eight tasks, in this order:

1. **Widget-type registry and state,** with text and button as the first two entries. The mod's type drives the interface, so write its test first.
2. **Pointer routing:** hover, press, click, wheel, capture while pressed. Injected state only, no host.
3. **Host step:** let the UI take input after the pump and before commands are submitted, and claim it.
4. **List, checkbox, tabs.** One task each if the plan shows they are large.
5. **Tooltip:** delay, placement inside the window, drawn above everything.
6. **Table header clicks and row selection.**
7. **Next-frame tests in a running host, the mod's widget, `widgets-load` at small size, allocation tests** and the gates.
8. **Held:** timing, baselines and scene registration (see *Performance*).

**Claiming input.** The recommendation taken: the host gains one optional input step, run after the pump and
before `SubmitWhatWasPressed`, that says whether the pointer is taken this frame. When it is, mapped actions
bound to mouse buttons or the wheel are not submitted. Design it so `m5-keyboard-text-entry` can claim the
keyboard through the same step. A press that began on the game stays with the game until released, and one
that began on a widget stays with the UI. Log this as an "Owner review:" assumption, since it settles how
clicks behave in every game.

**How a type plugs in.** Compare at least an abstract class per type with state held in per-kind arrays, and
a delegate table. The choice must keep 2,000 widgets at 0 bytes per frame, keep per-widget calls few, and
let a mod's type hold its own state. A mod's type needs to write quads and glyph runs, so `UiDrawList`'s add
methods become public here with their capacity rules documented.

**Considered and not taken:** immediate-mode widgets (no retained state for the UI tree or for cached
layout); an event object per pointer event (allocates).

## Performance
Budget from the epic, on the owner's PC in Release at 2560×1440. It may not be loosened.

| Scene | Load | Budget |
|-------|------|--------|
| `widgets-load` | 2,000 widgets of every kind, pointer hover moving every frame, a tooltip opening every 30 frames | median ≤ 1 ms, p99 ≤ 6.9 ms, max ≤ 13.9 ms; 0 bytes per frame; a click's response in the first frame begun after it |

**Measured now:** allocation tests, the counts of widgets re-laid out, the next-frame tests, and a
small-size functional run of the scene in the test suite.

**Held until the owner lifts the pause on heavy performance work:** every timing on his PC, every baseline,
and adding `widgets-load` to the `presentation` suite of `econ bench` (which also waits on `m4-frame-bench`,
held for the same reason). These are the last task or tasks and stay blocked with that reason. No agent runs
them early, and none is ever counted as passed.

**Merging without them.** When everything else is done this goal can finish and merge. The summary then
lists each held measurement as an open follow-up with its command and budget. That is a deferral, not a pass.

JSON output includes widgets laid out, glyph runs rebuilt, draw calls in the UI pass, and hit tests per frame.

## Moddability
A C# mod registers a widget type under its own ID and builds it as the engine builds its own. Layout files
will name widgets by these IDs later, so an ID is permanent once shipped. A mod cannot replace an engine
type's code here. Restyling comes with `m5-themes-text`, and moving or removing widgets with
`m5-layout-files`. `TestMod.Presentation` proves the registry.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the widget-type interface; how state is stored; pointer
capture rules; which nested area takes the wheel; tooltip delay default and placement; which direction a
first header click sorts; whether a click on the selected row clears it; engine type IDs (`engine:button` and
so on); neutral default colours and sizes.

**Owner decides (park in questions.md):** loosening the budget; a new package; a departure from the design
document. For any other significant trade-off take the recommended choice, log it in questions.md as
`A<n> (<task>, <date>): Owner review: ...`, and carry on.

## Owner files this goal may change
None. Declared public API files, project wiring, tests and settings are agent changes with a recorded reason.

**Areas this goal owns:** widget types, state, the registry and pointer routing in `src/Economicon.UI`; the
table's click handling; the input step in `src/Economicon.Host/GameHost.cs`; `widgets-load`.

**Shared at the same time:**
- `m5-themes-text` may start once `m5-layout-tree` is on `main`. It must not edit widget files until this goal is merged; its early tasks are theme and text models in code.
- `m5-charts` may start then too, in `src/Economicon.Render` and new chart files. Its tooltip waits for this goal.
- `m5-data-binding` waits for this goal's text, checkbox, list, table and button before binding them. Its event hand-over edits `src/Economicon.Host` at the same time: `SessionPort` and `SimulationDriver`, not the frame loop.
- `m5-keyboard-text-entry` waits for this goal.
- Keep both sides of `PublicAPI.Unshipped.txt` conflicts. Put the mod's part in its own file in `testmods/TestMod.Presentation`.

## Risks and unknowns
- **Changing the order of a host frame** can break M4's response measurements. Run the existing `Economicon.Host.Tests` unchanged; with no UI step set, behaviour stays the same.
- **Widgets removed mid-press.** Integer addresses get reused when a tree is rebuilt. Hover, press and selection must not jump to whatever widget takes the number; settle identity across rebuilds in task 1.
- **The interface is guessed too early.** Text, button, list and the mod's type all go through it before the rest are written.
- **Hover causing layout.** A hover look that changes size would re-lay out siblings every frame. Counters come with the first hover.
- **Goal size.** Six widgets plus routing fill eight tasks. If planning shows more than ten, say so in progress.md and the summary; do not drop a widget.

## How the owner will check it
- `pwsh scripts/check.ps1 -Full` is green.
- The summary links test pictures of each widget at rest, hovered and pressed, with numbered text and neutral colours.
- After the pause is lifted: `econ bench` shows `widgets-load` inside the budget above.
