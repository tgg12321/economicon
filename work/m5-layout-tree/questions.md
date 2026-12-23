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

## A2 (T5, 2026-12-22): Containers scroll up and down only, not sideways
**Question:** Should a scroll container scroll along both axes, or only vertically?
**Options:** Both axes, which means a container has two offsets, two clamps and a wheel that can move either,
and nothing in this goal or the table scene scrolls sideways. One axis, which is what every screen the goal
names needs: a list of rows that runs past its container.
**Chosen:** vertical only. A scroll container is a column that moves its children back by one offset. The
placing code underneath (`FlexibleLayout.MovedBack`) already moves either axis, so a sideways-scrolling kind
is a kind and a second offset away, with no change to how clips or hit testing work.
**To change it later:** add the kind and a second offset array; `ClipOf`, the drop check and `WidgetUnder`
need nothing new, because they already work from a container's content box.

## A3 (T5, 2026-12-22): Wheel scrolling is proved in two halves, each in its own test suite
**Question:** Where is "injected wheel input moves the content by a wheel step" proved, when the layout tests
run without a window?
**Options:** Move the UI tests onto the platform layer so one test can inject a wheel event at the window and
read a widget's rectangle, which makes every layout test depend on a window and contradicts the goal's own
decision that layout and hit testing need no window. Or prove it in two halves: the platform suite already
proves an injected wheel event arrives as a notch count on the input state, and the UI suite feeds that same
notch count to the container and checks the rows moved.
**Chosen:** two halves. `MouseInputTests` (platform) covers injection to notches and
`ScrollContainerTests.ScrollByWheel_*` covers notches to moved rows, in both directions and past the end of
the content. The step in logical units is the caller's, as the goal says engine numbers are passed in until
themes supply them.
**To change it later:** one test in whichever suite ends up owning a screen with a real window; nothing in the
engine changes, because the notch count is the same number on both sides of the join.

## A4 (T5, 2026-12-22): Owner review: the stored table-scene baseline predates clipping and now reads high
**Question:** Is a third more time on a typical frame of the table scene the right price for testing every
entry against its clip?
**Options:** Keep the test and the honest number: the scene's typical frame goes from 6,800 ns without the
test to 8,600 ns with it, against a budget of 50,000 ns, 0 bytes allocated and the slowest frame still inside
its budget. Or let the renderer cut everything and write rows no one sees, which would put 10,000 rows on the
list instead of 60 and cost far more. Or spread the test over every widget that writes, which is the same work
in many places and cannot be proved once.
**Chosen:** keep the test in the draw list. The scenario passes every budget it carries, so nothing is red,
but its stored baseline of 6,500 ns was recorded before clipping existed and the comparison now reads +32 %,
past its 10 % tolerance. Re-recording a baseline is the owner's decision and every timing on his PC is held
for the goal's last task, so the number is recorded and nothing was changed to quiet it.
**To change it later:** nothing in the code; the baseline is re-recorded with the rest of the held
measurements, or the owner asks for the clip test to move.

## A5 (T7, 2026-12-22): The caller tells the drawer which font the interface's text is in

**Question:** Where does the font number come from when the drawer writes a glyph run?

**Options:** (a) The caller passes it to `UiDrawer.Draw`, which passes it on to `TextDrawer`. Simple, and it
matches how a view already picks a font for anything else it draws, but every run of a frame is in one font.
(b) Put the font on `UiGlyphRun`. A run could then choose its own font, but the draw list is written by the
layout pass, which has no fonts in it: the widget tree would have to carry font numbers, and the list would
grow a field nothing in the goal fills.

**Chosen:** (a). The goal's interface is one font (goal.md, *The table*), nothing in the widget tree names a
font today, and the drawer is where a second font would be cheapest to add later.

**To change it later:** add the field to `UiGlyphRun`, fill it where the draw list is written, and read it in
the drawer instead of the parameter. The drawer already issues a `TextDrawer.Draw` per run, so no batching
changes.

## A6 (T7, 2026-12-22): The refill picture test empties the glyph store outright instead of overflowing it

**Question:** How should the picture test force the glyph atlas to refill?

**Options:** (a) Call the atlas's own public `Clear()`, which evicts every glyph, counts a refill and marks the
pages as needing the GPU again - exactly the state an overflow produces, in one call. (b) Engineer an
overflow: draw enough distinct glyphs at a large enough pixel size to fill both pages. That is the path a real
frame takes, but it depends on the test font's glyph sizes and the atlas's packing, so the test would break
whenever either changed, for reasons that are not the behaviour it is about.

**Chosen:** (a). The behaviour under test is "after the glyphs are gone, the next frames draw the same picture
without reading the cell texts again", and `Clear()` is the deterministic way to put the atlas in that state.
`presentation:text-load-refill` already exercises the overflow path under load, and
`TextDrawerRefillTests` covers the drawing side of an eviction.

**To change it later:** nothing in production code; the test would pick its glyphs and pixel size to overflow
instead of calling `Clear()`.

## A7 (T7, 2026-12-22): Owner review: the display scale belongs to the host, not to the offscreen target

**Question:** Where does an offscreen host's display scale live - on `GameHost`, or on `OffscreenTarget` and
`IRenderer.CreateOffscreenTarget`?

**Options:** (a) On `GameHost`, as a constructor parameter, with `WindowTarget.DisplayScale` reading the real
display when there is a window. The scale is a property of the display the frame is for, which is what the
host knows; a render target is pixels, and every other consumer of an offscreen target (meshes, text,
pictures) has no use for a scale. A windowed host plus a scale of its own is refused, so there is one answer
per frame. (b) On the target, so anything holding a target can ask. That puts a user-interface number on a
render primitive, forces every `CreateOffscreenTarget` caller to pass one (the render tests make dozens), and
leaves two sources of truth when a window is involved.

**Chosen:** (a). It keeps the render layer about pixels and makes the host the one place a frame's scale comes
from, which is also what the tests read.

**To change it later:** the scale would move to `CreateOffscreenTarget` and `OffscreenTarget`, the host would
read it off the target instead of holding it, and the refusal for a window plus a scale would go away. That is
a public API change in two assemblies, so it is worth the owner's eye now.
