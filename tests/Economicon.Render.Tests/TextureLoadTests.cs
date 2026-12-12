// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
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

    private static readonly NamespacedId Stone = new("base:stone");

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

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    [Test]
    public void LoadTexture_ReadsAndDecodesTheArtFile_OnAThreadThatIsNotTheOneRunningFrames()
    {
        using var file = new WatchedFile(PictureOf(FileWidth, FileHeight, Numbered()));
        using var renderer = Reading(_ => new ArtFile("stone.png", file));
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
        var drawn = DrawTheWholeTexture(renderer, target, art);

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
        var drawn = DrawTheWholeTexture(renderer, target, art);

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

    private Renderer Reading(ArtSource source) => new(_app, Settings, _log, source);

    private static ArtSource FileOf(byte[] file) =>
        _ => new ArtFile("stone.png", new MemoryStream(file, writable: false));

    // The result of the blending m4-render-core recorded, for one channel of a premultiplied source over what
    // the target held (work/m4-render-core/progress.md, T3).
    private static byte Blended(byte source, byte sourceAlpha, byte destination) =>
        (byte)Math.Round(source + (destination * (255 - sourceAlpha) / 255.0));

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

    // One frame drawing the whole texture 1 pixel to 1 texel over a cleared target, and the pixels it left.
    private static byte[] DrawTheWholeTexture(Renderer renderer, OffscreenTarget target, ArtTexture art)
    {
        var pixels = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
        renderer.DrawSprite(
            RenderPass.Scene,
            art,
            PointSampled,
            new Sprite(
                Vector2.Zero,
                new Vector2(target.Width, target.Height),
                new TexelRect(0, 0, target.Width, target.Height),
                White));
        renderer.EndFrame();
        target.ReadPixels(pixels);
        return pixels;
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
