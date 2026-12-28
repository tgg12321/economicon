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
