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

## A5 (T3, 2026-12-23): Owner review: Macs check the lines by drawing, not by the picture tests

**Question:** The task asks for the line pictures to be checked inside the gate on Windows, Linux and macOS.
A Mac builds a drawing device only on a program's own main thread, where no test runs, so its gate already
leaves every test that needs one out. How is a Mac to check the lines?

**Options:**
- Check them on Windows and on both Linux machines, and have the Mac check its drawing through the small
  program built for exactly that, which already runs on every machine after the gate. It draws a line right
  across the picture and reads every pixel of every row back, inside the line and outside it. If a Mac drew
  lines wrongly, that step would go red.
- Run no line check on a Mac at all. Nothing would catch a Mac that drew lines wrongly until someone ran the
  game on one.
- Change how the Mac's gate works so that it can make a drawing device. That is the settled answer to an
  earlier question of yours, and reopening it is a piece of work of its own, not part of this one.

**Chosen:** the first. The full picture checks, twenty-three of them, run on three of the four machines, and
the fourth proves it draws lines at all and gets every pixel of them right. Nothing is left unchecked
anywhere; what a Mac checks is smaller.

**To change it later:** if a Mac ever gets a gate that can draw, the same picture checks would simply start
running there too; nothing would have to be rewritten.

## A6 (T3, 2026-12-23): Lines have hard edges, like everything else drawn today

**Question:** A sloping line is drawn out of whole pixels, so its edge is a staircase rather than a smooth
line. Should lines be smoothed?

**Options:**
- Leave them hard, as every other thing this engine draws is. The whole picture then looks of a piece, and
  the line costs nothing extra.
- Smooth them. A slope would read more cleanly, especially a thin one, at the cost of a little work for the
  graphics card on every line and of lines looking smoother than the text and panels beside them.

**Chosen:** leave them hard. Nothing else in the engine is smoothed yet, and a chart whose lines were the one
smooth thing on the screen would look odd next to the rest.

**To change it later:** the smoothing would go in the one small program that colours a line's pixels, which
already has everything it needs to work out how far a pixel is from the line's edge. No other part changes.
