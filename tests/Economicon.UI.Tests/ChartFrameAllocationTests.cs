// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What writing a frame of a chart costs the heap: a point arrives in every series and the whole chart is
/// written into the draw list every frame, and a collection in the middle of that is a hitch the player sees.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ChartFrameAllocationTests
{
    private const int PixelSize = 4;
    private const int Capacity = 2_000;
    private const int SeriesCount = 4;
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 180;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 500;

    private static readonly ChartStyle Style = ChartStyle.Neutral with { ValueGutter = 40, TickGutter = 14 };

    private LineChartWidget _chart = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private long _tick;

    [SetUp]
    public void SetUp()
    {
        _chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _tree = new WidgetTree();
        Trees.WithChart(_tree, _chart);
        _list = new UiDrawList(
            new DrawQuad[256],
            new DrawGlyphRun[256],
            new LaidOutGlyph[16_384],
            new DrawPolyline[SeriesCount],
            new Vector2[SeriesCount * 2 * ScreenWidth]);

        for (var series = 0; series < SeriesCount; series++)
        {
            var points = new ChartSeries(Capacity, ScreenWidth);
            for (var tick = 0L; tick < Capacity; tick++)
            {
                points.Append(tick, ((tick * 37) % 101) + series);
            }

            _chart.Add(points, new Rgba((byte)(40 * series), 0, 0, 255));
        }

        _tick = Capacity;
        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    [Test]
    public void WriteDrawList_AChartOfFourFullSeries_AllocatesNothing()
    {
        var report = default(ChartReport);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            AppendToEverySeries();
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list);
            report = _chart.Report;
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(report.PointsDrawn, Is.GreaterThan(0), "the measured frames drew the chart");
            Assert.That(report.Segments, Is.GreaterThan(0));
        });
    }

    [Test]
    public void WriteDrawList_AChartWhoseValuesKeepRisingPastEveryTick_AllocatesNothing()
    {
        // New highest values rescale the value axis every frame, so its labels are laid out again from
        // scratch; nothing of that may reach the heap either.
        var value = 0d;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            for (var series = 0; series < SeriesCount; series++)
            {
                _chart.SeriesAt(series).Append(_tick, value++);
            }

            _tick++;
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list);
        });

        Assert.That(allocated, Is.Zero);
    }

    /// <summary>
    /// A chart under a theme reads the resolved style of its kind every frame it draws, so the frame that
    /// gave it its colours must cost the heap nothing either.
    /// </summary>
    [Test]
    public void WriteDrawList_AChartOfAThemeThatStylesIt_AllocatesNothing()
    {
        _tree.Restyle(Themes.Resolved(Themes.Style(
            WidgetTree.LineChart,
            """
            "background": "#0a141e",
            "grid": "#28323c",
            "foreground": "#46505a"
            """)));
        var drawn = default(Rgba);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            AppendToEverySeries();
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list);
            drawn = _list.Quads[0].Tint;
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(drawn, Is.EqualTo(new Rgba(10, 20, 30, 255)), "the plot in the theme's colour");
        });
    }

    private void AppendToEverySeries()
    {
        for (var series = 0; series < SeriesCount; series++)
        {
            _chart.SeriesAt(series).Append(_tick, ((_tick * 37) % 101) + series);
        }

        _tick++;
    }
}
