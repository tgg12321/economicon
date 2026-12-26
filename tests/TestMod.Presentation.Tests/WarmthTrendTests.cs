// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod charting a value it publishes itself (goal.md *Charts follow published
/// data*, work/m5-charts/plan.json T7 and T9): it builds a line chart over the engine's public types alone,
/// binds its series to the floor's whole warmth by the name its own view model gives it, records one point
/// for each publication the frame thread sees, and draws the line inside the plot. The history it builds is
/// presentation state: a world the mod charts hashes exactly as one it does not, and a chart built after a
/// load holds nothing until the game fills it.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class WarmthTrendTests
{
    // The glyphs reach the GPU a page at a time, a bounded share of the upload a frame, so the first frames
    // have nothing to draw from. The cap turns an upload that never finishes into a failed test rather than
    // a test that hangs.
    private const int MostUploadFrames = 200;

    // Enough publications for the line to sweep the plot and few enough that every point is named in a test.
    private const int Ticks = 12;

    private App _app;
    private JsonLinesLog _log;
    private WarmthTrend _trend;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void OpenTheTrendAndCarryItsGlyphsToTheGpu()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _trend = new WarmthTrend(_app, _log, TestFonts.Syncopate());
        _pixels = new byte[WarmthTrend.Width * WarmthTrend.Height * OffscreenTarget.BytesPerPixel];

        // Reading the font file and rasterizing its glyphs are the mod's loading work, which the engine
        // refuses on the thread that opens the frames (design section 4.2), so a thread of its own does them
        // here as a game's loading thread would.
        new ThreadOfItsOwn(() => _trend.ReadItsFont()).Join();

        // A chart with no history labels no axis, so it asks for no glyph: the warm-up draws over a history
        // of its own and the tests that follow start from an empty chart again.
        _trend.Fill([new ChartPoint(0, 0), new ChartPoint(1, 10)]);

        var frames = 0;
        while (!EveryGlyphIsDrawnFromAPageTheGpuHas() && ++frames < MostUploadFrames)
        {
            new ThreadOfItsOwn(() => _trend.RasterizeAndCarryGlyphs()).Join();
        }

        Assert.That(frames, Is.LessThan(MostUploadFrames), "The trend's glyphs never reached the GPU.");
    }

    private bool EveryGlyphIsDrawnFromAPageTheGpuHas()
    {
        _trend.Paint(_pixels);
        var text = _trend.Text;
        return text.GlyphsDrawn > 0 && text.GlyphsPending == 0 && text.PagesWaitingForTheGpu == 0;
    }

    [OneTimeTearDown]
    public void CloseTheTrend()
    {
        _trend.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void ForgetTheHistory() => _trend.Fill([]);

    [Test]
    public void Record_ThePublicationsOfTheModsOwnFloor_HoldsExactlyTheValuesTheyCarriedInTickOrder()
    {
        using var run = AWorldOfTheModsFloor();

        ChartEveryPublication(run, Ticks);

        var points = new ChartPoint[Ticks];
        var held = _trend.CopyPointsTo(points);
        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo(Ticks));
            Assert.That(points, Is.EqualTo(ExpectedPoints(Ticks)));
        });
    }

    [Test]
    public void Record_ThePublicationTheChartAlreadyHolds_LeavesNoSecondPoint()
    {
        using var run = AWorldOfTheModsFloor();
        ChartEveryPublication(run, ticks: 1);

        // What a frame opened before the sim published again draws from: the lease it read last time, whose
        // tick the chart already holds and whose warmth the bound property therefore still reads.
        var recorded = _trend.Record(run.View.Tick);

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.False);
            Assert.That(_trend.PointsHeld, Is.EqualTo(1));
        });
    }

    [Test]
    public void Record_BeforeTheTrendFollowsAViewModel_SaysSoRatherThanRecordingNothing()
    {
        using var unbound = new WarmthTrend(_app, _log, TestFonts.Syncopate());

        Assert.Throws<InvalidOperationException>(() => unbound.Record(tick: 0));
    }

    [Test]
    public void Record_PublicationsTheFrameThreadSkipped_LeavesThoseTicksOutAndKeepsTheRestsOwnTicks()
    {
        using var run = AWorldOfTheModsFloor();

        // A frame thread slower than the sim: it takes the newest publication and the ones published while
        // it was drawing are gone.
        ChartEveryPublication(run, ticks: 1);
        Advance(run, ticks: 3);
        TakeThePublication(run);

        var points = new ChartPoint[2];
        _trend.CopyPointsTo(points);
        Assert.That(points, Is.EqualTo(new[] { ExpectedPoints(1)[0], ExpectedPoints(4)[^1] }));
    }

    [Test]
    public void Advance_OfAWorldTheModCharts_LeavesItsHashesAsARunNoChartReadsLeavesThem()
    {
        using var charted = AWorldOfTheModsFloor();
        using var unread = AWorldOfTheModsFloor(subscribe: false);

        ChartEveryPublication(charted, Ticks);
        Advance(unread, Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(_trend.PointsHeld, Is.EqualTo(Ticks), "the chart did record a history");
            Assert.That(charted.World.StateHashNow(), Is.EqualTo(unread.World.StateHashNow()));
            Assert.That(charted.World.FinalStateHash(), Is.EqualTo(unread.World.FinalStateHash()));
        });
    }

    [Test]
    public void PointsHeld_AChartBuiltAfterALoad_IsNothingUntilTheGameFillsIt()
    {
        using var run = AWorldOfTheModsFloor();
        ChartEveryPublication(run, Ticks);
        var kept = new ChartPoint[Ticks];
        _trend.CopyPointsTo(kept);

        // What a load leaves: the world is at its saved tick and the screen's chart is built afresh, since
        // no publication of the ticks before the load ever reaches it and nothing of the chart was saved.
        using var afterTheLoad = new WarmthTrend(_app, _log, TestFonts.Syncopate());
        var openedEmpty = afterTheLoad.PointsHeld;
        afterTheLoad.Fill(kept);

        Assert.Multiple(() =>
        {
            Assert.That(run.World.Tick, Is.EqualTo(Ticks), "the world went on from where it was loaded");
            Assert.That(openedEmpty, Is.Zero);
            Assert.That(afterTheLoad.PointsHeld, Is.EqualTo(Ticks), "a game that kept a history of its own");
        });
    }

    [Test]
    public void Paint_TheModsChartOfItsOwnPublishedValue_DrawsItsLineInsideThePlotAndNowhereElse()
    {
        using var run = AWorldOfTheModsFloor();
        ChartEveryPublication(run, Ticks);

        _trend.Paint(_pixels);

        var plot = _trend.Plot;
        var inThePlot = PixelsOfTheInk(
            new PixelBlock(plot.X, plot.Y, plot.Width, plot.Height));
        Assert.Multiple(() =>
        {
            Assert.That(_trend.Report.Segments, Is.GreaterThan(0), "the line was drawn");
            Assert.That(inThePlot, Is.GreaterThan(0), "pixels of the mod's own series");
            Assert.That(PixelsOfTheInk(WholePicture), Is.EqualTo(inThePlot), "no pixel of it outside the plot");
        });

        TestContext.Out.WriteLine(SaveThePicture());
    }

    // The picture the mod drew, written out so it can be looked at and not only counted (visibility rule).
    private string SaveThePicture()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "warmth-trend.png");
        using var file = File.Create(path);
        new PngEncoder().WriteRgba(file, WarmthTrend.Width, WarmthTrend.Height, _pixels);
        return path;
    }

    private static PixelBlock WholePicture => new(0, 0, WarmthTrend.Width, WarmthTrend.Height);

    /// <summary>
    /// The points the mod's chart must end up with: the floor's whole warmth at the end of each tick, at the
    /// tick the publication of that tick carried.
    /// </summary>
    private static ChartPoint[] ExpectedPoints(int ticks)
    {
        var points = new ChartPoint[ticks];
        for (var tick = 0; tick < ticks; tick++)
        {
            points[tick] = new ChartPoint(tick, FloorModule.WarmthAfter(tick + 1).Sum());
        }

        return points;
    }

    private static void Advance(ChartedRun run, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            run.World.Advance();
        }
    }

    private int PixelsOfTheInk(PixelBlock block) =>
        (block.Width * block.Height)
        - Pixels.CountOtherThan(_pixels, WarmthTrend.Width, block, WarmthTrend.Ink);

    private void ChartEveryPublication(ChartedRun run, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Advance(run, ticks: 1);
            TakeThePublication(run);
        }
    }

    // What the frame thread does with a publication: take the newest one nobody has taken into the mod's own
    // view model, which gives its buffer back, and record what the binding now reads at that tick.
    private void TakeThePublication(ChartedRun run)
    {
        if (run.View.TakeTheNewest())
        {
            _trend.Record(run.View.Tick);
        }
    }

    // A world of the mod's floor alone, built the way any host builds one, with the mod's own view of its
    // warmth subscribed to the publication the mod's module registers.
    private ChartedRun AWorldOfTheModsFloor(bool subscribe = true)
    {
        var time = TimeProvider.System;
        var metrics = new MetricSampler(capacity: 1);
        var jobs = new JobScheduler(threadCount: 1);
        var world = new WorldBuilder([new FloorModule()])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
        var view = new WarmthReadings(PublicationHandover<WarmthReading>.MinimumBufferCount);
        if (subscribe)
        {
            view.Subscribe(world);

            // The chart follows the floor's whole warmth by name, through the engine's public binding and
            // the lookup the build wrote into the mod's own view model (goal.md *Moddability*). A world
            // nothing reads is charted by nothing, so it is left unbound.
            _trend.Follow(view);
        }

        return new ChartedRun(world, view, metrics, jobs);
    }

    private sealed record ChartedRun(
        World World, WarmthReadings View, MetricSampler Metrics, JobScheduler Jobs)
        : IDisposable
    {
        public void Dispose()
        {
            this.Jobs.Dispose();
            this.Metrics.Dispose();
        }
    }
}
