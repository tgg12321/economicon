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
/// The picture a line chart makes: its three layers each one batch of the interface pass, and not one pixel
/// of a series outside the scroll container the chart hangs out of (work/m5-charts/plan.json, T4).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class ChartPictureTests
{
    // Small enough that a frame on a software GPU stays well inside a fast test's second, and big enough
    // that the plot has room for a grid, a label and a line that sweeps it corner to corner.
    private const int TargetWidth = 48;
    private const int TargetHeight = 48;

    private const int ContainerHeight = 24;
    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;
    private const int Size = 8;
    private const int Font = 0;
    private const int PixelBudget = 64 * 1024;
    private const int SeriesCount = 3;
    private const int Capacity = 64;
    private const int PointsAppended = 24;
    private const int MostFramesWaitingForTheGlyphs = 64;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        PlotBackground = new Rgba(0, 0, 60, 255),
        Grid = new Rgba(0, 60, 0, 255),
        Labels = new Rgba(255, 255, 255, 255),
        LineWidth = 2,
        GridWidth = 1,
        LabelGap = 1,
        ValueGutter = 12,
        TickGutter = 10,
        TargetTicks = 2,
    };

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
    private LineChartWidget _chart = null!;
    private int _chartWidget;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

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

    /// <summary>What the scene pass fills the whole picture with, under the interface.</summary>
    private static Rgba Scene => new(10, 120, 200, 255);

    /// <summary>The colour of every series, which nothing else in the picture is drawn in.</summary>
    private static Rgba SeriesInk => new(255, 0, 255, 255);

    [Test]
    public void Draw_AChartOfThreeSeriesOverTheWholeScreen_DrawsEachLayerAsOneBatch()
    {
        CreateTheScreen(inAScrollContainer: false);

        var report = DrawUntilTheGlyphsAreDrawn();

        var pass = report.Passes[(int)RenderPass.Ui];
        Assert.Multiple(() =>
        {
            Assert.That(
                pass.Batches,
                Is.EqualTo(3),
                "one batch for the plot and its grid, one for every series and one for every label");
            Assert.That(pass.LineBatches, Is.EqualTo(1), "every series in one batch");
            Assert.That(pass.LineDrawCalls, Is.EqualTo(1));
            Assert.That(pass.LineSegmentsDrawn, Is.EqualTo(_chart.Report.Segments));
            Assert.That(_chart.Report.Segments, Is.GreaterThanOrEqualTo(SeriesCount));
        });
    }

    [Test]
    public void Draw_AChartHalfOutOfAScrollContainer_DrawsNoPixelOfASeriesBelowIt()
    {
        CreateTheScreen(inAScrollContainer: true);

        DrawOneFrameAndReadIt();

        var below = new PixelBlock(0, ContainerHeight, TargetWidth, TargetHeight - ContainerHeight);
        var inside = new PixelBlock(0, 0, TargetWidth, ContainerHeight);
        Assert.Multiple(() =>
        {
            Assert.That(
                _chart.PlotIn(_tree.RectangleOf(_chartWidget)).Height,
                Is.GreaterThan(ContainerHeight),
                "the plot reaches below the container, so an unclipped series would be drawn there");
            Assert.That(InkedPixelsOf(below), Is.Zero, "pixels of a series below the container");
            Assert.That(InkedPixelsOf(inside), Is.GreaterThan(0), "pixels of a series inside it");
            Assert.That(
                Pixels.CountOtherThan(_pixels, TargetWidth, below, Scene),
                Is.Zero,
                "pixels the chart changed below the container");
        });
    }

    /// <summary>
    /// A screen of one chart, either over the whole picture or hanging half out of a scroll container that
    /// shows only its top, with the scene left showing below it.
    /// </summary>
    private void CreateTheScreen(bool inAScrollContainer)
    {
        _chart = new LineChartWidget(_face, Size) { Style = Style };
        for (var series = 0; series < SeriesCount; series++)
        {
            var points = new ChartSeries(Capacity, 2);
            for (var tick = 0L; tick < PointsAppended; tick++)
            {
                points.Append(tick, tick + series);
            }

            _chart.Add(points, SeriesInk);
        }

        _tree = new WidgetTree();
        var parent = WidgetTree.Root;
        if (inAScrollContainer)
        {
            parent = _tree.Add(
                WidgetTree.Root,
                _tree.KindFor(WidgetTree.Scroll),
                new WidgetLayout { Width = TargetWidth, Height = ContainerHeight });
        }

        _chartWidget = _tree.Add(
            parent,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = TargetWidth, Height = TargetHeight },
            _tree.PayloadForChart(_chart));
        _tree.LayOut(TargetWidth, TargetHeight);
        _list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[64],
            new LaidOutGlyph[64 * ChartAxis.LongestLabel],
            new DrawPolyline[SeriesCount],
            new Vector2[SeriesCount * 2 * TargetWidth]);
    }

    /// <summary>How many pixels of a block are exactly the colour every series is drawn in.</summary>
    private int InkedPixelsOf(PixelBlock block) =>
        (block.Width * block.Height) - Pixels.CountOtherThan(_pixels, TargetWidth, block, SeriesInk);

    private void DrawOneFrameAndReadIt()
    {
        DrawOneFrame();
        _renderer.WaitForSubmittedFrames();
        _target.ReadPixels(_pixels);
    }

    // The scene under the interface, then the frame's interface over it, read once the glyphs have landed.
    private FrameReport DrawUntilTheGlyphsAreDrawn()
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = DrawOneFrame();
            var text = _text.Report;
            if (text.GlyphsDrawn == _list.Glyphs.Length && text.PagesWaitingForTheGpu == 0)
            {
                _renderer.WaitForSubmittedFrames();
                _target.ReadPixels(_pixels);
                return report;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames never drew every glyph from pages the GPU has."));
    }

    private FrameReport DrawOneFrame()
    {
        _text.StartFrame();
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, default);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _renderer.DrawRectangle(
            RenderPass.Scene, Vector2.Zero, new Vector2(TargetWidth, TargetHeight), Scene);
        _drawer.Draw(_list, UiScale.One, Font);
        return _renderer.EndFrame();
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
