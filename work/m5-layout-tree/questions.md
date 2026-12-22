# Questions for the owner

## Q1 (T1, 2026-12-22): Can the finished table work be merged before this step starts?
**Decision:** Merge the table work that is already waiting for you, so this step can build on it?
**Why it matters:** Until it is merged, the safety checks read its approved description as something this step
changed, and nothing here can be signed off.
**Choices:**
- **Merge the waiting table work now** (recommended): you merge what is already finished and green, and this
  step carries on as planned.
- **Start this step without it**: everything that needs the table would wait anyway, and the checks would
  still object.
- **Switch that check off for this one file**: only you may do that, and it would hide a guard that is doing
  its job.
**Recommendation:** The table work is finished, green and already waiting for you; merging it clears the
check and lets every step of this one proceed.

**Technical:** this branch was cut from `goal/m5-table-spike` rather than from `main`, so it carries that
goal's 36 commits, `work/m5-table-spike/goal.md` among them. `check.ps1`'s guard scan exempts only the
branch's *own* `work/<goal>/goal.md` (`Test-OwnGoalStatement`, scripts/check.ps1:265), so the spike's goal
statement counts as an owner-controlled file this branch changed and the guard scan is red. Nothing an agent
may do clears it: editing or removing the file is itself the violation, `quality/approved-exceptions.txt` is
owner-only and a branch that changes it is red for that reason, and dropping the spike's commits would both
rewrite history and remove the code this goal depends on. The fix is the spike's open pull request (#63,
"Huge tables that stay smooth") reaching `main`, after which merging `origin/main` here makes the branch
green. This was red before the planning commit: that commit touched only `work/m5-layout-tree/`
(`git show --stat ca0764f1`), and the three flagged files all come from the spike's commits.

**State of the check meanwhile:** `build` and the fast tests are green; the guard scan is the only failure,
with the one violation above and two public-API notes: `src/Economicon.Core/PublicAPI.Unshipped.txt` comes
from the spike's commits, and `src/Economicon.UI/PublicAPI.Unshipped.txt` is T1's own change, with its reason
in this goal's progress.md.

**Answer:** Merge the waiting table work now. The owner approved going with recommendations on 2026-12-22; the
table work is on `main` (c5d32241) and this branch already contains it, so the guard scan compares clean.

## A1 (T3, 2026-12-22): Owner review: players may size the interface from half to three times
**Question:** Is the player's interface-size multiplier limited, and to what range? (goal.md, *Agents decide*)

**Options:**
- **No limit at all.** Simplest, but a multiplier near zero gives a screen of nothing (a 25-unit row becomes
  no pixels at all and vanishes), and a very large one makes every panel wider than the window, with the
  layout permanently overflowing and no way back except a settings file the player cannot reach from a broken
  screen. Nothing in the conversion would catch either: both are legal ratios.
- **Half to three times (50% to 300%), checked where the scale is built** (chosen). The useful end of each
  side is where the two scales cancel: at 50% on a 4K display reporting 2, the net scale is 1, which is the
  1920x1080 screen this task lays out and the smallest the goal names; at 300% on a 1080p display reporting
  1, one 305-unit sidebar is 915 of the window's 1920 pixels, so a second panel barely fits beside it. Past
  either end a screen stops being usable rather than merely small or large. Both ends are the player's own
  multiplier, not the display's scale, which the same check bounds separately at 16 - far above any display's
  2 or 3, and there only to keep the ratio search from being handed a nonsense float.
- **A wider range, say a quarter to eight times.** Costs nothing to allow and would let a player with an
  unusual display go further, but every value inside it that is not usable is one a support question comes
  back about, and the layout has no way to tell a deliberate 8x from a mistyped one.

**Chosen:** 50 to 300 percent, as `UiScale.SmallestPlayerMultiplier` and `LargestPlayerMultiplier`, enforced
in `UiScale.Of` with an `ArgumentOutOfRangeException` naming the range. The multiplier is an integer
percentage rather than a float so that 1.25 is exactly 5/4 and the scale stays an exact ratio. Tested at both
ends (`Of_APlayerMultiplierAtEitherEndOfItsRange_IsAllowed`) and just outside both
(`Of_APlayerMultiplierOutsideItsRange_ThrowsNamingTheRange`).

**To change it later:** two constants and the two test cases that sit just outside them. Nothing else depends
on the numbers: the conversion itself works for any ratio. A game that wants its own range would clamp before
calling `Of`.
