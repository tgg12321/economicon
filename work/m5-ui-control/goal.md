# UI control: the screen as data, and clicks and typing by widget ID

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Claude reads and clicks the screens
**Summary:** Claude can read any game screen as plain data and click, type, scroll and sort by a widget's name, without needing a picture. That means agents can test screens on their own, even on machines with no graphics.
**You'll get:**
- Agents that test every screen without you looking at it
- Works on machines that cannot draw anything
- No cost to the game when it is not in use

## Why
Child 9 of the epic. Design section 9 requires agents to see and drive everything; the sample screen, the developer tools and the sample game are all tested through this.

## Dependencies
`m5-widgets`, `m5-keyboard-text-entry`, `m5-layout-files`, `m4-control-screenshots`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **The tree is readable.** The UI tree comes back as JSON with each widget's ID, type, text, bounds, binding and state. The default answer holds at most 200 widgets with totals and paging; a table gives its visible rows, its row total and a way to page the rest.
- [ ] **Input by widget ID.** Click, type, move focus, scroll and sort work by ID, go through the same input path as a real mouse and keyboard, and show in the next frame's tree. A click on a hidden, disabled, covered or unknown widget fails with an error that says which.
- [ ] **Over the control API.** The same methods answer from a host started with `--control` and from `econ serve` with presentation modules handed in. A CI test on all three systems reads the tree, clicks a button and sees its command in a state query after the tick that applies it.
- [ ] **No graphics needed.** On a machine that cannot render, `econ serve` still answers the tree and input; only screenshots fail, with code 3.
- [ ] **The frame is not held up.** Serialization runs off the frame thread; a test shows 0 bytes per frame when nobody asks for the tree.
- [ ] **Mods.** `TestMod.Presentation`'s own widget appears in the tree with its state and is driven by ID.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the tree's JSON shape with bounds and paging; the in-process test API; input by ID; the control API methods registered from the presentation side; `econ serve` with presentation modules; tests.

**Out:** recording and replaying UI sessions; image comparison; finding widgets by text; any reference from the headless stack to `Economicon.UI`.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- The control library stays headless: UI methods are registered into it from the presentation side.
- Input by ID is turned into ordinary injected input at the widget's position, so hit testing and focus are tested too.
- Bounded output by default, like every other control method.

## Approach
In process first (tree, then input), as the API every later UI test uses; then the control methods in the host, then `econ serve`. Follow the capture and method-registration pattern `m4-control-screenshots` leaves. **Rejected:** calling a widget's handler directly (it would hide a covered or disabled button).

## Performance
| Scenario | Budget |
|----------|--------|
| The sample screen's tree read every frame for 1,000 frames | no frame over 13.9 ms; answer within 100 ms; at most 200 widgets by default; each input's response in the next frame; 0 bytes per frame when unused |

Until `m5-sample-screen` exists, use a test screen of the same size.

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
A mod's widgets and screens are in the tree by the same path; a mod widget supplies its own state fields.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** method names, JSON field names, paging form, how state fields are declared by a widget type, how `econ serve` is told which presentation modules to load.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- Reading a tree while the frame changes it: take a copy at a defined point of the frame and prove it is consistent.

## How the owner will check it
Follow the steps in the summary: start a test screen with `--control`, ask for the tree, click a button by its ID and see it change on screen.
