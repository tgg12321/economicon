# Progress

## 2026-12-16 — Planned 10 tasks

Ten tasks, over the usual eight, because the goal's eight *Done when* items each hold behavior in a different
part of the engine and none of them collapses into another: the two storage kinds (T2, T3) are separate code
with separate byte forms, and the world read, the field image, the printing and refusals, the saves, the tier A
module and mod, and the cost budget (T5 to T10) each touch a different assembly and a different set of tests.
The small items were folded in where they belong rather than given their own task: the special-value and
snapshot round trips sit together in T4; the assertion and publication refusals ride with the printing in T7;
the bench measurement and the first baseline ride with the allocation tests in T10.

T1 is a spike of its own, which the planning rules allow only when the risk could stop the goal. It is exactly
that here: goal.md's *Approach* step 1 calls for the experiment first and says to stop and park if either half
fails, and *Risks and unknowns* names the float rule in tier L engine code as the top risk. T1 keeps nothing in
`src/`; it answers three questions the later tasks build on (holding decimal bits in a tier L assembly, tier A
arithmetic repeating across runs and thread counts, and which untiered assembly the formatting and colour
arithmetic will live in).

**The three `[waits]` goals are already on `main`.** goal.md's *Dependencies* text was written before they
landed. Checked this session: `m2-multi-peer-checks` finished at `b74a253e`, `m2-queries-watches` at
`22d6d6e3`, `m2-saves` at `cef2a311`, and this branch sits exactly at `origin/main` (`5e3982d7`), with
`git merge-base --is-ancestor HEAD origin/main` true. So goal.md's blocking rule is satisfied for every item,
no task carries a `blocked_by`, and the session-start refusal (T5), the `econ inspect` printing (T7) and the
saves and migration (T8) are planned as ordinary tasks.

Files outside `src/` and `tests/` the tasks will change, each named in the task with its reason to be written
here when it happens: a project's public API file (T5), a new table byte-form golden (T2), the report.json
golden and format doc (T5), the field image golden and format doc (T6), the state query format doc (T7), and
`benchmarks/baselines.jsonl` only if T10 adds a bench scenario. No task needs a process file.

No questions parked; nothing in the goal is left to the owner that he has not already answered (the decimal
math question went to its own goal on 2026-12-14).
