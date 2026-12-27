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
