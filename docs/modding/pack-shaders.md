# Pack shaders

**Only load shaders from authors you trust.** They run GPU code. A bad program can display false
images, stall a frame, exhaust GPU resources, reset the device or crash the process through a driver
fault. Pack paths, file sizes, declarations, stage headers and pipeline creation are checked. The engine
binds the resources below and exposes no arbitrary storage buffers. It cannot verify every instruction,
reflect the whole interface, sandbox the driver or cap execution time. Hosts opt in at load.

## Declare a pair of stages

Put both defs in an array under `defs/`. Each path is relative to the pack root. The last pack
holding a path wins. Use the usual add, patch, replace and remove operations on the shader ID.
A patch to a file name keeps the other names.

```json
[
  {
    "type": "engine:shader", "id": "paint:ink", "layout": 1,
    "vertex": {"dxil":"Ink.vert.dxil", "spv":"Ink.vert.spv", "msl":"Ink.vert.msl"},
    "fragment": {"dxil":"Ink.frag.dxil", "spv":"Ink.frag.spv", "msl":"Ink.frag.msl"},
    "defaults": {
      "colours": [{"name":"base", "value":[255,255,255,255]}],
      "numbers": [{"name":"scale", "value":2}],
      "textures": [{"name":"mask", "value":"paint:dots"}]
    }
  },
  {
    "type":"engine:material", "id":"paint:surface", "shader":"paint:ink",
    "colour":[255,255,255,255], "opacity":1,
    "values":{"numbers":[{"name":"scale", "value":3}]}
  }
]
```

Ship the two stages for each supported backend. Each selected file must hold 1 byte to 1 MiB,
within pack limits. Use SDL_shadercross as in [Mercator.Render.csproj](../../src/Mercator.Render/Mercator.Render.csproj).
Run `shadercross Ink.vert.hlsl -o Ink.vert.dxil` for each combination of `vert` or `frag` with
`dxil` (D3D12), `spv` (Vulkan) or `msl` (Metal text). Entry points are `main` and Metal's `main0`.

Up to 32 shader IDs per load. Each default has a unique, case-sensitive name of 1–64 characters.
Omit unused lists. Use straight RGBA bytes in defs and finite numbers in the content fixed-point
range. Texture IDs use ordinary pack art, here `art/paint/dots.png`. Overrides match by name and type.

## Layout 1

Both stages get two constant buffers. Use `space1` in the vertex stage and `space3` in the fragment
stage. Each row is a float4. Multiply row vectors on the left using row-major matrices.

| Register and rows | Contents |
| --- | --- |
| b0, 0–7 | Up to eight premultiplied colours in declaration order |
| b0, 8–15 | Up to eight numbers in x, one per row in declaration order |
| b1, 0–2 | Sun RGBA, ambient RGBA, unit direction toward sun with w zero. All zero without light |
| b1, 3–4 | Camera xyz and caller seconds, then target width and height in pixels and two zeros |
| b1, 5–20 | View, projection, world to clip, clip to world, four rows each |
| b1, 21–25 | Model to world, then instance tint multiplied by material colour and opacity |

Bind up to 16 fragment texture and nearest clamp sampler pairs at matching `t0/s0` through
`t15/s15` in `space2`, in declaration order. Return premultiplied RGBA at `SV_Target0`.
Vertex inputs use `TEXCOORD0` position float3, 1–4 model-to-clip rows, 5 combined tint, 6 UV float2,
7 normal float3 and 8 unsigned cell. Optional `"extra":"float4"` on the shader requires
`Mesh.UpdateWithAttributesAsync` with one float4 per vertex at location 9.

## Use it

Register `ShaderDef.DefType` and `PackMaterials.DefType` with generated JSON metadata for
`ShaderDef` and `MaterialDef`. Give the renderer `new PackArt(packs.Lookup).Open`. On the loading
thread before frames, call `materials.LoadWithShaders(packs, types, rules, renderer)`. This runs
`ContentLoad.Of` and replaces the renderer's shader set. On success call `materials.Prepare(renderer)`.
Use `TryResolve` as textures arrive and `Failure` for failed art. Inspect `shaders`,
`shaderRefusalCount` and the first 32 `shaderRefusals` in frame JSON. The load returns all faults.

Use `material.Parameters` to call `SetColour` (premultiplied), `SetNumber` or `SetTexture`.
Copies share parameters. Each `DrawMesh` snapshots them. Give Scene a camera, optionally light
and `UseTime(seconds)` each frame. Time defaults to zero. Textured or translucent draws test depth
without writing it. Keep textures alive through submission.

`DrawSky(material)` takes a pack material without extra attributes. One triangle covers the view
before sorted Scene draws, with identity transform and depth writes off. Pass clip xy through from
positions (−1,−1,1), (3,−1,1), (−1,3,1) with w = 1. To find a ray, transform (x,y,z,1) at z = 0
and 0.5 by clip to world, divide each xyz by its own w and normalize the second point minus the first.
