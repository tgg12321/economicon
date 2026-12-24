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

## A7 (T4, 2026-12-23): A chart works out everything it draws from the box the layout gave it

**Question:** Where should a chart work out its plot, its axes and its labels - when the screen is laid out,
or when the frame is drawn?

**Options:** The tree could give a chart a turn during the layout, as it gives one to a table, and the chart
could keep what it worked out until the next layout. Or the chart could be a plain leaf of the tree that
takes its box like any other widget and works everything out as the frame is written.

**Chosen:** the plain leaf. The goal asks for no special case for charts in the layout or the hit testing,
and this is what gives it: the layout, the clipping and the hit testing know nothing about charts at all.
What a frame then costs is one pass over the points the plot shows, which is what the reduction leaves, and
a measured frame of four full series allocates nothing. The one thing that is not free is a change of size:
a chart whose plot got wider reads its history once and may grow its buffers, which is the frame the window
was resized in and not a steady one.

**To change it later:** the chart would gain a method the tree calls while it arranges, and the tree a line
in the one place tables already have one.

## A8 (T4, 2026-12-23): A chart's value range follows what the plot shows, and a gap is bridged

**Question:** What range do a chart's axes cover, and what happens where a series has no point?

**Options:** The range could be fixed by the caller, follow the whole history, or follow the points the plot
actually shows. A gap could break the line in two or be bridged by it.

**Chosen:** the range follows the points the plot shows, and a gap is bridged. Following what is shown means
a chart scrolled to a quiet stretch fills the plot with that stretch instead of flattening it against an old
spike. Bridging a gap is what a chart that samples has to do: this chart draws at most two points a pixel
column, so a series with fewer points than columns is nearly all gap, and breaking the line at every one
would leave a row of dots rather than a line.

**To change it later:** a fixed range would be two more numbers on the style and one branch where the axes
are built. Breaking at gaps would be a second line per run of points, which the draw list already holds any
number of.

## A9 (T4, 2026-12-23): Owner review: a chart's lines are placed in pixels, everything else in layout units

**Question:** A chart reduces its history to the pixel columns of its plot, but the rest of the interface is
laid out in units that are the same at every display scale. Which does a chart draw in?

**Options:** Everything in layout units, which would round the reduced points back and undo the work that
keeps two points to a pixel column. Everything in pixels, which would put a chart's plot and grid on a
different footing from every other widget. Or the split taken here.

**Chosen:** the split. A line's points and its width travel to the renderer in pixels, as a glyph's position
inside a run already does; the plot, the grid and the labels are placed in layout units like every other
widget. The cost is that on a display that scales by a fraction a grid line can land a pixel away from the
data it marks, which no reader can see; the labels are placed from the same number as the grid, so those two
always agree. At a scale of one, which is most machines, everything is exact.

**To change it later:** the draw list would need its lines in layout units and the renderer a scale to draw
them at, and the two-points-a-column limit would have to be stated in some other unit.

## A10 (T5, 2026-12-23): A bar chart shows one list of numbers, with the bars counted along the bottom

**Question:** A bar chart draws a list rather than a history. What does it take in, and what does the axis
along its bottom say?

**Options:** A list of values with a name beside each bar, which would mean carrying text per bar, deciding
how names are shortened when they do not fit, and a content decision about what those names are - none of
which this goal asked for. Or a list of values alone, with the bars counted along the bottom as numbers, which
the same axis code the line chart uses already draws.

**Chosen:** a list of values alone, handed over with one colour for the whole chart (`Show`). The axis along
the bottom counts bars: it runs from nothing to the number of bars, and each bar fills the space between its
own place on it and the next, so a grid line falls on the left edge of the bar its label names. Because the
axis rounds outwards to round numbers, a chart of 24 bars has an axis that runs to 25 and leaves a sliver of
empty plot at its right; that is the axis telling the truth rather than the bars being stretched to fill it.

**To change it later:** named bars would need text per bar, a rule for a name that does not fit, and an axis
that is not a number line. Nothing drawn here would have to be undone; the across axis would be replaced.

## A11 (T5, 2026-12-23): Bars take a gap from their own share of the plot, and never shrink below a unit

**Question:** 200 bars in a chart 300 units wide leave each bar barely a unit. How are bars kept apart, and
what happens when there is no room to keep them apart at all?

**Options:** No gap at all, which makes a chart of a few bars read as one solid block. A gap in fixed units,
which loses bars once the gap is wider than a bar's share. Or a gap taken out of each bar's own share, with a
floor of one unit.

**Chosen:** the gap comes out of the bar's own share (`BarGap`, one unit in the neutral style, which a theme
sets), and a bar is never drawn narrower than one logical unit, which is at least one pixel at every display
scale. A chart of 200 bars in 300 units therefore draws every bar, touching, with no gap; a chart of a dozen
shows the gap. Where two bars would land on one unit, the second takes the next unit along rather than
standing behind the first, so it is at most a unit from its own tick and never hidden.

**To change it later:** a style field would go, or gain a rule; the placement is eight lines of one method.

## A12 (T7, 2026-12-23): A chart quietly ignores a publication it already holds

**Question:** A frame drawing between two publications reads the publication it read last time. Should
appending that one be refused, as appending an older tick is, or quietly leave the history as it is?

**Options:** Refuse it, so every caller has to compare ticks itself before it appends, and every screen
carries the same comparison. Or give the series a second way in that compares the tick itself and answers
whether it recorded anything, leaving the strict append for a caller with a history of its own.

**Chosen:** a second way in (`ChartSeries.AppendIfNewer`), which a screen calls with the tick and the value
of the lease it is drawing. A publication the series already holds, and a lease from before the world's
first publication (tick -1), leave the history untouched and answer false; a value that is not a finite
number is still refused, because that is a fault in the caller and not a tick it has seen before. The strict
`Append` stays for a game filling a history whose ticks it is sure of, and is what the new way calls once it
has decided.

**To change it later:** one method of six lines, its declared line in the public API file, and the screens
that call it, which would go back to comparing ticks themselves.

## A13 (T8, 2026-12-23): Owner review: a widget kind is told where the pointer is over it

**Question:** A chart answers the pointer with the reading under it, so it has to know where the pointer is.
The registry the widgets goal merged tells a kind that it was clicked and offers it the wheel, but tells it
nothing about being hovered: a kind can ask whether it is hovered, not where. Where should that come from?

**Options:** (a) a third telling beside the click and the wheel, `WidgetType.Hovered`, given the frame of the
pointer, which the tree calls for the widget under the pointer every frame it is reported there; (b) a
property on the tree holding the last frame of the pointer, which a kind reads when it is laid out. (b) adds
no telling, but it moves the work into the layout, where the order widgets were added in decides whether the
chart has written its note before the note's own kind looks at it: a note added before its chart would show
the reading of the frame before. (a) runs while the pointer is being reported, before anything is laid out,
so the reading reaches the pixels of that same frame whatever order the screen was built in.

**Chosen:** (a). It is six lines in the pointer routing and one method on the kind, it is the same shape as
the click and the wheel a kind is already told about, and it is what keeps the goal's "the tooltip is in the
first frame begun after the pointer moved" true without a rule about the order a screen is built in. The
widgets goal's files were to be left alone while it was unmerged; it is on `main` now, and this adds to its
registry rather than changing anything it does.

**To change it later:** one method on `WidgetType`, its declared line in the public API file, the call in the
pointer routing, and the two chart kinds that answer it. A mod's own kind that answered it would go back to
reading the pointer some other way.

## A14 (T8, 2026-12-23): The point nearest the pointer is the one nearest it along the bottom

**Question:** Which point of a line chart counts as the one the pointer is on?

**Options:** The point nearest in both directions, which needs the pointer's height as well and makes a
chart of several lines answer with whichever line happens to run nearest the pointer, so moving up and down
a column changes the answer. Or the point nearest along the bottom only, which is the tick under the
pointer, with every series answering for itself.

**Chosen:** nearest along the bottom only. The pointer's height says nothing about which reading a player
means on a history: he points at a moment, not at a value, and a chart of several lines then answers for all
of them at once instead of one. Each line of the note is a point that series really published - its own tick
and its own value - so a series that was sampled at other moments than its neighbour still shows a reading
it really has, rather than one worked out for the tick under the pointer. Two points equally near leave the
newer one the answer. A bar chart has no ticks: the bar under the pointer is the one whose place on the
axis along the bottom the pointer is standing in.

**To change it later:** the search in `ChartSeries` and the two methods that call it; the note's own layout
would not change.

## A15 (T8, 2026-12-23): A chart's note opens where every other note opens

**Question:** Where should a chart's note sit: under the pointer, as charts in most programs put it, or
where the engine's tooltip puts every note, which is under the widget it belongs to and pushed back inside
the screen?

**Options:** Follow the pointer, which reads better on a wide chart but is a second placement rule beside
the one the widgets goal owns, and the goal says not to write a second tooltip. Or leave it to the tooltip
kind, which costs nothing and places a chart's note exactly as a button's, but on a chart filling the screen
puts the note at a corner of the picture rather than beside the reading it names.

**Chosen:** leave it to the tooltip kind. The note says which tick it is reading, so it names its own
reading wherever it sits, and one placement rule for every note is what the goal asked for. The written
picture shows the result: the note at the top left of a chart that fills the screen.

**To change it later:** the tooltip would have to take a point to open at beside the widget it belongs to,
which is a change in the widgets goal's own kind, not in the charts.

## A16 (T8, 2026-12-23): A note shows a reading as exactly as it can be written

**Question:** How many digits should a reading in the note have?

**Options:** As many as it takes to write the value and read back the same number, which is what the goal
asks for ("the exact values") but can be seventeen digits for a value worked out from a division. Or
rounded, to the decimals the value axis's own labels use, which reads better but shows a number the series
never held.

**Chosen:** exactly. The goal says the note shows the value as published, and a rounded note would show a
reading that is not the one the chart holds. The written picture shows what that looks like: `1845:
54.07026010124531`. If the owner would rather read `54.07`, it is one format in one method.

**To change it later:** one line in each of the two charts' note writing, and the tests that name the text.

## A17 (T9, 2026-12-23): Owner review: a screen refreshes its bindings with the tick it is drawing

**Question:** A charted series stores the tick beside every value, so the binding that appends the point has
to know which publication the frame is drawing. Where does that tick come from?

**Options:** Add a tick to the one refresh a screen already makes every frame, so there is still exactly one
call and a screen with no chart passes the tick it already has. Or keep the no-argument refresh and give
charts a second call of their own, which every screen with a chart has to remember to make and which can
fall out of step with the first. Or put the tick on the view model itself, in the interface every view
model implements, which would make every view model carry a tick whether or not anything charts it.

**Chosen:** the tick on the refresh (`BoundValues<TView>.Refresh(long tick)`, replacing `Refresh()`). One
call a frame keeps the order of writes fixed and makes a chart that silently stopped recording impossible.
Text and check boxes pay it no attention; -1, the tick before the world has published once, records nothing.

**To change it later:** one signature, its declared line in the public API file, and every screen and test
that refreshes - twenty call sites today, all of them in this repository. The engine has no shipped public
API yet, so nothing outside it is bound to the old shape.

## A18 (T9, 2026-12-23): A bound chart records a point only where the published value moved

**Question:** A bound widget is written into only when its property's version moved. Should a charted series
follow the same rule, or record a point for every publication the frame sees?

**Options:** Follow the version, as every other binding does, so a value that stood still leaves no point
and the history is what really changed. Or record every publication, which would hold the same value over
and over, fill a ring of a hundred thousand points with repeats, and cost a point a frame in a paused game.

**Chosen:** follow the version. A line is drawn between the points it holds, so a value that stands still
for a thousand ticks still draws flat across them; what it no longer costs is a thousand points. A game that
wants a point a tick regardless keeps its own history and hands it over in one call (`ChartSeries.Fill`).

**To change it later:** the comparison in one loop, and the tests that count points.

## A19 (T9, 2026-12-23): A bar chart's binding is told which column of a row holds its bar

**Question:** A view model's list property holds rows of several columns. Which one does a bound bar chart
show, and how does it notice a list that shrank?

**Options:** Name the column when the chart binds, which is one number at setup and no guessing. Or take the
first number column there is, which would quietly change the chart when a row gains a column. On noticing a
change: the source counts the rows it reports changed, but it reports nothing about rows it drops, so a
chart watching that count alone would keep drawing bars for rows that are gone; comparing the length as well
catches a list that shrank without otherwise moving.

**Chosen:** the column is named at bind time, beside the colour the bars are drawn in, and a text column is
refused there by name. The refresh compares both the source's report count and its length.

**To change it later:** one parameter, its declared line in the public API file, and the screens that bind a
bar chart.
