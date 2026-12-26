// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The frame a chart draws around its data: the plot inside the two label gutters, a grid line at every
/// labelled tick of both axes, and the labels themselves in the gutters. A line chart and a bar chart differ
/// in what they draw inside the plot and in nothing else, so both work their axes out and place their ticks
/// and labels through this one piece of code.
/// </summary>
/// <remarks>
/// The axes are worked out in the plot's own pixels, so the ticks and the reduction agree at a fractional
/// display scale; the plot, its grid and its labels are placed in logical units, so they sit where the layout
/// put them whatever the scale.
/// </remarks>
internal sealed class ChartPlot
{
    /// <summary>A plot narrower or shorter than this has no room for an axis, which needs two pixels to span.</summary>
    internal const int SmallestSide = 2;

    private readonly IFontFace _ownFace;
    private readonly int _pixelSize;
    private readonly AxisTick[] _valueTicks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly AxisTick[] _acrossTicks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly char[] _valueLabelText = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];
    private readonly char[] _acrossLabelText = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];
    private readonly LaidOutGlyph[] _glyphs = new LaidOutGlyph[ChartAxis.LongestLabel];

    private IFontFace _face;
    private ChartStyle _style = ChartStyle.Neutral;
    private ResolvedStyle _themed;
    private int _valueLabels;
    private int _acrossLabels;
    private int _labelGap;

    /// <summary>A plot whose axis labels are drawn in this face at this pixel size.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pixel size is outside what text is laid out at.</exception>
    internal ChartPlot(IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);

        _ownFace = face;
        _face = face;
        _pixelSize = pixelSize;
    }

    /// <summary>How the chart around this plot is drawn.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A length or the tick target is outside its range.</exception>
    internal ChartStyle Style
    {
        get => _style;
        set
        {
            value.ThrowIfNotAStyle(nameof(value));
            _style = value;
        }
    }

    /// <summary>The fill behind the plot, which the theme sets where the chart's own style leaves it.</summary>
    internal Rgba PlotBackground =>
        Over(_style.PlotBackground, NeutralLook.PlotBackground, _themed.Background);

    /// <summary>The colour of the grid lines across it, likewise.</summary>
    internal Rgba Grid => Over(_style.Grid, NeutralLook.PlotGrid, _themed.Grid);

    /// <summary>The ink of the axis labels beside it, which is the style's foreground.</summary>
    internal Rgba Labels => Over(_style.Labels, NeutralLook.PlotLabels, _themed.Foreground);

    /// <summary>
    /// The ink a series or a bar is drawn in where whoever added it left the colour to the theme, which is
    /// the one colour of the chart's style that stands out.
    /// </summary>
    internal Rgba Ink => _themed.Accent ?? NeutralLook.PlotInk;

    /// <summary>The axis up the plot's left side, as the last <see cref="LayOutAxes"/> worked it out.</summary>
    internal ChartAxis Values { get; private set; }

    /// <summary>The axis along the plot's bottom, as the last <see cref="LayOutAxes"/> worked it out.</summary>
    internal ChartAxis Across { get; private set; }

    /// <summary>How many labels both axes kept together, which is how many glyph runs the labels take.</summary>
    internal int LabelsKept => _valueLabels + _acrossLabels;

    /// <summary>
    /// The style of the chart's widget kind and style class under the theme in use, which fills in every
    /// colour the chart's own style left at the neutral default. A plot no theme reached keeps every field
    /// nothing and draws in the neutral look, which is what a screen with no theme at all is drawn in. Its
    /// labels are laid out in the face its screen is drawn in, or in the plot's own where there is none.
    /// </summary>
    internal void ThemedBy(in ResolvedStyle style, IFontFace? face)
    {
        _themed = style;
        _face = face ?? _ownFace;
    }

    /// <summary>
    /// Adds what the axis labels are written with: a chart's range moves with its data, so its next labels
    /// are any numbers at all.
    /// </summary>
    internal void WriteShownText(ShownText into) =>
        into.Add(ShownText.NumberCharacters, _pixelSize, theStyleSizesIt: false);

    /// <summary>The part of a chart's box the plot itself takes: the box inside the two label gutters.</summary>
    internal LaidOutRect RectangleIn(LaidOutRect box) =>
        new(
            box.X + _style.ValueGutter,
            box.Y,
            Math.Max(0, box.Width - _style.ValueGutter),
            Math.Max(0, box.Height - _style.TickGutter));

    /// <summary>Whether a box leaves a plot with room for an axis, in logical units and in pixels both.</summary>
    internal static bool IsBigEnough(LaidOutRect plot, LaidOutRect plotInPixels) =>
        plot.Width >= SmallestSide
        && plot.Height >= SmallestSide
        && plotInPixels.Width >= SmallestSide
        && plotInPixels.Height >= SmallestSide;

    /// <summary>
    /// Works both axes out from the ranges the chart's data came to and lays out their labels, dropping the
    /// ones that would overlap. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A range is one no axis could label honestly.</exception>
    internal void LayOutAxes(
        double lowestValue,
        double highestValue,
        double oldestAcross,
        double newestAcross,
        LaidOutRect plotInPixels,
        UiScale scale)
    {
        Values = ChartAxis.Of(
            lowestValue, highestValue, plotInPixels.Height, AxisDirection.Up, _style.TargetTicks);
        Across = ChartAxis.Of(
            oldestAcross, newestAcross, plotInPixels.Width, AxisDirection.Across, _style.TargetTicks);

        _labelGap = scale.PixelsOf(_style.LabelGap);
        _valueLabels = Values
            .LayOutLabels(_valueTicks, _valueLabelText, _face, _pixelSize, _labelGap)
            .Kept;
        _acrossLabels = Across
            .LayOutLabels(_acrossTicks, _acrossLabelText, _face, _pixelSize, _labelGap)
            .Kept;
    }

    /// <summary>
    /// Writes a grid line across the plot at every labelled tick of the value axis and up it at every
    /// labelled tick of the other, as quads.
    /// </summary>
    /// <remarks>
    /// Each axis's own line is the grid line at its lowest tick, which is on the plot's edge and is always
    /// labelled: the thinning keeps the lowest tick and drops from there.
    /// </remarks>
    internal void WriteTheGrid(UiDrawList list, UiScale scale, LaidOutRect plot)
    {
        for (var tick = 0; tick < _valueLabels; tick++)
        {
            var down = LogicalOfPixels(_valueTicks[tick].Pixel, scale);
            list.AddQuad(new LaidOutRect(plot.X, plot.Y + down, plot.Width, _style.GridWidth), Grid);
        }

        for (var tick = 0; tick < _acrossLabels; tick++)
        {
            var along = LogicalOfPixels(_acrossTicks[tick].Pixel, scale);
            list.AddQuad(new LaidOutRect(plot.X + along, plot.Y, _style.GridWidth, plot.Height), Grid);
        }
    }

    /// <summary>
    /// Writes every label both axes kept as a glyph run: the value axis's in the gutter left of the plot,
    /// centred on its own grid line, and the other axis's in the gutter under it, centred under its line.
    /// </summary>
    internal void WriteTheLabels(
        UiDrawList list, UiScale scale, LaidOutRect box, LaidOutRect plot, LaidOutRect plotInPixels)
    {
        var metrics = _face.Metrics(_pixelSize);
        var line = LogicalOfPixels(metrics.Ascent + metrics.Descent, scale);
        var gutterInPixels = scale.PixelsOf(box.X + _style.ValueGutter) - scale.PixelsOf(box.X);

        for (var tick = 0; tick < _valueLabels; tick++)
        {
            // Right against the plot and centred on the tick, so the label reads as the value of the grid
            // line beside it.
            // The label of a tick on the plot's own top or bottom edge would hang half outside the chart's
            // box, so it is kept inside it; everywhere else it is centred on its line.
            var laid = LayOutLabel(_valueTicks[tick], _valueLabelText);
            var centred = plot.Y + LogicalOfPixels(_valueTicks[tick].Pixel, scale) - (line / 2);
            var area = new LaidOutRect(
                box.X,
                Math.Clamp(centred, box.Y, Math.Max(box.Y, box.Y + box.Height - line)),
                _style.ValueGutter,
                line);
            // A label wider than the gutter starts at the gutter's own left edge, so that a chart whose
            // style leaves too little room draws over its plot rather than over whatever is left of it.
            ShiftTheGlyphs(laid.Count, Math.Max(0, gutterInPixels - _labelGap - laid.Width));
            list.AddGlyphRun(area, _pixelSize, Labels, _glyphs.AsSpan(0, laid.Count));
        }

        for (var tick = 0; tick < _acrossLabels; tick++)
        {
            // Centred under its grid line, and never past either end of the plot, so the first and last
            // labels stay inside the chart's own box.
            var laid = LayOutLabel(_acrossTicks[tick], _acrossLabelText);
            var area = new LaidOutRect(plot.X, plot.Y + plot.Height, plot.Width, _style.TickGutter);
            var centred = _acrossTicks[tick].Pixel - (laid.Width / 2);
            ShiftTheGlyphs(laid.Count, Math.Clamp(centred, 0, Math.Max(0, plotInPixels.Width - laid.Width)));
            list.AddGlyphRun(area, _pixelSize, Labels, _glyphs.AsSpan(0, laid.Count));
        }
    }

    /// <summary>
    /// A pixel of the plot back in the logical units the grid and the labels are placed in. Exact where the
    /// display scales nothing; where it does not, a grid line can land a pixel from the data it marks, which
    /// is why the labels are placed from the same number as the grid rather than from the pixel.
    /// </summary>
    internal static int LogicalOfPixels(int pixels, UiScale scale) =>
        ((pixels * scale.Denominator) + (scale.Numerator / 2)) / scale.Numerator;

    // A colour the chart's own style left at the neutral default is the theme's to set; one the style set is
    // the screen author's and stands over the theme. The alternative, a nullable colour a chart leaves unset,
    // would read a style apart from every other value on it (work/m5-themes-text/questions.md, A19).
    private static Rgba Over(Rgba own, Rgba neutral, Rgba? themed) =>
        own == neutral ? themed ?? neutral : own;

    private (int Count, int Width) LayOutLabel(AxisTick tick, char[] text)
    {
        var laid = TextLayout.Of(
            text.AsSpan(tick.LabelStart, tick.LabelLength),
            _face,
            _pixelSize,
            int.MaxValue / 2,
            _glyphs);
        return (laid.GlyphCount, laid.Width);
    }

    private void ShiftTheGlyphs(int count, int by)
    {
        for (var glyph = 0; glyph < count; glyph++)
        {
            _glyphs[glyph] = _glyphs[glyph] with { X = _glyphs[glyph].X + by };
        }
    }
}
