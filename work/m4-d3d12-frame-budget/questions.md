# Questions for the owner

## A1 (plan, 2026-12-21): The drawn rows to pass on both drivers are the four presentation rows plus the sprite load
**Question:** Which rows does "every existing drawn presentation benchmark row" cover?
**Options:** (a) only the four rows in the `presentation` suite that draw (`mesh-load`, `mesh-upload`,
`text-load`, `text-refill`); (b) those four plus `engine-render:sprites-load`, which also draws and is the row
`m4-frame-pacing` saw regress to a 21.52 ms maximum at one frame in flight.
**Chosen:** (b). `presentation:input-frame` draws nothing and is left out; `engine-render:sprites-load` lives in
another suite but is a drawn row at the same resolution, and it is the row most likely to show a frame-pacing
change, so excluding it would leave the fix unproven where the evidence already points. T6 and T7 name all
five.
**To change it later:** one row dropped from two acceptance criteria and from the final run commands; minutes.

## Q1 (T1, 2026-12-21): How should the quick check judge test speed while you are playing?
**Decision:** Should the quick check stop failing on how long a test took while a game has the machine?
**Why it matters:** The quick check now goes red on a busy machine with nothing broken, so agents cannot end a
session cleanly and a real problem is harder to pick out of the noise.
**Choices:**
- **Judge speed only when the machine is quiet** (recommended): agents keep the limit, but it is skipped while
  a game is running, so a red check always means something is really wrong.
- **Give tests more time**: raise the allowance so busy runs pass. Simple, but a test that really did get slow
  would go unnoticed for longer.
- **Leave it as it is**: agents keep hitting red checks they cannot fix while you play, and every session ends
  with the same complaint.
**Recommendation:** Skipping the limit while a game holds the machine keeps it strict when it can be trusted,
and stops agents reporting red for something they cannot fix.
**Question:** Should `scripts/check.ps1`'s 3 s fast-test wall-clock limit be suppressed while a foreground
game holds the machine, the way `ECON_GATE_NESTED` already suppresses it for a nested gate, or should the
limit be raised instead?
**Context:** This blocks no task in this goal; it blocks the Stop hook of every session on this PC.
`scripts/check.ps1:22` sets `$FastTestLimitSeconds = 3.0`, and `scripts/check.ps1:107` reports an overrun as a
failure; `scripts/check.ps1:27` already reads `ECON_GATE_NESTED` and `scripts/check.ps1:104` skips the limit
when it is set, because "a gate that another gate's tests run ... shares a machine the outer run is already
loading, so a test's time there says nothing about the test". The same sentence is true of a PC running a
game. Three runs in this session were red with no assertion failure and no overlap in which tests overran:
`ModPosts_ChangeShapeAndUseBothPackMaterials` (3.0 s); then `QueuedMesh_SurvivesMidFrameDrain("submit")` 3.1 s,
`RunTick_OfFourCoreLoadWorldsPlayedAsFourPeers_AllocatesNothingOnAnyThread` 3.7 s,
`PackTexture_NeverBlocksFrames(True)` 3.0 s, `FirstDrawFailureStillReportsItsSubmission` 4.7 s,
`MappedOrder(20,True)` 3.4 s; then, inside the job `scripts/agent-job.ps1` creates,
`Help_AdvertisesOneFormatForEveryWriterTheEngineHas` 13.5 s and four others. `git diff --stat origin/main...HEAD`
shows this branch changes no code outside `work/`, so the red is pre-existing and environmental, and the four
red runs recorded above under "The fast-test time limit while the owner is playing" were the same thing. The
job makes it worse, not better: it confines agents to 16 of 32 threads, so the same tests take longer there.
`.claude/rules/tests.md` records that the 3 s limit was set by the owner on 2026-12-11 to "leave room for a
busy PC", so changing it is his, and `scripts/` is a process file in any case.
**Options:**
- **Suppress the limit while a game is running** (recommended): `check.ps1` already has the mechanism and the
  stated reason for it (`ECON_GATE_NESTED`), so this is a few lines next to code that exists, and the limit
  keeps its full strength on a quiet PC and in CI, where `-Full` does not judge it anyway. It needs a way to
  tell that a game is running, which is the part that could be got wrong.
- **Raise the limit**: one number. But the overruns seen here reach 13.5 s, so the limit would have to go to
  about 15 s to be reliable, which is five times the current one and would stop catching a test that genuinely
  became slow.
- **Mark the overrunning tests `[Category("Slow")]`**: moves eleven useful fast tests out of the fast tier for
  an environmental reason, and the cast rotates, so the next busy run names different tests. This is the
  "weaken a check to get green" the workflow forbids; listed only to be rejected.
**Answer:** _(owner)_
