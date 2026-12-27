# Progress

## 2026-12-27 UTC - Planned 7 tasks

Base d1655489. Today both input queues of `TextureUploads` sit under one lock, `_gate`:
`Add(Texture, duringFrame: true)` takes it as a frame (`TakeTheGateForAFrame`, counted in
`_framesBlocked`) and `Add(MeshVersion)` takes it uncounted. The upload thread holds the same lock
while it peeks at the queues and picks a block, and again while it publishes a staged chunk, so a
frame can be put aside behind it. Everything else on the frame path (`UploadedBytesOf`,
`FrameFinished`, `FrameCancelled`) already works on `_staged`, `_stagedCount` and `_free` without the
lock, so the goal is the two `Add` paths and the upload thread's side of them.

T1 carries the decision (what replaces the locked queue) and the texture half, because the texture
path is the one the CI failure came from and the one whose order and wake behavior is hardest; the
mesh half (T2) then reuses the structure and gets the alternation back. T3 and T4 are the second
*Done when* item: nothing lost or duplicated with producers running together, and a clean end when
the renderer is disposed with work still waiting. T5 is the allocation item, which only means
something once both kinds go through the new path. T6 settles the count last, when there is a
final answer about which waits a frame can still reach; it is expected to need the
`Owner review:` assumption the goal asks for, and it is the task that may change a declared public
API file and the frame report's JSON. T7 is the 50-run soak and the look at the report, which only
proves anything after T6.

No settings, baseline, package or guardrail change is planned. Public API files may change in T6
(the member behind `timesAFrameWaitedForALoad`), with a reason here. Up to four agents share the
PC, so tests wait on the handoff's own state, never on a sleep.
