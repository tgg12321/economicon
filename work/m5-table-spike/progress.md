# Progress

## 2026-12-21 — Planned 8 tasks

`plan.json` holds the goal's eight *Done when* items as its outcomes, copied verbatim, and 8 tasks whose
acceptance criteria trace back to them.

**Why 8.** The goal has eight *Done when* items and each is a coherent piece of behavior one session can
finish: the tree and the row source (T1), virtualization (T2), cell text (T3), change tracking (T4), the draw
list (T5), sorting (T6), the `table-load` scenario with its budget and first baseline (T7), and the handover
record with the game repo's gate (T8). Nothing needed splitting and nothing needed merging, so the plan is one
task per item and sits inside the 6 to 8 the skill asks for.

**Where the recurring pieces went.** Each mechanism carries its own decision record as its first acceptance
criterion, measured at the `table-load` size, because the skill folds a record into the task whose behavior it
proves: widget storage in T1, how visible rows are found in T2, text caching in T3, change tracking in T4, the
draw list's shape in T5, the sort method and the full-re-sort-against-reused-order comparison in T6. The
scenario, its allocation test and its first baseline are one task (T7) because a baseline may only be recorded
once and the scene must be whole before it is: recording at T5 and changing the scene at T6 would mean
re-recording, which is the owner's. T8 is small but stands on its own: it is the only task that can write what
`m5-layout-tree` keeps or replaces (it needs T7's numbers) and the only one that runs the other repo's gate,
which `finish-goal` does not cover.

**Why no spike of its own.** *Risks and unknowns* names the 1 ms budget and the cost of a full re-sort. Both
are proved inside the tasks that use the answer: the sort comparison is measured on 10,000 rows in T6, and the
whole budget in T7. Neither could stop the goal before it starts — a miss is parked with its measurements
while the other tasks go on (goal.md, *Performance*) — so neither earns a task before the behavior exists.

**Order.** T1 builds the tree, the row source and the fixed-advance test font; T2 and T3 both stand on it and
are independent of each other; T4 and T5 both stand on cell text; T6 stands on virtualization; T7 needs all of
T4, T5 and T6; T8 needs T7. Every task leaves the repo green and the table more useful than before.

**Files the plan expects to change outside `src/` and `tests/`.** `src/Economicon.UI/PublicAPI.Unshipped.txt`
(T1, T5, and T3 if `Fixed64` gains a `TryFormat`, which would also touch
`src/Economicon.Core/PublicAPI.Unshipped.txt`), and `benchmarks/baselines.jsonl` by appending one line (T7).
Each is the agent's to make with a reason in progress.md under the workflow's *Settings and test changes are
yours, with a reason*. No process file is touched and no new project is added, so the shared solution filters
stay as they are.
