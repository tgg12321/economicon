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
