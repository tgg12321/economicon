# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baseline on the owner's PC, the byte-form measurements, the gate in `../tradegame-game`, and CI
green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T3, T4, T8, T9), as `m1-rng-ids` and `m1-fixed-math` did (their A1). (b) Tests that reach into the sibling
repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that checkout, and
the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): The speed scenario gets its stored baseline once it has its finished shape
**Question:** goal.md's *Approach* puts a first version of `hash-load` in `EngineSuite` during the spike (T1),
so the NativeAOT job reaches the hashing code. The scenario only reaches the shape *Performance* defines in
T4 (a table store written and hashed, plus an unwritten store). When is its baseline recorded?
**Options:** (a) Only in T4, on the final shape. Between T1 and T4, `econ bench engine` on the owner's PC
reports `hash-load` as having no baseline on this branch; tests that run the whole suite give it a baseline
in their own temporary file, as they do for the other scenarios. (b) Record one in T1 and again in T4: the
second is re-recording an existing baseline, which goal.md leaves to the owner, and the first measures a
shape nobody keeps.
**Chosen:** (a). The byte-form option prototypes T1 measures are throwaway code under git-ignored
`tmp/t1/` and are not committed; only the first `hash-load` and its package wiring are. If a check turns out
to need a committed baseline for every engine scenario before T4, T1 parks that as a question instead of
recording.
**To change it later:** Nothing to redo; a baseline can be recorded at any commit.

## A3 (plan, 2026-12-09): The closing checks are spread over the steps, with no step of their own
**Question:** Item 8 of *Done when* (the full check here and in the sibling game repo, CI, the NativeAOT
proof, the determinism analyzers) is a list of gates. The planning rules allow no task that only re-runs
gates, because `finish-goal` confirms the full check and CI once at the end. Where is item 8 proven?
**Options:** (a) Fold each part into the task that causes it: the NativeAOT proof into T1, the three-machine
CI into T1 and T3, the sibling-repo gate, the gate times and the analyzer clause into T9, the last task;
`finish-goal` confirms the full check and CI. (b) A tenth task that re-runs every gate, as `m1-rng-ids` had
(its T18): a whole session for no new behavior.
**Chosen:** (a).
**To change it later:** Nothing to redo; the gates can be run again at any time.

## A4 (plan, 2026-12-09): Steps that need the world and schedule work start out marked as waiting
**Question:** T5 to T9 need `m1-world-schedule` on `main`, and at planning time that branch holds only its
goal. goal.md has each such task merge `origin/main` and mark itself blocked if the work is not there. Should
the plan mark them now?
**Options:** (a) Set `blocked_by` to "waits on `m1-world-schedule` reaching main" at planning: it is true
today, the autopilot skips them without spending a session to find out, and goal.md's *Clearing a wait* rule
clears it at orientation once the work is on `main`. (b) Leave them unblocked: the first session to reach T5
merges, finds nothing and marks it, at the cost of that session.
**Chosen:** (a). This is a wait on another lane, not on the owner: status stays `on-track` while T1 to T4
are workable and becomes `slowed`, not `stuck`, if only waiting tasks are left.
**To change it later:** Nothing to redo; `blocked_by` is cleared by the next session's orientation.
