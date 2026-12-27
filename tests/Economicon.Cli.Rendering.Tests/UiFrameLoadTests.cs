// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>ui-frame-load</c> scene in the shape the epic gives it: the sample screen at 2560x1440 with its ten
/// thousand rows bound to the publication its own simulation makes, the view scrolling a row every frame and
/// sorted again once a second, the chart taking a point per publication, tabs on screen, the note about the
/// chart open and no developer tool anywhere (work/m5-game-ui-tools/goal.md, <c>ui-frame-load</c>). A
/// functional window of frames, not a measured one: the frame times and the baselines are the owner's run.
/// </summary>
/// <remarks>
/// One scene for the fixture, because it opens a GPU device and SDL allows one in a process at a time, and
/// because the content load, the ten thousand rows and the glyph atlas are setup each test would pay again.
/// Each test draws frames of its own, so none of them depends on another having run.
/// </remarks>
[NonParallelizable]
public class UiFrameLoadTests
{
    // Frames before a count starts: the buffers on the frame path have all grown by the first few, and the
    // setup frames have already filled the atlas and sorted by every column.
    private const int WarmUpFrames = 8;

    // Long enough that a sorting frame falls inside the window at the scene's own once-a-second rate, so the
    // zero below is a zero over a frame that sorted ten thousand rows as well as over the frames that did not.
    private const int MeasuredFrames = 200;

    private UiFrameLoad _scene = null!;

    [OneTimeSetUp]
    public void OpenTheScreen()
    {
        _scene = UiFrameLoad.Full();
        _scene.Start();
    }

    [OneTimeTearDown]
    public void CloseTheScreen() => _scene.Dispose();

    /// <summary>
    /// The whole frame path at once, because that is what a run does every frame: the wheel, a header press
    /// on a sorting frame, the publications its simulation made taken into the view model, the screen laid
    /// out and written to a draw list, the list drawn, and the glyph thread woken for what the frame could
    /// not draw. Nothing on that path may allocate, because a collection is a hitch.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Frame_WhileTheScreenScrollsSortsAndTakesPublications_AllocatesNothingOnTheFrameThread()
    {
        var bound = _scene.FramesWithNewRows;
        var sorts = _scene.Counts()["sortsRun"];

        var bytes = Testing.Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _scene.Frame());

        // The bytes the loading threads allocated are reported beside it and judged by no rule: rasterizing
        // a glyph and carrying a page to the GPU allocate by definition, and a frame only wakes that thread.
        TestContext.Out.WriteLine(
            $"The loading threads allocated {_scene.BytesTheLoadingThreadsAllocated} bytes.");
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(
                _scene.FramesWithNewRows,
                Is.GreaterThan(bound),
                "no measured frame took a publication, so the zero is a zero over a frame that bound nothing");
            Assert.That(
                _scene.Counts()["sortsRun"],
                Is.GreaterThan(sorts),
                "no measured frame sorted the table, so the zero is not a zero over a sorting frame");
            Assert.That(_scene.Faults(), Is.Empty);
        });
    }

    /// <summary>
    /// And the frames worked on the rows the table's box shows and no more, so a zero over them is a zero
    /// over the work a real frame does; the widgets, glyph runs and view-model changes a frame did are
    /// reported beside it.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Counts_OverAFunctionalWindowOfTheScene_LayOutNoMoreRowsThanTheTablesBoxShowsPlusTwo()
    {
        for (var frame = 0; frame < WarmUpFrames + MeasuredFrames; frame++)
        {
            _scene.Frame();
        }

        var counts = _scene.Counts();
        TestContext.Out.WriteLine(string.Join(", ", counts.Select(count => $"{count.Key}={count.Value}")));
        Assert.Multiple(() =>
        {
            Assert.That(counts["tableRows"], Is.EqualTo(10_000));
            Assert.That(counts["visibleRows"], Is.Positive);
            Assert.That(counts["rowsLaidOut"], Is.Positive, "the frames laid rows out");
            Assert.That(counts["rowsLaidOut"], Is.LessThanOrEqualTo(_scene.MostRowsAFrameMayLayOut));
            Assert.That(counts["widgetsLaidOutAgain"], Is.Positive);
            Assert.That(counts["glyphRunsRebuilt"], Is.Positive);
            Assert.That(counts["viewModelChangesApplied"], Is.Positive);
            Assert.That(counts["sortsRun"], Is.Positive, "no frame sorted the table again");
            Assert.That(counts["publicationsShown"], Is.Positive);
        });
    }

    /// <summary>
    /// The view really scrolls, frame after frame: every frame of the pass past its first moved the table's
    /// view. It is the one element of the scene's shape nothing else here would miss - a table that stopped
    /// scrolling lays out the same rows again and draws a lighter frame than the epic measures, while every
    /// other count and fault of the pass stays as it was (progress.md, adversary round 1).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Counts_OverAFunctionalWindowOfTheScene_SayEveryFramePastTheFirstScrolledTheView()
    {
        for (var frame = 0; frame < WarmUpFrames + MeasuredFrames; frame++)
        {
            _scene.Frame();
        }

        var counts = _scene.Counts();
        TestContext.Out.WriteLine(
            $"{counts["framesThatScrolled"]} of {counts["framesRun"]} frames scrolled the view.");
        Assert.Multiple(() =>
        {
            Assert.That(counts["framesThatScrolled"], Is.EqualTo(counts["framesRun"] - 1));
            Assert.That(_scene.Faults(), Is.Empty);
        });
    }

    /// <summary>
    /// What a run can be read from without a window: the publication each view took, the table's rows and
    /// the ones its box shows, the chart's points, the tabs and the note on screen, and that the developer
    /// tools were closed.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Report_AfterFramesOfTheScene_SaysWhatTheScreenShowedWithoutAWindow()
    {
        for (var warmUp = 0; warmUp < WarmUpFrames; warmUp++)
        {
            _scene.Frame();
        }

        var reported = _scene.Report();
        TestContext.Out.WriteLine(reported);
        using var json = JsonDocument.Parse(reported);
        var report = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("screen").GetString(), Is.EqualTo("samplescreen:main"));
            Assert.That(report.GetProperty("publicationTick").GetInt64(), Is.GreaterThanOrEqualTo(0));
            Assert.That(report.GetProperty("chartTick").GetInt64(), Is.GreaterThanOrEqualTo(0));
            Assert.That(report.GetProperty("linesTick").GetInt64(), Is.GreaterThanOrEqualTo(0));
            Assert.That(report.GetProperty("tableRows").GetInt32(), Is.EqualTo(10_000));
            Assert.That(report.GetProperty("visibleRows").GetInt32(), Is.Positive);
            Assert.That(report.GetProperty("chartPoints").GetInt64(), Is.Positive);
            Assert.That(report.GetProperty("chartSeries").GetInt32(), Is.EqualTo(2));
            Assert.That(report.GetProperty("tabs").GetInt32(), Is.EqualTo(2));
            Assert.That(report.GetProperty("noteOpen").GetBoolean(), Is.True);
            Assert.That(report.GetProperty("developerToolsOpen").GetBoolean(), Is.False);
            Assert.That(report.GetProperty("widthInPixels").GetInt32(), Is.EqualTo(UiFrameLoad.SceneWidth));
            Assert.That(report.GetProperty("heightInPixels").GetInt32(), Is.EqualTo(UiFrameLoad.SceneHeight));
            Assert.That(report.GetProperty("glyphsDrawn").GetInt32(), Is.Positive);
        });

        // The host's own frame report carries the binding numbers of the last frame alone, which is the path
        // a game and an agent read them through (goal.md, Visibility).
        var frame = report.GetProperty("frame");
        Assert.That(frame.GetProperty("rowsCompared").GetInt32(), Is.GreaterThanOrEqualTo(0));
    }
}
