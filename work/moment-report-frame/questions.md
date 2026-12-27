# Questions for the owner

## Q1 (planning, 2026-12-27): May this branch carry the last goal's work until you merge it?
**Decision:** Merge the finished speed measurement work now, or let the check keep flagging it?
**Why it matters:** Until it is merged, every session of this goal ends with the check red, whatever the
session built, and nothing can be handed to you as finished.
**Choices:**
- **Merge the finished work first** (recommended): you merge the speed measurements that are waiting for you;
  this branch then takes that copy and the check stops flagging it.
- **Let the check accept the older goal statement**: one line added to the list of things you have approved;
  the check then stops watching that statement.
- **Leave it red for this goal**: work goes on, every session ends red, and nothing can be handed to you as
  finished.
**Recommendation:** The first is one merge and keeps the check watching every goal statement; the second
switches that watch off, and the third leaves this goal unable to be handed over.

**Question:** The guard scan fails with `work/tool-speed-scenes/goal.md : owner-controlled file changed`.
This branch was cut from the tip of `goal/tool-speed-scenes`, whose pull request (#130, "The last speed
measurements") is open and unmerged, so the scan base - the merge base with `origin/main`, `c7650903` - holds
no copy of that file and it is in the changed set. `Test-OwnGoalStatement` (`scripts/check.ps1:341`) exempts
only the goal.md of the branch's own goal, which is why the same file raised nothing while the branch was
`goal/tool-speed-scenes` and raises a violation now. This goal's own statement is exempt: the branch holds
exactly one version of it and nothing has touched it since. Precedent:
`work/speed-test-isolation/questions.md`, Q1, the same guard rule, answered by putting the statement on
`main`.
**Options:**
- Merging #130 to `main` and then merging `main` into this branch takes that file out of the changed set
  altogether, and the guard goes on watching it for any later difference. The merge is the owner's; the merge
  into this branch is an agent's, in one commit.
- An approved-exception line for that one file and key silences it. That list is the guard's own, so only the
  owner writes it, and it would stop the guard noticing a real edit to that statement.
- Re-cutting this branch from `origin/main` with only this goal's own files would leave nothing to flag, but
  the branch is pushed, so it needs a force push: blocked outright by the workflow.
**What is blocked:** nothing of the work itself - every task of the plan can be built, tested, committed and
pushed. What is blocked is a green check: the guard violation is on the branch whatever a session does, so no
session can report green and `finish-goal` cannot hand over a green branch.
**To change it later:** either answer is one commit and costs nothing to reverse.

## A1 (T2, 2026-12-27): You merged the finished speed work, so the check stops flagging it
**Question:** Q1 above: the guard scan failed on `work/tool-speed-scenes/goal.md : owner-controlled file
changed`, because this branch was cut from the tip of `goal/tool-speed-scenes` while its pull request was
open.
**Chosen:** The owner took the recommended option: #130 is on `main` (`origin/main` now holds
`68d3d146 test: check the reverted public API over the part of the repo it proves`), so the merge base with
`origin/main` holds that file and it is no longer in the changed set. `scripts/check.ps1` on this branch is
green, guard scan included, with no exception line written and nothing of the guard's own lists touched.
Q1 needs no further answer.
**To change it later:** nothing to undo; the guard goes on watching that statement for any later difference.
