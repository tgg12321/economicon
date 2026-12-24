// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a screen's bindings cost on the frame path. A refresh runs on every frame, whether or not anything
/// was published, so neither the frame that finds nothing moved nor the frame that writes a new value may
/// touch the heap: a view model's text is the string it already holds, and the version it is compared against
/// lives in the binding itself.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class BoundValuesAllocationTests
{
    private const int PixelSize = 6;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;
    private const int PlotColumns = 64;
    private const int PointsKept = 128;
    private const int DegreesColumn = 1;
    private const int Bars = 8;

    private static readonly string[] Places = ["Rimehold", "Stonewater"];

    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;

    [SetUp]
    public void SetUp()
    {
        _view = new WarmthView();
        _bound = new BoundValues<WarmthView>(_view);
        _bound.Shows(new TextWidget("", new FixedAdvanceFontFace(), PixelSize), "Place", _view.Text);
        _bound.Shows(
            new CheckboxWidget("Freezing", new FixedAdvanceFontFace(), PixelSize), "Freezing", _view.Truth);
    }

    [Test]
    public void Refresh_FramesInWhichNoBoundPropertyMovedAfterWarmUp_AllocatesNothing()
    {
        _view.Place = "Rimehold";
        var written = -1;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => written = _bound.Refresh(tick: 0));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.Zero, "a frame in which nothing moved writes into no widget");
        });
    }

    // A click is as much a per-frame path as a refresh: the screen reports the pointer every frame and hands
    // whatever it clicked to its bindings, which find the command by handle and give it.
    [Test]
    public void Clicked_FramesInWhichABoundButtonIsClickedAfterWarmUp_AllocatesNothing()
    {
        var tree = new WidgetTree();
        var button = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("Warm", new FixedAdvanceFontFace(), PixelSize));
        tree.LayOut(120, 60);
        _bound.Gives(tree, button, "warm", _view.Give);
        var given = false;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                var clicked = tree.ReportPointer(
                    new PointerFrame(1, 1) { WentDown = true, WentUp = true }, WidgetLooks.Neutral);
                given = _bound.Clicked(tree, clicked);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(given, Is.True, "every measured frame clicked the bound button");
            Assert.That(_view.Warmth, Is.EqualTo(WarmUpFrames + MeasuredFrames), "and gave its command");
        });
    }

    [Test]
    public void Refresh_FramesInWhichEveryBoundPropertyMovedAfterWarmUp_AllocatesNothing()
    {
        var written = -1;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            run =>
            {
                // Strings the test holds, as a view model filled from a publication holds its own: the
                // binding hands the widget the string itself and never builds one.
                _view.Place = Places[run % Places.Length];
                _view.Freezing = run % 2 == 0;
                written = _bound.Refresh(tick: 0);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo(2), "both bound widgets were written into");
        });
    }

    // A chart is read on the frame path like any other bound widget, and every frame of a running game
    // publishes a new value into it: the series records a point and the bar chart reads a whole list of rows,
    // so neither the point nor the read may reach the heap once the buffers have grown to the list's length.
    [Test]
    public void Refresh_FramesOfChartDataAfterWarmUp_AllocatesNothing()
    {
        var series = new ChartSeries(PointsKept, PlotColumns);
        var bars = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize);
        _bound.Charts(series, "Warmth", _view.Whole);
        var degrees = new Reading[Bars];
        _view.Readings.Take(degrees);
        _bound.Charts(bars, "Readings", DegreesColumn, new Rgba(0, 200, 0, 255), _view.Rows);
        var written = -1;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            run =>
            {
                _view.Warmth = run;
                for (var bar = 0; bar < degrees.Length; bar++)
                {
                    degrees[bar] = new Reading { Entity = bar, Degrees = run + bar };
                }

                _view.Readings.Take(degrees);
                written = _bound.Refresh(run);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo(2), "the series recorded a point and the bar chart was written");
            Assert.That(series.PointsHeld, Is.EqualTo(PointsKept), "and the ring filled and wrapped");
            Assert.That(bars.BarCount, Is.EqualTo(Bars));
        });
    }
}
