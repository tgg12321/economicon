# Progress

## 2026-12-21 UTC - Planned 8 tasks

Base f8196d49 merges frame pacing. Existing sprite HLSL and target passes in
Economicon.Render supply the pipeline. TextureUploads carries staging blocks
to slot retirement. Mesh traffic must share its allowance. Material currently
holds only a filter. Use the existing M3 registry and ContentLookup through
PackArt, without a headless reference to Render. Preserve the frame completion
IDs in FramePass. The prior full engine gate on equivalent code ran in 872.6 s
(3ad19e0e, work/m4-frame-pacing/progress.md). The last Linux art test needed
one unchanged rerun after only 92 textures arrived in 1000 frames. Watch it
closely in T2. Full PR and rerun passed. Q1 has no implementation dependency.

### Decision: How do indexed shapes reach the GPU and keep the closest surface? (T1, 2026-12-21)

**Options:** Sprite.vert generates four corners from vertex IDs with z=0 and Sprite.frag samples
a texture. Reusing them unchanged cannot address arbitrary positions or depths. A dedicated
solid vertex/fragment pair reads position plus four matrix rows and tint, then multiplies tint
by one fragment uniform per material. A separate texture variant can add UVs and sampling in T4
without binding a placeholder texture here. Expanding the 3,000 corners of each instance into
32-byte vertices would write 960 MB/frame. Sharing 546 vertices and 3,000 uint indices costs
29,472 bytes once plus 800,000 bytes/frame for 10,000 matrices and tints. An affine-only 3x4
matrix saves 160,000 bytes/frame but cannot represent general clip transforms.
Without depth writes the second square incorrectly wins the centre pixel (red 0 instead of 255
when I switched enable_depth_write off). SDL guarantees D16 everywhere. Either D24 or D32
needs a support query and routing the chosen format through pipeline creation.

**Sources:** Compare Sprite.vert/frag.hlsl and Mesh.vert/frag.hlsl, and repeat the pixel test
below with depth writes on and off. Checked [SDL_gpu.h, lines 744-752](https://github.com/libsdl-org/SDL/blob/release-3.4.22/include/SDL3/SDL_gpu.h#L744-L752)
in the 3.4.22 development kit. Rebuilt shadercross from the exact m4-gpu-spike T9 pins and
commands (including both SHA-256 checks), then ran the Render project's CompileShaders command
on each Mesh HLSL file for dxil, spv and msl. Inspected Metal inputs 0 through 5 and fragment
buffer 0. CompiledShader and the shader creation routine shared with SpriteQueue load the
embedded forms. No game-time compiler or mod shader.

**Chosen:** Indexed triangle list, 32-byte interleaved position/normal/UV, instance-rate 80-byte
row-vector transform and tint, material colour per draw. Shift the instance binding for each
batch. D16 on demand on the offscreen colour target (also the window's backing picture), clear
1, nearer or equal passes, opaque writes, discard after scene. This permits later equal-depth
submissions to win. D16 quantizes very close depths. T3 should test mixed ordering and use
depth tests without writes for transparent content, with overlays/UI outside scene depth.
The spike issues a separate pass through FrameCommands before EndFrame for isolated pixels.
T3 should fold it into Fill and retire that test seam. T2 must use shared bounded staging for
geometry and reserve whole-stream cycling for per-frame instances. No file parsing or extension
is involved, and Q1 stays independent.

### Release probe (T1, 2026-12-21)

Offscreen 2560x1440, two frames in flight on NVIDIA GeForce RTX 3090 / direct3d12.
100 warmups, then 1,000 consecutive fence intervals from CompletedFrameTime, including final
drain. Median (lower middle) 0.9448 ms, p99 2.6207 ms, maximum 4.1174 ms. Last readback
2,944,000 opaque pixels. Each of 100 x 100 moving squares uses 25 x 20 cells, two indexed
triangles per cell, 10 million triangles per frame. Four draws each change the material uniform
for 2,500 instances. Subpixel triangles and limited overdraw make this sensitive to GPU geometry
throughput. The run omits sorting, prepared materials, concurrent uploads and allocation checks.
No baseline changes. T7/T8 measure the integrated paths.

<details>
<summary>Reproduce at the T1 commit</summary>

Copy the source below to tests/Economicon.Render.Tests/MeshProbe.cs only for this local run.
Use `dotnet test tests/Economicon.Render.Tests -c Release --filter FullyQualifiedName~MeshProbe --logger "console;verbosity=detailed"`.

```csharp
// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using static SDL.SDL3;

namespace Economicon.Render.Tests;

[NonParallelizable]
public class MeshProbe
{
    private static void Grid(MeshVertex[] points, uint[] elements)
    {
        var next = 0;
        for (uint y = 0; y <= 20; y++)
        {
            for (uint x = 0; x <= 25; x++)
            {
                var i = y * 26 + x;
                var uv = new Vector2(x / 25f, y / 20f);
                points[i] = new(new Vector3(uv - new Vector2(0.5f), 0), Vector3.UnitZ, uv);
                if (x < 25 && y < 20)
                {
                    elements[next++] = i;
                    elements[next++] = i + 1;
                    elements[next++] = i + 27;
                    elements[next++] = i;
                    elements[next++] = i + 27;
                    elements[next++] = i + 26;
                }
            }
        }
    }

    private static void Move(MeshInstance[] records, int frame)
    {
        var delta = 0.0008f * MathF.Sin(frame * 0.1f);
        for (var i = 0; i < records.Length; i++)
        {
            var transform = Matrix4x4.CreateScale(0.018f, 0.018f, 1);
            transform.Translation = new Vector3(i % 100 * 0.02f - 0.99f + delta, i / 100 * 0.02f - 0.99f, 0.5f);
            records[i] = new(transform, Vector4.One);
        }
    }

    [Test]
    [Category("Slow")]
    public unsafe void Measure()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 1, 65536), log);
        using var target = renderer.CreateOffscreenTarget(2560, 1440);
        using var pipeline = new MeshPipeline(app);
        using var vertices = new MeshBuffer<MeshVertex>(app, 546);
        using var indices = new MeshBuffer<uint>(app, 3000);
        using var instances = new MeshBuffer<MeshInstance>(app, 10000);
        var records = new MeshInstance[10000];
        var points = new MeshVertex[546];
        var elements = new uint[3000];
        Grid(points, elements);
        Vector4[] colours = [new(1, 0, 0, 1), new(0, 1, 0, 1), new(0, 0, 1, 1), Vector4.One];
        var times = new double[1100];
        var next = 0;
        for (var frame = 0; frame < times.Length; frame++)
        {
            renderer.BeginFrame(target, default, clears: 1);
            var commands = renderer.FrameCommands;
            if (frame == 0)
            {
                vertices.Upload(commands, points);
                indices.Upload(commands, elements);
            }

            Move(records, frame);
            instances.Upload(commands, records);
            var pass = target.BeginScene(commands);
            for (uint group = 0; group < 4; group++)
            {
                pipeline.Draw(commands, pass, vertices, indices, instances, group * 2500, 2500, colours[group]);
            }

            SDL_EndGPURenderPass(pass);
            var report = renderer.EndFrame();
            while (next < report.CompletedFrame)
            {
                times[next++] = renderer.CompletedFrameTime(next).TotalMilliseconds;
            }
        }

        renderer.WaitForSubmittedFrames();
        while (next < times.Length)
        {
            times[next++] = renderer.CompletedFrameTime(next).TotalMilliseconds;
        }

        Inspect(app, target, times[100..]);
    }

    private static void Inspect(App app, OffscreenTarget target, double[] times)
    {
        var picture = new byte[2560 * 1440 * 4];
        target.ReadPixels(picture);
        var covered = 0;
        for (var i = 3; i < picture.Length; i += 4)
        {
            covered += picture[i] == 255 ? 1 : 0;
        }

        Array.Sort(times);
        TestContext.Out.WriteLine($"{app.GpuDevice} {app.GpuBackend} median {times[499]} p99 {times[989]} max {times[^1]} covered {covered}");
        Assert.That(covered, Is.GreaterThan(2500000));
    }
}
```

</details>

## 2026-12-21 UTC - T1 passed

IndexedInstances_KeepTheNearColourWhereTransformedSquaresOverlap failed first on the empty
target (expected 255, was 0). One indexed draw now gives exact red, red and green across
the two squares. The yellow material removes the blue component from both instance tints.
The targeted test passed in 380 ms. Inspected the GPU readbacks through the renderer because
the public scene and CLI arrive later. Local fast check GREEN in 49.1s. Initial orientation
hit a 5.3 s CLI help test, then passed unchanged in 43.0s. No checks or budgets changed.
Keep shadercross output byte-for-byte, including the trailing empty line in each Metal file.
Other backends await CI. The decision and reproducible early measurement above cover A1.

### Decision: sharing the staging blocks and publishing geometry (T2, 2026-12-21)
**Options:** Mesh-first drained 16 full vertex chunks ahead of a waiting atlas row in the priority
experiment (progress assertion failed at frame 9). A fixed half allowance cannot fit a maximum-width
16,384-byte texture row at the minimum budget. Alternating whole blocks lets either queue use all
idle capacity. Borrowing arrays through upload saves one snapshot but extends ownership across frames.
Overwriting in place would mix streams or make the mesh disappear during the 17 chunks.
**Sources:** MeshUploadTests.SharedAllowance_RetriesCancelledUploadsAndAdvancesAtlasTextureAndMeshes
on this branch with mesh priority forced, then restored. TextureUploads, Renderer settings validation and
TextDrawer's WriteTexture path. Updates_OnlyCompletePairsChangeTheDrawnTriangle on the local GPU.
**Chosen:** Alternate blocks between two FIFO queues in the existing worker, using one byte counter,
retry batch and slot fences. Snapshot finite attributes and checked uint indices off-frame. Allocate
a fresh pair sized to actual counts within caller limits and signed byte-span sizes. This costs up to
two GPU versions per handle but keeps the last complete one drawable. One outstanding request per
handle. SDL releases retired buffers when safe. See A2 for lifetime.

## 2026-12-21 UTC - T2 passed

Validation first accepted all 11 bad inputs. The initial readback test expected pending true and got
false. Removing the staging copy lost the normal (expected UnitY, got zero) and changed the lit pixel
from 255 to 0. All five MeshUploadTests now pass. Inspected real 32x32 T1 pipeline readback through
the public handle: skipped before readiness, white on the right, still white during replacement,
clear after collapsing a vertex, then white on the left after changing indices. Public scene draws
and CLI inspection follow in T3 and T7. Held preparation allowed eight measured frames at zero bytes.
The mixed test retried a cancelled submission, moved exactly 278,712 bytes with a 16,384-byte cap,
completed a glyph atlas row write and texture while geometry remained pending and measured zero
frame allocations. Also exercised three submissions and shutdown with unfinished staging.
PublicAPI.Unshipped.txt declares the renderer factory and mesh update, readiness and disposal contract.
T3: use Mesh.Owner and Mesh.Current as the per-draw complete pair, skip null and count that skip.
FrameReport.UploadedBytes includes both kinds. Split out mesh counters when extending reports.
Guard initially flagged 412 lines. Split out GPU copy recording. Fast check GREEN in 36.3s.

### Decision: scene order and camera (T3, 2026-12-21)
**Options:** Group by pipeline or material for fewer switches, or share SpriteOrder and only merge
neighbours. Moving meshes ahead of the equal-key text changed 8 of 8 top-row pixels. Disabling
sprite depth turned a near red pixel blue. Depth writes on translucent content would hide a later
layer behind it. The shared order still drew 32 compatible instances in one call at 0 warmed bytes.
**Sources:** Local MeshSceneTests, MeshScene_WindowClearsAndResizesDepth and
MeshScene_GlyphsSpritesAndMeshesRespectKeysTiesAndPasses, including runs with depth disabled
and mesh keys offset by -100. Inspected PassCameras, SpriteOrder and T1 BeginScene.
**Chosen:** One stable signed-key sort, ties by submission. Gather dense streams using signed slots.
Batch adjacent identical version, material and depth-write state. Row-vector local transform then
the same +Y down scene camera as sprites, with Z untouched. D16 cleared to 1 each scene, less or
equal, write only for opaque meshes. Premultiplied translucent layers and sprites test only, so
submit after solids back to front. Scene sprites and glyphs at .5. No depth outside Scene.
WindowTarget replaces its offscreen picture and depth together. Pending count snapshots before
submission, mesh bytes include staged geometry only and are part of UploadedBytes.

## 2026-12-21 UTC - T3 passed

Initial test failed CS1061 for DrawMesh and mesh report fields. With mesh depth disabled the resized
window test expected red 200 and got 255. All three focused tests above now pass, including the slow
window test. Inspected real readbacks through the public renderer on the window and offscreen targets:
near wins in either order, no stale depth, half red over blue gives (128,0,127,255), and overlays
and UI cover the scene. MixedScene_OrdersInstancesAndClearsDepth checks 152 uploaded mesh bytes,
pending and skipped counts, frame and scene JSON, two distinct material pixels, 32 instances in
one draw and zero allocated bytes over 16 warmed frames. CLI mesh scenario follows in T7.
PublicAPI.Unshipped.txt declares DrawMesh, MeshMaterial, instance capacity and counters.
T4 can extend MeshMaterial and SpriteQueue.Meshes batch equality. Treat possibly transparent
textures as non-writing unless opacity is proven. Regenerated Sprite.vert forms via T1 shadercross.
Fast check GREEN in 33.9s.

### Decision: Which shader inputs belong to a material? (T4, 2026-12-21)
**Options:** A single textured shader would need a white texture and sampler binding even for
solid shapes. Separate compiled variants keep solids at six attributes and zero samplers. The
textured path uses seven attributes and one sampler. A wider sprite Material would add mesh state
to every sprite batch key, though its only setting today is the sampler filter.
**Sources:** Inspected Sprite.frag.hlsl, Mesh.frag.hlsl, MeshTextured.frag.msl and SpriteQueue.
PreparedMesh_SamplesUvsAndSeparatesMaterials measured three draws for three parameter sets and
0 bytes allocated over 16 frames including lookup. The unsampled path returned (128,128,255,255)
where the textured path returned (128,0,0,255).
**Chosen:** Leave sprite Material and text callers unchanged. Expose engine:sprite (texture and
colour), engine:mesh (colour and numeric opacity), engine:mesh-textured (both plus texture).
EngineShaders resolves exact NamespacedIds. MeshMaterial stores the prepared texture reference,
premultiplied colour and finite opacity [0,1]. Scale all four channels once per batch. Multiply
by premultiplied instance tint and, when present, point-clamped premultiplied texel. Existing
source + destination times remaining alpha blending applies. Textured meshes only test depth.
Record equality separates texture, colour and opacity. T5 can resolve an ArtTexture and use
its Loaded texture when ready, skipping unresolved draws before a missing texture could mean solid.

## 2026-12-21 UTC - T4 passed

Initial red CS0103 for EngineShaders and CS1729 for MeshMaterial, then the pixel mismatch above.
ShaderListing_ResolvesEachTypedParameter parses and resolves every JSON entry. Also passed
PreparedMesh_RequiresUnitOpacity and the readback test above. Inspected public offscreen pixels
on either side of the texel boundary (red 128, then green 128) and the white texture with combined
tints and opacity (64,64,128,128). Used 128/255 to avoid a half-byte rounding tie. Generated all
three backend forms with T1 shadercross, retaining its trailing blank lines in Metal output.
Render/PublicAPI.Unshipped.txt declares the typed listing and extended MeshMaterial.
The architecture check rejected five static fields. A reusable EngineShaders instance now owns
the listing and its lookup data. Construct it off-frame, alongside material preparation.
Fast check GREEN in 47.9s.

### Decision: How do packs describe a mesh material? (T5, 2026-12-21)
**Options:** A free-form parameter map would need its own binder. M3 supports named fields,
ordered lists of whole numbers, Fixed64 and strings. Its existing binder handles unknown fields,
type errors and missing required fields, retaining the def ID and field in ContentError.Ids.
**Sources:** DefTypeRegistry.ReasonAFieldTypeCannotBind, DefFieldType, DefBinding.Fault and the
12 PackMaterialTests cases. The first gate found 6 generated static fields in Render and an extra
Sim reference in Render.Tests. The host registration pattern used by InputBindingDef passed both guards.
**Chosen:** The host registers MaterialDef with generated metadata under engine:material,
passes PackMaterials.Load to ContentLoad.Of and calls Prepare on a worker after a successful load.
Example add body: `{"shader":"engine:mesh-textured","colour":[128,255,255,255],"opacity":1,"texture":"paint:red"}`.
The engine:mesh variant forbids texture. Both require straight RGBA bytes and opacity from 0 to 1.
Preparation premultiplies RGB with nearest-byte rounding and queues IDs through renderer.LoadTexture
with PackArt. TryResolve skips pending and failed textures until GPU readiness. Failure returns the
original exception. A solid fallback could hide geometry through holes. No headless references changed.

## 2026-12-21 UTC - T5 passed

Red CS0246 PackMaterials, then CS1061 Prepare, Failure and TryResolve. InvalidMaterial_NamesItsSource
checks nine faults by structured ID, pack, file and line. InvalidPatch_NamesTheModField identified
mod/defs/change.json line 3. PackTexture_NeverBlocksFrames completed two frames during a held read,
preserved the bad PNG source paint/art/paint/red.png and skipped its draw. Inspected the public
offscreen target centre pixel (128,0,0,255) after a mod halved red over a white material and a
generated red PNG removed green and blue. Sixteen warmed lookup and draw frames allocated 0 bytes.
Render/PublicAPI.Unshipped.txt declares the host def and the load, preparation and lookup surface.
Fast check GREEN in 42.6s for registration and GREEN in 56.2s for T5.

## 2026-12-21 UTC - T6 passed

Red CS0246 FencePosts and Run_OnASmallTarget missing the fourth pixel check. ModPosts_ChangeShapeAndUseBothPackMaterials
then caught the preceding shape at (3,0) because upload completion can occur after submission.
Checking readiness before drawing proved all 128 pixels each time. Two short posts in one draw used
the patched (10,80,200,255), then two tall posts used the added textured material (180,0,0,255)
through PackArt. Checked both shader IDs. TestMod.Presentation/PublicAPI.Unshipped.txt declares
the mod's generated posts and their public drawing, update and shader inspection API.

All 36 PresentationArchitectureTests passed including public access and headless boundaries.
Chose RenderSmoke over a new CI step because all three OS jobs run it and Linux compares NativeAOT
and JIT hashes. The installed ILLink targets inherit TreatWarningsAsErrors=true and trim warning
suppression is false. Inspected win-x64 Release NativeAOT and JIT reports on RTX 3090 Direct3D 12.
All four hashes matched, generated mesh instances c60ba626ebd21c4e with 0 wrong of 3,686,400.
Repeated publish and run under Enter-AgentJob after a concurrent job admission error.
Fast check GREEN in 37.8s. Hosted results remain for the final gate.

### Decision: How should the mesh test draw and measure each frame? (T7, 2026-12-21)

**Options:** The T1 row grid reuses vertices along a row. Five-by-five groups keep adjacent
rows close too. With two frames in flight, opaque row order measured 1.6224/4.7985/17.0969 ms,
grouped 1.6720/4.5750/16.4135 ms. Grouping alone did not resolve hitches. Three frames in flight
on the grouped version measured 0.9788/2.3604/25.4401 ms immediately after build, then
0.9785/2.2599/3.0664 ms independently. The renderer default stays unchanged.
**Sources:** Local RTX 3090 Direct3D 12 Release experiments below, FramePass.Collect and
RendererSettings. T1's 25 x 20 cells give 546 vertices and 3,000 indices.
**Chosen:** Grouped grid, three frames in flight for throughput, four opaque materials for
depth writes. Curved leaf edges stay separated even at the tips. One degree of rotation per frame
composed with each initial angle changes all 10,000 transforms including wraparound. Submit by
material in four calls. Reject any incomplete frame. Use FramePass like text-load for completed
fence intervals and final drain. Use FrameReport for counters and serialize after measuring.

## 2026-12-21 UTC - T7 measurements

Red CS0246 MeshLoad, then missing scene sprite for depth. MovingAndReportingTheSceneAllocatesNothing
measures 10 complete ticks after five warmups. Moved setup to the fixture like TextLoadTests after
a 4s device startup tripped the fast gate. MeshLoadReportsCompletedFramesAndFourMaterials runs
the CLI with a shortened real scene and checks JSON including GPU identity, timings, hitches,
completed frame, allocation, ordered passes and mesh counters. Both tests passed in 487 ms.
Renamed the suite membership test because it now includes the mesh workload and retained
the other three scenarios. Baselines file adds only presentation:mesh-load.

Under Enter-AgentJob, dotnet build -c Release src/Economicon.Cli, then
`src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --only presentation:mesh-load --json --pictures artifacts/mesh-load --record`.
RTX 3090 Direct3D 12, Ryzen 9 9950X3D cores 16-31. Offscreen 2560x1440, 60 warmups then
1,001 measured. 10,610,000 instances over 1,061 ticks, 10 million triangles per frame.
Five accepted median/p99/max ms samples with zero hitches and zero bytes, limits 3/6.9/13.9:
0.9785/2.2599/3.0664, 0.9810/2.3255/11.4044, 0.9810/2.4302/3.3713,
0.9809/2.4371/9.5854, 0.9812/2.3510/7.0313. CLI baseline 0.9810/2.3510/7.0313.
Misses remain relevant on this active desktop. Earlier two-frame variants peaked at
13.9794 to 39.9618 ms, 600 warmups still peaked at 14.4887 and Vulkan at 32.2091.
Three-frame recording also rejected 16.6929 and 17.2532 ms maxima. Remeasured separately
without the build running per busy-PC rule. Keep checking spikes at final quiet gate.

Inspected artifacts/mesh-load/presentation-mesh-load.png. Narrow upright and broad angled
leaves form blue, teal, gold and coral waves across the frame. The white horizontal scene line
breaks behind near leaves. Four white overlay brackets surround the central gold patch.
Last report 1062 completed of 1062 submitted including setup, 10,000 drawn, zero skipped,
four mesh batches and calls, zero pending or uploaded mesh bytes, one scene sprite and eight overlay sprites.
Fast check GREEN in 44.5s. Independent replay without --record passed the baseline at 0.9819/2.4715/3.6892 ms, 0 hitches, 0 bytes. T7 passed.

## 2026-12-21 UTC - T8 upload benchmark and consumer checks

Red Scenarios_OfThePresentationSuite_IncludeInputMeshesAndBothTextScenes expected
presentation:mesh-upload and got presentation:text-load at index 2. Green after
registering the companion. Fast check GREEN in 46.5s. No new guard notes or API changes.
Under Enter-AgentJob, dotnet test -c Release tests/Economicon.Cli.Rendering.Tests
--filter FullyQualifiedName~UploadDrawsEveryNewMesh passed. Repeated the suite test in
Release alone after the initial overlapping invocation reported job access denied.

Chose one burst over scattered requests to prove the shared limit under backlog.
The same 2560x1440 scene draws all 10,000 moving instances through 60 warmups
and 1,001 measured frames. After 100 frames the frame thread signals a worker.
It flips and scales local Y by -1.6 and reverses indices, then queues 16 new
meshes and one replacement of the shape used for all 10,000 originals. Each has
546 vertices and 3,000 indices (29,472 bytes). No frame waits for preparation.
The old pair stays drawable and each new shape joins a blue row when ready.
The pass checks combined bytes every frame, exact mesh byte sum and a full draw
after publication. An incomplete pass fails. T2's held preparation test covers
continued frame progress. The companion's sole time ceiling is 13.9 ms.

Ran src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --only presentation:mesh-upload --json --pictures artifacts/mesh-upload --record
five times. Direct3D 12 RTX 3090, Ryzen 9 9950X3D cores 16-31. Median/p99/max ms
0.9524/2.0760/2.9599, 0.9509/1.9821/7.2751, 0.9462/2.0441/3.1374,
0.9462/2.1326/3.4908 and 0.9462/2.1807/4.2690, zero hitches and zero
frame-thread bytes. One new baseline 0.9462/2.0760/3.4908. Replayed without
--record after switching preparation timing to the supplied clock.
Passed 0.9460/2.4595/4.8227 ms, zero hitches and bytes. 10,625,134 instances,
501,024 bytes, peak 58,944/65,536, 27 pending frames, 3.181 ms preparation.
Completed 1062/1062 including setup. Shadows, scene, overlays, UI in order.
10,016 drawn, zero skipped or pending, 20 mesh calls and batches. Inspected
artifacts/mesh-upload/presentation-mesh-upload.png, the wider four-colour field
with the new blue row just below the central line and the white brackets.

In ../tradegame-game at ea0ed964, set $env:EngineRoot to
'C:/Users/Trenton/source/repos/economicon--m4-meshes-materials/'.
dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot -getItem:ProjectReference
confirmed Core and Analyzers from this branch. Directory.Packages.props uses
the sibling engine's quality/Packages.props and its hash matches this worktree.
pwsh -NoProfile -File "$($env:EngineRoot)scripts/check.ps1" -Full GREEN in 10.3s.
pwsh -NoProfile -File scripts/check.ps1 -Full GREEN in 4.6s. Game main clean
before and after. Removed the override before the engine gate.
T6 evidence applies unchanged to the rendering path. 36 architecture tests passed
and win-x64 NativeAOT RenderSmoke matched JIT across four hashes, including
mesh c60ba626ebd21c4e with 0 wrong pixels of 3,686,400.

Engine pwsh -NoProfile -File scripts/check.ps1 -Full GREEN in 867.0s
(build 42.3s, tests 820.7s, guard 4.1s), versus 872.6s before as noted in T1.
CI 50708232740 on 3990b8b8 passed native-aot, full-size acceptance and all
three multi-peer jobs. Check final head for all hosted OS and hash results
at finish. T8 passed. Q1 remains parked independently.

## Adversary round 1 - 2026-12-21 UTC

FIX FIRST at 1a98c1f6. Independent full check GREEN in 865.5s.
A mod changing just shader to engine:mesh-textured blamed paint for a missing
texture. A 30 ms pause after each staging chunk made MeshSceneTests:38,206
and WindowTargetTests:230 observe incomplete data (128 vs 152 bytes, 0 vs
3 calls, blank pixel). A lifetime probe submitted a replacement with 100
clears at depth 3, queued the old version next frame, drained and observed
both queued buffer pointers null. Cancelled before native use. Include this
risk in T9 because the public API explicitly promises safe update lifetime.
Removing a material and depth mutation probes held. 30,000 instances at
3840x2880 measured 2.9397/3.1251/3.6897 ms with zero allocated bytes.

### Decision: Protect queued draws through a mid-frame drain (T9, 2026-12-21)

**Options:** Immediate release invalidates the queue. Rejecting drains would break
texture disposal. Linking the displaced versions costs one reference per version
and retains the old GPU resources through the open frame without a new allocation.
**Sources:** QueuedMesh_SurvivesMidFrameDrain held the watcher until the next
frame opened. All four cases failed the buffer check before native use on the
old implementation. With deferred release both normal submissions showed a white
centre pixel despite replacing the triangle with a degenerate one. Rejected
submission and cancellation at shutdown both released the displaced pair.
**Chosen:** Publish immediately, release displaced versions on submission or
cancellation, including renderer shutdown. Mesh disposal stays forbidden in
an open frame. Both explicit and texture-triggered drains still work.

## T9 - 2026-12-21 UTC

InvalidPatch_NamesTheModField reported paint instead of mod. Missing texture
now falls back to the requiring shader's source, preserving texture errors
where a texture is present. 14 PackMaterialTests passed including mod,
defs/change.json line 3. Holding indices back after staging vertices reproduced
128 instead of 152 bytes, zero instead of three calls and a blank window pixel
(0 instead of 200). The three tests now check both reports and total bytes
(152 or 108) through readiness. All 98 mesh, texture and window tests passed.
No new review notes. Fast gate GREEN in 52.4s. Release econ bench presentation
--only presentation:mesh-load --json passed with median/p99/max
0.9869/2.0094/3.1588 ms, zero hitches and zero allocated bytes. Inspected
the JSON scene pass with 10,000 drawn, none skipped and four mesh calls.
Q1 remains parked independently. T9 passed.

## Adversary round 2 - 2026-12-21 UTC

SHIP for all round-one findings on 8d9e88ae. Reverting fixes separately
restored paint instead of mod, 128/152 and 96/108 byte totals, and four
queued-buffer failures. All passed after restoration. Fast gate green in
40.1s after an unrelated CLI help timeout. Full local GREEN in 857.2s.
Unchanged TradeGame GREEN in 9.6s with EngineRoot pointing to this branch.

Hosted run 50712819373 passed Windows, Linux and NativeAOT. macOS failed
to create an SDL GPU device on the test worker in PackTexture_NeverBlocksFrames
and ModPosts_ChangeShapeAndUseBothPackMaterials. The project split is described
in .github/workflows/ci.yml:33-35 and Economicon.Cli.Rendering.Tests.csproj.
T10 addresses test placement. No third review sweep.

### T10 (2026-12-21) — Keep GPU tests in the rendering suite

Run 50712819373 failed on macOS because SDL could not create a GPU device
on an NUnit worker. Moved both PackTexture_NeverBlocksFrames cases and
ModPosts_ChangeShapeAndUseBothPackMaterials into Economicon.Cli.Rendering.Tests.
Added its TestMod.Presentation project reference for FencePosts and linked
PackMaterialFixture and MaterialJson to keep both suites on the same pack setup.
Compared the original test bodies with the split files. All assertions match.

Release PackMaterialTests passed 3/3 rendering and 11/11 headless with zero
skips. The regular CLI project stays in macos-gate.slnf. The unchanged
ci.yml main-thread RenderSmoke step runs CheckMesh. Its local D3D12 report
passed generated mesh instances with zero wrong pixels. Fast GREEN in 44.0s,
no new review notes. Enter-AgentJob reported access denied during the focused
run. The final gate and smoke ran with cores 16–31 and BelowNormal verified.

## Final verification - 2026-12-21 UTC

At c49d373f the engine full gate under Enter-AgentJob passed in 872.7 s
(build 43.9, tests 824.3, guard 4.5) compared with 872.6 s before.
The presentation suite test name now includes the new scenarios. Its earlier
assertions remain. Render and TestMod.Presentation API additions expose the
generated mesh, material, counters and public mod proofs described above.
No other guard notes. Metal source keeps compiler-generated trailing lines.

Hosted https://github.com/tgg12321/economicon/actions/runs/50721071527
passed after two Windows retries at the same commit. ServedRoundTripTests
measured 5.531 and 80.715 ms under the full gate vs 0.491 and 0.326 ms
in isolation on those runners. Locally 0.172 ms in Release. The 5 ms
limit is unchanged. Keep this discrepancy for follow-up if it recurs.
Mac and Linux checks, JIT and native trails and all comparisons passed.

## 2026-12-21 UTC - PR 61 Linux follow-up

Run 50742199984 caught early disposal in PackTexture_NeverBlocksFrames(false)
in the nested public API check. The failure branch assumed three frames were
enough to finish an unrelated mesh upload. T11 makes cleanup wait for observed
readiness while retaining all of the failed-texture assertions.

## 2026-12-21 UTC - T11

Reproduced the Linux failure locally on Windows by temporarily delaying the
staging worker for 1.5 seconds after the first mesh chunk. Only the invalid
case threw "Run frames until the mesh replacement completes before disposing it."
Chose the existing ten-second frame loop over a fixed frame count because
staging runs independently. The test keeps both blocked frames and all error
checks, then asserts zero mesh draws on every frame through mesh readiness.
With the same delay both cases passed. Removed the temporary hook.

PackMaterialTests 3/3, including the mod pixel checks. MeshUploadTests and
MeshSceneTests 15/15. Fast check GREEN in 38.7s. The first baseline run flagged
Help_AdvertisesOneFormatForEveryWriterTheEngineHas at 6.7s. No changes to
that test, production code, budgets or existing review notes.
