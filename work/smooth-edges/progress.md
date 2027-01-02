# Scene multisampling

`PublicAPI.Unshipped.txt` declares the initial request on `RendererSettings`, the effective count and between-frame setter on `IRenderer` and `Renderer`, and the count used by each `FrameReport`.

The renderer selects the highest count up to the request supported by ordinary colour, available bright colour and the chosen depth format. Targets keep their colour and depth attachments until the count or size changes or the target is disposed. Switching between ordinary and bright scenes reuses both sets. Loaded pack shaders retain their selected bytecode for pipeline changes.

SDL resolves ordinary colour directly. For bright scenes SDL also preserves the individual samples while providing the mean light for bloom. The final shader adds the shared bloom and applies the tone curve to each sample before averaging. Overlays and UI follow at one sample.

The new shader is `BrightResolve.frag.hlsl`. All three forms come from the Shadercross build target; `BrightShow`, built again by the same run, came out byte for byte as committed. If the form is absent or the format lacks graphics storage reads, SDL still resolves colour but very bright edges can saturate. Metal was not run here.

## Measurements

Intel(R) Graphics, Direct3D 12, Release, 1920×1200 offscreen. `SceneSampleTimingTests` draws a full-screen mesh and a moving 300×200 mesh, then repeats with exposure, bloom and tone mapping. Each figure is the median interval between completed frames over five rounds of 100 frames, excluding 24 warm-up frames per round. No presentation or download is timed.

| Samples used | Mesh | Bright |
| ---: | ---: | ---: |
| 1 | 0.154 ms | 0.667 ms |
| 2 | 0.643 ms | 1.380 ms |
| 4 | 0.906 ms | 1.753 ms |
| 8 | 1.472 ms | 2.613 ms |

These measurements were taken after the other tests finished. With competing test processes, 4× rose to 3.462 ms and 5.539 ms. At 2× the scene uses half the sample storage and the bright shader runs half as many tone curves. Coarse bloom can also lower the cost of the blur.

## Checks

All 637 renderer tests passed in Release. A separate Vulkan run passed all 58 selected cases. Both backends produced 0, 64, 127, 191 and 255 across the edge of the 1,000× white disc. Ten frames at 1× matched all 565,000 bytes from the original build on each backend. The mesh lifetime test checks the whole colour at 1× and its exact half at 4× on the half-covered pixel. Its colour is 254 because cards round the half of 255 either way.

With the new forms, on a desktop (RTX 3090): 635 of 637 renderer tests passed in Release on Direct3D 12. The other two were one test's rounding, 128 against 127, which the colour 254 settles; they passed in the quick check after it. 134 of 134 selected cases passed on Vulkan.

The quick check (`scripts/check.ps1`, 29 of 41 test projects) is green on both PCs. The full check was started on the desktop, built, and was stopped by a time limit after an hour and more in its tests, while other programs used the PC. It has no result.

## Cost on a small built-in card

AMD Radeon Graphics with two compute units, 1920×1200, bright scene, medians from `SceneSampleTimingTests` on a PC in use, so about 0.5 ms of noise. "Layers" is how many times the scene covers the whole screen.

| Driver | Layers | 1 sample | 4 samples | Extra |
| --- | ---: | ---: | ---: | ---: |
| Direct3D 12 | 1 | 3.0 to 3.4 ms | 5.7 to 6.2 ms | 2.7 ms |
| Direct3D 12 | 6 | 8.1 to 8.4 ms | 9.9 to 10.5 ms | 1.8 to 2.1 ms |
| Vulkan | 1 | 3.3 to 3.7 ms | 7.0 to 7.8 ms | 3.7 to 4.2 ms |
| Vulkan | 6 | 8.3 to 8.4 ms | 11.6 to 12.1 ms | 3.3 to 3.7 ms |

A quieter run of the same way before it was committed had Vulkan at 3.2 ms and 2.8 ms extra. Before the change Vulkan paid about 10 ms.

The tone curve per sample was not the cause: it is about 0.15 ms. SDL's Vulkan driver moves a texture read as storage to the general layout, and the card unpacks its compressed samples for that, 8 to 10 ms a frame. Direct3D 12 keeps them packed.

**Decision: how Vulkan shows bright edges.** Options: read every sample (right, 10 ms), resolve the light alone (cheap, edges of very bright things turn jagged), or cap each sample with a smallest-value blend, resolve a second time and rebuild the mean of the curve from the two. Chosen: the third, on Vulkan only. `Outlines_WithCappedSamples_LookAsTheyDoWhenEverySampleIsRead` holds it beside the first. Its marks are 1 of 255 in five cases, 4 in one and 10 in one, where three or more surfaces or dim glows share a pixel.

**Decision: four samples stay the default.** Two cost nearly as much on this card (5.9 against 6.3 ms on Vulkan). The engine never lowers the count by itself: a late frame has many causes, and a change makes new pipelines and alters the picture in play. `docs/modding/bright-scenes.md` shows how a game chooses on its loading screen.

Scenes of upright squares on whole pixels ask for one sample: the sample scene, the idle game, the sprite loads and the test mod's floor. Both sample pictures still match their references exactly.

Software drawing on four cores (Mesa in WSL, this PC), before and after the last changes: the idle game's whole pass 502 and 45 s, the test mod's two floor passes 418 and 31 s, the catch-up row 11.4 and 2.6 s. The catch-up row was red on CI because its frames did not finish in the time it is given.

## Left

- The full check on CI, which the owner has to start.
- Vulkan on the small card is a little over the 3 ms aimed for.
- Blending could be turned off for solid engine meshes: 1.1 to 1.7 ms less at six layers. Lit cells and pack shaders may return less than full alpha, so it needs its own look.

## For the reviewer

`PublicAPI.Unshipped.txt`: the setting, the count in use, the setter between frames, and the count in each frame's report.

Test changes: the looping-track memory test waits for a full buffer before both readings, because it could read while two decoders were alive (about 450 KB each); its limit is the same. The example pack's and the bright scene's cost reports and the sprite scenes draw at one sample, as they did before smooth edges. `SceneSampleTimingTests` times each count a card has once, where it timed 1 and 4 twice on a card without 2 and 8. The capped outlines are a new test with a mark for each case.
