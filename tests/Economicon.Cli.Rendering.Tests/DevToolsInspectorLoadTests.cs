// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The development tools' three state panels at work over the drawn table, at a size the fast tier can run:
/// the same world, the same million-row store, the same thirty-two plots and the same systems as the
/// full-size scene, drawn into a hidden window. A row whose inspector never showed a page, whose plots never
/// drew or whose profiler never read the systems would measure the bare tools and report it as their cost.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class DevToolsInspectorLoadTests
{
    // Few frames and a small table, because the owner games on this PC while agents work and every frame here
    // waits for the GPU; the 10,000 frames of a 10,000-row table are the benchmark's. The frames are enough
    // for more than one of the inspector's pages to be turned.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 2 * DevToolsInspectorLoad.PagesEveryFrames;
    private const int SortEveryFrames = 3;
    private const int Rows = 200;

    // The window is the scene's own 2560 by 1440: the tools lay themselves out over the whole of it, and a
    // narrower window leaves their buttons covered by the widget beside them, where no real pointer could
    // reach them either (DevToolsConsoleLoadTests runs at this width for the same reason). What keeps this
    // test in the fast tier is the frames and the rows, not the pixels.
    private const int AreaWidth = DevToolsInspectorLoad.SceneWidth;
    private const int AreaHeight = DevToolsInspectorLoad.SceneHeight;

    private DevToolsInspectorLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = DevToolsInspectorLoad.AtSize(
            Rows, AreaWidth, AreaHeight, WarmUpFrames, MeasuredFrames, SortEveryFrames);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    /// <summary>
    /// What makes this scene the one the goal asks for: a store of a million rows paged sixteen at a time,
    /// every one of the thirty-two plots drawing points the run answered, and the profiler showing a page of
    /// the two hundred systems the budget names.
    /// </summary>
    [Test]
    public void RunTick_OverARun_ShowsTheStoreTheThirtyTwoPlotsAndTheSystems()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.ToolsAreOpen, Is.True, "the tools over the table");
            Assert.That(DevToolsInspectorLoad.StoreRows, Is.EqualTo(1_000_000), "the rows of the store");
            Assert.That(DevToolsInspectorLoad.RowsAPage, Is.EqualTo(16), "the rows a page of it shows");
            Assert.That(_load.InspectorRowsShown, Is.EqualTo(16), "the rows the inspector is showing");
            Assert.That(
                _load.InspectorPageLine,
                Does.Contain("of 1000000"),
                "the page line says how many rows there are in all");
            Assert.That(_load.PlotsHoldingPoints, Is.EqualTo(32), "the plots holding points of a series");
            Assert.That(_load.PlotsDrawn, Is.EqualTo(32), "the plots the frame drew");
            Assert.That(_load.PlotPointsDrawn, Is.GreaterThan(0), "the points those lines drew");
            Assert.That(
                _load.SystemsInTheWorld,
                Is.EqualTo(ScheduleLoadModule.Systems + 2),
                "the two hundred systems, the world's own recorder and the engine's command step");
            Assert.That(
                _load.SystemsTheProfilerShows,
                Is.EqualTo(16),
                "the systems the profiler view is showing on its page");
            Assert.That(_load.TableRows, Is.EqualTo(Rows), "the rows the table's source holds");
            Assert.That(_load.ToolsGlyphsDrawn, Is.GreaterThan(0), "the characters of the tools a frame drew");
        });
    }

    /// <summary>
    /// The inspector is really paged as the frames run: a scene that asked for no page would measure a
    /// panel standing still on its first one.
    /// </summary>
    [Test]
    public void RunTick_OverARun_TurnsThePagesOfTheStoreAndHasNoneRefused()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.PagesAsked, Is.GreaterThan(1), "the pages the inspector was asked for");
            Assert.That(_load.PagesRefused, Is.Zero, "pages the tools would not turn");
            Assert.That(_load.FramesRun, Is.GreaterThan(0), "the frames the pass ran");
        });
    }

    [Test]
    public void Faults_AfterARunInsideItsLimits_FindsNothingWrong()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.That(_load.Faults(), Is.Empty);
    }

    /// <summary>
    /// The goal's second budget, reported beside the frame times: a metric series costs the same memory
    /// after a thousand ticks as after a million, which a series that kept its old points could not.
    /// </summary>
    [Test]
    public void Counts_AfterARun_ReportTheTwoReadingsOfWhatAMetricSeriesCosts()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["metricSeriesBytesOverAThousandTicks"], Is.Zero);
            Assert.That(counts["metricSeriesBytesOverAMillionTicks"], Is.Zero);
        });
    }

    [Test]
    public void Counts_AfterARun_ReportTheCountsThatMakeItThisScene()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["storeRows"], Is.EqualTo(1_000_000));
            Assert.That(counts["rowsAPage"], Is.EqualTo(16));
            Assert.That(counts["inspectorRowsShown"], Is.EqualTo(16));
            Assert.That(counts["plotsHoldingPoints"], Is.EqualTo(32));
            Assert.That(counts["plotsDrawn"], Is.EqualTo(32));
            Assert.That(counts["systemsInTheWorld"], Is.EqualTo(ScheduleLoadModule.Systems + 2));
            Assert.That(counts["systemsTheProfilerShows"], Is.EqualTo(16));
            Assert.That(counts["pagesRefused"], Is.Zero);
            Assert.That(counts["toolsAreOpen"], Is.EqualTo(1));
        });
    }

    [Test]
    public void LastFrameJson_AfterARun_ReportsWhatEachPanelShowed()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The scene's own report, so a detailed test run shows what it laid out, read and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("toolsAreOpen").GetBoolean(), Is.True);
            Assert.That(frame.GetProperty("storeRows").GetInt32(), Is.EqualTo(1_000_000));
            Assert.That(frame.GetProperty("inspectorRowsShown").GetInt32(), Is.EqualTo(16));
            Assert.That(frame.GetProperty("inspectorPage").GetString(), Does.Contain("of 1000000"));
            Assert.That(frame.GetProperty("plotsHoldingPoints").GetInt32(), Is.EqualTo(32));
            Assert.That(frame.GetProperty("plotsDrawn").GetInt32(), Is.EqualTo(32));
            Assert.That(frame.GetProperty("systemsTheProfilerShows").GetInt32(), Is.EqualTo(16));
            Assert.That(frame.GetProperty("toolsQuads").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("toolsGlyphs").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.GreaterThan(0));
        });
    }

    /// <summary>
    /// What a frame of the tools costs the heap when no page of the store is asked for or answered on it:
    /// nothing. The plots are polled and answered on these frames, the profiler rewrites the frame's passes
    /// on every one of them and all thirty-two charts are drawn, so a frame that allocated per plot, per
    /// point, per system or per pass would hitch a game whenever a developer had the tools open. What a page
    /// itself costs is the engine's own panels reading an answer, and the row reports it
    /// (progress.md, T3).
    /// </summary>
    [Test]
    public void RunTick_OnAFrameThatNeitherAsksForAPageNorIsAnsweredOne_AllocatesNothingOnTheFrameThread()
    {
        var quiet = BytesOverTheFramesThatNeitherAskNorShowAPage(out var frames);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThanOrEqualTo(8), "the frames measured");
            Assert.That(quiet, Is.Zero, "the frame thread on those frames");
        });
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DevToolsInspectorLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(DevToolsInspectorLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(InspectedWorld.SeriesCount, Is.EqualTo(32), "a series for every plot the tools hold");
        });
    }

    // The bytes the frame thread allocated over the frames of a run that neither asked the run for a page of
    // the store nor were answered one, and how many of them there were. Measured a frame at a time because
    // which frame an answer arrives on is the run's business and not the scene's.
    private long BytesOverTheFramesThatNeitherAskNorShowAPage(out int frames)
    {
        var quiet = 0L;
        frames = 0;
        for (var frame = 0; frame < 4 * DevToolsInspectorLoad.PagesEveryFrames; frame++)
        {
            var asked = _load.PagesAsked;
            var shown = _load.PagesShown;
            var before = GC.GetAllocatedBytesForCurrentThread();
            RunFrames(1);
            var cost = GC.GetAllocatedBytesForCurrentThread() - before;
            if (_load.PagesAsked != asked || _load.PagesShown != shown)
            {
                continue;
            }

            quiet += cost;
            frames++;
        }

        return quiet;
    }

    private void RunFrames(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            _load.BeforeTick();
            _load.RunTick();
        }
    }
}
