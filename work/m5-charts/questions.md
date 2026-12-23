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
