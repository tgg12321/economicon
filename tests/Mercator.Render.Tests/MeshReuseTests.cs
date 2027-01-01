// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

[NonParallelizable]
public class MeshReuseTests
{
    private readonly Vector3[] _points = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
    private readonly Vector3[] _normals = new Vector3[4];
    private readonly Vector2[] _uv = new Vector2[4];
    private readonly uint[] _indices = [0, 1, 2, 0, 2, 3];
    private App _app = null!;
    private JsonLinesLog _log = null!;
    private Renderer _renderer = null!;
    private OffscreenTarget _target = null!;
    private Mesh _mesh = null!;
    private int _created;

    [SetUp]
    public void SetUp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _renderer = new Renderer(_app, new RendererSettings(3, 1, 16384), _log);
        _target = _renderer.CreateOffscreenTarget(8, 8);
        _mesh = _renderer.CreateMesh(4, 9);
        _created = 0;
        _renderer.MeshTiming = (phase, _, _) =>
        {
            if (phase == MeshPhase.Create)
            {
                Interlocked.Increment(ref _created);
            }
        };
    }

    [TearDown]
    public void TearDown()
    {
        _renderer.Dispose();
        _mesh.Dispose();
        _target.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    [Test]
    public void Replacements_AfterWarmUp_CreateNoMoreBuffersOrFrameGarbage()
    {
        Replace();
        Replace();
        var before = _created;
        var allocated = 0L;
        for (var i = 0; i < 32; i++)
        {
            Stage();
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            Draw();
            _renderer.WaitForSubmittedFrames();
            allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
        }

        Assert.That(before, Is.EqualTo(4));
        Assert.That(_created, Is.EqualTo(before));
        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Replace_AfterGrowthAndShrink_DrawsOnlyTheNewIndices()
    {
        Replace();
        Replace(4, 6);
        Draw();
        Assert.That(LeftPixel(), Is.EqualTo(255));
        Replace();
        Draw();
        Assert.That(LeftPixel(), Is.Zero);
        Replace(4, 6);
        Draw();
        Assert.That(LeftPixel(), Is.EqualTo(255));
        Assert.That(_created, Is.EqualTo(4));
    }

    [Test]
    public void Prepare_AfterStaging_ReusesThePrivateCopyAcrossSizes()
    {
        Replace(4, 6);
        var before = 0L;
        var allocated = 0L;
        _renderer.BeforeMeshPreparation = () => before = GC.GetAllocatedBytesForCurrentThread();
        _renderer.MeshTiming = (phase, _, _) =>
        {
            if (phase == MeshPhase.Pack)
            {
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
        };

        Replace();
        Replace(4, 6);

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void RetireMesh_WhenASizeClassOverflows_KeepsOnlyTwoPairs()
    {
        var shape = MeshGeometry.Prepare(4, 6, 0, _points, _normals, _uv, _indices, []);
        var first = _renderer.PrepareMesh(_mesh, shape);
        var second = _renderer.PrepareMesh(_mesh, shape);
        var third = _renderer.PrepareMesh(_mesh, shape);
        _renderer.RetireMesh(first);
        _renderer.RetireMesh(second);
        _renderer.RetireMesh(third);

        using var a = _renderer.PrepareMesh(_mesh, shape);
        using var b = _renderer.PrepareMesh(_mesh, shape);
        using var c = _renderer.PrepareMesh(_mesh, shape);

        Assert.That(_created, Is.EqualTo(8));
    }

    [Test]
    public void Retire_WhenAStreamExceedsSixteenMiB_DoesNotKeepIt()
    {
        const int count = 16 * 1024 * 1024 / sizeof(uint) + 1;
        var pool = _renderer.IndexBuffers;
        using var first = new MeshBuffer<uint>(_app, count, pool: pool);
        first.Retire(pool, 0);
        using var second = new MeshBuffer<uint>(_app, count, pool: pool);

        Assert.That(_created, Is.EqualTo(2));
    }

    [Test]
    public void ReturnGeometry_WhenTheCopyExceedsThirtyTwoMiB_DoesNotKeepIt()
    {
        const int indices = 32 * 1024 * 1024 / sizeof(uint) + 1;
        var shape = MeshGeometry.Prepare(4, indices, 0, _points, _normals, _uv, new uint[indices], []);

        _renderer.ReturnGeometry(shape);

        Assert.That(_renderer.TakeGeometry(), Is.Null);
    }

    [Test]
    public unsafe void Prepare_WhenTheDeviceRefusesIndices_LeavesThePreviousShapeDrawable()
    {
        Replace(4, 6);
        Replace(4, 6);
        var create = _renderer.IndexBuffers.Create;
        _renderer.IndexBuffers.Create = (_, _) => null;
        var failed = _mesh.UpdateAsync(_points, _normals, _uv, new uint[] { 0, 1, 2, 0, 2, 1, 0, 1, 2 });
        Assert.That(() => failed.GetAwaiter().GetResult(), Throws.TypeOf<PlatformException>());
        Assert.That(_mesh.IsPending, Is.False);
        Assert.That(_mesh.IsReady, Is.True);
        Draw();
        Assert.That(LeftPixel(), Is.EqualTo(255));

        _renderer.IndexBuffers.Create = create;
        Replace();
        Draw();
        Assert.That(LeftPixel(), Is.Zero);
    }

    [Test]
    public void Replace_AfterMidFramePublication_WaitsForTheDrawFenceBeforeReuse()
    {
        Replace();
        Stage();
        lock (_renderer.WatcherGate)
        {
            Draw();
            BeginDraw();
        }

        _renderer.WaitForSubmittedFrames();
        lock (_renderer.WatcherGate)
        {
            _renderer.EndFrame();
            Stage();
        }

        Assert.That(_created, Is.EqualTo(6));
        Draw();
        _renderer.WaitForSubmittedFrames();
        Replace();
        Assert.That(_created, Is.EqualTo(6));
    }

    private void Replace(int vertices = 3, int indices = 3)
    {
        Stage(vertices, indices);
        Draw();
        _renderer.WaitForSubmittedFrames();
        Assert.That(_mesh.IsPending, Is.False);
    }

    private void Stage(int vertices = 3, int indices = 3)
    {
        _mesh.UpdateAsync(_points.AsMemory(0, vertices), _normals.AsMemory(0, vertices),
            _uv.AsMemory(0, vertices), _indices.AsMemory(0, indices)).GetAwaiter().GetResult();
        Assert.That(_renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10), drain: false, chunks: 2), Is.True);
    }

    private void BeginDraw()
    {
        var white = new Rgba(255, 255, 255, 255);
        _renderer.BeginFrame(_target, default, 1);
        _renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 4));
        _renderer.DrawMesh(_mesh, new MeshMaterial(white), Matrix4x4.Identity, white);
    }

    private void Draw()
    {
        BeginDraw();
        _renderer.EndFrame();
    }

    private byte LeftPixel()
    {
        var pixels = new byte[8 * 8 * 4];
        _target.ReadPixels(pixels);
        return pixels[(4 * 8 + 1) * 4];
    }
}
