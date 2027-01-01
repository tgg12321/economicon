// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;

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

    [Test]
    public void Replace_AfterAFailedSubmissionThatMayHaveRun_WaitsForTheNextFrameBeforeReuse()
    {
        Replace();
        Replace();
        Stage();
        lock (_renderer.WatcherGate)
        {
            Draw();
            BeginDraw();
            FailTheFrame();
        }

        _renderer.WaitForSubmittedFrames();
        Stage();
        Assert.That(_created, Is.EqualTo(6), "the failed frame may still be reading the buffers it drew");

        Draw();
        _renderer.WaitForSubmittedFrames();
        Replace();
        Assert.That(_created, Is.EqualTo(6), "the frame after it has finished");
    }

    [Test]
    public void Replacements_InAnyOrderOfFramesAndFailures_NeverTakeABufferAFrameMayStillRead([Range(1, 12)] int seed)
    {
        var random = new Random(seed);
        var reading = new List<(long Frame, nint Vertices, nint Indices, nint Extra)>();
        var submitted = 0L;
        MeshVersion? pending = null;
        var made = new HashSet<nint>();
        NoteWhatIsMade(_renderer.VertexBuffers, made);
        NoteWhatIsMade(_renderer.IndexBuffers, made);
        var watching = new TaskCompletionSource();
        using var rescue = new Timer(_ => watching.TrySetResult(), null, TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
        _renderer.BeforeWatching = () => watching.Task.GetAwaiter().GetResult();
        try
        {
            for (var step = 0; step < 120; step++)
            {
                if (random.Next(2) == 0 && (pending is null || pending == _mesh.Current))
                {
                    pending = PrepareAnother();
                }

                BeginDraw();
                var drawn = _mesh.Current is { } shape
                    ? (submitted + 1, Handle(shape.Vertices), Handle(shape.Indices), Handle(shape.Extra!))
                    : default;
                if (random.Next(3) == 0)
                {
                    _renderer.WaitForSubmittedFrames();
                }

                if (MayHaveRunAfterEnding(random.Next(4)))
                {
                    reading.Add(drawn);
                }
            }
        }
        finally
        {
            Assert.That(watching.TrySetResult(), Is.True, "the frames waited for the watcher");
        }

        Assert.That(submitted, Is.GreaterThan(30));

        MeshVersion PrepareAnother()
        {
            var count = random.Next(2) == 0 ? 3 : 6;
            var shape = MeshGeometry.Prepare(4, 9, 0, _points, _normals, _uv, _indices.AsSpan(0, count), [], extra: new Vector4[4]);
            made.Clear();
            var version = _renderer.PrepareMesh(_mesh, shape);
            var usedAgain = new[] { Handle(version.Vertices), Handle(version.Indices), Handle(version.Extra!) }.Except(made);
            var stillRead = reading.Where(frame => frame.Frame > _renderer.RetiredFrame)
                .SelectMany(frame => new[] { frame.Vertices, frame.Indices, frame.Extra });
            Assert.That(usedAgain.Intersect(stillRead), Is.Empty);
            _renderer.QueueMesh(version);
            Assert.That(_renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10), drain: false, chunks: 3), Is.True);
            return version;
        }

        bool MayHaveRunAfterEnding(int how)
        {
            switch (how)
            {
                case 0:
                    FailTheFrame();
                    return true;
                case 1:
                    CancelTheFrame();
                    return false;
                default:
                    _renderer.EndFrame();
                    submitted++;
                    return true;
            }
        }
    }

    [Test]
    public void Take_FromSeveralThreadsWhileTheFrameReturns_NeverHandsOutABufferTwice()
    {
        const int takes = 4000;
        var pool = _renderer.IndexBuffers;
        var held = new ConcurrentDictionary<nint, bool>();
        var finished = new ConcurrentQueue<MeshBuffer<uint>>();
        var twice = 0;
        var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            for (var take = 0; take < takes; take++)
            {
                var buffer = new MeshBuffer<uint>(_app, 3, pool: pool);
                if (!held.TryAdd(Handle(buffer), true))
                {
                    Interlocked.Increment(ref twice);
                }

                finished.Enqueue(buffer);
            }
        })).ToArray();

        var everyTake = Task.WhenAll(workers);
        while (!everyTake.IsCompleted || !finished.IsEmpty)
        {
            if (finished.TryDequeue(out var buffer))
            {
                held.TryRemove(Handle(buffer), out _);
                buffer.Retire(pool, lastFrame: 0);
            }
        }

        everyTake.GetAwaiter().GetResult();
        Assert.That(twice, Is.Zero);
        Assert.That(_created, Is.LessThan(4 * takes), "some were used again");
    }

    // SDL may give a new buffer the address of one it released, which is no buffer used again.
    private static unsafe void NoteWhatIsMade(MeshBufferPool pool, HashSet<nint> made)
    {
        var create = pool.Create;
        pool.Create = (device, info) =>
        {
            var buffer = create(device, info);
            made.Add((nint)buffer);
            return buffer;
        };
    }

    private static unsafe nint Handle<T>(MeshBuffer<T> buffer)
        where T : unmanaged => (nint)buffer.Buffer;

    private unsafe void FailTheFrame() =>
        Assert.Throws<PlatformException>(() => _renderer.EndFrame(SubmitAndFail));

    private static unsafe SDL_GPUFence* SubmitAndFail(SDL_GPUCommandBuffer* commands)
    {
        SDL3.SDL_SubmitGPUCommandBuffer(commands);
        return null;
    }

    // A device that reads as lost cancels the frame before anything is submitted.
    private unsafe void CancelTheFrame()
    {
        var query = _renderer.QueryFence;
        _renderer.QueryFence = static (_, _) => false;
        Assert.Throws<PlatformException>(() => _renderer.EndFrame());
        _renderer.QueryFence = query;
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
