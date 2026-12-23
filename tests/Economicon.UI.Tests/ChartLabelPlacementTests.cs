// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where a chart puts its value axis's ticks and labels, over both kinds of chart there are: a line chart and
/// a bar chart showing the same range place them alike, because both work them out through the same code
/// (work/m5-charts/plan.json, T5).
/// </summary>
internal sealed class ChartLabelPlacementTests
{
    /// <summary>The kinds of chart the tree draws, each of which this fixture holds to the same rules.</summary>
    internal enum Kind
    {
        /// <summary>A chart of one series of history, drawn as a line.</summary>
        Line,

        /// <summary>A chart of one list of values, drawn as bars.</summary>
        Bar,
    }

    private const int PixelSize = 4;
    private const int ScreenWidth = 96;
    private const int ScreenHeight = 64;

    /// <summary>The readings both charts show, which give both the same value range: nothing to a hundred.</summary>
    private const int Readings = 11;
    private const int Step = 10;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        LabelGap = 2,
        ValueGutter = 24,
        TickGutter = 12,
        TargetTicks = 3,
    };

    private static readonly Rgba Ink = new(200, 0, 0, 255);

    /// <summary>Where the plot sits once the gutters are taken off the whole screen.</summary>
    private static LaidOutRect Plot =>
        new(Style.ValueGutter, 0, ScreenWidth - Style.ValueGutter, ScreenHeight - Style.TickGutter);

    [TestCase(Kind.Line)]
    [TestCase(Kind.Bar)]
    public void WriteDrawList_AChartOfEitherKind_LabelsEveryGridLineAcrossThePlot(Kind kind)
    {
        var list = AFrameOf(kind);

        var lines = GridLinesAcross(list);
        var labels = ValueLabels(list);
        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.Not.Empty, "the value axis drew its grid");
            Assert.That(labels, Has.Length.EqualTo(lines.Length), "one label beside every line");
            // The lowest value is at the foot of the plot, so both run up the axis as the values rise.
            Assert.That(
                labels.Select(label => label.Y),
                Is.Ordered.Descending,
                "the labels climb the axis with the values");
            Assert.That(lines.Select(line => line.Y), Is.Ordered.Descending, "as do the lines they name");
            Assert.That(
                labels.Select(label => label.X),
                Is.All.EqualTo(0),
                "every label sits in the gutter, which starts at the chart's own left edge");
        });
    }

    [TestCase(Kind.Line)]
    [TestCase(Kind.Bar)]
    public void WriteDrawList_AChartOfEitherKind_KeepsEvenItsHighestLabelInsideItsOwnBox(Kind kind)
    {
        var list = AFrameOf(kind);

        var labels = ValueLabels(list);
        Assert.Multiple(() =>
        {
            Assert.That(labels, Is.Not.Empty);
            Assert.That(
                labels.Select(label => label.Y),
                Is.All.GreaterThanOrEqualTo(0),
                "no label is drawn above the chart's own box");
        });
    }

    [Test]
    public void WriteDrawList_ALineChartAndABarChartOfTheSameRange_PlaceTheirValueTicksAlike()
    {
        var line = AFrameOf(Kind.Line);
        var bars = AFrameOf(Kind.Bar);

        Assert.That(GridLinesAcross(bars), Is.EqualTo(GridLinesAcross(line)));
    }

    [Test]
    public void WriteDrawList_ALineChartAndABarChartOfTheSameRange_WriteTheSameValueLabels()
    {
        var line = AFrameOf(Kind.Line);
        var bars = AFrameOf(Kind.Bar);

        Assert.Multiple(() =>
        {
            Assert.That(ValueLabels(bars), Is.EqualTo(ValueLabels(line)), "in the same places");
            Assert.That(GlyphsOfTheValueLabels(bars), Is.EqualTo(GlyphsOfTheValueLabels(line)), "as the same text");
        });
    }

    /// <summary>The grid lines of the value axis: the ones that span the plot from side to side.</summary>
    private static LaidOutRect[] GridLinesAcross(UiDrawList list) =>
        list.Quads.ToArray()
            .Where(quad => quad.Tint == Style.Grid && quad.Rectangle.Width == Plot.Width)
            .Select(quad => quad.Rectangle)
            .ToArray();

    /// <summary>
    /// The runs of the value axis's labels, which are the ones in the gutter: they are measured from the
    /// chart's own left edge, where the labels under the plot are measured from the plot's.
    /// </summary>
    private static DrawGlyphRun[] ValueLabels(UiDrawList list) =>
        list.GlyphRuns.ToArray().Where(run => run.X == 0).ToArray();

    private static LaidOutGlyph[] GlyphsOfTheValueLabels(UiDrawList list) =>
        ValueLabels(list)
            .SelectMany(run => list.Glyphs.Slice(run.FirstGlyph, run.GlyphCount).ToArray())
            .ToArray();

    /// <summary>
    /// A frame of a chart of one kind, both showing the readings 0, 10 ... 100 in the same box, so the two
    /// have the same value range and must come to the same axis.
    /// </summary>
    private static UiDrawList AFrameOf(Kind kind)
    {
        var tree = new WidgetTree();
        if (kind == Kind.Line)
        {
            var chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
            var series = new ChartSeries(Readings, Plot.Width);
            for (var reading = 0; reading < Readings; reading++)
            {
                series.Append(reading, reading * Step);
            }

            chart.Add(series, Ink);
            Trees.WithChart(tree, chart);
        }
        else
        {
            var chart = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
            var values = new double[Readings];
            for (var reading = 0; reading < Readings; reading++)
            {
                values[reading] = reading * Step;
            }

            chart.Show(values, Ink);
            Trees.WithBarChart(tree, chart);
        }

        var list = new UiDrawList(
            new DrawQuad[256],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[4],
            new Vector2[256]);
        tree.LayOut(ScreenWidth, ScreenHeight);
        list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        tree.WriteDrawList(list, default);
        return list;
    }
}
