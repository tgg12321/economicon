# Questions for the owner

Nothing is waiting on the owner. Technical assumptions this goal's agents make and carry on with are
recorded here as `A` entries as they are made.

## A1 (T2, 2026-12-26): Owner review: a late frame says why on Windows and nowhere else

**Question:** How does a frame read how much processor time the engine's frame thread was actually given,
which is the only way a frame the operating system held off a processor can be told apart from a frame the
engine itself drew too slowly?

**Options:**
- *Ask Windows directly.* Two calls into the operating system. One of them answers real time but only in
  whole 15.625 ms slices, measured this session, which is more than twice the time a frame has, so it cannot
  answer a frame on its own. The other resolves a frame but counts processor cycles rather than time, and its
  own documentation says not to turn cycles into time. Used together their two running totals give the rate
  the thread burns cycles at, and the rate came within 0.6 % to 2.4 % of a direct measurement, with a fully
  busy 100 ms reading back as 100.6 to 102.4 ms. This is the first time the engine calls into the operating
  system directly rather than through the libraries it already uses.
- *Work it out from what is left over.* Take the frame's wall clock, subtract what it spent waiting for the
  screen and what the runtime's collection cost it, and call the rest the engine's work. No new call, nothing
  platform-specific. But the rest is the engine's work and time the thread spent waiting for a processor
  added together, and nothing in it separates the two, so a busy PC would read as a slow engine - the exact
  mistake this goal exists to stop.

**Chosen:** ask Windows. A frame on the owner's PC now says which of the five causes it was; a frame on Mac
or Linux says "not explained" rather than guessing, so those builds never blame the engine for the operating
system either. The leftover was not a real option: it cannot answer the question the goal asks.

**To change it later:** the reading is one small internal class behind one method, and the frame already
carries the processor time as a number that may be absent, so another way of reading it drops in behind it
without the judgement or any of its tests moving. Only the one test that ties the reading to a frame's own
clock would be rewritten.
