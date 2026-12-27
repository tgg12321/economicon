// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

/// <summary>
/// Shutting the handoff down while work is still waiting in it: disposing the renderer returns, stages
/// nothing more and lets every texture and mesh go, and a thread handing work over across the disposal is
/// never thrown at (work/frame-handoff/goal.md, T4).
/// </summary>
[NonParallelizable]
public class HandoffShutdownTests
{
    private const int UploadBytesPerFrame = 16384;

    // One staging block holds exactly this many of a mesh's vertices, so a mesh of this many fills a whole
    // block with its vertices and leaves its three indices for a block of their own.
    private const int VerticesPerBlock = UploadBytesPerFrame / 32;

    // A texture of this many rows, 64 texels across, takes eight staging blocks: no run of frames in these
    // tests comes near carrying it, so it is still waiting when the renderer is disposed.
    private const int RowsOfManyBlocks = 512;

    // A bound on a thread the operating system has not run yet, so a test fails instead of hanging. It is not
    // a speed limit: a block of pixels stages in microseconds even on CI, and a disposal that has stopped the
    // upload thread returns at once.
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    private static readonly RendererSettings Settings = new(2, 1, UploadBytesPerFrame);

    private App _app = null!;
    private JsonLinesLog _log = null!;

    [SetUp]
    public void SetUp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
    }

    [TearDown]
    public void TearDown()
    {
        _log.Dispose();
        _app.Dispose();
    }

    // A renderer disposed with pixels and mesh bytes still waiting stops the upload thread and returns, leaves
    // the work it never staged reported as waiting rather than quietly finished, stages nothing handed over
    // afterwards, and lets the half-carried texture and the still-pending mesh be released
    // (work/frame-handoff/goal.md, T4). Handing anything over afterwards used to throw: the upload thread's
    // wake-up event had been disposed under it.
    [Test]
    public void Dispose_WithATextureAndAMeshStillWaiting_ReturnsAndStagesNothingMore()
    {
        var renderer = new Renderer(_app, Settings, _log);
        using var mesh = renderer.CreateMesh(VerticesPerBlock, 3);
        using var texture = renderer.CreateTexture(64, RowsOfManyBlocks, new byte[64 * RowsOfManyBlocks * 4]);
        mesh.UpdateAsync(new Vector3[VerticesPerBlock], new Vector3[VerticesPerBlock],
            new Vector2[VerticesPerBlock], new uint[3]).GetAwaiter().GetResult();

        // Every staging block is filled and no frame runs to free one, so the upload thread is waiting for a
        // block with both kinds of work still unfinished in front of it.
        var filledEveryBlock = renderer.Uploads.WaitUntilAChunkIsStaged(LongestWait, chunks: 3);
        var waitingBeforeTheDisposal = renderer.Uploads.AnythingWaitingToStage;
        var closing = new Thread(renderer.Dispose) { Name = "economicon:test-dispose" };
        closing.Start();

        var returned = closing.Join(LongestWait);
        var waitingAfterTheDisposal = renderer.Uploads.AnythingWaitingToStage;
        var afterwards = new Texture(_app, 8, 8, new byte[8 * 8 * 4]);

        Assert.That(filledEveryBlock, Is.True, "the upload thread staged nothing to fill the staging blocks.");
        Assert.That(waitingBeforeTheDisposal, Is.True);
        Assert.That(returned, Is.True, "disposing the renderer with work still waiting did not return.");
        Assert.That(waitingAfterTheDisposal, Is.True, "the work left waiting was reported as finished.");
        Assert.That(() => renderer.Uploads.Add(afterwards), Throws.Nothing);
        Assert.That(afterwards.IsReady, Is.False, "a texture handed over after the disposal was staged.");
        afterwards.Release();
        Assert.That(() => mesh.Dispose(), Throws.Nothing);
        Assert.That(() => texture.Dispose(), Throws.Nothing);
    }

    // A thread handing work over while the renderer is being disposed is never thrown at, and the disposal
    // still returns: what it hands over is either taken or dropped, never half of each
    // (work/frame-handoff/goal.md, T4).
    [Test]
    public void Dispose_WhileThreadsHandWorkOver_ThrowsOnNeitherThread()
    {
        var renderer = new Renderer(_app, Settings, _log);
        var handing = new HandingThread[4];
        for (var thread = 0; thread < handing.Length; thread++)
        {
            handing[thread] = new HandingThread(_app, renderer);
        }

        Array.ForEach(handing, thread => thread.Start());
        Array.ForEach(handing, thread => Assert.That(thread.WaitUntilItIsHandingOver(LongestWait), Is.True));
        var closing = new Thread(renderer.Dispose) { Name = "economicon:test-dispose" };
        closing.Start();

        var returned = closing.Join(LongestWait);
        Array.ForEach(handing, thread => thread.Join(LongestWait));

        Assert.That(returned, Is.True, "disposing the renderer while work was handed over did not return.");
        Array.ForEach(handing, thread => thread.AssertItHandedOverWithoutThrowing());
        Array.ForEach(handing, thread => thread.Dispose());
    }

    // Makes texture after texture and hands each one over, which is what a disposal has to end cleanly
    // around: the run is long enough that the disposal lands in the middle of it rather than after it.
    private sealed class HandingThread : IDisposable
    {
        // Enough textures that making and handing them over outlasts a disposal, which is a thread wake and a
        // join. Each is one staging block wide at most, so none of them holds the upload thread up.
        private const int Textures = 256;

        private readonly App _app;
        private readonly Texture?[] _textures = new Texture?[Textures];
        private readonly TextureUploads _uploads;
        private readonly ManualResetEventSlim _handingOver = new();
        private readonly Thread _thread;
        private Exception? _failure;

        internal HandingThread(App app, Renderer renderer)
        {
            _app = app;
            _uploads = renderer.Uploads;
            _thread = new Thread(HandEverythingOver) { Name = "economicon:test-handing-over" };
        }

        internal void Start() => _thread.Start();

        internal bool WaitUntilItIsHandingOver(TimeSpan timeout) => _handingOver.Wait(timeout);

        internal void Join(TimeSpan timeout) => _thread.Join(timeout);

        internal void AssertItHandedOverWithoutThrowing() =>
            Assert.That(_failure, Is.Null, $"handing work over across the disposal threw: {_failure}");

        public void Dispose()
        {
            Array.ForEach(_textures, texture => texture?.Release());
            _handingOver.Dispose();
        }

        private void HandEverythingOver()
        {
            // An unhandled exception on a background thread takes the process down, so what handing the work
            // over threw is carried back to the test thread instead (ManyThreadHandoffTests.cs, Asker).
            try
            {
                for (var texture = 0; texture < Textures; texture++)
                {
                    _textures[texture] = new Texture(_app, 8, 8, new byte[8 * 8 * 4]);
                    _uploads.Add(_textures[texture]!);
                    _handingOver.Set();
                }
            }
            catch (Exception failure)
            {
                _failure = failure;
            }
        }
    }
}
