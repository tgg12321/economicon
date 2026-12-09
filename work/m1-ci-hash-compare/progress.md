# Progress

## 2026-12-09 - Planned 9 tasks

`plan.json` holds the goal's nine *Done when* items verbatim as `outcomes`, and nine tasks whose acceptance
criteria together cover all of them.

**Why nine tasks and not six to eight** (`plan-goal`, step 3). The goal has nine *Done when* items, four of
them whole mechanisms of their own: the trail command, the comparing job in CI, a mod's section with the
`--json` summary, and the nightly benchmark workflow. Two more items are proofs that only a pushed throwaway
branch and a real CI run can give (the red hash comparison, the red nightly run), and each costs a session of
its own because it is a separate branch, a separate push and a separate run to read. goal.md's *Risks and
unknowns* also asks outright for "the decision spike, the command, the CI wiring and the nightly job as
separate tasks", for context size. Folding any pair of these would make a task no session finishes.

**Where the research sits.** goal.md's *Approach* step 1 asks for the decision record before any code, so T1
is a spike of its own: it settles the command's form, the trail's form, the inputs and the one input
`m1-acceptance` later changes - the choices that decide the shape of T2, T4, T5 and T7, and the ones that
would be expensive to reverse once CI is wired. The two other research questions that step names are not in
T1: how GitHub artifacts carry bytes between jobs and how a `push` trigger's filters behave on a new branch
are the first acceptance criterion of T4, which uses them, and the nightly job's comparison commit, runner and
trigger are the first criterion of T8 (`plan-goal`, step 6: a task that chooses a mechanism starts with the
research).

**Order.** T1 decides, T2 and T3 build the command and the number sections with the line-ending, culture and
coverage proofs, T4 wires CI and the comparing job, T5 adds the random and ID sections as the one-input proof,
T6 proves the comparison goes red, T7 adds the mod's section and the `--json` summary, T8 builds the nightly
workflow and T9 proves it goes red. T8 depends on nothing (it needs only `econ bench engine --against`, which
is on `main`), so it can move earlier if a CI queue blocks the trail lane.

**Files open to agents that tasks will change**, each with a one-line reason here when it happens:
`.github/workflows/*.yml` (T4, T8) and `src/Economicon.Core/PublicAPI.Unshipped.txt` (T7, only if the section
declaration is a new public type). No process file is needed by any task.

**Gates.** No task only re-runs a gate: `finish-goal` runs the full check, the adversary and CI once at the
end. The two measurements outcome 9 asks for are placed in the tasks that can take them - the full gate's time
before the goal's code in T2 and after it in T9, and the game repo's gate in T7, the task that changes the
engine's declared public surface.

**No question is parked.** Every choice this goal faces at planning time is named under goal.md's *Agents
decide* (the command, the trail's form, the inputs, section names and the fingerprint, the workflow layout, the
nightly job's runner and schedule, the deliberate lines and the deliberate slowdown, internal naming). The
three kinds that would be the owner's - loosening a budget or `--against`'s tolerance, recording a baseline, a
new package or a process file - are not reached by any task as planned; T8 and T9 say what to do if a run
forces one.
