# Questions for the owner

## A1 (T4, 2026-12-27): The upload thread's own failure is checked by reading, not by a new test
**Question:** Should a test prove that a failure on the upload thread with work still waiting still reaches
the next frame as an exception (T4's third acceptance item), when the only way to provoke that failure is for
SDL's staging-block mapping to fail?
**Options:**
- *Leave it checked by reading.* `Failed` (`src/Economicon.Render/TextureUploads.Staging.cs:123`) records what
  SDL said and the next frame throws it as the first thing `UploadedBytesOf`
  (`src/Economicon.Render/TextureUploads.cs:186`) does. T4 touched neither: it changed only how `_stopping` is
  written and read, and added the hand-over count. The failure is therefore preserved by construction, and the
  new shutdown tests show the stopped thread does not leave a frame or a wait hanging.
- *Add a seam to make the mapping fail.* A settable delegate or a flag on the upload thread that a test turns
  on. It is production code that exists only for the test and detects nothing else, which
  `.claude/rules/tests.md` ("Do not special-case test inputs in production code") and the code-quality rule
  ("No speculative features, parameters, options") both rule out.
- *Make SDL fail for real.* Nothing a test can do from outside makes `SDL_MapGPUTransferBuffer` fail on a
  block the constructor created: the device is healthy, the block is the size it asked for, and no other
  thread maps it.
**Chosen:** Leave it checked by reading. The behavior is pre-existing and untouched, and the two ways to test
it are either banned by the rules or impossible from outside.
**To change it later:** A seam would be one settable member on `TextureUploads` and one test; nothing else
would move.

## A2 (T5, 2026-12-27): The object a caller is handed is what creating or changing one costs
**Question:** T5's first acceptance item asks for zero bytes from creating a texture, writing rows of one and
changing a mesh during a frame. Creating a texture hands the caller a `Texture` and changing a mesh starts a
task to prepare it: neither can cost nothing. What should the test assert instead?
**Options:**
- *Assert that the hand-over adds nothing to the thing the caller is given.* The texture test measures the
  same texture twice: made with a renderer to hand it to (`renderer.CreateTexture` inside a frame) and made
  with none (`new Texture`), and asserts the two are equal, so any byte the handoff allocated shows as a
  difference. The mesh's hand-over happens on the thread preparing it, which no test can read, so the handoff
  itself is measured directly (`UploadHandoff<T>` over rounds of items) and the mesh in flight is measured on
  both the frame and the upload thread
  (`MeshUploadTests.SharedAllowance_RetriesCancelledUploadsAndAdvancesAtlasTextureAndMeshes`).
- *Assert a number of bytes for each call.* A magic number in a test that breaks whenever the runtime changes
  an object's header or a field is added, and says nothing about the handoff.
- *Measure the task a mesh change starts.* `Mesh.UpdateAsync` costs the frame thread its `Task.Run` (its state
  machine and closure). This goal did not touch it, and making a mesh change allocation-free means changing how
  preparation is scheduled, which is outside the goal's scope ("the handoff from the frame thread to the upload
  thread, its count and its tests").
**Chosen:** The first. Zero is asserted everywhere zero is the truth (the handoff's own queue, the upload
thread, a frame carrying chunks, writing rows of a texture), and where an object must exist the test asserts
the handoff added nothing to it.
**To change it later:** Nothing in the engine would move; the texture test would gain an exact byte count and
the mesh change would need its preparation scheduled without a task.

## A3 (T6, 2026-12-27): Owner review: the wait count is gone, replaced by where the loading work happened
**Question:** The count of the frames' waits in this handoff can no longer rise, because no frame path takes
a lock at all. Does it become a true measurement of something a frame can still wait on, or go, and what then
checks the loading scenarios?
**Options:**
- *Point it at the only lock a frame can still reach on this path* (`Renderer._preparing`, held while a mesh
  change starts and finishes preparing): a frame changing a mesh takes it, and other threads hold it, so a
  test could make the count non-zero. But it guards a few field writes for shutdown safety, is never held
  across I/O or GPU work, and the upload thread never touches it, so a count of waits on it is not "a frame
  waited for a load": it would keep the name honest and the meaning wrong.
- *Remove the count and check where the copying happened* (chosen): the handoff counts the textures whose rows
  it copied on a thread that was not the one running frames, and each loading scenario fails when that count
  falls below the art textures that reached the GPU. It can fail two real ways: nothing was carried at all, or
  a frame copied a texture itself.
- *Leave it at zero with a comment*: the goal rules this out, and a check that cannot fail is worse than none.
**Chosen:** The second. `Renderer.TimesAFrameBlockedOnTheTextureHandoff` and
`GameHost.TimesAFrameWaitedForALoad` are replaced by `TexturesCarriedOffTheFrameThread`; the frame-load
scenario's `timesAFrameWaitedForALoad` is now `texturesCarriedOffTheFrameThread` and its fault line compares
it with the art textures on the GPU, and the art-load pass reports the same count under
`textures-carried-off-the-frame-thread`. Three tests hold it: a texture that reached the GPU is counted, frames
that carried none count none, and a texture copied by the thread the frames run on is not counted.
**To change it later:** The two public properties and the two scenario fields would be renamed back, and a
wait would have to exist again for the old count to mean anything; the frame-reachable locks are listed in
progress.md (T6), and today there are none inside the handoff.
