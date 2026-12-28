// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>
/// The handoff with several threads asking at once: everything handed over while frames run is staged exactly
/// once, in the order its own thread asked for it within each kind, and nothing is left waiting
/// (work/frame-handoff/goal.md, T3).
/// </summary>
[NonParallelizable]
public class ManyThreadHandoffTests
{
    private const int UploadBytesPerFrame = 16384;

    // A texture whose pixels fill one staging block exactly, so it is staged in one chunk and a frame, whose
    // share is that same block, can carry nothing else beside it.
    private const int TextureSide = 64;
    private const int TextureBytes = TextureSide * TextureSide * OffscreenTarget.BytesPerPixel;

    // A mesh of this many vertices fills a block with them and leaves its three indices a block of their own.
    // Staging indices turns the next block over to a texture, or to the next mesh's vertices, so two chunks of
    // indices can never sit side by side and a frame here carries one chunk, whichever kind it is: no two
    // things a thread asked for can reach the GPU in the same frame, which is what makes the frame they came
    // in the order the handoff staged them in.
    // A position, a normal, texture coordinates and a cell number (MeshVertex).
    private const int BytesPerVertex = Mesh.BytesPerVertex;
    private const int VerticesPerBlock = UploadBytesPerFrame / BytesPerVertex;
    private const int BytesOfThreeIndices = 3 * sizeof(uint);
    private const int MeshBytes = (VerticesPerBlock * BytesPerVertex) + BytesOfThreeIndices;

    private const int Threads = 4;

    // What one thread asks for: two textures created and two meshes changed in the first batch, then rows of
    // both textures written in the second.
    private const int TextureAsksPerThread = 4;
    private const int MeshesPerThread = 2;

    // The two meshes that hold the upload thread, one for each batch, and are carried like anything else.
    private const int Pacers = 2;

    private const long BytesTheyAskFor =
        (Threads * ((TextureAsksPerThread * (long)TextureBytes) + (MeshesPerThread * MeshBytes))) +
        (Pacers * MeshBytes);

    // A bound on a thread the operating system has not run yet, so the test fails instead of hanging. Nothing
    // here waits on time passing: every wait is on the handoff's own state, and these 70 chunks reach the GPU
    // in milliseconds even on a busy machine.
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    private static readonly RendererSettings Settings = new(2, 1, UploadBytesPerFrame);

    private App _app = null!;
    private JsonLinesLog _log = null!;

    // Frames counted across the whole test, so the frame a thing came in says where it sits in the order the
    // handoff staged it.
    private int _frames;

    [SetUp]
    public void SetUp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _frames = 0;
    }

    [TearDown]
    public void TearDown()
    {
        _log.Dispose();
        _app.Dispose();
    }

    // Four threads create textures, change meshes and write rows while frames run, each batch handed over
    // while the upload thread is held so that it takes the lot with one exchange. The handoff loses none of
    // it, stages none of it twice, and keeps each thread's own order within each kind. A handoff that dropped
    // an item under a lost compare-and-swap would leave an ask that never came and a count that never fell;
    // one that took a batch without putting it back in order would show a thread's textures or meshes
    // reaching the GPU out of turn; one that staged an item twice would carry more bytes than were asked for.
    [Test]
    public void ManyThreadsAskingWhileFramesRun_StageEverythingOnceInTheOrderEachThreadAsked()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(8, 8);
        using var creating = new Round(Threads);
        using var writing = new Round(Threads);
        using var pacerOfTheCreating = renderer.CreateMesh(VerticesPerBlock, 3);
        using var pacerOfTheWrites = renderer.CreateMesh(VerticesPerBlock, 3);
        var pixels = new byte[TextureBytes];
        var askers = new Asker[Threads];
        for (var index = 0; index < Threads; index++)
        {
            askers[index] = new Asker(index);
        }

        try
        {
            Array.ForEach(askers, asker => asker.Start(renderer, pixels, creating, writing));
            var carried = CarryOneBatch(renderer, target, askers, creating, pacerOfTheCreating);
            carried += CarryOneBatch(renderer, target, askers, writing, pacerOfTheWrites);
            Array.ForEach(askers, asker => asker.Join());

            Assert.Multiple(() =>
            {
                Array.ForEach(askers, asker => asker.AssertItWasServedInTheOrderItAsked());
                Assert.That(carried, Is.EqualTo(BytesTheyAskFor),
                    "the bytes the frames carried are not the bytes the threads asked for.");
                Assert.That(renderer.Uploads.AnythingWaitingToStage, Is.False,
                    "the handoff still holds a texture or a mesh the upload thread never finished.");
            });
        }
        finally
        {
            // Taken off before the rounds are, so nothing of the upload thread's can reach a round that is gone.
            renderer.AfterBufferChunk = null;
            Array.ForEach(askers, asker => asker.Dispose());
        }
    }

    // One batch: a mesh of its own holds the upload thread, the asking threads are let go together and hand
    // everything over while frames run, and only then is the thread let go, so what it takes it takes in one
    // exchange. Says how many bytes the frames of this batch carried.
    private long CarryOneBatch(
        Renderer renderer, OffscreenTarget target, Asker[] askers, Round round, Mesh pacer)
    {
        renderer.AfterBufferChunk = round.HoldTheUploadThread;
        pacer.UpdateAsync(new Vector3[VerticesPerBlock], new Vector3[VerticesPerBlock],
            new Vector2[VerticesPerBlock], new uint[3]).GetAwaiter().GetResult();
        Assert.That(round.WaitUntilTheUploadThreadIsHeld(), Is.True,
            "the upload thread never reached the mesh chunk that was to hold it.");

        round.LetTheAskersGo();
        var carried = CarryWhile(renderer, target, askers, () => !round.EveryoneHasAsked,
            () => $"not every thread had handed its work over after {_frames} frames.");
        round.LetTheUploadThreadGo();

        // The batch is in once the handoff holds nothing unfinished and a frame finds nothing staged. Waiting
        // on the handoff's own state is what makes this hold on a busy machine.
        var carriedLast = 1;
        return carried + CarryWhile(renderer, target, askers,
            () => carriedLast > 0 || renderer.Uploads.AnythingWaitingToStage,
            () => $"{_frames} frames in, the handoff still held work the upload thread never finished.",
            waitForAChunk: true,
            carriedThisFrame: bytes => carriedLast = bytes);
    }

    private long CarryWhile(Renderer renderer, OffscreenTarget target, Asker[] askers, Func<bool> more,
        Func<string> gaveUp, bool waitForAChunk = false, Action<int>? carriedThisFrame = null)
    {
        var started = Stopwatch.GetTimestamp();
        var carried = 0L;
        while (more())
        {
            if (Stopwatch.GetElapsedTime(started) > LongestWait)
            {
                Assert.Fail(gaveUp());
            }

            // Only once the upload thread is free can a frame wait for it to stage something; while it is
            // held, frames carry what was staged before it and then nothing.
            if (waitForAChunk)
            {
                Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWait, drain: false), Is.True);
            }

            renderer.BeginFrame(target, default, 1);
            var bytes = renderer.EndFrame().UploadedBytes;
            renderer.WaitForSubmittedFrames();
            carried += bytes;
            carriedThisFrame?.Invoke(bytes);
            _frames++;
            Array.ForEach(askers, asker => asker.NoteWhatIsIn(_frames));
        }

        return carried;
    }

    // One thing a thread asked the handoff to carry and the frame it reached the GPU in. One chunk is all a
    // frame here can carry, so no two asks share a frame and the frames a thread's asks came in are the order
    // the handoff staged them in.
    private sealed class Ask(string what, Func<bool> isIn)
    {
        internal string What => what;

        internal int Frame { get; private set; } = -1;

        internal bool IsIn => Frame >= 0;

        internal void NoteIfIn(int frame)
        {
            if (Frame < 0 && isIn())
            {
                Frame = frame;
            }
        }
    }

    // One batch of asking: the upload thread is held inside the first mesh chunk of the batch, the asking
    // threads are let go together, and the thread is let go once every one of them has handed its work over.
    private sealed class Round(int askers) : IDisposable
    {
        private readonly ManualResetEventSlim _theThreadIsHeld = new();
        private readonly ManualResetEventSlim _theThreadMayGo = new();
        private readonly ManualResetEventSlim _theAskersMayGo = new();
        private readonly CountdownEvent _askersStillToAsk = new(askers);

        internal bool EveryoneHasAsked => _askersStillToAsk.IsSet;

        // Runs on the upload thread after it has staged a mesh chunk. Only the first chunk of the batch holds
        // it: it must run freely once the batch has been taken.
        internal void HoldTheUploadThread()
        {
            if (!_theThreadIsHeld.IsSet)
            {
                _theThreadIsHeld.Set();
                _theThreadMayGo.Wait(LongestWait);
            }
        }

        internal bool WaitUntilTheUploadThreadIsHeld() => _theThreadIsHeld.Wait(LongestWait);

        internal void LetTheAskersGo() => _theAskersMayGo.Set();

        internal void LetTheUploadThreadGo() => _theThreadMayGo.Set();

        internal void WaitToBeLetGo()
        {
            if (!_theAskersMayGo.Wait(LongestWait))
            {
                throw new TimeoutException("this thread was never let go to hand its work over.");
            }
        }

        internal void Asked() => _askersStillToAsk.Signal();

        public void Dispose()
        {
            // Let go of anything still held, so a failed assertion cannot leave the upload thread parked.
            _theThreadMayGo.Set();
            _theAskersMayGo.Set();
            _theThreadIsHeld.Dispose();
            _theThreadMayGo.Dispose();
            _theAskersMayGo.Dispose();
            _askersStillToAsk.Dispose();
        }
    }

    // One thread's share of the asking, on a thread of its own: two textures it creates and two meshes it
    // changes in the first batch, and rows of both textures written in the second.
    private sealed class Asker : IDisposable
    {
        private readonly int _index;
        private readonly Ask[] _textureAsks;
        private readonly Ask[] _meshAsks;
        private readonly Mesh?[] _meshes = new Mesh?[MeshesPerThread];
        private readonly Texture?[] _textures = new Texture?[2];
        private Thread? _thread;
        private Exception? _failure;

        internal Asker(int index)
        {
            _index = index;
            _textureAsks =
            [
                new Ask($"the first texture of thread {index}", () => TextureIsIn(0)),
                new Ask($"the second texture of thread {index}", () => TextureIsIn(1)),
                new Ask($"the write of the first texture of thread {index}", () => WriteIsIn(0)),
                new Ask($"the write of the second texture of thread {index}", () => WriteIsIn(1)),
            ];
            _meshAsks =
            [
                new Ask($"the first mesh of thread {index}", () => MeshIsIn(0)),
                new Ask($"the second mesh of thread {index}", () => MeshIsIn(1)),
            ];
        }

        internal string WhatNeverCame => string.Join(", ",
            Array.ConvertAll(Array.FindAll([.. _textureAsks, .. _meshAsks], ask => !ask.IsIn), ask => ask.What));

        internal void Start(Renderer renderer, ReadOnlyMemory<byte> pixels, Round creating, Round writing)
        {
            _thread = new Thread(() => AskForEverything(renderer, pixels, creating, writing))
            {
                IsBackground = true,
                Name = $"mercator:asking-{_index}",
            };
            _thread.Start();
        }

        internal void Join()
        {
            Assert.That(_thread!.Join(LongestWait), Is.True, $"thread {_index} never finished asking.");
            Assert.That(_failure, Is.Null, $"thread {_index} failed while asking: {_failure}");
        }

        internal void NoteWhatIsIn(int frame)
        {
            Array.ForEach(_textureAsks, ask => ask.NoteIfIn(frame));
            Array.ForEach(_meshAsks, ask => ask.NoteIfIn(frame));
        }

        internal void AssertItWasServedInTheOrderItAsked()
        {
            Assert.That(WhatNeverCame, Is.Empty, $"thread {_index} asked for these and they never came.");
            Assert.That(Array.ConvertAll(_textureAsks, ask => ask.Frame), Is.Ordered.Ascending.And.Unique,
                $"the textures of thread {_index} did not reach the GPU in the order it asked for them.");
            Assert.That(Array.ConvertAll(_meshAsks, ask => ask.Frame), Is.Ordered.Ascending.And.Unique,
                $"the meshes of thread {_index} did not reach the GPU in the order it asked for them.");
        }

        public void Dispose()
        {
            Array.ForEach(_textures, texture => texture?.Dispose());
            Array.ForEach(_meshes, mesh => mesh?.Dispose());
        }

        private bool TextureIsIn(int which) => Volatile.Read(ref _textures[which]) is { IsReady: true };

        private bool WriteIsIn(int which) => Volatile.Read(ref _textures[which]) is { WritesFinished: > 0 };

        private bool MeshIsIn(int which) => Volatile.Read(ref _meshes[which]) is { IsReady: true };

        private void AskForEverything(Renderer renderer, ReadOnlyMemory<byte> pixels, Round creating, Round writing)
        {
            // An unhandled exception on a background thread takes the process down, so what the asking threw
            // is carried back to the test thread instead (tests/Mercator.Persistence.Tests/LoadingThread.cs).
            try
            {
                creating.WaitToBeLetGo();
                CreateATexture(renderer, 0, pixels);
                ChangeAMesh(renderer, 0);
                CreateATexture(renderer, 1, pixels);
                ChangeAMesh(renderer, 1);
                creating.Asked();

                writing.WaitToBeLetGo();
                renderer.WriteTexture(_textures[0]!, 0, TextureSide, pixels);
                renderer.WriteTexture(_textures[1]!, 0, TextureSide, pixels);
                writing.Asked();
            }
            catch (Exception failure)
            {
                _failure = failure;
            }
        }

        // The upload thread is held while this batch is handed over, so the texture is always published here
        // before anything of it can reach the GPU.
        private void CreateATexture(Renderer renderer, int which, ReadOnlyMemory<byte> pixels) =>
            Volatile.Write(ref _textures[which], renderer.CreateTexture(TextureSide, TextureSide, pixels));

        private void ChangeAMesh(Renderer renderer, int which)
        {
            var mesh = renderer.CreateMesh(VerticesPerBlock, 3);
            Volatile.Write(ref _meshes[which], mesh);
            mesh.UpdateAsync(new Vector3[VerticesPerBlock], new Vector3[VerticesPerBlock],
                new Vector2[VerticesPerBlock], new uint[3]).GetAwaiter().GetResult();
        }
    }
}
