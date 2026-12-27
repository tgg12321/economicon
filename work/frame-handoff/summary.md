# No waiting for pictures

## For the owner
**What changed for you:**
- Frames never wait for a picture or shape to load
- A test that failed by chance can no longer fail that way
- The loading check now proves the work happened off the frames

**Before you merge:**
- Record a speed baseline on a quiet PC; the loading speed check cannot pass here without one
- Two decisions are marked for your review in the questions list; you can reverse either

## Details

### What was built

The frame thread no longer takes any lock to hand a texture or a mesh to the upload thread. Both kinds now go
over a lock-free handoff (`UploadHandoff<T>`, `src/Economicon.Render/UploadHandoff.cs`): a producer pushes with
one compare-and-swap, the single consumer takes the whole list with one exchange and reverses it, so items are
staged in the order they were asked for within each kind and the two kinds still take whole blocks in turn.
`Add(Texture)`, `Add(MeshVersion)`, `UploadedBytesOf`, `FrameFinished`, `FrameCancelled` and `FramesRunOn` take
no lock at all; the only takers of the upload thread's `_gate` are that thread's own three places, the
renderer's construction wait, `Dispose` and two test helpers. Disposal drains what is still waiting, releases
every resource and stages nothing afterwards, with a full fence between its stop flag and its read of the
hand-over count. The frame-wait count is gone and is replaced by `TexturesCarriedOffTheFrameThread`, which
counts the textures whose rows were copied on a thread other than the one running frames, and each loading
scenario fails when that count falls below the art textures that reached the GPU (A3).

How to see it working:

- `pwsh -NoProfile -File scripts/check.ps1 -Full` — the whole gate, Release, slow tests included.
- `dotnet test tests/Economicon.Render.Tests` — 337 of 337, the handoff's own tests among them.
- `dotnet run --project src/Economicon.Cli -c Release -- bench presentation --only presentation:frame-load --json`
  — reports `texturesCarriedOffTheFrameThread` beside `artTexturesOnTheGpu`, `allocatedOnTheTickThread` and the
  frame times, so an agent can read the handoff's state without a window.
- `dotnet run --project src/Economicon.Cli -c Release -- bench engine-render --only engine-render:art-load --json`
  — the same count as `textures-carried-off-the-frame-thread`.

### Adversary verdict

**Round 2: SHIP, no findings** (progress.md, *Adversary round 2*). Round 1 was FIX FIRST with one blocking
finding and one risk, both taken into T8 and both fixed; round 2 confirmed each with a test that fails when the
fix is reverted and swept nothing new. No disagreement was recorded in either round: every round-1 finding was
accepted as a task, a follow-up or a risk.

### Assumptions (questions.md), any of which the owner may reverse

- **A1 (T4):** should a test prove an upload-thread failure with work waiting still reaches the next frame?
  Left checked by reading — the behavior is untouched, and the two ways to test it are either banned by the
  repo's rules (a test-only seam) or impossible from outside (making SDL fail for real).
- **A2 (T5):** what should the zero-allocation test assert, when creating a texture must hand the caller an
  object? That the handoff adds nothing to the object the caller is given (the same texture measured with a
  renderer and without), rather than a magic byte count.
- **A3 (T6), Owner review:** does the frames' wait count become a true measurement or go? It is gone, replaced
  by the count of textures carried off the frame thread, which can fail two real ways (nothing was carried, or
  a frame copied a texture itself). Pointing it at the one remaining lock would have kept the name honest and
  the meaning wrong.
- **A4 (T7), Owner review:** one teardown failure in 190 soak runs — fix by inspection or record it? Recorded,
  code unchanged: 93 further runs under heavier load never reproduced it, and the one-line tightening it
  suggests would land untested in the place a wrong guess hides a real fault.

### Decision records (progress.md)

- **T1, the handoff structure:** a compare-and-swap push with a whole-list take and a reversal, over a locked
  queue, a bounded ring buffer and a per-thread queue. It is the only one of the four that allocates nothing on
  either side, needs no bound and keeps the order items were asked for; its single-consumer rule is what this
  handoff already is. Sources read that session: the Linux kernel's `llist.h` and dotnet/runtime's
  `ConcurrentQueue` and `ConcurrentStack`.
- **T6, what the frame-wait count becomes:** the count is removed and the loading scenarios check where the
  copying happened instead (A3), over pointing it at `Renderer._preparing` or leaving it at zero with a comment.
- **T2 (routine):** meshes use the same handoff rather than a second structure; holding the upload thread —
  not a sleep — is what gives the order check its teeth.
- **T5, the allocation numbers** (Ryzen 9 9950X3D, RTX 3090, Windows, 32 logical processors), measured on
  `main` in a throwaway worktree and on this branch: creating a texture in a frame costs the frame thread
  2,176 B before and after (the textures themselves) and the upload thread 0 B before and after; a mesh, a
  texture and a write in flight cost 0 B on both threads before and after.
- **T7, the soak:** 50 runs in a row of the acceptance test all passed with 48 spinners holding the processors
  at 100 %.

### Notes for review from the check (each with its reason)

- Test renamed: `TextureRequest_DuringAFrame_CountsAnActualQueueWait` (T1) — it asserted a wait that no frame
  can take any more.
- Tests renamed: `TimesAFrameBlockedOnTheTextureHandoff_AfterFramesCarriedATextureToTheGpu_CountsNone` and
  `...WhenAnotherThreadCreatesATextureWhileAFrameIsOpen_CountsNone` (T6) — they asserted the removed count was
  zero, and now assert what replaced it. Two assertions on the removed count were dropped from
  `TextureUploadTests`; each of those tests keeps the assertion that carries it.
- `src/Economicon.Render/PublicAPI.Unshipped.txt` and `src/Economicon.Host/PublicAPI.Unshipped.txt` changed
  (T6) — one declared property renamed in each, which is that task's own subject. Both counts are unshipped.

No test was removed, skipped or loosened; no budget, baseline, suppression, package or process file was
touched.

### Parked questions

None. A1 to A4 are all answered assumptions; nothing is waiting on the owner.

### Follow-ups (not tasks)

- `TexturesCarriedOffTheFrameThread` counts every hand-over, not every distinct texture, so the frame-load
  fault line compares 123 hand-overs with 100 art textures; a per-art-texture comparison would be tighter.
- `CarryAtOnce` (the renderer's own startup pictures) stages on the calling thread and is not counted.
- Two threads calling `WriteTexture` on the same texture would push one item twice; the guard is check-then-act,
  as it was with the locked queue. Nothing in the repo does it, so it is a boundary — but it deserves a guard
  that throws rather than corrupts.
- `Renderer._preparing` is the only lock a frame's own thread can still wait on near this path, and nothing
  measures it. If a frame-wait number is ever wanted again, that is where one would go.
- `Renderer.CreateTexture` and `IRenderer.WriteTexture` do not throw after disposal the way the mesh side does;
  a texture is now quietly dropped instead.
- The bench reports the loading and upload threads as one allocation number, so the upload thread's own
  allocation can only be read from a test, not from a scenario.
- `UploadRun.Pending` should test `IsPending`, not `IsReady`, and the frame-load drain gives its 4,096 frames
  up silently before disposing; both belong to whoever reproduces the A4 teardown failure, which is still
  unexplained.
- `Plots_AfterTheLayoutWasReadAgain_GoOnGainingPoints` in `Economicon.DevTools.Tests` takes 3.3-3.4 s against
  the 3 s fast-tier limit on a quiet PC, so the fast gate is red there for a reason outside this goal. Speeding
  it up or moving it to the slow tier is another goal's area, and moving it is the owner's call.
- The frame-load row has no speed baseline for this machine, so the presentation bench can never report
  "passed" here until the owner records one on a quiet PC.

### The check

- `pwsh -NoProfile -File scripts/check.ps1` on the reviewed head: `GREEN in 5.3s` (nothing changed since the
  last green run; guard scan ok). The adversary's own run in its worktree: `GREEN in 193.9s`.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` in the goal's worktree: `GREEN in 953.5s` (build 74.9 s,
  all tests 873.3 s, guard scan 5.2 s). Run locally at finish because the goal changed what the graphics card
  draws; CI runs the same gate on the pull request.
