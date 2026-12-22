# Idle game acceptance: long runs, budgets and the proof that the engine is ready

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m7-sample-game
- **Repo:** economicon

## For the owner
**Name:** Long runs and the full proof
**Summary:** The last step: bots play the idle game for a million ticks, every engine part is shown to be used, and the speed limits are measured on your PC once it is free. The result says plainly whether the engine is ready for a real game.
**You'll get:**
- Bots that play a million steps without a fault
- A plain list of what is ready and what is not
- The final speed check, when your PC is free

## Why
Child 6 of the epic: the *Done when* list of M7, and with it the engine design's last milestone.

## Dependencies
Every other M7 child and `m5-acceptance`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Every subsystem is used:** the table in the sample's readme names each engine subsystem of design section 3 with the place the game uses it, and a test fails when a public engine assembly is neither referenced nor listed with a reason.
- [ ] **Several players' machines agree:** four in-process peers play the idle game with bots and end on one hash, with and without the mods.
- [ ] **The nightly run exists:** 1,000,000 ticks over 16 seeds with every invariant on, split across jobs. A short version runs with the slow tests.
- [ ] **Failures are useful:** a planted invariant failure in the idle game gives a bundle that reproduces it with one command.
- [ ] **The epic's list is answered:** each item with its test or report, or "open" with the reason; the summary ends with what a game author still lacks.
- [ ] [held] The 1,000,000-tick soak passes, and the epic's budgets are met on the owner's PC with baselines recorded.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the usage table and test, peers, nightly soak, planted failure, evidence table, fixes for what breaks an item.

**Out:** new mechanics or features; loosening any number to pass.

## Decisions already made
The *Decisions already made* of `work/m7-sample-game/goal.md` hold. The ones that shape this goal:
- The soak in CI runs on hosted machines, so the pause on the owner's PC does not hold the nightly job itself.
- The budget for catching up on time away is proposed here from a measurement and logged as "Owner review:".

## Approach
The evidence table first, then the usage test, peers, the nightly job, the planted failure, and the held runs last.

## Performance
The budgets in `work/m7-sample-game/goal.md`, *Performance*, unchanged.

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
The peers item runs with both example mods.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** how the soak is split, how the usage table is checked.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- A million ticks may find an overflow in the game's curves: fix the curve data, never the invariant.

## How the owner will check it
Read the summary's ready and not-ready list.
