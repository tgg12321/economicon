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
/// Drawing text across a refill: when the atlas runs out of room it evicts everything, so the pixels the GPU
/// holds for a page are no longer the pixels the page has, and nothing may be drawn from that page until the
/// cleared page has reached the GPU again (work/m4-text/plan.json, T12).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class TextDrawerRefillTests
{
    // Room for one letter of the box font at this fixture's size and not two: 'A' takes 50 of the page's 96
    // pixels and 'B' needs 66, so the second letter asked for has nowhere to go and forces a refill. A page
    // this size also takes three frames to reach the GPU, as a real page far larger than the per-frame upload
    // limit does: a page that landed within the one frame that asked for it would hide the bug this fixture
    // is about.
    private const int PageSize = 96;
    private const int Pages = 1;
    private const int Padding = 1;

    private const int Size = 96;

    // Half the size, whose 'A' is 24 pixels square and fits in the 46 the first letter leaves beside it, so a
    // second letter can be added to a page the GPU already holds without a refill.
    private const int HalfSize = 48;

    // Room for the largest of those letters under the origin, and no more: a frame of a target this size is
    // well inside a fast test's second on a software GPU.
    private const int TargetWidth = 80;
    private const int TargetHeight = 80;

    // The smallest a renderer takes: one row of the largest texture it allows (4096 pixels), which is what
    // makes a page of this size take more than one frame to reach the GPU.
    private const int SmallestUploadBytesPerFrame = 4096 * OffscreenTarget.BytesPerPixel;

    private const int Font = 0;
    private const int PixelBudget = 64 * 1024;

    // Guard against failure to converge: request/rasterize/enqueue, then upload staged chunks, then draw.
    // The per-frame upload limit can split a page; waiting for staging costs time rather than frames.
    private const int MostFramesWaitingForTheGlyphs = 64;

    // Where the pen (0), 'B''s left bearing (1) and the origin's x (3) put its box, and where the baseline
    // (the face's ascent of 72, from the origin's y of 4), and the glyph's top (-64), put it.
    private static readonly PixelBlock RefilledBox = new(4, 12, 64, 64);

    // Where the same letter at half the size lands: the pen (0), its left bearing (1) and the origin's x (3),
    // and the baseline (the face's ascent of 36 at this size, from the origin's y of 4) with the glyph's top
    // (-24).
    private static readonly PixelBlock AddedBox = new(4, 16, 24, 24);

    private App _app;
    private JsonLinesLog _log;
    private BoxFontFace _face;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _firstPicture;
    private byte[] _settledPicture;
    private GlyphAtlas _atlas;
    private GlyphSupply _supply;
    private RendererWatchingWrites _writes;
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

    [SetUp]
    public void CreateTheRendererAndTheDrawer()
    {
        _face = new BoxFontFace();
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _firstPicture = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
        _settledPicture = new byte[_firstPicture.Length];
        _atlas = new GlyphAtlas(PageSize, Pages, Padding);
        _supply = new GlyphSupply(
            _atlas,
            BoxFonts.Ready(_log.CreateLogger("engine:text"), new FontFiles(), _face),
            PixelBudget,
            _log.CreateLogger("engine:text"));
        _writes = new RendererWatchingWrites(_renderer);
        _drawer = new TextDrawer(_writes, _supply);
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
            SmallestUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Vector2 Origin => new(3, 4);

    [Test]
    public void Draw_AcrossARefill_ShowsTheRefilledGlyphAndNotTheGlyphItReplaced()
    {
        var evicted = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, evicted);
        DrawUntilTheTextHasSettled(evicted.Length, () => DrawOneFrame(evicted, Size));
        var refilling = new LaidOutGlyph[1];
        TextLayout.Of("B", _face, Size, TargetWidth, refilling);

        var report = DrawUntilTheTextHasSettled(refilling.Length, () => DrawOneFrame(refilling, Size));

        Assert.Multiple(() =>
        {
            Assert.That(report.Atlas.Refills, Is.EqualTo(1), "the refills the second letter forced");

            // The settled picture is the letter and nothing else, so the comparison below is between two
            // pictures of a glyph and not between two empty frames.
            Assert.That(
                Pixels.CountOtherThan(
                    _settledPicture, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(RefilledBox.Width * RefilledBox.Height),
                "the pixels the settled letter changed");
            Assert.That(
                Pixels.CountDifferingFrom(_firstPicture, _settledPicture),
                Is.Zero,
                "the pixels of the first frame that drew the letter differing from the settled frame");
        });
    }

    [Test]
    public void Draw_AGlyphAddedToAPageTheGpuHas_DrawsItInTheFrameItWasPlaced()
    {
        var landed = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, landed);
        DrawUntilTheTextHasSettled(landed.Length, () => DrawOneFrame(landed, Size));
        var added = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, HalfSize, TargetWidth, added);

        // The first frame asks for the smaller letter, the sending thread places it and writes its rows, and
        // the next frame draws it while those rows are still on their way.
        DrawOneFrame(added, HalfSize);
        RasterizeAndSendOnAThreadOfItsOwn();
        var report = DrawOneFrame(added, HalfSize);

        Assert.Multiple(() =>
        {
            Assert.That(report.Atlas.Refills, Is.Zero, "the refills a letter that fits beside the first forced");
            Assert.That(report.GlyphsDrawn, Is.EqualTo(1), "the glyphs the frame drew");
            Assert.That(report.GlyphsPending, Is.Zero, "the glyphs the frame held back");
            Assert.That(report.PagesWaitingForTheGpu, Is.EqualTo(1), "the pages whose last rows are on their way");
        });
    }

    /// <summary>
    /// A frame may draw a glyph the moment it is placed, so from then until the rows it wrote have reached
    /// the GPU the page it went on has to count as one a frame is waiting for. Handing the write to the
    /// renderer is part of that wait: a page that stopped counting while its rows were being handed over
    /// would let whoever waits for the text to settle take its picture without the glyph in it.
    /// </summary>
    [Test]
    public void Report_WhileAGlyphsRowsAreHandedToTheRenderer_CountsThatPageWaiting()
    {
        var landed = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, landed);
        DrawUntilTheTextHasSettled(landed.Length, () => DrawOneFrame(landed, Size));
        var added = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, HalfSize, TargetWidth, added);
        DrawOneFrame(added, HalfSize);
        var waiting = -1;
        _writes.BeforeWritingATexture = () => waiting = _drawer.Report.PagesWaitingForTheGpu;

        RasterizeAndSendOnAThreadOfItsOwn();

        Assert.That(waiting, Is.EqualTo(1), "the pages the report counted waiting as the write was handed over");
    }

    /// <summary>
    /// A glyph placed on a page the GPU already holds reaches the GPU too: its rows are written over a page
    /// that has landed, and whoever waits for the text to settle has to end up with the glyph's own pixels
    /// and not the nothing the page held where it went.
    /// </summary>
    [Test]
    public void Draw_AGlyphAddedToAPageTheGpuHas_ShowsItsOwnPixelsOnceTheTextHasSettled()
    {
        var landed = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, landed);
        DrawUntilTheTextHasSettled(landed.Length, () => DrawOneFrame(landed, Size));
        var added = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, HalfSize, TargetWidth, added);

        var report = DrawUntilTheTextHasSettled(added.Length, () => DrawOneFrame(added, HalfSize));

        Assert.Multiple(() =>
        {
            Assert.That(report.Atlas.Refills, Is.Zero, "the refills a letter that fits beside the first forced");
            Assert.That(
                Pixels.CountOtherThan(
                    _settledPicture, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(AddedBox.Width * AddedBox.Height),
                "the pixels the added letter changed");
        });
    }

    // Draws frames, rasterizing and sending between them, until the text is drawn and its pages have landed.
    // Keeps the picture of the first frame that drew the text and the picture of the frame that settled it,
    // so a test can hold the two against each other.
    private TextFrameReport DrawUntilTheTextHasSettled(int glyphs, Func<TextFrameReport> drawFrame)
    {
        var drawn = false;
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = drawFrame();
            if (report.GlyphsDrawn == glyphs && !drawn)
            {
                _target.ReadPixels(_firstPicture);
                drawn = true;
            }

            if (report.GlyphsDrawn == glyphs && report.PagesWaitingForTheGpu == 0)
            {
                _target.ReadPixels(_settledPicture);
                return report;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        Assert.Fail(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames did not draw {glyphs} glyphs from pages the GPU has."));
        return default;
    }

    // The report as the frame drew it: the page's rows land where the frame ends, so what the drawing saw is
    // read before that.
    private TextFrameReport DrawOneFrame(LaidOutGlyph[] glyphs, int size)
    {
        _drawer.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _drawer.Draw(RenderPass.Ui, glyphs, Font, size, Origin, White, sortKey: 0);
        var report = _drawer.Report;
        _renderer.EndFrame();
        return report;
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
            GlyphUploads.WaitForAChunk(_renderer);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}
