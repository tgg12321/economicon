// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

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

    private const int SpritesPerFrame = 2;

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
    public void CreateTheAppTheRendererAndTheTarget()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TextureWidth, TextureHeight);
        _pixels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
        _largestPixels = new byte[LargestSide * LargestSide * OffscreenTarget.BytesPerPixel];
    }

    [OneTimeTearDown]
    public void DisposeTheTargetTheRendererAndTheApp()
    {
        _target.Dispose();
        _renderer.Dispose();
        _log.Dispose();
        _app.Dispose();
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

    [Test]
    public void CreateTexture_BeforeAFrameHasCarriedItsPixels_GivesATextureThatIsNotReady()
    {
        var texture = Created();

        try
        {
            Assert.That(texture.IsReady, Is.False);
        }
        finally
        {
            Uploads.Finish(_renderer, _target, texture);
            texture.Dispose();
        }
    }

    [Test]
    public void CreateTexture_CopiesThePixelsIntoStagingMemory_OnAThreadThatIsNotTheOneRunningFrames()
    {
        using var watched = new WatchedPixels(Numbered());

        var texture = _renderer.CreateTexture(TextureWidth, TextureHeight, watched.Memory);
        try
        {
            Uploads.Finish(_renderer, _target, texture);

            Assert.Multiple(() =>
            {
                Assert.That(watched.ReadOnThread, Is.Not.Zero, "the pixels were never read");
                Assert.That(watched.ReadOnThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
            });
        }
        finally
        {
            texture.Dispose();
        }
    }

    [Test]
    public void DrawSprite_OfATextureWhoseUploadHasNotFinished_DrawsNothingAndCountsItSkipped()
    {
        using var texture = Created();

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

        Uploads.Finish(_renderer, _target, texture);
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
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        var report = _renderer.EndFrame();

        Assert.That(report.UploadedBytes, Is.Zero);
    }

    [Test]
    public void Upload_OfTheLargestTexture_IsSplitAcrossFramesByThePerFrameLimit()
    {
        using var texture = _renderer.CreateTexture(LargestSide, LargestSide, _largestPixels);

        var (frames, most, total) = FramesUntilReady(_renderer, _target, texture);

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
    public void Frames_AfterASplitUploadFinishes_DrawEveryTexelFromTheRowItWasGivenIn()
    {
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        using var target = renderer.CreateOffscreenTarget(SplitWidth, SplitHeight);
        var expected = RowAndColumnNumbered();
        using var texture = renderer.CreateTexture(SplitWidth, SplitHeight, expected);
        var drawn = new byte[expected.Length];

        var (frames, most, _) = FramesUntilReady(renderer, target, texture);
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

    [Test]
    public void Frames_WhileTheLargestTextureIsStillUploading_AllocateNothingOnEitherThread()
    {
        using var texture = _renderer.CreateTexture(LargestSide, LargestSide, _largestPixels);

        var bytes = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, _ => ClearedFrame(), () => _renderer.BytesTheUploadThreadAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(texture.IsReady, Is.False, "the upload had finished, so the frames measured nothing");
            Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(bytes.OnOtherThreads, Is.Zero, "the upload thread");
        });

        Uploads.Finish(_renderer, _target, texture);
    }

    [Test]
    public void Dispose_OfATextureWhoseUploadHasNotFinished_ThrowsNamingTheTexturesSize()
    {
        var texture = Created();

        Assert.That(
            texture.Dispose,
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains($"{TextureWidth} by {TextureHeight}"));

        Uploads.Finish(_renderer, _target, texture);
        texture.Dispose();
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

    private void ClearedFrame()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.EndFrame();
    }

    // How many frames the texture took, the most any one of them carried, and what they carried in all.
    private static (int Frames, int Most, long Total) FramesUntilReady(
        Renderer renderer, OffscreenTarget target, Texture texture)
    {
        var frames = 0;
        var most = 0;
        var total = 0L;
        while (!texture.IsReady && frames < 4 * FramesForTheLargestTexture)
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            var report = renderer.EndFrame();
            most = Math.Max(most, report.UploadedBytes);
            total += report.UploadedBytes;
            frames++;
        }

        return (frames, most, total);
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
