# Progress: light above white, bloom and one tone curve

## 2026-12-31: how a scene goes above white

**Question.** Which picture format, which blur and which curve, for an engine whose colours are gamma-encoded
8-bit, whose windows can hold several views, and which must stay playable on built-in graphics.

**Picture format: RGBA16F.**
- R11G11B10F is half the size, but has 6, 6 and 5 fraction bits
  ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/direct3d11/floating-point-rules)): coarser than
  8 bits near white, and no alpha, which offscreen pictures need.
- R10G10B10A2 with scaled colours makes every scene shader know the scale and leaves 2 bits of alpha.
- The bloom itself is R11G11B10F, as in Bevy and LearnOpenGL, or RGBA16F where a card cannot draw into it.
  SDL promises neither as a colour target, so the device is asked.

**Blur: a chain of half-size pictures, 5 samples down and 4 up.**

| Engine or source | How |
|---|---|
| [LearnOpenGL, after Call of Duty: Advanced Warfare](https://learnopengl.com/Guest-Articles/2022/Phys.-Based-Bloom) | 13 samples down, 9 up, no threshold |
| [Bevy](https://raw.githubusercontent.com/bevyengine/bevy/release-0.15.0/crates/bevy_core_pipeline/src/bloom/bloom.wgsl) | the same taps, optional threshold, one bloom picture per camera |
| Unity URP ([shader](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.universal/Shaders/PostProcessing/Bloom.shader), [manual](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/post-processing-bloom.html)) | Gaussian, or dual filtering (5 down, 8 up) as the faster one; quarter-size start as a cheaper setting |
| [Godot](https://docs.godotengine.org/en/stable/tutorials/3d/environment_and_post_processing.html) | threshold of 1 by default; a simplified glow on its low-end renderer |

None of them publishes timings, so both were measured here on the built-in card (below). The heavier taps cost
up to 0.1 ms more at 1600x900 and 0.4 to 0.6 ms more at 2560x1440 (one run each), and the lighter ones showed no
blocks in the pictures.

The threshold cuts pixels before they are averaged, so a single bright pixel still glows. The coarse setting cuts
the means of four. Views share one chain of pictures, each in its own rectangle whose edges no neighbour's texel
crosses, so four views take the passes of one.

**Curve: [Khronos PBR Neutral](https://raw.githubusercontent.com/KhronosGroup/ToneMapping/main/PBR_Neutral/README.md)
without its reflection offset.** Colours whose brightest channel is under 0.9 are identical to an ordinary scene;
white itself shows as 0.95, at most 13 of 255 lower. ACES and AgX change every colour, which would make the
switch recolour a whole game.

**Glow: a strength in the material.** No new vertex format. Unlit meshes multiply the colour they already send;
lit ones multiply each cell's own glow through a spare number the vertex shader already received. In a pack it is a
small record (`"glow": { "strength": 6 }`), because the content loader holds no optional numbers and a required
one would break every material written so far.

**On the card, never in the world.** All of it is presentation: nothing is read back, so a seed gives the same
world with it on, off or missing.

## Time on the graphics card

What a frame gains over the same frame drawn ordinarily: medians of interleaved runs, with enough drawn on top that
the card is what the frames wait for. Direct3D 12, `BrightSceneTimingTests`. The built-in card was reached with an
uncommitted change that asks SDL for the low-power device.

| Milliseconds | RTX 3090, 1600x900 | RTX 3090, 2560x1440 | AMD Radeon Graphics built into a Ryzen 9 9950X3D, 1600x900 | the same, 2560x1440 |
|---|---|---|---|---|
| Bright picture and curve alone | 0.02 | 0.04 | 0.75 | 1.65 |
| With coarse bloom | 0.05 | 0.09 | 1.02 | 2.35 |
| With bloom | 0.05 | 0.10 | 1.20 | 2.64 |
| With bloom, four views | 0.06 | 0.10 | 1.16 | 2.58 |

- An earlier run of the same code gave 1.27 for bloom and 1.18 for coarse at 1600x900 on the built-in card, so read
  these to about 0.1 ms.
- **No Intel card was measured.** The built-in AMD one is taken to be weaker than the graphics of a recent Intel
  laptop, which should then need less than its 1.2 ms. An older Intel one may need more. This is an estimate.
- It grows with the number of pixels. Strength 0 saves most, coarse bloom about 0.1 to 0.2 ms at 1600x900. What is
  left is the picture of twice the bytes, and grows with how often the scene draws over itself.
- The first bright frame of a renderer took 7 to 31 ms in a tiny picture on the RTX 3090, and the first at
  2560x1440 another 15 ms. In one earlier run on the built-in card it took 321 ms.

## Off is unchanged

The 25 pictures the render tests save are byte for byte those of the commit before. The UI tests rewrite 18 committed
pictures here with text pixels up to 1 of 255 different; the commit before does exactly the same on this PC, so
they were put back.

## Follow-ups

- Wide, faint bloom over a dark background shows faint 8-bit steps. Dithering in the curve would hide them.
- `EngineShaders` does not list `glow` among the parameters, because that file belongs to the pack-shader work.
- `econ` has no verb that shows a bright scene; the frame report's `brightScene` and `brightPicture` are what an
  agent reads.

## Joining with the pack-shader work

- `ScenePipelines` holds every scene pipeline for one colour format. A pack shader's scene pipelines and a sky
  triangle need one for the ordinary format and one for the bright one, and belong there.
- `MeshPipeline` and `PremultipliedAlphaTarget` now take the colour format.
- The sky is drawn first in the scene pass through `_drawnThrough`, and may return light above 1.
- `MaterialDef`, `MeshMaterial` and `PackMaterials` gain only the glow.
- Both may touch the constants of `MeshLit`: the glow is the y of the vertex shader's `Fraction`.

## Notes for review

- `PublicAPI.Unshipped.txt`: declares the bright scene, its pack fields, the material's glow and the frame report's
  three new values. `IRenderer` gains a method, so anything outside the engine that implements it must add it.
