// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>
/// The handoff of a changed mesh to the upload thread: it takes no lock the upload thread, or any other
/// thread, can hold, and what it takes is staged in the order it was asked for, taking whole staging blocks in
/// turn with the textures waiting beside it (work/frame-handoff/goal.md, T2).
/// </summary>
[NonParallelizable]
public class MeshHandoffTests
{
    private const int UploadBytesPerFrame = 16384;

    // A position, a normal, texture coordinates and a cell number (MeshVertex).
    private const int BytesPerVertex = Mesh.BytesPerVertex;

    // As many of a mesh's vertices as one staging block holds, so a mesh of this many fills a block with its
    // vertices and leaves its three indices for a block of their own.
    private const int VerticesPerBlock = UploadBytesPerFrame / BytesPerVertex;

    private const int BytesOfTheVertices = VerticesPerBlock * BytesPerVertex;

    private const int BytesOfThreeIndices = 12;

    // How long a mesh change that must not wait for the handoff is given to reach it. Only a change locked out
    // pays it, and a change locked out never arrives on its own, so this turns a hang into a failed test
    // rather than a limit on how long a change may take.
    private static readonly TimeSpan ALockedOutChangesWait = TimeSpan.FromSeconds(10);

    // A bound on a thread the operating system has not run yet, so a test fails instead of hanging. It is not
    // a speed limit: a block of vertices stages in microseconds even on CI.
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

    // Changing a mesh takes no lock the upload thread can hold: a frame that changes one finishes, and the
    // change reaches the handoff, while the upload thread's own lock is held across the whole frame
    // (work/frame-handoff/goal.md, T2). The thread preparing the change used to block on that lock, so the
    // change reached the handoff only once it was let go.
    [Test]
    public void Frame_WhileTheUploadThreadsLockIsHeld_ChangesAMeshAndFinishes()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(3, 3);
        using var handoffHeld = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            lock (renderer.Uploads.WorkerGate)
            {
                handoffHeld.Set();
                letGo.Wait(LongestWait);
            }
        });

        holder.Start();
        Assert.That(handoffHeld.Wait(LongestWait), Is.True);
        renderer.BeginFrame(target, default, 1);
        var change = mesh.UpdateAsync(new Vector3[3], new Vector3[3], new Vector2[3], new uint[3]);
        renderer.EndFrame();
        var handedOver = change.Wait(ALockedOutChangesWait);
        letGo.Set();
        holder.Join();
        change.GetAwaiter().GetResult();
        CarryUntilTheChangeIsIn(renderer, target, mesh);

        Assert.That(handedOver, Is.True, "the mesh change was still waiting for the upload thread's lock.");
        Assert.That(mesh.IsReady, Is.True);
    }

    // Meshes reach the GPU in the order they were asked for even when the upload thread takes them in one
    // batch: the handoff holds them newest first, so taking a batch has to put them back in order behind what
    // the thread is already working through (work/frame-handoff/goal.md, T2). Holding the thread after the
    // first mesh's vertices is what leaves the other two in one batch.
    [Test]
    public void MeshesHandedOverInOneBatch_AreStagedInTheOrderTheyWereAskedFor()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var first = renderer.CreateMesh(VerticesPerBlock, 3);
        using var second = renderer.CreateMesh(VerticesPerBlock, 3);
        using var third = renderer.CreateMesh(VerticesPerBlock, 3);
        using var verticesStaged = new ManualResetEventSlim();
        using var bothHandedOver = new ManualResetEventSlim();
        renderer.AfterBufferChunk = () => HoldTheUploadThreadOnce(verticesStaged, bothHandedOver);

        Change(first);
        Assert.That(verticesStaged.Wait(LongestWait), Is.True);
        Change(second);
        Change(third);
        bothHandedOver.Set();

        // Each mesh fills one block with its vertices and takes a second for its three indices, and a frame
        // carries whole blocks up to its limit, so two frames finish one mesh and start none of the others.
        CarryAFrame();
        CarryAFrame();
        Assert.That(first.IsReady, Is.True);
        Assert.That(second.IsReady || third.IsReady, Is.False);
        CarryAFrame();
        CarryAFrame();
        Assert.That(second.IsReady, Is.True);
        Assert.That(third.IsReady, Is.False);
        CarryAFrame();
        CarryAFrame();
        Assert.That(third.IsReady, Is.True);

        void Change(Mesh mesh) => mesh.UpdateAsync(new Vector3[VerticesPerBlock], new Vector3[VerticesPerBlock],
            new Vector2[VerticesPerBlock], new uint[3]).GetAwaiter().GetResult();

        void CarryAFrame()
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWait), Is.True);
            renderer.BeginFrame(target, default, 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }
    }

    // A mesh and a texture waiting at the same time take whole staging blocks in turn, so neither shuts the
    // other out (work/frame-handoff/goal.md, T2). The texture is handed over while the mesh is halfway
    // through, so both wait on the handoff that takes no lock, not on the queue it replaced: the mesh's three
    // indices get a block of their own before the last three blocks of pixels, and the mesh is on the GPU
    // while the texture still has blocks to go.
    [Test]
    public void AMeshHalfwayAndATextureHandedOver_TakeWholeBlocksInTurn()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var mesh = renderer.CreateMesh(VerticesPerBlock, 3);
        using var verticesStaged = new ManualResetEventSlim();
        using var textureHandedOver = new ManualResetEventSlim();
        renderer.AfterBufferChunk = () => HoldTheUploadThreadOnce(verticesStaged, textureHandedOver);

        mesh.UpdateAsync(new Vector3[VerticesPerBlock], new Vector3[VerticesPerBlock],
            new Vector2[VerticesPerBlock], new uint[3]).GetAwaiter().GetResult();
        Assert.That(verticesStaged.Wait(LongestWait), Is.True);

        // Four blocks of pixels against the mesh's one remaining block: a handoff that let the texture take
        // every block in a row would leave the indices until after all four.
        using var texture = renderer.CreateTexture(64, 256, new byte[UploadBytesPerFrame * 4]);
        textureHandedOver.Set();

        int[] meshBytes = [MeshBytesOfAFrame(), MeshBytesOfAFrame(), MeshBytesOfAFrame()];
        var meshOnTheGpu = mesh.IsReady && !texture.IsReady;
        Uploads.Finish(renderer, target, texture);

        Assert.That(meshBytes, Is.EqualTo(new[] { BytesOfTheVertices, 0, BytesOfThreeIndices }));
        Assert.That(meshOnTheGpu, Is.True, "the mesh waited for the whole texture.");
        Assert.That(mesh.IsReady && texture.IsReady, Is.True);

        int MeshBytesOfAFrame()
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWait), Is.True);
            renderer.BeginFrame(target, default, 1);
            var bytes = renderer.EndFrame().MeshUploadedBytes;
            renderer.WaitForSubmittedFrames();
            return bytes;
        }
    }

    // Keeps the upload thread where it is until the test has handed the rest of the work over, so what it
    // takes next it takes in one batch. Only the first chunk is held: the thread must run freely after that.
    private static void HoldTheUploadThreadOnce(ManualResetEventSlim reached, ManualResetEventSlim release)
    {
        if (!reached.IsSet)
        {
            reached.Set();
            release.Wait(LongestWait);
        }
    }

    // Runs frames until the mesh's bytes have reached the GPU, which they must have before the mesh or the
    // renderer is disposed. A mesh of three vertices takes one frame; more than that means it is not moving.
    private static void CarryUntilTheChangeIsIn(Renderer renderer, OffscreenTarget target, Mesh mesh)
    {
        for (var frame = 0; frame < 4 && mesh.IsPending; frame++)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWait), Is.True);
            renderer.BeginFrame(target, default, 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }

        Assert.That(mesh.IsPending, Is.False);
    }
}
