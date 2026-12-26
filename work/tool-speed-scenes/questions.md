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

## A2 (T2, 2026-12-26): The 0.05 ms the tools may add is read between the open and the closed run

**Question:** The tools' goal allows 0.05 ms "added to the median" on the row with them closed. Added over
what: the same scene with them open, or the drawn table with no tools composed at all?

**Options:** (a) Read it between this scene's own two runs, the one with the tools open over the one with them
closed, which is what this goal's own task asks for ("the difference between the two medians"). (b) Read the
closed run against the existing bare drawn-table row.

**Chosen:** (a). (b) cannot be measured: the bare table row draws into an offscreen target of its own, while
these two runs draw through a host window, because the tools read the host's frame report and queue its
commands, and only one app may exist in a process at a time. Comparing a median across the two mechanisms
would measure the mechanisms. The evidence that (a) is the number the goal meant: the tools' own frame step
was measured at a median of 0.004 ms over 5,000 open frames (work/m5-devtools-console/summary.md), which is a
fiftieth of the allowance, where drawing the whole tools screen over a bare table could not be. The Release
pass of this task read 0.0279 ms of the 0.05 ms allowed.

**To change it later:** Move the allowance onto the closed row and name the row it is over; the scene itself
does not change, only which row carries the limit.
