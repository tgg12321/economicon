# Scene multisampling

`PublicAPI.Unshipped.txt` declares the initial request on `RendererSettings`, the effective count and between-frame setter on `IRenderer` and `Renderer`, and the count used by each `FrameReport`.

The renderer selects the highest count up to the request supported by ordinary colour, available bright colour and the chosen depth format. Targets keep their colour and depth attachments until the count or size changes or the target is disposed. Switching between ordinary and bright scenes reuses both sets. Loaded pack shaders retain their selected bytecode for pipeline changes.

SDL resolves ordinary colour directly. For bright scenes SDL also preserves the individual samples while providing the mean light for bloom. The final shader adds the shared bloom and applies the tone curve to each sample before averaging. Overlays and UI follow at one sample.

The new shader is `BrightResolve.frag.hlsl`. All three forms come from the Shadercross build target; it and `BrightShow`, built again on 2 January 2027, came out byte for byte as committed. Metal was not run here.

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

After the two branches were joined (2 January 2027): the quick check is green (29 of 41 test projects; 50 % of the PC was in use, so its 3 s limit for fast tests was not judged). On the RTX 3090 all 610 fast renderer tests pass on both drivers, and all 30 slow ones but the window tests, which were not run; on Vulkan the slow ones need more than one process (see *Left*). On the AMD card 609 of 611 pass on both, the two being the ones under *Left*. With software drawing on Linux: 611 renderer, 41 interface, 314 host and 246 program tests, all passed.

## Cost on a small built-in card

Four ways to show the samples of a bright scene, in one process, taking turns on the same scenes: nine rounds of 50 frames each, 1920×1200, Release, 2 January 2027, other programs running. Each figure is the median extra cost over one sample. A range is from three runs on Direct3D 12 and two on Vulkan; a first one on Vulkan is left out, because a build ran beside it.

AMD Radeon Graphics (two compute units, shares the PC's memory):

| Driver | Scene | Storage | Beside a sampler | The same, curve only where samples differ | Capped |
| --- | --- | ---: | ---: | ---: | ---: |
| Direct3D 12 | 1 layer | 2.1 to 2.3 ms | 2.0 to 2.3 ms | 2.0 to 2.5 ms | 2.9 to 3.2 ms |
| Direct3D 12 | 6 layers | 4.6 to 5.8 ms | 4.7 to 5.2 ms | 4.9 to 5.5 ms | 4.8 to 7.4 ms |
| Direct3D 12 | 1,500 small bright discs | 2.8 to 3.3 ms | 2.9 to 3.3 ms | 2.7 to 3.1 ms | 3.7 to 4.1 ms |
| Vulkan | 1 layer | 10.3 to 10.5 ms | 3.3 to 4.0 ms | 3.8 to 4.0 ms | 5.0 to 5.3 ms |
| Vulkan | 6 layers | 16.0 to 18.0 ms | 7.8 to 8.7 ms | 9.0 to 9.8 ms | 10.5 to 11.2 ms |
| Vulkan | 1,500 small bright discs | 11.8 to 12.5 ms | 5.5 to 5.6 ms | 5.4 to 5.5 ms | 6.5 to 7.2 ms |

RTX 3090, one run: every way costs 0.03 to 0.31 ms on both drivers, with noise as large as the differences. At 3840×2400 capping cost more than a sampler in all six rows (0.35 to 1.15 ms against 0.22 to 0.74 ms).

Pictures: the first three agree in every byte on both cards and drivers. Capping is up to 28 of 255 off where bright things overlap in bloom; 1.2 % of the bytes of the disc scene are more than 1 off.

Memory of one 1920×1200 target, from the system's counter for the process, one process each:

| Card, driver | 1 sample | 4 samples, read | 4 samples, capped |
| --- | ---: | ---: | ---: |
| AMD, Direct3D 12 | 60 MB | 165 MB | 184 MB |
| RTX 3090, Direct3D 12 | 58 MB | 161 MB | 180 MB |
| AMD, Vulkan | 11 MB | 230 MB | 230 MB |
| RTX 3090, Vulkan | 11 MB | 229 MB | 229 MB |

SDL takes Vulkan memory in large blocks, so that column hides the difference: capping needs one more picture of 18 MB there too.

**Decision: every sample is read, by one shader.** It is the cheapest and the exact one. Capping is gone, with its two shaders. What differs by driver is only how the samples are bound:

- As storage on Direct3D 12 and Metal. SDL's own checks allow a shader to read several samples only so. On Direct3D 12 it costs the same as beside a sampler.
- Beside a sampler on Vulkan. SDL moves storage to the general layout, for which the small card unpacks the samples: 6 to 9 ms more a frame. SDL's checks refuse this binding, but they run only with the driver diagnostics on (`MERCATOR_GPU_DIAGNOSTICS`); then Vulkan binds them as storage too and is slower. `ABrightSceneOfFourSamples_KeepsSdlsRulesAndLooksTheSame` holds both, and goes red if a new SDL draws it differently.

Running the curve only where samples differ gained up to 0.3 ms on Direct3D 12 in two scenes and lost about 1 ms on Vulkan in the third, so the shorter shader stays.

The code as committed, `SceneSampleTimingTests`, two runs on the AMD card:

| Driver | 1 sample | 2 samples | 4 samples | 8 samples |
| --- | ---: | ---: | ---: | ---: |
| Direct3D 12 | 2.4 ms | 4.0 ms | 4.5 ms | 5.6 ms |
| Vulkan | 2.6 ms | 4.3 ms | 6.8 to 7.4 ms | 12.0 to 12.2 ms |

**Other built-in graphics.** The Intel figures under *Measurements* are for the storage binding on Direct3D 12, which is what runs there now: 1.1 ms for four samples. Intel on Vulkan was not measured. By reasoning, unpacked, a frame of one layer at four samples writes 74 MB of light and 37 MB of depth, reads the light twice (once for bloom, once to show it) and writes its 18 MB mean: some 275 MB, or 17 GB a second at 60 frames. Two channels of DDR4-3200 carry 51 GB a second for the whole PC. Cards keep equal samples packed, so most frames move far less. Capping would add about 200 MB a frame unpacked. At one sample the same frame moves about 50 MB.

**Decision: four samples stay the default.** Two save 0.5 ms on this card on Direct3D 12 and about 2.7 ms on Vulkan, for rougher edges. The engine never lowers the count by itself: a late frame has many causes, and a change makes new pipelines and alters the picture in play. `docs/modding/bright-scenes.md` shows how a game chooses on its loading screen.

Scenes of upright squares on whole pixels ask for one sample: the sample scene, the idle game, the sprite loads and the test mod's floor. Both sample pictures still match their references exactly.

Software drawing on four cores (Mesa in WSL, this PC), before and after the last changes: the idle game's whole pass 502 and 45 s, the test mod's two floor passes 418 and 31 s, the catch-up row 11.4 and 2.6 s. The catch-up row was red on CI because its frames did not finish in the time it is given.

## Left

- The full check on CI, which the owner has to start.
- Vulkan on the small card is over the 3 ms aimed for: about 4.4 ms.
- Two tests are one step of a colour off on the AMD card, on both drivers, with and without this work: `ABrightScene_WithNothingDrawnInIt_StillExposesItsBackground` and `SpritesAndLinesOfABrightScene_AreDrawnWithItsMeshes`.
- SDL could be asked to allow several samples beside a sampler, or to read them in the layout that keeps them packed.
- Blending could be turned off for solid engine meshes: 1.1 to 1.7 ms less at six layers. Lit cells and pack shaders may return less than full alpha, so it needs its own look.

## The crash of the slow Vulkan tests

On the RTX 3090 with Vulkan, the slow renderer tests run in one process ended in an access violation after 10 to 20 tests, before smooth edges too. The fault is in NVIDIA's driver (621.40), and it takes many graphics devices in one process on a busy PC.

- The driver starts worker threads with every device. One of them runs below normal priority. Its start record comes from memory the driver does not clear, and two bytes in it (0xC0 and 0xC1) decide whether destroying the device waits for the thread. Left over from a freed shader or pipeline, they make the driver free the record at once.
- A thread the busy processors have not yet run then starts on the freed record: `nvoglv64.dll+0xA3B745`, or a jump to whatever the record holds by then. The crash comes one or more devices later.
- Shown without the engine: SDL alone, making a device and a few thousand small shaders with a long debug string, freeing them and destroying the device, over and over. It dies at the same address after 6 to 9 devices with the agents' processors full. The record reads `5A 5A`, the shader's text, where the two bytes are. With 8 s before each destroy it made 6 devices without a crash, too few to prove much by itself.
- No validation layers are on this PC, so SDL's debug mode only said that it found none.

`App` now waits, on Vulkan, until every thread of the process has begun before it destroys the device. With the same wait, the SDL program made 10 and 12 devices without a crash, and all 43 slow renderer tests, the window tests among them, pass in one process on both drivers.

With the processors full the wait was mostly 5 s, at most 11 s; a quiet PC was not measured. The driver waited as long by itself whenever the two bytes happened to be zero.

A game makes one device and keeps it: changing scenes, sizes, samples and renderers starts no driver thread. 32 rounds of that on Vulkan and 16 on Direct3D 12, 50 s each, kept their threads and handles level. A game that uses the driver without `App` stays clear by keeping its device for the whole run.

Each device also leaves about three handles open in the driver, which one device a run does not notice.

## For the reviewer

`PublicAPI.Unshipped.txt`: the setting, the count in use, the setter between frames, and the count in each frame's report.

Test changes: the looping-track memory test waits for a full buffer before both readings, because it could read while two decoders were alive (about 450 KB each); its limit is the same. The example pack's and the bright scene's cost reports and the sprite scenes draw at one sample, as they did before smooth edges. `SceneSampleTimingTests` times each count a card has once, where it timed 1 and 4 twice on a card without 2 and 8. `BrightOutlines_ShowTheMeanOfWhatEachSampleShows` holds the picture at four samples against the mean of four pictures at one sample, each moved to where a sample lies, within one step of 255.
