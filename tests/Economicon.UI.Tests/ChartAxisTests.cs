// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where an axis puts its ticks: on round values, over every range a chart can be handed, and never more of
/// them than a caller's buffer is sized for.
/// </summary>
internal sealed class ChartAxisTests
{
    private const int PlotPixels = 400;
    private const int TargetTicks = 5;

    [Test]
    public void Of_ARangeOfWholeNumbers_PutsTicksOnMultiplesOfARoundStep()
    {
        var axis = ChartAxis.Of(3, 37, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Step, Is.EqualTo(10));
            Assert.That(axis.Lowest, Is.EqualTo(0));
            Assert.That(axis.Highest, Is.EqualTo(40));
            Assert.That(axis.TickCount, Is.EqualTo(5));
        });
    }

    [Test]
    public void Of_ARangeOfZero_WidensItAroundTheValueAndKeepsTheTicksRound()
    {
        var axis = ChartAxis.Of(5, 5, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Step, Is.EqualTo(5));
            Assert.That(axis.Lowest, Is.EqualTo(0));
            Assert.That(axis.Highest, Is.EqualTo(10));
            Assert.That(axis.ValueOfTick(1), Is.EqualTo(5), "the value itself is a tick");
        });
    }

    [Test]
    public void Of_ARangeOfZeroAtZero_GivesARangeAroundZero()
    {
        var axis = ChartAxis.Of(0, 0, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Lowest, Is.EqualTo(-1));
            Assert.That(axis.Highest, Is.EqualTo(1));
            Assert.That(axis.Step, Is.EqualTo(0.5));
        });
    }

    [Test]
    public void Of_ARangeAcrossZero_PutsATickOnZero()
    {
        var axis = ChartAxis.Of(-30, 70, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Step, Is.EqualTo(50));
            Assert.That(axis.Lowest, Is.EqualTo(-50));
            Assert.That(axis.Highest, Is.EqualTo(100));
            Assert.That(axis.ValueOfTick(1), Is.EqualTo(0));
        });
    }

    [Test]
    public void Of_AVeryLargeRange_PutsTicksOnRoundValuesOfItsOwnSize()
    {
        var axis = ChartAxis.Of(0, 2.5e12, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Step, Is.EqualTo(1e12));
            Assert.That(axis.Lowest, Is.EqualTo(0));
            Assert.That(axis.Highest, Is.EqualTo(3e12));
        });
    }

    [Test]
    public void Of_AVerySmallRange_PutsTicksOnRoundValuesOfItsOwnSize()
    {
        var axis = ChartAxis.Of(1e-7, 3e-7, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.Multiple(() =>
        {
            Assert.That(axis.Step, Is.EqualTo(5e-8));
            Assert.That(axis.Lowest, Is.EqualTo(1e-7));
            Assert.That(axis.Highest, Is.EqualTo(3e-7));
            Assert.That(axis.TickCount, Is.EqualTo(5));
        });
    }

    [TestCase(0, 1, ExpectedResult = 0.5)]
    [TestCase(0, 2, ExpectedResult = 0.5)]
    [TestCase(0, 3, ExpectedResult = 1)]
    [TestCase(0, 8, ExpectedResult = 2)]
    [TestCase(0, 25, ExpectedResult = 10)]
    [TestCase(0, 400, ExpectedResult = 100)]
    [TestCase(-7, -1, ExpectedResult = 2)]
    public double Of_ARange_StepsByOneTwoOrFiveTimesAPowerOfTen(double lowest, double highest) =>
        ChartAxis.Of(lowest, highest, PlotPixels, AxisDirection.Up, TargetTicks).Step;

    [Test]
    public void Of_EveryRangeAndTargetItTakes_NeverAsksForMoreTicksThanTheLargestItDeclares()
    {
        Assert.That(FirstRangeWithTooManyTicks(), Is.Null);
    }

    [Test]
    public void Of_EveryRangeItTakes_PutsEveryTickOnAMultipleOfTheStep()
    {
        Assert.That(FirstTickOffItsStep(), Is.Null);
    }

    [Test]
    public void Of_ARangeTheWrongWayRound_IsRefused()
    {
        Assert.That(
            () => ChartAxis.Of(10, 1, PlotPixels, AxisDirection.Up, TargetTicks),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(double.NaN)]
    [TestCase(double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity)]
    public void Of_ARangeEndThatIsNotANumber_IsRefused(double highest)
    {
        Assert.That(
            () => ChartAxis.Of(0, highest, PlotPixels, AxisDirection.Up, TargetTicks),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Of_APlotOfOnePixel_IsRefused()
    {
        Assert.That(
            () => ChartAxis.Of(0, 10, 1, AxisDirection.Up, TargetTicks),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(1)]
    [TestCase(51)]
    public void Of_ATargetOutsideTheRangeItTakes_IsRefused(int targetTicks)
    {
        Assert.That(
            () => ChartAxis.Of(0, 10, PlotPixels, AxisDirection.Up, targetTicks),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Of_ARangeTooNarrowForItsOwnMagnitude_SaysSo()
    {
        // A double holds about sixteen digits, so a window this narrow around a number this large is below
        // the precision of the values themselves: the axis refuses it rather than labelling noise.
        Assert.That(
            () => ChartAxis.Of(1e18, 1e18 + 1000, PlotPixels, AxisDirection.Up, TargetTicks),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("narrow"));
    }

    [Test]
    public void ValueOfTick_ATickOutsideTheAxis_IsRefused()
    {
        var axis = ChartAxis.Of(0, 40, PlotPixels, AxisDirection.Up, TargetTicks);

        Assert.That(
            () => axis.ValueOfTick(axis.TickCount),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private static string? FirstRangeWithTooManyTicks()
    {
        foreach (var (lowest, highest) in Ranges())
        {
            for (var target = ChartAxis.SmallestTargetTicks; target <= ChartAxis.LargestTargetTicks; target++)
            {
                var axis = ChartAxis.Of(lowest, highest, PlotPixels, AxisDirection.Up, target);
                if (axis.TickCount > ChartAxis.LargestTickCount)
                {
                    return $"{lowest} to {highest} at a target of {target} asked for {axis.TickCount} ticks";
                }
            }
        }

        return null;
    }

    private static string? FirstTickOffItsStep()
    {
        foreach (var (lowest, highest) in Ranges())
        {
            var axis = ChartAxis.Of(lowest, highest, PlotPixels, AxisDirection.Up, TargetTicks);
            for (var tick = 0; tick < axis.TickCount; tick++)
            {
                var value = axis.ValueOfTick(tick);
                var steps = Math.Round(value / axis.Step);
                if (Math.Abs(value - (steps * axis.Step)) > Math.Abs(axis.Step) * 1e-9)
                {
                    return $"{lowest} to {highest} put a tick at {value}, which is not a multiple of {axis.Step}";
                }
            }
        }

        return null;
    }

    private static IEnumerable<(double Lowest, double Highest)> Ranges()
    {
        double[] ends = [-1e9, -12345.678, -7, -0.003, 0, 0.003, 1, 7, 99.5, 12345.678, 1e9];
        foreach (var lowest in ends)
        {
            foreach (var highest in ends)
            {
                if (highest >= lowest)
                {
                    yield return (lowest, highest);
                }
            }
        }
    }
}
