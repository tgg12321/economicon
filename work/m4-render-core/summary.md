# Drawing pictures on screen

## For the owner
**What changed for you:**
- 100,000 moving pictures draw in well under one frame at 1440p
- Claude can draw into hidden images and check them with no window
- Each frame reports its time and what it drew; mods draw the same way

**Before you merge:**
- A memory test failed on one of the three systems by counting a one-off startup cost
- That is now fixed here, and the test still catches real memory use; see the build server's result
- Your goal text says under half a frame; the measured time is a touch over it

## Details

**Status: needs owner.** Thirteen of the goal's fourteen tasks and nine of its ten *Done when* items are
done and tested. The last item (CI green on the three OS jobs and NativeAOT) is **not met**: `check
(ubuntu-latest)` is red on the branch head on one test. Two adversary rounds have run, which is the limit, so
no further task was added here; the finding is below and the decision is the owner's.

### What was built

`Economicon.Render` now holds the engine's drawing core on SDL_gpu, with no SDL type anywhere in its declared
public API and no static mutable state of its own:

- **`IRenderer`, created from the platform's `App`**, making offscreen targets of any size up to 4096 pixels a
  side, with a size of 0 or over the limit throwing an exception naming both; a cleared target reads back to
  memory as exactly that colour in every pixel.
- **The fixed pass sequence** shadows → scene → overlays → UI every frame, the shadow pass present and
  drawing nothing, proved by a nested three-colour pixel test.
- **An orthographic camera** per pass, with a position and a zoom mapping world units to a target's pixels;
  pixel tests at two zooms, after a pan, on two target sizes, on a 1001×37 target, and with the scene camera
  panned while the UI camera is not.
- **Textures from pixels in memory, and sprites through a material** (texture plus sampling filter),
  premultiplied-alpha blended.
- **Frame time taken where the GPU finishes the frame** (an SDL_gpu fence), and a `FrameReport` with the
  passes in the order they ran, draw calls, batches, sprites drawn and skipped, and bytes uploaded, readable
  as JSON.
- **Sort-key order within a pass** by a radix sort (stable, sign-flipped key), batched by texture and
  material.
- **Texture uploads staged off the frame thread** with a bounded 2 MB a frame, a drawn-but-not-ready texture
  skipped and counted rather than waited for.
- **The window as a swapchain target**: present, resize and read the last presented frame back.
- **`econ bench engine-render:sprites-load`** with its recorded baseline, zero bytes allocated a frame, and
  SDL still unloaded for every verb that does not render.
- **`testmods/TestMod.Presentation`** draws a sprite through the public API alone, with the headless reference
  rule tested.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine-render
dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json
dotnet test tests/Economicon.Render.Tests
```

`bench engine-render` on this PC: `ok engine-render:sprites-load: median 3526200 ns, 99th 4592900 ns, maximum
4966400 ns, hitches 0, bytes 0`, `100,000 sprites over 1061 frames on direct3d12`, baseline deltas −5.9 % and
−6.0 %. `--json` carries `passes: true`, `allocatedBytes: 0`, the stored baseline and a full `lastTick` frame
report (8 draw calls, 8 batches, 4 passes in order).

### The adversary

**Round 1 (head `b4e48e3`): FIX FIRST**, four findings, all four accepted as tasks T11 to T14 and all four
done. **Round 2 (head `f59b1f9`): FIX FIRST**, one finding, which is the open CI failure below. Round 2
re-proved the other three fixes by re-running round 1's own mutations: deleting the material half of the batch
predicate now fails 2 tests, zeroing a split upload's row offset now fails 1, and removing the `engine-render`
suite branch now fails the new suite-dispatch test. No disagreements with either round were recorded. Both
rounds cleared, by mutation, the zero-allocation path, frame time coming from the fence rather than CPU time,
the sort order, the upload skip, the resize condition, the mod path and the frame report, and found no
guardrail finding among the notes for review.

**The open finding (round 2, from T14's fix).**
`Frames_WhileTheLargestTextureIsStillUploading_AllocateNothingOnEitherThread` is a race. The upload thread's
allocation counter stays 0 until the thread publishes after its first staged chunk, and
`Allocation.MeasureEveryThread` (`src/Economicon.Testing/Allocation.cs:57`) takes its other-thread baseline
after the three warm-up frames. Before T14 the fixture shared one renderer, so an earlier test had always
already published the thread's one-time startup cost; with a renderer per test, nothing has, and that cost can
land inside the measured window. CI run 48995622826 at `f59b1f9`: `native-aot`, macOS and Windows green,
`check (ubuntu-latest)` red with `Expected: 0 But was: 192`, and `compare-trails` red as a consequence. Round
1's head had ubuntu green and the only change since is T14. The adversary reproduced the failure shape locally
by delaying only when the counter first becomes visible, changing nothing about per-frame allocation.
**Fixed after round 2** (orchestrator's decision, recorded in progress.md): the upload thread now counts its
own start (200 B on Windows) before it waits for work, and creating the renderer waits until it has, so the
count is live before any measured frame. Red-then-green under a deterministic late-start repro, still red on
a planted per-chunk allocation; CI on the fix's head is what settles the Linux question below.
**Was unresolved:** 192 bytes over 12 measured frames is 16 bytes a frame, so the number is equally consistent
with a genuine per-frame allocation on that thread that the old shared fixture had been masking. The test
cannot tell the two apart. The fix is the same either way (start the measured window only once the counter is
live, or publish once when the upload thread starts); what differs is what CI says afterwards, and a real
per-frame allocation on one backend is a larger piece of work than a test fix.

### Assumptions made (reversible; the full text is in questions.md)

- **A1** — where the drawing code goes: in the engine's own tool, with a new check that it loads no graphics.
- **A2** — in the measuring tool, one frame is counted the way one simulation step is.
- **A3** — a picture carries one 32-bit whole number saying what is drawn over what (measured at 0.76 ms a
  frame).
- **A4** — a picture's own memory stays the game's until the picture is on the card; the copy is made on the
  upload thread.
- **A5** — the picture test is measured on its own, apart from the engine's other speed tests.
- **A6** — a frame's report reaches the measuring tool's output as an object, not as text.
- **A7** — the pretend mod's drawing is checked by a test suite of its own.
- **A8** — the on-screen check asks for the system's own screen, not one a build server pretends with.

### Decision records in progress.md

- How a frame's sprite data reaches the GPU: one 40-byte record a sprite in an instance-rate vertex buffer.
- The `sprites-load` scene's shape: the one where both the upload and the fill are real work.
- The coordinate convention: SDL's own, y down, which is the order pixels read back in.
- The blending formula: premultiplied alpha, `src.rgb + dst.rgb * (1 - src.a)`.
- The sampling filter: point as the material's default, a material parameter so a mod can pick.
- Frames in flight: two by default, passed in by whoever creates the renderer.
- Which thread owns the GPU device: unowned, so a later goal can split sim and frame.
- The render target size limit: 4096 a side, Vulkan Core's required minimum, the smallest of the three
  backends.
- The public render surface's names and shape, within design section 10.
- The sprite shader, its vertex format and what a material is.
- Where premultiplied alpha is applied, and the exact blend state.
- What makes a texture's picture exact: both samplers made once with the renderer.
- How many sprites a frame may hold: 100,000 by default, 4 MB.
- How the camera maps world units to a target's pixels: position at the middle of the view.
- How frame time is measured: fence to fence, the epic's definition read literally.
- The frame report's shape and its JSON.
- How a frame's sprites are sorted: a radix sort, 11 times faster, with a pass skipped when a byte is common.
- How a batch is cut and the buffers it reads: no second GPU buffer or upload.
- How a texture's pixels reach the GPU without the frame paying: the only scheme with no frame-thread lock
  contention.
- The per-frame share of an upload: 2 MB a frame, tunable by whoever creates the renderer.
- A draw of a not-ready texture: skip the sprite and count it in the frame report.
- Disposing a texture mid-upload: refuse it, naming the texture's size (a boundary, not completeness).
- How `econ` keeps SDL unloaded for non-rendering verbs: a test project of its own.
- Where the `sprites-load` frame's CPU time went: four divisions a sprite became multiplications, and the sort
  reads 8-byte keys of its own instead of chasing 56-byte records — 3.74–3.89 ms down to 2.83–2.91 ms.
  Skipping the GPU pass of an empty pass was measured, gained nothing, and was reverted.
- How the on-screen check reaches a display on a build machine: a virtual X server.
- How a test reads a window's size after resizing: drain events until the window reports the size asked for.
- How the window's last presented frame is read back, the present mode (vsync) and how the swapchain target's
  pixel size follows a resize.
- T12: where each assertion lives, and why four centre columns rather than the whole block.
- T13: a renderer of its own at the smallest limit, and row and column written into the pixels.
- T14: a work bound plus a stall bound rather than a longer frame count, and a renderer per test.

### Notes for review from `check.ps1 -Full` (not failures)

- **23 "test removed or renamed" lines.** 22 of them are `m4-gpu-spike`'s spike tests, renamed or replaced as
  the public surface they tested became the shipped one (T2, T3 and T10 records); the 23rd,
  `Bench_ASuiteNothingBelongsTo_NamesBothSuitesTheVerbRuns`, asserted the old two-suite unknown-suite message,
  which T11 makes wrong, and `BenchSuitesTests.Bench_ANameThatIsNoSuite_NamesEverySuiteTheVerbRuns` replaces
  it asserting all three. No test was weakened; both adversary rounds read every line against its reason and
  found no guardrail finding.
- **`.github/workflows/ci.yml` and `.github/macos-gate.slnf` changed (CI).** The Linux job installs Mesa's
  software Vulkan driver and starts a virtual display (A8), and the macOS gate's project list gained the new
  projects.
- **Three `PublicAPI.Unshipped.txt` files changed (the declared public API).** `Economicon.Render` gained the
  renderer, targets, textures, sprites, the camera and the frame report (and lost four spike members);
  `Economicon.Core` gained how a scenario reports its last tick as JSON; `TestMod.Presentation` is new.

### Still parked for the owner

- **Q1** (from T3): a memory check elsewhere in the engine fails on about 1 random input in 100,000 — should
  reading saved data use a little more memory than its check allows, or be made leaner? Unanswered, and
  nothing in this goal is blocked on it.

### Follow-ups (not tasks)

- The sprite shader's compiled blobs predate a rewording of their source's comments and two identifiers;
  whoever next builds with the shader tool should commit the regenerated blobs.
- The scene's median has little room against the 4 ms budget on a PC in use (3.53 to 3.88 ms), and `econ
  bench` cannot report that it ran under load, so a failing number cannot be told from a slow one;
  `m4-frame-bench` owns that. The two unmeasured CPU costs T8 noticed (the GPU record built on the stack
  rather than through a `ref`, and the write barrier on the `Texture` reference a batch key holds) are where
  the room would come from, measured on a quiet machine.
- `FramesInFlight` is effectively 1 today, because `EndFrame` always waits on the fence; `m4-frame-pacing` is
  where a frame really stays in flight.
- Creating a 64 MB GPU texture is itself frame-thread work (the 99th percentile rose from 4.4 to 7.4 ms when
  one was created every 32 frames); loading art while a game runs is `m4-pack-art`'s problem.
- Disposing a texture mid-upload throws rather than cancelling the upload; the complete answer belongs to
  whoever first needs it.
- `OffscreenTarget.ReadPixels` omits the null check on `SDL_BeginGPUCopyPass` that every other call site has;
  `PassCameras.Forget()` leaves a stale matrix; disposing a not-ready texture after `Renderer.Dispose()`
  throws. No path in the repo reaches any of the three.
- `RendererSettings` has no defaults factory, so a mod spells out all three constants to get the engine's own
  numbers, and `TextureFilter` is a closed enum, so a mod cannot add a sampler until mod-supplied shaders
  exist.
- `econ help` lists the bench options but not the three suite names.
- `PresentFrames_ToAWindowThatIsThenResized_ReportsTheWindowsNewPixelSize` is the fast tier's slowest test at
  1.7 s against a 3.0 s limit: the least headroom in the tier.
- `WidgetSignTests` still bounds its sign's pixels by a frame count; left alone, because that texture is 2
  pixels and needs one chunk in one frame.
- A presentation mod drawing to a window (rather than an offscreen target) is worth a case in the mod test
  project now that the swapchain target exists.
- One fast `check.ps1` in the adversary's worktree printed `RED in 61.9s` with its failure text lost; eight
  later runs under equal or heavier load were green and it could not be reproduced.
- `main` itself is red at the merge-base on four `Economicon.Quality.Tests` nested-gate watchdog timeouts
  (Q3's answer puts that on a side branch, not here).

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `f59b1f9`: **GREEN in 570.2s** (build 34.1s, all tests
533.4s, guard scan 2.6s). CI on the head: `native-aot`, `check (macos-latest)` and `check (windows-latest)`
green; `check (ubuntu-latest)` and `compare-trails` red on the finding above.
