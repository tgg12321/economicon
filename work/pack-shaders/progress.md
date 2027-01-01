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
