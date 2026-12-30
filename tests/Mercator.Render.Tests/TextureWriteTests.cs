// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>
/// Writing rows of a texture that is already on the GPU, which is how a glyph atlas gets a page's new glyphs
/// there without sending the page again (work/m4-text/progress.md, T9).
/// </summary>
// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class TextureWriteTests
{
    // The texture a frame draws 1 pixel to 1 texel, so what reads back is the texture's own pixels and
    // nothing else. Small enough that a frame on a software GPU stays well inside a fast test's 1 s.
    private const int TextureWidth = 8;
    private const int TextureHeight = 4;

    private const int FirstRowWritten = 1;
    private const int RowsWritten = 2;

    // A texture whose write takes several frames: at the smallest per-frame limit a renderer takes (one row
    // of the largest texture, 16,384 bytes) its 256-byte rows go 64 to a frame, so a write of all 256 rows
    // takes four frames.
    private const int SmallestUploadBytesPerFrame = 4096 * OffscreenTarget.BytesPerPixel;
    private const int SplitWidth = 64;
    private const int SplitHeight = 256;

    // Textures of four frames each, all asked for before the write that must not wait for them; and textures
    // enough that one is always being written, however soon each write lands.
    private const int TexturesArriving = 12;
    private const int TexturesWrittenWithoutPause = 4;

    // What the upload thread had already staged when the write was given, one block for each frame in flight
    // and one more, then the write's own frame and the one that finds it done.
    private const int MostFramesAWriteWaits = RendererSettings.DefaultFramesInFlight + 1 + 2;

    // The same start, and then four frames of the texture's own with a frame of a write between each two.
    private const int MostFramesATextureWaitsBesideWrites = MostFramesAWriteWaits + (2 * 4);

    // More frames than everything a test here asks for takes, so an upload that never lands fails.
    private const int FramesOfAnUploadThatNeverLands = 256;

    private const int SpritesPerFrame = 2;

    // Enough measured frames that an allocation of a few bytes a frame could not be missed.
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 16;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheApp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        _log.Dispose();
        _app.Dispose();
    }

    // A renderer of its own for every test, so each starts from an empty upload queue: a test that leaves a
    // write half-carried would otherwise have its rows counted against the next one.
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
        _target.Dispose();
        _renderer.Dispose();
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            SpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    [Test]
    public void WriteTexture_OnceAFrameHasCarriedIt_DrawsTheNewPixelsInThoseRowsAndTheOldOnesElsewhere()
    {
        var expected = Numbered(from: 0);
        using var texture = Ready(expected);
        var written = Rows(Numbered(from: 100), FirstRowWritten, RowsWritten);
        Array.Copy(written, 0, expected, FirstRowWritten * BytesPerRow, written.Length);

        _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, written);
        Uploads.Finish(_renderer, _target, texture);
        DrawTheWholeTextureOverAClearedTarget(texture);

        Assert.Multiple(() =>
        {
            Assert.That(texture.WritesFinished, Is.EqualTo(1));
            Assert.That(texture.IsCarryingAWrite, Is.False);
            Assert.That(_pixels, Is.EqualTo(expected));
        });
    }

    [Test]
    public void WriteTexture_WhileItIsStillBeingCarried_LeavesTheTextureDrawnRatherThanSkipped()
    {
        // A write of the whole texture at the smallest per-frame limit takes four frames, so it is certainly
        // still in flight when the frame below draws from it.
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        using var target = renderer.CreateOffscreenTarget(SplitWidth, SplitHeight);
        var pixels = new byte[SplitWidth * SplitHeight * OffscreenTarget.BytesPerPixel];
        using var texture = renderer.CreateTexture(SplitWidth, SplitHeight, pixels);
        Uploads.Finish(renderer, target, texture);

        renderer.WriteTexture(texture, firstRow: 0, SplitHeight, RowAndColumnNumbered());
        var report = DrawTheWholeTextureOverAClearedTarget(renderer, target, texture, pixels);

        Assert.Multiple(() =>
        {
            Assert.That(texture.IsCarryingAWrite, Is.True, "the write landed in one frame, so nothing was in flight");
            Assert.That(texture.IsReady, Is.True, "a write never takes the texture off the screen");
            Assert.That(report.SpritesSkipped, Is.Zero);
            Assert.That(report.SpritesDrawn, Is.EqualTo(1));
        });

        Uploads.Finish(renderer, target, texture);
    }

    [Test]
    public void WriteTexture_OfMoreRowsThanOneFrameCarries_IsSplitAcrossFramesAndLandsOnItsOwnRows()
    {
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        using var target = renderer.CreateOffscreenTarget(SplitWidth, SplitHeight);
        var pixels = new byte[SplitWidth * SplitHeight * OffscreenTarget.BytesPerPixel];
        using var texture = renderer.CreateTexture(SplitWidth, SplitHeight, pixels);
        Uploads.Finish(renderer, target, texture);
        var written = RowAndColumnNumbered();
        var drawn = new byte[written.Length];

        renderer.WriteTexture(texture, firstRow: 0, SplitHeight, written);
        var (frames, most, total) = Uploads.Carry(renderer, target, texture);
        DrawTheWholeTextureOverAClearedTarget(renderer, target, texture, drawn);

        TestContext.Out.WriteLine($"{frames} frames, at most {most} bytes in one of them, {total} in all");
        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(written.Length), "the whole write reached the GPU");
            Assert.That(most, Is.EqualTo(SmallestUploadBytesPerFrame), "the most any one frame carried");
            Assert.That(frames, Is.GreaterThan(1), "the write was split across frames");

            // Every pixel carries its own row and column, so a chunk the GPU copied to the wrong row shows
            // here as the rows of another chunk, or as rows nothing ever wrote.
            Assert.That(drawn, Is.EqualTo(written));
        });
    }

    [Test]
    public void WriteTexture_WhileAnEarlierWriteIsStillBeingCarried_ThrowsSayingToWaitForIt()
    {
        using var texture = Ready(Numbered(from: 0));
        var written = Rows(Numbered(from: 100), FirstRowWritten, RowsWritten);
        _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, written);

        Assert.That(
            () => _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, written),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains("before writing to it again"));

        Uploads.Finish(_renderer, _target, texture);
    }

    [Test]
    public void WriteTexture_OfATextureStillBeingCarriedToTheGpuForTheFirstTime_ThrowsSayingToWaitForIt()
    {
        var texture = _renderer.CreateTexture(TextureWidth, TextureHeight, Numbered(from: 0));

        Assert.That(
            () => _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, Rows(Numbered(from: 100), FirstRowWritten, RowsWritten)),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains("before writing rows of it"));

        Uploads.Finish(_renderer, _target, texture);
        texture.Dispose();
    }

    [TestCase(-1, RowsWritten)]
    [TestCase(0, 0)]
    [TestCase(0, -1)]
    [TestCase(TextureHeight, 1)]
    [TestCase(TextureHeight - 1, 2)]
    public void WriteTexture_OfRowsThatAreNotInsideTheTexture_Throws(int firstRow, int rows)
    {
        using var texture = Ready(Numbered(from: 0));

        Assert.That(
            () => _renderer.WriteTexture(texture, firstRow, rows, new byte[Math.Max(rows, 0) * BytesPerRow]),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void WriteTexture_OfPixelsThatAreNotTheRowsItWrites_ThrowsNamingTheBytesItNeeds()
    {
        using var texture = Ready(Numbered(from: 0));

        Assert.That(
            () => _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, new byte[BytesPerRow]),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains($"{RowsWritten * BytesPerRow} bytes"));
    }

    [Test]
    public void WriteTexture_OfADisposedTexture_Throws()
    {
        var texture = Ready(Numbered(from: 0));
        texture.Dispose();

        Assert.That(
            () => _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, Rows(Numbered(from: 100), FirstRowWritten, RowsWritten)),
            Throws.InstanceOf<ObjectDisposedException>());
    }

    [Test]
    public void Dispose_OfATextureWhoseWriteIsStillBeingCarried_ThrowsNamingTheTexturesSize()
    {
        var texture = Ready(Numbered(from: 0));
        _renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, Rows(Numbered(from: 100), FirstRowWritten, RowsWritten));

        Assert.That(
            texture.Dispose,
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains($"{TextureWidth} by {TextureHeight}"));

        Uploads.Finish(_renderer, _target, texture);
        texture.Dispose();
    }

    // A texture already on screen is written to because what it shows has changed: a glyph atlas that starts
    // over leaves its text undrawn until the write lands. Art asked for a moment before must not hold that up
    // for as long as all of it takes: a hundred textures left the readouts short of their glyphs for 237 frames
    // on the machines that draw in software, where every one of them is decoded within a frame.
    [Test]
    public void WriteTexture_BehindTexturesArrivingForTheFirstTime_LandsWithoutWaitingForThemAll()
    {
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        using var onScreen = Ready(renderer, Numbered(from: 0));
        var arriving = ArrivingForTheFirstTime(renderer, TexturesArriving);

        renderer.WriteTexture(
            onScreen, FirstRowWritten, RowsWritten, Rows(Numbered(from: 100), FirstRowWritten, RowsWritten));
        var frames = FramesUntil(renderer, () => !onScreen.IsCarryingAWrite);

        Uploads.Finish(renderer, _target, arriving);
        Array.ForEach(arriving, texture => texture.Dispose());
        Assert.That(frames, Is.LessThanOrEqualTo(MostFramesAWriteWaits));
    }

    // And the other way round: textures written again as soon as each write lands, as a page of text that
    // changes every frame is, leave the frames room for a texture on its way for the first time.
    [Test]
    public void CreateTexture_WhileOthersAreWrittenWithoutPause_StillArrives()
    {
        using var renderer = new Renderer(_app, Settings with { UploadBytesPerFrame = SmallestUploadBytesPerFrame }, _log);
        var written = ArrivingForTheFirstTime(renderer, TexturesWrittenWithoutPause);
        Uploads.Finish(renderer, _target, written);
        var pixels = RowAndColumnNumbered();
        WriteEachThatIsCarryingNothing(renderer, written, pixels);

        var arriving = ArrivingForTheFirstTime(renderer, 1);
        var frames = FramesUntil(renderer, () =>
        {
            WriteEachThatIsCarryingNothing(renderer, written, pixels);
            return arriving[0].IsReady;
        });

        Uploads.Finish(renderer, _target, [.. written, .. arriving]);
        Array.ForEach([.. written, .. arriving], texture => texture.Dispose());
        Assert.That(frames, Is.LessThanOrEqualTo(MostFramesATextureWaitsBesideWrites));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void WriteTexture_FrameAfterFrame_AllocatesNothingOnEitherThread(int depth)
    {
        using var renderer = new Renderer(_app, Settings with { FramesInFlight = depth }, _log);
        using var texture = Ready(renderer, Numbered(from: 0));
        var written = Rows(Numbered(from: 100), FirstRowWritten, RowsWritten);

        var bytes = Allocation.MeasureEveryThread(
            WarmUpFrames,
            MeasuredFrames,
            _ => WriteAndCarryAFrame(renderer, texture, written),
            () => renderer.BytesTheUploadThreadAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(texture.WritesFinished, Is.EqualTo(WarmUpFrames + MeasuredFrames),
                "each warm-up and measured frame must carry its own write");
            Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(bytes.OnOtherThreads, Is.Zero, "the upload thread");
        });

        Uploads.Finish(renderer, _target, texture);
    }

    private static int BytesPerRow => TextureWidth * OffscreenTarget.BytesPerPixel;

    // A texture whose pixels have all reached the GPU, which is what a write asks of it.
    private Texture Ready(byte[] pixels) => Ready(_renderer, pixels);

    private Texture Ready(Renderer renderer, byte[] pixels)
    {
        var texture = renderer.CreateTexture(TextureWidth, TextureHeight, pixels);
        Uploads.Finish(renderer, _target, texture);
        return texture;
    }

    // Textures of four frames each, handed over with none of their pixels on the GPU yet.
    private static Texture[] ArrivingForTheFirstTime(Renderer renderer, int textures)
    {
        var arriving = new Texture[textures];
        for (var texture = 0; texture < textures; texture++)
        {
            arriving[texture] = renderer.CreateTexture(SplitWidth, SplitHeight, RowAndColumnNumbered());
        }

        return arriving;
    }

    private static void WriteEachThatIsCarryingNothing(Renderer renderer, Texture[] textures, byte[] pixels)
    {
        foreach (var texture in textures)
        {
            if (!texture.IsCarryingAWrite)
            {
                renderer.WriteTexture(texture, firstRow: 0, SplitHeight, pixels);
            }
        }
    }

    // Frames that each carry whatever is staged, until what the test waits for has landed.
    private int FramesUntil(Renderer renderer, Func<bool> landed)
    {
        var frames = 0;
        while (!landed() && frames < FramesOfAnUploadThatNeverLands)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(30)), Is.True);
            renderer.BeginFrame(_target, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
            frames++;
        }

        return frames;
    }

    // Every texel a colour of its own, so a write that landed on the wrong rows cannot pass.
    private static byte[] Numbered(int from)
    {
        var pixels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
        for (var texel = 0; texel < TextureWidth * TextureHeight; texel++)
        {
            var at = texel * OffscreenTarget.BytesPerPixel;
            pixels[at] = (byte)(texel + from + 1);
            pixels[at + 1] = (byte)(255 - texel - from);
            pixels[at + 2] = (byte)((texel * 7) + from + 3);
            pixels[at + 3] = 255;
        }

        return pixels;
    }

    private static byte[] Rows(byte[] pixels, int firstRow, int rows) =>
        pixels.AsSpan(firstRow * BytesPerRow, rows * BytesPerRow).ToArray();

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

    // One frame of a caller that keeps a texture's rows up to date: it writes again as soon as the write
    // before has landed, which is what a glyph atlas filling up does.
    private void WriteAndCarryAFrame(Renderer renderer, Texture texture, ReadOnlyMemory<byte> written)
    {
        if (!texture.IsCarryingAWrite)
        {
            renderer.WriteTexture(texture, FirstRowWritten, RowsWritten, written);
        }

        // Each measured frame carries a write, even if the upload thread has not been scheduled yet.
        // This wait allocates nothing; the warm-up exercises it before either thread is measured.
        if (!renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(30)))
        {
            Assert.Fail("The upload thread did not stage the texture write within 30 s.");
        }

        renderer.BeginFrame(_target, ClearColour, clears: 1);
        renderer.EndFrame();
        renderer.WaitForSubmittedFrames();
    }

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
}
