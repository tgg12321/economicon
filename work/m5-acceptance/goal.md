# UI acceptance: every promise of the UI milestone shown together

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** The full proof on every system
**Summary:** The last step of the screens milestone: every promise is checked together on Windows, Linux and Mac, and the big sample screen is measured on your PC once it is free for speed runs.
**You'll get:**
- One report showing every promise kept or still open
- Nightly checks that catch a slowdown
- The speed check on your PC, when you free it up

## Why
Child 15 of the epic: its *Done when* list, proved end to end.

## Dependencies
Every other M5 child; `m4-frame-bench` for the suite, the heaviest tick and the hitch count.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **`ui-frame-load` exists** in the presentation suite with the shape the epic gives it, and a small functional run completes with 0 bytes per frame and only visible rows laid out and drawn.
- [ ] **End to end by widget ID** on all three systems: the sample screen and each developer tool (console, inspector, plots, profiler view, tunables, time controls, replay scrubber) driven through the control API in one CI test.
- [ ] **A mod end to end:** `TestMod.Presentation`'s view model, widget, screen, tools panel, style class and bench scene all work together with no engine file naming it.
- [ ] **Nightly rows:** every UI scene completes with 0 bytes per frame, CPU time judged against the runner's own baselines, GPU time reported only.
- [ ] **The epic's list is answered:** a table in the summary gives each *Done when* item of the epic with its test or report, or "open" with the reason.
- [ ] [held] **144 fps with a 10,000-row table** on the owner's PC: 99th percentile <= 6.9 ms, no frame over 13.9 ms, hitch count 0, at least 10,000 frames, with its baseline recorded.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the full-size scene, its regression check, nightly rows, the end-to-end tests, the evidence table, fixes for what the proof finds broken.

**Out:** new UI features; loosening any number to pass.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- The held item is judged only in a quiet window on the owner's PC.
- A defect found here is fixed here when it breaks an item of the epic; anything else is a follow-up.

## Approach
The evidence table first, to find the gaps; then the end-to-end tests, the scene, the nightly rows, and the held run last.

## Performance
`ui-frame-load`: 99th percentile <= 6.9 ms, no frame over 13.9 ms, hitch count 0, 0 bytes per frame. Regression limits as the epic states (10 % on the median, 25 % on the 99th percentile).

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
The mod item above is the milestone's moddability proof.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** test structure and how the evidence table is produced.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- The held run may miss its budget; then it is reported as missed with a breakdown, and the budget stays.

## How the owner will check it
Read the table in the summary, then run the commands listed in the epic's own check list.
