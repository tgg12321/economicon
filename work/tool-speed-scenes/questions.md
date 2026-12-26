# Questions for the owner

Nothing is parked. No task is blocked on an answer: planning raised no creative or game-design choice and no
guardrail, and the one timing task waits on a quiet window rather than on a decision.

Assumptions taken on the way are recorded here as the work reaches them.

## A1 (T1, 2026-12-26): The screen can now tell a game whether somebody is waiting to read it

**Question:** How should the screen-reading scene count the frames an input waited, when the frames it draws
are many times faster than a game's and the agent's own thread takes a moment to wake?

**Options:** Count from the moment the agent decides to ask, which measures this PC's thread scheduling
alongside the screen and read 4 frames of wait where the screen answers at the next one; or have the frame
loop wait, between frames, until the input has actually reached the screen, and count from the frame that
then runs; or give up the frame count and hold the wait in time against a frame of 144 fps.

**Chosen:** The second. It needed one new public reading on the screen-reading mechanism,
`Economicon.UI.ScreenReads.AnAskIsWaitingForAFrame`, which is the pair of flags the frame thread already
reads without a lock, and one line in that assembly's declared public API. The same Release pass then read 0
frames of wait instead of 4. A game's own frame loop gains the same reading, which is what a loop needs if it
has to know the screen owes an answer before it runs the frame that gives it.

**To change it later:** Remove the reading and the one line of declared API, and the scene goes back to
counting the agent's wake-up with the screen's own answer; nothing else uses it.
