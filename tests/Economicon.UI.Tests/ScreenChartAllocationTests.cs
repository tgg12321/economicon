// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a screen of charts built from a pack costs on the frame path (goal work/m5-layout-files, T11).
/// Reading the file, making each series' ring and binding its name happen once, as the screen is built; every
/// frame afterwards reduces, lays out and draws, which is what a chart written in code pays too.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScreenChartAllocationTests
{
    private const int PixelSize = 11;

    private const int WarmUpFrames = 20;

    private const int MeasuredFrames = 2_000;

    private const int AreaWidth = 640;

    private const int AreaHeight = 480;

    private const int Rows = 16;

    private const string Screen = "testpack.screens:main";

    private const string View = "testpack.screens:warmth";

    // A line chart of two series over the two number properties and a bar chart over a list property, each
    // given a box of its own so the frame measures the charts and not a container working out their shares.
    private const string ACharted = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:warmth-over-time",
            "screen": "testpack.screens:main", "kind": "engine:line-chart",
            "width": { "pixels": 320 }, "height": { "pixels": 200 },
            "pointsHeld": { "points": 256 },
            "series": [ { "binding": "Warmth", "colour": "#50a0c8" }, { "binding": "average" } ] },
          { "type": "engine:widget", "id": "testpack.screens:degrees-by-station",
            "screen": "testpack.screens:main", "kind": "engine:bar-chart",
            "width": { "pixels": 320 }, "height": { "pixels": 200 },
            "binding": "Readings", "column": { "index": 1 } }
        ]
        """;

    private TestFolder _folder = null!;
    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;
    private WidgetTree _tree = null!;

    // The rows the measured frames publish, written over in place: a view model filled from a publication
    // holds its own buffer too, so a test that built one a frame would measure the test and not the chart.
    private Reading[] _readings = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestFolder.Create();
        _view = new WarmthView();
        _readings = new Reading[Rows];
        _view.Readings.Take(DegreesFrom(0));
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views(View));
        var load = ScreenPacks.Written(screens, _folder, ACharted);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.Message)));
        _bound = new BoundValues<WarmthView>(_view);
        _tree = new WidgetTree();
        screens.Open(
            _tree,
            new NamespacedId(Screen),
            new FixedAdvanceFontFace(),
            PixelSize,
            ScreenBindings.Of(
                ViewModelType.Of<WarmthView>(new NamespacedId(View)),
                _bound,
                rows: _view.Rows,
                whole: _view.Whole,
                point: _view.FixedPoint));
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>
    /// The frame path of an open screen of charts: laying it out and writing its draw list, which is what
    /// every frame of a screen on view does whether a pack or code built it (goal.md, <i>Performance</i>).
    /// The opening itself allocates - the defs, each series' ring, the chart's buffers - and happens once.
    /// </summary>
    [Test]
    public void Frame_WarmedFramesOfAnOpenPackScreenOfCharts_AllocateNothing()
    {
        var list = NewList();
        var polylines = 0;
        FillTheHistories();

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                _tree.LayOut(AreaWidth, AreaHeight);
                list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
                _tree.WriteDrawList(list);
                polylines = list.Polylines.Length;
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(polylines, Is.EqualTo(2), "every measured frame drew both series of the line chart");
        });
    }

    /// <summary>
    /// And the publications under it: a point appended to each series of the line chart and the bar chart's
    /// values read again, in the frames of a chart whose rings are already full and drop a point to make room.
    /// </summary>
    [Test]
    public void Refresh_PublicationsReachingAPackScreensCharts_AllocateNothing()
    {
        var list = NewList();
        var tick = 0L;
        FillTheHistories();

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            run =>
            {
                _view.Warmth = run;
                _view.Mean = Fixed64.One * run;
                _view.Readings.Take(DegreesFrom(run));
                _bound.Refresh(++tick);
                _tree.LayOut(AreaWidth, AreaHeight);
                list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
                _tree.WriteDrawList(list);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                _tree.StateOf<LineChartWidget>(_tree.ChildOf(WidgetTree.Root, 0)).SeriesAt(0).PointsHeld,
                Is.GreaterThan(0),
                "the publications reached the series");
        });
    }

    // Every ring full and every buffer the width of the plot before the measured frames, so the frames
    // measured are the steady ones: a chart still filling grows its buffers, which happens once.
    private void FillTheHistories()
    {
        for (var warm = 0; warm < 400; warm++)
        {
            _view.Warmth = warm;
            _view.Mean = Fixed64.One * warm;
            _bound.Refresh(warm + 1);
            _tree.LayOut(AreaWidth, AreaHeight);
        }
    }

    private Reading[] DegreesFrom(int lowest)
    {
        for (var row = 0; row < _readings.Length; row++)
        {
            _readings[row] = new Reading { Entity = row, Degrees = Fixed64.One * (lowest + row) };
        }

        return _readings;
    }

    private static UiDrawList NewList() => new(
        new DrawQuad[512],
        new DrawGlyphRun[128],
        new LaidOutGlyph[8192],
        new DrawPolyline[8],
        new Vector2[4096]);
}
