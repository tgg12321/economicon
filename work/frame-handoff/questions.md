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
