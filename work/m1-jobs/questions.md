# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baselines on the owner's PC, `diag-load` against its stored baseline, the gate in
`../tradegame-game`, and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine, the processors allowed and what else was
running in progress.md (T1, T4 to T7, T9, T10), as `m1-rng-ids` and `m1-fixed-math` did (their A1). (b) Tests
that assert a real time or reach into the sibling repo: they fail on CI runners and on a busy PC, and the epic
says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): The spike keeps its notes and numbers; its throwaway code is not kept
**Question:** goal.md asks for a spike before the public scheduler. What does it leave in the repo?
**Options:** (a) Its decision records and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t1/`, not committed, as in `m1-rng-ids` (its A2) and `m1-fixed-math`. (b) Commit the
prototype: code nobody asked for, kept green from then on and replaced one task later by the real scheduler.
**Chosen:** (a).
**To change it later:** Nothing to redo; the prototype can be rebuilt from its record.

## A3 (plan, 2026-12-09): Tasks waiting on other lanes are planned unblocked and check main when they start
**Question:** T8 to T10 need other children on `main`, and none is there today. Are they marked blocked now?
**Options:** (a) Leave `blocked_by` empty and put them last by `depends`; each starts by merging `origin/main`
and marks itself blocked with "waits on `<child>` reaching main" only if the child is still missing, which is
the rule goal.md states (*Waiting on other lanes*). A later session that finds such a mark fetches and clears
it once the child has landed. (b) Mark them blocked at planning: by the time T1 to T7 pass the children may
have landed, and nothing but an owner's answer clears a `blocked_by` in the normal flow, so the goal could sit
stuck on a wait that is already over.
**Chosen:** (a).
**To change it later:** Nothing to redo; it is one field in plan.json.

## A4 (plan, 2026-12-09): The final gate is confirmed at finish; only its two extra parts sit in a task
**Question:** The *Gates* item asks for the full check here, the full check in `../tradegame-game`, CI on the
goal branch and a clean build under the six determinism rules. Which of these is a task?
**Options:** (a) The full check here and CI are confirmed once by `finish-goal`, as the planning rule says (no
task that only re-runs gates); the two parts `finish-goal` does not cover, the sibling game repo's check and
the six-rules build after `m1-determinism-analyzers` lands, are acceptance criteria of the last task, T10.
(b) A gate-only task at the end: a whole session that builds nothing.
**Chosen:** (a).
**To change it later:** Nothing to redo.
