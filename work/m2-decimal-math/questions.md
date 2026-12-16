# Questions for the owner

## A1 (T9, 2026-12-15): The speed check's starting point is recorded once, after all the functions work
**Question:** The goal's plan says the bench task follows the first working function, but the two scenarios
call every function, so a scenario built early would have its recorded starting point rewritten by each later
function. Which comes first?
**Options:** (a) Build the scenarios early and re-record their starting point as functions are added: matches
the plan's order literally, but re-recording a recorded baseline is the owner's decision, so every later task
would have to ask him. (b) Measure each function's own time in its own task, in Release on the owner's PC, and
build the scenarios and record their starting point once, when all 18 functions exist: the measurements still
arrive as early as (a) - from the fourth task on, including `Pow`, the one the budget risk is about - and
nothing is ever re-recorded.
**Chosen:** (b). Every function task from T4 on reports its per-call time in progress.md against the
provisional 63 ns a call, so a function that presses the budget shows up as soon as it is written; T9 then
builds both scenarios and commits their first baselines. This keeps "measure early" and leaves
`benchmarks/baselines.jsonl` with exactly the one write goal.md grants ("the first baselines of the two
scenarios for the owner's PC only").
**To change it later:** nothing built is thrown away; the scenarios would simply be written earlier and their
baseline committed again at the end, which needs the owner.

## Q1 (T1, 2026-12-15): Can you mark this goal approved on the shared copy of the plan?
**Decision:** Will you set this goal to approved on the shared copy, so the checks stop flagging it?
**Why it matters:** Until you do, every session of this goal ends with a failed check that nobody can fix
from the work branch, so a real failure could hide behind it.
**Choices:**
- **You approve it on the shared copy** (recommended): a one-line change on your side; the checks go quiet
  and this goal can be worked unattended again.
- **Leave it and let the warning stand**: work can go on, but every session finishes on a red check and the
  real failures get harder to see.
**Recommendation:** The checks exist so an unattended agent can tell working code from broken code; a
permanent red check on this branch takes that away for the whole goal.
**Question:** The goal statement was approved by a commit on the goal branch instead of on `main`, so the
guard scan reports it as an owner-controlled file changed on the branch. Can that approval be landed on
`main` (the branch then takes it by merging), or should the goal run with a red guard scan?
**Context:** `scripts/check.ps1` reports `[FAIL] guard scan` with
`work/m2-decimal-math/goal.md : owner-controlled file changed (the owner's goal statement)`. The branch is
clean and the plan commit does not touch goal.md; the only change is `953f46de docs: approve goal
m2-decimal-math` (owner, 2026-12-15), whose whole diff is `- **Status:** draft` to `+ **Status:** approved`.
`check.ps1:243-256` (`Test-OwnGoalStatement`) exempts a goal statement the branch itself introduced, but
`origin/main` already has `goal.md` at the merge base (`7fe5d625`), and its copy still says `draft`, so "any
difference from main is a change" applies and the scan is red. The hook's own comment states the intended
flow: "the owner amends a goal on main; the branch takes that copy by merging". Nothing an agent may do fixes
this: editing goal.md needs the owner and would un-approve the goal, and pushing to `main` is blocked.
**Options:** (a) The owner commits the one-line approval on `main` and pushes; this branch merges `main` and
the scan goes green, with no history rewritten and the approval preserved. (b) The owner approves a line in
`quality/approved-exceptions.txt` for this path; the scan goes quiet but so does the guard for the goal
statement for the rest of the goal. (c) Run the goal with a red guard scan; the stop gate lets a repeatedly
red state through, but a genuine guardrail failure would be indistinguishable from this one.
**Answer:** (a), done by the orchestrator 2026-12-15: the owner approved this goal in session; the approval commit is now on main (2cd2d022) and merged here.
