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

## 2026-12-27 — T2: hand meshes over the same way

A changed mesh now reaches the upload thread through the same lock-free handoff a texture does, and the
`Queue<MeshVersion>` under the worker's gate is gone. With it went the last lock any frame path of this
handoff took: `TakeTheGateForAFrame` and `Renderer`'s `TheFrameThreadIsAsking` have no caller left and are
deleted, and `Add(MeshVersion, bool duringFrame)` is `Add(MeshVersion)`.

Both kinds share one mechanism, `UploadHandoff<T>` (`src/Economicon.Render/UploadHandoff.cs`) over
`IWaitingToUpload<T>`: `Add` is T1's compare-and-swap push, `Take` is T1's whole-list exchange and reversal,
`Finished` unlinks the item the thread has staged, and `AnythingWaiting` is the count any other thread reads.
`TextureUploads` holds one for textures and one for meshes; T1's texture-specific copy of the list is removed.
Chose one shared handoff over a second copy of the same 55 lines: the two differ in nothing but the item type,
and T3 and T4 then have one mechanism to prove rather than two. `Texture` and `MeshVersion` carry the link as
an explicit interface implementation, so neither gains a public member. `MeshVersion` gets its own link field
rather than sharing `NextToRelease`: a version is released only after it has been staged, but a shared field
would overlap if that ever changed.

`_preferMesh` is now read and written only on the upload thread, so the alternation no longer needs the gate;
`TryStage` unlinks outside the gate and still publishes the chunk inside it, before the pulse, so a thread in
`WaitUntilAChunkIsStaged` cannot miss the last item being finished.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` gave `GREEN in 115.8s` (build, 29 of 40 test projects,
guard scan). New tests in `tests/Economicon.Render.Tests/MeshHandoffTests.cs`:
`Frame_WhileTheUploadThreadsLockIsHeld_ChangesAMeshAndFinishes` (red before the change: the change was still
waiting for the lock after 10 s), `MeshesHandedOverInOneBatch_AreStagedInTheOrderTheyWereAskedFor` and
`AMeshHalfwayAndATextureHandedOver_TakeWholeBlocksInTurn` (the mesh's indices take a block before the
texture's last three, and the mesh is on the GPU while the texture still has blocks to go). The existing
alternation test `SharedAllowance_RetriesCancelledUploadsAndAdvancesAtlasTextureAndMeshes` and the mesh and
texture upload suites pass unchanged: 29 tests, 4 s.

**Looked at it:** `econ bench presentation --only presentation:frame-load --json` on this PC (Ryzen 9 9950X3D,
RTX 3090, direct3d12, 2560x1440) reported `newMeshesDrawn` 16, `meshUpdateFinished` true, `meshesPending` 0,
`meshInstancesDrawn` 10024, `timesAFrameWaitedForALoad` 0, 0 hitches, median 3.81 ms against a 6.9 ms budget.
The run reports `failed: 1` only because this machine has no recorded baseline, which is the owner's to
record and not this change.

**The frame-wait count:** nothing can raise `timesAFrameWaitedForALoad` any more. The field behind it is left
as a never-raised `readonly` with a comment saying so, rather than removed, because the public API files, the
host, the CLI report and the scenario check that read it are T6's to change along with the choice it records;
T6's `questions.md` entry headed "Owner review:" is where that goes. This task added no "Notes for review"
line.

**Follow-ups noticed (not tasks):** the `lock (_gate)` at the top of `Stage` now guards only the `_stopping`
read and could be a volatile read, which would touch shutdown and so belongs with T4. Items left in either
handoff at `Dispose` are still not drained (T4's subject, carried over from T1).

## 2026-12-27 — T3: prove nothing is lost or staged twice while many threads ask at once

Four threads now hand textures, mesh changes and written rows over at once while frames run, and the test
(`tests/Economicon.Render.Tests/ManyThreadHandoffTests.cs`,
`ManyThreadsAskingWhileFramesRun_StageEverythingOnceInTheOrderEachThreadAsked`) accounts for every one of
them. Each thread creates two textures and changes two meshes in one batch, then writes rows of both textures
in a second; the asks of a thread are strictly sequential, so the order the handoff must keep is the order
that thread made them in, within each kind.

The test is built so the frame a thing reaches the GPU in *is* the order it was staged in: every texture is
64 by 64, exactly one staging block of pixels, and every mesh has 512 vertices, exactly one block, leaving its
three indices a block of their own. A frame's share is that same block, and a chunk of indices can never be
followed in the ring by another one (staging indices hands the next block to a texture, or to the next mesh's
vertices), so a frame here carries exactly one chunk and no two asks can share a frame. The assertions are
then: every ask came in, each thread's texture frames and mesh frames are ascending and distinct, the frames
carried exactly the 426,104 bytes the threads asked for, and `AnythingWaitingToStage` is false at the end.

**Holding the upload thread is what gives the order check teeth.** The first version let the threads ask
freely while frames ran, and it passed even with the batch reversal in `UploadHandoff.Take` deleted: a
thread's two asks of one kind were almost never in the same batch, so reversing a batch changed nothing it
could see. The test now holds the upload thread inside `AfterMeshChunk` with a mesh of its own (the idiom T2's
tests use), lets the four threads hand everything over while frames keep running, and only then lets it go, so
all sixteen items are taken with one exchange. Each round is one batch, by construction rather than by luck.

**Evidence (mutations, each reverted):**
- `Take` without the reversal (batch left newest-first): red, "the textures of thread 0 did not reach the GPU
  in the order it asked for them" and the same for its meshes, for all four threads.
- `Add` as a plain read-then-write instead of the compare-and-swap: red in 2 of 3 runs (a lost update needs a
  real interleaving) with asks that never came and a handoff that still held work; green in the third.
- `Take` reading `_handedOver` instead of exchanging it to null (the same batch taken twice): the staging
  thread died in `MeshVersion.Stage` on a version it had already finished, which aborts the run.

`pwsh -NoProfile -File scripts/check.ps1` gave `GREEN in 49.1s`. The new test ran five times in a row at 441
to 462 ms on this PC with other programs using 57% of it, so it stays well inside the fast tier. The two
"Notes for review" lines are T1's removed tests, already given their reason above; this task added none.

**One line of production code:** `TextureUploads.AnythingWaitingToStage` says whether either handoff still
holds something unfinished, which is what the test reads at the end and what T4 needs for a clean shutdown.
`WaitUntilAChunkIsStaged` now reads it rather than repeating the two `AnythingWaiting` reads. Chose exposing
the pair as one property over making the test reach each handoff: the queues are the upload thread's own and
the count is the only thing another thread may read.

**Looked at it:** `econ bench presentation --only presentation:frame-load --json` on this PC (Ryzen 9 9950X3D,
RTX 3090, direct3d12, 2560x1440) reported `artTexturesOnTheGpu` 100 of 100 with `artTexturesFailed` 0,
`texturesLoaded` 101, `texturesPending` 0, `newMeshesDrawn` 16, `meshUpdateFinished` true, `meshesPending` 0
and `timesAFrameWaitedForALoad` 0: nothing handed over went missing on the real scenario either. Its frame
times are not evidence this run (median 5.95 ms, 493 hitches, against 3.81 ms and none for T2) because the
machine was busy; nothing on the frame path changed here, and the soak under a busy PC is T7's.

**Follow-ups noticed (not tasks):** none new. T4 still has the items left in either handoff at `Dispose`, and
the `lock (_gate)` at the top of `Stage` that now guards only the `_stopping` read.

## 2026-12-27 — T4: end cleanly when disposed with work still waiting

Disposing the renderer with work still in either handoff used to leave a trap: `Add` ends with
`_wake.Set()`, and `Dispose` frees that event as soon as the upload thread has joined, so any thread handing
a texture or a mesh over across the disposal was thrown an `ObjectDisposedException` from inside the engine.
Shutdown now has a protocol in `TextureUploads`: `_stopping` is written once, under the gate but with a
`Volatile.Write` so every other thread can read it without a lock; `Add` counts itself in with
`TakeTheHandoff` and drops the item if the flag is already up; and `Dispose` raises the flag, waits with a
`SpinWait` until the count of threads inside a hand-over is zero, and only then wakes the upload thread, joins
it and frees the event. A thread that read the flag as false is therefore always out of `Add` before the event
goes, and a thread that read it as true never touched the event at all.

The work left in the handoffs is deliberately not drained or released. Nothing else releases it either, so
there is nothing to release twice: a half-carried texture stays the caller's to dispose, and a pending mesh
version stays its `Mesh`'s. Both become releasable the moment the renderer is disposed, because
`Renderer.Dispose` sets `UploadsStopped` right after `_uploads.Dispose()`, and the test asserts both releases
go through. The staging blocks, the one GPU resource the handoff owns itself, are released by the loop at the
end of `Dispose`, which the stopped upload thread cannot be inside: the join comes first.

Also carried out T2's follow-up, which belonged here: the `lock (_gate)` the upload thread took at the top of
`Stage` only to read `_stopping` is now a volatile read, so the loop takes no lock at all until it publishes a
chunk.

`TextureUploads.cs` went one line over the 400-line limit, so what another thread touches to hand work over
moved to `TextureUploads.Handoff.cs`: the two queues, the hand-over count, `AnythingWaitingToStage`, both
`Add` overloads and `TakeTheHandoff`. Chose that split over a shutdown-only part: the disposal is also where
the blocks are released and the ring is owned, which belongs with the rest of the main file.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` gave `GREEN in 174.1s` (build, 29 of 40 test projects,
guard scan) and the whole render suite passed, 332 tests in 18 s. Two new tests in
`tests/Economicon.Render.Tests/HandoffShutdownTests.cs`:

- `Dispose_WithATextureAndAMeshStillWaiting_ReturnsAndStagesNothingMore` — a texture of eight staging blocks
  and a mesh of two fill every block with no frame to free one, so both handoffs still hold unfinished work
  when the renderer is disposed on a thread of its own. It asserts the disposal returns, the work is still
  reported as waiting rather than quietly finished, a texture handed over afterwards neither throws nor is
  staged, and the half-carried texture and the still-pending mesh both release. Red before the change on the
  fourth of those: `ObjectDisposedException ... 'SafeWaitHandle'` out of `TextureUploads.Add`.
- `Dispose_WhileThreadsHandWorkOver_ThrowsOnNeitherThread` — four threads each make and hand over 256
  textures while the renderer is disposed under them. Red 5 runs out of 5 before the change, with the same
  exception carried back from a handing thread; green on 3 runs after it. An earlier version of this test that
  handed over 64 textures made in advance was green 5 out of 5 even with the bug: the loop finished before
  `Thread.Start` of the disposing thread had returned. Making each texture inside the loop is what makes the
  disposal land in the middle of the run rather than after it.

**The third acceptance item** (an upload-thread failure with work waiting still reaching the next frame) has
no new test; `questions.md` A1 records why and what it would take. `Failed` and the throw at the top of
`UploadedBytesOf` are untouched, and nothing a test can do from outside makes SDL's mapping fail.

**Looked at it:** `econ bench presentation --only presentation:frame-load --json` on this PC (Ryzen 9
9950X3D, RTX 3090, direct3d12, 2560x1440) reported `artTexturesOnTheGpu` 100 of 100, `artTexturesFailed` 0,
`texturesLoaded` 101, `texturesPending` 0, `newMeshesDrawn` 16, `meshUpdateFinished` true, `meshesPending` 0
and `timesAFrameWaitedForALoad` 0, and the run ended and tore its renderer down with no error: an ordinary
disposal, with nothing left waiting, still works. Its times are not evidence this run (median 3.89 ms, 59
hitches) because the machine was busy; `failed: 1` is the missing baseline for this machine and the budgets
under that load, both the owner's to judge, and T7's soak is where a busy PC is the point. The two new tests
themselves run against the real SDL GPU device, so the disposal they exercise is the real one.

**No "Notes for review" line was added by this task.** The two the check still lists are T1's removed tests,
with their reason in T1's entry above.

**Follow-ups noticed (not tasks):** `Renderer.CreateTexture` and `IRenderer.WriteTexture` do not throw
`ObjectDisposedException` after the renderer is disposed, the way `CreateMesh` and `Mesh.UpdateAsync` do; with
this change the texture is now quietly dropped instead of throwing from inside the engine, which is better but
still not what the mesh side does. Worth one guard each, outside this goal.

## 2026-12-27 — T5: keep the frame and the upload thread free of allocation

Nothing the handoff does allocates, on either side, and the numbers are the same as before the goal started.
Two new tests in `tests/Economicon.Render.Tests/HandoffAllocationTests.cs` and one assertion added to an
existing one:

- `Add_RoundAfterRoundOfItemsTakenAndFinished_AllocatesNothing` — 20 rounds of 8 items handed over, taken as
  one batch and finished with, over an item type of the test's own, so what is measured is the queue and not a
  texture or a mesh: **0 bytes**, and every item comes back out in the order it went in.
- `CreateTexture_DuringFrameAfterFrame_AllocatesOnlyTheTextureAndNothingOnTheUploadThread` — the same texture
  measured twice, made inside a frame with a renderer to hand it to and made with none: **2,176 bytes both
  ways** over 16 measured rounds (136 bytes a texture, the object itself), and **0 bytes** on the upload thread
  while it stages all 20 of them.
- `MeshUploadTests.SharedAllowance_RetriesCancelledUploadsAndAdvancesAtlasTextureAndMeshes` already measured
  the frame thread while a mesh, a texture and a write are all in flight; it now reads the upload thread's count
  beside it (`Allocation.MeasureEveryThread`): **0 and 0**.

Writing rows of a texture during frames was already covered on both threads by
`TextureWriteTests.WriteTexture_FrameAfterFrame_AllocatesNothingOnEitherThread`, and frames while a texture is
still uploading by `TextureUploadTests.Frames_WhileTheLargestTextureIsStillUploading_AllocateNothingOnEitherThread`.
Both go through the same `TextureUploads.Add(Texture)` the hand-over uses, and neither file was touched by this
goal, so they measure the new path with assertions written before it.

**Both numbers, same machine (Ryzen 9 9950X3D, Windows, RTX 3090, 32 logical processors):** measured on `main`
(commit c7650903) in a throwaway worktree with the same two measurements copied in, and on this branch.

| Measurement | Before (main) | After (this branch) |
|---|---|---|
| Creating a texture in a frame, frame thread | 2,176 B (= the 2,176 B the textures themselves cost) | 2,176 B (= the same 2,176 B) |
| Creating a texture in a frame, upload thread | 0 B | 0 B |
| A mesh, a texture and a write in flight, frame thread | 0 B | 0 B |
| A mesh, a texture and a write in flight, upload thread | 0 B | 0 B |

The worktree was created with `git worktree add --detach`, measured, and removed with `git worktree remove`;
nothing else on the PC was touched.

**Evidence the tests have teeth (both mutations reverted):**
- One small object allocated per hand-over in `UploadHandoff.Add`, which a queue of nodes would cost: red on
  both, 3,072 B (128 items × 24) on the handoff test and 2,560 B against the expected 2,176 on the texture test.
- `Take` reversing a batch through a `List<T>` instead of the pointer walk, the obvious alternative
  implementation: red on both, 2,816 B on the handoff test and **1,408 B on the upload thread** of the texture
  test, which is the "none on the upload thread" half of the goal item.

**Why the texture test compares two measurements instead of asserting zero** (questions.md A2): creating a
texture hands the caller a `Texture`, and changing a mesh starts a task to prepare it, so neither can cost
nothing. The test measures the same texture made with a renderer to hand it to and made with none, and asserts
the two are equal: any byte the handoff allocated shows as a difference, with no magic number to maintain.

`pwsh -NoProfile -File scripts/check.ps1` gave `GREEN in 64.9s` (build, 9 of 40 test projects, guard scan).
The fixture's two tests ran in 962 ms together, inside the fast tier. This task added no "Notes for review"
line; the two the check lists are T1's removed tests, with their reason in T1's entry.

**Looked at it:** `econ bench presentation --only presentation:frame-load --json`, built in Release, on this PC
(direct3d12, RTX 3090, 2560x1440) reported `allocatedOnTheTickThread` **0** over 10,240 measured frames while
100 art textures, an atlas refill and 16 new meshes went to the GPU through the handoff
(`artTexturesOnTheGpu` 100 of 100, `artTexturesFailed` 0, `atlasRefills` 1, `newMeshesDrawn` 16,
`meshUpdateFinished` true, `texturesPending` 0, `meshesPending` 0, `timesAFrameWaitedForALoad` 0): the real
scenario allocates nothing on the thread running frames either. Its frame times are again not evidence
(median 5.34 ms, 339 hitches, 99th percentile and maximum over budget, baseline for this machine still
missing) because up to four agents share this PC; that is T7's subject.

**Follow-ups noticed (not tasks):** the bench reports the loading and upload threads as one number
(`bytesTheLoadingThreadsAllocated`, `src/Economicon.Host/GameHost.cs:300`), so the upload thread's own
allocation cannot be read from a scenario, only from a test through `BytesTheUploadThreadAllocated`. Splitting
them would make the upload thread visible to an agent running a scenario; outside this goal's scope.

## 2026-12-27 — T6: the frames' wait count is gone; the scenarios check where the loading happened

`timesAFrameWaitedForALoad` could only ever read zero after T1 and T2, so it is replaced by a count of the
textures the handoff carried to the GPU **on a thread that was not running frames**, and each loading scenario
now fails when that count falls behind the art textures that reached the GPU. A3 in questions.md records the
choice for the owner.

**Every lock and wait a frame can still reach in this handoff, read off the code as it stands:**

| Where | What a frame does there | Lock or wait |
|---|---|---|
| `Renderer.CreateTexture` → `TextureUploads.Add(Texture)` (`TextureUploads.Handoff.cs:54`) | hands a texture over | none: two `Interlocked` operations and `AutoResetEvent.Set`, which never waits |
| `IRenderer.WriteTexture` → the same `Add` (`Renderer.Textures.cs:150`) | hands written rows over | none, the same path |
| `Mesh.UpdateAsync` → `TextureUploads.Add(MeshVersion)` (`Handoff.cs:31`) | hands a changed mesh over | none; the hand-over runs on the preparation task, not the frame |
| `TextureUploads.UploadedBytesOf` (`TextureUploads.cs:188`) | takes the staged chunks and records their copy | none: `Volatile`/`Interlocked` reads of the ring only |
| `TextureUploads.FrameFinished` / `FrameCancelled` (`:245`, `:274`) | hands copied rows to their textures, frees blocks | none |
| `Renderer.BeginFrame` → `TextureUploads.FramesRunOn` (`Renderer.cs:177`) | says which thread runs frames | none: one volatile store (new in this task) |

Nothing on a frame path takes `_gate`. The three places that still do are the upload thread's own
(`Stage`, `TryStage`, `Failed`), the renderer's construction (waiting once for the upload thread to count its
start), disposal, and the two test helpers (`HoldsBlock`, `WaitUntilAChunkIsStaged`).

**Two waits a frame's own thread can still reach, both outside the handoff and outside a frame:**
- `Renderer.TryStartPreparingAMesh` (`Renderer.Meshes.cs:57`) takes `_preparing`, which mesh preparation tasks
  also take. A frame calling `Mesh.UpdateAsync` can wait on it. It is held across three field writes, never
  across I/O or GPU work, and the upload thread never touches it: it is the renderer's shutdown bookkeeping,
  not this handoff. Counting waits on it was the rejected option in A3.
- `Texture.Dispose` (`Texture.cs:127`) waits for submitted frames when the texture is still being carried.
  That is the GPU's own time, taken between frames by the thread disposing the texture, not inside a frame.

### Decision: what replaces a count that can only be zero (T6, 2026-12-27)
**Options:** (a) point the count at `Renderer._preparing`, the one lock a frame can still wait on anywhere on
this path — it would be a true measurement, but of a few field writes for shutdown safety, under a name that
says "a frame waited for a load"; (b) count the textures copied on a thread that was not running frames, and
have the scenarios fail when that falls behind the art textures on the GPU; (c) leave the zero, which the goal
forbids.
**Sources:** the code as it stands, listed in the table above; no external source settles a naming question.
**Chosen:** (b). It is the positive form of what the old count was evidence for — the loading work happened
somewhere other than the frame — and it can fail two real ways: nothing was carried at all, or a frame copied a
texture itself. (a) would keep a number alive by pointing it at something it was never about.

**What changed:**
- `TextureUploads._framesBlocked` → `_carriedOffTheFrameThread` and `_frameThread`, counted in
  `CountTheTextureCarried` (`TextureUploads.Staging.cs:66`) where a texture's last rows are copied, and only
  where the copying thread is not the one the frames run on.
- `Renderer.BeginFrame` now tells the handoff which thread runs frames (`FramesRunOn`), replacing a
  `_frameThread` field on `Renderer` that nothing read.
- `Renderer.TimesAFrameBlockedOnTheTextureHandoff` → `TexturesCarriedOffTheFrameThread`;
  `GameHost.TimesAFrameWaitedForALoad` → `TexturesCarriedOffTheFrameThread`.
- Frame-load scenario: the report field `timesAFrameWaitedForALoad` → `texturesCarriedOffTheFrameThread`, and
  its fault line now reads "N textures were copied to the GPU away from the frames and M art textures reached
  it, where a frame copies none of them itself" whenever the count is below the art textures on the GPU
  (`FrameLoad.Resources.cs:141`).
- Art-load pass: the count `frame-thread-blocked-on-the-texture-handoff` → `textures-carried-off-the-frame-thread`
  and its JSON field likewise. Its test asserted the old count was `>= 0`, which nothing could fail; it now
  asserts every art texture was carried off the frame thread.

**Tests (all in the fast tier):**
- `TextureLoadTests.TexturesCarriedOffTheFrameThread_AfterAFramesTextureReachedTheGpu_CountsThatTexture` — one
  art texture through frames, counted as 1.
- `TextureLoadTests.TexturesCarriedOffTheFrameThread_AfterFramesThatCarriedNoTexture_CountsNone` — the half
  that lets the scenario check fail.
- `TextureUploadTests.TextureCarried_ByTheThreadTheFramesRunOn_IsNotCounted` — the handoff is told the frames
  run on the very thread that copies, and the second texture it copies is not counted. This is the only way to
  reach "a frame copied it itself" from outside, and it is what a change that copied inside a frame amounts to.
- `FrameLoadScenarioTests` and `ArtLoadScenarioTests` assert the new field is at least the 100 art textures.

**Evidence the tests have teeth (both mutations reverted):**
- Counting without the thread comparison: `TextureCarried_ByTheThreadTheFramesRunOn_IsNotCounted` red, the
  only failure of the three (expected 1; the second texture was counted too).
- Comparing the threads the wrong way round (`==` for `!=`): both `TexturesCarriedOffTheFrameThread` tests red
  (expected 1, was 0).
- Dropping the `CountTheTextureCarried()` call does not even build: the analyzers refuse the unused member.

`pwsh -NoProfile -File scripts/check.ps1` gave `GREEN in 266.4s` (build, 29 of 40 test projects, guard scan).

**Notes for review this task added, with their reasons:**
- `TimesAFrameBlockedOnTheTextureHandoff_AfterFramesCarriedATextureToTheGpu_CountsNone` renamed to
  `TexturesCarriedOffTheFrameThread_AfterAFramesTextureReachedTheGpu_CountsThatTexture`: it asserted the
  removed count was zero, and now asserts what replaced it. The other two names the check lists are T1's.
- `src/Economicon.Render/PublicAPI.Unshipped.txt` and `src/Economicon.Host/PublicAPI.Unshipped.txt` changed:
  one declared property renamed in each, which is the task's own subject. Both counts are unshipped.
- `CreateTexture_OnAnotherThreadWhileAFrameIsOpen_NeitherWaitsForTheHandoffNorCountsAFramesWait` renamed to
  `CreateTexture_OnAnotherThreadWhileAFrameIsOpen_DoesNotWaitForTheHandoff` and two assertions on the removed
  count dropped from `TextureUploadTests` (`TextureHandedOver_WhileTheWorkerGateIsHeld_IsTakenAtOnce`,
  `TextureSubmissions_WhileWorkerGateIsHeld_RecordCancelRetryAndRetireWithoutWaiting`): each of those tests
  keeps the assertion that carries it (the thread finished while the gate was held; the worker is still alive
  and the retried bytes match).

**Looked at it:** `econ bench presentation --only presentation:frame-load --json`, built in Release, on this PC
(direct3d12, RTX 3090, 2560x1440) reported `texturesCarriedOffTheFrameThread` **123** beside
`artTexturesOnTheGpu` 100 of 100, `artTexturesFailed` 0, `texturesLoaded` 101, `atlasRefills` 1,
`newMeshesDrawn` 16, `meshUpdateFinished` true, `texturesPending` 0, `meshesPending` 0,
`allocatedOnTheTickThread` 0 and `framesShortOfTheWholeScene` 0 over 10,240 measured frames: the handoff
carried the 100 art textures, the scene's own eight and the atlas pages, every one of them away from the
thread running frames, and the scenario's resource work reported no fault. Its times are again not evidence
(median 3.80 ms, 40 hitches, 99th percentile and maximum over budget, `failed: 1` for those and the missing
baseline for this machine) because up to four agents share this PC; that is T7's subject.

**Follow-ups noticed (not tasks):** `Renderer._preparing` is the only lock a frame's own thread can still wait
on anywhere near this path, and nothing measures it. If the owner ever wants a frame-wait number again, that
is where one would go — a count of the times a frame found it held, which a test can make non-zero by holding
it from another thread while a frame changes a mesh. Outside this goal.
## 2026-12-27 - T7: the frame-load scenario soaked under a busy PC

**What ran.** No source changed in this task. A soak harness in `tmp/t7-soak/soak.ps1` (scratch, not
committed; `scripts/` is the owner's) runs the acceptance test N times in a row and records, per run, the
seconds it took, whether it passed, the share of all 32 processors that were busy while it ran
(`scripts/machine-load.ps1`'s job accounting plus `GetSystemTimes`), the average of the `GPU Engine`
utilization counters, how many load generators were still alive, and the test's own printed frame counts. The
load is N `pwsh` processes spinning at below-normal priority, stopped by the harness when it ends; the owner's
game and the other three agents keep their priority over them. The command:

```
pwsh -NoProfile -File tmp/t7-soak/soak.ps1 -Runs 50 -Spinners 48
# each run: dotnet test tests/Economicon.Cli.Rendering.Tests -c Release --no-build \
#   --filter FullyQualifiedName~FrameLoad_OverItsMeasuredWindow_LoadsItsArtReadsAFontAndRefillsTheAtlasWithoutWaiting \
#   --logger 'console;verbosity=detailed'
```

**The acceptance run.** 50 runs in a row, all passed, with 48 spinners holding the processors at **100 % for
every one of the 50** (gpu 0-93 %, the other agents' own drawn tests): 28.0 s least, 43.0 s median, 114.0 s
most, 2,402 s in all. The art took 359 to 3,871 frames to arrive depending on how starved the loading threads
were, and every run still ended with its hundred textures on the GPU, its font read, its atlas refilled and
the composition whole. A second 50 in a row passed at 55-58 % busy (16 spinners), 5.4 s median, before the
heavy one. `tmp/t7-soak/soak-acceptance-heavy.log` and `soak-acceptance.log` hold both.

**Two failures earlier in the night, in 190 runs in all, both recorded here.**

- *Run 27 of the first soak, 4,540 s, the wait gave up.* 73 of the 100 art textures had reached the GPU after
  315 frames in the wait's 20 minutes, and the test's own fault line said so. The art arrived at the rate it
  always does per frame (1 per 4.3 frames there, 1 per 4.9 in a healthy run): what was wrong is that a frame
  of this small scene took 3.8 s instead of 2 ms, about 2,000 times its normal cost, for 69 minutes, while the
  processors averaged 13 % and no display-driver or power event appears in the Windows system log for that
  window. The run after it took 440 s and passed, then 20 s, then 4.4 s: something outside this process held
  the machine or the GPU for about an hour and let go. Nothing in the handoff is implicated: the loading kept
  exactly the pace the frames gave it.
- *Run 28 of the second soak, the teardown threw.* Every assertion passed; disposing the scene threw
  `InvalidOperationException: Run frames until the mesh replacement completes before disposing it.` from
  `Mesh.Dispose` (`src/Economicon.Render/Mesh.cs:119`) under `FrameLoad.Dispose`
  (`src/Economicon.Cli/FrameLoad.cs:242`). So a mesh still had a replacement pending after
  `DrawUntilTheGpuHasEverything` (`FrameLoad.Setup.cs:279`) judged that nothing was still being carried.
  `tmp/t7-soak/run-28-failed.log` keeps it.

**What I did to find the teardown fault, and what it cost.** A build that threw whenever the drain loop was
entered at all, with the frame count and what was still pending, ran 53 times and never threw: on a healthy
run `DrawUntilTheGpuHasEverything` returns at its first check and the loop never runs. A second build that
caught the disposal and reported the field mesh's `IsReady`/`IsPending`, the upload run's worker status and
each of its sixteen meshes ran 40 times at 100 % busy with 48 spinners and never fired. Both diagnostic builds
were reverted (`git checkout --`); nothing of them is committed. Reading the code did not settle it either:
`Mesh.Publish` and `Mesh.FinishReplacement` both run on the frame thread (`Renderer.Frames.cs:187`
`FrameFinished` under `Retire`), the only other writer of `_pending` is the upload run's worker thread calling
`original.UpdateAsync`, and `UploadRun.Pending` reports true while that worker has not completed - so on paper
the early return cannot be taken while a mesh is pending. One thing is plainly loose and is the first place to
look next: `UploadRun.Pending` (`src/Economicon.Cli/UploadRun.cs:75`) tests `mesh.IsReady` for its sixteen
meshes, while the condition `Mesh.Dispose` actually enforces is `mesh.IsPending`, and it says nothing at all
about the seventeenth mesh it replaces (the field's own), leaving that to `MeshField.Pending`. I did not change
it: with no failing test to show the window is reachable there is nothing to prove a fix by, and a guess in
teardown code is worth less than the note. See A4.

**The scenario's own report, read after the soak.** `dotnet run --project src/Economicon.Cli -c Release
--no-build -- bench presentation --only presentation:frame-load --json`, on this PC quiet (direct3d12, RTX
3090, Ryzen 9 9950X3D, 2560x1440, 10,240 measured frames). `resourceWorkInTheMeasuredWindow` reports
`texturesCarriedOffTheFrameThread` **123** beside `artTexturesOnTheGpu` 100 of 100, `artTexturesFailed` 0,
`framesWhileTheArtArrived` 131, `fontsRead` 3, `atlasRefills` 1, `newMeshesDrawn` 16, `meshUpdateFinished`
true, `mostUploadBytesAFrame` 2,097,152 of 2,097,152 allowed, and `bytesTheLoadingThreadsAllocated`
435,108,880; `everyMeasuredFrameDrew` reports `framesShortOfTheWholeScene` 0 and
`allocatedOnTheTickThread` 0. The handoff carried the hundred art textures, the scene's own eight and the
atlas pages - 123 in all - every one of them away from the thread the frames run on, and the count is a
positive measurement that the scenario faults on when it falls below the art textures on the GPU: no count in
this report can only be zero. The times of this quiet pass were median 3.56 ms, 99th percentile 3.77 ms,
maximum 6.84 ms and 0 hitches, inside the row's 6.9/6.9/13.9 ms budget; the pass still reports `failed: 1`,
and its only failure is "the baseline for this machine is missing, so nothing says whether it got slower" -
recording a baseline is the owner's, so it stays missing.

**Follow-ups noticed (not tasks).**
- `UploadRun.Pending` should test `IsPending`, not `IsReady`, and should cover the mesh it replaces as well as
  the sixteen it makes; the drain in `FrameLoad.Setup.cs:279` gives its 4,096 frames up silently and then
  disposes anyway, which is what turned the teardown fault into a confusing message instead of a clear one.
  Both belong to whoever reproduces the run-28 failure.
- The frame-load row has no baseline for this machine, so `econ bench presentation` can never report "passed"
  here until the owner records one on a quiet PC.

## 2026-12-27 — Adversary round 1

**Verdict: FIX FIRST.** One blocking finding, taken as T8; the rest are notes, follow-ups and risks, recorded
below. The reviewer ran `scripts/check.ps1` in its own worktree at `18918625` and got RED twice, both times
only on the 3 s fast-tier wall-clock limit in projects this goal does not touch
(`Help_AdvertisesOneFormatForEveryWriterTheEngineHas`, `Click_OfTheStopButtonByItsId_...`, three `Plots_...`,
`AFrameWithEveryToolOpen_...`), a different set each run while four agents share the PC. Nothing in
`Economicon.Render`. The slow tiers it ran in Release passed whole: `Economicon.Cli.Rendering.Tests`
`TestCategory=Slow` 39 of 39 (the goal's acceptance test among them), `Economicon.Render.Tests`
`TestCategory=Slow` 24 of 24, and the whole Render suite 336 of 336 repeatedly. `check.ps1 -Full` on this
commit in the goal's own worktree was `GREEN in 830.0s`, which is what CI runs.

**The finding (blocking, now T8).** `TryStage`
(`src/Economicon.Render/TextureUploads.Staging.cs:97-120`) unlinks a finished item outside `_gate`
(`_textures.Finished(texture); CountTheTextureCarried();` or `_meshes.Finished(mesh)`) and publishes its chunk
inside the `lock (_gate)` that follows. In the gap, the handoff already says nothing is left to stage while the
last chunk is not yet visible, so `AnythingWaitingToStage` can be false with `_stagedCount` still 0 and
`WaitUntilAChunkIsStaged` returns true having waited for a chunk no frame can carry. Before this goal the
unlink and the publish were one critical section, so the window did not exist. About thirty call sites in four
test projects decide "a chunk is ready" from that helper, including this goal's own T1 and T3 tests — a new
chance failure in the suite whose chance failure the goal set out to remove. The reviewer proved it by widening
the window with a 1 ms busy-wait between the unlink and the lock and nothing else: `Failed: 7, Passed: 329`,
among them `ManyThreadsAskingWhileFramesRun_StageEverythingOnceInTheOrderEachThreadAsked` (T3's own),
`TexturesHandedOverInSeveralBatches_AreStagedInTheOrderTheyWereAskedFor` (T1's own),
`TextureSubmissions_CancelAndRetry_KeepEachBlockUntilItsFence`, two `WriteTexture_FrameAfterFrame_...` cases
where `Texture.Dispose()` threw because the texture never finished, and two
`Recovery_RetriesOnlyTheFailedFrameAndCountsAnUnavailableImage` cases where `UploadedBytes` was 0 right after
the wait helper had returned true. Moving the unlink block inside the same lock, ahead of the publish, gives
`Passed: 336, Failed: 0` with the 1 ms widening still in place. No frame path takes `_gate` (the table in T6
above), so the fix costs a frame nothing. Accepted as stated: this is the goal's own mechanism and its own
tests, so it is a *Done when* item, not a follow-up.

**The one risk taken into T8 as well.** Disposal writes `_stopping` under the lock and then reads
`_handingOver` in its spin, while a producer increments `_handingOver` with a full fence and then reads
`_stopping`. That store-load pair needs a full fence on the disposal side too, or `_wake.Set()` can run after
`_wake.Dispose()`. On x64 the monitor exit almost certainly supplies one and 20 rounds of 8 threads and 512
hand-overs never hit it, but the engine targets ARM64 as well and the close is one interlocked read. It is
Done-when item two's subject ("a renderer disposed with work still waiting ends cleanly"), so it goes in T8
rather than a follow-up, with the entry saying plainly that no test can provoke it.

**What the reviewer could not break.** 8 producers of 50,000 items each with a concurrent consumer: nothing
lost, nothing taken twice, every producer's own order kept — and the same probe fails when `Add`'s
compare-and-swap is replaced by a read-then-write, so it has teeth. Large-batch variant: exact. 20 rounds of 8
threads and up to 512 textures with `Renderer.Dispose()` landing in the middle: no throw, every disposal
returned, and the probe fails at round 0 with `ObjectDisposedException` when `TakeTheHandoff`'s stopping check
is removed. Disposal with 8 mesh preparations in flight: returned every time, no faulted task, every mesh
released. 12 rounds of 16 concurrent mesh replacements through the real renderer, 9 times over (an attempt to
reproduce A4's run-28 teardown failure as a lost mesh version): every version reached the GPU, `IsPending`
always cleared, `AnythingWaitingToStage` false at the end. 4 threads handing over 64 textures each while frames
ran: all 256 ready and `TexturesCarriedOffTheFrameThread` exactly 256. Visibility checked from the CLI:
`econ bench presentation --only presentation:frame-load --json` reported `texturesCarriedOffTheFrameThread`
123 beside `artTexturesOnTheGpu` 100 of 100 and `allocatedOnTheTickThread` 0, median 3.66 ms, 99th percentile
4.11 ms, maximum 6.56 ms, 0 hitches against the 6.9/6.9/13.9 ms budget; `econ bench engine-render --only
engine-render:art-load --json` reported `textures-carried-off-the-frame-thread` 108 beside
`textures-on-the-gpu` 100, median 2.03 ms, 0 hitches. The only failure in either is the missing baseline for
this machine, which is the owner's to record. Every "Notes for review" line has its reason in progress.md under
T1 or T6, and no process file, package, budget or baseline was touched.

**Follow-ups the round added (not tasks).**
- `TexturesCarriedOffTheFrameThread` counts every hand-over, not every distinct texture (a re-written texture
  again, each atlas page), so the frame-load fault line compares 123 with 100 art textures and up to 23 art
  textures could in principle be copied on the frame thread without the check firing. A per-art-texture
  comparison would be tighter. Agreed, and outside this goal: the count still fails the two real ways A3 names.
- `CarryAtOnce` (the renderer's own startup pictures) stages on the calling thread and is not counted at all,
  so work routed through it escapes the new count. Agreed; nothing routes art through it today.
- Two threads calling `WriteTexture` on the same texture would push one item twice and corrupt the queue: the
  `IsReady`/`IsCarryingAWrite` guard is check-then-act. The locked queue had the same hazard and nothing in the
  repo does it, so it is a boundary, not a defect — but it deserves a guard that throws rather than corrupts.
- `Renderer._preparing` is still a lock a frame's own thread can wait on when it changes a mesh, uncounted and
  untested (already written up in T6 and A3).
- The guard against a lost-update `Add` is probabilistic: the mutation survived 1 run of the Render suite in 5
  here, matching this goal's own "2 of 3" note. True of concurrency guards generally; nothing to do.
- A4's run-28 teardown failure is still unexplained and the reviewer could not reproduce any lost mesh version.
- The fast gate is red on this PC from unrelated fast-tier time limits under four agents' load. Not this
  goal's, but it will hide real failures from the next goal's `check.ps1` if it persists on a quiet machine.

## 2026-12-27 — T8: publish a staged chunk and unlink the item it finished as one step

**The fix.** `TryStage` (`src/Economicon.Render/TextureUploads.Staging.cs:97-122`) now unlinks the finished
item inside the same `lock (_gate)` that publishes its chunk, the unlink still first so a frame may start
another write as soon as the last chunk is visible. Before this, the unlink sat outside the gate and the gap
between the two was a window in which `AnythingWaitingToStage` was already false while `_stagedCount` was
still 0, so `WaitUntilAChunkIsStaged` returned true having waited for a chunk no frame could carry (adversary
round 1). No frame path takes `_gate`: the table in T6 above is unchanged by this - `TryStage` was already
one of the upload thread's own three places that take it - so the fix costs a frame nothing. The gate now
also covers two pointer writes and one interlocked decrement (`UploadHandoff.Finished`), all on the upload
thread, which takes no other lock inside it.

**The test that proves it** (`tests/Economicon.Render.Tests/TextureUploadTests.cs:217`,
`TextureFinished_WhileItsChunkCannotBePublished_IsStillWaitingToStage`). The test thread holds `WorkerGate`,
which stops the chunk being published and nothing else: handing the texture over takes no lock and the rows
are copied outside the gate, so the upload thread runs right up to the publish and blocks there. It waits for
`ThreadThatStagedTheLastTexture` to show the rows were copied, then gives an unlink outside the gate 50 ms to
show itself (fifty times the 1 ms window the reviewer needed) and asserts the handoff never said nothing was
left to stage. Deterministic in the green direction: after the fix the unlink cannot happen at all while the
gate is held. Red before the fix in 51 ms (`Expected: False, But was: True`), green after in 86 ms.

**The 1 ms widening, as the acceptance asks.** A 1 ms busy-wait between the unlink and the lock, and nothing
else, run over the whole `tests/Economicon.Render.Tests` suite in Debug on this PC:

| Code | Result |
|---|---|
| the fix, widened | `Passed: 337, Failed: 0` |
| the unlink back outside the gate, same widening | `Failed: 17, Passed: 320` |
| the fix, no widening | `Passed: 337, Failed: 0` (9 s) |

The reviewer's own widened run on the pre-fix code was `Failed: 7, Passed: 329`; this PC lost 17, among them
`ManyThreadsAskingWhileFramesRun_StageEverythingOnceInTheOrderEachThreadAsked` (T3's),
`TexturesHandedOverInSeveralBatches_AreStagedInTheOrderTheyWereAskedFor` (T1's), four
`QueuedMesh_SurvivesMidFrameDrain` cases, both `Recovery_RetriesOnlyTheFailedFrameAndCountsAnUnavailableImage`
cases and `TextureSubmissions_CancelAndRetry_KeepEachBlockUntilItsFence`. The widening was reverted with
`git checkout --` both times; nothing of it is committed, and the suite's 337 includes the new test.

**The disposal fence** (`src/Economicon.Render/TextureUploads.cs:304-312`). `Interlocked.MemoryBarrier()`
between disposal's store of `_stopping` under the lock and its read of `_handingOver` in the spin, with the
comment saying why: a thread handing work over does the mirror image (an interlocked increment of the count,
then a read of the flag), and without a full fence on the disposal side a processor with a weaker memory model
than x64 - the engine targets ARM64 - may let the read of the count run before the store of the flag is
visible, so `_wake.Set()` could run after `_wake.Dispose()`. No test can provoke this: on x64 the monitor exit
almost certainly supplies the fence already, and the reviewer's 20 rounds of 8 threads and 512 hand-overs
never hit it. The shutdown tests stay green (`HandoffShutdownTests` 2 of 2, 771 ms).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` `GREEN in 119.5s` and, after the goal files were
written, `GREEN in 110.5s` (29 of 40 test projects, build ok, fast tests ok, guard scan ok). Four other runs
of it today were RED, every time only on
`Plots_AfterTheLayoutWasReadAgain_GoOnGainingPoints` taking 3.3-3.4 s against the 3 s fast-tier limit - a test
in `Economicon.DevTools.Tests`, a project this goal's diff does not touch, which takes 3 s on its own on a
quiet PC. The green run is green because other programs crossed 10 % of the PC and the time limit went
unjudged. That is the same pre-existing fragility adversary round 1 recorded as a risk, now reproduced on a
quiet machine: it is not this goal's to fix (speeding that test up or moving it to the slow tier is a change in
another goal's area, and moving it is the owner's call), and it is listed for him in the summary. This change
added no new "Notes for review" lines; the five listed are T1's and T6's, each with its reason above.

**What I looked at, not only the tests.** `dotnet run --project src/Economicon.Cli -c Release --no-build --
bench presentation --only presentation:frame-load --json` on this PC (direct3d12, RTX 3090, Ryzen 9 9950X3D,
2560x1440, 10,240 measured frames): `texturesCarriedOffTheFrameThread` **123** beside `artTexturesOnTheGpu`
100 of 100, `artTexturesFailed` 0, `framesShortOfTheWholeScene` 0, `meshUpdateFinished` true, `atlasRefills` 1,
`newMeshesDrawn` 16, `mostUploadBytesAFrame` 2,097,152 of 2,097,152 allowed, `allocatedOnTheTickThread` 0,
`texturesPending` 0 and `meshesPending` 0 at the end. Median 3.51 ms, 99th percentile 3.73 ms, maximum
5.41 ms, 0 hitches against the row's 6.9/6.9/13.9 ms budget - the same as T7's 3.56/3.77/6.84 ms, so holding
the gate over the unlink costs the frames nothing measurable. The run's only failure is still the missing
baseline for this machine, which is the owner's to record.

**Follow-ups noticed (not tasks).** None new. The three the round left open stand: the per-art-texture
comparison, `CarryAtOnce` going uncounted, and a guard that throws when two threads write the same texture.

## 2026-12-27 — Adversary round 2

**Verdict: SHIP.** No findings. Round 2 was the confirming round: it checked only round 1's two fixes, each
with a test that fails when the fix is reverted, and swept nothing new ("noticed, not swept: nothing severe").
It reviewed head `40020d6f` in its own detached worktree and got `GREEN in 193.9s` from
`scripts/check.ps1` there (build 69.4 s, fast tests 111.1 s over 29 of 40 test projects with the 3 s fast-tier
limit left unjudged at 24 % PC load, guard scan 13.3 s, the same five pre-existing "Notes for review" lines),
plus `tests/Economicon.Render.Tests -c Release --filter TestCategory=Slow` 24 of 24.

**Fix 1, the unlink/publish window (`b546a15d`), confirmed.**
`TextureFinished_WhileItsChunkCannotBePublished_IsStillWaitingToStage` passes with the fix (1 of 1, 181 ms) and
fails with the unlink moved back above `lock (_gate)` and nothing else changed (1 failed, 85 ms, "the handoff
said nothing was left to stage while its last chunk could not be published yet"). The reviewer judged the test
proves the invariant rather than passing by luck: holding `WorkerGate` parks the upload thread at the publish,
so the green direction is forced rather than timed; the 8x4 texture is 128 bytes against a 16,384-byte chunk
budget, so `RowsLeftToStage == 0` on the first chunk and the unlink branch really is the one under test; and the
60 s `CameTrueWithin` is asserted, so a thread that never arrived cannot pass silently. Its own 1 ms-widening
probe over the whole Render suite in Release reproduced T8's table: fix in place `Passed: 337, Failed: 0`
widened and unwidened, fix reverted and widened `Failed: 15, Passed: 322` (T8 recorded 17 here, round 1 saw 7 -
the chance spread of the same defect, in the same test families). It re-derived the T6 lock table from the
source and found it unchanged: the only takers of `_gate` are the upload thread's own three, the renderer's
construction wait, `Dispose` and the two test helpers, and every frame-path entry still takes no lock.

**Fix 2, the disposal fence (`f4936c29`), confirmed.** `Interlocked.MemoryBarrier()` sits after the `lock
(_gate)` block that writes `_stopping` and before the spin that reads `_handingOver` - exactly the store-load
pair round 1 named - and a full fence is the right instrument, because `Monitor.Exit` is only a release and
does not stop the later load being hoisted above the store on a weaker model. The reviewer judged the entry's
"no test can provoke it" honest rather than cover: on x64 the monitor exit compiles to an interlocked
operation that already drains the store buffer, so the window needs ARM64 hardware to appear and nothing in
the repo runs there; it found no testable sibling hidden behind the claim.

**No regression from the two commits.** `git diff 18918625..HEAD -- tests/` adds 60 lines and removes none: no
test removed, skipped or loosened, no budget raised, no suppression added, no process file touched. The whole
Render suite is 337 of 337 in Release. Nothing was added to plan.json; there is nothing for the owner to settle
and no disagreement to record.

## 2026-12-27 — The full gate at finish

`pwsh -NoProfile -File scripts/check.ps1 -Full` is run locally at finish because this goal changed what the
graphics card draws (`src/Economicon.Render`; workflow doc, *Review once per goal*).

The first attempt was `RED in 1,009.6s` on one test, and the failure was the session's own:
`BaseBuildCacheTests.Of_ACommit_LeavesNothingInTheWorktreeItRanIn_AndOneFolderInTheCache` compares the
worktree's `git status` before and after the run, and this session appended the adversary round-2 entry to
progress.md while the run was in flight (`M work/frame-handoff/progress.md` in "after", absent from "before").
Build ok, guard scan ok, every other test green, nothing in `Economicon.Render`. Re-run with every goal file
committed and the worktree left alone for the whole run.

The re-run, with the worktree left alone for its whole 16 minutes: `GREEN in 953.5s` (build 74.9 s, all tests
873.3 s, guard scan 5.2 s, the same five "Notes for review" lines). That is the gate CI runs on the pull
request.
