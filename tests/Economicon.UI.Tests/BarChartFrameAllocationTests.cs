// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What writing a frame of a bar chart costs the heap: the values are handed over again and the whole chart
/// is written into the draw list every frame, and a collection in the middle of that is a hitch the player
/// sees (work/m5-charts/plan.json, T5).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class BarChartFrameAllocationTests
{
    private const int PixelSize = 4;
    private const int Bars = 200;
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 180;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 500;

    private static readonly ChartStyle Style = ChartStyle.Neutral with { ValueGutter = 40, TickGutter = 14 };
    private static readonly Rgba Ink = new(200, 0, 0, 255);

    private BarChartWidget _chart = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private double[] _values = null!;

    [SetUp]
    public void SetUp()
    {
        _chart = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _tree = new WidgetTree();
        Trees.WithBarChart(_tree, _chart);
        _list = new UiDrawList(
            new DrawQuad[512],
            new DrawGlyphRun[256],
            new LaidOutGlyph[16_384],
            new DrawPolyline[1],
            new Vector2[2]);

        _values = new double[Bars];
        for (var bar = 0; bar < Bars; bar++)
        {
            _values[bar] = ((bar * 37) % 101) - 50;
        }

        _chart.Show(_values, Ink);
        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    [Test]
    public void WriteDrawList_ABarChartOfTwoHundredBars_AllocatesNothing()
    {
        var report = default(ChartReport);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            _chart.Show(_values, Ink);
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list, default);
            report = _chart.Report;
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(report.PointsDrawn, Is.EqualTo(Bars), "the measured frames drew every bar");
        });
    }

    [Test]
    public void WriteDrawList_ABarChartWhoseValuesKeepRisingPastEveryTick_AllocatesNothing()
    {
        // New highest values rescale the value axis every frame, so its labels are laid out again from
        // scratch; nothing of that may reach the heap either.
        var value = 0d;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            for (var bar = 0; bar < Bars; bar++)
            {
                _values[bar] = value++;
            }

            _chart.Show(_values, Ink);
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list, default);
        });

        Assert.That(allocated, Is.Zero);
    }
}
