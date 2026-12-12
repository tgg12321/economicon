// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// Drawing laid-out text: the atlas's pages reach the GPU as textures the renderer carries, and every glyph
/// is a quad of the page it was rasterized into (work/m4-text/plan.json, T9).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class TextDrawerTests
{
    // Big enough for two lines of the box font at 16 pixels, small enough that a frame on a software GPU
    // stays well inside a fast test's 1 s.
    private const int TargetWidth = 32;
    private const int TargetHeight = 40;

    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;

    private const int Size = 16;
    private const int Font = 0;

    private const int PixelBudget = 64 * 1024;

    // Three frames are enough for one page (the first finds the atlas empty, the second carries the page,
    // the third draws from it); the rest of the bound is for a page a per-frame upload limit splits.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private App _app;
    private JsonLinesLog _log;
    private BoxFontFace _face;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private GlyphAtlas _atlas;
    private GlyphSupply _supply;
    private TextDrawer _drawer;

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

    // A renderer, an atlas and a drawer of their own for every test, so each starts with an empty atlas and
    // an empty upload queue.
    [SetUp]
    public void CreateTheRendererAndTheDrawer()
    {
        _face = new BoxFontFace();
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
        _atlas = new GlyphAtlas(PageSize, Pages, Padding);
        _supply = new GlyphSupply(
            _atlas,
            BoxFonts.Ready(_log.CreateLogger("engine:text"), new FontFiles(), _face),
            PixelBudget,
            _log.CreateLogger("engine:text"));
        _drawer = new TextDrawer(_renderer, _supply);
    }

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _drawer.Dispose();
        _target.Dispose();
        _renderer.Dispose();
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            RendererSettings.DefaultSpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    // A tint of its own in every channel, so a pixel in it cannot be mistaken for the coverage, the clear
    // colour or white.
    private static Rgba Tint => new(200, 100, 50, 255);

    private static Vector2 Origin => new(3, 4);

    // Where the pen (0), the glyph's left bearing (1) and the origin's x (3) put the box, and where the
    // baseline (12), the glyph's top (-8) and the origin's y (4) put it.
    private static PixelBlock GlyphBox => new(4, 8, 8, 8);

    // 'A' of "AB" on the first line: the same box as above, since the pen starts a line at 0.
    private static PixelBlock FirstBox => GlyphBox;

    // 'B' after 'A''s advance of 10 (its 8 pixels, its bearing and the 1 pixel to its right), no kerning
    // between them, and 10 pixels tall above the first baseline (12) from the origin's y (4).
    private static PixelBlock SecondBox => new(14, 6, 10, 10);

    // 'C' at the pen of the second line, whose baseline is a line height (12 + 4 + 2) below the first.
    private static PixelBlock ThirdBox => new(4, 26, 5, 8);

    [Test]
    public void Draw_AGlyphOnAPageTheGpuHas_PutsItsCoverageWhereTheLayoutPutIt()
    {
        var glyphs = new LaidOutGlyph[1];
        var text = TextLayout.Of("A", _face, Size, TargetWidth, glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs, White);

        Assert.Multiple(() =>
        {
            Assert.That(text.GlyphCount, Is.EqualTo(1));
            Assert.That(report.GlyphsDrawn, Is.EqualTo(1));
            Assert.That(report.GlyphsPending, Is.Zero);

            // The box's top row is fully covered, so a white tint leaves it exactly white.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels,
                    TargetWidth,
                    new PixelBlock(GlyphBox.Left, GlyphBox.Top, GlyphBox.Width, 1),
                    255,
                    255,
                    255,
                    255),
                Is.Zero,
                "the top row of the box");

            // The box, and nothing outside it, is something other than what the frame cleared to.
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(GlyphBox.Width * GlyphBox.Height),
                "the pixels the glyph changed");
        });
    }

    [Test]
    public void Draw_TextOverTwoLines_PutsEveryBoxWhereTheLayoutPutItInTheTint()
    {
        const string twoLines = """
            AB
            C
            """;
        var glyphs = new LaidOutGlyph[3];
        var text = TextLayout.Of(twoLines, _face, Size, TargetWidth, glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs, Tint);

        Assert.Multiple(() =>
        {
            Assert.That(text.Lines, Is.EqualTo(2));
            Assert.That(text.GlyphCount, Is.EqualTo(3));
            Assert.That(report.GlyphsDrawn, Is.EqualTo(3));
            Assert.That(report.GlyphsPending, Is.Zero);

            // A fully covered pixel takes the tint itself; a channel may be 1 out, as the GPU rounds in its
            // own fixed-point maths (Economicon.Render.Tests, T3).
            Assert.That(TopRowFurthestFromTheTint(FirstBox), Is.LessThanOrEqualTo(1), "the top row of 'A'");
            Assert.That(TopRowFurthestFromTheTint(SecondBox), Is.LessThanOrEqualTo(1), "the top row of 'B'");
            Assert.That(TopRowFurthestFromTheTint(ThirdBox), Is.LessThanOrEqualTo(1), "the top row of 'C'");

            // Every pixel of every box is drawn over, and no pixel outside them is: the three boxes hold as
            // many changed pixels as the whole target does.
            Assert.That(PixelsChangedIn(FirstBox), Is.EqualTo(Area(FirstBox)), "the pixels 'A' changed");
            Assert.That(PixelsChangedIn(SecondBox), Is.EqualTo(Area(SecondBox)), "the pixels 'B' changed");
            Assert.That(PixelsChangedIn(ThirdBox), Is.EqualTo(Area(ThirdBox)), "the pixels 'C' changed");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(Area(FirstBox) + Area(SecondBox) + Area(ThirdBox)),
                "the pixels the text changed");
        });
    }

    [Test]
    public void Draw_AGlyphWithNoCoverage_DrawsNothingAndWaitsForNothing()
    {
        // Layout leaves a space out of the glyphs it writes, so only a caller that lays out glyphs itself
        // hands one to the drawer.
        var glyphs = new[] { new LaidOutGlyph(_face.GlyphFor(' '), 0, 12) };

        DrawOneFrame(glyphs, White);
        RasterizeAndSendOnAThreadOfItsOwn();
        var report = DrawOneFrame(glyphs, White);
        _target.ReadPixels(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.GlyphsDrawn, Is.Zero);
            Assert.That(report.GlyphsPending, Is.Zero, "a glyph on no page is not pending");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.Zero,
                "the pixels the space changed");
        });
    }

    private static int Area(PixelBlock box) => box.Width * box.Height;

    private int TopRowFurthestFromTheTint(PixelBlock box) =>
        Pixels.FurthestChannelFrom(
            _pixels, TargetWidth, new PixelBlock(box.Left, box.Top, box.Width, 1), Tint);

    private int PixelsChangedIn(PixelBlock box) =>
        Pixels.CountOtherThan(
            _pixels, TargetWidth, box, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha);

    private TextFrameReport DrawUntilThePagesHaveTheGlyphs(LaidOutGlyph[] glyphs, Rgba tint)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = DrawOneFrame(glyphs, tint);
            if (report.GlyphsDrawn == glyphs.Length && report.PagesWaitingForTheGpu == 0)
            {
                _target.ReadPixels(_pixels);
                return report;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
        }

        Assert.Fail(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames drew fewer than {glyphs.Length} glyphs from pages the GPU has."));
        return default;
    }

    private TextFrameReport DrawOneFrame(LaidOutGlyph[] glyphs, Rgba tint)
    {
        _drawer.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _drawer.Draw(RenderPass.Ui, glyphs, Font, Size, Origin, tint);
        _renderer.EndFrame();
        return _drawer.Report;
    }

    // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread that
    // opens the frames (design section 4.2), so a test does them where a game's loading thread would.
    private void RasterizeAndSendOnAThreadOfItsOwn()
    {
        var work = new ThreadOfItsOwn(() => _drawer.SendGlyphsToTheGpu());
        work.Join();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private void FinishThePageUploads()
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && _drawer.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}
