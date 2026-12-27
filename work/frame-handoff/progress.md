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

## 2026-12-27 UTC - T1: textures are handed over without the upload thread's lock

`Add(Texture)` no longer takes `_gate`. A thread handing a texture over links it onto `_handedOver`
with one compare-and-swap, and the upload thread takes the whole list with one
`Interlocked.Exchange`, reverses it (the list holds the newest first) and appends it to its own
queue behind whatever it is still staging (`TakeWhatWasHandedOver`, TextureUploads.Staging.cs). The
queue `_waitingHead`/`_waitingTail` is now the upload thread's alone; `_texturesWaiting`, an
interlocked count, is what any other thread reads to tell whether texture work is still in the
handoff (`WaitUntilAChunkIsStaged`). The unlink of a finished texture stays where it was, before the
chunk is published, because a frame may finish the texture and write it again the moment the last
chunk is visible, and that write hands the same texture over again.

`Add(MeshVersion)` keeps the lock and now takes it as a frame's when the frame thread is the caller
(`QueueMesh` passes `TheFrameThreadIsAsking`), so `TimesAFrameBlockedOnTheHandoff` counts the one
lock left in this handoff rather than nothing. Today `QueueMesh` always runs on the mesh preparation
task, so in practice the count can only be 0 until T2 removes that lock; T6 settles what replaces the
check, as planned.

Evidence: `check.ps1` GREEN in 228.7s (29 of 40 test projects), Economicon.Render.Tests 326/326.
New tests: `Frame_WhileTheUploadThreadsLockIsHeld_CreatesAndWritesATextureAndFinishes` (the goal's
test; it failed on the previous commit, the frame still waiting after 10 s),
`TextureHandedOver_WhileTheWorkerGateIsHeld_IsTakenAtOnceAndCountsNoWait`,
`TextureHandedOver_AsTheUploadThreadGoesToWait_IsStillStaged` (the no-missed-wake case, driven by
the new `BeforeTheUploadThreadWaits` seam at the exact moment the thread has found nothing and is
about to wait, so no delay is involved),
`TexturesHandedOverInSeveralBatches_AreStagedInTheOrderTheyWereAskedFor`. Order within a batch and
row order within one texture are also held by the existing
`TextureSubmissions_CancelAndRetry_KeepEachBlockUntilItsFence`, which stays green. The order test was
checked against a mutation: with the reversal removed from `TakeWhatWasHandedOver` it fails (the
third texture reaches the GPU before the second); putting the batch at the head of the queue instead
of its end does not even build, because nothing then reads `_waitingTail`.

Looked at it running: `econ bench presentation --only presentation:frame-load --json` on this PC
(Ryzen 9 9950X3D, RTX 3090, direct3d12, 2560x1440) reported
`"timesAFrameWaitedForALoad":0` over 10,240 measured frames while 100 art textures of 1024 by 1024
arrived (`framesWhileTheArtArrived":225`), the glyph atlas refilled once and 16 new meshes were
drawn - the whole texture handoff went through the new path. The scenario's own time and allocation
verdicts failed in that run, but it has no recorded baseline on this machine and its allocation count
is the art decode on the loading threads (`bytesTheLoadingThreadsAllocated` 435,118,248 of the
431,740,320 measured); neither is judged by `check.ps1` and neither is this goal's concern. T5
measures the frame and the upload thread themselves and T7 soaks the scenario.

Notes for review this task added, with their reasons:
- `test removed or renamed: TextureRequest_DuringAFrame_CountsAnActualQueueWait` - it asserted that a
  texture requested during a frame counts a queue wait, which is the behavior this task removes. Its
  subject is now `TextureHandedOver_WhileTheWorkerGateIsHeld_IsTakenAtOnceAndCountsNoWait`, which
  asserts the handoff neither waits nor counts.
- `test removed or renamed: TimesAFrameBlockedOnTheTextureHandoff_WhenAnotherThreadCreatesATextureWhileAFrameIsOpen_CountsNone`
  - same scenario, stronger expectation, renamed to
  `CreateTexture_OnAnotherThreadWhileAFrameIsOpen_NeitherWaitsForTheHandoffNorCountsAFramesWait`: it
  used to assert that the other thread *did* block on the gate and that the block was not counted as a
  frame's; it now asserts that it does not block at all. The m4-frame-bench T16 regression it guards
  against is still covered.

Follow-ups noticed (not tasks): textures left in `_handedOver` at `Dispose` are not drained, and
`Add` still sets `_wake` without checking that the event is alive - both are T4's subject.
`Mesh.UpdateAsync` queues on a `Task.Run` thread, so no mesh ever reaches the handoff on the frame
thread; T2 should decide whether the mesh handoff needs the frame-thread flag at all.

### Decision: what replaces the locked texture queue (T1, 2026-12-27)
**Question:** the frame thread must hand a texture to the upload thread without taking a lock the
upload thread or any other thread can hold, with no allocation, keeping the order textures were asked
for, with one consumer and many producers (frame thread, art loading thread, glyph rasterizing
thread).
**Options:**
- *Compare-and-swap push onto a list of the textures' own links, taken whole by the consumer and
  reversed* (Linux's `llist`): the producer is a single compare-and-swap on a field, the consumer a
  single exchange. The kernel header states the rule directly: "If there are multiple producers and
  multiple consumers, llist_add can be used in producers and llist_del_all can be used in consumers
  simultaneously without locking", and its table marks `add` against `del_all` as needing no lock. It
  also states the cost: "The order of deleted entries is from the newest to the oldest added one", so
  the consumer reverses the batch, a pointer walk over links the textures already carry
  (`Texture.NextWaitingToUpload`, which the locked queue used too). No node, no array, no allocation.
  The hazard the header warns about belongs to `del_first` ("llist_del_first depends on
  list->first->next not changing"), which this handoff never uses: the consumer only ever takes the
  whole list.
- *`ConcurrentQueue<Texture>`*: a ready-made lock-free MPSC queue in FIFO order, but it allocates. In
  dotnet/runtime's `ConcurrentQueue.cs`, `Enqueue` falls into `EnqueueSlow`, which does
  `var newTail = new ConcurrentQueueSegment<T>(nextSize)` under `_crossSegmentLock` whenever the tail
  segment cannot take the item, and a drained head segment is only unhooked (`_head = head._nextSegment`)
  and left to the collector - there is no pooling. `InitialSegmentLength` is 32 and a snapshot
  (`ToArray`, `CopyTo`, `Count` across segments) sets `_preservedForObservation`, which resets the next
  segment to 32 again. A frame that creates textures would allocate on a segment boundary, and a
  garbage collection is a hitch.
- *`ConcurrentStack<Texture>`*: same shape as the first option but allocates a node per item. Its own
  source says so - "Note that we currently allocate a new node on every push",
  `Node newNode = new Node(item)` - and it has no operation that takes the whole stack at once
  (no `Interlocked.Exchange` in the file; `TryPopRange` walks and pops at most a count).
- *A fixed-size ring the producers reserve slots in*: no allocation and FIFO, but it needs a bound,
  and nothing bounds how many textures a frame plus the loading threads may hand over, so it needs a
  policy for "full" that either waits (the thing being removed) or drops a texture.
**Sources:** `include/linux/llist.h` (torvalds/linux, read this session: the locking table, the
comment on `del_first`, `llist_add_batch`'s `try_cmpxchg` loop, `llist_del_all`'s `xchg`, and the
"newest to the oldest" ordering note);
`src/libraries/System.Private.CoreLib/src/System/Collections/Concurrent/ConcurrentQueue.cs` and
`src/libraries/System.Collections.Concurrent/src/System/Collections/Concurrent/ConcurrentStack.cs`
(dotnet/runtime, read this session).
**Chosen:** the compare-and-swap push with a whole-list take and a reversal. It is the only one of the
four that allocates nothing on either side, needs no bound, and keeps the order textures were asked
for; the reversal is a pointer walk over links the textures already carried for the locked queue, and
the single-consumer rule it needs is what this handoff already is. The order it gives is the order the
pushes succeed in, which is what the staging order is now tested against.
