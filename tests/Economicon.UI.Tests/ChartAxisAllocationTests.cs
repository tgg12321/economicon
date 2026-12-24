// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What an axis costs the heap on the frame path: a series that keeps setting a new highest value gives the
/// chart a new range every frame, so the ticks and their labels are laid out again every frame.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ChartAxisAllocationTests
{
    private const int PlotPixels = 400;
    private const int PixelSize = 10;
    private const int LabelGap = 4;
    private const int TargetTicks = 6;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    private readonly FixedAdvanceFontFace _face = new();
    private readonly AxisTick[] _ticks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly char[] _labels = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];

    [Test]
    public void LayOutLabels_WhileTheRangeKeepsGrowing_AllocatesNothing()
    {
        var kept = 0;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            var axis = ChartAxis.Of(-frame, (frame * 3) + 1, PlotPixels, AxisDirection.Up, TargetTicks);
            kept = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap).Kept;
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(kept, Is.GreaterThan(0), "the measured frames laid labels out");
        });
    }

    [Test]
    public void LayOutLabels_AnAxisOfFractionsAcrossThePlot_AllocatesNothing()
    {
        // The decimal places a step below one needs are the longest labels an axis writes, and writing them
        // is where a number would reach the heap if it were formatted into a string.
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            var axis = ChartAxis.Of(0, 0.0001 * (frame + 1), PlotPixels, AxisDirection.Across, TargetTicks);
            axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);
        });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void PixelOf_EveryFrameOfASeries_AllocatesNothing()
    {
        var axis = ChartAxis.Of(0, 100, PlotPixels, AxisDirection.Up, TargetTicks);
        var pixel = 0;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            pixel = axis.PixelOf(frame % 100);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(pixel, Is.InRange(0, PlotPixels - 1));
        });
    }
}
