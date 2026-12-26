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

## A2 (T5, 2026-12-26): The window was measured at 144 Hz, the screen's mode set for the run and put back

**Question:** The owner's 2560x1440 screen is set to 85 Hz, and the goal's whole budget (6.94 ms a frame,
13.89 ms for one skipped refresh) is stated at 144 Hz. At which refresh should the settled window be measured?

**Options:**
- *At 144 Hz, setting the screen's mode for the run and putting it back.* The only rate at which the goal's
  numbers mean anything, and the rate the 19 runs of the previous goal were taken at (they read about 7 ms a
  frame). The screen offers 60, 75, 85, 100, 120 and 144, so 144 is one of its own modes, and Windows restores
  85 Hz by itself when the display next wakes.
- *At 85 Hz, as the screen stands.* Changes nothing on the owner's PC, but a frame there is 11.76 ms, so it
  meets the 14.5 ms budget with 2.7 ms to spare and says nothing about whether the engine holds a 6.94 ms
  frame. It is the stricter test of a *single* skipped refresh, though, which reads as 23.5 ms at 85 Hz and
  breaks the budget where at 144 Hz it does not.

**Chosen:** both, 144 Hz for the headline. Six settled runs at 144 Hz (55,425 frames) and one at 85 Hz (5,298
frames) were taken; the mode was set with the display awake and put back to 85 Hz afterwards. The 85 Hz run is
kept because a single skipped refresh shows up there and is counted, which at 144 Hz it is not.

**To change it later:** nothing in the repo depends on it. A later run sets the mode the same way, or the
owner sets his screen to 144 Hz himself and no run has to touch it. The reading itself is the same either way:
the longest completion interval over the stretch, which says how many refreshes were skipped at whatever rate
the screen is running.
