# Bright scenes: light above white, bloom and the tone curve

An ordinary scene stops at white. A bright scene holds light many times brighter, lets what is above a threshold
spill over its surroundings, and brings the result to the screen with one curve. Overlays and the interface are
drawn afterwards and keep their exact colours. A frame that does not ask for it is drawn as it always was.

## The look lives in a pack

```json
[
  {
    "type": "engine:bright-scene",
    "id": "sky:dusk",
    "add": {
      "exposure": 1,
      "bloomThreshold": 1,
      "bloomStrength": 0.35,
      "bloomWidth": 0.15,
      "coarseBloom": false
    }
  }
]
```

| Field | Meaning |
|-------|---------|
| `exposure` | What the scene's light is multiplied by first. Above 0. |
| `bloomThreshold` | How bright the brightest channel must be before its excess glows. 1 is white. |
| `bloomStrength` | How much of the excess spills over. At 0 no bloom is drawn or paid for. |
| `bloomWidth` | About how far the faintest of it reaches, as a fraction of the view's height, up to 1. |
| `coarseBloom` | Starts the blur at a quarter of the picture's size instead of half. A little cheaper. |

A game registers `BrightSceneDef` under `PackBrightScenes.DefType`, passes `PackBrightScenes.Load` to its content
load, and asks for the scene each frame. Another pack patches any field like those of any other def.

```csharp
if (brightScenes.TryResolve(new NamespacedId("sky:dusk"), out var look))
{
    renderer.UseBrightScene(look with { CoarseBloom = player.PrefersSpeed });
}
```

## What shines

A mesh material's `glow` multiplies the light it gives out, up to 1000:

```json
{ "shader": "engine:mesh", "colour": [255, 90, 20, 255], "opacity": 1, "glow": { "strength": 6 } }
```

On `engine:mesh` and `engine:mesh-textured` it multiplies the whole colour. On `engine:mesh-lit` it multiplies each
cell's own glow, so sunlight alone never passes white. In an ordinary scene everything still stops at white.

## Smooth outlines

A scene takes several samples of every pixel, so the outlines of meshes, lines and skies are smooth, also where
something very bright meets the dark. `RendererSettings.SamplesPerPixel` asks for 1, 2, 4 (the default) or 8, and a
card that cannot do that many takes the next lower count. `SetSamplesPerPixel` changes it between frames, and
`samplesPerPixel` in the frame report says what was used. Overlays and the interface always take one.

At 1920x1200 four samples cost a small built-in card about 2 ms on Direct3D 12 and 4 to 5 ms on Vulkan, about
twice that where the scene covers the screen many times over, and a strong card next to nothing. Two save little on
Direct3D 12 and more than half on Vulkan. Scenes of upright sprites alone gain nothing from more than one.

The engine never lowers the count by itself: a frame can be late for many reasons, and a picture that changes its
outlines during play is worse than either. A game can choose on its loading screen, and keep the answer as the
player's setting:

```csharp
// The last of some 60 frames of the real scene, drawn without waiting for the display.
if (report.FrameTime > longestFrame)
{
    renderer.SetSamplesPerPixel(1);
}
```

The change makes new pipelines, so it can take longer than a frame.

## Several views in one window

Pass the rectangles of the views, and the bloom of one never reaches its neighbour. They must not overlap. More
views cost no more.

```csharp
renderer.UseBrightScene(look, [left, right]);
```

A frame whose scene is split with `BeginView` ([two views](pack-shaders.md#two-views)) needs no rectangles here.

## Before the first one

The first bright frame of a renderer makes its pipelines, and the first at a new size makes its pictures; either
can take longer than a frame. Call `UseBrightScene` on the loading screen's frames too, even while their scene is
empty: everything is then made before play, and the first frame of it costs what every other does. Keep the scene
bright afterwards, because an ordinary scene gives the pictures back.

A graphics card that cannot draw into the picture format gets ordinary scenes and one warning in the log. The
frame report's `brightScene` and `brightPicture` are then null.
