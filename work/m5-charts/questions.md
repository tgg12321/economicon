# Questions for the owner

Nothing is waiting on you. The entry below is a decision that was taken and carried on with, for you to
review at the end.

## A1 (planning, 2026-12-22): Owner review: a chart keeps its own history, and only what it sees go by

**Question:** Where does a chart's history live, when a publication is a whole copy and 16 series of 100,000
points would be copied every tick?

**Options:**
- Publish the history with the data. Every tick copies 1.6 million points for the frame thread to read: the
  cost the goal's budget cannot carry, and the reason the epic ruled it out.
- A fixed ring on the presentation side, appended to from each publication whose tick is newer than the last
  point's. Nothing is copied per tick; the chart holds its own memory, counted in T6.

**Chosen:** the ring, as goal.md's *Approach* recommends. A publication the frame thread skipped leaves no
point, so at high simulation speed a chart samples ticks rather than recording every one of them. Each point
carries the tick it came from, so spacing on the axis stays true across the gaps. A game that needs every
tick, or a history from before the screen opened, fills the ring in one call (T1, T7). A chart's history is
presentation state: never saved, hashed or sent to the simulation, so it starts empty after a load unless the
game fills it.

**To change it later:** recording every tick instead would mean publishing the history or giving the
simulation a second path to the presentation side, which is a change to the publication mechanism and to the
budget, not to chart code.

## A2 (T1, 2026-12-23): A chart's oldest fraction of a pixel column is held but not drawn

**Question:** A group of points keeps its own boundaries while the window scrolls, so the oldest group is
part way out of the window. Does the chart draw it, or leave it out?

**Options:**
- Draw it. Its lowest and highest values may come from points the chart no longer holds, so a peak could stay
  on screen after the data behind it has gone, and nothing would say so.
- Leave it out until it is whole. At most one group - less than one pixel column of a plot - of the oldest
  history is held but not drawn.

**Chosen:** leave it out. A chart is at most one pixel column short at its oldest edge, which no player can
see, and in exchange every point drawn is a point the series really holds, which is also what lets a test
prove the running reduction and a full pass agree exactly.

**To change it later:** drawing the part-way-out group would mean reading its points back from the ring
whenever one leaves, which is bounded work but not free; nothing above the series would change.

## A3 (T2, 2026-12-23): Axis numbers are plain digits, and thinning keeps the top and bottom ones

**Question:** How are the numbers beside a chart written, and which of them go when they will not all fit?

**Options:**
- Plain digits, as many decimal places as the spacing between the numbers needs, written the same way in
  every system language. Long for very large amounts (a debt of two and a half trillion is thirteen digits).
- Shortened amounts ("2.5M", "1.2bn"). Shorter to read, but the suffixes are words the game would have to
  choose and translate, which is content, not engine behaviour.

**Chosen:** plain digits. The suffixes a number is shortened with are text a game writes, so a chart that
invented its own would be making a design decision; a game that wants them can format its own axis later.
When the numbers will not all fit, every second, fifth or tenth of them is kept rather than keeping whichever
happens to clear the last one, so the gaps stay even; and where a wider spacing divides the numbers exactly,
it is taken so that the top and the bottom of the range are always among the ones shown. The chart reports
how many it dropped.

**To change it later:** shortening would be a formatting choice handed in from outside the axis, which is a
parameter and a few lines; nothing above the axis would change.

## A4 (T2, 2026-12-23): An axis refuses a range it could not label honestly

**Question:** What does an axis do with a range no reader could use, such as a window of one unit around a
number with twenty digits?

**Options:**
- Refuse it, saying what was wrong. The numbers a game shows stay far inside the limit.
- Show it anyway. The ticks would then be closer together than the numbers themselves can tell apart, so the
  chart would print the same number several times down the side and the same value twice.

**Chosen:** refuse it, with a message naming the range, and a test for each refusal. The limits are an amount
beyond a sextillion and a range narrower than about one part in a thousand million million of its own size.

**To change it later:** showing more would mean holding the numbers in a wider form than the engine's, which
is a change to the whole presentation path, not to the axis.
