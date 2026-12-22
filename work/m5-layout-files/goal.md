# Layout files: screens described in pack files, checked at load and patched by mods

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Screens described in mod files
**Summary:** Screens now come from files instead of code. A mod can move a button, remove a panel or add a whole new screen without writing any code, and a mistake in a file is reported with the exact place to fix.
**You'll get:**
- Mods that rearrange a screen or add a new one, without code
- Clear errors that name the mod, the file and the line
- Big screens that open without a stutter

## Why
Child 7 of the epic, and design section 10's "moddable" promise for screens. The UI control, developer tools and sample screen children all build on it.

## Dependencies
`m5-widgets`, `m5-keyboard-text-entry`, `m5-data-binding`, `m5-themes-text`; everything from M3 is on `main`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **A screen comes from a pack.** A layout file builds the same widget tree as the equivalent code, for every engine widget kind, with bindings, style classes, text IDs and a command on a button. Screens open and close by ID.
- [ ] **Mistakes are caught at load.** A test pack with an unknown widget type, unknown binding, unknown style value, a duplicate widget ID and a wrong value type fails `econ content validate` with exit 1; each error names pack, file and line, and all are reported in one run.
- [ ] **Mods change screens.** A data-only pack moves a widget to another container, patches a property, removes a widget and adds a screen over existing view-model data, through M3's patch operations. Two mods patching one screen apply in load order, and a conflict is reported the way M3 reports it for defs.
- [ ] **A C# mod's widget works in a file.** `TestMod.Presentation`'s registered widget type is used by ID in its own pack's layout file.
- [ ] **Visible.** `econ content validate --json` lists every screen, theme and text table with its pack. A test shows it loads `Economicon.UI` and never SDL.
- [ ] **Opening does not stall a frame.** Parsing and validation happen off the frame thread, shown by a test; a 5,000-widget screen opens in a functional run.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the layout def shape and its parser on M3's position-carrying reader; building the tree; IDs unique per screen; load-time checks of types, bindings, commands, styles and text; patching; opening and closing by ID; the validate listing.

**Out:** live reload (`m5-mod-dev-mode`); the UI tree as JSON (`m5-ui-control`); expressions or scripting in layout files; a visual editor; templates or includes unless the sample needs one.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- Layouts are defs in M3's JSON format, patched with M3's operations, under the epic's proposal.
- Presentation-only packs stay in the content fingerprint: design section 7's rule holds. Log the alternative as "Owner review:".
- A binding resolves to a generated accessor at load; an unknown name is a load error, never a blank widget.
- Every widget in a layout has an ID unique in its screen.

## Approach
Begin with one container and one text widget from a file, end to end through `econ content validate`; then each widget kind, bindings and commands, patching, screens by ID, the mod proofs. Decide first how a widget kind declares the properties a file may set, so engine and mod widgets use one path. **Rejected:** a markup format of our own (a second parser and patch model); reflection over widget classes.

## Performance
| Scenario | Budget |
|----------|--------|
| Opening a 5,000-widget screen from a pack while `table-load` runs | parse and validate off the frame thread; no frame over 13.9 ms; first frame of the screen within 250 ms of the request |

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
This goal is the moddability of screens; the third and fourth *Done when* items prove it with a data mod and a C# mod.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** def and property names, how children are written, how list and table columns are declared, error wording, how a screen's root is chosen.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- M3's patch operations were made for defs with fields, not deep trees: check early that a widget nested several levels down can be addressed by its ID.
- A file can nest far deeper than any screen needs: bound the depth with a clear error.

## How the owner will check it
Run `econ content validate --json` on the sample test pack and see its screens listed; break one name in the file and see the error point at the line.
