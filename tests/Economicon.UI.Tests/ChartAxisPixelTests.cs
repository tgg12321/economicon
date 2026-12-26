// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The step from a value to the pixel of the plot it is drawn at, over the display scales a player's screen
/// can report.
/// </summary>
internal sealed class ChartAxisPixelTests
{
    private const int PlotUnits = 300;
    private const int TargetTicks = 5;

    [Test]
    public void PixelOf_TheEndsOfAnUprightAxis_AreTheTopAndBottomRowsOfThePlot()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.PixelOf(axis.Lowest), Is.EqualTo(399));
            Assert.That(axis.PixelOf(axis.Highest), Is.Zero);
            // Half way up a plot of an even number of rows falls between two of them: the value is 200
            // rows above the bottom row, which is 199 rows below the top one.
            Assert.That(axis.PixelOf(20), Is.EqualTo(199));
        });
    }

    [Test]
    public void PixelOf_TheEndsOfAnAxisAcrossThePlot_AreItsLeftAndRightColumns()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Across, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.PixelOf(axis.Lowest), Is.Zero);
            Assert.That(axis.PixelOf(axis.Highest), Is.EqualTo(399));
        });
    }

    [Test]
    public void PixelOf_AValueOutsideTheRange_IsTheEdgeItPassed()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.PixelOf(-1000), Is.EqualTo(399));
            Assert.That(axis.PixelOf(1000), Is.Zero);
        });
    }

    [TestCase(1f, 100)]
    [TestCase(1.5f, 100)]
    [TestCase(2f, 100)]
    public void PixelOf_EveryValueOfTheRange_FallsInsideThePlotAtTheDisplaysScale(
        float displayScale, int playerMultiplierPercent)
    {
        var plotPixels = UiScale.Of(displayScale, playerMultiplierPercent).PixelsOf(PlotUnits);

        Assert.That(FirstValueOutsideThePlot(plotPixels), Is.Null);
    }

    [TestCase(1f, 100)]
    [TestCase(1.5f, 100)]
    [TestCase(2f, 100)]
    public void ValueAt_ThePixelAValueFallsOn_IsThatValueToWithinAPixel(
        float displayScale, int playerMultiplierPercent)
    {
        var plotPixels = UiScale.Of(displayScale, playerMultiplierPercent).PixelsOf(PlotUnits);

        Assert.That(FirstValueThatDoesNotComeBack(plotPixels), Is.Null);
    }

    [Test]
    public void ValueAt_TheEndsOfAnUprightPlot_AreTheEndsOfTheRange()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.ValueAt(399), Is.EqualTo(axis.Lowest));
            Assert.That(axis.ValueAt(0), Is.EqualTo(axis.Highest));
        });
    }

    [Test]
    public void ValueAt_APixelOutsideThePlot_IsRefused()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(() => axis.ValueAt(400), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => axis.ValueAt(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    private static string? FirstValueOutsideThePlot(int plotPixels)
    {
        foreach (var direction in Directions)
        {
            var axis = ChartAxis.Of(-12.5, 87.5, plotPixels, direction, TargetTicks);
            for (var step = 0; step <= 1000; step++)
            {
                var value = axis.Lowest + ((axis.Highest - axis.Lowest) * step / 1000);
                var pixel = axis.PixelOf(value);
                if (pixel < 0 || pixel >= plotPixels)
                {
                    return $"{value} fell on pixel {pixel} of a plot of {plotPixels} running {direction}";
                }
            }
        }

        return null;
    }

    private static string? FirstValueThatDoesNotComeBack(int plotPixels)
    {
        foreach (var direction in Directions)
        {
            var axis = ChartAxis.Of(-12.5, 87.5, plotPixels, direction, TargetTicks);
            var aPixelsWorth = (axis.Highest - axis.Lowest) / (plotPixels - 1);
            for (var step = 0; step <= 1000; step++)
            {
                var value = axis.Lowest + ((axis.Highest - axis.Lowest) * step / 1000);
                var back = axis.ValueAt(axis.PixelOf(value));
                if (Math.Abs(back - value) > aPixelsWorth)
                {
                    return $"{value} came back as {back}, more than the {aPixelsWorth} one pixel stands for";
                }
            }
        }

        return null;
    }

    private static AxisDirection[] Directions => [AxisDirection.Across, AxisDirection.Up];
}
