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
    // A plot narrower or shorter than this has no room for an axis, which needs two pixels to span.
    private const int SmallestPlot = 2;

    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly AxisTick[] _valueTicks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly AxisTick[] _tickTicks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly char[] _valueLabelText = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];
    private readonly char[] _tickLabelText = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];
    private readonly LaidOutGlyph[] _glyphs = new LaidOutGlyph[ChartAxis.LongestLabel];

    private ChartSeries[] _series = [];
    private Rgba[] _colours = [];
    private int[] _drawnPerSeries = [];

    // The points every series reduced to, each series in its own span of 2 columns, and the pixels one of
    // them comes out at. Both are the chart's own buffers: a frame writes over what the last one held.
    private ChartPoint[] _reduced = [];
    private Vector2[] _polyline = [];

    private ChartStyle _style = ChartStyle.Neutral;
    private int _columns;
    private ChartReport _report;

    /// <summary>A chart whose axis labels are drawn in this face at this pixel size.</summary>
    /// <param name="face">The face the labels are laid out and drawn in.</param>
    /// <param name="pixelSize">The pixel size they are laid out at.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pixel size is outside what text is laid out at.</exception>
    public LineChartWidget(IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);

        _face = face;
        _pixelSize = pixelSize;
    }

    /// <summary>
    /// How the chart is drawn. Set per chart, and per frame if a theme changes under it; the default is
    /// <see cref="ChartStyle.Neutral"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A length or the tick target is outside its range.</exception>
    public ChartStyle Style
    {
        get => _style;
        set
        {
            value.ThrowIfNotAStyle(nameof(value));
            _style = value;
        }
    }

    /// <summary>How many series the chart draws.</summary>
    public int SeriesCount => _series.Length;

    /// <summary>What the chart cost the last frame it was written into a draw list.</summary>
    public ChartReport Report => _report;

    /// <summary>
    /// Takes a series into the chart, drawn in this colour, and answers the number it is known by. The chart
    /// reduces the series to its own plot from then on, so the caller only appends points to it.
    /// </summary>
    /// <param name="series">The history to draw; the caller keeps appending to it.</param>
    /// <param name="colour">The colour to draw it in, alpha premultiplied, as a sprite's tint is.</param>
    /// <exception cref="ArgumentNullException"><paramref name="series"/> is null.</exception>
    public int Add(ChartSeries series, Rgba colour)
    {
        ArgumentNullException.ThrowIfNull(series);

        Array.Resize(ref _series, _series.Length + 1);
        Array.Resize(ref _colours, _series.Length);
        Array.Resize(ref _drawnPerSeries, _series.Length);
        _series[^1] = series;
        _colours[^1] = colour;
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

    /// <summary>The colour a series is drawn in.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The chart has no series of that number.</exception>
    public Rgba ColourOf(int series)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(series);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(series, _series.Length);
        return _colours[series];
    }
}
