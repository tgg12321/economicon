# Progress: lit-planets

## 2026-12-27 - Planned 8 tasks

Read goal.md, CLAUDE.md, `docs/agents/workflow.md`, design sections 10 and 13, and the renderer the goal
builds on: `IRenderer` (mesh, camera and sprite entry points), `OrthographicCamera`, `PassCameras`,
`Renderer.Meshes.DrawMesh`, `SpriteQueue.Meshes`, `MeshPipeline`, `MeshVertex`, `MeshGeometry`, `Mesh`,
`MeshVersion`, `MeshBuffer`, `RendererSettings`, `OffscreenTarget` (depth), `EngineShaders`, `MaterialDef`,
`PackMaterials`, the four mesh HLSL files and their committed compiled forms. On the measuring side:
`PresentationAcceptance` (the drawn inventory and `RequiredScenes`), `SpeedScenes`, `EngineSuite.FrameBudgets`,
`MeshField`, `BenchCommand` (`--pictures`), `benchmarks/baselines.jsonl`. On the mod side:
`testmods/TestMod.Presentation/FencePosts.cs`, which already draws a mesh through the public API alone.

What the plan is shaped by, found while reading:

- **The shader compiler is a gate on every other task, and so is the record lookup.** `SDL_shadercross` is not
  installed here; `work/m4-gpu-spike/progress.md` (T9) holds the pins, the two SHA-256 checks and the cmake
  commands that build it, and `src/Mercator.Render` only compiles shaders when the `Shadercross` property
  points at the tool. Five of the eight tasks change or add a shader. Reading a per-cell record in the vertex
  shader is also the goal's first named risk, and the goal asks for it to be proved first with a small pixel
  test. Both are therefore T1, a spike of its own rather than folded into the first task that needs it: if the
  lookup does not work on a backend, the goal's whole approach (keep the shape still, stream the records)
  fails, and nothing after T1 is worth starting. T1 also re-proves the committed compiled shaders are
  byte-for-byte what the pinned tool produces, so the later tasks' recompiles mean something.
- **The camera is composed on the CPU today.** `Renderer.Meshes.DrawMesh` builds the instance matrix as
  `transform * camera` from the flat camera's four numbers, and `PassCameras` stores one `Vector4` a pass that
  the sprite and line shaders take as a uniform. A perspective camera cannot be squeezed into four numbers, so
  T2 widens what a pass holds and what the scene's sprite and line shaders take - which is why T2 depends on
  T1 having the compiler back. That is also why T2's fourth criterion is a pixel comparison of today's output:
  the flat path must come out unchanged.
- **Depth is one line and five pipelines.** `OffscreenTarget.DepthFormat` is `D16_UNORM` and the solid,
  transparent, textured, scene-sprite and line pipelines all name it. T3 is its own task because the change
  touches all five and because its proof needs a perspective camera (4 radii away), so it follows T2.
- **Lighting before records, not with them.** The per-cell colour, height and glow all feed the lit shading, so
  T5 writes into the shader T4 adds rather than into a second one. T4 ends with the lit shader in the shader
  catalogue and nameable from a material def, which is what T7's data mod then patches.
- **The record set's lifecycle is the task, not its shape.** T5 gets the records read (a cell number per
  vertex, a colour, a height along the normal, a glow). T6 gets them replaced: no mesh bytes resent, inside
  the existing per-frame upload allowance, never half an update, and blended between two sets. The three
  guarantees and the blend are one mechanism - two sets live at once with a factor - so they are one task.
- **The bench scene is last and carries its own measurement.** The 400,002-cell planet needs the camera, the
  depth, the lighting and the replacement working, and its budget, its first baseline and its picture go with
  the scene that produces them rather than into a task of their own.
- Eight tasks for eight *Done when* items, with the last of them (the full check here and online) left to
  `finish-goal`, which confirms it once.

Settings, golden and declared-API files these tasks will change, each with its reason to be written in this
file by the task that changes it: `src/Mercator.Render`'s declared public API file (T2, T4, T5), any mod
project's own declared API file (T7), `benchmarks/baselines.jsonl` and `benchmarks/speed-scenes.md` (T8). No
task needs a process file.

Two plan-time assumptions are logged in questions.md (A1, A2); neither blocks a task.

## 2026-12-27 - T1: the shader compiler is back, and a vertex shader reads a record per cell

**The shader compiler, rebuilt from the pins in `work/m4-gpu-spike/progress.md` (T9).** SDL_shadercross at
commit `44d743a8035bb1fb888ffd86c3b1ec30d4ddb2a6`, its SPIRV-Cross submodule at
`f11ba9f0b21ba8fc15153d50a2a1ae31ab1cf8f7`, Microsoft's `dxc_2026_02_20.zip` and SDL's `SDL3-devel-3.4.22-VC.zip`.
Both SHA-256 checks pass (`sha256sum -c`): `dxc_2026_02_20.zip: OK`, `SDL3-devel-3.4.22-VC.zip: OK`, against
`a1e8903142...36151e` and `8e2abf2c6a...30954b`. The zip's pin is also the one shadercross itself carries
(`build-scripts/download-prebuilt-DirectXShaderCompiler.cmake` lines 3 and 4, equal to T9's record). The two
CMake builds and installs ran to `BUILD-OK`; the tool is
`tmp/t1/tool/shadercross.exe` (with `SDL3_shadercross.dll`, `spirv-cross-c-shared.dll`, `SDL3.dll`,
`dxcompiler.dll`, `dxil.dll`), all under the git-ignored `tmp/`, referenced by no project.

Recompiling every committed shader with it leaves `src/Mercator.Render/Shaders/Compiled` byte for byte
unchanged: after touching all eight HLSL sources,
`dotnet build src/Mercator.Render -p:Shadercross=<tmp/t1/tool/shadercross.exe>` rebuilt all 24 files and
`sha256sum -c` reported `OK` for every one, with `git status` clean. The committed forms are what the pinned
tool produces, so the later tasks' recompiles mean something.

**The record lookup.** `tests/Mercator.Render.Tests/CellRecordTests.cs` draws four stripes through a pipeline
of its own: every vertex carries its stripe's cell number, and a graphics storage buffer of four colours is
all that decides what the stripes look like. Each stripe's 16 by 32 block reads back exactly its record's
colour, 0 pixels otherwise. Seen green on **direct3d12** (DXIL) and on **vulkan** (SPIR-V) here, by running the
test with `SDL_GPU_DRIVER` set to each; **metal** (MSL) compiles but has no machine here, and is the CI
matrix's to confirm at finish, as are the other systems' drivers.

The probe sits in the test project, not in the engine: it proves the GPU mechanism whatever material later
carries the lookup (A2 keeps records to the lit material, which T4 builds), and no game ships a probe shader.
The test writes `cell-records.png` beside the tests' own output; opened, it is four stripes, red, green, blue
and white, left to right, which is the four records in order (`.claude/rules/visibility.md`).

Red first, as the task asks: with `result.Colour` set to a constant instead of `Cells[v.Cell]` the test failed
on all four stripes, 32 of 32 pixels wrong in each (the picture was 16 by 8 then). Restoring the lookup made
it pass.

### Decision: how per-cell records are laid out and bound (T1, 2026-12-27)
**Options:**
- **A graphics storage buffer read in the vertex shader.** `StructuredBuffer<float4> Cells : register(t0, space0)`
  in HLSL; the buffer is created with `SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ` and bound with
  `SDL_BindGPUVertexStorageBuffers`. SDL's binding convention puts a vertex-stage storage buffer in the `t`
  registers of `space0`, after any sampled and storage textures; its SPIR-V equivalent is set 0 and its Metal
  equivalent the `[[buffer]]` table after the uniform buffers, which is what `shadercross` emits. The upload
  path has no layout rule beyond std430 (a four-component vector 16-byte aligned, which a `float4` already
  is), so a packed record array goes up as it is. One record a cell: 400,002 records of 16 bytes is 6.1 MB.
- **A sampled texture read in the vertex shader.** `SDL_BindGPUVertexSamplers` can bind one, so the read
  itself is possible. Against it: a texture upload must be aligned to the format's texel size, and on
  Direct3D12 and WebGPU "requires texture data row pitch to be 256 byte aligned, and offsets to be aligned to
  512 bytes" on some hardware, where "SDL will make a temporary copy of the data that is properly aligned,
  but this adds overhead to the transfer process" - a copy of the whole record set, every replacement, on the
  frame path. 400,002 records also do not fit one texture row, so the shader would have to turn a cell number
  into a row and a column, and a texture carrying records cannot also be a storage-read texture (SDL: "a
  texture cannot have both the SAMPLER and GRAPHICS_STORAGE_READ flags").
- **Duplicating the values into every vertex.** No lookup at all, and no new binding. Against it: goal.md puts
  the planet's vertices at about 90 MB, which at this engine's 32-byte `MeshVertex` is about 2.95 million
  vertices, 7.4 a cell. The same 16-byte value duplicated per vertex is 47 MB an update against 6.1 MB, 7.4
  times the bytes, and at the default 2 MB a frame (`RendererSettings.DefaultUploadBytesPerFrame`) that is
  about 23 frames an update against about 3. It also puts the records in the vertex stream, which is the one
  thing the goal's approach keeps still.

**Sources (opened in this session):**
- https://wiki.libsdl.org/SDL3/SDL_CreateGPUShader - the HLSL register convention per stage, and the SPIR-V
  and MSL equivalents.
- https://wiki.libsdl.org/SDL3/SDL_BindGPUVertexStorageBuffers - "Binds readonly storage buffers for use on
  the vertex shader", and the `GRAPHICS_STORAGE_READ` requirement.
- https://wiki.libsdl.org/SDL3/SDL_GPUBufferUsageFlags - the flags, and "If you use a STORAGE flag, the data
  in the buffer must respect std430 layout conventions."
- https://wiki.libsdl.org/SDL3/SDL_BindGPUVertexSamplers and https://wiki.libsdl.org/SDL3/SDL_CreateGPUTexture -
  vertex sampling is possible; the SAMPLER and GRAPHICS_STORAGE_READ flags are exclusive.
- https://wiki.libsdl.org/SDL3/SDL_UploadToGPUBuffer and https://wiki.libsdl.org/SDL3/SDL_UploadToGPUTexture -
  the buffer upload states no pitch rule; the texture upload states the texel-size alignment and the
  Direct3D12 256-byte row pitch warning quoted above.
- Measured here: the pixel test above, green on direct3d12 and vulkan, 0 wrong pixels in each of the four
  stripes; the byte counts are this repo's own (`MeshVertex` is 32 bytes,
  `RendererSettings.DefaultUploadBytesPerFrame` is 2 MB) against goal.md's 90 MB and 400,002 cells.

**Chosen:** the graphics storage buffer. It is the only option whose bytes are one record a cell with no
padding and no per-upload repacking, it keeps the vertex stream still, and the pixel test above proves the
vertex shader reads it correctly on both backends this PC has. T5 designs the record's own fields (a colour,
a height and a glow) and their std430 packing; T1 fixes only that they travel in a storage buffer the vertex
shader indexes by a cell number the vertex carries.

**Notes for review.** `tests/Mercator.Render.Tests/Mercator.Render.Tests.csproj` gained the same
`CompileShaders` step and embedded-resource item the engine project has, so the probe's own HLSL compiles
and travels in the test assembly instead of in the shipped engine.

**Follow-up (not this goal's):** nothing yet ties `tests/Mercator.Render.Tests/Shaders/Compiled` to its HLSL
on a machine without the tool, the same gap T9 recorded for the engine's own compiled shaders.

## 2026-12-28 - T2: the scene pass can be given a perspective camera

**What changed.** A pass's camera is no longer a `Vector4` of two scales and two offsets but a full
`Matrix4x4`. `PassCameras` keeps two of them per pass: `WorldToClip`, which a mesh multiplies its own
instance transform by, and `FlatToClip`, the same with the plane flat drawings stand in already folded in,
which the sprite and line shaders take as a `row_major float4x4` uniform and apply to `float4(world, 0, 1)`.
`PerspectiveCamera(Position, Target, Up, FieldOfView, Near, Far)` is the new public type and
`IRenderer.UseCamera` its new overload; a flat camera's matrix scales x and y as before, passes world z
straight through as clip depth, and sets the flat plane to 0.5, which is the exact number the sprite shader
used to write.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 111.1s` (build 66.1s, fast tests 37.4s,
guard scan 7.6s), and again after the allocation test below. `dotnet test tests/Mercator.Render.Tests
--filter "FullyQualifiedName~PerspectiveCameraTests"` -> 25 passed. The pixel tests that cover the flat
camera, the scene's meshes, sprites and lines, the overlay pass and the interface pass
(`CameraTests`, `SpriteTests`, `LineTests`, `MeshSceneTests`, `ClipTests`) -> 128 passed, unchanged.

Red first, three ways, each reverted afterwards:
- `Matrix4x4.CreateLookAtLeftHanded` and `CreatePerspectiveFieldOfViewLeftHanded` swapped for the
  right-handed pair: 3 of 25 failed (the two-square test and both sprite cases).
- the flat plane under a perspective camera moved from 0 to 0.5: 1 of 25 failed.
- `row_major` dropped from `Sprite.vert.hlsl`'s uniform and the shader recompiled: 7 of 45 `CameraTests`
  failed, which is what proves the engine's row-major `Matrix4x4` has to be declared as rows in the cbuffer.

**Looked at, not only tested** (`.claude/rules/visibility.md`).
`DrawMesh_UnderAPerspectiveCamera_DrawsTheNearerSquareLargerAndOverTheFartherOne` writes
`perspective-squares.png` beside the tests' output. Opened: one red square of 16 by 16 pixels left of
centre and, to its right, a 2-pixel-wide blue sliver - the farther square, four times smaller and drawn
second, showing only where the nearer one does not stand over it. The engine CLI gains no perspective verb
here; the goal's own scene for a human or an agent to open is T8's bench planet.

**Numbers behind the two-square test.** The camera stands 4 world units from the origin with a quarter-turn
field of view on a 64 by 64 target, so one world unit is 8 pixels there and 4 at twice the distance. The two
squares are the same 2-unit square: the nearer covers 256 pixels, the farther 64, and with both drawn - the
farther one second, so only depth can keep it back - the farther one is left with 16.

**Shaders recompiled** with T1's pinned tool at `tmp/t1/tool/shadercross.exe`:
`Sprite.vert` and `Line.vert` in all three forms. Rebuilding after each red check restored the committed
bytes exactly (`git status` clean), which is T1's claim about the pinned tool holding a second time.

### Decision: the perspective camera's conventions (T2, 2026-12-27)
**Question:** Which handedness, depth range and matrix order should a perspective camera use, set against the
flat camera's conventions and against what the mesh and sprite shaders already assume?

**Options:**
- **.NET's left-handed view and projection** (`Matrix4x4.CreateLookAtLeftHanded`,
  `CreatePerspectiveFieldOfViewLeftHanded`). SDL's own documentation states the target convention: "The GPU
  API uses a left-handed coordinate system, following the convention of D3D12 and Metal", its normalized
  device coordinates run from (-1, -1) at the lower left to (1, 1) at the upper right, "Z values range from
  [0.0, 1.0] where 0 is the near plane", and "If the backend driver differs from this convention (e.g.
  Vulkan ...), SDL will automatically convert the coordinate system behind the scenes, so you don't need to
  perform any coordinate flipping logic in your shaders." Measured here (the experiment below), the
  left-handed pair lands exactly on that: near -> 0, far -> 1, +y up, +x right.
- **.NET's right-handed view and projection** (`CreateLookAt`, `CreatePerspectiveFieldOfView`), the pair most
  .NET samples reach for. Measured here, a point one unit in front of a right-handed projection comes out at
  normalized z 2.02, outside [0, 1], and its x and y are negated: it is built for a clip space with z from -1
  to 1, not SDL's. Using it means a correction matrix of the engine's own on every camera, and two
  conventions for a reader to hold at once.
- **Hand-rolled matrices.** Full control over every element and no dependency on which handedness a .NET
  method means. Against it: about 30 lines of matrix arithmetic with no test but the pixel tests themselves,
  where the framework's own are already measured to be the convention SDL asks for.

**Row-vector order and the depth range are not a choice but a constraint the repo already carries.** The mesh
shaders read their instance matrix as four rows with the comment "System.Numerics row vectors" and multiply
`mul(float4(v.Position, 1), float4x4(...))`, and `Matrix4x4`'s own documentation says "the Vector2, Vector3,
and Vector4 instances are represented as rows: a vector v is transformed by a matrix M with vM
multiplication". So the sprite and line cbuffer takes `row_major float4x4` and multiplies the same way,
and a camera is `view * projection` in that order. Clip depth likewise: the flat camera passes world z
through unchanged into a depth target cleared to 1 and tested less-or-equal
(`OffscreenTarget.DepthFormat`, `MeshPipeline.cs:66`), so world z already *is* a 0-to-1 depth under a flat
camera; a perspective camera that maps near to 0 and far to 1 means the same thing, and a mesh drawn through
either hides the same neighbours.

**Sources (opened in this session):**
- https://wiki.libsdl.org/SDL3/CategoryGPU, section "Coordinate System" - every quote above.
- https://wiki.libsdl.org/SDL3/SDL_GPUViewport, https://wiki.libsdl.org/SDL3/SDL_CreateGPUGraphicsPipeline
  and https://wiki.libsdl.org/SDL3/SDL_GPUFrontFace - checked and say nothing about clip space or the depth
  range, so CategoryGPU is the only statement of it.
- https://learn.microsoft.com/en-us/dotnet/api/system.numerics.matrix4x4 - the row-vector rule quoted above.
- https://learn.microsoft.com/en-us/dotnet/api/system.numerics.matrix4x4.createperspectivefieldofview and
  .../createperspectivefieldofviewlefthanded - the argument checks each makes (field of view at or below 0 or
  at or above pi, near or far at or below 0, near at or above far, each an `ArgumentOutOfRangeException`);
  neither page states the depth range, which is why it was measured.
- https://learn.microsoft.com/en-us/dotnet/api/system.numerics.matrix4x4.createlookat and
  .../createlookatlefthanded - the left-handed ones exist in .NET 8 and later; neither page documents any
  argument check, which is why the camera makes its own.

**Measured here** (a throwaway console program under `tmp/`, run on this PC, field of view a quarter turn,
aspect 2, near 1, far 100):
- `CreatePerspectiveFieldOfViewLeftHanded`: view (0, 0, 1) -> normalized (0, 0, 0); view (0, 0, 100) ->
  (0, 0, 1); the top of the near plane -> (0, 1, 0); its right edge -> (1, 0, 0); a point behind the camera
  -> z 2.02 with a negative w, so it is clipped.
- `CreatePerspectiveFieldOfView` (right-handed): view (0, 0, 1) -> (0, 0, 2.02), the right edge -> x -1, the
  top -> y -1.
- `CreateLookAtLeftHanded` from (0, 0, -10) at the origin with up +y: the origin -> view (0, 0, 10), one unit
  up -> (0, 1, 10), one unit right -> (1, 0, 10), one unit towards the camera -> (0, 0, 9). So +x is right,
  +y is up and +z runs away from the camera, which is the flat camera's own sense of deeper.
- `CreateLookAtLeftHanded` with up along the line of sight, and with the camera standing on its target, both
  answer with a matrix full of NaN and throw nothing - hence `PerspectiveCamera`'s own checks.

**Chosen:** .NET's left-handed view and projection, multiplied `view * projection` as row vectors, with the
world between near and far drawn at depths 0 to 1. It is the convention SDL documents and SDL already
converts for every backend, it needs no correction matrix of ours, and it reads the same way as the depth a
flat camera already produces. Changing it later would mean new matrices in one method and re-recording every
perspective pixel test's expected pixels.

### Decision: where a sprite or a line stands under a camera (T2, 2026-12-28)
**Question:** The sprite and line shaders used to write clip depth 0.5 outright, while a mesh's clip depth is
its own world z. One matrix cannot do both. Which gives way?

**Options:**
- **Fold a plane into a second matrix.** The camera keeps two matrices: a mesh's, and a flat drawing's, which
  is the mesh's with a translation along z applied first. A flat camera's plane is 0.5 and a perspective
  camera's is the world's own z = 0, so a flat camera reproduces today's pixels exactly and a sprite under a
  perspective camera sits in the plane a 3D world's flat things would be expected to sit in. Cost: 64 more
  bytes per pass, built once per camera, and a second uniform value per bind in the shaders - 64 bytes
  instead of 16.
- **Shift the flat camera's own depth so world z = 0 lands at 0.5.** One matrix, no second array. Against it:
  every mesh drawn through a flat camera moves half a unit deeper, which changes which of two meshes wins the
  depth test and pushes meshes drawn beyond z = 0.5 outside the drawn range. `MeshSceneTests` draws at 0.1,
  0.5, 0.8 and 0.9 and would have to be re-recorded, and so would any game's.
- **Keep the shader writing 0.5 and use the matrix for x and y only.** No change to the flat camera at all.
  Against it: a sprite under a perspective camera then has no w of its own, so it is not projected - the one
  thing this task has to prove it is.

**Chosen:** the folded plane. It is the only option that leaves every pixel a flat camera draws today exactly
where it was - the 128 pixel tests above are that proof - while a sprite under a perspective camera is
projected like anything else in the z = 0 plane. Reversing it means choosing another plane constant, which is
one number in `PassCameras`.

**Notes for review.**
- `src/Mercator.Render/PublicAPI.Unshipped.txt` gained `PerspectiveCamera` and the two `UseCamera` overloads
  (`IRenderer` and `Renderer`), because the task's own acceptance asks for the new camera type and overload
  to be declared.
- `tests/Mercator.Render.Tests/SpriteTests.cs` builds a pass camera by hand to drive `SpriteQueue.Draw`
  directly; its `Vector4` became the matrix that method now takes. Same camera, same pixels - the test's
  assertions are untouched.

**Follow-ups (not this goal's):** nothing new.

## 2026-12-28 - T3: the scene draws against a 32-bit float depth target

The scene's depth format is no longer a constant. A renderer asks its device once, when it is created, whether
it offers a 32-bit float depth target; the answer goes to every scene pipeline (solid, transparent and
textured mesh, scene sprites, scene lines) and to every target's depth texture, so there is one place that
chooses and nothing can drift from it. A device that does not offer it falls back to the 16-bit target SDL
guarantees everywhere, and which one a run took is in the renderer's start line in the log and in the
`sceneDepth` field of every frame report.

New: `src/Mercator.Render/SceneDepth.cs` (the two formats, the choice and its name). Changed: `OffscreenTarget`,
`WindowTarget`, `SpriteQueue`, `SpriteQueue.Pipeline`, `SpriteQueue.Lines`, `MeshPipeline` and `Renderer` take
the format rather than reading a constant; `FrameReport` carries it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 134.6s`, 29 of 41 test projects, every
existing mesh and scene pixel test unchanged and passing. New tests in
`tests/Mercator.Render.Tests/SceneDepthTests.cs` (6, 139 ms):

- `DrawMesh_WithTwoSurfacesATenThousandthOfARadiusApart_ShowsOnlyTheNearerOne` - a planet's sea at radius 1
  and its land at 1.0001, both tilted towards a perspective camera 4 radii away, the land drawn first and the
  sea after it: not one pixel of the 64 by 64 picture is anything but the land.
- `..._ShowsTheFartherOneOnA16BitTarget` - the same draw on the format the engine used before: the sea shows
  through over more than half the picture. This is the test that fails on the old format, as the task asks.
- `Choose_OnADeviceThatOffersThePreciseFormat_TakesIt` and
  `Choose_OnADeviceThatOffersOnlyWhatSdlGuaranteesEverywhere_FallsBackToIt`.
- `DrawSpriteAndDrawLine_InASceneOnTheFallbackFormat_BothReachThePicture` - the scene's sprite and line
  pipelines take the chosen format too, not the one the engine used before.
- `Renderer_OnADeviceThatOffersOnlyWhatSdlGuaranteesEverywhere_SaysSoInItsLogAndEveryFrameReport`.

**Looked at, not only tested.** Both pictures the pixel test saves were opened:
`scene-depth-d32_float.png` is the land over the whole picture; `scene-depth-d16_unorm.png` is the sea with
the land breaking through in bands, which is the flicker the goal names. Through the CLI,
`econ bench presentation --json --only presentation:mesh-load` (Release) reports
`"sceneDepth":"d32_float"` in its frame report beside `"backend":"direct3d12"`, passes, allocates 0 bytes,
and its median of 987,800 ns is +0.1 % against its baseline of 986,700 ns - the deeper target costs the frame
nothing measurable. `dotnet run --project src/Mercator.RenderSmoke` draws the same device clean.

### Decision: which depth format the scene pass draws against (T3, 2026-12-28)
**Question:** A planet's sea and land, a ten-thousandth of a radius apart, seen from 4 radii, must not
flicker through each other. Which depth format does the scene pass draw against, and what happens on a device
that does not offer it?

**What SDL guarantees.** SDL does not guarantee a depth format per backend; it guarantees a set across all of
them. For `DEPTH_STENCIL_TARGET` usage its format page names as "universally supported": `D16_UNORM`, "Either
(but not necessarily both!) D24_UNORM or D32_FLOAT", and "Either (but not necessarily both!) D24_UNORM_S8_UINT
or D32_FLOAT_S8_UINT", and then says "Unless D16_UNORM is sufficient for your purposes, always check which of
D24/D32 is supported before creating a depth-stencil texture!" So `D16_UNORM` is the only depth format that
needs no query, and anything better has to be asked for with `SDL_GPUTextureSupportsFormat`. The Vulkan
specification's own mandatory-format table says the same thing underneath SDL's Vulkan backend: the
depth-stencil-attachment feature "must be supported for at least one of" `VK_FORMAT_X8_D24_UNORM_PACK32` and
`VK_FORMAT_D32_SFLOAT`. Microsoft's feature-level 11.0 format table marks `DXGI_FORMAT_D32_FLOAT` "Hardware
support required", so SDL's Direct3D 12 backend always has it; no Apple page that states Metal's depth
families could be read in this session (the two `MTLPixelFormat` pages returned their titles only and the
feature-set tables page is gone), so Metal is the backend this falls back for, and the fallback is why the
query is made rather than assumed.

**What this device reports** (`direct3d12`, NVIDIA GeForce RTX 3090, probed through
`SDL_GPUTextureSupportsFormat` for a 2D depth-stencil target in this session): `D16_UNORM` true,
`D24_UNORM` true, `D32_FLOAT` true, `D24_UNORM_S8_UINT` true, `D32_FLOAT_S8_UINT` true. So this PC runs the
precise path, and the fallback is reached in tests rather than by hardware.

**The precision each candidate gives.** The scene these numbers are for: a planet of radius 1, its sea at
radius 1 and its land at 1.0001, a perspective camera 4 radii from the centre with a quarter-turn field of
view, near plane 0.2 and far plane 100. The nearer surface is 2.9999 from the camera and the farther 3, and
the projection turns that into a difference in clip depth of
`n*f/((f-n)*z^2) * 1e-4` = 2.23e-6 of the 0-to-1 range. Against that:

| format | step at that depth | the two surfaces are |
|---|---|---|
| `D16_UNORM` | 1/65,535 = 1.53e-5 | 0.15 of one step apart: the same stored value, so the one drawn last wins |
| `D24_UNORM` | 1/16,777,215 = 5.96e-8 | 37 steps apart |
| `D32_FLOAT` | 2^-24 = 5.96e-8 at a clip depth of 0.94 | 37 steps apart |

`D32_FLOAT` and `D24_UNORM` are equal here, because a float32 between 0.5 and 1 has 24 bits of mantissa and
depth near the far plane is exactly where a 0-to-1 projection puts a distant surface. `D32_FLOAT` is never
worse anywhere in the range and is far better near 0, which is what a reversed-depth projection would use.

**Options:**
- **Ask for `D32_FLOAT`, fall back to `D16_UNORM`.** 37 steps of separation where the goal needs one. Costs
  twice the depth memory of a 16-bit target (14.7 MB instead of 7.4 MB at 2560 by 1440, once per target, not
  per frame), and the mesh-load bench measured no change. Of the two formats SDL guarantees one of,
  `D32_FLOAT` is the one Direct3D 12 and Metal both have outright, where `D24_UNORM` is the one Metal has
  historically not; and it is the format a reversed-depth projection would need later.
- **Ask for `D24_UNORM`, fall back to `D16_UNORM`.** The same 37 steps and half the memory, but it is the
  weaker half of SDL's "either but not necessarily both" pair, so more devices would take the fallback, and it
  gains nothing a float target does not.
- **Keep `D16_UNORM` and reverse the depth range** (near at 1, far at 0, cleared to 0, tested greater-or-
  equal). A 16-bit target reversed is still uniform, so it buys nothing: reversed depth pays off with a float
  target, not an integer one.
- **Keep `D16_UNORM` and push the near plane out.** The separation grows with the near plane, but it reaches
  one 16-bit step only near a near plane of 1.4 world units for this scene, which would clip anything a camera
  comes close to. It trades the goal's own flicker for a different one.

**Sources (opened in this session):**
- https://wiki.libsdl.org/SDL3/SDL_GPUTextureFormat - the five depth formats, the "universally supported" list
  and the "always check which of D24/D32" sentence quoted above.
- https://wiki.libsdl.org/SDL3/SDL_GPUTextureSupportsFormat - the query's signature and that it takes the
  texture type and the usage bitmask.
- https://wiki.libsdl.org/SDL3/SDL_CreateGPUTexture and https://wiki.libsdl.org/SDL3/CategoryGPU - checked for
  a per-backend depth statement; neither makes one (CategoryGPU names a depth format only for WebGPU).
- https://docs.vulkan.org/spec/latest/chapters/formats.html - the mandatory-format table quoted above.
- https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/format-support-for-direct3d-11-0-feature-level-hardware
  - `DXGI_FORMAT_D32_FLOAT` marked "Hardware support required".
- https://developer.apple.com/documentation/metal/mtlpixelformat/depth32float and
  .../depth24unorm_stencil8 - fetched and returned their titles only, so Metal's own guarantee is unread; the
  query and the fallback stand in for it.
- Measured here: the device probe above, and the two pictures the pixel test saves.

**Chosen:** ask the device for `D32_FLOAT` and fall back to `D16_UNORM`. It is the format SDL's own advice
points at, it is the one both backends whose documentation could be read require, it gives the goal 37 times
the separation it needs, and it leaves the door open to reversed depth without another format change.
Reversing it later means one constant in `SceneDepth` and no change to any caller, because every pipeline and
every target already take the format from one place.

**Notes for review.**
- `src/Mercator.Render/PublicAPI.Unshipped.txt` gained `FrameReport.SceneDepth`, because the visibility rule
  asks that an agent be able to see which format a run took without a window, and the frame report is where
  the backend and device already are.

**Follow-ups (not this goal's):** a reversed-depth projection (near at 1, far at 0) would turn the float
target's precision towards the camera instead of away from it, which a scene with both a planet's surface and
a ship close to the camera would want. Nothing in this goal reaches that, and it would re-record every
perspective pixel test.

## 2026-12-28 - T4: a mesh shaded by one sun and an ambient light

A pass is now given a light the way it is given a camera, and a material can say it is lit.

`SceneLight` is the direction towards the sun, the sun's colour and an ambient colour; `IRenderer.UseLight`
gives one to a pass for one frame, and the frame forgets it as it forgets the cameras. `MeshMaterial.Lit`
makes a solid material the light shades; it carries no texture, because the engine has no lit textured shader
(questions.md, A1), and because the factory is the only way to make one, a lit textured material cannot be
built in code at all. A lit material a def names with a texture is refused by the same check that already
refused a texture on the unlit solid shader, with the reason naming the fault.

New: `SceneLight`, `SceneLightConstants`, `PassLights`, `NormalRotation`, `MeshShading`,
`Shaders/MeshLit.vert.hlsl` and `Shaders/MeshLit.frag.hlsl` with their three compiled forms. Changed:
`MeshMaterial` (the lit factory and `IsLit`), `EngineShaders` (`engine:mesh-lit`), `PackMaterials` (a lit def
resolves to a lit material), `MeshInstance` (carries the instance's model-to-world rotation),
`MeshPipeline` (one variant per shader rather than two booleans, and the lit variant's extra attributes and
second fragment constant buffer), `SpriteQueue` (a lit opaque and a lit transparent pipeline),
`Renderer` and `FrameReport` (the light the scene drew with). `Renderer.Frames.cs` stood at the guard's
400-line limit, so `UploadMeshes` moved to `Renderer.Meshes.cs`, where the mesh work and `ReportMeshes`
already live.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 73.7s`, after a whole-change run of
`GREEN in 145.5s` over 29 of 41 test projects. New tests in `tests/Mercator.Render.Tests/LitMeshTests.cs`
(23, 253 ms), plus `LitMaterialDef_ResolvesToALitMaterialOfTheLitShader` in
`tests/Mercator.Cli.Rendering.Tests/PackMaterialTests.cs` and a lit case in
`tests/Mercator.Cli.Tests/PackMaterialTests.cs`:

- `DrawMesh_WithALitMaterial_ShadesTheSurfaceByHowSquarelyItFacesTheSun` - the three the task asks for, as
  cases: a white surface facing the sun comes out 255, one facing away 64 (the ambient alone), one at sixty
  degrees 192 (the ambient and half the sun), every pixel within one of those.
- `DrawMesh_WithALitMaterialOnATurnedInstance_ShadesByTheNormalTheTurnTakesItTo` - the same quad turned a
  quarter and a half turn under a sun at forty-five degrees. A rotation left out, or sent transposed, gives
  the dark result where this asks for the bright one.
- `DrawMesh_WithALitMaterialAndCornersFacingDifferentWays_ShadesEveryPixelByItsOwnNormal` - a quad whose left
  corners face the sun and whose right corners stand square to it is a gradient of more than 32 shades across
  the middle row, ordered bright to dark: the proof that the shading reads a normal per pixel.
- `DrawMesh_WithTheUnlitMaterials_DrawsExactlyThePixelsItDrewBefore` - the unlit solid and unlit textured
  materials, in a frame that was given a light, still draw their exact colours in every one of the 4,096
  pixels.
- `DrawMesh_WithATranslucentLitMaterial_BlendsAndLeavesTheDepthAlone` - a lit material at half opacity blends
  over the cleared picture, and a surface drawn behind it afterwards still reaches the picture. Seen red for
  its own reason: with the lit translucent draw sent down the depth-writing pipeline, all 4,096 pixels fail.
- `DrawMesh_WithALitMaterialAndNoLightGivenToThePass_NamesTheFault`, `UseLight_TwiceInOneFrame_...`,
  `UseLight_WithADirectionOfNoLength_...`, `UseLight_OnThePassThatDrawsNothing_...`,
  `UseLight_InAFrameOfItsOwn_IsForgottenWhenTheNextFrameBegins`.
- `FrameReport_OfASceneGivenALight_CarriesTheSunAndTheAmbient` and `..._OfASceneGivenNoLight_SaysThereWasNone`.
- `DrawMesh_WithALitMaterialFrameAfterFrame_AllocatesNothing` - 16 frames of giving a light and drawing a lit
  mesh allocate 0 bytes.
- `ShaderListing_HoldsTheLitMeshShaderWithItsTypedParameters` and `LitMaterial_IsLitAndCarriesNoTexture`.

**Looked at, not only tested.** The pictures the pixel tests save were opened:
`lit-mesh-across-a-gradient.png` is a smooth white-to-grey sweep across the picture, which is what a curved
surface turning away from the sun looks like, and `lit-mesh-facing-0.8660254--0.5.png` is the even mid-grey a
surface at sixty degrees takes. Through the CLI, `econ bench presentation --json --only
presentation:mesh-load` (Release) reports `"sceneLight":null` beside `"sceneDepth":"d32_float"` - correct for
a scene that draws no lit mesh - passes, and allocates 0 bytes.

**What the wider instance record costs.** The instance record grew from 80 to 116 bytes, because every
instance now carries the three rows of its model-to-world rotation beside its model-to-clip matrix. At the
10,000 instances of the mesh-load scenario that is 1.16 MB a frame instead of 800 KB. Three Release runs of
`econ bench presentation --only presentation:mesh-load` on this PC (AMD Ryzen 9 9950X3D, RTX 3090,
direct3d12, 2560x1440, 1,001 measured frames): medians 1,004,300, 1,014,000 and 1,001,300 ns against the
baseline's 986,700 (+1.5 to +2.8 %), 99th percentiles 1,242,500, 1,267,600 and 1,252,000 against 1,129,800
(+10 to +12 %), 0 bytes allocated, 0 hitches. The scenario passes: its budget is a median of 3 ms and a 99th
percentile of 6.9 ms, so the 99th percentile sits at a fifth of what it is allowed. The baseline is left as
it stands. The planet the goal is for is one instance, where this costs nothing; a layout that avoided the
widening would have to give `MeshInstance.Transform` two meanings depending on the material, which the
performance rule does not ask for without a measurement showing the need.

### Decision: what the light is, and where a frame gives it (T4, 2026-12-28)
**Question:** What does a lit mesh take as its light, and does a frame give it per pass per frame, per
material or per instance? And is the shading worked out per vertex or per pixel?

**The light itself.** One directional sun (a direction and a colour) and one ambient colour, which is what
the goal's *Done when* names and no more. The direction is given as "towards the sun", the vector the
shading dots the normal with, so a caller never has to guess a sign; it is of any length and the engine makes
it length 1. The two colours are `Rgba` like every other colour in the engine, so a mod writes them the way it
writes a material's colour; their alpha is unused, since a light has no transparency. The sun and the ambient
are clamped together to full light, so a lit surface never leaves the premultiplied range the engine blends
in (a channel over its own alpha would show as a bright fringe wherever a translucent lit surface met
another).

**Where the frame gives it. Options:**
- **Per pass per frame, in a constant buffer of its own.** One push a draw of 48 bytes that is the same for
  every mesh in the pass, and nothing per instance. Microsoft's Direct3D 10 FAQ, the one piece of vendor
  guidance opened here that states a rule, says "The best way is to organize constant buffers by frequency of
  update", "Constants that are updated at similar frequencies should be in the same buffer" and "The worst
  performance is realized by putting all constants for a particular shader into one constant buffer"; its own
  worked split names a `VSPerPassCB` updated once a pass beside a `VSPerMaterialCB`. That is exactly this
  split: the material's colour stays in buffer 0, where it already was and where it changes once a draw, and
  the light goes in buffer 1, which changes once a frame. Unity, the one engine whose documentation could be
  read on this, exposes a directional light the same way - `_WorldSpaceLightPos0` ("Directional lights:
  (world space direction, 0)") and `_LightColor0` ("Light color") are globals of the lighting pass, not
  fields of a material.
- **Per material.** The sun would be a field of `MaterialDef`, so a data mod would set it per material and
  every material in a scene would have to be patched together to move the sun. It also makes the time of day
  content rather than something a frame decides, which is the opposite of what a turning planet needs.
- **Per instance.** 48 more bytes on every instance record for a value that is the same across the whole
  pass, on a record this task already widens; the Direct3D guidance above is explicitly against re-pushing
  frame-constant data per draw.

**Per vertex or per pixel. Options:**
- **Per pixel**, with the world normal interpolated across the triangle and normalized in the fragment
  shader. One more interpolator and a normalize and a dot a pixel.
- **Per vertex**, the shading folded into the tint the vertex shader already passes. It needs no new fragment
  shader at all - the existing `Mesh.frag` would do - and no interpolator. But a colour interpolated from the
  corners is Gouraud shading, whose documented failure is exactly a curved surface: Wikipedia's article says
  it "has been largely obsolete in modern rendering" because programmable fragment shaders made per-pixel
  lighting practical, and the course notes read here describe the result as "dull, chalky" with Mach bands at
  the edges between faces. A planet is the curved surface this goal exists for.

**Sources (opened in this session):**
- https://learn.microsoft.com/en-us/windows/win32/dxtecharts/direct3d10-frequently-asked-questions - "What is
  the best way to organize my constant buffers?", quoted above, with the `VSPerPassCB` / `VSPerMaterialCB`
  split.
- https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/writing-shaders-birp/use-built-in-shader-methods-birp/sl-builtin-includes-lighting
  - `_WorldSpaceLightPos0` and `_LightColor0` as lighting-pass globals.
- https://docs.vulkan.org/samples/latest/samples/performance/constant_data/README.html - read for a rule on
  update frequency and makes none; its only size guidance is "Do keep constant data small, where 128 bytes is
  a good rule of thumb", which 48 bytes is inside.
- https://en.wikipedia.org/wiki/Phong_shading and https://en.wikipedia.org/wiki/Gouraud_shading, with the
  UBC CPSC 414 lecture notes and the Hobart and William Smith per-pixel demo - the artifacts of shading per
  vertex and why per-pixel is the default now.
- Measured here: the three mesh-load bench runs above, and the gradient picture, which is 64 shades where a
  per-vertex shading of the same quad would have been a flat one.

**Chosen:** one sun and one ambient, given to a pass once a frame in a constant buffer of its own, and the
shading worked out per pixel from the interpolated normal. Reversing the frequency would mean moving three
float4s between constant buffers and changing where `UseLight` writes, with no change to any caller; moving
to per-vertex shading would mean deleting one fragment shader and folding its three lines into the vertex
one, and re-recording nothing, since no golden picture is kept.

### Decision: how a lit mesh's normals reach world space (T4, 2026-12-28)
**Question:** The instance matrix the vertex shader already takes is model-to-clip, with the camera folded in
on the CPU (`Renderer.DrawMesh`). The shading needs the normal in world space, where the sun's direction is.
Where does the world normal come from?

**Options:**
- **Carry the instance's model-to-world rotation beside its matrix**, as three rows of three floats, and turn
  the normal by it in the vertex shader. 36 more bytes on every mesh instance, lit or not, which the bench
  numbers above price at +1.8 % of a median frame at 10,000 instances and nothing at the one instance the
  goal's planet is. Exact for a rotation and for a scale that is the same on every axis; a scale that differs
  per axis tilts the normal, which is what every renderer that sends this rather than the inverse transpose
  does, and the engine's own meshes are rigid.
- **Send the inverse transpose instead**, which is exact for any transform. It costs a 4x4 inversion per
  instance per frame on the CPU - work the frame cannot afford at ten thousand instances - for a case the
  repo does not reach.
- **Give the lit vertex shader the camera as a uniform and let the instance carry model-to-world**, which
  costs no extra bytes at all. Against it: `MeshInstance.Transform` would then mean model-to-clip for an
  unlit draw and model-to-world for a lit one, in one shared, sorted buffer - a field with two meanings in
  the middle of the hot path.
- **Turn the sun into each instance's model space on the CPU** and send that, 16 bytes instead of 36. It
  needs the instance's rotation inverted per instance per frame, and it makes the light something each
  instance carries, which the decision above argues against.

**Chosen:** carry the model-to-world rotation on the instance. It is the cheapest exact answer for the
transforms the engine actually draws, it keeps one meaning per field, and the measurement says the frame can
afford it with room over. Changing it later means a different attribute layout in one pipeline and one
shader.

**Notes for review.**
- `src/Mercator.Render/PublicAPI.Unshipped.txt` gained `SceneLight` with its members, `MeshMaterial.Lit` and
  `MeshMaterial.IsLit`, `EngineShaders.LitMesh`, `IRenderer.UseLight` with `Renderer.UseLight`, and
  `FrameReport.SceneLight`, because the task's own acceptance asks that the new light and material types be
  declared.
- `tests/Mercator.Render.Tests/MeshSceneTests.cs`, `ShaderListing_ResolvesEachTypedParameter` walks every
  shader the catalogue lists and asserts its exact set of inputs; the lit shader is a fourth entry with no
  texture input, so the expected list and the "every shader but the solid one has a texture" branch name it.
  Nothing the test asserted was loosened.
- `tests/Mercator.Render.Tests/MeshPipelineTests.cs`, `MeshUploadTests.cs` and `SpriteTests.cs` build a mesh
  pipeline, an instance record or a queue draw by hand; each gained the new argument at its default, which is
  the unlit solid draw they already made.
- `tests/Mercator.UI.Rendering.Tests/RendererWatchingWrites.cs` passes `UseLight` through to the renderer it
  wraps, as it already does for both `UseCamera` overloads.

**Follow-ups (not this goal's):** a lit textured material (A1) and per-cell records on an unlit material (A2)
are both one shader variant away if a game asks for them. A transform scaled differently on each axis tilts a
lit surface's normals; nothing in the repo draws one, and the fix is the inverse transpose, which costs the
frame an inversion per instance.

## 2026-12-28 - T5: a mesh carries a cell number and reads a colour, a height and a glow per cell

**What changed.** `CellRecord(Rgba Colour, float Height, float Glow)` and `CellRecords`, a set of one record a
cell, are public; `IRenderer.CreateCellRecords` makes one and carries it to the GPU in the frames' shared
upload allowance. `IRenderer.CreateMesh` gained a cell count, `Mesh.UpdateAsync` a cell number per vertex and
`IRenderer.DrawMesh` the record set to read them from. `MeshVertex` gained that number, so it is 36 bytes
rather than 32. The lit vertex shader reads `StructuredBuffer<CellRecord>` by the number the vertex carries,
moves the vertex along its own normal by the record's height, multiplies the record's colour into the tint and
passes its glow to the fragment shader, which adds it to the light after the sun and the ambient. `PassReport`
and `FrameReport` gained `CellsInRecordSets` and `CellRecordBytesUploaded`, both in the JSON.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 200.7s` (build 67.6s, fast tests 126.0s,
guard scan 7.0s). `tests/Mercator.Render.Tests/PerCellRecordTests.cs` is 21 tests, all passing, covering each
acceptance item: the two preparation checks, the colour, the height and the glow as pixels, the three draw
refusals, the frame report's two numbers, and 0 bytes allocated a frame.

Red first, each reverted afterwards, with the test that caught it:
- `result.Tint = v.Tint` without the record's colour: `DrawMesh_FromARecordSet_TakesEachCellsOwnColourAsItsSurfaceColour`.
- `float3 raised = v.Position` without the height: `RaisedOneUnitTowardsTheCamera`.
- `result.Glow = 0`: `HalfAGlow` and `AFullGlow`.
- the cell count check dropped: `UpdateAsync_WithACellNumberCountThatIsNotThePositions_NamesTheCount`.
- the cell number bound dropped: `UpdateAsync_WithACellNumberPastTheEndOfTheRecords_NamesTheNumber`.
- `ThrowIfTheRecordsCannotShadeTheMesh` dropped: all three refusal tests.
- the cells counted per draw rather than per set: the frame report test.
- the two byte counts swapped: the frame report test.
- the record checks dropped: the four `CreateCellRecords` cases.

**A bug found and fixed while reading the diff.** The engine sends its one identity cell record once, in the
first frame that draws anything. A frame the GPU never runs - one cancelled inside `EndFrame` or one SDL
refuses to submit - carries it nowhere, and the flag said it had been sent, so every later lit surface without
records of its own read an untouched buffer. `SpriteQueue.ForgetWhatACancelledFrameCarried` takes the flag
back at both cancellation points.
`DrawMesh_WithALitMaterialAfterAFrameTheGpuNeverRan_StillDrawsTheMaterialsOwnColour` fails on all 4,096 pixels
when the fix is reverted.

**Looked at, not only tested.** `lit-mesh-cell-colours.png`, which the colour test writes beside the tests'
output, was opened: one mesh, its left half flat red and its right half flat green, split exactly down the
middle - two cells of one record set, no second mesh and no second material. Through the CLI,
`econ bench presentation --json --only presentation:mesh-load` (Release) now reports `"cellsInRecordSets":0`
and `"cellRecordBytesUploaded":0` beside `"meshUploadedBytes":0`, in the frame object and in each of the four
passes, which is right for a scene that draws no lit mesh.

**What the wider vertex costs.** `MeshVertex` grew from 32 to 36 bytes. Three measured numbers from the same
Release bench on this PC (AMD Ryzen 9 9950X3D, RTX 3090, direct3d12, 2560x1440, 1,001 measured frames,
10,000 instances): median 993,600 ns against the baseline's 986,700 (+0.7 %), 99th percentile 1,148,600
against 1,129,800 (+1.7 %), maximum 1,286,100 against 1,280,700, 0 bytes allocated, 0 hitches. The scenario
passes: its budget is a median of 3 ms and a 99th percentile of 6.9 ms, so the 99th percentile sits at a sixth
of what it is allowed. The baseline is left as it stands. The goal's 400,002-cell planet is about 2.95 million
vertices, which is 11.8 MB more on the card, carried once and never again; that is the trade the approach
exists for.

### Decision: where a vertex's cell number travels (T5, 2026-12-28)
**Question:** The lit shader needs a cell number per vertex. Does it travel inside `MeshVertex`, in a vertex
stream of its own, or not per vertex at all?

**Options:**
- **Inside `MeshVertex`**, as a fourth field after the position, the normal and the texture coordinates. One
  more vertex attribute on the lit pipeline and nothing else: no third stream to create, stage, bind or
  dispose, and the existing chunked upload carries the four bytes with the rest. Every mesh pays them, lit or
  not: 32 bytes a vertex becomes 36, measured above at +0.7 % of a median frame at 10,000 instances and
  11.8 MB on the card for the goal's planet, uploaded once.
- **A vertex stream of its own**, bound at slot 2 only for meshes that carry cell numbers. No cost at all to
  an unlit mesh. Against it: a pipeline's vertex streams are fixed when it is created, so the lit pipeline
  would declare three streams and every lit mesh would have to bind something at slot 2, including the ones
  carrying no cell numbers - and a per-vertex stream shorter than the mesh is read past its end. It also adds
  a third buffer to `MeshVersion`, a third stream to its staging cursor and a third case to the upload chunk.
- **Not per vertex:** a cell number per instance, or per draw. It cannot work: the planet is one instance
  whose 400,002 cells differ, which is the whole point of the lookup.

**Sources:** measured here - the three bench runs quoted above against the recorded baseline, and the repo's
own sizes (`MeshVertex`, `RendererSettings.DefaultUploadBytesPerFrame`) against goal.md's 90 MB of vertices.

**Chosen:** inside `MeshVertex`. The measurement says the frame can afford it with room over, the bytes are
carried once to a buffer the goal exists to keep still, and the alternative buys an unlit mesh four bytes a
vertex at the price of a third stream through every part of the upload path. Changing it later means a third
`MeshBuffer` on a mesh version, a third branch in its staging and one more vertex buffer description on the
lit pipeline; no caller and no shader logic would change.

### Decision: what a record holds and how it is packed (T5, 2026-12-28)
**Question:** T1 fixed that the records travel in a graphics storage buffer the vertex shader indexes. What
are the record's own fields, and how are they laid out?

**Options:**
- **The colour's four bytes in one word, then the height and the glow as floats: 12 bytes.** Three four-byte
  fields, which std430 - the layout SDL requires of a storage buffer - packs with alignment 4 and no padding
  at all, so the C# array goes up as it stands. The shader unpacks the colour with three shifts and a divide.
  400,002 cells is 4.8 MB.
- **A `float4` colour beside the two floats: 24 bytes.** No unpacking in the shader. Against it: std430 gives
  a struct the alignment of its widest member, so a `float4` member makes the record 16-byte aligned and the
  array 32 bytes a cell - 12.8 MB for the planet, 2.7 times the bytes, on the one thing the goal streams
  every frame.
- **A `uint4` of packed fields: 16 bytes,** the size T1 priced. It is what the first two options are between:
  a wasted fourth word, and the same unpacking.

**The colour's own meaning.** It multiplies into the surface colour exactly as an instance's tint already
does (`MeshLit.frag`: `tint * Colour`), so a white material and a white tint show the cell's colour as it is,
a material colour still shades the whole surface, and a cell with an alpha behaves like a tint with one. The
alternative, replacing the material's colour, would have given `MeshMaterial.Colour` two meanings depending
on whether a record set was given.

**The glow's own meaning.** It is added to the light the surface is shaded by, inside the same clamp as the
sun and the ambient, so a cell lights itself with its own colour: a glow of 1 shows the cell's colour in full
whichever way it faces, which is what a lit city on a planet's night side is, and a surface can never leave
the premultiplied range the engine blends in.

**Sources (opened in this session):**
- https://wiki.libsdl.org/SDL3/SDL_GPUBufferUsageFlags - "If you use a STORAGE flag, the data in the buffer
  must respect std430 layout conventions", which is the rule the sizes above follow.
- T1's decision record in this file, for the binding and the register convention the shader uses.
- Measured here: the colour, height and glow pixel tests, each red first with its own field disabled, and the
  frame report test, which reads 24 bytes carried for two records - 12 a cell exactly.

**Chosen:** 12 bytes, the colour packed. It is the smallest record with no padding and no repacking on the way
to the GPU, on the one buffer the goal replaces again and again. Changing it later means the C# struct, the
HLSL struct and its unpacking, and the two byte counts in the tests; no public type and no caller would change,
because `CellRecord` itself holds an `Rgba` and two floats whatever the GPU form is.

**Notes for review.**
- `src/Mercator.Render/PublicAPI.Unshipped.txt` gained `CellRecord` and `CellRecords` with their members,
  `IRenderer.CreateCellRecords`, the cell count on `CreateMesh`, the cell numbers on `Mesh.UpdateAsync`, the
  record set on `DrawMesh`, `Mesh.HighestCell` and the two report numbers, because the task's own acceptance
  asks that the record set and the mesh overload be declared. The five lines the old `CreateMesh`,
  `UpdateAsync` and `DrawMesh` signatures held were replaced by the same members with their new parameters.
- `tests/Mercator.Render.Tests/MeshSceneTests.cs`, `MeshUploadTests.cs`, `MeshHandoffTests.cs` and
  `ManyThreadHandoffTests.cs` each state how many bytes a mesh carries to the GPU. A vertex is 36 bytes rather
  than 32, so those numbers changed (108 to 120, 128 to 144, `count * 32` to `count * 36`, and the two handoff
  files now name `BytesPerVertex` instead of spelling 32 inside a division). Nothing any of them asserted was
  loosened; each still fails if the alternation or the allowance changes.
- `tests/Mercator.Render.Tests/MeshPipelineTests.cs` and `MeshUploadTests.cs` build a `MeshVertex` or call
  `MeshGeometry.Prepare` by hand; each gained the new argument at the value a mesh with no cells has.
- `tests/Mercator.UI.Rendering.Tests/RendererWatchingWrites.cs` passes the two new members and the two new
  parameters through to the renderer it wraps, as it already does for the rest of the interface.
- `TextureUploads.AfterMeshChunk` is now `AfterBufferChunk`: the hook fires for a set of cell records as well
  as for a mesh, so its old name would have been wrong. Three test files follow the rename.

**Follow-ups (not this goal's):** `CellRecords` holds one GPU buffer and is filled when it is created; T6's
replacement needs a second so no frame can draw half of one. A mesh created with a cell count must be given a
cell number for every vertex, which is what the planet does; a mesh that wanted cell numbers on some vertices
only would need a number meaning "no record", and nothing in the repo asks for one.

## 2026-12-28 - T6: the records are replaced and blended without the mesh moving

**What the task built.** `CellRecords.Replace` swaps every record of a set for new ones while the mesh stays
where it is on the GPU, and a lit draw can read two sets at once and stand between them
(`IRenderer.DrawMesh(..., cells, blendedWith, blend)`). A set now holds three GPU buffers in rotation rather
than one: the draws read one while a replacement is written into another, so no frame can see half a
replacement. `CellRecords` packs into one array it owns and arms one upload object again, so a replacement
allocates nothing. The lit vertex shader reads two storage buffers by the same cell number and interpolates
the colour, the height and the glow between them by a fraction pushed as a vertex uniform.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 178.4s` (build 66.1s, fast tests 105.8s,
guard scan 6.5s). The whole render project including its slow tier: `Failed: 0, Passed: 432`. The tests that
carry the task's five acceptance items:

- `Replace_WithOtherRecords_RedrawsTheSurfaceAndCarriesNoMeshBytes`: the two halves come back blue and
  yellow where they were red and green, 0 pixels otherwise, while the frames that carried the replacement
  reported 24 record bytes and 0 mesh bytes.
- `Replace_WithMoreRecordsThanOneFrameCarries_SpreadsThemOverFramesInsideTheAllowance`: 1,366 cells
  (16,392 bytes) against the 16,384-byte allowance, carried over more than one frame with no frame over the
  allowance.
- `Replace_WhileItIsStillBeingCarried_DrawsOnlyTheRecordsTheSetAlreadyHeld`: every frame of that spread
  replacement reads the old colour on all 4,096 pixels, and the frame after it the new one on all 4,096.
- `DrawMesh_BlendedBetweenTwoRecordSets_ShadesEachCellBetweenItsTwoRecords` at 0, a half and 1, and
  `DrawMesh_BlendedBySuchAFraction_NamesTheFault` for a fraction that is not a number, one without end, one
  over 1 and one below 0.
- `Replace_FrameAfterFrame_AllocatesNothing`: 0 bytes over 32 frames; 19 of the 32 started a replacement on
  this PC (the test requires at least 8, since a machine that starves the upload thread carries fewer).

Two tests were run against a broken engine to show they are not passing by luck. With the buffers in rotation
cut to one, `Replace_WhileItIsStillBeingCarried` fails on `mixed` - a frame drew part of the replacement. With
the blend fraction forced to 0 in `MeshPipeline.Draw`, the half-way and the far-end blend cases fail and only
the near-end one passes.

**Looked at, not only tested.** The pictures the tests write beside their output were opened:
`lit-mesh-replaced-cell-colours.png` is the one mesh flat blue on the left and flat yellow on the right, the
colours that replaced red and green; `lit-mesh-blended-0.png` is red beside green, `lit-mesh-blended-1.png`
the same two swapped, and `lit-mesh-blended-0.5.png` one flat olive over both halves, which is what each
cell's two records meet at. Through the CLI, `econ bench presentation --json --only presentation:mesh-load`
(Release, this PC) passes: median 996,000 ns against the baseline's 986,700 (+0.9 %), 99th percentile
1,144,000 against 1,129,800 (+1.3 %), maximum 1,480,100, 0 bytes allocated, 0 hitches, against a budget of a
3 ms median and a 6.9 ms 99th percentile. Its scene draws no lit mesh, so the report's `cellsInRecordSets` and
`cellRecordBytesUploaded` are 0 beside `meshUploadedBytes` of 0, which is right; T8's planet is what measures
the records under load. The baseline is left as it stands.

**What the rotation costs.** A set of records holds three GPU buffers instead of one. The goal's 400,002-cell
planet is 4.8 MB of records, so 14.4 MB on the card rather than 4.8, carried once at creation and never
resent; the replacements themselves carry 4.8 MB each, which is what the goal exists to stream.

### Decision: how a replacement avoids a frame drawing half of it (T6, 2026-12-28)
**Question:** A replacement is carried over as many frames as the shared upload allowance needs. What keeps a
frame in the middle of that from drawing a buffer that is part old records and part new?

**Options:**
- **One buffer and SDL's cycle flag.** SDL's own answer to writing a resource a pending command buffer is
  using. Against it, and decisively: "Cycling will never undefine already bound data. When cycling, all data
  in the resource is considered to be undefined for subsequent commands until that data is written again."
  A replacement spread over several frames would leave every chunk it has not written yet undefined, which is
  exactly the half-drawn frame this criterion forbids. The page also gives no bound on how many internal
  copies a cycling buffer may hold.
- **Two buffers.** Draws read one, the replacement is written into the other, and they swap when it arrives.
  Not enough. A replacement arrives as the frame that carried its last bytes retires, and the frames
  submitted after that one are still in flight reading the buffer the arrival displaces; the next replacement
  would write exactly that buffer while they read it. SDL: "overwriting a section of data that has already
  been referenced will produce unexpected results."
- **Three buffers in rotation.** The buffer next in line was displaced one arrival earlier, and every frame
  that read it was submitted before the frame whose retirement brought this arrival, so all of them have
  retired - the renderer retires frames in submission order through their fences
  (`Renderer.Frames.Retire`, which is where `CellRecords.Arrived` is reached). It costs one more buffer's
  worth of GPU memory and no tracking at all.

**Sources (opened in this session):**
- https://wiki.libsdl.org/SDL3/CategoryGPU, "A Note On Cycling": "When a resource is used in a pending or
  active command buffer, it is considered to be 'bound'"; "You must also take care not to overwrite a section
  of data that has been referenced in a command without cycling first"; "Cycling will never undefine already
  bound data. When cycling, all data in the resource is considered to be undefined for subsequent commands
  until that data is written again."
- https://wiki.libsdl.org/SDL3/SDL_UploadToGPUBuffer: `cycle` is "if true, cycles the buffer if it is already
  bound, otherwise overwrites the data."
- Measured here: with the rotation cut to one buffer,
  `Replace_WhileItIsStillBeingCarried_DrawsOnlyTheRecordsTheSetAlreadyHeld` fails with pixels of both the old
  and the new records in one frame; with three it passes over every frame of the spread replacement.

**Chosen:** three buffers in rotation. It is the only one of the three that keeps a complete set drawable
through a replacement that takes several frames, and it rests on an ordering the renderer already guarantees
rather than on new bookkeeping. Changing it later means the rotation's length and the argument above; no
caller, no shader and no upload code would change.

### Decision: how a blend between two record sets reaches the picture (T6, 2026-12-28)
**Question:** A lit surface stands between two sets of records by a fraction. Where is that interpolation
done?

**Options:**
- **Two storage buffers and a fraction in a vertex uniform.** The lit vertex shader reads both sets by the
  same cell number and interpolates the colour, the height and the glow. One shader serves both cases: a
  draw that is not blending is bound one set as both sides with a fraction of 0, which `lerp` leaves
  untouched. It costs a second storage-buffer read per vertex and one 16-byte uniform push per batch.
- **A second lit shader without the blend,** chosen per draw. It saves the second read where nothing is
  blending, at the price of a second compiled variant on every backend, a second pipeline pair (opaque and
  transparent) and a second set of pixel tests - for a scene whose whole point is that it blends.
- **Interpolating on the CPU into a third set.** It needs no shader change at all, and it is the opposite of
  the goal: a fraction that changes every frame would repack and resend 400,002 records a frame, which is the
  resending the goal exists to avoid.

**Sources (opened in this session):** the repo's own lit pipeline and shader (`MeshPipeline`,
`MeshLit.vert.hlsl`), which already bind one storage buffer in the vertex stage's `t` registers of space0 and
push the pass's light as a fragment uniform; and measured here, `econ bench presentation --only
presentation:mesh-load` at 10,000 instances with the second read and the push in place: median 996,000 ns
against the baseline's 986,700 (+0.9 %), inside the noise of the +0.7 % T5 measured for the wider vertex, and
far under the 3 ms the scenario allows.

**Chosen:** two storage buffers and the fraction in a vertex uniform. One shader, one pipeline pair, and a
cost the frame measurably carries.

**Routine choices** (one option fitted and the rest of the repo already does it that way):
- The blend is two optional parameters on `DrawMesh` (`blendedWith`, `blend`) rather than a new public type
  holding a pair of sets: a draw from one set alone, which is every call site today, stays exactly as it was.
- `Replace` is synchronous, where `Mesh.UpdateAsync` is not: preparing a mesh makes GPU buffers off the
  renderer thread, while replacing records only packs them into an array that already exists.
- A replacement must hold a record for each of the set's cells. A shorter one would leave the cells past it
  reading what the buffer held before, and the GPU buffers are made once at the set's size.

**Notes for review.**
- `src/Mercator.Render/PublicAPI.Unshipped.txt` gained `CellRecords.Replace`, `CellRecords.IsReplacing` and
  the two new parameters on `IRenderer.DrawMesh` and `Renderer.DrawMesh`, because the task's own acceptance
  asks that a set be replaceable and that a draw blend two of them.
- `tests/Mercator.Render.Tests/WindowTargetTests.cs` said a three-vertex mesh carries 96 bytes to the GPU.
  T5 widened a vertex from 32 bytes to 36 and updated the four test files the fast tier runs, but this
  fixture is `[Category("Slow")]`, so the fast check never ran it and the number stayed stale. It is now
  `3 * BytesPerVertex` with that constant at 36, as `MeshHandoffTests` and `ManyThreadHandoffTests` already
  do. Nothing it asserted was loosened. Committed on its own as `fix: count a mesh vertex's 36 bytes in the
  window scene test`.
- `tests/Mercator.UI.Rendering.Tests/RendererWatchingWrites.cs` passes the two new parameters through to the
  renderer it wraps, as it already does for the rest of the interface.

**Follow-ups (not this goal's):** a set whose cell count has to change needs a new set and a new mesh cell
count; nothing in the repo asks for one. `Replace` refuses a second replacement while the first is on its
way, so a caller that wants to replace every frame at a size larger than one frame's allowance has to pace
itself by `IsReplacing`; the goal's own scene (T8) replaces a set that fits.

## 2026-12-28, T7: Reach lit planets from a mod with code and a mod with data alone

Three paths a mod takes to a lit surface are now proven, and no engine source changed for any of them.

**A mod with code.** `testmods/TestMod.Presentation/WidgetTower.cs` is the stand-in presentation mod drawing
a lit mesh of its own: four walls cut from one generated mesh on a square footprint turned a half-quarter,
each wall carrying its own cell number, a perspective camera, a sun and an ambient light, a lit material and
a set of per-cell records it can replace. It reaches nothing but the engine's public render API, exactly as
`WidgetShopfront` reaches nothing but the public art API. `tests/TestMod.Presentation.Tests/WidgetTowerTests.cs`
reads back what the GPU drew:

- `Paint_WithTheSunToOneSide_LightsTheWallFacingItAndLeavesTheOtherTheAmbientAlone`: the wall the sun
  reaches comes back at 244 of 255 (the ambient's 64/255 plus the cosine of a half-quarter turn) and the
  wall it is behind at the ambient's 64, within 2 a channel.
- `Paint_WithAColourPerWall_DrawsEachWallInItsOwnCellsColour`: with each cell lighting itself in full, the
  two walls come back as exactly their own records' colours, 0 pixels of either block anything else.
- `Recolour_AfterTheWallsHaveBeenDrawnInOtherColours_DrawsTheNewOnesWithoutResendingTheMesh`: the picture
  changes to the new records and the frame that drew it carried 0 mesh bytes.
- `Paint_OfTheTower_ReportsTheCellsItsRecordsHoldAndTheLightItWasGiven` and
  `Paint_FrameAfterFrame_AllocatesNothing`: 4 cells, the light it was given, one instance; 0 bytes over 32
  painted frames after warm-up.

Two of these were run against a broken mod to show they are not passing by luck: with every vertex numbered
as cell 0, the colour-per-wall case fails on the left wall; with every wall given the same normal, the
day-and-night case fails on the wall the sun reaches.

**A mod with data.** `tests/Mercator.Cli.Rendering.Tests/PackMaterialTests.cs` gained
`LitMaterial_PatchedByAModPack_DrawsTheColourTheModPatchedIn`: a pack ships a material naming the lit shader,
a mod pack patches its colour, and the same scene is drawn twice. The surface is turned away from the sun, so
what reaches the picture is the material's colour under the ambient alone (a draw that had resolved an unlit
material would show the colour in full): 56, 24, 8 for the pack's own colour and 8, 24, 56 for the mod's,
within 1 a channel. Run with the mod's patch set to the pack's own colour, the patched case fails at channel
0 (expected 8, got 56), so the second picture really comes from the mod's data.

**The kit.** `tests/Mercator.Quality.Tests/ModOutsideTheRepositoryTests.cs` now writes a lit scene into the
presentation-tier mod it builds outside the checkout from the packed feed alone: a perspective camera, a
scene light, a lit material, a mesh with cell numbers, two record sets blended by a fraction, and a
replacement. `ModOfThePresentationTier_CompilesAgainstTheLitSceneApi` asserts the built assembly names
`Mercator.Render`. Run with that source replaced by a class using nothing of the engine, the mod's metadata
names only `Mercator.Mods`, `Mercator.Core`, `Mercator.UI` and `Mercator.Sim`, so the assertion is about the
new code rather than something the kit already pulled in. Nothing in `Mercator.ModSdk` had to change: it
references `Mercator.Mods`, which references `Mercator.UI`, which references `Mercator.Render`, and the
compile assets flow the whole way.

**Looked at, not only tested.** The two pictures the mod's tests write beside their output were opened.
`mod-lit-tower-day-and-night.png` is one near-white wall on the left and one near-black wall on the right,
with the painted background at both edges where the tower does not stand; `mod-lit-tower-cell-colours.png`
is the same two walls in the blue and the orange their cells hold. Through the CLI, `econ content def --id`
over a hand-written pack and a mod pack patching it reports `no def type 'engine:material' is registered`:
`econ content` loads simulation modules only, and the material def type lives in the render assembly, which
is the pre-existing limitation `work/m4-sample/questions.md`, A2 records. The data path is therefore looked
at through the drawn pixels above rather than through that verb.

**Routine choices** (one option fitted and the rest of the repo already does it that way):
- A four-walled tower over a faceted globe for the mod's lit mesh: the two walls the camera sees are clean
  rectangles in the picture, which is what lets the pixel assertions be exact rather than sampled.
- The data-mod case extends `PackMaterialTests` rather than starting a file beside it: that fixture is
  already where a pack's material and a mod pack's patch of it are drawn and read back.
- `Paint` takes the light, where the camera and the material are the mod's own: the light is what a game
  decides and changes, and it is what the two pixel cases vary.
- The lit scene goes into the presentation mod `ModOutsideTheRepositoryTests` already builds rather than a
  project of its own: the gate pays for one more source file instead of another restore and build.

**Notes for review.**
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` gained `WidgetTower` and its members, because the
  task's own acceptance asks that the test mod draw a lit mesh with its own per-cell records and that the
  mod projects of this repo declare what they own.
- `src/Mercator.Render/PublicAPI.Unshipped.txt` is listed as changed; that change is T6's and its reason is
  in T6's entry.

**Follow-ups (not this goal's):** no pack committed in this repo ships a material naming the lit shader; the
lit data path is covered by packs the tests write. A shipped sample pack with a lit material would also give
`econ`'s own scenes something lit to draw, once a verb exists that registers the render assembly's def types.

## 2026-12-28, T8: Measure the 400,002-cell planet scene and open its picture

The goal's own scene now exists and holds its budget with room over. `src/Mercator.Cli/HexPlanet.cs` cuts a
hex planet of unit radius - the dual of an icosahedron subdivided 200 times a side, which is 10 x 200² + 2 =
400,002 cells, hexagons everywhere but the twelve pentagons at the icosahedron's corners. Each cell is its own
fan of triangles carrying its own cell number and its own direction as the normal, so a cell shades as one
facet and rises as one cap: 2,400,000 vertices and 1,599,996 triangles, 86 MB of vertices and 19 MB of
indices, carried to the GPU once. `src/Mercator.Cli/PlanetLoad.cs` turns it at 2560x1440 under one sun and an
ambient light, with a full set of 400,002 records armed again the instant the last one lands.

**The measurement.** This PC (AMD Ryzen 9 9950X3D, NVIDIA GeForce RTX 3090, direct3d12), Release, 2560x1440,
1,001 measured frames after 60 of warm-up, `econ bench presentation --only presentation:planet-load`:

| | measured | the goal's limit |
|---|---|---|
| median | 0.380 ms | 3 ms |
| 99th percentile | 2.94 ms | 6.9 ms |
| slowest frame | 3.75 ms | 13.9 ms |
| bytes a frame | 0 | 0 |
| hitches | 0 | - |

Those are the baseline's figures, the median of five recorded runs whose own medians were 382.0, 380.1, 380.3,
380.8 and 379.9 microseconds. Four judged runs afterwards, on a PC that was not quiet, read medians of 438.8,
438.8, 385.5 and 405.0 microseconds, 99th percentiles of 2.29 to 4.63 ms and slowest frames of 3.00 to 5.17
ms: every limit held in all of them, with the slowest frame of the worst run still under two fifths of its
limit. The scene is also measured by the acceptance, as `presentation-acceptance:planet-load`, over that
suite's 10,240-frame window and beside the heaviest world: median 0.390 ms, 99th percentile 3.02 ms, slowest
frame 7.97 ms, 0 hitches, 0 bytes - inside the epic's frame as well as the goal's own.

**Zero bytes a frame.** `PlanetLoadTests.TurningThePlanetAndReplacingItsRecordsAllocatesNothing` runs 25 frames
of the same scene at 642 cells after warm-up and holds the frame thread, the upload thread and the frame count
to zero new bytes; the measured scene reports 0 bytes over its own 1,001 frames, which is the figure above.
The small planet is what keeps it in the fast tier, exactly as `MeshLoadTests` does for the mesh field.

**What the picture shows.** `econ bench presentation --only presentation:planet-load --pictures <folder>`
wrote `presentation-planet-load.png` and it was opened in this session. A lit sphere filling about seven
eighths of the frame's height on a near-black background: a day side on the left where the sun stands, falling
through a terminator across the middle into a night side on the right that is lit by the ambient alone and
holds its colours without going black. Green land and blue sea, and the land stands above the sea - every
coastline is a cut step rather than a line, and a small round sea near the right limb sits visibly below the
land around it. The relief is the records' height, so the picture is the per-cell records being read.

**The geometry, proved.** `HexPlanetTests` (fast, at 4 subdivisions) holds the surface to what a hex planet is:
the cell count is 10f² + 2; exactly twelve cells have five corners and the rest six; every vertex is on the
unit sphere; every vertex's normal is its own cell's direction; every triangle winds outwards; no triangle
spans two cells; the triangle areas add up to the sphere's surface within 5 %. The first run of the winding
test caught the ring walk going the wrong way round - all 636 triangles faced inwards - which is the bug that
test exists for. `PlanetLoadTestsFullSize` (slow) builds the measured planet and reads back 400,002 cells,
1,599,996 triangles, one instance drawn, none skipped or pending, 0 mesh bytes in a measured frame, and the
2560x1440 target. `PlanetLoadTests.Frame_OfThePlanet_HoldsALitSideAndADarkSide` reads the drawn pixels and
holds the bright tenth above three times the dark tenth with the dark tenth still above the background.

### Decision: how many frames the planet scene lets the GPU have pending (T8, 2026-12-28)
**Options:** The scene's frames in flight set how often a whole set of 400,002 records can reach the card,
because the engine lets one replacement be on its way at a time and a replacement arrives as the frame
carrying it retires. Measured here on the committed scene, 1,001 frames each: **one** frame pending - median
0.68 ms, 99th 2.96 ms, slowest 3.71 ms, 355 full replacements, a whole set every 2.0 ms; **two**, the engine's
own default and what a game ships with - median 0.38 ms, 99th 2.94 ms, slowest 3.75 ms, 215 replacements, a
whole set every 1.9 ms; **three**, the most the engine allows and what the mesh scenes use - median 0.38 ms,
99th 1.92 ms, slowest 2.42 ms, 156 replacements, a whole set every 2.6 ms.
**Sources:** the three runs above, through the Release `econ.exe` launcher on this PC; and the engine's own
rule that one replacement travels at a time, recorded with its evidence in questions.md A3 (T6).
**Chosen:** two, `RendererSettings.DefaultFramesInFlight`. It is the arrangement a game runs under, it carries
a whole set of records sooner than either of the others, and its frame costs the same as the most overlapped
arrangement. Three has the steadiest tail but streams a third less; one streams nearly as much but pays 79 %
more a frame for it. The scene's baseline is stored under the frames in flight for this reason, so a run at
another arrangement is never read against this one.

**Routine choices** (one option fitted and the rest of the repo already does it that way):
- A cell is cut as a fan from its first corner rather than from a middle vertex of its own: the surface is
  identical, because every vertex of a cell carries the same record and so the same height, and it saves a
  seventh of the vertices and a third of the triangles.
- The lattice points of the subdivided icosahedron are numbered by corner, then by edge, then by face
  interior, and a point two faces share is written by whichever reaches it first: a shared point is then one
  point at one position, not two a rounding apart, which is what would leave seams along the twenty faces.
- The ring of triangles around a cell is walked rather than sorted, through the corner each triangle is
  entered by: it is O(1) a cell with no dictionary of 2.4 million edges, and it gives the fan its winding.
- The land is laid out by six sinusoids of the cell's own direction, once, at setup; a frame multiplies each
  land cell's height by one swell value, so every replacement is a set the card has not held before at the
  cost of one multiply a cell. Nothing about the pattern is the game's: it is a shape to measure and look at.
- The scene's picture, `Produced` line and last-frame JSON follow `MeshLoad`'s, so the planet reads like the
  mesh scenes beside it in a report.

**A bug this goal had left behind.** `econ bench presentation --only presentation:mesh-upload` threw at the end
of every pass with "Mesh uploads did not finish drawing during the pass", and so did
`presentation-acceptance:mesh-upload`. `UploadRun` held its own copy of a mesh vertex's size, 32 bytes, and T5
widened a vertex to 36 when it took a cell number: the expected byte count was never reached, so the scene
never counted itself finished. The number now has one home, `Mesh.BytesPerVertex`, which `UploadRun` and the
three test files that each held their own 36 all read; the scene is green again (median 0.97 ms, 538,152 bytes
carried, peak 63,312 of its 65,536 allowance). Its slow test, `UploadDrawsEveryNewMeshAndReplacesTheVisibleField`,
asserted the old 501,024 bytes and now asserts 538,152, which is the same assertion about the same upload at
the vertex's real size. The fast check never ran either, because both are `[Category("Slow")]` - the same gap
T6 found in `WindowTargetTests`.

**Why the baseline and the listing.** `benchmarks/baselines.jsonl` gained `presentation:planet-load` because a
drawn scene with no baseline on this machine reports a missed limit on every run, and the goal asks for the
scene's numbers to be held to something; it was recorded from five runs through the Release launcher, under
the backend, frame size and frames in flight, as `presentation:frame-load` already is.
`benchmarks/speed-scenes.md` names the scene, its budget, the command that measures it on its own and why its
baseline carries a shape, in the section that says which scenes `econ bench speed-scenes` leaves to the
acceptance - the planet is one of those, so a row in that command's table would have been wrong.

**Notes for review.**
- `src/Mercator.Render/PublicAPI.Unshipped.txt` gained `Mesh.BytesPerVertex` and `CellRecords.BytesPerCell`,
  because the two numbers a caller budgets an upload by each had several copies and one of them went stale and
  broke a scene; the planet scene, which sizes its frame's allowance to hold a whole set of records, reads the
  second. The rest of the file's change is T6's and its reason is in T6's entry.
- `tests/Mercator.Render.Tests/PerCellRecordTests.cs` reads `CellRecords.BytesPerCell` where it held its own
  12: it is the test that already compares that number against the bytes a replacement really carried, so it
  is now the one guarding the published constant.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` is listed as changed; that change is T7's.
- `tests/Mercator.Cli.Rendering.Tests/MeshLoadTestsFullSize.cs` asserts 538,152 bytes where it asserted
  501,024: the upload really carries 36 bytes a vertex, not 32. Nothing it asserted was loosened.
- `tests/Mercator.Cli.Tests/CommittedBaselinesTests.cs` is untouched: the planet's baseline carries a shape, so
  the count of shapeless entries did not move.

**Follow-ups (not this goal's):** `presentation-acceptance:planet-load` has no baseline on this PC yet. One
acceptance pass is ten minutes and a baseline is five of them, and this PC was not quiet while T8 ran, so
recording one here would have stored a loaded machine's numbers; the row reports its baseline as missing until
the owner records it in a quiet window, as he does for the runner baselines. Twelve of the seventeen acceptance
rows already miss a limit on this PC under that same load - `presentation-acceptance:frame-load` alone
allocated 431 MB over its window - which is worth a look of its own and is older than this goal.

## 2026-12-28: T9 added - the planet picture has holes in it

Found by the session the owner runs over both repos, looking at T8's picture (`presentation-planet-load.png`) enlarged
eight times: the land is sprinkled with dark dots, single pixels and short runs, and the flat sea has none. Each cell is a
cap raised on its own, so where two neighbours stand at different heights there is a slit between them, and the night side
or the background shows through. The goal asks for a picture that looks like a lit planet, so this is its own work and not a
follow-up.

A cheap way worth trying first: the caps' corners already hold each cell's number and normal, so triangles that index the
corners of two neighbours (and of the three cells at a corner) follow both heights with no new vertices and no shader
change. T8 left most of the frame budget unused. Measure it, and choose otherwise if something else is better.

## 2026-12-28: T9 - the caps are stitched into a closed surface, and the holes are gone

**What changed.** A cell's cap no longer stands on its own. `HexPlanet` now cuts, after every cell's fan, a
wall of two triangles along each side two cells share and a triangle at each corner three cells meet, out of
the corners the caps already hold there. No new vertex, no new attribute, no shader change and no engine
change: the stitching is indices into vertices that already carry a cell number, so each of a wall's four
corners follows its own cell's height and the wall closes whatever the two heights are. `HexPlanet.Cells.cs`
holds that half of the class (the ring, the cap and the stitching); `HexPlanet.cs` keeps the icosahedron and
its lattice. The split was forced by the 400-line file limit the guard scan holds, not by a design change.

The surface is now 120 f² - 4 triangles where it was 40 f² - 4: 4,799,996 for the measured planet against
1,599,996, over the same 1,200,000 vertices.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 99.6s (build 4.0s, fast tests 86.3s, guard
scan 9.2s; the two notes for review are T6's and T7's, named in their entries, and this task added none).

- `HexPlanetTests.Edges_OfTheSurface_AreTraversedOnceEachWay` is the test the stitching exists for: every side
  of every triangle is walked once one way and once the other, which is a closed, consistently wound surface
  and stays closed however far each cell is raised. It caught the corner triangles wound the wrong way on the
  first run - all 960 of their sides doubled a wall's open side instead of answering it.
- `HexPlanetTests.Triangles_OfTheCaps_AllWindOutwards` and `Triangles_OfTheCaps_EachBelongToOneCell` now read
  the caps alone (`HexPlanet.CapIndices`). Both were written about a surface that was caps and nothing else;
  the stitching is where a triangle spans two cells on purpose, and a wall stands along the surface rather
  than across it, so neither statement was true of it. Nothing was loosened: the caps are held to exactly
  what they were held to before, and the stitching is held to the closed-surface test above.
- `PlanetSeamTests.Frame_OfCellsAtDifferentHeights_ShowsNothingBehindThePlanet` is the drawn test, at 642
  cells, at rest and halfway through a blend. One in two cells is raised, so most neighbours stand apart; the
  far hemisphere's cells carry a colour the near side never has; the background is a third colour. It counts
  pixels showing the far side's colour anywhere in the picture (the cells carrying it all face away far enough
  to be hidden, so one reaching the picture is one seen through the surface) and background pixels the planet
  closes around (a pocket of background inside the outline is a slit seen into). Neither count assumes where
  the planet was drawn or how ragged raised cells leave its outline. With the stitching collapsed to nothing,
  the same test reads 20,644 far-side pixels and 7,903 enclosed background pixels at rest, and 25,499 and
  11,117 halfway through the blend; with it, zero of each in both.
- `PlanetLoadTestsFullSize` asserts 4,799,996 triangles where it asserted 1,599,996: the same assertion about
  the same surface at the size this task gives it.

**The measured planet.** Five runs of the Release `econ.exe`, `econ bench presentation --only
presentation:planet-load`, on processors 16-31 on this PC while it was not quiet:

| | this scene | the goal's limit | before the stitching |
|---|---|---|---|
| median | 1.062 ms | 3 ms | 0.380 ms |
| 99th percentile | 1.938 ms | 6.9 ms | 2.939 ms |
| slowest frame | 2.012 ms | 13.9 ms | 3.747 ms |
| bytes a frame | 0 | 0 | 0 |
| hitches | 0 | - | 0 |

Those are the medians of five runs whose own medians were 1069.5, 1077.2, 1058.0, 1060.9 and 1061.8
microseconds; their 99th percentiles ran 1.911 to 2.722 ms and their slowest frames 1.945 to 6.395 ms. Every
limit held in all five, the worst slowest frame at under half of its own. Three times the triangles cost 2.8
times the median and left the scene at about a third of the median it is allowed. The 99th percentile and the
slowest frame both read *better* than before: a frame that takes longer leaves more of the record streaming
inside it, and the scene still carries 214 full replacements of 4,800,024 bytes over its 1,061 frames, where
it carried 215 before. Nothing allocates:
`PlanetLoadTests.TurningThePlanetAndReplacingItsRecordsAllocatesNothing` still holds the frame thread, the
upload thread and the frame count to zero bytes, and the measured scene reports 0 bytes over its own window.

**What the picture shows.** `econ bench presentation --only presentation:planet-load --pictures tmp/t9-pictures`
wrote `presentation-planet-load.png`, opened in this session whole and enlarged eight times at three places:

- **A land area** (a 160x90 crop of the lit continent at the top): flat green shading from brighter at the
  left to darker at the right, and nothing else. The same crop of the same scene with the stitching collapsed
  is sprinkled with black dots, single pixels and short runs, a few hundred to the crop - the bug the owner
  saw in T8's picture.
- **A coast** (the green-to-blue step near the terminator): the land ends in a scalloped hexagonal edge and
  the sea begins a cliff below it, with a one-to-three-pixel darker band along the step. That band is the
  wall: it takes its shading from the two cells it joins, so a cliff reads as a lit step rather than a line,
  and there is no background or night side anywhere in it.
- **The outline**, on the lit limb at the upper left and again on the night limb at the right (brightened
  eight times to be judged at all): a clean stepped edge where the planet meets space, stepping out by a cell
  where a raised cell stands at the limb, with no background biting into the surface behind it.

Counted over the whole 2560x1440 picture rather than by eye: 0 background pixels the planet closes around,
and 0 dark dots inside the outline, where a dark dot is a pixel under a fifth of full brightness whose
neighbours' median is over half of it and none of which is the background. The same two counts on the same
scene with the stitching collapsed read 0 and 5,924.

### Decision: how to close the holes between cells raised to different heights (T9, 2026-12-28)
**Options:** **Stitch the caps out of the corners they already hold** - a wall per shared side and a triangle
per corner where three cells meet. Three times the triangles (4,799,996 against 1,599,996 on the measured
planet), no new vertex, no new upload, no shader change, and provably closed for any set of heights because
every side of every triangle is walked once each way. Measured: median 1.062 ms against 0.380 ms, inside a
3 ms budget. **A skirt per cell** - a second ring of vertices under each cap, pushed inwards. It needs about
the same triangles, but 50 % more vertices (1.8 million against 1.2 million, 43 MB more upload), a second
height per vertex that the record set does not carry, and so a change to the vertex format and the lit
shader; and a skirt is only as deep as it was cut, so a height difference deeper than the skirt opens the hole
again. **Caps that overlap their neighbours** - cheapest of the three and not a fix: an overlapping cap
closes the gap seen from straight above and not from a grazing angle, where a ray crosses the slit under the
overhanging cap and leaves through the other side. Working it through on paper is what ruled it out, before
anything was built. **Shared vertices with one height each** - no gaps because there are no steps, but the
cells stop being cells: a cap's flat facet and its hard edge are the whole point of the surface.
**Sources:** the measurements above, five runs each of the stitched and the collapsed scene through the
Release `econ.exe` on this PC; the pixel counts of the two pictures above; and the closed-surface test, which
is the geometric argument made into a check. No outside source was opened for this: the trade-off is between
this repo's own numbers.
**Chosen:** the stitching. It is the only one of the four that is closed for any heights, it needs nothing of
the engine that a mod could not reach, and the triangles it costs leave the scene at about a third of the
median it is allowed. What would be redone to change it later is `HexPlanet.Cells.cs` alone.

**Routine choices** (one option fitted and the rest of the repo already does it that way):
- A wall is walked from the lower-numbered of the two cells that share the side, so each side is walled once,
  rather than walled twice and the duplicates removed: the orientation comes out the same from either side,
  which the closed-surface test proves.
- A cell's vertex at a given corner is found by scanning that cell's own ring (at most six comparisons)
  rather than building a second array over all 2.4 million lattice-triangle corners: the surface is built
  once at setup, and the scan saves 10 MB of temporary arrays at the measured size.
- The drawn test counts the far side's colour over the whole picture and the background only where the planet
  encloses it, rather than inside a computed disc: the disc would have needed the projection worked out and a
  margin for the ragged outline raised cells leave, and the two counts above need neither.

**Notes for review.** This task added no new line to the guard scan's list. The two it still reports
(`src/Mercator.Render/PublicAPI.Unshipped.txt`, `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`) are
T6's, T7's and T8's, with their reasons in those entries.

**The stored baseline is the owner's.** `benchmarks/baselines.jsonl` still holds the row recorded in T8, when
the planet was caps alone, so every run of the scene now reports its median as +181 % against it. That is a
report and not a failure - no check is red for it - but the row no longer describes the scene. Recording a
baseline again is on the owner's list whatever the reason (`docs/agents/workflow.md`, *Stop for the owner*),
and the engine refuses to write over a stored row by design, so the row has to be removed before it can be
taken again. Parked as Q1 with the evidence; T8 left the acceptance row's baseline to him for the same
reason. Nothing in this task was made slower to fit a limit and no limit was touched.

**Follow-ups (not this goal's):** none new. T8's two stand: `presentation-acceptance:planet-load` has no
baseline on this PC yet, and twelve of the seventeen acceptance rows miss a limit on this PC under load,
which is older than this goal.

## 2026-12-28: finish - the full check is red, and T10 is added for it

The goal's own last *Done when* item is the full check, green here and online. Run here for the first time on
this branch (`pwsh -NoProfile -File scripts/check.ps1 -Full`, Release): build green in 86 s, guard scan green
in 18 s, **tests red in 1,281 s on one test** -

```
EconInfoEconContentValidateAndEconBenchEngine_LoadNoSdl_WhereTheInputFrameScenarioLoadsIt:
  something had started SDL before this test ran
  Assert.That(WhateverNamesSdl(), Is.Empty) Expected: <empty> But was: < "SDL3-CS.dll", "SDL3-CS" >
```

The fast check is green (`GREEN in 7.9s`), which is why no task session saw this: the test is
`[Category("Slow")]` and runs only in the full gate and on CI.

What fails is the test's own first line, the precondition that nothing has started SDL in the test process
before it runs (`tests/Mercator.Quality.Tests/SdlStaysUnloadedTests.cs:61`). Its fixture comment states the
assumption it rests on: "Nothing else in this assembly starts SDL, and this fixture runs beside no other, so
SDL in the process is this test's own doing." Something in a whole run of `Mercator.Quality.Tests` now loads
the managed SDL binding (`SDL3-CS`) before it, so the test can no longer read what it is there to read. The
three readings it takes of the product - that `econ info --json`, `econ content validate` over a pack of
screens and `econ bench engine` load no SDL - are therefore unproven on this branch, not disproven: the one
that runs out of a load context of its own (`econ.Loaded`, `ValidateAPackOfScreens`) still passed.

**What was narrowed down here (so the task does not start from nothing).** Release, `--no-build`, the same
built assembly the gate ran:

- Alone (`--filter "FullyQualifiedName~SdlStaysUnloaded"`): passes, 1 test, 2 s.
- Every subset tried passes with it, together covering the assembly's 142 fixtures: class names starting
  A-F (297 tests), G/H/I/M (260), S (436), Z (5); and by name `UiAcceptance*`, `PassBaselines`,
  `ProgramsLeftRunning`, `RunLeftovers` (14), `NoFloatingPoint*`/`OrdinalText*`/`Release*`/`RunningCommand`
  (39), `TempFolder`/`TestPackNames`/`TierLEngine`/`TypedLogCall`/`UnknownSimTier`/`UnorderedEnumeration`
  (14), `UpdatePage`/`WithoutAnSdk` (8), `RepoCopy` (6), `NewGameBuilds` (2), the non-parallel fixtures that
  run immediately before it (`IdleGameCodeModBuild`, `IdleGamePeers`, `PackedGame`, 65), `SampleCodeModScreen`
  (6), `CiWorkflow` (26), and the reflecting ones (`PresentationArchitecture`, `InterfaceKeysStayInThePack`,
  `SampleSceneContent`, `SampleScreenText`, 117; `ModWidgetKindNames`, `EngineMap`,
  `DeclaredApiFilesEconNames`, `PublicApiGate`, `GamePublicApi`, `HeadlessRunLoadsNoPresentation`, 33).
- The whole assembly (1,208 tests) fails every time, in the gate and run directly. So no single fixture
  carries it: it takes a combination, or something only a whole run reaches.
- Test discovery is not the cause: a filtered run still enumerates every type in the assembly and passes.
- Ordering is not the cause: the fixture is `[NonParallelizable]`, and NUnit drains that queue last, so it
  ran after everything in the gate's run and in every subset above.
- Watch out when bisecting by `--filter` with several `|` clauses: some combinations were silently ignored and
  ran all 1,208 tests. Check with `--list-tests` first, or read the run's own TRX, rather than trusting the
  console summary.

Only `Mercator.Quality.Tests` references this branch's changed assemblies in-process
(`Mercator.Render`, `Mercator.Cli`, `testmods/TestMod.Presentation`), and the fast tier was green through
every task, so the likely culprits are this branch's own: `WidgetTower` in the test mod (its constructor takes
`Mercator.Platform.App`), the new per-cell record types in `Mercator.Render`, and the planet scene added to
`Mercator.Cli`'s presentation suite and acceptance inventory. None of those is proven; the task measures it.

**No test was weakened and no limit touched here.** The precondition is a real guardrail: the rule it keeps is
"verbs that do not render start no SDL" (`work/m4-platform-input/goal.md`). Loosening or skipping it to get
green would be exactly the move the rules forbid, so the task is to find what loads SDL and stop it.

**Adversary round:** not run. The skill's step 1 holds it until the full check is green on the branch.

## 2026-12-28: T10 - what loaded SDL before the no-SDL reading, and the suite that no longer does

**The cause, read rather than guessed.** A module initializer in `Mercator.Quality.Tests` subscribed to
`AppDomain.CurrentDomain.AssemblyLoad` and wrote `Environment.StackTrace` to a file the moment an assembly
whose name holds "SDL" appeared. A whole Release run of the assembly (`dotnet test --no-build`, 1,208 tests,
11 m 36 s) recorded **exactly one** such load:

```
=== SDL3-CS on thread 14
   at Mercator.Cli.PresentationSuite.ReleaseTheLatestPass() in src/Mercator.Cli/PresentationSuite.cs:line 104
   at Mercator.Cli.PresentationSuite.Dispose() in src/Mercator.Cli/PresentationSuite.cs:line 91
   at Mercator.Cli.PresentationAcceptance.Dispose() in src/Mercator.Cli/PresentationAcceptance.cs:line 196
   at Mercator.Quality.Tests.CiWorkflowTests.NightlyWorkflow_MeasuresEveryInterfaceSceneTheMilestoneBuilt()
```

`NightlyWorkflow_MeasuresEveryInterfaceSceneTheMilestoneBuilt` makes a `PresentationAcceptance` only to read
`RequiredScenes` (`CiWorkflowTests.cs:162-167`). It draws nothing, and its `using` drops the acceptance, which
drops both suites, which runs the pass-release path. The line the trace names is the method's first
statement, which is where a Release build attributes the type loads the runtime does when it compiles the
method - the loads happen before any statement of it runs, and whether or not there is a scene to dispose.

**Narrowed to the method, not the statement.** A probe fixture called
`RuntimeHelpers.PrepareMethod` on one method at a time in a fresh process and read the loaded assemblies after
each:

| Compiled | SDL3-CS loaded |
|----------|----------------|
| `InputFrameLoad.Dispose`, `MeshLoad.Dispose`, `PlanetLoad.Dispose`, `HostLoad.Dispose`, `HeaviestWorldLoad.Dispose`, `FrameLoad.Dispose`, `PresentationSuite.DisposeTextLoad` | no |
| `PresentationSuite.Dispose`, `PresentationAcceptance.Dispose`, `EngineSuite.Dispose` | no |
| `PresentationSuite.ReleaseTheLatestPass` | **yes** |

So no scene's disposer reaches SDL on its own and nothing reaches it through `Dispose`: it is the release
method's own compilation. Cutting its body down one line at a time (the two that have to stay for the
analyzers, `DisposeTextLoad()` and `_interfaceLoad?.Dispose()`, plus one more each time) showed which call
sites carry it: `_meshLoad?.Dispose()` and `_planetLoad?.Dispose()` each pull SDL3-CS in; the other five
(`_inputFrame`, `_hostLoad`, `_heaviestWorld`, `_frameLoad`, text) do not. Both of those scenes own an `App`
of their own and dispose it last, and the JIT inlines their way down to it from here while it does not when
compiling the disposer by itself.

**Not pre-existing.** The same probe on a worktree of `origin/main` (a8629fc2) passes: compiling
`ReleaseTheLatestPass` there loads nothing of SDL. The goal's own change to this method - the planet scene's
two lines - and the larger renderer disposal behind `MeshLoad` are what pushed the inliner over, which is why
the fast tier and every earlier session stayed green and only the full gate saw it.

**The fix.** `PresentationSuite` now records in `_aPassHasRun` that a pass has been started on it - every
start comes through `ReleaseTheLatestPass` before it takes SDL's process-wide state - and `Dispose` calls the
release path only when one has. A suite nothing ever drew on has nothing to release, so it never goes near
the method, and nothing of it is compiled. No assertion was loosened, skipped or deleted, and no scene's
disposal changed: a suite that ran a pass releases exactly what it released before.

**The reading is back, and sharper.** `SdlStaysUnloadedTests` takes a new reading before its three product
ones: the acceptance suite made and dropped without a pass loads no SDL
(`TheAcceptanceSuiteMadeAndDroppedWithoutAPass`), which is what `CiWorkflowTests` does with it. It fails in
**0.6 s** on the single test when the fix is reverted, where the old precondition only failed in a whole
11-minute run of the assembly, and the fixture's comment that SDL in the process is this test's own doing is
true again. The three product readings - `econ info --json`, `econ content validate` over a pack of screens
and `econ bench engine` - are taken again rather than left unproven, and the test's last step still finds
SDL3-CS once the input frame scenario starts.

**Evidence.**

- Red first: with the new reading added and the fix not yet in,
  `dotnet test tests/Mercator.Quality.Tests -c Release --filter "FullyQualifiedName~SdlStaysUnloaded"` fails
  in 610 ms on `Expected: <empty> But was: < "SDL3-CS.dll", "SDL3-CS" >`. Green after the fix in 2 s.
- The fast check: `GREEN in 143.5s`.
- **The full check on this PC: `GREEN in 1,209.9s`** (Release; build 109.4 s, tests (all) 1,091.2 s, guard
  scan 9.4 s). This is the goal's last *Done when* item locally.
- Looked at it through the CLI, not only the tests: `econ info --json` still names the presentation assembly
  (`{"name":"Mercator.Platform"`, exit 0), and `econ bench presentation-acceptance --only
  presentation-acceptance:planet-load` refuses the narrowed pass and names the sixteen scenes it would miss,
  exit non-zero, "Nothing was measured" - the acceptance suite built, read and dropped without drawing, which
  is the path this task fixed.

**Decisions.** The guard is on the suite and not on the one test that trips it: a reader of the scenario list
is an ordinary thing to be, the engine's own `econ bench --only` refusal above is one, and the next reader
would trip over the same edge. Chose a flag the starts set over making `PresentationAcceptance` build its
suites lazily: the lazy field would leave `PresentationSuite.Dispose` compiled by whoever disposes it, and
whether the JIT then inlines the release path into it is not something this repo should depend on. Measured
that it does not today (the table above), and the new reading is what would catch it if a later runtime
changed its mind.

**Notes for review.** This task added no line to the guard scan's list. The two it still reports
(`src/Mercator.Render/PublicAPI.Unshipped.txt`, `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`) are
T6's, T7's and T8's, with their reasons in those entries.

**Follow-ups (not this goal's):** none new. Q1 (the planet scene's stored baseline) is still the owner's, and
T8's two stand.

## 2026-12-28: Adversary round 1 - FIX FIRST, one blocking finding

**Verdict:** FIX FIRST. The reviewer re-ran the gate in a detached worktree at `7fcfabb6`
(`GREEN in 259.4s`, every project, build 120.0 s, fast tests 129.9 s, guard scan 9.4 s), ran the slow render
and CLI-rendering tiers green (24 and 53 tests), the whole render suite green (432), and reproduced the
goal's budget itself: `econ bench presentation --only presentation:planet-load` (Release, 2560x1440, 1,061
frames) median 1.058 ms, 99th 1.976 ms, maximum 2.086 ms, 0 bytes, 0 hitches, against 3 / 6.9 / 13.9 ms;
400,002 cells and 4,799,996 triangles, 214 full replacements of 4,800,024 bytes each.

**Finding 1 - untested behaviour, taken as T11.** `Renderer.Meshes.cs:130` skips a lit mesh whose record set
has not reached the graphics card, which is what `CellRecords.IsReady`'s public documentation promises, what
the modding guide's own snippet relies on (it creates a set and draws from it in the same breath), and what
the goal's test mod runs on every pass. No test anywhere covers it: the reviewer deleted
`cells is { IsReady: false } || blendedWith is { IsReady: false }` from the clause and the whole render suite
still passed (432 tests, 2 m 15 s). Without the skip the draw binds a buffer never written for that set's
life, so the first frames read undefined colours *and undefined heights* - a NaN or huge float there flings
the surface across the scene - which is the failure class the goal's "never shows half of an update" item
exists to prevent. The branch's code is already right; only the test is missing. T11 takes the reviewer's
probe (`DrawMesh_FromARecordSetThatHasNotArrived_SkipsTheMesh`, which it ran red under the mutation and green
on the branch) as its starting point, adds the `blendedWith` twin, and proves both fail when the clause is
reverted.

**Probes that held** (the reviewer's own, listed so the next round need not redo them): the T10 fix reverted
fails `SdlStaysUnloadedTests` in 1 s and the old precondition is still there, so the guardrail is at least as
strong as before; `_aPassHasRun` cannot leak a pass (every field assignment is immediately preceded by
`ReleaseTheLatestPass()`, which is where the flag is set); the three-buffer ordering argument checks out for
1, 2 and 3 frames in flight; attribute offsets match the struct layouts exactly; a mod reaches all of it
through the public API alone and `ModOutsideTheRepositoryTests` compiles a lit scene against the published
packages only; the lit-with-a-texture refusal holds on the data path; the stale `presentation:planet-load`
baseline hides nothing (`BenchCommand.cs:15-19` makes a stored baseline information only, and the run printed
+178 % beside `ok`), and adding `presentation-acceptance:planet-load` to the nightly inventory cannot redden
CI (a nightly routes every baseline verdict into notes and judges no time budget); no process file is in the
diff, and both "Notes for review" lines (the two `PublicAPI.Unshipped.txt` files) have their reasons under
T2/T4/T5/T6/T8 and T7; the owner layer in goal.md, status.md and questions.md reads clean against *Write for
the owner*. Scaling held too: 900,002 cells (2.25x) came in at median 2.291 ms, 99th 3.773 ms, max 4.099 ms -
sub-linear. The mesh scenes the 32-to-36-byte vertex and 80-to-116-byte instance touch show no regression on
a quiet machine (`presentation:mesh-load` median +0.6 %; `presentation:mesh-upload` +1.4/+2.2/+2.1 % on the
three quiet runs of four).

**Fixed in this session** (a note, no review round of its own): status.md's health was `on-track` with Q1
unanswered; `slowed` is the closer fit (`docs/agents/workflow.md`: a parked question costs time), so the
health lines from here on say `slowed` until Q1 is answered.

**Follow-ups (not this goal's) - the reviewer's remaining notes, each agreed with and none reached by the
goal's own use:**
- `Mesh.BytesPerVertex` and `CellRecords.BytesPerCell` are public `const`s, so a mod compiled outside this
  repo bakes 36 and 12 into its own binary - the stale second copy T8 introduced them to prevent.
  `static readonly` would hold. No caller in this repo is affected; changing it later is a recompile for a
  mod either way.
- `SpriteQueue.Meshes.Add` classifies a lit draw as opaque from the material and instance tint alone, so a
  cell record with alpha below 255 would draw through the depth-writing opaque pipeline, and
  `CellRecord.ThrowIfACellCannotBeDrawnFromIt` does not check the colour. The planet never does it and no
  public path in this goal asks for a translucent cell.
- `PerspectiveCamera`'s near-parallel tolerance (`Parallel = 1e-3f`) is untested as a threshold: the refusal
  tests use an exactly-parallel and a zero-length up, both of which the `> 0f` check also refuses. The matrix
  is finite inside the margin, so nothing crashes; the margin itself is unguarded.
- `SceneLight` accepts a direction whose squared length overflows float (`(1e20, 0, 0)`): `Length()` is
  infinity, so validation passes, and `UnitToTheSun` normalises to `(0,0,0)` - a silently sunless scene,
  visible as `"toTheSun":[0,0,0]` in the frame report. A finite-after-squaring check would close it.
- `presentation-acceptance:planet-load` has not been measured since T9 tripled its triangles (T8's figures,
  median 0.390 ms and slowest 7.97 ms, are the caps-alone scene) and has no baseline on this PC. Nothing is
  red for it; it is the same follow-up T8 recorded.
- Extensibility, all low friction and all agreed: a lit *textured* variant (A1) is one `MeshShading` case, an
  `AttributesAtMost` bump and a catalogue entry; a second light would change `SceneLightConstants`' fixed
  three-`Vector4` layout and the lit fragment shader; a surface whose cell count changes needs a new
  `CellRecords` and mesh.

**Not a finding, recorded as agreement:** cutting `CellRecords.BuffersInRotation` from 3 to 2 leaves all 39
per-cell tests green, so A3's three-copy margin rests on its ordering argument rather than a check. The
reviewer calls that the right call - the case it guards is a frames-in-flight race no test can force - and
this session agrees; A3 already records it as the owner's to reverse.

**Nothing disagreed with.** T9's acceptance item asking for the scene's baseline to be recorded again stays
parked as Q1 (re-recording a baseline is the owner's, `docs/agents/workflow.md`, *Stop for the owner*); the
reviewer agrees the park is correct and asks only that the owner be told the item is deferred rather than
met, which the summary will say.

## 2026-12-28: T11 - a lit mesh waits while its records are still on their way

Two tests in `tests/Mercator.Render.Tests/PerCellRecordTests.cs` now cover the skip the adversary found
untested. `DrawMesh_FromARecordSetThatHasNotArrived_SkipsTheMesh` makes a record set inside the frame that
draws from it - the modding guide's own snippet - and reads the frame report: nothing drawn, one instance
skipped, and `passes[1].meshInstancesSkipped` says so in the report's JSON as well, which is where an agent
sees it (`.claude/rules/visibility.md`). `DrawMesh_BlendedTowardsARecordSetThatHasNotArrived_SkipsTheMesh` is
the twin: the set the blend starts from has arrived, the set it blends towards has not, and the mesh waits all
the same.

**Reversion check (the acceptance item).** With `cells is { IsReady: false } || blendedWith is { IsReady: false }`
deleted from the clause at `Renderer.Meshes.cs:138-139`, both tests fail - each on `MeshInstancesDrawn` and
`MeshInstancesSkipped`, and the first on the JSON field too (`Failed: 2, Passed: 0`). With the clause back,
both pass in 68 ms. The clause was restored with `git checkout --`; the branch's production code is unchanged
by this task, which is only the missing test.

**One helper, no new behaviour.** `Carry` was split so its frame loop is reachable as
`CarryUntilItIsReady(renderer, target, made)`: a set that has not reached the GPU refuses to be disposed
(`CellRecords.Dispose`, "Run frames until the records have reached the GPU before disposing them"), so each of
the two tests carries its waiting set after the assertions and before the `using` lets it go. Chose that over
leaking the set or disposing the renderer first: the refusal is a real guardrail and the tests should honour it
like any caller.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 59.4s` (9 of 41 test projects: build 25.3 s,
fast tests 27.6 s, guard scan 6.4 s). The two "Notes for review" lines are the two `PublicAPI.Unshipped.txt`
files from T2-T8; this task added no note of its own and touched no production file.

**Follow-ups:** none new. Q1 (the planet scene's stored baseline) is still the owner's, and the review round's
follow-up list above stands unchanged.

## 2026-12-28: Adversary round 2 - SHIP

**Verdict:** SHIP, no findings. Round 2 confirmed round 1's single fix and swept nothing new
(`docs/agents/workflow.md`, *Review once per goal*).

**The reversion check, run by the reviewer in its own worktree at `c63d38fb`.** With
`cells is { IsReady: false } || blendedWith is { IsReady: false }` deleted from the clause in
`src/Mercator.Render/Renderer.Meshes.cs:138-139`, `PerCellRecordTests` came back `Failed: 2, Passed: 39` and
the two failures were exactly T11's tests - `DrawMesh_FromARecordSetThatHasNotArrived_SkipsTheMesh` and
`DrawMesh_BlendedTowardsARecordSetThatHasNotArrived_SkipsTheMesh` - failing on the drawn count, the skipped
count and the frame report's `passes[1].meshInstancesSkipped`. With the clause restored: `Passed: 41`, and
the whole render suite `Passed 434, Failed 0, Skipped 0` (round 1's 432 plus the two). Round 1's finding is
closed.

**Nothing else came in with the fix.** `git diff --name-only 7fcfabb6..c63d38fb` touches four files -
`tests/Mercator.Render.Tests/PerCellRecordTests.cs`, `plan.json`, `progress.md`, `status.md` - and no
production, process, CI, golden, package or suppression change. The `Carry` -> `CarryUntilItIsReady`
extraction moves the frame loop, the carried-bytes callback, `WaitForSubmittedFrames()` and the closing
`IsReady` assertion verbatim; all 39 pre-existing per-cell tests still pass. The reviewer also checked the two
new tests for timing flakiness: `IsReady` only turns true in `CellRecords.Arrived()`, which the renderer calls
when the carrying frame completes, and both tests draw before any frame has carried the set, so the
not-ready state is deterministic rather than raced.

**Its gate:** `scripts/check.ps1` `GREEN in 283.3s` at `c63d38fb` (build 113.9 s, fast tests 136.2 s, guard
scan 32.7 s); the two "Notes for review" lines are the same two `PublicAPI.Unshipped.txt` files round 1
cleared. It left the full gate to this session, which was running it on the branch at the time.

**Fixed in this session** (its two non-blocking notes, no review round of its own): the stray second blank line
after T11's blend test in `PerCellRecordTests.cs`, and status.md's health, which goes back to `on-track` at
finish - Q1 is the owner's to answer when he merges and no longer costs the work time, which is what `slowed`
is for.

**Nothing disagreed with, nothing new to carry.** Round 1's follow-up list stands as written and Q1 stays
parked for the owner.

**A note on the closing full check.** The first run of `scripts/check.ps1 -Full` in this session came back RED
on `BaseBuildCacheTests.Of_ACommit_LeavesNothingInTheWorktreeItRanIn_AndOneFolderInTheCache` - and the string it
printed is this session's own uncommitted files (the blank-line fix, this entry, the summary). The gate was
started before they were written, so the check was reading a worktree that changed under it; nothing on the
branch is at fault. Re-run with everything committed. The gate is to be started on a clean worktree, which is
what that test is there to hold.

**The closing full check, clean worktree:** `pwsh -NoProfile -File scripts/check.ps1 -Full` at `ff9e5d53`,
Release - `GREEN in 1,160.7s` (build 99.6 s, tests (all) 1,054.6 s, guard scan 6.4 s). The only two "Notes for
review" lines are the two `PublicAPI.Unshipped.txt` files, with their reasons under T2-T8 and T7. No CI run
exists on this branch yet: `.github/workflows/ci.yml` fires on a push to `main` and on a pull request, so the
goal's online check is the pull request's own. Summary written, status.md set to finished, pull request opened.
