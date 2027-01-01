# Pack shaders

## 2026-12-31 — What should a pack declare and what goes to the GPU?

Offline evidence from [the binder](../../src/Mercator.Content/DefFieldType.cs),
[pack art](../../src/Mercator.Render/PackArt.cs), [the material loader](../../src/Mercator.Render/PackMaterials.cs),
[the mesh vertex stage](../../src/Mercator.Render/Shaders/MeshTextured.vert.hlsl),
[the lit fragment stage](../../src/Mercator.Render/Shaders/MeshLit.frag.hlsl) and
[the pipeline](../../src/Mercator.Render/MeshPipeline.cs). The ten original MeshSceneTests passed before changes.

* A list of tagged parameters with explicit offsets and binding numbers could mirror arbitrary compiled layouts.
  The binder has no union type. This requires another parser, three backend reflection paths or trusting the
  offsets, plus overlap and alignment checks. It would make it easy to leave holes in SDL bindings.
* Choose typed ordered lists of named values shared by defaults and overrides, plus explicit file names
  per stage and format. Generated metadata and the binder already cover lists, records, fixed numbers and field
  positions. Bind once on load, support names with ordinal lookup and copy the small value block at submission.
  Version 1 fixes 16-byte rows and dense fragment samplers, keeping the existing position, clip transform, tint
  and UV locations and the first fragment colour. Both stages see the same two buffers. The second begins
  with the existing three light rows and includes inverse projection to world for sky rays. This costs padding
  and fixes a maximum, but requires no compiler or per-frame reflection. A version change can introduce another
  layout deliberately.

Use the same layered lookup, content checks, mesh queue and scene depth as ordinary materials. Draw the sky
first with one clip-space triangle, depth writes off. Budget zero managed bytes after warm-up and 6.9 ms
per frame at 2560 by 1440. No new format, colour processing or shader source in this part.

## Loading and materials

The first 21 cases failed with unknown-def-type for engine:shader. The binder requires optional lists to
be nullable. Two tests initially patched an empty object, which correctly inherited all three forms.
Replaced the whole def to exercise absent fields and kept explicit blank patches. All 23 cases then passed.
Checks cover the merged declarations and typed material overrides, file bounds, source locations and JSON.
A later pair of red tests caught paths on other backends going unchecked. Every listed form is now checked,
and only the active one reaches SDL. After creation, release the byte arrays and keep the origin of each stage.

The first readback differed at a red channel (255 instead of 0). The five drawing and layout checks
then passed through the pack pipeline. Snapshot each submitted draw by its queue slot before sorting.
A pack mesh uses one draw per object because the object transform is also in the fragment constants.
Ordinary instanced meshes keep batching. Work grows linearly with submitted objects and declared samplers
in addition to the existing sort. Reserve storage once for the configured mesh capacity when shaders load.
The optional stream reuses the vertex pool and adds 16 bytes per vertex only on meshes supplying it.
The replacement test accounts for 232 bytes for four such vertices plus six indices.

## Review notes

- PublicAPI.Unshipped.txt exposes the four def types for generated metadata, the explicit pack load,
  material overrides and typed setters, renderer time and sky calls, and the optional mesh upload.
  The existing mesh update signature and engine material entry points stay available.
- The renderer tests reference Mercator.Sim to register defs through a real module. The renderer itself
  keeps its previous dependencies. The UI rendering test decorator forwards the two new interface calls.
- Runtime inspection through FrameReport.ToJson showed base:ink supplied by mod, the two stages from
  base, and the replacement blue default. The bad cases check the same JSON against ContentError.
- No compiler, new shaders, test exceptions, threshold changes or baseline changes.

## Review, 2026-12-31

Joined `goal/drawing-base` (mesh reuse, bright scenes, lost devices). 32 ordinary pictures are the same to the byte
as that branch's own, before and after the changes below.

### Found and mended, each with a test that failed first

| Fault | What it did | Now |
| --- | --- | --- |
| A refused reload | took the working shaders away | the old shaders and materials go on |
| A textured pack mesh wrote no depth | a mesh drawn later, behind it, showed through | `blend` in the def decides, `opaque` unless it says otherwise |
| No pipeline for a bright scene | light above white was cut off | each shader has one for both kinds of scene |
| `glow` of a material | did nothing on a pack shader or sky | it is part of the tint |
| A pixel that is not a number | bloomed over the whole picture as the brightest light | counts as black |
| Sky rays far from the world's origin | 75 of 255 off | clip-to-world counts from the eye |
| A sky whose picture is loading | was missing and nothing said so | counted with the skipped meshes |
| Code that does not match its def | Vulkan took all five kinds, Direct3D two, and read rubbish | refused by name everywhere, from the SPIR-V |
| A gap in the vertex inputs | the compiler renumbered them, silently | refused, with the line to write |
| One draw call for every pack mesh | 7.9 ms for 10,000 meshes on Direct3D, 16.2 on Vulkan | one call for equal values |

Merge trap: the extra stream's buffer must wait for a frame that failed to submit, like the other two. Undoing that
fails all 12 seeds of `MeshReuseTests`. Replacing the shaders while frames are in flight passed from the start.

### Decisions

- **Model to world moved from the scene's block to the vertex stream**, and model and tint left b1. It is what lets
  equal draws share a call. Alternative: a storage buffer read by instance; it would be one more binding for authors
  to get wrong. Layout 1 is unreleased, so the number stays.
- **The load reads the SPIR-V of every shader, whatever the backend.** It is the one form with a documented, simple
  layout, and all three are made from one source. The DXIL could be read only with its compiler.
  A pack whose three files come from different sources is not caught.
- **Views**: `BeginView` starts a part of the picture with its own camera, light and sky. Alternative: a view argument
  on every draw, which touches every caller. Without a call the frame is one view and takes the old path.
- **Reading pictures** is the shader's choice, as three words in the def. A sampler is shared by every shader that
  reads the same way. The copies for the distance are made by the graphics card after the upload.
- **No volume or array textures.** They need layered art files, another upload path and another check, and neither
  example wanted one.
- **On the graphics card**: displacement, noise, bloom and mipmaps are there. All of it is presentation. Nothing is read
  back into the simulation, so one seed still gives one world.

### Measured

Release build, NVIDIA RTX 3090 and the AMD Radeon built into the processor, other programs running.
10,000 meshes, time to record and submit in ms, no bytes allocated in any frame:

| | Before | Now | Now, draw calls |
| --- | --- | --- | --- |
| Engine meshes, Direct3D / Vulkan | 0.35 / 0.38 | 0.21 / 0.18 | 1 |
| Pack meshes that share values | 7.92 / 16.15 | 0.21 / 0.19 | 1 |
| Pack meshes with values of their own | 7.29 / 13.21 | 1.20 / 1.98 | 10,000 |

The shaders held 4.5 MB of managed memory before and 3.9 MB now.

What the example pack adds to the graphics card's time (Direct3D 12, `ExamplePack_ReportsWhatItCostsTheGraphicsCard`):

| Added to the frame, ms | RTX 3090, 1600x900 | 2560x1440 | Built-in Radeon, 1600x900 | 2560x1440 |
| --- | --- | --- | --- | --- |
| Sky, 5 layers of cloud | 0.12 | 0.30 | 8.0 | 20.6 |
| Sky, 2 layers | 0.07 | 0.18 | 4.4 | 11.4 |
| Rock filling most of the height, 4 layers | 0.12 | 0.28 | 7.4 | 16.1 |
| The same rock, 2 layers | 0.07 | 0.15 | 4.2 | 9.0 |
| Bright scene alone | 0.05 | 0.07 | 0.6 | 1.6 |
| Sky and rock in a bright scene | 0.29 | 0.73 | 16.5 | 38.7 |
| The same, 2 layers each | 0.19 | 0.45 | 9.7 | 22.1 |

The first noise hashed each corner with nine multiplications of whole numbers and cost the built-in card half as much
again (sky 12.8 ms at 1600x900, both in a bright scene 26.4). It now shares them between corners and uses one more for
each. On the built-in card 10,000 pack meshes take 0.31 ms to record with shared values and 2.60 with their own.
It was picked with a temporary change to the device's creation that was never committed. No Intel laptop was tried.

The guide was followed once from its own text: its five files, its six commands and its def, drawn on a ball, gave the
rippling striped picture it promises.

### Notes for review

- Tests changed because the behaviour did: the layout and parameter tests (the rows moved), one argument of a call in
  `SpriteTests`, and `MeshReuseTests` now also replaces the extra stream.
- `PublicAPI.Unshipped.txt`: `BeginView`, `MostViews`, `Blend`, `ShaderTexture`. `BloomPick` and `BrightShow` were
  recompiled for the pixel that is not a number.
- `PresentationArchitectureTests` lists what the drawing tests' project reaches, exactly. It now reaches
  `Mercator.Sim`, because only a module can bring a def type; the audio tests do the same. The engine's own drawing
  project still does not reach it, and the tests that forbid that are untouched.
- The two lists of committed packs in `Mercator.Quality.Tests` name the new test pack.
- Commit `9e48ee6b` did not build the command line project: a new type shared a sample's name. `9a7ce7bb` mends it.

### Follow-ups

- No shipped game or tool calls `LoadWithShaders`, so a modder cannot yet look at a shader without a host that does.
- 32 shaders is the most one load takes.
