// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// A line chart of one or more series: a plot with a grid, a value axis up its left side and a tick axis along
/// its bottom, and each series drawn through the points its reduction kept.
/// </summary>
/// <remarks>
/// <para>
/// The tree lays a chart out as it lays out any other widget: a chart is a leaf that takes the box its
/// container gives it and works everything else out from that box as it is written into the draw list. There
/// is nothing of a chart in the layout or the hit testing, so a point over one is found like a point over
/// anything else.
/// </para>
/// <para>
/// A chart reduces in the pixels of the plot and draws in them too, so the two-points-a-pixel-column limit
/// stays true at a fractional display scale. The plot's own rectangle, its grid and its labels are placed in
/// logical units, so they sit where the layout put them whatever the scale.
/// </para>
/// </remarks>
public sealed partial class LineChartWidget
{
    private readonly ChartPlot _plot;

    private ChartSeries[] _series = [];
    // A series the caller left no colour for is drawn in the one the theme gives the chart, which is
    // read every frame, so a theme that changed reaches the series in the same frame it reaches the plot.
    private Rgba?[] _colours = [];
    private int[] _drawnPerSeries = [];

    // The reading of each series the note last said, so that a pointer resting on the same reading writes no
    // note again, and the characters that note is written through.
    private ChartPoint[] _noted = [];
    private char[] _noteText = [];

    // The points every series reduced to, each series in its own span of 2 columns, and the pixels one of
    // them comes out at. Both are the chart's own buffers: a frame writes over what the last one held.
    private ChartPoint[] _reduced = [];
    private Vector2[] _polyline = [];

    private int _columns;
    private ChartReport _report;

    /// <summary>A chart whose axis labels are drawn in this face at this pixel size.</summary>
    /// <param name="face">The face the labels are laid out and drawn in.</param>
    /// <param name="pixelSize">The pixel size they are laid out at.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pixel size is outside what text is laid out at.</exception>
    public LineChartWidget(IFontFace face, int pixelSize) => _plot = new ChartPlot(face, pixelSize);

    /// <summary>
    /// How the chart is drawn. Set per chart, and per frame if a theme changes under it; the default is
    /// <see cref="ChartStyle.Neutral"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A length or the tick target is outside its range.</exception>
    public ChartStyle Style
    {
        get => _plot.Style;
        set => _plot.Style = value;
    }

    /// <summary>
    /// Draws the chart under this style, which is the resolved style of its widget kind and style class: it
    /// fills in every colour the chart's own <see cref="Style"/> left at <see cref="ChartStyle.Neutral"/>'s.
    /// Told once a frame by the widget kind, so a theme that changed reaches the chart in that same frame.
    /// </summary>
    internal void ThemedBy(in ResolvedStyle style, IFontFace? face) => _plot.ThemedBy(style, face);

    internal void WriteShownText(ShownText into) => _plot.WriteShownText(into);

    /// <summary>How many series the chart draws.</summary>
    public int SeriesCount => _series.Length;

    /// <summary>
    /// The note the chart fills with the reading under the pointer, or null where the chart answers the
    /// pointer with nothing. A screen gives the chart a note of its own and adds it to the tree as a widget
    /// of the <see cref="WidgetTree.Tooltip"/> kind; the chart writes what it says, one line a series, and
    /// the tree opens, places and draws it as it does any other note.
    /// </summary>
    public TooltipWidget? Note { get; set; }

    /// <summary>What the chart cost the last frame it was written into a draw list.</summary>
    public ChartReport Report => _report;

    /// <summary>
    /// The axis the last frame drew the values against: its ends are the round values enclosing the readings
    /// the series held, which is what the labels beside the plot name. A chart no frame has drawn has worked
    /// out no axis and answers one of no ticks.
    /// </summary>
    public ChartAxis Values => _plot.Values;

    /// <summary>
    /// How many labels the last frame kept on the two axes between them, which is fewer than their ticks
    /// wherever the plot left no room for all of them.
    /// </summary>
    public int LabelsDrawn => _plot.LabelsKept;

    /// <summary>
    /// Takes a series into the chart, drawn in this colour, and answers the number it is known by. The chart
    /// reduces the series to its own plot from then on, so the caller only appends points to it.
    /// </summary>
    /// <param name="series">The history to draw; the caller keeps appending to it.</param>
    /// <param name="colour">
    /// The colour to draw it in, alpha premultiplied, as a sprite's tint is, or nothing to leave it to the
    /// theme, which draws it in the accent of the chart's own style.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="series"/> is null.</exception>
    public int Add(ChartSeries series, Rgba? colour)
    {
        ArgumentNullException.ThrowIfNull(series);

        Array.Resize(ref _series, _series.Length + 1);
        Array.Resize(ref _colours, _series.Length);
        Array.Resize(ref _drawnPerSeries, _series.Length);
        Array.Resize(ref _noted, _series.Length);
        Array.Resize(ref _noteText, _series.Length * LongestNoteLine);
        _series[^1] = series;
        _colours[^1] = colour;
        _noted[^1] = NoReading;
        return _series.Length - 1;
    }

    /// <summary>The series the chart draws, by the number <see cref="Add"/> answered for it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The chart has no series of that number.</exception>
    public ChartSeries SeriesAt(int series)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(series);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(series, _series.Length);
        return _series[series];
    }

    /// <summary>
    /// The colour a series is drawn in: the one it was added with, or the one the theme gives the chart where
    /// it was added with none.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The chart has no series of that number.</exception>
    public Rgba ColourOf(int series)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(series);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(series, _series.Length);
        return _colours[series] ?? _plot.Ink;
    }
}
