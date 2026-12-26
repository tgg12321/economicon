# Questions for the owner

## A1 (T5, 2026-12-25): Owner review: The yard becomes a mod's screen, so a plain game has four
**Question:** Where should the yard screen and the buttons that open it live, now that they show with no mod
loaded?
**Options:** Leave the yard in the game's own pack and hide a button whose screen no pack declares - but the
game's pack does declare the yard, so its button would still show on every screen, which is the fault.
Move the yard screen and its four buttons into a sample mod, which is how the sample code mod already adds
its own screen and its own button to another pack's screen.
**Chosen:** Move them into a sample mod. It is what the goal asks for in plain words ("the yard's button only
when a loaded mod provides that screen"), it needs no engine change, and it leaves the game's own pack with
the four screens the goal counts pictures of. The consequence is that the workshops the renderer draws are
only reached with that mod loaded; the renderer itself is untouched.
**To change it later:** Moving the screen and its buttons back into the game's pack, one file, no code.

## Q1 (T1, 2026-12-25): Can the finished screen-panel work be merged first?
**Decision:** Shall I carry on with the checks red on one line until the screen-panel work reaches the main copy?
**Why it matters:** Until then every automatic check on this work reports a fault it cannot clear, so a real fault of this work's could hide behind it.
**Choices:**
- **Merge the finished panel work first** (recommended): You merge the screen-panel work that is already finished, and the next check on this work comes back clean.
- **Carry on and look past that one line**: Work goes on as planned, but every check reports a fault that is not this work's, and a new one is easy to miss among them.
**Recommendation:** The panel work is finished and reviewed already, so merging it costs you one step and leaves every later check on this work clean.
**Question:** Can `goal/panel-look` be merged to `main`, so the guard scan stops failing on
`work/panel-look/goal.md` for this branch?
**Context:** This branch starts from a merge of `goal/panel-look` (f9f3024e), which brings
`work/panel-look/goal.md` with it; `origin/main` is still at 32dc98e0 and does not have it. `check.ps1`
exempts only the branch's own goal statement (`Test-OwnGoalStatement`, scripts/check.ps1:276), so the file
reads as an owner-controlled file changed and the guard scan is red. `git diff --stat main...HEAD` shows it
arrived with that merge, before any commit of this goal.
**Options:** Merge panel-look to main: the scan base then already holds the file, the violation goes away with
no change to this branch, and merging a pull request is the owner's in any case. Approve a line for it in
`quality/approved-exceptions.txt`: that file is the guard's own list and needs the owner too, and the
exception would outlive the reason for it. Delete the file on this branch: never - it is the owner's goal
statement, and the guard is right to refuse it.
**Answer:** _(owner)_
**No longer blocking (2026-12-26):** `main` now carries the panel work (origin/main at 9d6901d8), so the scan
base holds that goal statement and the guard scan is green with no change to this branch. Nothing to answer.
