# Sample screen: a menu-heavy screen built only from engine UI, restyled by a data mod

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** A sample screen full of menus
**Summary:** One busy screen with tabs, lists, a 10,000-row table, a chart, buttons and a text box, built only from the engine's own pieces. A small mod changes its look and adds a second screen, which shows mods can reach all of it.
**You'll get:**
- A screen you can run and click through
- The same look at 1080p, 1440p and 4K
- A mod that restyles it and adds a screen, without code

## Why
Child 10 of the epic, and its proof that the UI pieces work together. The developer tools, mod-development mode and the acceptance child run on it.

## Dependencies
`m5-layout-files`, `m5-charts`, `m5-ui-control`, `m4-sample`, `m4-sample-ci`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **The screen runs** windowed and offscreen from a program in `samples/`: tabs, a list, a 10,000-row table over published sim data, a line chart, buttons that submit sim commands, tooltips and a text field, with synthetic data.
- [ ] **Only engine UI.** An architecture test shows the sample's presentation assembly calls no renderer API of its own.
- [ ] **One layout at every size.** At 1920x1080 scale 1, 2560x1440 scale 4/3 and 3840x2160 scale 2 the tree is the same and bounds match within one pixel; a player scale of 1.25 reflows. Each case matches its reference image in CI on all three systems.
- [ ] **A data mod restyles and extends it.** Data only: patched colours and font, one widget moved to another container, and a second screen opened from a button the mod adds. Screenshots match references and the tree shows the new widgets and bindings.
- [ ] **Input on the next frame.** Injected clicks on a button and a table header, Tab, an arrow key and typed text each show in the first frame begun after them, running and paused, in CI on all three systems.
- [ ] **The native build works.** The NativeAOT job publishes and starts the sample's program with trim warnings as errors.
- [ ] A warmed frame allocates 0 bytes while the table scrolls, sorts and takes changed rows, shown at reduced size.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the sample's sim modules, view models, base pack (layout, theme, text), program, sample data mod, reference images, CI and NativeAOT wiring.

**Out:** the budgeted full-size run (`m5-acceptance`); developer tools; game meaning, art or wording beyond plain test text.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- The data is synthetic: numbered rows, generated values, neutral colours, the engine's test font.
- The sim side is tier L modules like any game's; the screen sees only published view models.
- Reference images follow the comparison and tolerance `m4-sample-ci` settled.

## Approach
Start with the program and an empty screen from a pack, then add one widget group per task with its test through `m5-ui-control`, then sizes and references, then the data mod, then NativeAOT. Fix a missing engine piece in the engine with its own test, never in the sample.

## Performance
No time budget of its own: `m5-acceptance` measures this screen as `ui-frame-load`. Report frame times in the JSON output for information.

## Moddability
The sample data mod is the proof. Everything the sample shows is pack data or a view model.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** names, layout, the synthetic data, how the references are stored, where the program lives under `samples/`.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- Text may rasterize slightly differently per system: use the tolerance that still catches a widget moved by a few pixels, and never raise it to pass.
- Software rendering in CI is slow: keep full-resolution renders to the few the item needs.

## How the owner will check it
Run the command in the summary, click through the screen, then run it again with the sample mod.
