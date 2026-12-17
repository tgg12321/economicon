# Frames in flight: the CPU builds the next frame while the GPU draws the last, with per-frame staging, fence rings and frame time taken where each frame finishes

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-14, drafted by Claude under the owner's approval of 2026-12-14 (relayed by the orchestrator; he reviews decisions after the fact), from `m4-render-core`'s summary follow-up ("`FramesInFlight` is effectively 1 today, because `EndFrame` always waits on the fence; `m4-frame-pacing` is where a frame really stays in flight") and the 2026-12-13 engine audit, finding 5. The M4 epic's Breakdown does not list this child yet; it sits between `m4-render-core` and `m4-game-host`
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Next picture starts before last ends
**Summary:** Today the engine waits for the graphics card to finish each picture before it starts the next one, so the two take turns. After this, the computer prepares the next picture while the card is still drawing the last. Each picture is still timed with the card included.
**You'll get:**
- The computer and the graphics card working at the same time
- Frame timing that still counts the graphics card's share
- A report showing how many pictures are on their way
- No new speed limits; the existing ones still hold

## Why
§9 asks for 144 fps at 1440p with no hitches, and the epic asks that the frame never waits. `m4-render-core`
(on `main`) built the renderer with a `FramesInFlight` setting (default 2, allowed 1 to 3 through
`SDL_SetGPUAllowedFramesInFlight`), but `Renderer.EndFrame` submits the frame, acquires a fence and waits on
it at once (`SubmitAndWaitFor`). The CPU and GPU therefore never overlap: every frame costs CPU time plus GPU
time, and the setting has no effect beyond SDL's swapchain. The code relies on that wait in two places:
`SpriteQueue` maps its single staging transfer buffer with `cycle: false` because the GPU has finished with
it, and `TextureUploads` hands a staging block back to the upload thread in `FrameFinished()` after the wait.
Letting a frame stay in flight means both must change, and the frame time must still be taken where the GPU
finishes each frame (the epic's definition), not where the CPU submits it.

The audit also found that `FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
fails under the full gate's load (2.372 ms against 0.486 ms, under its 8× bar) and passes alone. This goal
rewrites how frame time is taken, so that test is rewritten here, at the same bar or a stricter one.

## Done when
- [ ] **Frames really stay in flight.** With `FramesInFlight` = N, `EndFrame` returns without waiting for its
      own frame; the renderer blocks only when N frames are already submitted and unfinished, and then only
      until the oldest finishes. Exact tests, no timing: at N = 1 no frame is ever submitted while an earlier
      one is unfinished; at N = 1, 2 and 3 the number of unfinished frames never exceeds N (checked at every
      submit over at least 50 frames). Overlap test: over 20 frames whose GPU work is heavy and whose CPU work
      is light, at N = 2 at least one frame is submitted while the previous one is still unfinished (a fence
      query, not a timing ratio). The default stays 2 unless the decision record's measurements say otherwise.
- [ ] **Per-frame data is never overwritten in use.** Sprite instance data and texture-upload staging are
      per frame (SDL cycling or a ring of N buffers; decision record). Pixel test: frames k and k+1 go to two
      different offscreen targets with different sprites and different newly uploaded textures, k's GPU work
      heavy, submitted back to back at N = 2 and 3; reading back both targets shows exactly each frame's own
      sprites and textures. A staging block returns to the upload thread only once the fence of the frame
      that copied from it has signalled (test with N = 3).
- [ ] **Frame time stays the epic's.** Frame time is the interval between the moments consecutive frames
      finish on the GPU, observed per frame (decision record: a fence-watching thread or another method with
      measured accuracy; SDL_gpu offers fences and no GPU timestamp queries). The frame report says which
      frame its frame time belongs to and how many frames were unfinished when it was submitted; draw counts,
      batches, sprites and CPU time to submit stay those of the frame just ended. The heavy-GPU test is
      rewritten so it holds while the full gate runs (heavier GPU work, or a bound that does not depend on CPU
      time), keeping its 8× bar or a stricter one; a GPU-bound frame still reports a frame time far above its
      CPU time.
- [ ] **Everything that waited still works.** Readback of a target (`OffscreenTarget.ReadPixels`) returns
      the last frame drawn into it; disposing a texture, a target or the renderer while frames are in flight
      releases nothing the GPU still uses and does not throw; a cancelled frame (an exception in `EndFrame`)
      leaves the in-flight count, the staging rings and the upload thread consistent (tests for each). The
      window path keeps `m4-render-core`'s "not shown" counting when no swapchain image is available.
- [ ] **Speed and allocation.** `sprites-load` meets its existing budgets at the default frames in flight;
      every frame path still allocates exactly 0 bytes after warm-up at N = 1, 2 and 3. The decision record
      states `sprites-load`'s median, 99th percentile and maximum before and after, and at N = 1, 2 and 3.
- [ ] **Visible.** The frame report JSON gains the frame number its frame time belongs to and the unfinished
      frame count; `econ bench --json` shows them for `sprites-load`; the structured log records the frames in
      flight the renderer runs with (it already does at creation).
- [ ] **A mod is unaffected.** `testmods/TestMod.Presentation` draws through the public API with frames in
      flight and its existing test passes unchanged.

## Scope
**In:** the fence ring and the wait-for-oldest rule in `Renderer`; per-frame staging in `SpriteQueue`;
releasing `TextureUploads` staging blocks by fence; the frame-time method and the frame report fields;
readback, dispose and cancel paths under frames in flight; the rewritten heavy-GPU test; the measurements.

**Out:**
- The game host's frame loop, its threads and input latency (`m4-game-host`; its row bounds input latency,
  and this goal adds none).
- The 10,000-frame `frame-load` benchmark, hitch capture and baselines for presentation scenes
  (`m4-frame-bench`).
- Present modes and vsync beyond what keeps today's window tests working (agents may choose, as
  `m4-render-core` allowed; no new latency budget).
- Meshes, text and pack art beyond keeping their staging correct if they have merged first.
- The minor render follow-ups `m4-render-core` listed (shader blobs, `ReadPixels` null check,
  `PassCameras.Forget`, a defaults factory for `RendererSettings`), unless a *Done when* item needs one.

## Decisions already made
- SDL_gpu stays the backend (`m4-gpu-spike`). Frames in flight is the agents' choice (epic *Performance*).
- Frame time is the interval between consecutive frames taken where the GPU finishes each frame; the latency
  frames in flight add is not frame time (epic *Performance*).
- `sprites-load`: median ≤ 4 ms (owner, 2026-12-11), 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms, 0 bytes per
  frame. These do not change here.
- Flaky tests are fixed in their own piece of work, never by lowering a bar (owner, 2026-12-11, render-core
  Q3). Here the test is rewritten because the behaviour it measures changes.

## Approach
Evidence opened while drafting (agents re-read before deciding):
- [SDL_SetGPUAllowedFramesInFlight](https://wiki.libsdl.org/SDL3/SDL_SetGPUAllowedFramesInFlight): 1 to 3,
  default 2; more frames raise throughput and visual latency; calling it stalls and flushes, so not per frame;
  with the limit reached, `SDL_AcquireGPUSwapchainTexture` returns no image while
  `SDL_WaitAndAcquireGPUSwapchainTexture` blocks.
- [SDL_QueryGPUFence](https://wiki.libsdl.org/SDL3/SDL_QueryGPUFence): true when signalled.
- [CategoryGPU](https://wiki.libsdl.org/SDL3/CategoryGPU): with `cycle` true a bound transfer buffer or
  texture rotates to the next unbound internal resource (a ring managed by SDL); data a submitted command
  references must not be overwritten without cycling; a fence "can be polled or waited on in a thread"; no
  GPU timestamp or timing queries are listed.
- [SDL_MapGPUTransferBuffer](https://wiki.libsdl.org/SDL3/SDL_MapGPUTransferBuffer): `cycle` cycles the
  buffer if it is already bound.

Default plan (agents may change it with a decision record):
1. **Measure first:** CPU and GPU time per frame of `sprites-load` today at N = 1, 2, 3, so the gain is known.
2. **Fence ring:** keep one fence per frame slot (N slots). `BeginFrame` waits on, and releases, only the
   fence of the frame N back; nothing else waits on the frame thread.
3. **Staging:** map sprite instance data with `cycle: true` (SDL's own ring) or keep N buffers; staging
   blocks for texture uploads are tagged with the frame that copied from them and returned when its fence
   signals. Measure that cycling does not allocate through the bindings.
4. **Frame time:** a thread created once at renderer creation waits on each submitted fence in order and
   timestamps when it wakes; the frame thread reads the latest results without locking for long (a
   single-writer ring). The rejected option is polling fences from the frame thread, which timestamps at the
   CPU's next look and so adds up to a CPU frame to every reading. The decision record measures the watcher's
   wake delay on a busy PC.
5. **Report:** `EndFrame` returns its own frame's counts and the latest finished frame's time with that
   frame's number.

## Performance
Measured on the owner's PC by `econ bench`, Release build, offscreen at 2560×1440, with the epic's frame time.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `sprites-load` at the default frames in flight | median ≤ 4 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms; 0 bytes per frame | existing (owner 2026-12-11; §9) |
| every frame path at N = 1, 2, 3 | 0 bytes per frame after warm-up | §9 (allocation) |

No new budget: the overlap is proven by the exact tests in *Done when*, and the latency frames in flight add
is bounded by `m4-game-host`'s input row. If the measurements show a number that should be a budget (for
example a ceiling on the watcher's wake delay), it is parked for the owner in plain words, not invented.
Busy-PC rule as in `m4-render-core`: a pass stands, a miss is re-measured on a quieter PC before it counts.

## Moddability
Nothing new for content. Frames in flight stays a value whoever creates the renderer passes in.
`TestMod.Presentation` proves a presentation mod still draws the same way.

## Visibility
Frame report JSON: the frame number the frame time belongs to and the unfinished frame count, in
`econ bench --json` and on request from the renderer. Decision records with numbers in progress.md.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the default frames in flight (from measurements, 1 to
3); cycling or own rings; the frame-time method within the epic's definition; the watcher's thread and
hand-over; the report's new field names; present mode and vsync; how the heavy-GPU test makes its GPU work
heavy; exception types; internal naming and file layout.
**Owner decides (park in questions.md):** loosening any budget or the heavy-GPU test's 8× bar; re-recording
a baseline; any package; leaving SDL_gpu; any new performance budget; anything that weakens a check.

## Owner files this goal may change
None.

## Dependencies and blocked work
- **On `main` now:** `m4-gpu-spike`, `m4-platform-input`, `m4-render-core`, `m4-publication`.
- **Start after these merge:** `m4-pack-art` and `m4-text` (in progress). Both add uploads through the
  renderer's staging; changing staging once after they land avoids rewriting their work mid-flight.
- **Waiting on this goal:** `m4-game-host` (its frame loop assumes frames stay in flight) and
  `m4-frame-bench` (its numbers should be taken with frames in flight).

## Risks and unknowns
- **Waiting on fences from a second thread.** SDL says a fence can be waited on in a thread; whether that is
  safe beside submits on the device thread on all three backends needs a check before step 4 is built.
- **Releasing resources while in flight.** Whether SDL's release calls defer until the GPU is done needs a
  source or a test per backend; `m4-render-core` already noted that disposing a texture mid-upload throws.
- **Watcher wake delay on a busy PC** may blur frame times; the decision record measures it while a load runs.
- **CI runners use software drivers,** where overlap may not show; the overlap test's GPU work is sized so it
  holds there, or the test states why it cannot (a skipped test fails the check, so that goes to the owner).
- **`m4-pack-art` and `m4-text` may change staging first;** follow what merged.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green, run while he is not gaming.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the
   suite): `sprites-load` within its budgets, with the unfinished frame count above 0.
3. Read in `work/m4-frame-pacing/progress.md`: the before and after numbers at 1, 2 and 3 frames in flight.
