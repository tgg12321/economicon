// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The interface scenes' rows of <c>econ bench presentation</c>, each held to the budget and the window its
/// goal states. A row that asked for more than its goal allows would pass the owner's measurement while the
/// goal's own budget was broken, and nothing in the report would say so.
/// </summary>
public class InterfaceSceneBudgetTests
{
    private const double FrameAt144Fps = 6.9;
    private const double TwiceThatFrame = 13.9;

    // The times each goal's Performance section states. Where it states none, the frame every drawn scene has
    // (design section 9) or the one limit it does give, as the row's own comment says.
    [TestCase(PresentationSuite.WidgetsLoadName, 1, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.ChartLoadName, 1, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.TableLoadName, 2, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.LayoutLoadName, 0.3, TwiceThatFrame, TwiceThatFrame)]
    [TestCase(PresentationSuite.LayoutLoadFrameName, TwiceThatFrame, TwiceThatFrame, TwiceThatFrame)]
    [TestCase(PresentationSuite.TypingLoadName, FrameAt144Fps, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.BindLoadName, 0.5, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.TreeReadName, FrameAt144Fps, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.DevToolsConsoleName, FrameAt144Fps, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.DevToolsConsoleClosedName, FrameAt144Fps, FrameAt144Fps, TwiceThatFrame)]
    [TestCase(PresentationSuite.ReplayScrubName, FrameAt144Fps, FrameAt144Fps, TwiceThatFrame)]
    public void Scenario_OfAnInterfaceScene_IsHeldToItsGoalsTimesAndToNoByte(
        string name, double median, double percentile99, double maximum)
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, name);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median.TotalMilliseconds, Is.LessThanOrEqualTo(median));
            Assert.That(scenario.Budget.Percentile99.TotalMilliseconds, Is.LessThanOrEqualTo(percentile99));
            Assert.That(scenario.Budget.Maximum.TotalMilliseconds, Is.LessThanOrEqualTo(maximum));
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000));
        });
    }

    /// <summary>
    /// The switch's row: the one time its goal states is the maximum, and the rest are the frame every drawn
    /// scene has. Its loads allocate by definition, so the scene judges its frames' bytes itself.
    /// </summary>
    [Test]
    public void ThemeSwitch_IsHeldToItsGoalsMaximumAndMeasuresUntilItsSwitchesAreDrawn()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.ThemeSwitchName);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Percentile99.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Maximum.TotalMilliseconds, Is.LessThanOrEqualTo(TwiceThatFrame));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000));
            Assert.That(scenario.MoreMeasuredTicksNeeded is not null, Is.True);
            Assert.That(scenario.Faults is not null, Is.True);
        });
    }

    /// <summary>
    /// The tools' three state panels over the drawn table: the two frame times its goal states, the 10,000
    /// frames a drawn scene is measured over, and its bytes reported rather than judged, because the engine's
    /// own inspector and profiler read a state answer with a JSON document on the thread that draws and the
    /// goal's budget for this scene is its frame times (work/m5-inspector-profiler/goal.md,
    /// <c>Performance</c>).
    /// </summary>
    [Test]
    public void DevToolsInspector_IsHeldToItsGoalsTimesAndReportsItsBytes()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.DevToolsInspectorName);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Percentile99.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Maximum.TotalMilliseconds, Is.LessThanOrEqualTo(TwiceThatFrame));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));
            Assert.That(scenario.MayAllocate, Is.True);
            Assert.That(scenario.Faults is not null, Is.True);
        });
    }

    /// <summary>
    /// The report flow's row: the two frame times the goal states, the 10,000 frames a drawn scene is measured
    /// over, the window held open until both reports have ended, and its bytes reported rather than judged,
    /// because the flow's own frames open a box, type into it and click it and the report is written on
    /// threads of its own (work/report-hotkey/goal.md, <c>Performance</c>).
    /// </summary>
    [Test]
    public void MomentReport_IsHeldToItsGoalsTimesAndMeasuresUntilBothReportsHaveEnded()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.MomentReportName);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Percentile99.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Maximum.TotalMilliseconds, Is.LessThanOrEqualTo(TwiceThatFrame));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));
            Assert.That(scenario.MoreMeasuredTicksNeeded is not null, Is.True);
            Assert.That(scenario.MayAllocate, Is.True);
            Assert.That(scenario.Faults is not null, Is.True);
        });
    }

    /// <summary>
    /// Which clock the report flow's row is judged on: the engine's own CPU frame when it presents into a
    /// visible window, where the intervals between its frames' completions are the screen's refresh rate and
    /// would read the same whatever a frame cost, and those intervals when it draws hidden, where they are
    /// the frame (work/moment-report-frame/goal.md, <c>Done when</c>, the window's pace apart from the
    /// engine's own time).
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void MomentReport_DrawingIntoAVisibleWindow_IsJudgedOnTheEnginesOwnFrameAndNotTheScreensRefresh(
        bool visibleWindow)
    {
        using var presentation = new PresentationSuite { VisibleWindow = visibleWindow };

        var scenario = ScenarioNamed(presentation, PresentationSuite.MomentReportName);

        Assert.That(scenario.TimedOnTheCpuFrameLessItsWaits, Is.EqualTo(visibleWindow));
    }

    /// <summary>
    /// The two rows of mod-development mode: the 13.9 ms its goal states for a frame while a save lands, the
    /// window held open until the last save is drawn, and the one row allowed its reload's bytes while the
    /// other is held to none at all, which is that row's whole promise
    /// (work/m5-mod-dev-mode/goal.md, <c>Performance</c>).
    /// </summary>
    [TestCase(PresentationSuite.ModDevModeName, true)]
    [TestCase(PresentationSuite.ModDevModeOffName, false)]
    public void ModDevMode_IsHeldToItsGoalsFrameTimeAndToNoByteWithTheModeOff(string row, bool modeIsOn)
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, row);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Percentile99.TotalMilliseconds, Is.LessThanOrEqualTo(FrameAt144Fps));
            Assert.That(scenario.Budget.Maximum.TotalMilliseconds, Is.LessThanOrEqualTo(TwiceThatFrame));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000));
            Assert.That(scenario.MayAllocate, Is.EqualTo(modeIsOn), "the mode's own reload may allocate");
            Assert.That(scenario.MoreMeasuredTicksNeeded is not null, Is.True);
            Assert.That(scenario.Faults is not null, Is.True);
        });
    }

    /// <summary>
    /// The row with the mode off runs before the row with it on, so a reader of a pass sees what the screen
    /// costs without the mode before what it costs with it, as the development tools' two rows are ordered.
    /// </summary>
    [Test]
    public void ModDevMode_RunsTheRowWithTheModeOffBeforeTheRowWithItOn()
    {
        using var presentation = new PresentationSuite();

        var names = presentation.Scenarios().Select(scenario => scenario.Name).ToList();

        Assert.That(
            names.IndexOf(PresentationSuite.ModDevModeOffName),
            Is.LessThan(names.IndexOf(PresentationSuite.ModDevModeName)));
    }

    // goal.md of work/m5-layout-tree asks for at least 10,000 frames of the drawn table.
    [Test]
    public void TableLoad_MeasuresTheTenThousandFramesItsGoalAsksFor()
    {
        using var presentation = new PresentationSuite();

        Assert.That(
            ScenarioNamed(presentation, PresentationSuite.TableLoadName).MeasuredTicks,
            Is.GreaterThanOrEqualTo(10_000));
    }

    /// <summary>
    /// The tools over the drawn table: what opening them costs is the difference between the two rows'
    /// medians, which the goal allows 0.05 ms of, and the closed row has to have run before the open one for
    /// that difference to be read against anything (work/m5-devtools-console/goal.md, <c>Performance</c>).
    /// Both rows measure the 10,000 frames the drawn table's own goal asks of a drawn scene.
    /// </summary>
    [Test]
    public void DevToolsConsole_MayAdd50MicrosecondsOverTheSameSceneWithTheToolsClosed()
    {
        using var presentation = new PresentationSuite();

        var names = presentation.Scenarios().Select(scenario => scenario.Name).ToList();
        var open = ScenarioNamed(presentation, PresentationSuite.DevToolsConsoleName);
        var closed = ScenarioNamed(presentation, PresentationSuite.DevToolsConsoleClosedName);

        Assert.Multiple(() =>
        {
            Assert.That(
                open.AddedCostLimit?.OfScenario, Is.EqualTo(PresentationSuite.DevToolsConsoleClosedName));
            Assert.That(
                open.AddedCostLimit?.AtMostOnItsMedian,
                Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(0.05)));
            Assert.That(closed.AddedCostLimit, Is.Null);
            Assert.That(
                names.IndexOf(PresentationSuite.DevToolsConsoleClosedName),
                Is.LessThan(names.IndexOf(PresentationSuite.DevToolsConsoleName)));
            Assert.That(open.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));
            Assert.That(closed.MeasuredTicks, Is.EqualTo(open.MeasuredTicks));
        });
    }

    // The simulation's half of bind-load: what publishing adds to a tick, over the same tick unwatched, which
    // has to have run before it for the allowance to be read against anything.
    [Test]
    public void BindLoadTick_MayAddHalfAMillisecondOverTheUnwatchedTickRunBeforeIt()
    {
        using var presentation = new PresentationSuite();

        var names = presentation.Scenarios().Select(scenario => scenario.Name).ToList();
        var watched = ScenarioNamed(presentation, PresentationSuite.BindLoadTickName);

        Assert.Multiple(() =>
        {
            Assert.That(watched.AddedCostLimit?.OfScenario, Is.EqualTo(PresentationSuite.BindLoadTickNoViewName));
            Assert.That(
                watched.AddedCostLimit?.AtMostOnItsMedian,
                Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(0.5)));
            Assert.That(watched.BytesAllowedPerTick, Is.Zero);
            Assert.That(
                names.IndexOf(PresentationSuite.BindLoadTickNoViewName),
                Is.LessThan(names.IndexOf(PresentationSuite.BindLoadTickName)));
        });
    }

    /// <summary>
    /// The two tick rows at a small size, measured as the bench measures them: the watched world publishes
    /// every tick to a reader that takes each one, neither side waits, and neither row allocates.
    /// </summary>
    [TestCase(false, 0)]
    [TestCase(true, 11)]
    public void BindLoadTick_AtASmallSize_RunsEveryTickAndAllocatesNothing(bool watched, int publicationsTaken)
    {
        using var presentation = new PresentationSuite();
        var scenario = presentation.BindLoadTickScenarioOf(
            rows: 64, changedPerTick: 16, watched, warmUpTicks: 4, measuredTicks: 8);

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        Assert.Multiple(() =>
        {
            Assert.That(measurement.AllocatedBytes, Is.Zero);
            Assert.That(scenario.Faults!(), Is.Empty);
            Assert.That(
                scenario.Produced!(),
                Is.EqualTo(FormattableString.Invariant($"12 ticks, {publicationsTaken} publications taken")));
        });
    }

    // The scene itself, at the size its goal names; the other scenes hold theirs beside their own code.
    [Test]
    public void BindLoad_IsTheSizeItsGoalNames()
    {
        Assert.Multiple(() =>
        {
            Assert.That(BindLoadModule.ScenarioRows, Is.EqualTo(10_000));
            Assert.That(BindLoadModule.ScenarioChangedPerTick, Is.EqualTo(1_000));
            Assert.That(BindLoadModule.ValuesPerEntity + 1, Is.EqualTo(8));
            Assert.That(BindLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(BindLoad.SceneHeight, Is.EqualTo(1_440));
        });
    }

    private static BenchmarkScenario ScenarioNamed(PresentationSuite suite, string name) =>
        suite.Scenarios().Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}
