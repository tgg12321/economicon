# Pack shaders

A pack can draw meshes and the sky with shaders of its own. You write HLSL, compile it once on your own machine
and ship the compiled files. Players need no tools.

**Only load shaders from authors you trust.** They run on the graphics card. A bad one can show a false picture,
stall a frame, reset the device or crash the process through a driver fault. The engine checks files, names and
inputs when it loads them, but it cannot check what a shader does or how long it takes. A game opts in to them.

## Your first shader

A mesh that ripples and is striped. You need the `shadercross` program of
[SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross), and a game that loads pack shaders
([below](#loading-and-drawing-them)).

### 1. Make the pack

```
ripple/
  pack.json
  defs/ripple.json
  shaders/scene.hlsli
  shaders/Ripple.vert.hlsl
  shaders/Ripple.frag.hlsl
```

`pack.json`:

```json
{ "id": "ripple", "version": "1.0.0", "gameVersions": "(,)", "dependencies": [], "carriesCode": false }
```

### 2. Copy the inputs

`shaders/scene.hlsli` declares everything the engine gives a shader. Copy it as it is into every pack. Both stages
include it, and the vertex stage says `#define VERTEX_STAGE` first.

```hlsl
#ifdef VERTEX_STAGE
#define STAGE space1
#else
#define STAGE space3
#endif

cbuffer Values : register(b0, STAGE)
{
    float4 Colours[8];
    float4 Numbers[8];
};

cbuffer Scene : register(b1, STAGE)
{
    float4 Sun;
    float4 Ambient;
    float4 ToSun;
    float3 Eye;
    float Seconds;
    float2 ViewSize;
    float2 ViewCorner;
    row_major float4x4 View;
    row_major float4x4 Projection;
    row_major float4x4 WorldToClip;
    row_major float4x4 ClipToWorld;
};

#ifdef VERTEX_STAGE
struct Vertex
{
    [[vk::location(0)]] float3 Position : TEXCOORD0;
    [[vk::location(1)]] float4 ToClip0 : TEXCOORD1;
    [[vk::location(2)]] float4 ToClip1 : TEXCOORD2;
    [[vk::location(3)]] float4 ToClip2 : TEXCOORD3;
    [[vk::location(4)]] float4 ToClip3 : TEXCOORD4;
    [[vk::location(5)]] float4 Tint : TEXCOORD5;
    [[vk::location(6)]] float2 Uv : TEXCOORD6;
    [[vk::location(7)]] float3 Normal : TEXCOORD7;
    [[vk::location(8)]] uint Cell : TEXCOORD8;
    [[vk::location(10)]] float3 ToWorld0 : TEXCOORD10;
    [[vk::location(11)]] float3 ToWorld1 : TEXCOORD11;
    [[vk::location(12)]] float3 ToWorld2 : TEXCOORD12;
    [[vk::location(13)]] float3 Place : TEXCOORD13;
};

float4 OnScreen(Vertex v, float3 position)
{
    return mul(float4(position, 1), float4x4(v.ToClip0, v.ToClip1, v.ToClip2, v.ToClip3));
}

float3 Turned(Vertex v, float3 direction)
{
    return mul(direction, float3x3(v.ToWorld0, v.ToWorld1, v.ToWorld2));
}
#endif
```

### 3. Write the two stages

`shaders/Ripple.vert.hlsl` places each corner of the mesh:

```hlsl
#define VERTEX_STAGE
#include "scene.hlsli"

struct Corner
{
    float4 Tint : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float2 Uv : TEXCOORD2;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    float height = Numbers[0].x * sin((v.Position.y * 9) + (Seconds * 2));
    Corner corner;
    corner.Tint = v.Tint;
    corner.Normal = Turned(v, v.Normal);
    corner.Uv = v.Uv;
    corner.Position = OnScreen(v, v.Position + (v.Normal * height));
    return corner;
}
```

`shaders/Ripple.frag.hlsl` colours each pixel. It takes what the vertex stage wrote, in the same order:

```hlsl
#include "scene.hlsli"

float4 main(float4 tint : TEXCOORD0, float3 normal : TEXCOORD1, float2 uv : TEXCOORD2) : SV_Target0
{
    float stripe = step(0.5, frac(uv.x * Numbers[1].x));
    float3 paint = lerp(Colours[0].rgb, Colours[1].rgb, stripe);
    float sunlit = saturate(dot(normalize(normal), ToSun.xyz));
    return float4(paint * (Ambient.rgb + (Sun.rgb * sunlit)), 1) * tint;
}
```

### 4. Compile them

In the `shaders` folder, once for each graphics system: `dxil` for Direct3D 12, `spv` for Vulkan, `msl` for Metal.

```
shadercross Ripple.vert.hlsl -o Ripple.vert.dxil
shadercross Ripple.vert.hlsl -o Ripple.vert.spv
shadercross Ripple.vert.hlsl -o Ripple.vert.msl
shadercross Ripple.frag.hlsl -o Ripple.frag.dxil
shadercross Ripple.frag.hlsl -o Ripple.frag.spv
shadercross Ripple.frag.hlsl -o Ripple.frag.msl
```

`#include` looks in the folder you run it from. Elsewhere, add `-I <folder>`.

### 5. Name them in a def

`defs/ripple.json` names the files and the values a material may set:

```json
[
  {
    "type": "engine:shader",
    "id": "ripple:striped",
    "layout": 1,
    "vertex": { "dxil": "shaders/Ripple.vert.dxil", "spv": "shaders/Ripple.vert.spv", "msl": "shaders/Ripple.vert.msl" },
    "fragment": { "dxil": "shaders/Ripple.frag.dxil", "spv": "shaders/Ripple.frag.spv", "msl": "shaders/Ripple.frag.msl" },
    "defaults": {
      "colours": [
        { "name": "first", "value": [220, 60, 40, 255] },
        { "name": "second", "value": [245, 240, 230, 255] }
      ],
      "numbers": [
        { "name": "height", "value": 0.05 },
        { "name": "stripes", "value": 8 }
      ]
    }
  },
  {
    "type": "engine:material",
    "id": "ripple:blue",
    "shader": "ripple:striped",
    "colour": [255, 255, 255, 255],
    "opacity": 1,
    "values": { "colours": [{ "name": "first", "value": [30, 90, 200, 255] }] }
  }
]
```

The order is the link to the HLSL: the first number is `Numbers[0].x`, the second colour is `Colours[1]`. Names are
for materials and for code. Draw any mesh with `ripple:blue` and it ripples.

## What a shader is given

`Colours` are premultiplied. A number is in `.x` of its row. Up to eight of each.

| Name | Meaning |
| --- | --- |
| `Sun`, `Ambient` | The scene's light. Zero in a scene without one |
| `ToSun.xyz` | Direction towards the sun, length 1 |
| `Eye` | Where the camera stands in the world |
| `Seconds` | The time the game gives. 0 if it gives none |
| `ViewSize`, `ViewCorner` | The view's size and its top left corner, in pixels |
| `View`, `Projection`, `WorldToClip` | The camera |
| `ClipToWorld` | From the screen back to the world, **counted from the eye** |

Matrices multiply a row on the left: `mul(float4(place, 1), WorldToClip)`.

Of each vertex: its position, normal, `Uv` and cell. Of each mesh drawn: four rows to the screen (`OnScreen`), three
rows and a `Place` to the world, and `Tint`, which is the draw's tint × the material's colour × opacity × glow.
A point in the world is `Turned(v, position) + v.Place`.

Return premultiplied colour. End with `* tint`, or colour, opacity and glow do nothing.

One more float4 for each vertex: write `"extra": "float4"` in the shader, upload the mesh with
`Mesh.UpdateWithAttributesAsync`, and add `[[vk::location(9)]] float4 Extra : TEXCOORD9;` to `Vertex`.

Two or three more: write `float4x2` or `float4x3`, upload the float4s of each vertex side by side, and add
`[[vk::location(14)]] float4 Extra1 : TEXCOORD14;` and, for three, `[[vk::location(15)]] float4 Extra2 : TEXCOORD15;`.

**Keep every `[[vk::location(n)]]`.** Without them the compiler numbers inputs in the order they are written, so a
missing or moved line makes a shader read the wrong one. You may delete the lines you do not use.

## What the def says

| Field | Values |
| --- | --- |
| `layout` | `1`, the inputs on this page |
| `blend` | `opaque` (default) hides what is behind it. `translucent` does not: draw it from back to front |
| `extra` | `float4`, `float4x2` or `float4x3`, or leave it out |
| `vertex`, `fragment` | A file for each of `dxil`, `spv` and `msl`, up to 1 MiB, from the pack's root |
| `defaults` | `colours`, `numbers` and `textures`, each with a unique `name` and a `value`. Leave out a list you do not use |

Other packs can patch a shader or a material like any def. A file at the same path in a later pack wins. A load takes
up to 32 shaders.

## Pictures

```json
"textures": [
  { "name": "moss", "value": "ripple:moss", "filter": "smooth", "edges": "repeat", "mipmaps": "on" }
]
```

`ripple:moss` is `art/ripple/moss.png`, like any picture of a pack. Up to 16, read only in the fragment stage and
numbered in order:

```hlsl
Texture2D<float4> Moss : register(t0, space2);
SamplerState MossReading : register(s0, space2);
...
float4 moss = Moss.Sample(MossReading, uv * 4);
```

| Field | Values |
| --- | --- |
| `filter` | `nearest` (default) keeps hard pixels. `smooth` blends them |
| `edges` | `clamp` (default) stretches the last pixel. `repeat` tiles |
| `mipmaps` | `off` (default). `on` stops a picture from sparkling in the distance, for a third more memory |

A material may choose another picture, not another way to read it. A mesh whose pictures are still loading is not
drawn, and the frame counts it. There are no volume or array textures. Noise, or a picture of tiles, does most of
their work.

## A sky

`renderer.DrawSky(material)` covers the view behind everything else. Its vertex stage only hands on the corner:

```hlsl
corner.Position = float4(v.Position.xy, 1, 1);
corner.Tint = v.Tint;
corner.Clip = v.Position.xy;
```

The fragment stage finds the direction it looks in. This is right for a perspective camera anywhere in the world:

```hlsl
float4 far = mul(float4(clip, 0.5, 1), ClipToWorld);
float3 ray = normalize(far.xyz / far.w);
```

With a flat camera every pixel looks the same way: take the same point at depth 0 away from it before normalizing.

## Light above white

In a [bright scene](bright-scenes.md) a shader may return more than 1, and it blooms. `"glow": { "strength": 6 }` in
the material multiplies all of `Tint`. In an ordinary scene everything stops at 1, so a strong orange turns yellow.
Write the shader once; it works in both.

## Two views

Each view has its own camera, light and sky, and a shader gets those of the view it is drawn in:

```csharp
renderer.BeginView(left);
renderer.UseCamera(RenderPass.Scene, firstCamera);
renderer.UseLight(RenderPass.Scene, firstLight);
renderer.DrawSky(firstSky);
// what the first view shows
renderer.BeginView(right);
// the same for the second
```

Views are rectangles in pixels that do not overlap, up to 16. A bright scene given no views of its own uses these.

## Loading and drawing them

For a game. Register the two def types with generated JSON metadata for `ShaderDef` and `MaterialDef`:

```csharp
defTypes.Add<ShaderDef>(ShaderDef.DefType, GameJson.Default);
defTypes.Add<MaterialDef>(PackMaterials.DefType, GameJson.Default);
```

Make the renderer with `new PackArt(packs.Lookup).Open` as its art. Then, between frames on the thread that draws:

```csharp
var load = materials.LoadWithShaders(packs, defTypes, rules, renderer);
if (load.Ok)
{
    materials.Prepare(renderer);
}
```

Each frame:

```csharp
renderer.UseTime(seconds);
if (materials.TryResolve(new NamespacedId("ripple:blue"), out var ripple))
{
    renderer.DrawMesh(mesh, ripple, place, tint);
}
```

`TryResolve` says no until the material's pictures have arrived. Load again to change shaders while the game runs.
**A refused load changes nothing**: the old shaders go on, and `load.Errors` says why.

Change a value between draws with `material.Parameters`: `SetNumber`, `SetColour` (premultiplied) and `SetTexture`.
Each draw keeps the values it was given. Copies of a material share one set.

Keep `seconds` small. A float counts in steps of 1/128 of a second after a day, and motion starts to shake; start
again from 0 where the effect repeats.

## When it does not work

`load.Errors` and the frame report's `shaderRefusals` name the def, the field and the fault. The report also lists
the loaded `shaders`, which pack each came from, and every view with its camera, light and sky.

| You see | Do this |
| --- | --- |
| `compiled TEXCOORD9 to place 5: write [[vk::location(9)]] before it` | Put the location back on every input |
| `partial explicit stage input location assignment` from the compiler | The same: on all inputs, or none |
| `reads TEXCOORD3, which the vertex stage does not write` | Give both stages the same `TEXCOORD` lines, in one order |
| `reads t1, space2, but its shader declares 1 textures` | Add the picture to `defaults`, or fix the register |
| `reads 400 bytes of b1, which holds 336` | Copy `scene.hlsli` again |
| `'scene.hlsli' file not found` from the compiler | Run it in the `shaders` folder or add `-I` |
| Nothing is drawn, and no error | Look at `meshInstancesSkipped`: a picture is missing or still loading |
| Black | No light in the scene, or alpha 0 |

## Keeping it fast

The cost is the pixels covered times the work for each, so a sky costs the same whatever it shows.

- Meshes of one shape that share a material and its values are drawn together, 10,000 in one call. Giving every mesh
  values of its own costs a call each. Use the tint for what differs, or `Place` to vary by position.
- Noise is the dear part. Each layer of it costs about the same, so make the number of layers a value of the shader
  and let the game lower it on a slow card.
- Move work to the vertex stage where the eye will not tell.
- Hash whole numbers, as `noise.hlsli` in the worked example does. `frac(sin(x) * 43758)` gives different noise on different cards.
- What a shader draws never reaches the simulation, so a seed still gives one world.

What the worked examples below cost the graphics card:

| Added to the frame, ms | RTX 3090, 1600x900 | 2560x1440 | Built-in Radeon, 1600x900 | 2560x1440 |
| --- | --- | --- | --- | --- |
| Sky, 5 layers of cloud | 0.12 | 0.30 | 8.0 | 20.6 |
| Sky, 2 layers | 0.07 | 0.18 | 4.4 | 11.4 |
| Rock filling most of the height, 4 layers | 0.12 | 0.28 | 7.4 | 16.1 |
| The same rock, 2 layers | 0.07 | 0.15 | 4.2 | 9.0 |
| Bright scene alone | 0.05 | 0.07 | 0.6 | 1.6 |
| Sky and rock in a bright scene | 0.29 | 0.73 | 16.5 | 38.7 |
| The same, 2 layers each | 0.19 | 0.45 | 9.7 | 22.1 |

The built-in card is a small one, in a desktop processor. Taking it for a modest laptop: at 1600x900 and 60 frames a
second, the whole frame has 16.7 ms. A sky of two layers and one large rock fit. Full detail does not, and neither
does 2560x1440. Each layer of noise over the whole picture costs it about 1.2 ms at 1600x900. So give a modest laptop
two layers or a smaller picture, or paint the clouds into a picture and read that.

## Worked examples

[testpack-sky-and-rock](../../testmods/packs/testpack-sky-and-rock) is a whole pack to read or copy: a sky of hashed
stars and noise clouds, with a hexagon grid that shows only beside the clouds, and a ball that noise turns into a rock
with glowing cracks.

![A starry sky with clouds and a grid, and three rocks, two with glowing cracks](../../work/pack-shaders/pictures/example-bright.png)
