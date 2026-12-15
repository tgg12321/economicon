# Drawing pictures on screen: `IRenderer` over SDL_gpu, offscreen targets and readback, the fixed pass sequence, an orthographic camera and batched sprites

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 3). The epic reserves no choice for this child beyond its guardrails and the questions `m4-gpu-spike` parks, so *Owner decides* holds only those
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Drawing pictures on screen
**Summary:** The engine gets its drawing core: it draws pictures into a window or into hidden images, fast enough for a hundred thousand moving pictures in well under one frame. It times each frame with the graphics card included and reports what it drew.
**You'll get:**
- 100,000 moving pictures, typically in under 60% of a frame at 1440p
- Pictures drawn into hidden images, so Claude checks them without a window
- A report for each frame: how long it took and what was drawn
- Mods draw their own pictures the same way the engine does

## Why
After `m4-gpu-spike` the engine can clear an offscreen image and draw one quad, but nothing can draw a scene.
Design §10 gives the renderer's model: `IRenderer` over SDL_gpu, textured quads and sprites, render targets,
an orthographic camera, materials as data selecting an engine-provided shader, and a fixed pass sequence
(shadows → scene → overlays → UI), built 2D first with nothing ruling out lit 3D. §10 also asks for offscreen
rendering for screenshots and benchmark scenes, and §9 sets the frame targets every scene must hold (6.9 ms at
the 99th percentile, nothing over 13.9 ms, zero managed allocations per frame). Every later M4 child draws
through this goal: pack art uploads textures into it, meshes and text are drawn by it, the game host runs its
frame, the sample and the frame benchmark measure it, and screenshots read it back.

## Done when
- [ ] **Renderer and offscreen targets.** A public `IRenderer` in `Economicon.Render`, created from the
      platform's `App` instance (the names `m4-gpu-spike` shipped), runs on SDL_gpu. It creates offscreen
      targets of any size: tests at 1×1, 1001×37 and 256×256 (fast) and 2560×1440 (slow tier). A width or
      height of 0 or below, or over the renderer's size limit, throws an exception naming the size and the
      limit; the limit is the device's where SDL_gpu reports one, otherwise the largest size all three backends
      guarantee (decision record with sources). A target cleared to a colour reads back to pixels in memory as
      exactly that colour in every pixel. A test reads `Economicon.Render`'s declared public API files and finds
      no SDL or SDL_gpu type in them. No static mutable state of our own in the project.
- [ ] **Passes and camera.** Every frame runs the passes shadows → scene → overlays → UI, in that order; the
      shadow pass exists and draws nothing. A pixel test submits, in this order, a small UI sprite, a larger
      overlay sprite and a still larger scene sprite, nested on the same centre with three colours, and reads
      back the UI colour in the middle, the overlay colour in the ring around it and the scene colour in the
      outer ring. A camera has a position and a zoom and maps world units to a target's pixels; each pass draws
      with the camera it is given. Pixel tests: a sprite at a fixed world position lands on the expected pixel
      at two zooms, after a pan and on two target sizes; a square sprite stays square on a 1001×37 target; with
      the scene camera panned and the UI camera not, only the scene sprite moves.
- [ ] **Sprites and their order.** A texture is made from RGBA pixels in code. A sprite draws a sub-rectangle
      of a texture at a position and size, with a colour tint and a sort key, through a material (an
      engine-provided shader plus its parameters, held as a value in code here). Within a pass, sprites draw in
      sort-key order, and in submission order for equal keys, whatever the batching does. Pixel tests read back:
      a sub-rectangle of a numbered-tile texture lands on exactly the expected pixels; a half-transparent sprite
      over a solid background matches the blending formula the decision record states, within 1 per channel;
      200 sprites alternating between 2 textures, each offset by one pixel from the last so a strip of each
      stays visible, with sort keys that disagree with submission order, show exactly the promised order.
- [ ] **Batching.** Sprites are batched by texture and material. A test draws 10,000 sprites over 8 textures
      and one material, with sort keys that keep each texture's sprites together, and reads at most 8 draw calls
      for that pass from the frame report; adding a second material over the same textures gives at most 16.
      In the 200-sprite order test, the report's batch count is at most one more than the number of texture or
      material changes in the sorted order.
- [ ] **Uploads off the frame thread.** Texture pixels are copied into staging memory on a thread that is not
      the thread running the frame (a test checks which thread did the copy). The frame thread's share of an
      upload is bounded by a per-frame limit the decision record states (bytes or copy commands per frame), and
      a test shows a 4096×4096 texture split across frames by that limit. Drawing a texture whose upload has
      not finished never blocks the frame; what it draws meanwhile is the decision record's choice (default:
      skipped and counted in the frame report), tested; once the upload is done the texture reads back exactly.
- [ ] **Frame time and frame report.** Frame time is measured as the epic's *Performance* defines it (the
      interval between consecutive frames, taken where the GPU finishes each frame); the method (fences or GPU
      timestamps, building on the spike's findings) is in a decision record with its sources. A test renders
      frames whose GPU work is heavy (many full-target overdraw quads) and CPU work small, and shows the
      reported frame time at least the factor the test states above the CPU time from frame start to submit.
      Each frame fills a report: the passes in the order they ran, draw calls, batches, sprites drawn, sprites
      skipped, target pixel size, frame time and CPU time from frame start to submit. Asking for it as JSON gives
      one object a test parses back into those fields; the JSON is written only when asked.
- [ ] **Zero allocation and benchmark.** With `Allocation.Measure` from `Economicon.Testing`, a frame of 10,000
      sprites, every one moving, drawn into a small offscreen target with the frame report filled, allocates
      exactly 0 bytes per frame after warm-up (fast test). `econ bench` has the `sprites-load` scene of
      *Performance*, rendering offscreen at 2560×1440 for at least 1,000 frames. On the owner's PC in Release it
      exits 0 within its budget at 0 bytes per frame, with a recorded baseline for that PC; the numbers are in
      progress.md. Its `--json` output carries the last frame's report. `econ` verbs that do not render still
      run without loading SDL (a test runs one with the SDL library made unloadable, or checks the process's
      loaded modules, as the decision record chooses).
- [ ] **A mod can use it.** A new presentation assembly `testmods/TestMod.Presentation` (no sim tier,
      `IsAotCompatible`, declared public API files) makes a texture from its own pixels and draws a sprite
      through the public render API alone into an offscreen target; a test of its code reads the sprite's
      pixels back. `testmods/TestMod` does not reference it, and no file under `src/` names it. A test reads
      every project's references and shows that no headless project (today `Economicon.Core`, `Economicon.Sim`
      and `Economicon.Testing`) and no tier L or A assembly (`testmods/TestMod` among them) references
      `Economicon.Platform`, `Economicon.Render` or `TestMod.Presentation`. It extends the test `m4-gpu-spike`
      added if there is one, and is created here otherwise.
- [ ] **On screen** (waits on `m4-platform-input` reaching main). The renderer takes the platform's window as
      a swapchain target. A test opens a window (hidden on CI, the way `m4-platform-input` runs its window
      tests), presents at least 100 frames of sprites, resizes the window and keeps presenting at the new pixel
      size; the frame report's target size follows the resize, and the last presented frame reads back to
      pixels that match the expected sprite pixels (how it is read back is the decision record's choice). Run
      once on the owner's PC with a visible window, with the readback check passing; recorded in progress.md.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs and the NativeAOT job, with the GPU tests running on each runner the way `m4-gpu-spike` set them up.

## Scope
**In:**
- `IRenderer` and its supporting public types in `Economicon.Render` (the project `m4-gpu-spike` created), with
  declared public API.
- Offscreen render targets of any size; readback of an offscreen target to pixels in memory; readback of the
  window's last presented frame to pixels.
- The swapchain on the platform's window (last; see *Approach*).
- The fixed pass sequence, the shadow pass empty.
- The orthographic camera.
- Textures made from pixels in code; textured quads and sprites (sub-rectangles, tint, sort key); the engine
  sprite shader(s) in HLSL through the spike's SDL_shadercross pipeline; a material as a code value (engine
  shader plus parameters); batching by texture and material.
- Texture uploads staged off the frame thread with a bounded per-frame share.
- The frame-time measurement and the frame report as JSON.
- The `sprites-load` scene in `econ bench` with its baseline; the first rendering path in `econ`, keeping SDL
  unloaded for the verbs that do not render.
- `testmods/TestMod.Presentation`, created here, drawing a sprite; the reference test of the dependency rule
  for presentation assemblies.
- Decision records for: the upload and batching scheme (measured), the sorting implementation, frames in
  flight, present mode and vsync, the frame-time method, the blending formula, the coordinate convention, the
  size limit, the per-frame upload limit, what a draw of a not-yet-uploaded texture does, which thread owns
  the GPU device within SDL's rules, how the window's frame is read back, how `econ` keeps SDL unloaded.

**Out:**
- The window, events and input (`m4-platform-input`); this goal only takes the window it makes.
- PNG reading and writing, textures from pack art by ID, readback to PNG and the `econ` option that saves a
  scene's last frame (`m4-pack-art`).
- Meshes, instancing of meshes, the depth buffer, the engine shader list by ID and material defs
  (`m4-meshes-materials`).
- Fonts, the glyph atlas and text (`m4-text`).
- Published view data and the sim/frame thread split (`m4-publication`, `m4-game-host`).
- Hitch counting, frame hitch capture, the full presentation suite, the regression check and the nightly job
  (`m4-frame-bench`); screenshots of the window and through the control API (`m4-control-screenshots`).
- Lit 3D (perspective camera, lights, shadow maps), lines, animation, GPU compute, mod-supplied shaders,
  reloading textures while running (epic, *Out*).
- Any change to `tradegame-game`.

## Decisions already made
- **SDL_gpu is the backend; shaders are HLSL precompiled per platform with SDL_shadercross** (epic; design
  §10, §11), through the pipeline `m4-gpu-spike` set up (how the tool is obtained and whether compiled shaders
  are committed are its decisions; follow them).
- **The renderer model is §10's**: a fixed pass sequence, not a render graph; materials select an
  engine-provided shader and set its parameters; nothing here may rule out lit 3D (the pass sequence keeps
  its shadow pass, and the public types leave room for a perspective camera, meshes and a depth buffer).
- **Every adopted library sits behind an engine interface**: no SDL type in the public API (§11).
- **Heavy one-off work never runs inside a frame** (§4.2): texture uploads are staged off the frame thread.
- **Presentation is tier P** (§5): floats allowed, no `EconomiconSimTier`, nothing hashed. `TestMod.Presentation`
  is a separate assembly from `TestMod`.
- **No statics of our own**: the renderer hangs off the explicit `App` instance (principle 4).
- **Project order:** `Economicon.Render` references `Economicon.Platform`, as the epic proposes; `m4-gpu-spike`
  parked this departure from §3 and work goes on under the proposal.
- **The §9 frame targets are not provisional**; the scene's sizes are (see *Performance*).
- **Code stays AOT-compatible** (principle 8): `IsAotCompatible`, no reflection-based code.
- **Dependencies.** To start: `m4-gpu-spike` on `main` (the `App` instance in `Economicon.Platform`, the
  `Economicon.Render` project with public API files, an offscreen clear and readback, the shader pipeline and
  one textured quad, and its findings on frame timing, CI GPU setup and lowering GPU priority). From M1:
  `m1-measurement` (`econ bench`, baselines, `Economicon.Testing`) and `m1-rng-ids` (the `pack:name` rule for
  scene names), both already on `main`; no other M1 child is needed. From `m4-platform-input`: only the *On
  screen* item needs it (a window owned by `App`, with its pixel size and resize). Use the names they shipped,
  not the ones guessed here.
- **The GPU is shared with the owner's games**: fast tests render small offscreen targets (each at most 1 s);
  2560×1440 runs are slow tests or `econ bench` runs, kept brief, at the lowered GPU priority if the spike
  found a way. Busy-PC rule as in the epic.
- **No new package.** `ppy.SDL3-CS` is already on `main` from the spike.
- **Native Windows only** for builds, tests and measurements; Linux and macOS are checked in CI.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. Start from `main` with `m4-gpu-spike` merged; read its decision records first (frame timing, shader
   pipeline, CI GPU setup, GPU priority). If the spike reached `main` without a compiled shader because the
   owner had not yet answered its compiler question, the tasks that need a shader are blocked on that parked
   question and the rest (targets, readback, passes, frame time, report, upload staging, the reference test)
   go on.
1. Measure first: a spike task times at least two real upload and batching schemes for 100,000 moving sprites
   (for example per-instance data in a storage buffer expanded in the vertex shader, against expanded vertex
   buffers) offscreen at 2560×1440, briefly, before the public surface is built.
2. `IRenderer`, offscreen targets of any size, readback, the pass sequence, frame-time measurement and the
   frame report, each with its tests before its code.
3. Textures from pixels, sprites, the orthographic camera, batching and the order promise, blending.
4. Uploads staged off the frame thread with the per-frame limit.
5. The `sprites-load` scene in `econ bench`, SDL kept unloaded for other verbs, the zero-allocation test, the
   baseline (one lane at a time across all epics records a baseline).
6. `testmods/TestMod.Presentation` and the reference test.
7. Last: the swapchain on the window. It needs `m4-platform-input`: merge `origin/main` first; if that child is
   not on `main` yet, mark the task blocked "waits on `m4-platform-input` reaching main".

Rejected: one sprite per draw call (100,000 draw calls cannot fit a frame); uploading textures on the frame
thread (§4.2); a render graph (§10); hiding SDL_gpu behind a second abstraction layer of our own between
`IRenderer` and SDL (one interface is what §11 asks for).

## Performance
Measured on the owner's PC by `econ bench`, Release build, offscreen at 2560×1440. **Frame time** is the
epic's: the interval between consecutive frames, taken where the GPU finishes each frame, so a GPU-bound frame
counts. Every frame path allocates exactly 0 bytes after warm-up.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `sprites-load`: 100,000 sprites from 8 textures, all moving every frame, at least 1,000 frames | median ≤ 4 ms (the owner, 2026-12-12), 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms; 0 bytes per frame | provisional (scene); §9 (6.9 / 13.9 ms, allocation) |

The scene's shape within those numbers (sprite sizes on screen, texture sizes, how they move) is the agents'
choice, recorded with the pixels the sprites cover; `m4-frame-bench` later runs it for at least 10,000 frames.
Provisional budgets follow the epic's rule: agents may tighten one from their measurements, never loosen it;
one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
on. A budget measured while other lanes run or while the owner plays is judged as measured: a pass stands, a
miss is re-measured on a quieter PC before it counts. Developer loop: no new limit; each fast GPU test renders
a small target within the gate's 1 s; the summary states the full gate's time before and after.

## Moddability
No content packs until M3 and no mod loader until M6, so textures from packs (`m4-pack-art`) and material
defs (`m4-meshes-materials`) come later. A presentation mod reaches exactly what the engine's own code
reaches: `IRenderer`, targets, textures from pixels, sprites, materials and the camera are public types in
`Economicon.Render`. `testmods/TestMod.Presentation` plays that mod here. Engine numbers a game or mod would
tune (frames in flight, the per-frame upload limit, batch buffer sizes) are passed in by whoever creates the
renderer, so they can move into content without a rewrite. No hooks, callbacks or options for modders.
Proof: the *Done when* item "A mod can use it".

## Visibility
- The frame report as JSON (passes in order, draw calls, batches, sprites drawn and skipped, target size,
  frame time, CPU time), on request from the renderer and in `econ bench --json` for `sprites-load`.
- Readback of any offscreen target and of the window's last frame to pixels, so tests and Claude check what
  was drawn (PNG follows with `m4-pack-art`'s writer).
- The structured log records the backend and GPU the renderer chose when it is created, and every target or
  upload error with its size and limit.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** public type and member names within §10's model;
the upload and batching scheme (by the step 1 measurement); how sorting is implemented (the order it must
give is in *Done when*); frames in flight; present mode and vsync; the frame-time method within the epic's
definition; which thread owns the GPU device within SDL's per-OS rules (without ruling out the split
`m4-game-host` will build); the sprite shader(s) and vertex format; the sampling filter (tests use point
sampling); the blending formula (default: premultiplied alpha); the coordinate convention (origin, axis
direction, units); the size limit within the rule in *Done when*; the per-frame upload limit; what a draw of a
texture whose upload has not finished does (default: skipped and counted in the frame report); how the
window's last frame is read back; whether a sprite carries a rotation (no *Done when* item needs one); the
frame report's JSON shape beyond the required fields; how `econ` keeps SDL unloaded for verbs that do not
render; the scene's shape within the provisional sizes; exception types; internal naming and file layout.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package; switching
from SDL_gpu to FNA3D; anything that weakens "renders on 3 OS" (such as a CI runner that cannot run the GPU
tests, or a hidden window on a CI runner that cannot take a swapchain); any owner-controlled file not granted
below; anything that weakens a check; any departure from the design doc beyond the project order the spike
already parked. The shader compilers and the CI GPU driver are questions `m4-gpu-spike` parked; this goal does
not park them again.

## Owner files this goal may change
None. Declared public API files, settings, CI and the reference test are changes agents make with a reason
(workflow doc, *Settings and test changes are yours*).

## Risks and unknowns
- **The shader compilers may still be unanswered.** Then textured drawing waits (see *Approach*, step 0);
  everything that needs no shader goes on.
- **CI runners have no GPU.** Rendering on each runner depends on what the spike found and on the owner's
  answer about a Linux software driver; this goal follows the spike's setup and adds no new way to leave a
  test out (a skipped test fails the check).
- **A hidden window on CI may not take a swapchain** (SDL's offscreen or dummy video driver may offer none).
  The *On screen* task checks this first on all three runners; if a runner cannot, that is parked as an owner
  question (it weakens a check) and the owner's-PC run still goes ahead.
- **Pixel-exact readback across D3D12, Vulkan and Metal.** Rasterization and sampling rules can differ at
  pixel edges; tests use pixel-aligned geometry and point sampling, and where a tolerance is unavoidable the
  test states it and why.
- **SDL_gpu's size limits.** SDL_gpu may not report a device's maximum texture size; the size-limit decision
  record finds what it reports and what each backend guarantees.
- **Uploads from another thread.** SDL_gpu's rules for mapping transfer buffers and submitting copy work off
  the thread that owns the device need research before the staging scheme is built.
- **100,000 moving sprites per frame** means megabytes of instance data per frame; the step 1 measurement
  finds whether the upload or the fill rate is the limit before the API is fixed.
- **Frame time with frames in flight.** Fences show when the GPU finished, not when it started; the method
  must not count queueing latency as frame time or hide GPU-bound frames.
- **Zero allocation through the bindings.** SDL3-CS calls on the frame path may allocate (strings, delegates,
  arrays); the allocation test comes before the sprite path is optimized.
- **The GPU is shared with the owner's games**, and GPU runs can skew other lanes' CPU baselines: fast tests
  stay small, full-size runs are brief, and only one lane at a time records a baseline.
- **SDL's thread rules** (window on the main thread on macOS) bind the swapchain; keep the device's thread a
  choice `m4-game-host` can still make.
- **`m4-gpu-spike` and `m4-platform-input` may ship different surfaces** than guessed here; follow what shipped.
- **Context size.** Plan the measurement spike and each piece of the renderer as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `sprites-load` listed with its frame times, 0 bytes per frame and its baseline.
3. Read in `work/m4-render-core/progress.md`: the step 1 measurements, the decision records, and the run with
   a visible window on his PC.
4. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
