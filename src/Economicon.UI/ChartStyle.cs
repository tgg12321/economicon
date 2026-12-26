// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// How a chart is drawn: the colours of everything but its series, how thick its lines are, how much room it
/// leaves beside the plot and how many ticks its axes aim for. A chart invents none of these: a game or a mod
/// starts from <see cref="Neutral"/> and sets what it wants of its own, so nothing here is written into draw
/// code.
/// </summary>
/// <remarks>
/// <para>
/// Every length is in logical units, as a layout is, so a chart looks the same at every display scale. A line
/// width of an even number of units lands on whole pixels at scale 1; an odd one straddles a pixel boundary
/// and is drawn across the two pixels either side of it.
/// </para>
/// <para>
/// The three colours are the theme's to set: a chart left at <see cref="Neutral"/>'s value for one of them
/// takes that colour from the resolved style of its own widget kind and style class, and a chart whose style
/// sets one keeps it whatever the theme says. The lengths and the tick target are the screen's alone - a
/// theme that moved a gutter would move the plot under a chart's own reduction.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ChartStyle
{
    /// <summary>The plainest chart there is: grey ink on a dark plot, which a theme then replaces.</summary>
    public static ChartStyle Neutral => new()
    {
        PlotBackground = NeutralLook.PlotBackground,
        Grid = NeutralLook.PlotGrid,
        Labels = NeutralLook.PlotLabels,
        LineWidth = 2,
        GridWidth = 1,
        BarGap = 1,
        LabelGap = 4,
        ValueGutter = 44,
        TickGutter = 14,
        TargetTicks = 5,
    };

    /// <summary>
    /// The fill behind the plot, under the grid and the series, which the style of the chart's widget kind
    /// gives as its background while this is left at <see cref="Neutral"/>'s.
    /// </summary>
    public Rgba PlotBackground { get; init; }

    /// <summary>
    /// The colour of the grid, which is a line across the plot at each labelled tick; the style's grid while
    /// this is left at <see cref="Neutral"/>'s.
    /// </summary>
    public Rgba Grid { get; init; }

    /// <summary>
    /// The colour the axis labels are drawn in, which is the style's foreground while this is left at
    /// <see cref="Neutral"/>'s.
    /// </summary>
    public Rgba Labels { get; init; }

    /// <summary>How thick every series is drawn, in logical units.</summary>
    public int LineWidth { get; init; }

    /// <summary>How thick a grid line is, in logical units.</summary>
    public int GridWidth { get; init; }

    /// <summary>
    /// How many of the logical units a bar is given it leaves empty beside it, so that bars read as bars
    /// rather than as one block. A bar is never narrower than one unit, however narrow its share of the plot,
    /// so a chart of more bars than units drops the gap rather than losing a bar.
    /// </summary>
    public int BarGap { get; init; }

    /// <summary>
    /// The fewest logical units to leave between a label and the plot, and between one label and the next,
    /// which is what decides how many of an axis's ticks keep a label.
    /// </summary>
    public int LabelGap { get; init; }

    /// <summary>How many logical units to leave left of the plot for the value axis's labels.</summary>
    public int ValueGutter { get; init; }

    /// <summary>How many logical units to leave under the plot for the other axis's labels.</summary>
    public int TickGutter { get; init; }

    /// <summary>About how many ticks each axis aims for, which rounding the range may raise by one or two.</summary>
    public int TargetTicks { get; init; }

    /// <summary>Refuses a style no chart could be drawn in, which is what a default-built one is.</summary>
    /// <param name="style">The name of whatever was handed the style, for the exception to carry.</param>
    /// <exception cref="ArgumentOutOfRangeException">A length or the tick target is outside its range.</exception>
    internal void ThrowIfNotAStyle(string style)
    {
        if (LineWidth <= 0
            || GridWidth <= 0
            || LabelGap < 0
            || BarGap < 0
            || ValueGutter < 0
            || TickGutter < 0)
        {
            throw new ArgumentOutOfRangeException(
                style,
                this,
                "A chart's line and grid widths are above zero, and its label gap, its bar gap and its "
                    + "gutters are not negative.");
        }

        if (TargetTicks is < ChartAxis.SmallestTargetTicks or > ChartAxis.LargestTargetTicks)
        {
            throw new ArgumentOutOfRangeException(
                style,
                TargetTicks,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "An axis aims for between {0} and {1} ticks.",
                    ChartAxis.SmallestTargetTicks,
                    ChartAxis.LargestTargetTicks));
        }
    }
}
