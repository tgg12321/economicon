# Questions for the owner

None parked. Technical choices are recorded here as assumptions as the tasks make them, those that settle
something the owner would want to read marked "Owner review:" (goal.md, *Agents decide / owner decides*).

## A1 (T3, 2026-12-24): The price chart follows the one good the market screen is showing

**Question:** The market has a price chart and the game has several goods. Which prices does one chart line
follow?

**Options:**
- *One line for the good the screen shows*, which the screen points at a good and the chart follows. The
  engine's chart series takes one number by the name a view model binds it under
  (`src/Economicon.UI/BoundValues.Charts.cs:30`), and a name is fixed when the code is built, so one bound
  value is one line.
- *A line per good*, which needs one bound value per good and so a name per good at build time: a pack that
  brings a good of its own would get no line, which the moddability rule refuses
  (`.claude/rules/moddability.md`, no closed sets of content).
- *A line per good through a bar chart's rows*, which the engine does support over a list
  (`BoundValues.Charts.cs:70`), but a bar chart shows one moment rather than a history.

**Chosen:** one line, following the price of the good the market screen shows
(`GameReadings.ShownPrice`, chosen by `GameReadings.ChosenGood`). A pack that brings a good of its own is
shown like any other, because the screen points the chart at a row and not at a name in code.

**To change it later:** the task that builds the market screen (T6) could keep a history of every good and
plot several lines by holding a series per row rather than per bound value; the publication already carries
every good's price, so nothing of the simulation would change.

## A2 (T3, 2026-12-24): What an upgrade costs is read from the game's files, not sent every tick

**Question:** A screen shows each upgrade with its cost and whether it is bought. The cost never changes
while a game runs. Is it published every tick beside whether it is bought, or read once when the game loads?

**Options:**
- *Read once from the content*, handed to the view model when the game opens. One number less per upgrade
  per tick, and the cost is a def's own field (`samples/IdleGame/UpgradeDef.cs:18`) that no system writes.
- *Published every tick*, which would need the cost in a store so a publication could copy a column of it;
  the game keeps no such column, so this would add one that never changes.

**Chosen:** read once. The upgrades' publication carries whether each is bought, and the costs are handed to
the view model as a list when the game is opened.

**To change it later:** an upgrade whose cost a rule effect could change would need the cost in a store and a
second column in the publication; the view model's row already holds the field, so only where it is filled
from would move.

## A3 (T4, 2026-12-24): Owner review: the saving test proves the save costs no frames, not the frame limit itself

**Question:** T4 is to show that no frame goes over 13.9 ms while a save of a thousand-workshop game is
written. On this PC the frames pass that limit with no save asked for at all - the owner games on it while
agents work, and the gate's own report said other programs used 40 to 67% of it during these runs. What does
T4's test assert?

**Options:**
- *The limit itself, 13.9 ms, in T4.* What the goal's own wording says, but it fails here for a reason that
  has nothing to do with saving: measured with the save taken out, the longest frame of the same stretch was
  still 34 to 57 ms. A test that is red whenever the owner is playing something is a test the gate cannot
  keep, and getting it green would mean a looser number, which is his to decide and not mine.
- *That the save costs the frames nothing, in T4, and the limit on a quiet PC, in T10.* The test plays a
  thousand-workshop game for 2,000 frames with no save, asks for one, plays 2,000 more, and compares the two
  stretches' middle frame with a millisecond of slack. It is red if saving ever starts costing the frames,
  whatever the PC is doing, and it is the question T4 is really about. The limit is already the second thing
  T10 measures, word for word, on the quiet PC the orchestrator arranges.
- *Mark T4's frame test slow and skip it here.* It would assert the right number and never run until T10's
  window, so nothing would be proved either way in between.

**Chosen:** the second. T4's `SavingWhileItPlaysTests` asserts the comparison: middle frame 1.03, 1.03 and
1.14 ms with no save against 1.16, 1.15 and 1.16 ms while saving, over three runs. The limit of 13.9 ms is
not loosened anywhere and nothing stored is re-recorded; it stays exactly as the goal states it and is
proved in T10, whose second acceptance item is already this same sentence.

**To change it later:** nothing would have to be rebuilt - the test keeps both stretches' longest frames and
prints them, so asserting the absolute limit instead is one assertion, on a PC quiet enough to hold it.
