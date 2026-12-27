// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The interface scenes' rows of the presentation suite, run at a small size through the wiring the full-size
/// rows have and measured the way <c>econ bench</c> measures them: every frame runs, none of them allocates,
/// the scene finds nothing wrong with its own pass and its report says what it drew. The times are of a small
/// scene on a busy machine and are judged by nothing here.
/// </summary>
[NonParallelizable]
public class InterfaceSceneScenarioTests
{
    private const int Width = 640;
    private const int Height = 240;
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 24;

    // The scenes' small sizes, as each scene's own tests have them (WidgetsLoadTests and the rest).
    private const int Widgets = 100;

    // How many asks apart the tree-read scene's inputs are here, and the answered frames the test runs after
    // the measured window: one for whatever ask the window left in flight and a full round of asks and one
    // after it, each frame waiting for its own answer. The pass then holds a read of the whole tree and an
    // input however this PC scheduled the agent's thread during the window itself (TreeReadFrames).
    private const int TreeReadInputEveryAsks = 7;
    private const int AnsweredFramesAfterTheTreeReadRun = TreeReadInputEveryAsks + 2;

    [Test]
    public void WidgetsLoad_AtASmallSize_MeasuresEveryFrame()
    {
        using var suite = new PresentationSuite();

        var frame = MeasuredReportOf(suite.WidgetsLoadScenarioOf(
            () => WidgetsLoad.AtSize(Widgets, Width, Height, tooltipEveryFrames: 4), WarmUpFrames, MeasuredFrames));

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("frame").GetInt32(), Is.EqualTo(WarmUpFrames + MeasuredFrames - 1));
            Assert.That(frame.GetProperty("tooltipsOpened").GetInt32(), Is.EqualTo((WarmUpFrames + MeasuredFrames) / 4));
        });
    }

    [Test]
    public void TypingLoad_AtASmallSize_AnswersACharacterAndAFocusMoveInEveryFrame()
    {
        using var suite = new PresentationSuite();

        var frame = MeasuredReportOf(suite.TypingLoadScenarioOf(
            () => TypingLoad.AtSize(Widgets, Width, Height), WarmUpFrames, MeasuredFrames));

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("charactersTyped").GetInt32(), Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(frame.GetProperty("focusMoves").GetInt32(), Is.EqualTo(WarmUpFrames + MeasuredFrames));
        });
    }

    [Test]
    public void ChartLoad_AtASmallSize_TakesNewValuesInEveryFrame()
    {
        using var suite = new PresentationSuite();

        var frame = MeasuredReportOf(suite.ChartLoadScenarioOf(
            () => ChartLoad.AtSize(pointsPerSeries: 2_000, Width, Height), WarmUpFrames, MeasuredFrames));

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("frame").GetInt32(), Is.EqualTo(WarmUpFrames + MeasuredFrames - 1));
            Assert.That(
                frame.GetProperty("framesOfNewValues").GetInt32(),
                Is.EqualTo(WarmUpFrames + MeasuredFrames),
                "the frames whose appended values and bars were not the frame before's");
        });
    }

    [Test]
    public void TableLoad_AtASmallSize_ReadsCellsAgainInEveryFrameAndCountsTheRowsItLaidOut()
    {
        using var suite = new PresentationSuite();
        var scenario = suite.TableLoadScenarioOf(
            () => DrawnTableLoad.AtSize(rows: 200, Width, Height, WarmUpFrames, MeasuredFrames, sortEveryFrames: 7),
            WarmUpFrames,
            MeasuredFrames);

        var frame = MeasuredReportOf(scenario);

        var counts = scenario.Counts!();
        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("sortsRun").GetInt32(), Is.EqualTo(4));
            Assert.That(
                frame.GetProperty("glyphRunsRebuilt").GetInt32(),
                Is.Positive,
                "the cells the last frame read again, which was no sorting frame");
            Assert.That(counts["framesRun"], Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(counts["rowsLaidOut"], Is.InRange(1, counts["visibleRows"] + 2));
            Assert.That(
                counts["cellTextsRebuilt"],
                Is.GreaterThanOrEqualTo(TableLoad.Columns * (WarmUpFrames + MeasuredFrames)),
                "a row's cells a frame, since the view scrolls a row and rows' values move before every one");
        });
    }

    /// <summary>
    /// Two switches there and back between two font files while the table runs: each is loaded off the frame
    /// thread, warms its look's glyphs and reaches the screen with its text laid out in the font it is drawn
    /// in, and the frames between them allocate nothing (goal.md of
    /// work/m5-themes-text, <c>Performance</c>). The scene faults on any of those, and the counts say that
    /// the switches and the table's own work were in the frames.
    /// </summary>
    [Test]
    public void ThemeSwitch_AtASmallSize_DrawsEverySwitchWhileTheTableRuns()
    {
        using var suite = new PresentationSuite();
        var scenario = suite.ThemeSwitchScenarioOf(
            () => ThemeSwitchLoad.AtSize(
                new TableLoadSize(Rows: 200, Width, Height),
                WarmUpFrames,
                MeasuredFrames,
                sortEveryFrames: 7,
                switchEveryFrames: MeasuredFrames / 2),
            WarmUpFrames,
            MeasuredFrames);

        var frame = MeasuredReportOf(scenario);

        var counts = scenario.Counts!();
        TestContext.Out.WriteLine(string.Join(", ", counts));
        Assert.Multiple(() =>
        {
            Assert.That(counts["switchesDrawn"], Is.EqualTo(2));
            Assert.That(counts["mostGlyphsWarmed"], Is.GreaterThan(62), "the letters and digits, and more");
            Assert.That(counts["framesInAnotherFace"], Is.Zero);
            Assert.That(counts["linesFilled"], Is.EqualTo(counts["framesRun"]));
            Assert.That(
                frame.GetProperty("glyphRunsRebuilt").GetInt32(),
                Is.Positive,
                "the cells the last frame read again, which a table standing still reads none of");
            Assert.That(frame.GetProperty("theme").GetString(), Is.EqualTo("economicon.switch-load:first"));
            Assert.That(frame.GetProperty("language").GetString(), Is.EqualTo("en"));
        });
    }

    /// <summary>
    /// Every measured frame of <c>tree-read</c> serves an agent asking for the whole widget tree, and every
    /// so many asks an input by widget ID instead: the answers hold the screen's widgets, each input reaches
    /// its widget at the frame after it was asked, and the scene faults on either
    /// (goal.md of work/m5-ui-control, <c>Performance</c>).
    /// </summary>
    [Test]
    public void TreeRead_AtASmallSize_AnswersTheWholeTreeFrameAfterFrame()
    {
        using var suite = new PresentationSuite();
        TreeReadLoad? load = null;
        var scenario = suite.TreeReadScenarioOf(
            time => load = TreeReadLoad.AtSize(
                time, Widgets, Width, Height, TreeReadLoad.ReadEveryFrame, TreeReadInputEveryAsks),
            WarmUpFrames,
            MeasuredFrames);

        var frame = MeasuredReportOf(
            scenario,
            onceTheFramesAreRun: () =>
                TreeReadFrames.RunAnsweredFrames(load!, AnsweredFramesAfterTheTreeReadRun),

            // The time an answer took is left out of what is judged here: that span is as much the agent's
            // thread being scheduled as it is the screen being copied, so the measured row judges it on a
            // quiet PC and a fast test does not (TreeReadAnswerLimitTests).
            faults: () => load!.Faults()
                .Where(fault => !fault.StartsWith("an answer took", StringComparison.Ordinal))
                .ToList());

        var counts = scenario.Counts!();
        TestContext.Out.WriteLine(string.Join(", ", counts));
        Assert.Multiple(() =>
        {
            Assert.That(
                counts["framesRun"],
                Is.EqualTo(WarmUpFrames + MeasuredFrames + AnsweredFramesAfterTheTreeReadRun));
            Assert.That(counts["answersWritten"], Is.GreaterThan(0), "the whole-tree answers the pass wrote");
            Assert.That(counts["inputsApplied"], Is.GreaterThan(0), "the inputs the pass applied at a frame");
            Assert.That(counts["framesAnInputWaitedAtMost"], Is.LessThanOrEqualTo(1));
            Assert.That(frame.GetProperty("widgets").GetInt32(), Is.EqualTo(Widgets));
            Assert.That(frame.GetProperty("mostWidgetsInAnAnswer").GetInt32(), Is.EqualTo(Widgets));
        });
    }

    /// <summary>
    /// The suite's own release of a tree-read pass: the scene after it in the same process is measurable. The
    /// pass runs with an agent of its own on a thread of its own, and a release that waited out its patience
    /// for an answer that agent was never going to write would throw with SDL still held, taking the other six
    /// scenes of <c>econ bench presentation</c> down with it (TreeReadLoadReleaseTests).
    /// </summary>
    [Test]
    public void TreeRead_FollowedByAnotherInterfaceScene_LeavesTheSceneAfterItMeasurable()
    {
        using var suite = new PresentationSuite();
        _ = ScenarioMeasurement.Of(
            suite.TreeReadScenarioOf(
                time => TreeReadLoad.AtSize(
                    time, Widgets, Width, Height, TreeReadLoad.ReadEveryFrame, inputEveryAsks: 7),
                WarmUpFrames,
                MeasuredFrames),
            TimeProvider.System);

        var frame = MeasuredReportOf(suite.WidgetsLoadScenarioOf(
            () => WidgetsLoad.AtSize(Widgets, Width, Height, tooltipEveryFrames: 4), WarmUpFrames, MeasuredFrames));

        Assert.That(
            frame.GetProperty("frame").GetInt32(),
            Is.EqualTo(WarmUpFrames + MeasuredFrames - 1),
            "the frames the scene after it measured");
    }

    // The layout row times the layout and draw list on the host clock and the frame row the drawn frame on its
    // completions: the same scene on the wrong clock would hold a budget about another number.
    [TestCase(true, ScenarioMeasurement.TheHostClock)]
    [TestCase(false, ScenarioMeasurement.FrameCompletionIntervals)]
    public void LayoutLoad_AtASmallSize_TimesEachRowOnTheClockItsBudgetIsAbout(bool layoutAlone, string clock)
    {
        using var suite = new PresentationSuite();
        static LayoutLoad Scene() => LayoutLoad.AtSize(widgets: 200, Width, Height, scaleEveryFrames: 6);
        var scenario = layoutAlone
            ? suite.LayoutLoadScenarioOf(Scene, WarmUpFrames, MeasuredFrames)
            : suite.LayoutLoadFrameScenarioOf(Scene, WarmUpFrames, MeasuredFrames);

        var frame = MeasuredReportOf(scenario, clock);

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("scaleChangesRun").GetInt32(), Is.EqualTo(4));
            Assert.That(frame.GetProperty("glyphsDrawn").GetInt32(), Is.Positive);
        });
    }

    /// <summary>
    /// Every measured frame of <c>bind-load</c> takes a publication, and the rows laid out again are the rows
    /// of the window those publications changed (goal.md of work/m5-data-binding, <c>Performance</c>): the
    /// scene faults on either, so a pass that measured frames with nothing to bind cannot read as a fast one.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void BindLoad_InASmallWindow_TakesAPublicationInEveryFrame()
    {
        using var suite = new PresentationSuite();

        var report = MeasuredReportOf(
            suite.BindLoadScenarioOf(
                () => new BindLoad(rows: 1_000, changedPerTick: 100, BindLoad.SceneRate, Width, Height),
                WarmUpFrames,
                MeasuredFrames),
            ScenarioMeasurement.TheHostClock);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("frames").GetInt32(), Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(
                report.GetProperty("changedRowsShown").GetInt32(),
                Is.GreaterThanOrEqualTo(WarmUpFrames + MeasuredFrames - 1));
            Assert.That(report.GetProperty("publicationWaits").GetInt32(), Is.Zero);
        });
    }

    // The row measured and then read. onceTheFramesAreRun runs on the pass once its measured window is over
    // and before it is read, for a scene whose own counts arrive on a thread of its own (TreeReadFrames);
    // faults is what is judged of the pass, where a fast test leaves something to the row. Neither given,
    // the pass is read where it stopped and judged by the row's own faults.
    private static JsonElement MeasuredReportOf(
        BenchmarkScenario scenario,
        string clock = ScenarioMeasurement.FrameCompletionIntervals,
        Action? onceTheFramesAreRun = null,
        Func<IReadOnlyList<string>>? faults = null)
    {
        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);
        onceTheFramesAreRun?.Invoke();
        var report = scenario.LastTickJson!();
        TestContext.Out.WriteLine(report);

        Assert.Multiple(() =>
        {
            Assert.That(measurement.AllocatedBytes, scenario.MayAllocate ? Is.Not.Negative : Is.Zero);
            Assert.That(measurement.MedianNanoseconds, Is.Positive);
            Assert.That(measurement.TimingMetric, Is.EqualTo(clock));
            Assert.That((faults ?? scenario.Faults)?.Invoke() ?? [], Is.Empty);
            Assert.That(scenario.MeasuredUnder!(), Does.Contain($"{Width}x{Height}"));
        });

        using var json = JsonDocument.Parse(report);
        return json.RootElement.Clone();
    }
}
