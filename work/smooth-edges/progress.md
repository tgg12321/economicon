# Scene multisampling

`PublicAPI.Unshipped.txt` declares the initial request on `RendererSettings`, the effective count and between-frame setter on `IRenderer` and `Renderer`, and the count used by each `FrameReport`.

The renderer selects the highest count up to the request supported by ordinary colour, available bright colour and the chosen depth format. Targets keep their colour and depth attachments until the count or size changes or the target is disposed. Switching between ordinary and bright scenes reuses both sets. Loaded pack shaders retain their selected bytecode for pipeline changes.

SDL resolves ordinary colour directly. For bright scenes SDL also preserves the individual samples while providing the mean light for bloom. The final shader adds the shared bloom and applies the tone curve to each sample before averaging. Overlays and UI follow at one sample.

The new shader is `BrightResolve.frag.hlsl`. All three forms come from the Shadercross build target; `BrightShow`, built again by the same run, came out byte for byte as committed. If the form is absent, SDL still resolves colour but very bright edges can saturate. Metal was not run here.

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

On a small built-in card with two compute units (AMD, Vulkan, 1920×1200), 4× made whole frames of a busy bright scene about 18 ms dearer than 1×. That is far more than on the Intel card above.

The cause was how the samples were read. They were declared as a storage picture, and that card's driver then keeps them uncompressed, whether a shader reads them or not. Declared as an ordinary sampled picture, the same samples give the same colours. `SceneSampleTimingTests` on that card (Vulkan, Release, 1 January 2027, other programs running, three runs each):

| | 1 sample | 4 samples |
| --- | ---: | ---: |
| As a storage picture | 3.1 to 3.7 ms | 13.0 to 25.6 ms |
| As a sampled picture | 3.1 to 3.3 ms | 6.0 to 11.3 ms |

Running the tone curve once where samples are equal changed nothing that could be measured there: 15.5 and 15.2 ms, before this mend. It is kept, since it can only run the curve less often.

Two tests fail on that card with and without this change, by one step of a colour: `ABrightScene_WithNothingDrawnInIt_StillExposesItsBackground` and `SpritesAndLinesOfABrightScene_AreDrawnWithItsMeshes`.

## Left

- The full check.
- The two rounding tests above, on AMD cards.

## For the reviewer

`PublicAPI.Unshipped.txt`: the setting, the count in use, the setter between frames, and the count in each frame's report.
