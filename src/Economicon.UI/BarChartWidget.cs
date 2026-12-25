// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// A bar chart of one list of values: a plot with a grid, a value axis up its left side and the position of
/// each bar along its bottom, with every value drawn as an upright rectangle standing on the zero line, up
/// for a positive value and down for a negative one.
/// </summary>
/// <remarks>
/// <para>
/// A bar chart is a widget like any other: a leaf that takes the box its container gives it and works
/// everything else out from that box as it is written into the draw list. It draws its frame - the plot, the
/// grid and both axes' labels - through the same <see cref="ChartPlot"/> a line chart does, so the two place
/// their ticks and labels alike; what differs is only what they draw inside the plot.
/// </para>
/// <para>
/// A bar is a quad, which is drawn at the pixels the display scale puts its logical rectangle at. Every bar
/// is at least one logical unit wide, so no bar of a long list disappears, and bars of a list longer than
/// the plot has units overlap rather than reaching outside it.
/// </para>
/// </remarks>
public sealed class BarChartWidget
{
    /// <summary>
    /// How many characters the note takes at worst: a value as short as it can be written and still read
    /// back the same, which is 24 characters for the widest double there is.
    /// </summary>
    private const int LongestNote = 24;

    /// <summary>What the chart notes while the pointer has been over no bar of it.</summary>
    private const int NoBar = -1;

    private readonly ChartPlot _plot;

    private double[] _values = [];
    private int _count;
    // Bars the caller left no colour for are drawn in the one the theme gives the chart, which is read every
    // frame, so a theme that changed reaches them in the same frame it reaches the plot.
    private Rgba? _colour;
    private ChartReport _report;

    // The bar the note last said, and what it read then, so that a pointer resting on a bar nothing changed
    // writes no note again, and the characters that note is written through.
    private readonly char[] _noteText = new char[LongestNote];
    private int _notedBar = NoBar;
    private double _notedValue;

    /// <summary>A chart whose axis labels are drawn in this face at this pixel size.</summary>
    /// <param name="face">The face the labels are laid out and drawn in.</param>
    /// <param name="pixelSize">The pixel size they are laid out at.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pixel size is outside what text is laid out at.</exception>
    public BarChartWidget(IFontFace face, int pixelSize) => _plot = new ChartPlot(face, pixelSize);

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
    /// The note the chart fills with the value of the bar under the pointer, or null where the chart answers
    /// the pointer with nothing. A screen gives the chart a note of its own and adds it to the tree as a
    /// widget of the <see cref="WidgetTree.Tooltip"/> kind; the chart writes what it says and the tree opens,
    /// places and draws it as it does any other note.
    /// </summary>
    public TooltipWidget? Note { get; set; }

    /// <summary>How many bars the chart draws.</summary>
    public int BarCount => _count;

    /// <summary>
    /// The colour every bar is drawn in: the one the values were shown with, or the one the theme gives the
    /// chart where they were shown with none.
    /// </summary>
    public Rgba Colour => _colour ?? _plot.Ink;

    /// <summary>
    /// Draws the chart under this style, which is the resolved style of its widget kind and style class: it
    /// fills in every colour the chart's own <see cref="Style"/> left at <see cref="ChartStyle.Neutral"/>'s.
    /// Told once a frame by the widget kind, so a theme that changed reaches the chart in that same frame.
    /// </summary>
    internal void ThemedBy(in ResolvedStyle style, IFontFace? face) => _plot.ThemedBy(style, face);

    internal void WriteShownText(ShownText into) => _plot.WriteShownText(into);

    /// <summary>What the chart cost the last frame it was written into a draw list.</summary>
    public ChartReport Report => _report;

    /// <summary>The part of a chart's box the plot itself takes: the box inside the two label gutters.</summary>
    public LaidOutRect PlotIn(LaidOutRect box) => _plot.RectangleIn(box);

    /// <summary>
    /// Takes the values the chart draws from here on, in this colour, copying them into the chart's own
    /// buffer. Called as often as the values change, including every frame: it allocates only when a list
    /// longer than any before it arrives.
    /// </summary>
    /// <param name="values">One value per bar, in the order the bars are drawn.</param>
    /// <param name="colour">
    /// The colour to draw them in, alpha premultiplied, as a sprite's tint is, or nothing to leave it to the
    /// theme, which draws them in the accent of the chart's own style.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A value is not a number an axis could show.</exception>
    public void Show(ReadOnlySpan<double> values, Rgba? colour)
    {
        ThrowIfNotValuesAChartCouldDraw(values);

        if (_values.Length < values.Length)
        {
            Array.Resize(ref _values, values.Length);
        }

        values.CopyTo(_values);
        _count = values.Length;
        _colour = colour;
    }

    /// <summary>The value a bar stands for, by its position in the list the chart was given.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The chart has no bar of that number.</exception>
    public double ValueOf(int bar)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bar);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bar, _count);
        return _values[bar];
    }

    /// <summary>
    /// Writes the chart into a frame of a draw list, in the box the layout gave it and under the clip of the
    /// scroll containers above it. The bars are written under that clip cut down to the plot, so no bar
    /// reaches the labels or anything outside the chart. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentException">The list has no room for what the chart draws.</exception>
    internal void WriteDrawList(UiDrawList list, UiScale scale, LaidOutRect box, LaidOutRect clip)
    {
        list.ThrowIfNoFrameHasStarted();
        _report = default;

        var plot = PlotIn(box);
        var plotInPixels = scale.PixelsOf(plot);
        if (!ChartPlot.IsBigEnough(plot, plotInPixels))
        {
            return;
        }

        list.ClipTo(clip);
        if (_count == 0)
        {
            ThrowIfTheListHasNoRoom(list, 1, 0);
            list.AddQuad(plot, _plot.PlotBackground);
            return;
        }

        // The value axis of a bar chart always reaches zero: a bar stands on the zero line, so a chart whose
        // values are all well above it still draws each bar as its share of the tallest.
        var lowest = 0d;
        var highest = 0d;
        for (var bar = 0; bar < _count; bar++)
        {
            lowest = Math.Min(lowest, _values[bar]);
            highest = Math.Max(highest, _values[bar]);
        }

        // The axis along the bottom counts bars rather than readings: a bar fills the space between its own
        // place on it and the next, so the label at a tick stands at the left edge of that bar.
        _plot.LayOutAxes(lowest, highest, 0, _count, plotInPixels, scale);
        var labelled = _plot.LabelsKept;
        ThrowIfTheListHasNoRoom(list, 1 + labelled + _count, labelled);

        list.AddQuad(plot, _plot.PlotBackground);
        _plot.WriteTheGrid(list, scale, plot);
        WriteTheBars(list, scale, plot, clip);
        list.ClipTo(clip);
        _plot.WriteTheLabels(list, scale, box, plot, plotInPixels);
    }

    private void WriteTheBars(UiDrawList list, UiScale scale, LaidOutRect plot, LaidOutRect clip)
    {
        _report = new ChartReport(_count, _count, 0, 0);
        var inside = plot.IntersectedWith(clip);
        if (inside.Width == 0 || inside.Height == 0)
        {
            // Nothing of the plot is shown, so every bar would be thrown away a pixel at a time.
            return;
        }

        list.ClipTo(inside);
        var values = _plot.Values;
        var places = _plot.Across;
        var zero = ChartPlot.LogicalOfPixels(values.PixelOf(0), scale);
        var taken = -1;
        for (var bar = 0; bar < _count; bar++)
        {
            // The bar stands between its own place on the axis and the next, taken as two edges rather than
            // as a rounded width, so a grid line falls on the left edge of the bar its label names. Where
            // two places round to one unit the bar takes the next unit along instead: it is then a unit from
            // its tick, which is better than standing behind the bar before it.
            var place = ChartPlot.LogicalOfPixels(places.PixelOf(bar), scale);
            var left = Math.Min(Math.Max(place, taken + 1), plot.Width - 1);
            var column = Math.Max(1, ChartPlot.LogicalOfPixels(places.PixelOf(bar + 1), scale) - left);
            var width = Math.Max(1, column - _plot.Style.BarGap);
            taken = left;

            // A bar reaches from its value to the zero line, so a positive one grows up the plot and a
            // negative one down it, and a reading of nothing is still one unit of bar.
            var value = ChartPlot.LogicalOfPixels(values.PixelOf(_values[bar]), scale);
            list.AddQuad(
                new LaidOutRect(
                    plot.X + left,
                    plot.Y + Math.Min(value, zero),
                    width,
                    Math.Max(1, Math.Abs(value - zero))),
                Colour);
        }

        _report = _report with { PointsDrawn = _count };
    }

    /// <summary>
    /// Whether the chart answers the pointer, which it does only to fill a note, and only once a frame has
    /// drawn a bar for the pointer to be over. A chart answering nothing leaves the pointer to whatever is
    /// behind it.
    /// </summary>
    internal bool AnswersThePointer => Note is not null && _report.PointsDrawn > 0;

    /// <summary>
    /// Fills the note with the value of the bar under the pointer, as the chart was given it. A pointer that
    /// has not left the bar it was on, and a bar whose value has not moved, write no note again, so resting
    /// on a chart allocates nothing.
    /// </summary>
    /// <param name="xInPixels">Where the pointer is across the window, in the pixels of the last layout.</param>
    /// <param name="scale">The scale that layout was for, which is what puts the plot at its pixels.</param>
    /// <param name="box">The box the layout gave the chart, which the plot is worked out from.</param>
    internal void NoteTheBarUnder(int xInPixels, UiScale scale, LaidOutRect box)
    {
        // The axis is the one the chart last drew, and the box is the one the layout last gave it: a frame
        // that laid the chart out wider than it has drawn yet still reads a column the axis knows.
        var plotInPixels = scale.PixelsOf(PlotIn(box));
        var columns = Math.Min(plotInPixels.Width, _plot.Across.PlotPixels);
        if (Note is null || _count == 0 || columns < ChartPlot.SmallestSide)
        {
            return;
        }

        // A pointer over a gutter reads the bar nearest it, so the note of a chart the pointer is anywhere
        // on is a value of that chart and never nothing. The axis along the bottom counts bars, so the whole
        // part of what it reads at a pixel is the bar standing there.
        var column = Math.Clamp(xInPixels - plotInPixels.X, 0, columns - 1);
        var bar = Math.Clamp((int)_plot.Across.ValueAt(column), 0, _count - 1);
        if (bar == _notedBar && _notedValue.Equals(_values[bar]))
        {
            return;
        }

        _notedBar = bar;
        _notedValue = _values[bar];

        // The buffer holds the longest a value can be written as, so it cannot run out.
        _ = _notedValue.TryFormat(_noteText, out var written, default, CultureInfo.InvariantCulture);
        Note.Text.Text = new string(_noteText, 0, written);
    }

    private static void ThrowIfNotValuesAChartCouldDraw(ReadOnlySpan<double> values)
    {
        foreach (var value in values)
        {
            if (!double.IsFinite(value) || Math.Abs(value) > ChartAxis.LargestValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(values),
                    value,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "A bar's value is a number no further from zero than {0}.",
                        ChartAxis.LargestValue));
            }
        }
    }

    private static void ThrowIfTheListHasNoRoom(UiDrawList list, int quads, int runs)
    {
        var glyphs = runs * ChartAxis.LongestLabel;
        if (list.RoomForQuads >= quads && list.RoomForGlyphRuns >= runs && list.RoomForGlyphs >= glyphs)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} more quads, {1} more glyph runs and {2} more glyphs, and "
                    + "this chart needs {3}, {4} and {5}.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                quads,
                runs,
                glyphs),
            nameof(list));
    }
}
