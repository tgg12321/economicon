// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text;
using System.Text.Json;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>chart-load</c> scene: a line chart of sixteen series of a hundred thousand points with one point
/// appended to every series every frame, and a bar chart of two hundred bars under it, laid out and drawn
/// every frame (work/m5-charts/goal.md, <c>Performance</c>). What a frame costs here is the chart's own work:
/// taking a point into every series, reducing each one to the two points a pixel column it draws, and writing
/// the plots, the grids, the lines, the bars and the labels into one draw list.
/// </summary>
public sealed class ChartLoad : IDisposable
{
    /// <summary>The series the line chart draws at the shape the budget was measured on.</summary>
    public const int SeriesCount = 16;

    /// <summary>The points each of those series holds at that shape.</summary>
    public const int PointsPerSeries = 100_000;

    /// <summary>The bars the bar chart under it shows.</summary>
    public const int BarCount = 200;

    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    public const int SceneHeight = 1_440;

    // The pixel size the axis labels are laid out at, as the other interface scenes use.
    private const int PixelSize = 8;

    // A reduction only means something over a history of more than one point, and the scene's own shape is a
    // ring that drops a point as it appends one: a series of a single point would be neither.
    private const int SmallestSeries = 2;

    // The share of the scene's height the line chart takes against the bar chart's, so the bar chart keeps a
    // quarter of it at every target size the scene runs at.
    private const int LineChartShare = 3;
    private const int BarChartShare = 1;

    // Filling the atlas: the characters a label can show only appear as the values move, so the atlas is
    // filled over real frames and is judged full once that many in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the atlas may take to fill before the scene gives up, well above what it has needed.
    private const int MostFramesFillingTheAtlas = 256;

    private readonly UiScene _scene;
    private readonly LineChartWidget _chart;
    private readonly BarChartWidget _bars;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;
    private readonly double[] _nextValues = new double[SeriesCount];
    private readonly double[] _barValues = new double[BarCount];
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;

    private long _frame;
    private long _tick;
    private long _pointsAppended;

    // The frames that were handed values the frame before them did not have, told by the first series and the
    // first bar: a pass whose frames all drew the same numbers would reduce and label nothing new.
    private long _framesOfNewValues;
    private double _lastPoint;
    private double _lastBar;

    private ChartLoad(string name, int pointsPerSeries, int widthInPixels, int heightInPixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pointsPerSeries, SmallestSeries, nameof(pointsPerSeries));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);

        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;

        var quads = QuadsFor(widthInPixels);
        var glyphs = LabelsPerChart * 2 * ChartAxis.LongestLabel;

        // Every point a reduction can keep is a segment the renderer has to hold, so the scene asks for the
        // two a pixel column each series draws rather than leaving the renderer's default to cover it.
        var points = SeriesCount * 2 * widthInPixels;
        _scene = UiScene.Of(name, widthInPixels, heightInPixels, quads + glyphs, points);
        try
        {
            // The charts are built after the scene because they lay their labels out in the scene's face.
            _chart = new LineChartWidget(_scene.Face, PixelSize);
            _bars = new BarChartWidget(_scene.Face, PixelSize);
            FillTheSeries(pointsPerSeries, widthInPixels);
            _tree = TreeOf(_chart, _bars);
            _list = new UiDrawList(
                new DrawQuad[quads],
                new DrawGlyphRun[LabelsPerChart * 2],
                new LaidOutGlyph[glyphs],
                new DrawPolyline[SeriesCount],
                new Vector2[points]);

            FillTheAtlas();
        }
        catch
        {
            _scene.Dispose();
            throw;
        }
    }

    /// <summary>The scene at the shape goal.md's budget names (goal.md, <c>Performance</c>).</summary>
    public static ChartLoad Full() => new("chart-load", PointsPerSeries, SceneWidth, SceneHeight);

    /// <summary>
    /// The same scene at a smaller series size in a smaller target, which is how the test suite runs it: the
    /// same sixteen series growing a point a frame and the same two hundred bars, through the same code.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A series or a target too small to be the scene.</exception>
    public static ChartLoad AtSize(int pointsPerSeries, int widthInPixels, int heightInPixels) =>
        new("chart-load-small", pointsPerSeries, widthInPixels, heightInPixels);

    /// <summary>The points the frames so far have appended, over all the series together.</summary>
    public long PointsAppended => _pointsAppended;

    /// <summary>The bytes the upload and glyph threads have allocated since the scene started.</summary>
    public long BytesTheOtherThreadsAllocated => _scene.BytesTheOtherThreadsAllocated;

    // Both axes of both charts may keep a label at every tick they have, and each label is one glyph run.
    private static int LabelsPerChart => 2 * ChartAxis.LargestTickCount;

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    public string Produced => FormattableString.Invariant(
        $"{_frame} frames of {SeriesCount} series and {BarCount} bars, {_pointsAppended} points appended, {_scene.LastText.GlyphsDrawn} glyphs drawn in {_scene.UiDrawCalls} interface draw calls");

    /// <summary>
    /// What the last frame held, read and drew, as one JSON object, or the JSON <c>null</c> before the first
    /// frame: the points both charts hold, how many of them the frame read and drew, the busiest series, the
    /// segments and bars it wrote and the draw calls its interface pass issued (goal.md, <c>Visibility</c>).
    /// Built here and nowhere else, so a measured frame never pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            if (_frame == 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                WriteTheFrame(writer);
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// What the simulation hands the frame between frames and is not measured as part of one: the next value
    /// of every charted property, and the two hundred the bar chart shows.
    /// </summary>
    public void BeforeTick()
    {
        for (var series = 0; series < SeriesCount; series++)
        {
            _nextValues[series] = ValueOf(series, _tick);
        }

        for (var bar = 0; bar < BarCount; bar++)
        {
            _barValues[bar] = ValueOf(bar, _frame);
        }
    }

    /// <summary>
    /// One frame: a point arrives in every series, the bars are handed over again, and the whole screen is
    /// laid out, written into the draw list and drawn.
    /// </summary>
    public void RunTick()
    {
        for (var series = 0; series < SeriesCount; series++)
        {
            _chart.SeriesAt(series).Append(_tick, _nextValues[series]);
            _pointsAppended++;
        }

        _bars.Show(_barValues, BarInk);
        if (!_nextValues[0].Equals(_lastPoint) && !_barValues[0].Equals(_lastBar))
        {
            _framesOfNewValues++;
        }

        _lastPoint = _nextValues[0];
        _lastBar = _barValues[0];
        _tick++;

        _tree.LayOut(_widthInPixels, _heightInPixels);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _scene.DrawOneFrame(_list, UiScale.One);
        _frame++;
    }

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <summary>Releases the scene's GPU objects and shuts SDL down.</summary>
    public void Dispose() => _scene.Dispose();

    // The plot behind each chart, a grid line at every tick both axes of both charts can keep, and a quad for
    // every bar. The bars are never more than the plot's own pixels, however many the chart was given.
    private static int QuadsFor(int widthInPixels) => 2 + (LabelsPerChart * 2) + Math.Min(BarCount, widthInPixels);

    // A value that swings over a range wide enough to move the axis and its labels, each series offset from
    // the last, so no frame reduces a flat line or labels a range that never changes.
    private static double ValueOf(int series, long tick) =>
        100 + ((40 * (series + 1)) * (Math.Sin((tick / 420.0) + series) + (Math.Sin(tick / 23.0) / 5)));

    // The one colour the scene draws its series and its bars in: the scene measures what a chart costs, and
    // what colour a game gives a series is the game's decision, not a load's.
    private static Rgba BarInk => new(200, 200, 200, 255);

    // The line chart over the bar chart, each growing to its share of the screen, which is the shape the
    // budget names: sixteen series above two hundred bars.
    private static WidgetTree TreeOf(LineChartWidget chart, BarChartWidget bars)
    {
        var tree = new WidgetTree();
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Grow = LineChartShare },
            chart,
            id: "line-chart");
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.BarChart),
            new WidgetLayout { Grow = BarChartShare },
            bars,
            id: "bar-chart");
        return tree;
    }

    // Every ring starts full, because a chart whose history is still filling reads and draws less than one
    // that has been running: the frames the budget is about all drop a point to make room for the one they
    // append. The rings reduce to the whole target's columns to begin with and the chart narrows them to the
    // plot's own on its first frame, which is inside the warm-up: after that the plot never changes width.
    private void FillTheSeries(int pointsPerSeries, int widthInPixels)
    {
        var history = new ChartPoint[pointsPerSeries];
        for (var series = 0; series < SeriesCount; series++)
        {
            for (var point = 0; point < pointsPerSeries; point++)
            {
                history[point] = new ChartPoint(point, ValueOf(series, point));
            }

            var points = new ChartSeries(pointsPerSeries, widthInPixels);
            points.Fill(history);
            _chart.Add(points, BarInk);
        }

        _tick = pointsPerSeries;
    }

    // Every character a label can show reaches the atlas and the GPU before the first frame a caller runs, so
    // no frame of the pass rasterizes, uploads or allocates for a character it has not seen. The frames this
    // takes are the scene's own and are forgotten afterwards, so the pass's counts are only the pass's.
    private void FillTheAtlas()
    {
        var quiet = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (_frame >= MostFramesFillingTheAtlas)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The charts' labels were still arriving after {_frame} frames of warm-up."));
            }

            var cached = _scene.LastText.Atlas.GlyphsCached;
            BeforeTick();
            RunTick();
            _scene.FillTheAtlas(_list, UiScale.One);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        _frame = 0;
        _pointsAppended = 0;
        _framesOfNewValues = 0;
    }

    private void WriteTheFrame(Utf8JsonWriter writer)
    {
        var lines = _chart.Report;
        var bars = _bars.Report;
        writer.WriteStartObject();
        writer.WriteNumber("frame", _frame - 1);
        writer.WriteNumber("framesOfNewValues", _framesOfNewValues);
        writer.WriteNumber("seriesCount", _chart.SeriesCount);
        writer.WriteNumber("bars", bars.PointsHeld);
        writer.WriteNumber("plotColumns", _chart.SeriesAt(0).PlotColumns);
        writer.WriteNumber("pointsHeld", lines.PointsHeld + bars.PointsHeld);
        writer.WriteNumber("pointsRead", lines.PointsRead + bars.PointsRead);
        writer.WriteNumber("pointsDrawn", lines.PointsDrawn + bars.PointsDrawn);
        writer.WriteNumber("mostPointsDrawnInASeries", MostPointsDrawnInASeries());
        writer.WriteNumber("segments", lines.Segments + bars.Segments);
        writer.WriteNumber("uiDrawCalls", _scene.UiDrawCalls);
        writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
        writer.WriteNumber("quads", _list.Quads.Length);
        writer.WriteNumber("polylines", _list.Polylines.Length);
        writer.WriteNumber("linePoints", _list.LinePoints.Length);
        writer.WriteNumber("glyphRuns", _list.GlyphRuns.Length);
        writer.WriteNumber("glyphs", _list.Glyphs.Length);
        writer.WriteEndObject();
    }

    // The two-points-a-pixel-column limit holds for each series on its own, so the count that shows it is the
    // busiest series of the frame rather than the chart's sum over all sixteen.
    private int MostPointsDrawnInASeries()
    {
        var most = 0;
        for (var series = 0; series < _chart.SeriesCount; series++)
        {
            most = Math.Max(most, _chart.SeriesAt(series).Report.PointsDrawn);
        }

        return most;
    }
}
