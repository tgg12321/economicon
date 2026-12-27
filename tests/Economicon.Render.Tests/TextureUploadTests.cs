// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class TextureUploadTests
{
    // The texture a frame draws 1 pixel to 1 texel, so what reads back is the texture's own pixels and
    // nothing else. Small enough that a frame on a software GPU stays well inside a fast test's 1 s.
    private const int TextureWidth = 8;
    private const int TextureHeight = 4;

    // The largest texture this renderer takes, whose upload cannot fit in one frame's share.
    private const int LargestSide = 4096;

    // A texture whose upload is split over frames while staying inside a fast test: at the smallest
    // per-frame limit a renderer takes (one row of the largest texture, 16,384 bytes), its 256-byte rows go
    // 64 to a frame, so its 256 rows take four frames and four chunks of staging memory.
    private const int SmallestUploadBytesPerFrame = LargestSide * OffscreenTarget.BytesPerPixel;
    private const int SplitWidth = 64;
    private const int SplitHeight = 256;

    // A texture whose upload takes hundreds of frames while costing 4 MB rather than the largest texture's
    // 64 MB: at the smallest per-frame limit its 4,096-byte rows go four to a frame, so its 1,024 rows take
    // 256 frames - more than a drain bounded by a count of frames would ever run (T14).
    private const int ManyFramesSide = 1024;

    private const int SpritesPerFrame = 2;

    // How long an unlink outside the gate is given to show itself while the gate is held. The window the
    // reviewer needed to break the suite was 1 ms (work/frame-handoff/progress.md, adversary round 1); this
    // is fifty times that and still a fast test.
    private static readonly TimeSpan LongEnoughForAnUnlinkToShow = TimeSpan.FromMilliseconds(50);

    // Enough measured frames that an allocation of a few bytes a frame could not be missed, and few enough
    // that the largest texture is still uploading when the last one ends.
    private const int WarmUpFrames = 3;
    private const int MeasuredFrames = 12;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;

    // 64 MB of pixels, made once: the tests of the largest texture send the same pixels to the GPU.
    private byte[] _largestPixels;

    [OneTimeSetUp]
    public void CreateTheAppAndTheLargestPixels()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _largestPixels = new byte[LargestSide * LargestSide * OffscreenTarget.BytesPerPixel];
        }
        catch
        {
            DisposeTheLogAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        try
        {
            _log?.Dispose();
        }
        finally
        {
            _app?.Dispose();
        }
    }

    // A renderer of its own for every test, so each starts from an empty upload queue: several of these
    // tests leave a texture half-uploaded on purpose, and a queue shared with the next test would carry
    // those rows into its count of what it uploaded (T14). The texture itself goes when the App's device
    // does, at the end of the fixture.
    [SetUp]
    public void CreateTheRendererAndTheTarget()
    {
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TextureWidth, TextureHeight);
        _pixels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
    }

    [TearDown]
    public void DisposeTheTargetAndTheRenderer()
    {
        try
        {
            _target?.Dispose();
        }
        finally
        {
            _renderer?.Dispose();
        }
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            SpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    // How many frames the largest texture's upload takes: its bytes at the per-frame limit, which divides
    // them exactly here.
    private static int FramesForTheLargestTexture =>
        LargestSide * LargestSide * OffscreenTarget.BytesPerPixel / RendererSettings.DefaultUploadBytesPerFrame;

    // How many chunks the split texture takes and how many rows each holds: its bytes at the smallest
    // per-frame limit, which its rows divide exactly.
    private static int ChunksForTheSplitTexture =>
        SplitWidth * SplitHeight * OffscreenTarget.BytesPerPixel / SmallestUploadBytesPerFrame;

    private static int RowsPerChunkOfTheSplitTexture => SplitHeight / ChunksForTheSplitTexture;

    // How many frames the texture of hundreds of frames takes: its rows at the rows one frame carries.
    private static int FramesForManyFrames =>
        ManyFramesSide / (SmallestUploadBytesPerFrame / (ManyFramesSide * OffscreenTarget.BytesPerPixel));

    // The count that replaced the frames' waits says where the copying happened, so a texture copied by the
    // thread the frames run on is not in it. Telling the handoff that frames run on the very thread that
    // copies is the only way to reach that from outside, and it is what a change that copied inside a frame
    // would amount to (work/frame-handoff/questions.md, A3).
    [Test]
    public void TextureCarried_ByTheThreadTheFramesRunOn_IsNotCounted()
    {
        var first = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        var second = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        try
        {
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, 1);
            uploads.Add(first);
            Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
            var carried = uploads.TexturesCarriedOffTheFrameThread;
            uploads.FramesRunOn(uploads.ThreadThatStagedTheLastTexture);

            uploads.Add(second);
            Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3), chunks: 2), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(carried, Is.EqualTo(1));
                Assert.That(uploads.TexturesCarriedOffTheFrameThread, Is.EqualTo(1));
            });
        }
        finally
        {
            first.Release();
            second.Release();
        }
    }

    // Handing a texture over takes no lock at all, so the thread holding the worker's gate does not delay it
    // (T1). Before T1 this call blocked until the gate was let go.
    [Test]
    public void TextureHandedOver_WhileTheWorkerGateIsHeld_IsTakenAtOnce()
    {
        var texture = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        try
        {
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, 1);
            using var held = new ManualResetEventSlim();
            using var handedOver = new ManualResetEventSlim();
            var worker = new Thread(() =>
            {
                lock (uploads.WorkerGate)
                {
                    held.Set();
                    handedOver.Wait(TimeSpan.FromSeconds(60));
                }
            });
            worker.Start();
            try
            {
                Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True);
                uploads.Add(texture);
                handedOver.Set();

                Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
                Assert.That(uploads.ThreadThatStagedTheLastTexture, Is.Not.Zero);
            }
            finally
            {
                handedOver.Set();
                worker.Join();
            }
        }
        finally
        {
            texture.Release();
        }
    }

    // Unlinking a finished texture from the handoff and publishing its chunk are one step. In between, the
    // handoff would say nothing is left to stage while no frame can yet carry the chunk, so every wait for a
    // chunk - this suite's own and a scenario's - would be told yes with nothing to show for it (T8).
    [Test]
    public void TextureFinished_WhileItsChunkCannotBePublished_IsStillWaitingToStage()
    {
        var texture = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        try
        {
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, 1);
            bool saidNothingWasLeftToStage;

            // Holding the gate stops the chunk being published and nothing else: the hand-over takes no lock
            // and the rows are copied outside the gate, so the upload thread runs right up to the publish.
            lock (uploads.WorkerGate)
            {
                uploads.Add(texture);
                Assert.That(
                    CameTrueWithin(() => uploads.ThreadThatStagedTheLastTexture != 0, TimeSpan.FromSeconds(60)),
                    Is.True, "the upload thread never copied the texture's rows.");
                saidNothingWasLeftToStage =
                    CameTrueWithin(() => !uploads.AnythingWaitingToStage, LongEnoughForAnUnlinkToShow);
            }

            Assert.That(saidNothingWasLeftToStage, Is.False,
                "the handoff said nothing was left to stage while its last chunk could not be published yet.");
            Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True,
                "the chunk was never published once the gate was let go.");
        }
        finally
        {
            texture.Release();
        }
    }

    // The upload thread waits while nothing is waiting for it, and a texture handed over in the moment it has
    // found nothing and is about to wait is still staged: the event it waits on remembers the handoff
    // (T1). A handoff that woke the thread only while it was already waiting would lose this one.
    [Test]
    public void TextureHandedOver_AsTheUploadThreadGoesToWait_IsStillStaged()
    {
        var first = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        var asItWaits = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        try
        {
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, 1);
            using var wentToWait = new ManualResetEventSlim();
            uploads.BeforeTheUploadThreadWaits = () =>
            {
                if (!wentToWait.IsSet)
                {
                    uploads.Add(asItWaits);
                    wentToWait.Set();
                }
            };
            uploads.Add(first);

            Assert.That(wentToWait.Wait(TimeSpan.FromSeconds(60)), Is.True,
                "the upload thread never ran out of work to wait for.");
            Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3), chunks: 2), Is.True,
                "the texture handed over as the upload thread went to wait was never staged.");
        }
        finally
        {
            first.Release();
            asItWaits.Release();
        }
    }

    // Textures reach the GPU in the order they were asked for, across the batches the upload thread takes
    // them in: the handoff holds them newest first, and taking a batch has to put them back in order behind
    // whatever the thread is already working through (T1).
    [Test]
    public unsafe void TexturesHandedOverInSeveralBatches_AreStagedInTheOrderTheyWereAskedFor()
    {
        var pixels = RowAndColumnNumbered();
        var split = new Texture(_app, SplitWidth, SplitHeight, pixels);
        var second = new Texture(_app, SplitWidth, RowsPerChunkOfTheSplitTexture, pixels);
        var third = new Texture(_app, SplitWidth, RowsPerChunkOfTheSplitTexture, pixels);
        try
        {
            // Every chunk here is exactly one frame's share, so a frame carries one of them and the order the
            // textures become ready in is the order they were staged in. The first is still being staged
            // chunk by chunk when the other two are handed over, so they have to go behind its remaining rows.
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, 1);
            uploads.Add(split);
            Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
            uploads.Add(second);
            uploads.Add(third);

            for (var chunk = 0; chunk < ChunksForTheSplitTexture; chunk++)
            {
                Assert.That(second.IsReady || third.IsReady, Is.False);
                Carry();
            }

            Assert.That(split.IsReady, Is.True);
            Assert.That(second.IsReady || third.IsReady, Is.False);
            Carry();
            Assert.That(second.IsReady, Is.True);
            Assert.That(third.IsReady, Is.False);
            Carry();
            Assert.That(third.IsReady, Is.True);

            void Carry()
            {
                Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
                var commands = GpuCommands.Acquire(_app);
                Assert.That(uploads.UploadedBytesOf(commands, 0), Is.EqualTo(SmallestUploadBytesPerFrame));
                var fence = GpuCommands.SubmitWithFence(commands, "texture rows in order");
                GpuCommands.WaitForAndRelease(_app, fence, "texture rows in order");
                uploads.FrameFinished(0);
            }
        }
        finally
        {
            split.Release();
            second.Release();
            third.Release();
        }
    }

    [Test]
    public unsafe void TextureSubmissions_WhileWorkerGateIsHeld_RecordCancelRetryAndRetireWithoutWaiting()
    {
        var texture = new Texture(_app, TextureWidth, TextureHeight, _pixels);
        try
        {
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, 1);
            uploads.Add(texture);
            Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
            using var held = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            var worker = new Thread(() =>
            {
                lock (uploads.WorkerGate)
                {
                    held.Set();
                    release.Wait(TimeSpan.FromSeconds(3));
                }
            });
            worker.Start();
            try
            {
                Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True);
                var commands = GpuCommands.Acquire(_app);
                var cancelled = uploads.UploadedBytesOf(commands, 0);
                Assert.That((bool)SDL3.SDL_CancelGPUCommandBuffer(commands), Is.True);
                uploads.FrameCancelled(0);
                commands = GpuCommands.Acquire(_app);
                var retried = uploads.UploadedBytesOf(commands, 0);
                var fence = GpuCommands.SubmitWithFence(commands, "retry");
                GpuCommands.WaitForAndRelease(_app, fence, "retry");
                uploads.FrameFinished(0);

                Assert.That(worker.IsAlive, Is.True);
                Assert.That(cancelled, Is.EqualTo(_pixels.Length));
                Assert.That(retried, Is.EqualTo(cancelled));
                Assert.That(texture.IsReady, Is.True);
            }
            finally
            {
                release.Set();
                worker.Join();
            }
        }
        finally
        {
            texture.Release();
        }
    }

    [Test]
    public unsafe void TextureSubmissions_CancelAndRetry_KeepEachBlockUntilItsFence()
    {
        const int Depth = 3;
        var expected = RowAndColumnNumbered();
        var first = new Texture(_app, SplitWidth, RowsPerChunkOfTheSplitTexture, expected);
        var second = new Texture(_app, SplitWidth, RowsPerChunkOfTheSplitTexture, expected);
        var split = new Texture(_app, SplitWidth, SplitHeight, expected);
        var fences = new nint[Depth];
        try
        {
            using var uploads = new TextureUploads(_app, SmallestUploadBytesPerFrame, Depth);
            uploads.Add(first);
            uploads.Add(second);
            uploads.Add(split);
            for (var slot = 0; slot < Depth; slot++)
            {
                if (slot == 2)
                {
                    Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
                    var commands = GpuCommands.Acquire(_app);
                    var bytes = uploads.UploadedBytesOf(commands, slot);
                    Assert.That((bool)SDL3.SDL_CancelGPUCommandBuffer(commands), Is.True);
                    uploads.FrameCancelled(slot);
                    Assert.That(uploads.HoldsBlock(slot), Is.False);
                    Assert.That(uploads.HoldsBlock(0) && uploads.HoldsBlock(1), Is.True);
                    Assert.That(bytes, Is.EqualTo(SmallestUploadBytesPerFrame));
                    Assert.That(first.IsReady || second.IsReady || split.IsReady, Is.False);
                }

                Submit(slot);
            }

            Assert.That(first.IsReady || second.IsReady || split.IsReady, Is.False);
            Assert.That(uploads.HoldsBlock(0) && uploads.HoldsBlock(1) && uploads.HoldsBlock(2), Is.True);
            Retire(0);
            Assert.That(uploads.HoldsBlock(1) && uploads.HoldsBlock(2), Is.True);
            Assert.That(first.IsReady, Is.True);
            Assert.That(second.IsReady || split.IsReady, Is.False);
            Retire(1);
            Assert.That(uploads.HoldsBlock(2), Is.True);
            Assert.That(second.IsReady, Is.True);
            Retire(2);
            for (var slot = 0; slot < Depth; slot++)
            {
                Assert.That(split.IsReady, Is.False);
                Submit(slot);
                Retire(slot);
            }

            Assert.That(split.IsReady, Is.True);
            using var target = _renderer.CreateOffscreenTarget(SplitWidth, SplitHeight);
            var drawn = new byte[expected.Length];
            DrawTheWholeTextureOverAClearedTarget(_renderer, target, split, drawn);
            Assert.That(drawn, Is.EqualTo(expected));

            void Submit(int slot)
            {
                Assert.That(uploads.WaitUntilAChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True, $"slot {slot}");
                var commands = GpuCommands.Acquire(_app);
                var bytes = uploads.UploadedBytesOf(commands, slot);
                fences[slot] = (nint)GpuCommands.SubmitWithFence(commands, "texture rows");
                Assert.That(bytes, Is.EqualTo(SmallestUploadBytesPerFrame));
            }

            void Retire(int slot)
            {
                Wait(slot);
                uploads.FrameFinished(slot);
                Assert.That(uploads.HoldsBlock(slot), Is.False);
            }
        }
        finally
        {
            for (var slot = 0; slot < Depth; slot++)
            {
                Wait(slot);
            }

            first.Release();
            second.Release();
            split.Release();
        }

        void Wait(int slot)
        {
            if (fences[slot] != 0)
            {
                var fence = (SDL_GPUFence*)fences[slot];
                fences[slot] = 0;
                GpuCommands.WaitForAndRelease(_app, fence, "texture rows");
            }
        }
    }

    [Test]
    public void CreateTexture_BeforeAFrameHasCarriedItsPixels_GivesATextureThatIsNotReady()
    {
        var texture = Created();

        Assert.That(texture.IsReady, Is.False);
    }

    [Test]
    public void CreateTexture_CopiesThePixelsIntoStagingMemory_OnAThreadThatIsNotTheOneRunningFrames()
    {
        using var watched = new WatchedPixels(Numbered());

        using var texture = _renderer.CreateTexture(TextureWidth, TextureHeight, watched.Memory);

        Uploads.Finish(_renderer, _target, texture);

        Assert.Multiple(() =>
        {
            Assert.That(watched.ReadOnThread, Is.Not.Zero, "the pixels were never read");
            Assert.That(watched.ReadOnThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
        });
    }

    [Test]
    public void DrawSprite_OfATextureWhoseUploadHasNotFinished_DrawsNothingAndCountsItSkipped()
    {
        var texture = Created();

        var report = DrawTheWholeTextureOverAClearedTarget(texture);

        Assert.Multiple(() =>
        {
            Assert.That(report.SpritesSkipped, Is.EqualTo(1));
            Assert.That(report.SpritesDrawn, Is.Zero);
            Assert.That(report.DrawCalls, Is.Zero);
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.Zero,
                "a sprite of a texture that is still uploading drew something");
        });
    }

    // A run's texture is judged once, so a run of a texture that is still uploading draws nothing and counts
    // every sprite it held skipped: a frame never waits for an upload, whether it draws one sprite or many.
    [Test]
    public void DrawSprites_OfATextureWhoseUploadHasNotFinished_DrawNothingAndCountEveryOneOfThemSkipped()
    {
        var texture = Created();
        var run = new Sprite[3];
        Array.Fill(
            run,
            new Sprite(
                Vector2.Zero,
                new Vector2(texture.Width, texture.Height),
                new TexelRect(0, 0, texture.Width, texture.Height),
                White));

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(texture.Width, texture.Height));
        _renderer.DrawSprites(RenderPass.Scene, texture, PointSampled, run);
        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.SpritesSkipped, Is.EqualTo(run.Length));
            Assert.That(report.SpritesDrawn, Is.Zero);
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.Zero,
                "a run of a texture that is still uploading drew something");
        });
    }

    [Test]
    public void Frames_AfterATextureIsCreated_MakeItReadyAndDrawEveryOneOfItsTexels()
    {
        var expected = Numbered();
        using var texture = _renderer.CreateTexture(TextureWidth, TextureHeight, expected);

        Uploads.Finish(_renderer, _target, texture);
        var report = DrawTheWholeTextureOverAClearedTarget(texture);

        Assert.Multiple(() =>
        {
            Assert.That(texture.IsReady, Is.True);
            Assert.That(report.SpritesDrawn, Is.EqualTo(1));
            Assert.That(report.SpritesSkipped, Is.Zero);
            Assert.That(_pixels, Is.EqualTo(expected));
        });
    }

    [Test]
    public void EndFrame_OfAFrameThatCarriedNoPixels_ReportsNoUploadedBytes()
    {
        // The renderer's own rectangle texel reaches the GPU first, so the frames below carry only what
        // this test gave them (work/m5-layout-tree/progress.md, T7).
        Uploads.Finish(_renderer, _target);

        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        var report = _renderer.EndFrame();

        Assert.That(report.UploadedBytes, Is.Zero);
    }

    [Test]
    public void Upload_OfTheLargestTexture_IsSplitAcrossFramesByThePerFrameLimit()
    {
        // The renderer's own rectangle texel reaches the GPU first, so the frames below carry only what
        // this test gave them (work/m5-layout-tree/progress.md, T7).
        Uploads.Finish(_renderer, _target);
        using var texture = _renderer.CreateTexture(LargestSide, LargestSide, _largestPixels);

        var (frames, most, total) = Uploads.Carry(_renderer, _target, texture);

        TestContext.Out.WriteLine($"{frames} frames, at most {most} bytes in one of them, {total} in all");
        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(_largestPixels.Length), "the whole texture reached the GPU");

            // The rows of the largest texture divide the limit exactly, so a frame that carries anything
            // carries a full share: this is both "never over the limit" and "not dribbled a row at a time".
            Assert.That(
                most,
                Is.EqualTo(RendererSettings.DefaultUploadBytesPerFrame),
                "the most any one frame carried");
            Assert.That(frames, Is.GreaterThanOrEqualTo(FramesForTheLargestTexture));
        });
    }

    [Test]
    public void Upload_AtTheSmallestPerFrameShare_IsCarriedOverAsManyFramesAsItTakes()
    {
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        using var target = renderer.CreateOffscreenTarget(TextureWidth, TextureHeight);
        // The renderer's own rectangle texel reaches the GPU first, so the frames below carry only what
        // this test gave them (work/m5-layout-tree/progress.md, T7).
        Uploads.Finish(renderer, target);
        var pixels = new byte[ManyFramesSide * ManyFramesSide * OffscreenTarget.BytesPerPixel];
        using var texture = renderer.CreateTexture(ManyFramesSide, ManyFramesSide, pixels);

        var (frames, most, total) = Uploads.Carry(renderer, target, texture);

        TestContext.Out.WriteLine($"{frames} frames, at most {most} bytes in one of them, {total} in all");
        Assert.Multiple(() =>
        {
            Assert.That(texture.IsReady, Is.True, "the whole texture reached the GPU");
            Assert.That(frames, Is.GreaterThanOrEqualTo(FramesForManyFrames), "frames carrying a share each");
            Assert.That(most, Is.EqualTo(SmallestUploadBytesPerFrame), "the most any one frame carried");
            Assert.That(total, Is.EqualTo(pixels.Length), "the bytes the frames carried in all");
        });
    }

    [Test]
    public void Frames_AfterASplitUploadFinishes_DrawEveryTexelFromTheRowItWasGivenIn()
    {
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        using var target = renderer.CreateOffscreenTarget(SplitWidth, SplitHeight);
        var expected = RowAndColumnNumbered();
        using var texture = renderer.CreateTexture(SplitWidth, SplitHeight, expected);
        var drawn = new byte[expected.Length];

        var (frames, most, _) = Uploads.Carry(renderer, target, texture);
        DrawTheWholeTextureOverAClearedTarget(renderer, target, texture, drawn);

        // The row each chunk's first row drew as, so a run says where the chunks landed and not only that
        // they were right.
        TestContext.Out.WriteLine(
            $"{frames} frames of at most {most} bytes; the four chunks' first rows drew as rows "
            + $"{RowDrawnAt(drawn, 0)}, {RowDrawnAt(drawn, RowsPerChunkOfTheSplitTexture)}, "
            + $"{RowDrawnAt(drawn, 2 * RowsPerChunkOfTheSplitTexture)}, "
            + $"{RowDrawnAt(drawn, 3 * RowsPerChunkOfTheSplitTexture)}");
        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThanOrEqualTo(ChunksForTheSplitTexture), "the upload was split");
            Assert.That(most, Is.EqualTo(SmallestUploadBytesPerFrame), "the most any one frame carried");

            // Every pixel carries its own row and column, so a chunk the GPU copied to the wrong row of the
            // texture shows here as the rows of another chunk, or as rows nothing ever wrote.
            Assert.That(drawn, Is.EqualTo(expected));
        });
    }

    // Starting a thread allocates on it (200 bytes on Windows), so a count still at 0 is one
    // that has not yet taken the start in: an allocation test whose frames begin before it does would charge
    // that one-off cost to the frames it measures.
    [Test]
    public void BytesTheUploadThreadAllocated_OfARendererJustCreated_AlreadyHoldWhatStartingTheThreadCost()
    {
        Assert.That(_renderer.BytesTheUploadThreadAllocated, Is.Positive);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Frames_WhileTheLargestTextureIsStillUploading_AllocateNothingOnEitherThread(int depth)
    {
        using var renderer = new Renderer(_app, Settings with { FramesInFlight = depth }, _log);
        var texture = renderer.CreateTexture(LargestSide, LargestSide, _largestPixels);

        var bytes = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, _ => ClearedFrame(renderer), () => renderer.BytesTheUploadThreadAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(texture.IsReady, Is.False, "the upload had finished, so the frames measured nothing");
            Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(bytes.OnOtherThreads, Is.Zero, "the upload thread");
        });
    }

    [Test]
    public void Dispose_OfATextureWhoseUploadHasNotFinished_ThrowsNamingTheTexturesSize()
    {
        var texture = Created();

        Assert.That(
            texture.Dispose,
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains($"{TextureWidth} by {TextureHeight}"));
    }

    [Test]
    public void Renderer_WithAPerFrameUploadLimitBelowOneRowOfTheLargestTexture_ThrowsNamingTheLimitItNeeds()
    {
        var oneRow = LargestSide * OffscreenTarget.BytesPerPixel;

        Assert.That(
            () => new Renderer(_app, Settings with { UploadBytesPerFrame = oneRow - 1 }, _log),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(
                oneRow.ToString(CultureInfo.InvariantCulture)));
    }

    // A texture whose pixels have not been carried to the GPU yet: nothing has run a frame since it was made.
    private Texture Created() => _renderer.CreateTexture(TextureWidth, TextureHeight, Numbered());

    // Every texel a colour of its own, so a texture that reached the GPU with its rows shifted, mirrored or
    // part-filled cannot pass.
    private static byte[] Numbered()
    {
        var pixels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
        for (var texel = 0; texel < TextureWidth * TextureHeight; texel++)
        {
            var at = texel * OffscreenTarget.BytesPerPixel;
            pixels[at] = (byte)(texel + 1);
            pixels[at + 1] = (byte)(255 - texel);
            pixels[at + 2] = (byte)((texel * 7) + 3);
            pixels[at + 3] = 255;
        }

        return pixels;
    }

    // Every pixel its own row and column, as (row, column, 255, 255): a chunk of rows that reached the GPU at
    // another row of the texture cannot pass, however many rows the chunk held.
    private static byte[] RowAndColumnNumbered()
    {
        var pixels = new byte[SplitWidth * SplitHeight * OffscreenTarget.BytesPerPixel];
        for (var row = 0; row < SplitHeight; row++)
        {
            for (var column = 0; column < SplitWidth; column++)
            {
                var at = ((row * SplitWidth) + column) * OffscreenTarget.BytesPerPixel;
                pixels[at] = (byte)row;
                pixels[at + 1] = (byte)column;
                pixels[at + 2] = 255;
                pixels[at + 3] = 255;
            }
        }

        return pixels;
    }

    // Which row of the source a drawn row carries, which the source's red channel records.
    private static byte RowDrawnAt(byte[] pixels, int row) =>
        pixels[row * SplitWidth * OffscreenTarget.BytesPerPixel];

    private FrameReport DrawTheWholeTextureOverAClearedTarget(Texture texture) =>
        DrawTheWholeTextureOverAClearedTarget(_renderer, _target, texture, _pixels);

    // Draws the texture one pixel to one texel over the whole target, so what reads back into
    // <paramref name="pixels"/> is the texture's own pixels and nothing else.
    private static FrameReport DrawTheWholeTextureOverAClearedTarget(
        Renderer renderer, OffscreenTarget target, Texture texture, byte[] pixels)
    {
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(texture.Width, texture.Height));
        renderer.DrawSprite(
            RenderPass.Scene,
            texture,
            PointSampled,
            new Sprite(
                Vector2.Zero,
                new Vector2(texture.Width, texture.Height),
                new TexelRect(0, 0, texture.Width, texture.Height),
                White));
        var report = renderer.EndFrame();
        target.ReadPixels(pixels);
        return report;
    }

    private void ClearedFrame(Renderer renderer)
    {
        renderer.BeginFrame(_target, ClearColour, clears: 1);
        renderer.EndFrame();
    }

    // Whether a condition came true inside the patience given, so the caller asserts on the answer rather
    // than a wait giving up quietly.
    private static bool CameTrueWithin(Func<bool> condition, TimeSpan patience)
    {
        var started = Stopwatch.GetTimestamp();
        var spin = new SpinWait();
        while (!condition())
        {
            if (Stopwatch.GetElapsedTime(started) > patience)
            {
                return false;
            }

            spin.SpinOnce();
        }

        return true;
    }

    // A pixel source that records which thread read it, so a test can tell whether the copy into the GPU's
    // staging memory ran on the thread that runs frames.
    private sealed class WatchedPixels(byte[] pixels) : MemoryManager<byte>
    {
        private int _readOnThread;

        public int ReadOnThread => Volatile.Read(ref _readOnThread);

        public override Span<byte> GetSpan()
        {
            Volatile.Write(ref _readOnThread, Environment.CurrentManagedThreadId);
            return pixels;
        }

        public override MemoryHandle Pin(int elementIndex = 0) =>
            throw new NotSupportedException("The renderer reads these pixels as a span.");

        public override void Unpin() =>
            throw new NotSupportedException("The renderer reads these pixels as a span.");

        protected override void Dispose(bool disposing)
        {
        }
    }
}
