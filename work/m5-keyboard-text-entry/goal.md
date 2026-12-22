# Keyboard and text entry: every widget reachable by keys, and fields to type words and numbers in

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; approved by the owner 2026-12-22 (approved the epic's children together, with Claude's recommendations; reviews decisions after the fact)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Keyboard control and typing
**Summary:** Every screen can be used without a mouse, and players can type names and amounts. Typing in a box no longer sets off game shortcuts, and typing in languages such as Japanese works too.
**You'll get:**
- Tab and arrow keys that move through any screen
- Text and number boxes with copy and paste
- Shortcuts that stay quiet while you type
- Keys that players and mods can change

## Why
`m5-widgets` answers the mouse only. This goal adds the other half of input, which layout files, driving the UI
by widget ID, and the developer console all wait for. It is child 4 in the epic's *Breakdown*
(`work/m5-game-ui-tools/goal.md`).

## Dependencies
**Start after `m5-widgets` reaches `main`.** The platform events (task 1) need only `main` and may start sooner.

| Child | What this goal uses |
|-------|---------------------|
| `m4-platform-input` | `EventPump`, `InputState` (`WasKeyPressed`, `IsKeyHeld`), `Key`, `InjectedInput` (`PressKey`, `ReleaseKey`, `RepeatKey`, `LoseFocus`), `InputBindingDef`, `InputBindings`, `ActionState`, `ActionCommands` |
| `m3-defs-binding`, `m3-inheritance-patching` | binding defs with add, patch and remove; `testmods/packs/testpack-rebinding-mod` as the example |
| `m4-text` | `TextLayout`, `LaidOutText`, `GlyphSupply` for caret positions |
| `m5-layout-tree` | the tree, logical units, scroll containers |
| `m5-widgets` | the widget-type registry, readable widget state, table and list selection, the host input step that claims input |

Names from the two `m5` goals are not final while this is written. Read their summaries and
`src/Economicon.UI/PublicAPI.Unshipped.txt` first, and use what merged.

**Missing on `main`, or shaped differently from what the epic assumed. This goal closes each one:**

- **No text, composition or clipboard anywhere.** `InputState` holds physical keys only; `m4-platform-input` left the rest to this goal. Key repeats are written to the log (`KeyRepeated`) and are not readable.
- **Order within a frame is lost.** `InputState` keeps sets of keys. Typing `a`, Left, `b` in one frame needs the order of arrival.
- **A binding has no modifier.** `InputBindingDef` is `Action`, `Device`, `Input`, so Shift+Tab and Ctrl+C cannot be written.
- **Typing would give game orders.** `GameHost.NextFrame` calls `ActionCommands.SubmitWhatWasPressed` before views draw, so a W typed in a field also fires whatever W is bound to. The UI must claim the keyboard through the input step from `m5-widgets`.
- **No default bindings exist.** Only test packs hold any, and the pack ID `engine` is reserved (`PackManifest.ReservedId`), so no pack can use it.
- **The window is private to `GameHost`.** The system sends text only after text input is started for a window. An offscreen host has no window.
- **`InputState.HasPress` counts key and mouse presses only.** A frame that receives only text or a repeat is not marked in `HostFrameReport.PumpedFrame`, so its response cannot be measured.

**Clearing a wait.** Merge `origin/main` into the goal branch first. If the dependency is still absent, mark
the task blocked with "waits on `m5-widgets` reaching main" and go on. It is not an owner question.

## Done when
- [ ] **Focus reaches every widget.** Tab and Shift+Tab visit each enabled widget once, in tree order, and wrap. Tests cover disabled and hidden widgets, an empty screen, a widget removed while focused, a click that moves focus, and a focused widget scrolled out of view, which is scrolled back in. The focused widget is visibly marked.
- [ ] **Keys work inside widgets.** Arrows, Home, End and Page keys move through lists, tabs and tables of 10,000 rows, holding a key repeats, and the row reached is on screen. Activate presses a button, toggles a checkbox and sorts by a focused header. Cancel leaves a field.
- [ ] **Navigation keys are binding defs.** A data pack supplies the defaults, and a data mod in `testmods/packs` rebinds one by a patch, with no engine file naming it. A binding may name modifiers; every existing binding file loads and behaves as before.
- [ ] **The platform reports text.** Typed text, composition and key repeats arrive in `Economicon.Platform` in the order they happened, with injection for each and no SDL type in a public signature. Clipboard text can be read and written. Tests never touch the PC's real clipboard.
- [ ] **The text field edits correctly.** Caret, selection by keys and by mouse, select all, copy, cut, paste, word steps, and a length limit up to 256 characters. Cases: characters outside the basic plane, combining marks, paste over the limit, line breaks in pasted text, text wider than the field, and focus lost during composition.
- [ ] **The number field holds a valid number.** It parses and shows `long` and `Fixed64` the same way in every system language, enforces a range, and refuses letters and overflow without losing what was typed.
- [ ] **Typing stays in the field, and shows at once.** In a running host, a typed character and a focus move are in the pixels of the first frame begun after the event. A key bound to a command gives no order while a field has focus and does give one after. An allocation test proves 0 bytes per warmed frame while typing and moving focus; copy and paste may allocate.
- [ ] The full gate is green in `economicon`, and in `tradegame-game` unchanged; CI is green on all three systems. The summary states full-gate time before and after, and lists every held measurement as open.

## Scope
**In:** focus and navigation; default navigation bindings; the modifier field; text, composition, repeat and
clipboard in `Economicon.Platform`; the text and number fields; keyboard claiming; the typing scene.

**Out:** gamepad navigation; several lines of text; undo inside a field; password fields; spell check;
right-to-left editing; formatted text; a key-binding screen; selecting several rows; keyboard use of charts;
driving widgets by ID (`m5-ui-control`); console history and completion (`m5-devtools-console`).

## Decisions already made
- **Navigation keys are input binding defs** (epic *Decisions already made*), so players and mods change them like any other key.
- **"Next frame" means the first frame begun after the event,** as in `m5-widgets`.
- **Text is what the system reports, never what a key is called.** Keys are physical positions; letters come only from text events.
- **A field's text is presentation state.** It is not saved, hashed or sent. It reaches the game only when the game's view submits it in a command.
- **Buffers are fixed.** A field holds at most 256 UTF-16 units, allocated once when it is built.
- **Numbers do not follow the system language.** The number formatter from `m5-themes-text` is for display text. A field reads and writes one plain form.
- **No new package.** SDL already reports text, composition and the clipboard.

## Approach
Eight tasks. Tasks 1 and 2 are independent of each other.

1. **Platform text events:** ordered text, composition and repeats in a fixed per-frame buffer; clipboard; starting and stopping text input; injection.
2. **Focus and focus order,** without a window: the focused widget, Tab order, scroll into view, the focus mark.
3. **Modifiers in bindings and the default pack.**
4. **Navigation inside list, tabs and table,** with activate and cancel.
5. **Text editing model,** without a window: caret, selection, limits. Then the text field on the tree.
6. **Composition, clipboard and keyboard claiming** in a running host.
7. **Number field, the rebinding mod, the typing scene at small size, allocation tests** and the gates.
8. **Held:** timing, baselines and scene registration (see *Performance*).

The recommendations below are taken. Log each as an "Owner review:" assumption.

**Modifiers.** `InputBindingDef` gains one optional field listing modifiers. Left and right keys count the
same. One name stands for the usual shortcut key: Command on macOS, Control elsewhere. When two bindings on one
key match, the one with more modifiers wins, so Shift+Tab does not also count as Tab. A binding without the
field fires whatever else is held, as today.

**Default keys.** They ship as an ordinary data pack in this repository with its own ID (for example
`economicon.ui`), which a game adds to its load order. A mod patches it like any pack. Defaults in code were
not taken: a mod could not patch or remove them.

**Claiming.** While a text or number field has focus, no mapped action bound to a keyboard key is submitted.
While another widget has focus, only the keys that navigation used are held back. With nothing focused, the
game gets every key. A key held since before the field took focus stays with the game until released.

**Order of events.** Edits replay the frame's ordered buffer, not the key sets. If it overflows, keep the
oldest events, drop the rest, count them and log once.

**Considered and not taken:** turning keys into letters ourselves (wrong on most keyboards); leaving text input
on all the time (the composition window would open over the map).

## Performance
Budget from the epic, on the owner's PC in Release at 2560×1440. It may not be loosened.

| Scenario | Budget |
|----------|--------|
| Typing into a text field of up to 256 characters, and moving focus across `widgets-load` (2,000 widgets) | the typed character and the focus move are in the first frame begun after the event; 0 bytes per frame after warm-up |

**Measured now:** both budget items are counts, not timings, so tests prove them in this goal: the next-frame
tests, the allocation tests, and a small-size functional run of the scene.

**Held until the owner lifts the pause on heavy performance work:** every timing on his PC, every baseline,
the full-size run over `widgets-load`, and adding the typing scene to the `presentation` suite of
`econ bench` (which also waits on `m4-frame-bench`, held for the same reason). These are the last task or
tasks and stay blocked with that reason. No agent runs them early, and none is ever counted as passed.

**Merging without them.** When everything else is done this goal can finish and merge. The summary then
lists each held measurement as an open follow-up with its command and budget. That is a deferral, not a pass.

JSON output includes the focused widget, events received, events dropped, and glyph runs rebuilt per frame.
It never includes typed or clipboard text.

## Moddability
A data mod rebinds, adds or removes a navigation key with the operations it uses for other defs, and the test
pack proves it. A widget type registered by a code mod can take focus, receive navigation actions and read
text events through the same interface as the engine's fields. `TestMod.Presentation`'s type proves it.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** focus storage; action IDs for navigation; which default
keys; whether arrows wrap; how Tab enters and leaves a list or table; caret look and blink; word boundaries;
where the composition window is placed; how a refused number is marked; the names of modifiers; where the
default pack's folder sits.

**Owner decides (park in questions.md):** loosening the budget; a new package; a departure from the design
document. For any other significant trade-off take the recommended choice, log it in questions.md as
`A<n> (<task>, <date>): Owner review: ...`, and carry on.

## Owner files this goal may change
None. Declared public API files, project wiring, tests, packs and settings are agent changes with a recorded
reason.

**Areas this goal owns:** text, clipboard and modifier code in `src/Economicon.Platform`; focus and field files
in `src/Economicon.UI`; keyboard handling in lists, tabs and the table; the keyboard part of the input step in
`src/Economicon.Host/GameHost.cs`; the default bindings pack; one new test pack.

**Shared at the same time:**
- **`m5-themes-text` task 5 edits every widget and the table** for styling, as task 4 here does for keys. Do not run those two tasks together. Whichever goal merges second takes the other's version and adapts, and gives the fields and the focus mark their styles.
- `m5-data-binding` left fields that write back to this goal. A field exposes its value and a changed flag; the view decides when to submit.
- `m5-charts` works in `src/Economicon.Render` and its own files. No overlap beyond the public API file.
- Keep both sides of `PublicAPI.Unshipped.txt` conflicts. Put the mod's part in its own file in `testmods/TestMod.Presentation`.

## Risks and unknowns
- **Composition differs by system.** CI proves it by injection only. A check with a real input method on the owner's PC is a follow-up in the summary; do not install one.
- **Tests and the owner's clipboard.** The clipboard is shared with whatever he is doing. Put it behind an object with an in-memory version, and use that in every test.
- **Injected text needs memory that outlives the push.** SDL text events carry a pointer. Copy in the pump, and define who frees an injected buffer.
- **Clusters.** `TextLayout` may place several characters as one glyph or drop a mark. Caret steps follow whole text elements, so check what it reports before fixing the caret model.
- **Focus after a rebuild.** Integer addresses are reused. Use the identity that `m5-widgets` settled, so focus never jumps to another widget.
- **Goal size.** This is a large eight tasks. If planning shows more than ten, say so in progress.md and the summary; do not drop a field or composition.

## How the owner will check it
- `pwsh scripts/check.ps1 -Full` is green.
- The summary links test pictures of the focus mark, a text field with a selection, and a refused number, in neutral colours.
- Run the named test screen from the summary, put the mouse aside, and reach and use every widget by keys.
- After the pause is lifted: `econ bench` shows the typing scene at 0 bytes per frame with its response on the next frame.
