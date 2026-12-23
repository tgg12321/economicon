// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in for a presentation mod charting a value of its own (design principle 3): how warm the whole
/// workshop floor has grown, tick by tick, as a line chart the mod builds, fills and draws through the
/// engine's public API alone. A chart a game or the engine can keep but a mod cannot does not exist.
/// </summary>
/// <remarks>
/// <para>
/// The history is the mod's own, on the presentation side: nothing of it travels in a publication, is saved,
/// is hashed or reaches the simulation (work/m5-charts/questions.md, A1). The mod appends one point for each
/// publication of its floor that a frame of its own reads, so publications the frame thread was too busy to
/// see leave no point and the ticks the points carry are the ones its screen really went through.
/// </para>
/// </remarks>
public sealed class WarmthTrend : IDisposable
{
    /// <summary>How wide the trend's picture is, in pixels.</summary>
    public const int Width = 192;

    /// <summary>How tall the trend's picture is, in pixels.</summary>
    public const int Height = 96;

    /// <summary>How many of the newest ticks of warmth the mod keeps, which is its ring's capacity.</summary>
    public const int TicksKept = 64;

    // Small enough that a five-digit label fits the value gutter the engine's plainest style leaves.
    private const int PixelSize = 8;

    // One page, big enough for every digit at this size, so the whole chart's text is one draw call.
    private const int PageSize = 128;

    // A pixel of nothing around each glyph, so sampling one never reaches its neighbour.
    private const int GlyphPadding = 1;

    // The whole page's worth of glyphs in one go: the trend rasterizes its digits once at load, and a budget
    // that spread this over frames would only delay the first drawn chart.
    private const int PixelBudgetPerFrame = PageSize * PageSize;

    // The biggest font file this mod would ever ship, which the library refuses to read past.
    private const int LargestFontBytes = 1024 * 1024;

    // The plot's own fill, the grid line at each labelled tick, and the series: the most quads one frame of
    // this chart writes is one plus a line of each axis's ticks, and the labels beside them are glyph runs.
    private const int MostQuads = 1 + (2 * ChartAxis.LargestTickCount);

    private const int MostGlyphRuns = 2 * ChartAxis.LargestTickCount;

    private readonly Renderer _renderer;
    private readonly OffscreenTarget _picture;
    private readonly FontLibrary _fonts;
    private readonly TextDrawer _text;
    private readonly UiDrawer _drawer;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;
    private readonly ChartSeries _warmth;
    private readonly int _font;

    private LineChartWidget? _chart;
    private BoundValues<WarmthReadings>? _bound;
    private int _chartWidget = WidgetTree.NoWidget;

    /// <summary>
    /// Opens the trend on the GPU device <paramref name="app"/> owns and registers <paramref name="file"/>
    /// as the mod's own font. The font is read, and the chart built over it, by <see cref="ReadItsFont"/>.
    /// </summary>
    public WarmthTrend(App app, JsonLinesLog log, ReadOnlyMemory<byte> file)
    {
        ArgumentNullException.ThrowIfNull(log);

        // The most glyphs one frame can write, and with the quads beside them the most sprites it can send,
        // since each reaches the GPU as a sprite of its own. Worked out here and not as a constant because a
        // presentation assembly holds no static field of its own.
        var mostGlyphs = MostGlyphRuns * ChartAxis.LongestLabel;

        // The engine numbers a game or mod tunes, passed in rather than read from a constant inside the
        // renderer (goal.md *Moddability*). One frame in flight: a chart is drawn on demand, so it wants the
        // shortest path to its pixels. Two segments a pixel column is what the reduction can hand it, and a
        // grid line of each axis is one segment more.
        _renderer = new Renderer(
            app,
            new RendererSettings(FramesInFlight: 1, MostQuads + mostGlyphs, RendererSettings.DefaultUploadBytesPerFrame)
            {
                LineSegmentsPerFrame = (2 * Width) + (2 * ChartAxis.LargestTickCount),
            },
            log);
        _picture = _renderer.CreateOffscreenTarget(Width, Height);

        var logger = log.CreateLogger(FontId.ToString());
        _fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        _font = _fonts.Register(FontId, file);
        _text = new TextDrawer(
            _renderer,
            new GlyphSupply(new GlyphAtlas(PageSize, pageCount: 1, GlyphPadding), _fonts, PixelBudgetPerFrame, logger));
        _drawer = new UiDrawer(_renderer, _text);

        // The plot's width is not known until the chart is laid out, and the chart resizes the series to it
        // from then on, so the mod names only how much history it keeps.
        _warmth = new ChartSeries(TicksKept, plotColumns: 2);

        _tree = new WidgetTree();

        // The buffers are the mod's own, sized once for the most a frame can write and never grown: one
        // polyline, and the two points a pixel column the reduction can hand it.
        _list = new UiDrawList(
            new DrawQuad[MostQuads],
            new DrawGlyphRun[MostGlyphRuns],
            new LaidOutGlyph[mostGlyphs],
            new DrawPolyline[1],
            new Vector2[2 * Width]);
    }

    /// <summary>The ID the mod's font is registered under, which is the mod's own namespace.</summary>
    public static NamespacedId FontId => new("testmod:warmth-trend");

    /// <summary>What the picture is cleared to, which is every pixel the chart does not reach.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>
    /// The colour the mod draws its own series in, which a game reads from its content and hands in. No
    /// blend of the engine's plainest grid, labels or plot fill reaches it, so a pixel of this colour in the
    /// picture was drawn by the series and by nothing else.
    /// </summary>
    public static Rgba Ink => new(0, 200, 0, 255);

    /// <summary>How many of the floor's publications the chart holds.</summary>
    public int PointsHeld => _warmth.PointsHeld;

    /// <summary>Where the last drawn frame put the plot, in logical units.</summary>
    public LaidOutRect Plot => _chart?.PlotIn(_tree.RectangleOf(_chartWidget)) ?? default;

    /// <summary>What the last drawn frame's chart cost.</summary>
    public ChartReport Report => _chart?.Report ?? default;

    /// <summary>What the last drawn frame's text drawing did, glyph by glyph and page by page.</summary>
    public TextFrameReport Text => _text.Report;

    /// <summary>
    /// Has the trend follow the floor's whole warmth as <paramref name="readings"/> publishes it, found by
    /// the name the mod's own view model gives it. Binding again follows the view model handed over last.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="readings"/> is null.</exception>
    public void Follow(WarmthReadings readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        _bound = new BoundValues<WarmthReadings>(readings);
        _bound.Charts(_warmth, nameof(WarmthReadings.FloorWarmth), readings.Whole);
    }

    /// <summary>
    /// Records what the binding reads at <paramref name="tick"/> and answers whether it recorded a point.
    /// This is what a frame of the mod's own calls with the tick of the publication it is drawing: a frame
    /// that reads a publication the chart already holds, or one in which the floor's warmth did not move,
    /// records nothing.
    /// </summary>
    /// <param name="tick">The publication's tick, which is -1 until the world has published once.</param>
    /// <exception cref="InvalidOperationException">The trend follows no view model yet.</exception>
    public bool Record(long tick)
    {
        if (_bound is null)
        {
            throw new InvalidOperationException(
                "The warmth trend records nothing until it follows a view model; call Follow first.");
        }

        return _bound.Refresh(tick) > 0;
    }

    /// <summary>
    /// Fills the chart from a history the mod kept itself, replacing whatever it held: what a game does when
    /// it opens a screen over ticks whose publications the screen never saw.
    /// </summary>
    public void Fill(ReadOnlySpan<ChartPoint> history) => _warmth.Fill(history);

    /// <summary>Copies the publications the chart holds, oldest first, and answers how many there were.</summary>
    public int CopyPointsTo(Span<ChartPoint> into) => _warmth.CopyPointsTo(into);

    /// <summary>
    /// Reads the font file registered with the trend and builds the chart over it. Runs on a thread of the
    /// caller's own, as a game's loading thread would: reading a font file is heavy one-off work the engine
    /// refuses on the frame thread, and a chart lays its labels out in its font's face. Answers how many
    /// fonts it read.
    /// </summary>
    /// <exception cref="InvalidOperationException">The mod's own font did not read.</exception>
    public int ReadItsFont()
    {
        var read = _fonts.Load();
        if (!_fonts.TryFace(_font, out var face))
        {
            throw new InvalidOperationException("The warmth trend's own font did not read.");
        }

        _chart = new LineChartWidget(face!, PixelSize);
        _chart.Add(_warmth, Ink);
        _chartWidget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = Width, Height = Height },
            _chart);
        return read;
    }

    /// <summary>
    /// Rasterizes the glyphs the drawn charts have asked for and gives the pages that hold them to the
    /// renderer. Runs on a thread of the caller's own, for the same reason as <see cref="ReadItsFont"/>.
    /// Answers how many glyphs it rasterized.
    /// </summary>
    public int RasterizeAndCarryGlyphs() => _text.SendGlyphsToTheGpu();

    /// <summary>
    /// Draws the chart over the history it holds and reads its pixels back. A glyph whose page has not
    /// reached the GPU yet is left out, which <see cref="Text"/> says, so drawing never waits for one.
    /// </summary>
    /// <exception cref="InvalidOperationException">The trend's font has not been read yet.</exception>
    public FrameReport Paint(Span<byte> pixels)
    {
        if (_chart is null)
        {
            throw new InvalidOperationException(
                "The warmth trend has no chart until its font is read; call ReadItsFont first.");
        }

        _tree.LayOut(Width, Height);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, default);

        _text.StartFrame();
        _renderer.BeginFrame(_picture, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
        _drawer.Draw(_list, UiScale.One, _font);
        var report = _renderer.EndFrame();
        _picture.ReadPixels(pixels);
        return report;
    }

    /// <summary>Closes the trend.</summary>
    public void Dispose()
    {
        _text.Dispose();
        _picture.Dispose();
        _renderer.Dispose();
    }
}
