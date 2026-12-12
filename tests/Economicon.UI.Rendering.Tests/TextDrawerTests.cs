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
    // Big enough for a line of the box font at 16 pixels, small enough that a frame on a software GPU stays
    // well inside a fast test's 1 s.
    private const int TargetWidth = 32;
    private const int TargetHeight = 24;

    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;

    private const int Size = 16;
    private const int Font = 0;

    // 'A' in the box font: an 8 by 8 box, 1 pixel right of the pen and 8 pixels above the baseline.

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

    private static Vector2 Origin => new(3, 4);

    // Where the pen (0), the glyph's left bearing (1) and the origin's x (3) put the box, and where the
    // baseline (12), the glyph's top (-8) and the origin's y (4) put it.
    private static PixelBlock GlyphBox => new(4, 8, 8, 8);

    [Test]
    public void Draw_AGlyphOnAPageTheGpuHas_PutsItsCoverageWhereTheLayoutPutIt()
    {
        var glyphs = new LaidOutGlyph[1];
        var text = TextLayout.Of("A", _face, Size, TargetWidth, glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs);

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

    private TextFrameReport DrawUntilThePagesHaveTheGlyphs(LaidOutGlyph[] glyphs)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = DrawOneFrame(glyphs);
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

    private TextFrameReport DrawOneFrame(LaidOutGlyph[] glyphs)
    {
        _drawer.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _drawer.Draw(RenderPass.Ui, glyphs, Font, Size, Origin, White);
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
