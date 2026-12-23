// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The labels beside an axis: their digits, which ticks keep one when they will not all fit, and the room
/// they ask a chart for.
/// </summary>
internal sealed class ChartAxisLabelTests
{
    private const int PixelSize = 10;
    private const int LabelGap = 4;
    private const int TargetTicks = 5;

    private readonly FixedAdvanceFontFace _face = new();
    private readonly AxisTick[] _ticks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly char[] _labels = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];

    [Test]
    public void LayOutLabels_AnAxisOfWholeNumbers_WritesTheTicksDigitsWithNoDecimalPlaces()
    {
        var axis = ChartAxis.Of(3, 37, 400, AxisDirection.Up, TargetTicks);

        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(labels.Kept, Is.EqualTo(5));
            Assert.That(labels.Dropped, Is.Zero);
            Assert.That(TextOf(0), Is.EqualTo("0"));
            Assert.That(TextOf(4), Is.EqualTo("40"));
        });
    }

    [Test]
    public void LayOutLabels_AnAxisSteppingInTenths_WritesAsManyDecimalPlacesAsTheStepHas()
    {
        var axis = ChartAxis.Of(0, 1.6, 400, AxisDirection.Up, TargetTicks);

        axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Step, Is.EqualTo(0.5));
            Assert.That(TextOf(0), Is.EqualTo("0.0"));
            Assert.That(TextOf(1), Is.EqualTo("0.5"));
        });
    }

    [Test]
    public void LayOutLabels_ARangeAcrossZero_WritesTheSignOnTheNegativeTicks()
    {
        var axis = ChartAxis.Of(-30, 70, 400, AxisDirection.Up, TargetTicks);

        axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(TextOf(0), Is.EqualTo("-50"));
            Assert.That(TextOf(1), Is.EqualTo("0"));
        });
    }

    [Test]
    public void LayOutLabels_UnderASystemLanguageThatWritesADecimalCommaAndItsOwnSign_WritesTheSameDigits()
    {
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = ACultureThatWritesADecimalComma();
            var axis = ChartAxis.Of(-1.6, 1.6, 400, AxisDirection.Up, 9);

            axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

            Assert.Multiple(() =>
            {
                Assert.That(axis.Step, Is.EqualTo(0.5));
                Assert.That(TextOf(0), Is.EqualTo("-2.0"));
                Assert.That(TextOf(1), Is.EqualTo("-1.5"));
            });
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    [Test]
    public void LayOutLabels_AnUprightAxisWithNoRoomForEveryLabel_KeepsEveryNthTickAndSaysHowManyItDropped()
    {
        // Thirteen ticks up a plot 60 pixels tall, where one line of this face is 40 pixels: no more than
        // two labels fit, and the step that shows two is the whole twelve ticks, so they are the ends.
        var axis = ChartAxis.Of(0, 12, 60, AxisDirection.Up, 13);
        var line = _face.Metrics(PixelSize);

        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(axis.TickCount, Is.EqualTo(13));
            Assert.That(labels.Kept, Is.EqualTo(2));
            Assert.That(labels.Dropped, Is.EqualTo(11));
            Assert.That(TextOf(0), Is.EqualTo("0"));
            Assert.That(TextOf(1), Is.EqualTo("12"));
            Assert.That(
                _ticks[0].Pixel - _ticks[1].Pixel,
                Is.GreaterThanOrEqualTo(line.Ascent + line.Descent + line.LineGap + LabelGap));
        });
    }

    [Test]
    public void LayOutLabels_AnAxisAcrossANarrowPlot_ThinsTheLabelsUntilNoTwoTouch()
    {
        var axis = ChartAxis.Of(0, 1000, 200, AxisDirection.Across, 11);

        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(labels.Dropped, Is.GreaterThan(0), "the labels did not all fit");
            Assert.That(FirstPairOfLabelsThatOverlap(labels), Is.Null);
        });
    }

    [Test]
    public void LayOutLabels_APlotTooNarrowForEveryLabel_KeepsTheHighestTickLabelledAsWellAsTheLowest()
    {
        // Eleven ticks across 240 pixels, where the widest label is 60 of them: a step of three ticks would
        // fit, and a step of five is taken instead so that the top of the range is a number the reader sees.
        var axis = ChartAxis.Of(0, 100000, 240, AxisDirection.Across, 11);

        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(labels.Kept, Is.EqualTo(3));
            Assert.That(TextOf(0), Is.EqualTo("0"));
            Assert.That(TextOf(2), Is.EqualTo("100000"));
            Assert.That(_ticks[2].Pixel, Is.EqualTo(239));
        });
    }

    [Test]
    public void LayOutLabels_EveryPlotSizeAndPixelSizeItTakes_LeavesNoTwoLabelsOverlapping()
    {
        Assert.That(FirstPlotWhereLabelsOverlap(), Is.Null);
    }

    [Test]
    public void LayOutLabels_AnUprightAxis_AsksForTheRoomItsWidestLabelNeeds()
    {
        var axis = ChartAxis.Of(-30, 70, 400, AxisDirection.Up, TargetTicks);

        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        // Every glyph of this face advances the pixel size, so "-50" is three of them wide.
        Assert.That(labels.WidestLabel, Is.EqualTo(3 * PixelSize));
    }

    [Test]
    public void LayOutLabels_TicksOnTheirPixels_PutsTheLowestAndHighestOnThePlotsEdges()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);

        Assert.Multiple(() =>
        {
            Assert.That(_ticks[0].Pixel, Is.EqualTo(399));
            Assert.That(_ticks[labels.Kept - 1].Pixel, Is.Zero);
            Assert.That(_ticks[0].Value, Is.EqualTo(0));
        });
    }

    [Test]
    public void LayOutLabels_ABufferTooSmallForTheTicks_SaysSo()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.That(
            () => axis.LayOutLabels(new AxisTick[axis.TickCount - 1], _labels, _face, PixelSize, LabelGap),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("5 ticks"));
    }

    [Test]
    public void LayOutLabels_ACharacterBufferTooSmallForTheLabels_SaysSo()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.That(
            () => axis.LayOutLabels(_ticks, new char[ChartAxis.LongestLabel], _face, PixelSize, LabelGap),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("characters"));
    }

    [Test]
    public void LayOutLabels_WithNoFace_IsRefused()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.That(
            () => axis.LayOutLabels(_ticks, _labels, null!, PixelSize, LabelGap),
            Throws.InstanceOf<ArgumentNullException>());
    }

    [Test]
    public void LayOutLabels_ANegativeGap_IsRefused()
    {
        var axis = ChartAxis.Of(0, 40, 400, AxisDirection.Up, TargetTicks);

        Assert.That(
            () => axis.LayOutLabels(_ticks, _labels, _face, PixelSize, -1),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private string TextOf(int tick) =>
        new(_labels, _ticks[tick].LabelStart, _ticks[tick].LabelLength);

    private string? FirstPairOfLabelsThatOverlap(AxisLabels labels)
    {
        var metrics = _face.Metrics(PixelSize);
        for (var tick = 1; tick < labels.Kept; tick++)
        {
            var apart = Math.Abs(_ticks[tick].Pixel - _ticks[tick - 1].Pixel);
            var room = labels.WidestLabel + LabelGap;
            if (apart < room)
            {
                return $"the labels of {_ticks[tick - 1].Value} and {_ticks[tick].Value} are {apart} pixels "
                    + $"apart and need {room}, with a line of {metrics.Ascent + metrics.Descent} pixels";
            }
        }

        return null;
    }

    private string? FirstPlotWhereLabelsOverlap()
    {
        foreach (var plotPixels in (int[])[20, 61, 128, 400, 1097])
        {
            foreach (var pixelSize in (int[])[8, 11, 24])
            {
                foreach (var target in (int[])[3, 7, 21, 50])
                {
                    var axis = ChartAxis.Of(-1234.5, 6789, plotPixels, AxisDirection.Across, target);
                    var labels = axis.LayOutLabels(_ticks, _labels, _face, pixelSize, LabelGap);
                    for (var tick = 1; tick < labels.Kept; tick++)
                    {
                        var apart = _ticks[tick].Pixel - _ticks[tick - 1].Pixel;
                        if (apart < labels.WidestLabel + LabelGap)
                        {
                            return $"a plot of {plotPixels} pixels at a pixel size of {pixelSize} and a "
                                + $"target of {target} left two labels {apart} pixels apart";
                        }
                    }
                }
            }
        }

        return null;
    }

    private static CultureInfo ACultureThatWritesADecimalComma()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NegativeSign = "!";
        return culture;
    }
}
