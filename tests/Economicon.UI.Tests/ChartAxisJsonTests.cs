// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What an axis says about itself, read back from its JSON, so an agent can see where a chart's ticks fell
/// and which of their labels did not fit, without a window.
/// </summary>
internal sealed class ChartAxisJsonTests
{
    private const int PlotPixels = 400;
    private const int PixelSize = 10;
    private const int LabelGap = 4;
    private const int TargetTicks = 5;

    private readonly FixedAdvanceFontFace _face = new();
    private readonly AxisTick[] _ticks = new AxisTick[ChartAxis.LargestTickCount];
    private readonly char[] _labels = new char[ChartAxis.LargestTickCount * ChartAxis.LongestLabel];

    [Test]
    public void Write_AnUprightAxis_IsOneObjectHoldingItsRangeStepAndEveryLabelledTick()
    {
        var axis = ChartAxis.Of(-30, 70, PlotPixels, AxisDirection.Up, TargetTicks);
        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);
        using var output = new MemoryStream();

        ChartAxisJson.Write(axis, labels, _ticks, _labels, output);

        using var read = JsonDocument.Parse(output.ToArray());
        var root = read.RootElement;
        var ticks = root.GetProperty("ticks");
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("lowest").GetDouble(), Is.EqualTo(-50));
            Assert.That(root.GetProperty("highest").GetDouble(), Is.EqualTo(100));
            Assert.That(root.GetProperty("step").GetDouble(), Is.EqualTo(50));
            Assert.That(root.GetProperty("plotPixels").GetInt32(), Is.EqualTo(PlotPixels));
            Assert.That(root.GetProperty("direction").GetString(), Is.EqualTo("up"));
            Assert.That(root.GetProperty("tickCount").GetInt32(), Is.EqualTo(4));
            Assert.That(root.GetProperty("labelsKept").GetInt32(), Is.EqualTo(4));
            Assert.That(root.GetProperty("labelsDropped").GetInt32(), Is.Zero);
            Assert.That(root.GetProperty("widestLabel").GetInt32(), Is.EqualTo(3 * PixelSize));
            Assert.That(ticks.GetArrayLength(), Is.EqualTo(4));
            Assert.That(ticks[0].GetProperty("label").GetString(), Is.EqualTo("-50"));
            Assert.That(ticks[0].GetProperty("pixel").GetInt32(), Is.EqualTo(PlotPixels - 1));
            Assert.That(ticks[3].GetProperty("value").GetDouble(), Is.EqualTo(100));
        });
    }

    [Test]
    public void Write_AnAxisWhoseLabelsDidNotAllFit_SaysHowManyWereDropped()
    {
        var axis = ChartAxis.Of(0, 1000, 200, AxisDirection.Across, 11);
        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);
        using var output = new MemoryStream();

        ChartAxisJson.Write(axis, labels, _ticks, _labels, output);

        using var read = JsonDocument.Parse(output.ToArray());
        var root = read.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("direction").GetString(), Is.EqualTo("across"));
            Assert.That(root.GetProperty("labelsDropped").GetInt32(), Is.EqualTo(labels.Dropped));
            Assert.That(root.GetProperty("ticks").GetArrayLength(), Is.EqualTo(labels.Kept));
        });
    }

    [Test]
    public void Write_FewerTicksThanWereKept_Throws()
    {
        var axis = ChartAxis.Of(0, 40, PlotPixels, AxisDirection.Up, TargetTicks);
        var labels = axis.LayOutLabels(_ticks, _labels, _face, PixelSize, LabelGap);
        using var output = new MemoryStream();

        Assert.That(
            () => ChartAxisJson.Write(axis, labels, _ticks.AsSpan(0, labels.Kept - 1), _labels, output),
            Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void Write_NoStream_Throws()
    {
        Assert.That(
            () => ChartAxisJson.Write(default, default, default, default, null!),
            Throws.InstanceOf<ArgumentNullException>());
    }
}
