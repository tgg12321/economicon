// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// The line chart on the sample's screen, as an agent reads and drives it: two series its pack's layout file
/// binds by name to values the simulation publishes every tick, a point of each per publication, and the note
/// the chart fills with the readings under the pointer.
/// </summary>
[TestFixture]
internal sealed class SampleScreenChartTests
{
    /// <summary>The size the screen is written at, which every supported size is a whole scale of.</summary>
    private const int Width = 1920;

    private const int Height = 1080;

    private const string Chart = "samplescreen:spread";

    private const string NoteId = "samplescreen:spread-note";

    private const long At = 1_000;

    /// <summary>Publications to take before reading the chart: enough that a point per tick is countable.</summary>
    private const int Publications = 6;

    private PackSet _packs = null!;
    private FontLibrary _fonts = null!;
    private JsonLinesLog _log = null!;
    private MetricSampler _metrics = null!;
    private JobScheduler _jobs = null!;
    private World _world = null!;
    private ScreenView _view = null!;

    [SetUp]
    public void OpenTheScreen()
    {
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _metrics = new MetricSampler(8);
        _jobs = new JobScheduler(1);
        _packs = SampleScreenRun.OpenPacks(modded: false, SampleScreenRun.BesideTheProgram);
        var (screens, themes, _) = SampleScreenRun.TheScreensOf(_packs);
        _fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(_packs, _fonts);
        _view = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(_fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(SampleScreenRun.ScreenTheme),
            () => Assert.Fail("The screen ordered a step from a test that wired none."));
        _world = new WorldBuilder([new SampleScreenModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();
        _view.SubscribeToLines(_world);
        _view.SubscribeToEntries(_world);
        _view.SubscribeToTheRange(_world);
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    [Test]
    public void Tree_AfterARunOfPublications_HoldsOnePointPerPublicationInEachOfTheChartsSeries()
    {
        DrawTicks(Publications);

        using var tree = TreeJson.Of(_view.Tree);
        var chart = TreeJson.WidgetNamed(tree, Chart);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.Kind(chart), Is.EqualTo("engine:line-chart"));
            Assert.That(TreeJson.State(chart, "series"), Is.EqualTo(2), "the two the layout file wrote");
            Assert.That(
                TreeJson.State(chart, "points"),
                Is.EqualTo(2 * Publications),
                "one point per series per publication, and none of a tick already held");
            Assert.That(_view.ShownRangeTick, Is.EqualTo(Publications - 1));
        });
    }

    /// <summary>
    /// The history is what the screen was published and not one point a frame: redrawing the same
    /// publication over and over leaves the chart holding exactly what it held.
    /// </summary>
    [Test]
    public void Tree_AfterManyFramesOfOnePublication_HoldsNoSecondPointOfThatTick()
    {
        DrawTicks(Publications);
        var held = PointsHeld();

        for (var frame = 0; frame < 20; frame++)
        {
            _view.Draw(Width, Height, TreeJson.ADrawList());
        }

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo(2 * Publications), "one per series per publication so far");
            Assert.That(PointsHeld(), Is.EqualTo(held), "and no point of a tick the chart already held");
        });
    }

    /// <summary>
    /// The axis an agent reads the chart's values against: its ends are round values enclosing every reading
    /// the series hold, and the frame labelled them, so the chart can be read with no window
    /// (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Tree_AfterARunOfPublications_HoldsAnAxisLabelledOverTheReadingsTheSeriesHold()
    {
        DrawTicks(Publications);
        var series = _view.Tree.StateOf<LineChartWidget>(_view.Tree.WidgetOf(Chart));
        var readings = Readings(series);

        using var tree = TreeJson.Of(_view.Tree);
        var chart = TreeJson.WidgetNamed(tree, Chart);
        Assert.Multiple(() =>
        {
            Assert.That(
                double.Parse(TreeJson.StateText(chart, "lowest")!, CultureInfo.InvariantCulture),
                Is.LessThanOrEqualTo(readings.Min()),
                "the axis starts at or below the lowest reading the chart holds");
            Assert.That(
                double.Parse(TreeJson.StateText(chart, "highest")!, CultureInfo.InvariantCulture),
                Is.GreaterThanOrEqualTo(readings.Max()),
                "and ends at or above the highest");
            Assert.That(TreeJson.State(chart, "labels"), Is.GreaterThan(0), "and the frame labelled it");
        });
    }

    /// <summary>
    /// And the store the chart's series are published from answers a state query, so an agent can read the
    /// spread the simulation holds without the screen at all (.claude/rules/visibility.md, <i>new state is
    /// queryable</i>).
    /// </summary>
    [Test]
    public void StateQuery_TheRangeStore_ReadsTheHighestAndTheLowestReadingOfTheTickJustRun()
    {
        DrawTicks(Publications);

        var series = _view.Tree.StateOf<LineChartWidget>(_view.Tree.WidgetOf(Chart));
        Assert.Multiple(() =>
        {
            Assert.That(StateRead("samplescreen:range/0/0"), Is.EqualTo(Newest(series.SeriesAt(0))));
            Assert.That(StateRead("samplescreen:range/0/1"), Is.EqualTo(Newest(series.SeriesAt(1))));
        });
    }

    /// <summary>
    /// Pointing at the chart by ID fills its note with the readings of the point nearest the pointer, in the
    /// tree begun after the pointer moved: one line a series, each the exact tick and value the simulation
    /// published, which is what the engine's own tooltip kind then draws over the screen.
    /// </summary>
    [Test]
    public void PointAt_TheChartById_NotesTheExactReadingsOfTheNearestPointInTheNextTree()
    {
        DrawTicks(Publications);

        var refusal = _view.Tree.PointAt(Chart, At);

        var note = _view.Tree.StateOf<TooltipWidget>(_view.Tree.WidgetOf(NoteId));
        var lines = note.Text.Text.Split('\n');
        var series = _view.Tree.StateOf<LineChartWidget>(_view.Tree.WidgetOf(Chart));
        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None), "a chart with a note answers the pointer");
            Assert.That(lines, Has.Length.EqualTo(2), "one line for each of the chart's two series");
            Assert.That(PointNoted(lines[0]), Is.AnyOf(PointsOf(series.SeriesAt(0))));
            Assert.That(PointNoted(lines[1]), Is.AnyOf(PointsOf(series.SeriesAt(1))));
        });
    }

    // One line of the chart's note, as "tick: value", read back into the point it names.
    private static ChartPoint PointNoted(string line)
    {
        var parts = line.Split(": ");
        Assert.That(parts, Has.Length.EqualTo(2), $"'{line}' is no reading of a chart's note");
        return new ChartPoint(
            long.Parse(parts[0], CultureInfo.InvariantCulture),
            double.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static ChartPoint[] PointsOf(ChartSeries series)
    {
        var points = new ChartPoint[series.PointsHeld];
        series.CopyPointsTo(points);
        return points;
    }

    private static double[] Readings(LineChartWidget chart) =>
        [.. Enumerable.Range(0, chart.SeriesCount)
            .SelectMany(series => PointsOf(chart.SeriesAt(series)))
            .Select(point => point.Value)];

    /// <summary>The value of the newest point a series holds, as the fixed point the store keeps it in.</summary>
    private static double Newest(ChartSeries series) => PointsOf(series)[^1].Value;

    // One field of the range store as a state query answers it, read out of the world by the same reader
    // econ inspect and the control API answer with.
    private double StateRead(string field)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(field, out var query), Is.Null);
        using var answer = new MemoryStream();
        WorldStateJson.Write(_world, query, StateLimits.Of(8, 64).FirstPage, answer);
        answer.Position = 0;
        using var read = JsonDocument.Parse(answer);
        return read.RootElement.GetProperty("value").GetDouble();
    }

    private int PointsHeld()
    {
        using var tree = TreeJson.Of(_view.Tree);
        return TreeJson.State(TreeJson.WidgetNamed(tree, Chart), "points");
    }

    private void DrawTicks(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            ScreenFrames.TakeTheNextTickOf(_world, _view);
            _view.Draw(Width, Height, TreeJson.ADrawList());
        }
    }

}
