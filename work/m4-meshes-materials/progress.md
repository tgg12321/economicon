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
below with depth writes on and off. Checked [SDL_gpu.h, lines 744Ã¢â‚¬â€œ752](https://github.com/libsdl-org/SDL/blob/release-3.4.22/include/SDL3/SDL_gpu.h#L744-L752)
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
