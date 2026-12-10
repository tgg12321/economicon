# Progress

## Planned 10 tasks (2026-12-10)

Planned from `goal.md` (approved), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 3, 9, 10 and 11, and
what `m4-gpu-spike` shipped on `main` (`src/Economicon.Platform/App.cs`, `src/Economicon.Render`,
`src/Economicon.RenderSmoke`, `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`, and its
`progress.md` and `questions.md` records).

**Why 10 tasks, not 6 to 8** (plan-goal, step 3). The goal has 10 *Done when* items, and nine of them need
tests of their own: targets and their size limit, the pass sequence, the camera, sprites and materials, sort
order and batching, uploads off the frame thread, frame time and the frame report, the bench scene with its
baseline, and the mod assembly. Beyond those, goal.md itself asks for two tasks that are not one of its items:
*Approach* 1 wants the upload-and-batching measurement as its own step "before the public surface is built"
(and *Risks* says the limit must be known before the API is fixed), and *Approach* 7 keeps the swapchain last
because it waits on `m4-platform-input`. Folding any pair together would put more than five acceptance
criteria in one task. The order is the one *Approach* gives, with one change: the frame report (T5) comes
after sprites (T3) and the camera (T4), because the report's draw-call, batch and sprite counts and the
heavy-GPU frame-time test all need something drawn to count.

**What `m4-gpu-spike` already settled**, so this goal does not decide it again: frame time is taken where a
frame's fence signals (its A10; SDL_gpu has fences and nothing else); compiled shaders are committed and only
a PC that has the tool rebuilds them (A13); `Economicon.RenderSmoke` is kept, because on macOS it is the only
thing that can draw (A9); the presentation project order `Platform` then `Render` is in effect (its Q1,
answered option 1). Its three owner questions are all answered, so no task here is blocked on a shader
compiler (goal.md *Approach* 0, *Risks*).

**Starting state.** The branch is `goal/m4-render-core` at `626860e`, its own worktree. `m4-platform-input` is
not on `main` (its worktree is at `cc01f4a`), so T10 starts `blocked_by` "waits on `m4-platform-input`
reaching main"; every other task can be worked.

Follow-ups and notes from planning:

- The full gate's time before this goal is not yet measured here; T9 records it before and after (goal.md
  *Performance*, developer loop).
- Follow-up (seen at planning, 2026-12-10): a number of existing fast tests sit close to the gate's 1 s limit
  and tip over it while the owner games (Steam, a game and a QEMU VM running, agents at below-normal priority
  off the game's cores). Three runs of `pwsh -NoProfile -File scripts/check.ps1` on the clean planning commit
  went red with 8 such tests, red with 1 (`MeasureEveryThread_OfAJobWhoseWorkersAllocate_...`), then
  **GREEN in 31.2s**; no test failed on its assertions, only on its time, and a different set each run. Nothing
  here changes code, so this is pre-existing. It matters to this goal because every GPU fast test it adds must
  hold within that 1 s on the same busy PC (goal.md *Performance*, developer loop): keep each one's target
  small and prefer `[Category("Slow")]` over a test that only passes on an idle machine.

## 2026-12-10: T1, three ways to get 100,000 moving sprites to the GPU, measured

A throwaway spike under the git-ignored `tmp/t1/` (`m4-gpu-spike` A3) timed three real schemes offscreen at
2560×1440 with 100,000 sprites, every one moving every frame, on this PC in Release through Direct3D 12. It
uses `ppy.SDL3-CS` 2026.1002.1 directly (not the engine's `App`, whose device is `internal` to
`Economicon.Render`), with its own HLSL compiled to DXIL by the Windows SDK's `dxc.exe` 1.7.2308. **Nothing
outside `work/m4-render-core/` changed**; `git status --porcelain` printed nothing, and the fast check was
`GREEN in 17.5s` at the start of the task and is green at the end.

**All three schemes draw the identical picture**: the hash of the last frame's 3,686,400 pixels is `e87d3bd2`
for every scheme at the chosen scene shape, `6a5b59d7` at 16-pixel sprites and `5b222015` on a 640×360 check.
So the times below compare three ways of sending the same frame, not three different pictures.

### Decision: how a frame's sprite data reaches the GPU (T1, 2026-12-10)
**Question:** 100,000 moving sprites mean megabytes of per-sprite data every frame. Which scheme carries it,
and is the upload or the fill rate the limit?

**Options, each built and measured:**
- **(A) A storage buffer expanded in the vertex shader.** One 40-byte record per sprite (position, size, uv
  rectangle, packed tint, pad) in a `StructuredBuffer` bound as a vertex storage buffer; the pipeline has no
  vertex input state at all, the four corners come from `SV_VertexID` and the sprite from
  `SV_InstanceID` plus a per-batch first-sprite index pushed as uniform data. 4.0 MB uploaded per frame.
- **(A2) The same record in an instance-rate vertex buffer.** The same 40 bytes, declared as three vertex
  attributes (`FLOAT4` position-and-size, `FLOAT4` uv rectangle, `UBYTE4_NORM` tint) at
  `SDL_GPU_VERTEXINPUTRATE_INSTANCE`; corners again from `SV_VertexID`; a batch is a buffer binding offset,
  so no uniform is pushed per batch. 4.0 MB uploaded per frame.
- **(B) Expanded vertex buffers.** The CPU writes four 20-byte vertices per sprite (position, uv, packed
  tint) and a static index buffer gives six indices per sprite. 8.0 MB uploaded per frame, plus 2.4 MB of
  indices uploaded once.

**Measured** (1,000 frames after 60 warm-up frames; frame time is the interval between consecutive frames
taken where the GPU's fence for that frame signals, as `m4-gpu-spike` A10 chose; ms; three repeats of each
combination). The first repeat ran while the PC was busiest and its spread is machine noise, so the two
settled repeats are given:

| Scheme | Frames in flight | median | 99th pct | max | CPU, frame start to submit (median) | Uploaded / frame | Allocated / frame |
|--------|------------------|--------|----------|-----|--------------------------------------|------------------|-------------------|
| A storage buffer | 1 | 1.420, 1.421 | 1.725, 1.718 | 2.384, 2.346 | 0.325, 0.319 | 4,000,000 B | 0 |
| A2 instance buffer | 1 | 1.402, 1.404 | 1.549, 1.516 | 2.389, 2.357 | 0.314, 0.312 | 4,000,000 B | 0 |
| B expanded vertices | 1 | 1.645, 1.654 | 1.948, 1.952 | 2.851, 2.667 | 0.394, 0.405 | 8,000,000 B | 0 |
| A storage buffer | 2 | 1.046, 1.040 | 1.079, 1.074 | 1.350, 1.325 | 0.309, 0.307 | 4,000,000 B | 0 |
| A2 instance buffer | 2 | 1.043, 1.037 | 1.091, 1.077 | 1.614, 1.318 | 0.310, 0.311 | 4,000,000 B | 0 |
| B expanded vertices | 2 | 1.319, 1.315 | 1.365, 1.359 | 1.603, 1.766 | 0.440, 0.423 | 8,000,000 B | 0 |

**Is the upload or the fill rate the limit?** Neither, at this scene: the frame is GPU-bound and the two costs
are of the same order. Four runs of scheme A, frames in flight 1, separate them (medians):

| What the frame does | Uploaded / frame | Covered pixels / frame | Frame time |
|---------------------|------------------|------------------------|------------|
| Clear only (8 one-pixel sprites) | 320 B | 8 | 0.078 ms |
| 100,000 sprites of 1 pixel: the whole upload, almost no fill | 4,000,000 B | 100,000 | 0.589 ms |
| 10,000 sprites of 101 pixels: a tenth of the upload, the same fill | 400,000 B | 102,010,000 | 0.766 ms |
| 100,000 sprites of 32 pixels (the chosen scene) | 4,000,000 B | 102,400,000 | 1.420 ms |

So of the 1.42 ms frame, about 0.08 ms is the clear, about 0.51 ms is the upload and per-sprite vertex work
for 100,000 sprites, and about 0.65 ms is filling 102 million blended pixels (about 160 billion pixels a
second). Each is comfortably inside the budget on its own, and the 4 MB upload costs about 0.13 ms per
megabyte including the CPU's write of it.

**Sources (opened in this session):** `SDL_gpu.h` on SDL's `main` branch, downloaded to `tmp/t1/sdl/`
(https://raw.githubusercontent.com/libsdl-org/SDL/main/include/SDL3/SDL_gpu.h): lines 2758-2815 and
3056-3099 (the HLSL register spaces a vertex storage buffer, a sampler and uniform data must be authored in),
1176-1177 (`SDL_GPU_VERTEXINPUTRATE_VERTEX` and `_INSTANCE`), 2384-2392 (Direct3D 12 takes vertex semantics
as `TEXCOORD0`, `TEXCOORD1`, …, and Resource Binding Tier 2 is required by default, with a property for Tier 1
"if (and only if) the application uses 8 or fewer storage resources across all shader stages"), 317-328 (the
coordinate system, quoted below). The measurements above and in `tmp/t1/spike/`.

**Chosen: (A2), one 40-byte record per sprite in an instance-rate vertex buffer.** A and A2 are the same
speed within the noise (1.402 against 1.420 ms at one frame in flight, 1.043 against 1.046 at two) and upload
the same 4 MB, so the choice is on the other constraints:
- **The layout is declared, not inferred.** A vertex attribute's format and offset are given to SDL and are
  the same on every backend. A storage buffer's layout is a shader struct that SDL_shadercross translates to
  SPIR-V and Metal through SPIRV-Cross, where `float2`/`uint` packing rules differ; goal.md's risk
  "pixel-exact readback across D3D12, Vulkan and Metal" is one fewer place to be caught out.
- **No resource-binding tier requirement.** A vertex storage buffer counts against Direct3D 12's Tier 2
  resource binding (`SDL_gpu.h` 2386-2392); a vertex buffer does not.
- **It is the mechanism meshes will reuse.** `m4-meshes-materials` draws instanced meshes, which is the same
  vertex buffer plus instance-rate buffer shape, and `m4-gpu-spike`'s `TexturedQuad` already proved vertex
  buffers and a pipeline's vertex layout on all five backend-and-device pairs its CI ran.
- **A batch is a binding offset, not a uniform push**: 8 bindings a frame instead of 8 uniform pushes.
Scheme B is rejected: 16 % slower at one frame in flight and 27 % at two, twice the upload, a quarter more
CPU, and the CPU has to write four corners per sprite instead of one record.

**The vertex format and buffer kind chosen:** one vertex buffer at slot 0,
`SDL_GPU_VERTEXINPUTRATE_INSTANCE`, pitch 40 bytes; attributes `FLOAT4` at offset 0 (position x, y and size
x, y in pixels), `FLOAT4` at offset 16 (uv minimum and maximum), `UBYTE4_NORM` at offset 32 (the tint); four
bytes of pad keep the pitch a multiple of 8. The four corners are `float2(id & 1, (id >> 1) & 1)` from
`SV_VertexID` over a triangle strip, so no index buffer and no per-corner upload.

### Decision: the `sprites-load` scene's shape (T1, 2026-12-10)
**Options:** (a) 32-pixel sprites, 100,000 of them, 8 textures of 256×256: 102.4 million covered pixels, 27.8
times the target's own pixels, and 99.7 % of the target not the clear colour. (b) 16-pixel sprites: 25.6
million covered pixels (6.9 times over), which measured *faster* (median 0.854 ms) but leaves the frame so
short that the machine's own noise is most of what the 99th percentile shows. (c) Sprites large enough to be
fill-bound only, which would stop measuring the upload the scene exists to measure.
**Chosen:** (a). It is the only shape of the three where the upload and the fill are both real work, and it
is the heavier one, so a budget it passes is not passed by being small.

**The scene:** 100,000 sprites of 32 by 32 pixels on a 2560×1440 offscreen target; 8 textures of 256×256
RGBA (262,144 bytes each, uploaded once), each cut into 32-pixel tiles with a one-pixel border so a wrong
sub-rectangle shows; each sprite keeps one tile as its sub-rectangle and an opaque tint. Every sprite moves
every frame by between a third of a pixel and two pixels on each axis and bounces off the target's edges. The
sprites are grouped by texture, 12,500 each, so the frame draws 8 batches. Covered pixels per frame
102,400,000 (27.8 times the target's 3,686,400); the fraction of the target that is not the clear colour is
0.9969.

**Against the provisional budget** (goal.md *Performance*: median ≤ 3 ms, 99th percentile ≤ 6.9 ms, maximum
≤ 13.9 ms, 0 bytes per frame), with the chosen scheme at this shape, the two settled repeats:

| Frames in flight | median | 99th pct | max | bytes per frame |
|------------------|--------|----------|-----|-----------------|
| 1 | 1.402, 1.404 ms | 1.549, 1.516 ms | 2.389, 2.357 ms | 0 |
| 2 (the default) | 1.043, 1.037 ms | 1.091, 1.077 ms | 1.614, 1.318 ms | 0 |

**The budget is met with room to spare** — the maximum is a fifth of the 13.9 ms ceiling — so no question is
parked and T8's `blocked_by` stays null. No budget is tightened either: this spike's loop is not `econ
bench`'s, and T8 measures the real one. **What else was running:** the PC was in use (Steam and its helpers, a
QEMU virtual machine, Chrome, a game, agents); a snapshot right after the runs showed the GPU's 3D engines at
0.2 % and the CPU at 30.3 %. Judged as measured (goal.md *Performance*): the GPU was quiet, which is why the
settled repeats are tight, and the first repeat's 17 to 37 ms outliers are the CPU's contention, not the
scheme's — the same settings measured 1.4 ms median twice afterwards. No baseline is recorded here.

### Decision: the coordinate convention (T1, 2026-12-10)
**Options:** (a) Pixels with the origin at the target's left top, x right, y down, and texture coordinates
0 to 1 from the left top; world units are pixels at zoom 1, and the camera (T4) maps world to pixels.
(b) y up from the bottom left, as OpenGL and most world-space maths do: every readback, every texture upload
and every sub-rectangle would then be flipped against the row order the pixels actually arrive in.
**Source:** `SDL_gpu.h` 309-328, verbatim: "The GPU API uses a left-handed coordinate system, following the
convention of D3D12 and Metal… **Viewport Coordinates:** The top-left corner has an x,y coordinate of `(0,
0)` and extends to the bottom-right corner at `(viewportWidth, viewportHeight)`. +Y is down. **Texture
Coordinates:** The top-left corner has an x,y coordinate of `(0, 0)` and extends to the bottom-right corner
at `(1.0, 1.0)`. +Y is down." It adds that where a backend differs (Vulkan), "SDL will automatically convert
the coordinate system behind the scenes, so you don't need to perform any coordinate flipping logic in your
shaders". `m4-gpu-spike`'s `OffscreenTarget.ReadPixels` already hands back the top row first.
**Chosen:** (a). It is SDL's own convention for viewports and textures, the order the pixels read back in,
and the order a picture file keeps them, so nothing in the engine has to flip. Normalized device coordinates
are still y-up (-1 at the bottom), which is one line in the vertex shader: `y = 1 - pixelY * 2 / height`.

### Decision: the blending formula (T1, 2026-12-10)
**Options:** (a) Premultiplied alpha: source colour already multiplied by its alpha, blended with source
factor `ONE` and destination factor `ONE_MINUS_SRC_ALPHA`, giving `result = src + dst * (1 - src.a)`.
(b) Straight alpha, source factor `SRC_ALPHA` and destination `ONE_MINUS_SRC_ALPHA`, giving
`result = src * src.a + dst * (1 - src.a)`.
**Sources:** `SDL_gpu.h` 1296-1309 (the blend factors, `SDL_GPU_BLENDFACTOR_ONE` and
`_ONE_MINUS_SRC_ALPHA` among them) and 3828-3829 (the blend-constant factors), read in this session;
https://www.shawnhargreaves.com/blog/premultiplied-alpha.html, read in this session, which gives exactly
these two factor pairs and both equations, and for premultiplied alpha: "It works properly when filtering
alpha cutouts" (its worked example gives straight alpha a dark fringe of (0, 64, 128) where premultiplied
gives the expected (0, 128, 128)), "It works properly when doing image composition", "It is a superset of
both conventional and additive blending. If you set alpha to zero while RGB is non zero, you get an additive
blend", that filtering and premultiplied blending "are both linear transforms, and are therefore
associative", and the warning that "Drawing a non premultiplied color with premultiplied blending will not
give sensible results".
**Chosen:** (a), premultiplied alpha, exactly `result.rgb = src.rgb + dst.rgb * (1 - src.a)` and
`result.a = src.a + dst.a * (1 - src.a)`, which is goal.md's default and what the spike's pipeline measured
above ran with. It is correct under filtering, which matters because sprites sample sub-rectangles of a
texture; it keeps additive blending reachable without a second pipeline; and it composes associatively, which
is what a fixed pass sequence drawing over its own result needs. The cost the source warns about is that
texture pixels and tints have to be premultiplied: T3 states where that happens and proves the equation with
a pixel test within 1 per channel.

### Decision: the sampling filter (T1, 2026-12-10)
**Options:** (a) Point sampling (`SDL_GPU_FILTER_NEAREST` for both minification and magnification, nearest
mipmap mode, clamp to edge): a pixel takes the one texel under its centre, so a readback is the texel's own
bytes and a pixel test can be exact. (b) Linear filtering: smoother when a sprite is not at its texture's
own scale, but a pixel's colour is then a weighted mix whose weights differ at pixel edges between D3D12,
Vulkan and Metal, so every pixel test would need a tolerance.
**Source:** `SDL_gpu.h` 1335-1336 (`SDL_GPU_FILTER_NEAREST` "Point filtering", `_LINEAR`); goal.md *Risks*
("Rasterization and sampling rules can differ at pixel edges; tests use pixel-aligned geometry and point
sampling"); `m4-gpu-spike` T9's quad, whose nearest sampler read back exactly under every texel on five
backend-and-device pairs.
**Chosen:** (a) as the sprite material's default and in every test. The filter is a material parameter, so a
game or mod that wants linear sets it; nothing here rules that out.

### Decision: frames in flight (T1, 2026-12-10)
**Options:** (a) One: each frame is submitted with a fence and waited on before the next is built, so every
finish stamp is the GPU's own and the frame time is exact. Measured median 1.402 ms. (b) Two (SDL's own
default for a swapchain): a ring of two slots, each with its own staging and GPU buffer; the frame thread
waits on the oldest slot's fence before reusing it, which is where the stamp is taken. Measured median
1.043 ms — 26 % faster — with the tightest spread of all (99th percentile 1.077 ms, maximum 1.318 ms).
(c) Three: median 1.042 ms, no faster than two, and its spread widened (one interval as short as 0.346 ms
and a maximum of 13.037 ms), because with three slots a stamp can be taken well after the GPU actually
finished and the error lands on the neighbouring interval.
**Sources:** `SDL_gpu.h` 4710-4736 (`SDL_SetGPUAllowedFramesInFlight`: "The default value when the device is
created is 2", minimum 1, maximum 3, "Higher values increase throughput at the expense of visual latency",
and that calling it "will stall and flush the command queue"), read in this session; `m4-gpu-spike` A10,
which measured 17 to 20 % more frames on Direct3D 12 from a polled fence ring; the measurements above.
**Chosen:** (b), two, as the default that whoever creates the renderer passes in (goal.md *Moddability*: the
engine numbers a game or mod would tune come from the creator, not a constant). It is SDL's own default, it
is the fastest of the three and the steadiest, and the error in a stamp stays small because the frame thread
waits on the oldest slot before it can build into it. One stays available and is what a test wanting an exact
per-frame number uses. Three is not offered a reason: it bought nothing and cost precision.
**What this does not decide:** T5 states how the stamp is taken and proves a GPU-bound frame cannot hide
behind CPU time; this record only fixes how many frames may be pending.

### Decision: which thread owns the GPU device (T1, 2026-12-10)
**Options:** (a) The device belongs to no thread: whoever creates `App` creates it, any thread may create and
destroy GPU resources and map transfer buffers, a command buffer belongs to the thread that acquired it and
must be submitted there, and only the window's swapchain calls are pinned to the thread that created the
window. (b) Pin every GPU call to one render thread, which would put texture staging back on the frame thread
and contradict design §4.2.
**Sources (`SDL_gpu.h`, read in this session):** 52-56 ("Complex scenes can use multiple command buffers,
maybe configured across multiple threads in parallel, as long as they are submitted in the correct order");
582-583 ("In multi-threading scenarios, you should only access a command buffer on the thread you acquired it
from"); 3647-3651 ("The command buffer may only be used on the thread it was acquired on. The command buffer
should be submitted on the thread it was acquired on… It is valid to acquire multiple command buffers on the
same thread at once"); 4653, 4795, 4825 and 4875 (the four swapchain functions, each "\threadsafety This
function should only be called from the thread that created the window"); the only other thread-safety
warnings in the header are on `SDL_SetGPUBufferName` and `SDL_SetGPUTextureName` (3420, 3443), which the
header itself says to replace with a creation property. Resource creation, mapping and fences carry no thread
restriction.
**The experiment** (`tmp/t1/spike`, `--upload-thread`): while the frame thread (managed thread 2) ran 1,000
frames of the chosen scene, a second thread (managed thread 4) created a 1024×1024 texture and its own
transfer buffer, then repeatedly mapped it, wrote 4 MB, unmapped it, acquired *its own* command buffer,
submitted a copy pass and waited on its own fence. **1,073 copies, no failure**, and the frame's pixels came
out at the same hash `e87d3bd2`. So (a) holds on Direct3D 12 through `ppy.SDL3-CS`.
**What it costs, and what T7 must do about it:** with that second thread submitting as fast as it could, the
frame's median went from 1.035 to 1.381 ms and the frame thread's CPU time from frame start to submit went
from 0.337 to 1.373 ms — about a millisecond of CPU added to the frame thread by contention on SDL's submit
path (`m4-gpu-spike` A10 found the Direct3D 12 backend holds its submit lock across a fence wait). The
staging thread must therefore be rate-limited, not left to submit freely: that is exactly the per-frame limit
T7 states, and T7 should also weigh handing the recorded copy to the frame thread's own command buffer
instead of submitting from the staging thread.
**Chosen:** (a). The device stays unowned, so `m4-game-host` can still put the sim and the frame on different
threads, and macOS's rule that the window belongs to the main thread binds only the swapchain (T10), not the
device.

### Evidence
- The spike: `tmp/t1/spike` (`Program.cs`, four HLSL shaders, `dotnet build -c Release`), run as
  `Spike.exe --scheme <storage|instance|expanded> --sprites 100000 --sprite-side 32 --width 2560 --height
  1440 --frames 1000 --warmup 60 --in-flight <1|2|3> [--upload-thread]`, exit 0 every run. Shaders compiled
  with `"%ProgramFiles(x86)%\Windows Kits\10\bin\10.0.26100.0\x64\dxc.exe" -T <vs_6_0|ps_6_0> -E main -Fo
  Shaders/Compiled/<name>.dxil Shaders/<name>.hlsl`.
- Every run reported `allocatedBytesPerFrame` 0 (`GC.GetAllocatedBytesForCurrentThread` across the measured
  frames, divided by them): writing sprite data straight into the mapped staging buffer allocates nothing,
  and neither does any `ppy.SDL3-CS` call on that path.
- The three schemes' pixel hashes are equal at every size tried, so the comparison is of equal work.
- `m4-gpu-spike`'s `shadercross` build is gone with its worktree, so this throwaway used the Windows SDK's
  `dxc` for DXIL alone. **T3 needs `shadercross` rebuilt** (its A13 records how) to make the committed DXIL,
  SPIR-V and Metal forms of the real sprite shaders.
- Fast check: `GREEN in 17.5s` at the start (`[ok] build 7.6s`, `[ok] tests (fast) 8.7s`, `[ok] guard scan
  1.1s`) and `GREEN in 40.3s` at the end. The first run at the end was `RED in 47.4s` with six fast tests over
  the 1 s limit on their time alone and no assertion failed, the busy-PC flake recorded at planning; the GPU
  runs above had just finished, and the next run was green. No repository code changed in this task. CI run
  48646123522 was in progress at the start of the task and no job had failed.

**Looked at:** every run's JSON line (frame and CPU times, bytes uploaded and allocated, covered pixels, the
fraction of the target drawn, the pixel hash) and the drawn fraction of 0.9969 proving the scene really
covers the target; the GPU and CPU usage snapshot taken right after the runs.

**Follow-ups noticed:**
- T3: the sprite shader's corner comes from `SV_VertexID` over a triangle strip, which means one draw call
  per batch and no index buffer; `m4-meshes-materials` will need an index buffer for meshes, and the two can
  share one pipeline layout only if the sprite path keeps its vertex buffer slot at 0.
- T7: the contention number above (about 1 ms of frame-thread CPU under a freely submitting staging thread)
  is the measurement its per-frame limit should be set against.
- T5: with two frames in flight, a finish stamp can be taken slightly after the GPU finished; the error lands
  on the neighbouring interval. Measured at two slots it is small (99th percentile 1.077 ms against a median
  of 1.043 ms), at three it is not. T5's record should say this is why the ring is two deep.
