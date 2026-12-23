// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// Drawing a frame of interface through the renderer: every quad, then every glyph run, each under the clip
/// it was written with and at the pixels the scale puts it at (work/m5-layout-tree/plan.json, T7).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class UiDrawerTests
{
    // Room for the box font at 16 pixels with space above and below it, and small enough that a frame on a
    // software GPU stays well inside a fast test's 1 s.
    private const int TargetWidth = 32;
    private const int TargetHeight = 32;

    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;

    private const int Size = 16;
    private const int Font = 0;
    private const int PixelBudget = 64 * 1024;

    // Enough entries of each kind that one draw call per entry would be plain in the frame report.
    private const int ManyQuads = 8;
    private const int ManyRuns = 8;

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private App _app;
    private JsonLinesLog _log;
    private BoxFontFace _face;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private GlyphAtlas _atlas;
    private GlyphSupply _supply;
    private TextDrawer _text;
    private UiDrawer _drawer;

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
    public void CreateTheRendererAndTheDrawers()
    {
        _face = new BoxFontFace();
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
        _atlas = new GlyphAtlas(PageSize, Pages, Padding);
        _supply = new GlyphSupply(
            _atlas,
            BoxFonts.Ready(_log.CreateLogger("engine:text"), face: _face),
            PixelBudget,
            _log.CreateLogger("engine:text"));
        _text = new TextDrawer(_renderer, _supply);
        _drawer = new UiDrawer(_renderer, _text);

        // The texel the renderer fills rectangles from reaches the GPU before the first picture is read.
        Uploads.Finish(_renderer, _target);
    }

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _text.Dispose();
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

    // A colour of its own in every channel for each quad, so a pixel says which of the two was drawn last and
    // neither can be mistaken for the clear colour or for a glyph's coverage.
    private static Rgba Below => new(10, 120, 200, 255);

    private static Rgba Above => new(200, 20, 120, 255);

    // Where a run written at the top left of (3, 4) puts the box of 'A': its pen (0) and left bearing (1)
    // across, and its baseline (12) and the glyph's top (-8) down.
    private static PixelBlock GlyphBox => new(4, 8, 8, 8);

    [Test]
    public void Draw_AListOfQuadsAndAGlyphRun_DrawsTheQuadsInOrderAndTheGlyphsOverThem()
    {
        var glyphs = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, glyphs);
        var list = AList();
        list.AddQuad(new LaidOutRect(0, 0, 24, 28), Below);
        list.AddQuad(new LaidOutRect(4, 20, 8, 4), Above);
        list.AddGlyphRun(new LaidOutRect(3, 4, 16, 16), Size, White, glyphs);

        var report = DrawUntilTheGlyphsAreDrawn(glyphs.Length, list, UiScale.One);

        Assert.Multiple(() =>
        {
            Assert.That(report.Passes[(int)RenderPass.Ui].SpritesDrawn, Is.EqualTo(3));

            // Above the second quad and clear of the glyphs, the first quad is all there is.
            Assert.That(
                Pixels.CountOtherThan(_pixels, TargetWidth, new PixelBlock(0, 0, 24, 8), Below),
                Is.Zero,
                "the part of the first quad above the second");

            // The second quad was written after the first, so it is drawn over it.
            Assert.That(
                Pixels.CountOtherThan(_pixels, TargetWidth, new PixelBlock(4, 20, 8, 4), Above),
                Is.Zero,
                "the second quad");

            // The glyph run was written after both, so its fully covered top row is white over the first quad.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels, TargetWidth, new PixelBlock(GlyphBox.Left, GlyphBox.Top, GlyphBox.Width, 1), White),
                Is.Zero,
                "the top row of the glyph's box");
        });
    }

    [Test]
    public void Draw_ManyQuadsAndGlyphRunsUnderOneClip_IsOneBatchPerTexture()
    {
        var glyphs = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, glyphs);
        var list = AList();
        for (var quad = 0; quad < ManyQuads; quad++)
        {
            list.AddQuad(new LaidOutRect(quad * 2, 0, 2, 2), Below);
        }

        for (var run = 0; run < ManyRuns; run++)
        {
            list.AddGlyphRun(new LaidOutRect(3, 4 + run, 16, 16), Size, White, glyphs);
        }

        var report = DrawUntilTheGlyphsAreDrawn(ManyRuns * glyphs.Length, list, UiScale.One);
        var pass = report.Passes[(int)RenderPass.Ui];

        Assert.Multiple(() =>
        {
            Assert.That(pass.SpritesDrawn, Is.EqualTo(ManyQuads + (ManyRuns * glyphs.Length)));

            // The quads all come from the renderer's own texel and the glyphs all from one atlas page, and
            // every quad is drawn before any glyph, so the frame is two runs of neighbours.
            Assert.That(pass.Batches, Is.EqualTo(2), "batches");
            Assert.That(pass.DrawCalls, Is.EqualTo(2), "draw calls");
        });
    }

    [Test]
    public void Draw_AQuadReachingOutOfItsClip_DrawsOnlyThePartInsideAtItsScaledPixels()
    {
        // Twice the pixels per logical unit, so the clip and the quad land at twice the numbers written here.
        var scale = UiScale.OfRatio(2, 1);
        var list = new UiDrawList(new DrawQuad[1], [], []);
        list.StartFrame(new LaidOutRect(0, 0, TargetWidth / 2, TargetHeight / 2));
        list.ClipTo(new LaidOutRect(2, 2, 4, 4));
        list.AddQuad(new LaidOutRect(3, 3, 4, 4), Above);

        var report = DrawOneFrame(list, scale);
        _renderer.WaitForSubmittedFrames();
        _target.ReadPixels(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.Passes[(int)RenderPass.Ui].SpritesDrawn, Is.EqualTo(1));

            // The quad covers pixels 6 to 13 and the clip pixels 4 to 11, so what is drawn is the 6 by 6
            // block they share.
            Assert.That(
                Pixels.CountOtherThan(_pixels, TargetWidth, new PixelBlock(6, 6, 6, 6), Above),
                Is.Zero,
                "the part of the quad inside the clip");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(6 * 6),
                "the pixels the quad changed");
        });
    }

    [Test]
    public void Draw_AGlyphRunAtAScaleOtherThanOne_PutsItsOriginAtTheScaledPixels()
    {
        var scale = UiScale.OfRatio(2, 1);
        var glyphs = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, glyphs);
        var list = new UiDrawList([], new DrawGlyphRun[1], new LaidOutGlyph[1]);
        list.StartFrame(new LaidOutRect(0, 0, TargetWidth / 2, TargetHeight / 2));

        // Half of the origin the unscaled test draws at, so the glyphs land in the same box as there.
        list.AddGlyphRun(new LaidOutRect(1, 2, 8, 8), Size, White, glyphs);

        DrawUntilTheGlyphsAreDrawn(glyphs.Length, list, scale);

        // The run's own position is scaled, and the glyph's place inside the run is already in pixels: the
        // box is one pixel right of the scaled origin and its baseline below it, as at a scale of one.
        Assert.That(
            Pixels.CountOtherThan(
                _pixels, TargetWidth, new PixelBlock(GlyphBox.Left - 1, GlyphBox.Top, GlyphBox.Width, 1), White),
            Is.Zero,
            "the top row of the glyph's box");
    }

    // A list with room for everything the tests above write, drawing into the whole target in logical units
    // that are pixels.
    private static UiDrawList AList()
    {
        var list = new UiDrawList(
            new DrawQuad[ManyQuads], new DrawGlyphRun[ManyRuns], new LaidOutGlyph[ManyRuns]);
        list.StartFrame(new LaidOutRect(0, 0, TargetWidth, TargetHeight));
        return list;
    }

    private FrameReport DrawOneFrame(UiDrawList list, UiScale scale)
    {
        _text.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _drawer.Draw(list, scale, Font);
        return _renderer.EndFrame();
    }

    private FrameReport DrawUntilTheGlyphsAreDrawn(int glyphs, UiDrawList list, UiScale scale)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = DrawOneFrame(list, scale);
            var text = _text.Report;
            if (text.GlyphsDrawn == glyphs && text.PagesWaitingForTheGpu == 0)
            {
                _renderer.WaitForSubmittedFrames();
                _target.ReadPixels(_pixels);
                return report;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames drew fewer than {glyphs} glyphs from pages the GPU has."));
    }

    // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread that
    // opens the frames (design section 4.2), so a test does them where a game's loading thread would.
    private void RasterizeAndSendOnAThreadOfItsOwn()
    {
        var work = new ThreadOfItsOwn(() => _text.SendGlyphsToTheGpu());
        work.Join();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private void FinishThePageUploads()
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && _text.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            GlyphUploads.WaitForAChunk(_renderer);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}
