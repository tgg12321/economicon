# Scene multisampling

`PublicAPI.Unshipped.txt` declares the initial request on `RendererSettings`, the effective count and between-frame setter on `IRenderer` and `Renderer`, and the count used by each `FrameReport`.

The renderer selects the highest count up to the request supported by ordinary colour, available bright colour and the chosen depth format. Targets keep their colour and depth attachments until the count or size changes or the target is disposed. Switching between ordinary and bright scenes reuses both sets. Loaded pack shaders retain their selected bytecode for pipeline changes.

SDL resolves ordinary colour directly. For bright scenes SDL also preserves the individual samples while providing the mean light for bloom. The final shader adds the shared bloom and applies the tone curve to each sample before averaging. Overlays and UI follow at one sample.

The new shader is `BrightResolve.frag.hlsl`. DXIL was compiled locally with DXC. The SPIR-V and Metal forms were adapted from the compiled bright display shader. Use the existing Shadercross build target to regenerate all three. If the form is absent or the format lacks graphics storage reads, SDL still resolves colour but very bright edges can saturate. Metal was not run here.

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

All 637 renderer tests passed in Release. A separate Vulkan run passed all 58 selected cases. Both backends produced 0, 64, 127, 191 and 255 across the edge of the 1,000× white disc. Ten frames at 1× matched all 565,000 bytes from the original build on each backend. The mesh lifetime test retains the 255 check at 1× and checks 128 at 4× on the half-covered pixel.

The quick check (`scripts/check.ps1`, 29 of 41 test projects) is green on a laptop with Intel graphics.

## Left

- Make the three compiled forms of `BrightResolve.frag` with Shadercross. Until then the SPIR-V and Metal forms are hand-adapted.
- The full check.

## For the reviewer

`PublicAPI.Unshipped.txt`: the setting, the count in use, the setter between frames, and the count in each frame's report.
