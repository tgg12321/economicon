# Inspector and profiler: look at any entity, table, definition, metric and timing in the running game

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Looking inside the running game
**Summary:** More in-game tools: browse everything the running game holds, see where each piece of data came from, plot any number over time, and see which part of the game takes the time. It stays usable on tables with a million rows.
**You'll get:**
- Browse any entity or table in the running game
- See which mod set each value
- Charts of any number over time
- A view of what is taking the time

## Why
Child 12 of the epic and most of design section 9's in-game visibility.

## Dependencies
`m5-devtools-console` and `m5-charts` for the tools; the downsampling task needs only `main`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Old metric data takes fixed memory.** Each series uses the same memory after 1,000 and 1,000,000 ticks: older points are merged, keeping minimum, maximum and average. Reports built from them stay correct, shown by tests, and the result is the same on every machine.
- [ ] **World inspector.** It shows an entity's components, a 1,000,000-row store a page at a time, a def with the pack each field came from, and an inspector view a module registers through `IModule`.
- [ ] **Never from live state.** Every query is answered at a tick boundary, while paused too; a test shows the frame thread reads no sim state and never waits.
- [ ] **Plots** of any registered metric, several at once, updating live.
- [ ] **Profiler view:** systems grouped by module with tick times, frame passes with theirs, and captured hitches with their zones in development builds; release builds show system timing only.
- [ ] **Mods.** `TestMod`'s store, metric, systems and inspector view appear in the tools, and `TestMod.Presentation` adds a panel, with no engine file naming them.
- [ ] All tools are driven by widget ID in a test without graphics; a warmed frame with them open allocates 0 bytes.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** metric downsampling in the headless diagnostics; inspector, plots and profiler view in `Economicon.DevTools`; inspector views through `IModule`.

**Out:** editing state from the inspector; saving plots; GPU timing beyond what the frame report has; new metrics.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- The downsampling is headless and can be built first, before any UI exists.
- Queries use the existing state-query API; the tools get no private way in.

## Approach
Downsampling first (it needs only `main`). Then the inspector over state queries, plots on `m5-charts`, the profiler view, the module views and the proofs.

## Performance
| Scenario | Budget |
|----------|--------|
| Inspector paging a 1,000,000-row store, 32 plots, profiler view of 200 systems, over `table-load` with the heaviest tick | 99th percentile <= 6.9 ms, no frame over 13.9 ms |
| A metric series | the same memory after 1,000 and 1,000,000 ticks (a count) |

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
Everything a module registers shows up through the same registries as the engine's own.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the merge factor and how many levels are kept, page sizes, the shape of an inspector view, how plots are picked.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- Existing run reports read these series: changing their storage must keep every report's values where no merging has happened.

## How the owner will check it
Open the tools in the sample, browse the big table, open a definition and see which pack set each value.
