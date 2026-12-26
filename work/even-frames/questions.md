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

## A3 (T6, 2026-12-26): The renderer's own picture is carried to the GPU as it is made, not over later frames

**Question:** The one white texel every filled rectangle is drawn from was carried to the GPU over the frames
after the renderer was made, like any other texture, and a sprite whose texture has not arrived is skipped: the
first one or two pictures a window shows had no filled shapes in them. Should it be built up front or spread
out?

**Options:**
- *Carried as the renderer is made, in a copy of its own that is waited for.* Costs the renderer's
  construction one small copy and one wait on the GPU: measured on the owner's PC, 1.9 to 5.1 ms over twelve
  rounds (median 2.2, one outlier at 16.6 on a busy GPU), against 20 to 78 ms the construction already spends
  building the pipelines. Nothing of it reaches the first second's frames. Every caller gets it, and three
  places in this repo that each ran frames of their own to get past it stop having to.
- *Left spread out, with each caller waiting.* Costs the first second nothing in time, but the window's first
  pictures are drawn without their filled shapes, every caller that needs one has to run warm-up frames of its
  own, and a game that does not know to is simply wrong for a frame or two.
- *Spread out but drawn anyway, from whatever the texture holds.* Would put the rectangle in the first picture
  at the cost of drawing a texture whose memory has not been written: ruled out, that is reading freed memory.

**Chosen:** carried as the renderer is made. The frame path is untouched, the window's first picture is a
whole one, and the three hand-rolled waits are gone.

**To change it later:** one call in the renderer's constructor and the method behind it; the callers that used
to wait would have to come back. The test that pins it is
`GameHostTests.NextFrame_TheFirstOfAHost_PutsTheRectangleItsViewDrewInThePicture`.

## A4 (T6, 2026-12-26): What is left of the window's opening is the runtime compiling the frame path

**Question:** After the engine's own one-off work is built up front, the opening of a development build still
has one or two frames over the budget, in frames 1 to 4. Is there anything left for the engine to build
earlier?

**Options:**
- *Nothing: it is the runtime compiling the frame path, and the build a game ships has none of it.* Measured
  by alternating twelve runs of the sample's window at 2560x1440 on the owner's PC: the NativeAOT build put
  **0** frames of the first 213 to 238 down to the engine's own work in six runs out of six, while the
  just-in-time build put 1 or 2 down to it in six out of six, always in frames 1 to 4, with the time spread
  across the pump (9.9 to 13.5 ms), the view's own first draw (4.5 to 65.3 ms) and the submission (9.2 to 63.1
  ms) rather than sitting in one resource.
- *Warm the frame path by running frames before the game is shown.* Would hide the cost of compilation in a
  development build by paying it on frames nobody watches, at the price of a startup that draws frames for no
  reason in the build that ships, where there is nothing to compile.
- *Ask the runtime to compile the frame path ahead of time in a development build.* A development-only switch
  with no effect on the build that ships, for a hitch only developers see.

**Chosen:** nothing. The engine's own one-off work is built before any frame; what is left exists only in a
build with no precompiled code, and the build a game ships was measured clean over six runs.

**To change it later:** a warm-up would be a new mechanism in the host, with its own frames and its own
reporting. Nothing in the repo depends on the opening as it stands.

## A5 (T9, 2026-12-26): Owner review: the first picture reports what it held and promises no count is zero

**Question:** A test asserted that the window's first picture drew every sprite it was asked for. It held only
on an idle PC, and even there it held for the wrong reason. Should the engine be made to owe the first picture
the game's content, or should the reading say what it really is?

**Options:**
- *Say what it really is, and name what the engine does owe.* The first picture is reported as the run's first
  submission with that frame's own counts, kept unchanged for the run's life, and none of those counts is
  promised to be zero. Measured on this PC in Release: the sample's first picture draws 0 sprites and skips 0
  on a quiet machine (the simulation has published nothing when the first frame begins) and skips the scene's
  8 figures on a busy one (the art has not reached the GPU). The engine's own one-off work is built before any
  frame regardless, which is pinned by two fast tests on a host with no art at all. Costs nothing and holds on
  any machine.
- *Make the engine owe it.* The first frame would have to wait for the game's art to reach the GPU and for the
  first publication - a wait on the frame path, which is the wait this goal exists to remove, and a window
  that opens later the more content a game has.
- *Leave the test as it was.* It passes on a quiet PC and fails inside a full run of the suite, which is a
  check that only holds on an idle machine and so is no check.

**Chosen:** say what it really is. The picture also now reports how many sprites it drew, so a reader can tell
8 of 9 skipped from 8 of 8 and from a picture that was given nothing, and the docs say in as many words what
the count does and does not claim.

**To change it later:** the engine's promise is documented and tested, not built into a mechanism, so
narrowing or widening it again is the docs, the record's summary and the assertions in one test. Making the
engine owe the content instead would be a new wait in the host's opening with its own reporting.
