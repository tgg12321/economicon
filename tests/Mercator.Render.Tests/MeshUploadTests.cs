// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using static SDL.SDL3;

namespace Mercator.Render.Tests;

[NonParallelizable]
public class MeshUploadTests
{
    [Test]
    public unsafe void Updates_OnlyCompletePairsChangeTheDrawnTriangle()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 1, 16384), log);
        using var target = renderer.CreateOffscreenTarget(32, 32);
        using var pipeline = new MeshPipeline(
            app, OffscreenTarget.Format, renderer.SceneDepthFormat, MeshShading.Solid, opaque: true);
        using var instances = new MeshBuffer<MeshInstance>(app, 1);
        using var mesh = renderer.CreateMesh(4, 3);
        Vector3[] points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        uint[] triangle = [0, 1, 2];

        Assert.That(Draw(), Is.Zero);
        Update(triangle);
        triangle[1] = 0;
        Assert.That(mesh.IsPending, Is.True);
        Assert.That(mesh.Dispose, Throws.InvalidOperationException);
        Finish();
        Assert.That(Draw(), Is.EqualTo(255));

        points[1] = points[0];
        Update([0, 1, 2]);
        Assert.That(Draw(), Is.EqualTo(255));
        Finish();
        Assert.That(Draw(), Is.Zero);

        Update([0, 2, 3]);
        Finish();
        Assert.That(Draw(), Is.Zero);
        Assert.That(Draw(4), Is.EqualTo(255));

        void Update(uint[] indices) =>
            mesh.UpdateAsync(points, new Vector3[4], new Vector2[4], indices).GetAwaiter().GetResult();

        void Finish()
        {
            for (var frame = 0; frame < 10 && mesh.IsPending; frame++)
            {
                Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
                renderer.BeginFrame(target, default, 1);
                renderer.EndFrame();
                renderer.WaitForSubmittedFrames();
            }

            Assert.That(mesh.IsReady && !mesh.IsPending, Is.True);
        }

        byte Draw(int x = 28)
        {
            renderer.BeginFrame(target, default, 1);
            var commands = renderer.FrameCommands;
            if (mesh.Current is { } version)
            {
                instances.Upload(commands, [new(Matrix4x4.Identity, Vector4.One, default)]);
                var pass = target.BeginScene(commands);
                pipeline.Draw(commands, pass, version.Vertices, version.Indices, instances, 0, 1, Vector4.One, default);
                SDL_EndGPURenderPass(pass);
            }

            renderer.EndFrame();
            var pixels = new byte[32 * 32 * 4];
            target.ReadPixels(pixels);
            return pixels[(16 * 32 + x) * 4];
        }
    }

    [Test]
    public unsafe void SharedAllowance_RetriesCancelledUploadsAndAdvancesAtlasTextureAndMeshes()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        const int budget = 16384;
        using var renderer = new Renderer(app, new RendererSettings(3, 1, budget), log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var atlas = renderer.CreateTexture(16, 16, new byte[1024]);
        // The atlas reaches the GPU before anything is measured, so the shared allowance below is spent only
        // on what this test gave it (work/m5-layout-tree/progress.md, T15).
        Uploads.Finish(renderer, target, atlas);

        const int count = 512 * 16;
        using var mesh = renderer.CreateMesh(count, 3);
        using var next = renderer.CreateMesh(3, 3);
        mesh.UpdateAsync(new Vector3[count], new Vector3[count], new Vector2[count], new uint[3]).GetAwaiter().GetResult();
        next.UpdateAsync(new Vector3[3], new Vector3[3], new Vector2[3], new uint[3]).GetAwaiter().GetResult();
        Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
        renderer.BeginFrame(target, default, 1);
        Assert.That(() => renderer.EndFrame(commands =>
        {
            SDL_CancelGPUCommandBuffer(commands);
            return null;
        }), Throws.InstanceOf<PlatformException>());

        renderer.WriteTexture(atlas, 1, 1, new byte[64]);
        using var texture = renderer.CreateTexture(64, 64, new byte[budget]);
        var total = 0;
        var peak = 0;
        var allocated = Allocation.MeasureEveryThread(
            2,
            7,
            _ =>
            {
                var bytes = Pump();
                peak = Math.Max(peak, bytes);
                total += bytes;
            },
            () => renderer.BytesTheUploadThreadAllocated);
        renderer.WaitForSubmittedFrames();
        var madeProgress = texture.IsReady && !atlas.IsCarryingAWrite && mesh.IsPending;
        for (var i = 0; i < 22; i++)
        {
            var bytes = Pump();
            total += bytes;
            peak = Math.Max(peak, bytes);
        }

        renderer.WaitForSubmittedFrames();
        Assert.That(madeProgress, Is.True);
        Assert.That(mesh.IsReady && next.IsReady, Is.True);
        Assert.That(peak, Is.LessThanOrEqualTo(budget));
        // A vertex is 36 bytes (MeshVertex): the big mesh's vertices and three indices, the small mesh's
        // three vertices and three indices, the 64 by 64 texture and the atlas row.
        Assert.That(total, Is.EqualTo((count * 36) + 12 + 108 + 12 + budget + 64));
        Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");

        // The upload thread takes a mesh and a texture out of the handoff and stages their chunks over these
        // frames, and takes no lock and allocates nothing doing it (work/frame-handoff/goal.md, T5).
        Assert.That(allocated.OnOtherThreads, Is.Zero, "the upload thread");

        int Pump()
        {
            if (!renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)))
            {
                renderer.WaitForSubmittedFrames();
            }

            renderer.BeginFrame(target, default, 1);
            return renderer.EndFrame().UploadedBytes;
        }
    }

    [Test]
    public void HeldPreparation_FramesContinueAndRefuseASecondUpdate()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 1, 16384), log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(3, 3);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        renderer.BeforeMeshPreparation = () =>
        {
            held.Set();
            release.Wait(TimeSpan.FromSeconds(5));
        };
        var preparation = mesh.UpdateAsync(default, default, default, default);
        try
        {
            Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True);
            var allocated = Allocation.Measure(4, 8, _ =>
            {
                renderer.BeginFrame(target, default, 1);
                renderer.EndFrame();
            });
            Assert.That(allocated, Is.Zero);
            Assert.That(mesh.IsPending && !mesh.IsReady, Is.True);
            Assert.That(() => { _ = mesh.UpdateAsync(default, default, default, default); }, Throws.InvalidOperationException);
        }
        finally
        {
            release.Set();
        }

        Assert.That(() => preparation.GetAwaiter().GetResult(), Throws.InstanceOf<ArgumentException>());
        Assert.That(mesh.IsPending, Is.False);
        Assert.That(() => renderer.CreateMesh(int.MaxValue, 3), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => renderer.CreateMesh(3, 2), Throws.InstanceOf<ArgumentException>());
    }

    /// <summary>
    /// A game closed while a shape is still being prepared: the renderer waits for it, because the device the
    /// preparation makes its buffers on goes as soon as the renderer has.
    /// </summary>
    [Test]
    public void Dispose_WhileAMeshIsBeingPrepared_WaitsForItAndTakesNoMore()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        var renderer = new Renderer(app, new RendererSettings(2, 1, 16384), log);
        using var mesh = renderer.CreateMesh(3, 3);
        using var another = renderer.CreateMesh(3, 3);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var started = 0;
        renderer.BeforeMeshPreparation = () =>
        {
            if (Interlocked.Increment(ref started) == 1)
            {
                held.Set();
                release.Wait(TimeSpan.FromSeconds(60));
            }
        };
        var preparation = mesh.UpdateAsync(new Vector3[3], new Vector3[3], new Vector2[3], new uint[] { 0, 1, 2 });
        Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True);

        var disposal = Task.Run(renderer.Dispose);
        Assert.That(
            SpinWait.SpinUntil(() => IsRefused(another), TimeSpan.FromSeconds(60)), Is.True, "the renderer never stopped");
        var wentWithoutIt = disposal.Wait(TimeSpan.FromMilliseconds(250));
        release.Set();

        Assert.That(disposal.Wait(TimeSpan.FromSeconds(60)), Is.True, "the renderer waited for ever");
        Assert.Multiple(() =>
        {
            Assert.That(wentWithoutIt, Is.False, "the renderer went while a mesh was still being prepared");
            Assert.That(preparation.IsCompletedSuccessfully, Is.True, "the preparation ended on a device still there");
        });
    }

    // An empty replacement is refused outright once the renderer is going, and faults its task before that.
    private static bool IsRefused(Mesh mesh)
    {
        try
        {
            if (!mesh.IsPending)
            {
                _ = mesh.UpdateAsync(default, default, default, default);
            }

            return false;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
    }

    [Test]
    public void Staging_PreservesNormalsAndDisposalAfterShutdownReleasesUnfinishedStreams()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(3, 1, 16384), log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        var mesh = renderer.CreateMesh(8192, 3);
        var geometry = MeshGeometry.Prepare(1, 3, 0, [Vector3.One], [Vector3.UnitY], [Vector2.One], [0, 0, 0], []);
        using var version = renderer.PrepareMesh(mesh, geometry);
        Span<byte> block = stackalloc byte[32];
        version.Stage(block);
        Assert.That(MemoryMarshal.Read<Vector3>(block[12..]), Is.EqualTo(Vector3.UnitY));
        Assert.That(MemoryMarshal.Read<Vector2>(block[24..]), Is.EqualTo(Vector2.One));

        mesh.UpdateAsync(new Vector3[8192], new Vector3[8192], new Vector2[8192], new uint[3]).GetAwaiter().GetResult();
        for (var i = 0; i < 3; i++)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3), drain: false), Is.True);
            renderer.BeginFrame(target, default, 1);
            Assert.That(renderer.EndFrame().UploadedBytes, Is.EqualTo(16384));
        }

        Assert.That(mesh.Dispose, Throws.InvalidOperationException);
        renderer.Dispose();
        mesh.Dispose();
        Assert.That(() => { _ = mesh.UpdateAsync(default, default, default, default); }, Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void Prepare_InvalidAttributesAndTriangles_IdentifiesOffendingValues()
    {
        Vector3[] points = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY];
        Vector2[] uv = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        uint[] triangle = [0, 1, 2];
        Vector3[] bad = [new(float.NaN, 0, 0), default, default];

        Assert.Multiple(() =>
        {
            Reject([], [], [], triangle, "0");
            Reject([.. points, default], points, uv, triangle, "4");
            Reject(points, [], uv, triangle, "normals");
            Reject(points, points, [], triangle, "uvs");
            Reject(points, points, uv, [], "0");
            Reject(points, points, uv, [0, 1], "2");
            Reject(points, points, uv, [.. triangle, .. triangle], "6");
            Reject(points, points, uv, [0, 1, 3], "3");
            Reject(bad, points, uv, triangle, "NaN");
            Reject(points, bad, uv, triangle, "NaN");
            Reject(points, points, [default, default, new(0, float.PositiveInfinity)], triangle, "finite");
        });
    }

    private static void Reject(Vector3[] positions, Vector3[] normals, Vector2[] uv, uint[] indices, string detail) =>
        Assert.That(() => MeshGeometry.Prepare(3, 3, 0, positions, normals, uv, indices, []),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains(detail));
}
