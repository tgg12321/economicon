// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class TextureLoadTests
{
    // The art file every test loads, drawn 1 pixel to 1 texel, so what reads back is the file's own pixels
    // and nothing else. Small enough that a frame on a software GPU stays well inside a fast test's 1 s.
    private const int FileWidth = 4;
    private const int FileHeight = 2;

    private const int SpritesPerFrame = 2;

    // Enough measured frames that an allocation of a few bytes a frame could not be missed.
    private const int WarmUpFrames = 3;
    private const int MeasuredFrames = 12;

    private static readonly NamespacedId Stone = new("base:stone");
    private static readonly NamespacedId Timber = new("base:timber");

    private App _app;
    private MemoryStream _logLines;
    private JsonLinesLog _log;

    [OneTimeSetUp]
    public void CreateTheApp() => _app = new App();

    [OneTimeTearDown]
    public void DisposeTheApp() => _app.Dispose();

    // A log of its own for every test, so a test reading what a failed load wrote reads its own lines only.
    [SetUp]
    public void CreateTheLog()
    {
        _logLines = new MemoryStream();
        _log = new JsonLinesLog(_logLines, world: 0, LogLevel.Information);
    }

    [TearDown]
    public void DisposeTheLog()
    {
        _log.Dispose();
        _logLines.Dispose();
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            SpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    // How long a frame that must not wait for the handoff is given to finish. Only a frame locked out pays
    // it, and a frame locked out never finishes on its own, so this is the bound that turns a hang into a
    // failed test rather than a limit on how long a frame may take.
    private static readonly TimeSpan ALockedOutFramesWait = TimeSpan.FromSeconds(10);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    [Test]
    public void LoadTexture_ReadsAndDecodesTheArtFile_OnAThreadThatIsNotTheOneRunningFrames()
    {
        using var file = new WatchedFile(PictureOf(FileWidth, FileHeight, Numbered()));
        using var renderer = Reading(_ => new ArtFile("base", "stone.png", file));
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();
        Uploads.Finish(renderer, target, art.Loaded!);

        Assert.Multiple(() =>
        {
            Assert.That(file.ReadOnThread, Is.Not.Zero, "the art file was never read");
            Assert.That(file.ReadOnThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId), "the decode");
            Assert.That(file.ReadOnThread, Is.EqualTo(renderer.ThreadThatLoadedTheLastTexture));
            Assert.That(
                renderer.ThreadThatStagedTheLastTexture,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "the staging");
        });
    }

    [Test]
    public void LoadTexture_OnceItsPixelsHaveReachedTheGpu_DrawsTheArtFilesOwnPixels()
    {
        var pixels = Numbered();
        using var renderer = Reading(FileOf(PictureOf(FileWidth, FileHeight, pixels)));
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();
        Uploads.Finish(renderer, target, art.Loaded!);
        var drawn = DrawTheWholeTexture(renderer, target, art).Pixels;

        Assert.That(drawn, Is.EqualTo(pixels));
    }

    // PNG files carry straight alpha and this engine draws premultiplied colours, so the loader multiplies
    // each channel by the alpha; the blending is then the one m4-render-core recorded (progress.md, T6).
    [Test]
    public void LoadTexture_WithAHalfTransparentTexel_PremultipliesItSoItBlendsBySourcePlusDestinationTimesOneMinusSourceAlpha()
    {
        const byte Half = 128;
        using var renderer = Reading(FileOf(PictureOf(1, 1, [255, 255, 255, Half])));
        using var target = renderer.CreateOffscreenTarget(1, 1);

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();
        Uploads.Finish(renderer, target, art.Loaded!);
        var drawn = DrawTheWholeTexture(renderer, target, art).Pixels;

        Assert.That(
            Pixels.FurthestChannelFrom(
                drawn,
                pictureWidth: 1,
                new PixelBlock(0, 0, 1, 1),
                new Rgba(
                    Blended(Half, Half, ClearColour.Red),
                    Blended(Half, Half, ClearColour.Green),
                    Blended(Half, Half, ClearColour.Blue),
                    Blended(Half, Half, ClearColour.Alpha))),
            Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void LoadTexture_OnARendererGivenNoArtSource_ThrowsNamingTheId()
    {
        using var renderer = new Renderer(_app, Settings, _log);

        Assert.That(
            () => renderer.LoadTexture(Stone),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(Stone.ToString()));
    }

    [Test]
    public void LoadTexture_AskedForTheSameIdTwice_ReadsTheArtFileOnceAndGivesBackTheSameTexture()
    {
        var file = PictureOf(FileWidth, FileHeight, Numbered());
        var reads = 0;
        using var renderer = Reading(_ =>
        {
            Interlocked.Increment(ref reads);
            return new ArtFile("base", "stone.png", new MemoryStream(file, writable: false));
        });

        var first = renderer.LoadTexture(Stone);
        var again = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.SameAs(first));
            Assert.That(reads, Is.EqualTo(1));
        });
    }

    [Test]
    public void LoadTexture_WhileItsArtFileIsStillBeingRead_RunsFramesAndSkipsItsSpritesUntilThePixelsArrive()
    {
        var pixels = Numbered();
        var file = PictureOf(FileWidth, FileHeight, pixels);
        using var opened = new ManualResetEventSlim(initialState: false);
        using var renderer = Reading(_ =>
        {
            opened.Wait();
            return new ArtFile("base", "stone.png", new MemoryStream(file, writable: false));
        });
        try
        {
            using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

            var art = renderer.LoadTexture(Stone);
            var blocked = DrawTheWholeTexture(renderer, target, art);

            Assert.Multiple(() =>
            {
                Assert.That(blocked.Report.TexturesPending, Is.EqualTo(1));
                Assert.That(blocked.Report.TexturesLoaded, Is.Zero);
                Assert.That(blocked.Report.SpritesDrawn, Is.Zero);
                Assert.That(blocked.Report.SpritesSkipped, Is.EqualTo(1));
                Assert.That(art.IsReady, Is.False);
                Assert.That(
                    Pixels.CountOtherThan(blocked.Pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                    Is.Zero,
                    "the frame drew something while the texture was still being read");
            });

            opened.Set();
            renderer.WaitForEveryTexture();
            Uploads.Finish(renderer, target, art.Loaded!);
            var arrived = DrawTheWholeTexture(renderer, target, art);

            Assert.Multiple(() =>
            {
                Assert.That(arrived.Pixels, Is.EqualTo(pixels));
                Assert.That(arrived.Report.TexturesLoaded, Is.EqualTo(1));
                Assert.That(arrived.Report.TexturesPending, Is.Zero);
                Assert.That(arrived.Report.SpritesDrawn, Is.EqualTo(1));
            });
        }
        finally
        {
            opened.Set();
            renderer.WaitForEveryTexture();
        }
    }

    [Test]
    public void LoadTexture_WithAnArtFileThatIsNotAPicture_LeavesItFailedNamingTheIdAndTheFileAndGoesOnDrawing()
    {
        using var renderer = Reading(_ => new ArtFile("base", "stone.png", new MemoryStream([1, 2, 3, 4], writable: false)));
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();
        var frame = DrawTheWholeTexture(renderer, target, art);

        Assert.Multiple(() =>
        {
            Assert.That(art.Failure, Is.InstanceOf<ContentException>());
            Assert.That(art.Failure!.Message, Does.Contain(Stone.ToString()).And.Contain("stone.png"));
            Assert.That(art.IsReady, Is.False);
            Assert.That(ErrorLogged(), Does.Contain(Stone.ToString()).And.Contain("stone.png"));
            Assert.That(frame.Report.TexturesFailed, Is.EqualTo(1));
            Assert.That(frame.Report.TexturesPending, Is.Zero);
            Assert.That(frame.Report.SpritesSkipped, Is.EqualTo(1));
        });
    }

    // The loader reads a picture at most as wide and tall as the largest texture the renderer can hold, so an
    // oversized file is refused from its header instead of inflating pixels no GPU here would take.
    [Test]
    public void LoadTexture_WithAPictureWiderThanTheLargestTextureTheRendererHolds_LeavesItFailedSayingTheLimit()
    {
        const int TooWide = 4097;
        using var renderer = Reading(_ => new ArtFile(
            "base",
            "wide.png",
            new MemoryStream(
                PictureOf(TooWide, 1, new byte[TooWide * OffscreenTarget.BytesPerPixel]), writable: false)));

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();

        Assert.Multiple(() =>
        {
            Assert.That(renderer.MaxTargetSize, Is.LessThan(TooWide), "the file has to be over the limit");
            Assert.That(art.Failure, Is.InstanceOf<ContentException>());
            Assert.That(
                art.Failure!.Message,
                Does.Contain(renderer.MaxTargetSize.ToString(CultureInfo.InvariantCulture)));
        });
    }

    // A frame is on the path that has to hold 144 fps, so nothing it does for a texture that is loading, has
    // loaded or was skipped may allocate: a collection is a hitch (.claude/rules/performance.md).
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Frames_DrawingSpritesWhileATextureLoads_AllocateNothingOnTheFrameThread(int depth)
    {
        var pixels = Numbered();
        var file = PictureOf(FileWidth, FileHeight, pixels);
        using var opened = new ManualResetEventSlim(initialState: false);
        using var renderer = new Renderer(_app, Settings with { FramesInFlight = depth }, _log, id =>
        {
            if (id == Timber)
            {
                opened.Wait();
            }

            return new ArtFile("base", "stone.png", new MemoryStream(file, writable: false));
        });
        try
        {
            using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);
            var ready = renderer.LoadTexture(Stone);
            renderer.WaitForEveryTexture();
            Uploads.Finish(renderer, target, ready.Loaded!);
            var loading = renderer.LoadTexture(Timber);

            var allocated = Allocation.Measure(
                WarmUpFrames,
                MeasuredFrames,
                _ =>
                {
                    renderer.BeginFrame(target, ClearColour, clears: 1);
                    renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
                    renderer.DrawSprite(RenderPass.Scene, ready, PointSampled, WholeOf(target));
                    renderer.DrawSprite(RenderPass.Scene, loading, PointSampled, WholeOf(target));
                    renderer.EndFrame();
                });

            var drawn = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
            target.ReadPixels(drawn);

            Assert.Multiple(() =>
            {
                Assert.That(allocated, Is.Zero);
                Assert.That(loading.IsReady, Is.False, "the second texture had arrived, so the frames measured nothing");
                Assert.That(loading.Loaded, Is.Null);

                // The last measured frame really drew: the target holds the texture that was ready, and the
                // sprite of the one still loading left nothing behind.
                Assert.That(drawn, Is.EqualTo(pixels));
            });
        }
        finally
        {
            opened.Set();
            renderer.WaitForEveryTexture();
        }
    }

    // The bench scene that loads while drawing reports what each texture cost (goal.md, "Load while
    // drawing"), so the loader keeps the time its decode took and the uploader the time its pixels took to
    // reach the GPU.
    [Test]
    public void LoadTexture_OnceItsPixelsHaveReachedTheGpu_SaysHowLongItsDecodeAndItsUploadTook()
    {
        using var renderer = Reading(FileOf(PictureOf(FileWidth, FileHeight, Numbered())));
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();
        Uploads.Finish(renderer, target, art.Loaded!);

        Assert.Multiple(() =>
        {
            Assert.That(art.DecodeTime, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(art.Loaded!.UploadTime, Is.GreaterThan(TimeSpan.Zero));
        });
    }

    // What a scenario reads in place of the frames' waits, now that a frame waits nowhere in this handoff
    // (work/frame-handoff/goal.md, T6): a texture is counted only where the thread that copied its pixels was
    // not the one the frames ran on, so copying moved into a frame would leave the count behind the textures
    // that reached the GPU.
    [Test]
    public void TexturesCarriedOffTheFrameThread_AfterAFramesTextureReachedTheGpu_CountsThatTexture()
    {
        using var renderer = Reading(FileOf(PictureOf(FileWidth, FileHeight, Numbered())));
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

        var art = renderer.LoadTexture(Stone);
        renderer.WaitForEveryTexture();
        Uploads.Finish(renderer, target, art.Loaded!);

        Assert.That(renderer.TexturesCarriedOffTheFrameThread, Is.EqualTo(1));
    }

    // The count can fail: frames that carried nothing leave it at zero, which is what makes a scenario's check
    // on it a measurement of the handoff rather than a number that is always right.
    [Test]
    public void TexturesCarriedOffTheFrameThread_AfterFramesThatCarriedNoTexture_CountsNone()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.EndFrame();
        renderer.WaitForSubmittedFrames();

        Assert.That(renderer.TexturesCarriedOffTheFrameThread, Is.Zero);
    }

    // A thread of the caller's own may create a texture while a frame is open: the scene that refills its
    // glyph atlas does it on the thread it rasterizes on. It no longer waits for the handoff at all, even with
    // the upload thread's lock held throughout. While it did wait there, counting that wait as a frame's made
    // the combined scene report "a frame waited for a load" on runs where no frame waited at all
    // (work/m4-frame-bench/progress.md, T16).
    [Test]
    public void CreateTexture_OnAnotherThreadWhileAFrameIsOpen_DoesNotWaitForTheHandoff()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);
        var pixels = new byte[FileWidth * FileHeight * OffscreenTarget.BytesPerPixel];
        using var handoffHeld = new ManualResetEventSlim();
        using var askingNow = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            lock (renderer.Uploads.WorkerGate)
            {
                handoffHeld.Set();
                letGo.Wait();
            }
        });
        Texture? made = null;
        var asking = new Thread(() =>
        {
            askingNow.Set();
            made = renderer.CreateTexture(FileWidth, FileHeight, pixels);
        });

        renderer.BeginFrame(target, ClearColour, clears: 1);
        holder.Start();
        handoffHeld.Wait();
        asking.Start();
        askingNow.Wait();
        var finished = asking.Join(ALockedOutFramesWait);
        letGo.Set();
        asking.Join();
        holder.Join();
        renderer.EndFrame();
        Uploads.Finish(renderer, target, made!);
        made!.Dispose();

        Assert.That(finished, Is.True, "the thread was still waiting for the upload thread's lock.");
    }

    // The handoff from the frame thread to the upload thread takes no lock the upload thread, or any other
    // thread, can hold: a frame that creates a texture and writes rows of another finishes while the upload
    // thread's own lock is held for the whole of it (work/frame-handoff/goal.md, T1). A thread put aside while
    // holding that lock used to make the frame wait as long as it was aside, which is what made
    // timesAFrameWaitedForALoad read 1 on CI.
    [Test]
    public void Frame_WhileTheUploadThreadsLockIsHeld_CreatesAndWritesATextureAndFinishes()
    {
        using var renderer = new Renderer(_app, Settings, _log);
        using var target = renderer.CreateOffscreenTarget(FileWidth, FileHeight);
        var pixels = new byte[FileWidth * FileHeight * OffscreenTarget.BytesPerPixel];
        var written = renderer.CreateTexture(FileWidth, FileHeight, pixels);
        Uploads.Finish(renderer, target, written);
        using var handoffHeld = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            lock (renderer.Uploads.WorkerGate)
            {
                handoffHeld.Set();
                letGo.Wait();
            }
        });
        Texture? made = null;
        var running = new Thread(() =>
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            made = renderer.CreateTexture(FileWidth, FileHeight, pixels);
            renderer.WriteTexture(written, 0, FileHeight, pixels);
            renderer.EndFrame();
        });

        holder.Start();
        handoffHeld.Wait();
        running.Start();
        var finished = running.Join(ALockedOutFramesWait);
        letGo.Set();
        holder.Join();
        running.Join();
        Uploads.Finish(renderer, target, written, made!);
        made!.Dispose();
        written.Dispose();

        Assert.That(finished, Is.True, "the frame was still waiting for the upload thread's lock.");
    }

    private Renderer Reading(ArtSource source) => new(_app, Settings, _log, source);

    private static ArtSource FileOf(byte[] file) =>
        _ => new ArtFile("base", "stone.png", new MemoryStream(file, writable: false));

    // The result of the blending m4-render-core recorded, for one channel of a premultiplied source over what
    // the target held (work/m4-render-core/progress.md, T3).
    private static byte Blended(byte source, byte sourceAlpha, byte destination) =>
        (byte)Math.Round(source + (destination * (255 - sourceAlpha) / 255.0));

    // The message of the first line the log holds at the error level, as an agent reads it.
    private string? ErrorLogged()
    {
        _log.Flush();
        foreach (var line in Encoding.UTF8.GetString(_logLines.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var parsed = JsonDocument.Parse(line);
            if (string.Equals(parsed.RootElement.GetProperty("level").GetString(), "error", StringComparison.Ordinal))
            {
                return parsed.RootElement.GetProperty("message").GetString();
            }
        }

        return null;
    }

    // A PNG file of these pixels, as a pack holds one: colour type 6, straight alpha.
    private static byte[] PictureOf(int width, int height, byte[] pixels)
    {
        using var file = new MemoryStream();
        new PngEncoder().WriteRgba(file, width, height, pixels);
        return file.ToArray();
    }

    // Every texel a colour of its own and opaque, so a texture that reached the GPU with its rows shifted,
    // mirrored or part-filled cannot pass.
    private static byte[] Numbered()
    {
        var pixels = new byte[FileWidth * FileHeight * OffscreenTarget.BytesPerPixel];
        for (var texel = 0; texel < FileWidth * FileHeight; texel++)
        {
            var at = texel * OffscreenTarget.BytesPerPixel;
            pixels[at] = (byte)(texel + 1);
            pixels[at + 1] = (byte)(255 - texel);
            pixels[at + 2] = (byte)((texel * 7) + 3);
            pixels[at + 3] = 255;
        }

        return pixels;
    }

    // A sprite covering the whole target, 1 pixel to 1 texel from the texture's top left.
    private static Sprite WholeOf(OffscreenTarget target) =>
        new(
            Vector2.Zero,
            new Vector2(target.Width, target.Height),
            new TexelRect(0, 0, target.Width, target.Height),
            White);

    // One frame drawing the whole texture 1 pixel to 1 texel over a cleared target: what the frame reported
    // and the pixels it left in the target.
    private static (FrameReport Report, byte[] Pixels) DrawTheWholeTexture(
        Renderer renderer, OffscreenTarget target, ArtTexture art)
    {
        var pixels = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
        renderer.DrawSprite(RenderPass.Scene, art, PointSampled, WholeOf(target));
        var report = renderer.EndFrame();
        target.ReadPixels(pixels);
        return (report, pixels);
    }

    // An art file whose reads record the thread that made them, so a test can tell whether the decode ran on
    // the thread that runs frames. One read of it only, as a loader reads a file once.
    private sealed class WatchedFile(byte[] file) : MemoryStream(file, writable: false)
    {
        private int _readOnThread;

        public int ReadOnThread => Volatile.Read(ref _readOnThread);

        public override int Read(byte[] buffer, int offset, int count)
        {
            Volatile.Write(ref _readOnThread, Environment.CurrentManagedThreadId);
            return base.Read(buffer, offset, count);
        }

        public override int Read(Span<byte> buffer)
        {
            Volatile.Write(ref _readOnThread, Environment.CurrentManagedThreadId);
            return base.Read(buffer);
        }
    }
}
