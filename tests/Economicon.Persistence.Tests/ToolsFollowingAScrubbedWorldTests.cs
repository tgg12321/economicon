// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The tools over a recording being scrubbed, following every jump: after one the inspector, the plots and
/// the profiler show the world the playback now holds at the tick it stands at, and nothing they showed of
/// the world before it is left standing as though it were of after it
/// (work/m5-replay-scrubber/plan.json, T5, and goal.md, <i>Done when</i>: the tools show the replayed world).
/// </summary>
/// <remarks>
/// Every step is a request by widget ID over the control API, with no window and no graphics card, over the
/// same host and panel the rest of the scrubber's tests drive (<see cref="ScrubberInTheTools"/>). A host's
/// own tick is the one it runs next, so the boundary a state query is answered at is the playback's tick plus
/// one, exactly as <see cref="ReplayScrubUnderAHostTests"/> pins it.
/// </remarks>
[TestFixture]
[NonParallelizable]
internal sealed class ToolsFollowingAScrubbedWorldTests
{
    private const int Ticks = 8;

    private const long TheLastTick = Ticks - 1;

    private const long AnEarlyTick = 1;

    /// <summary>The name the test's own program keeps its recording under.</summary>
    private const string TheRecording = "trade";

    /// <summary>What a panel's state line says before the run has been asked anything, as the tools write it.</summary>
    private const string NothingAskedYet = "Nothing asked yet.";

    private const long TheModsLastTick = StockroomRuns.Ticks - 1;

    private const long TheModsCheckpoint = StockroomRuns.CheckpointInterval;

    private const long TheModsFirstTick = 0;

    /// <summary>
    /// What the mod's four shelves hold once its scenario has run out, as the inspector writes a store's
    /// page: four deliveries, each putting one crate more on a shelf than on the one before it. The mod's own
    /// scenario claims the first shelf holds four there
    /// (<c>testmods/TestMod/scenarios/stockroom.json</c>).
    /// </summary>
    private const string TheShelvesAfterFourDeliveries = "long\n0 4\n1 8\n2 12\n3 16";

    /// <summary>
    /// And what they hold at the tick its own scenario claims the fourth shelf holds eight at, which is two
    /// deliveries in.
    /// </summary>
    private const string TheShelvesAfterTwoDeliveries = "long\n0 2\n1 4\n2 6\n3 8";

    /// <summary>The store a developer has open while the playback is taken somewhere else.</summary>
    private static readonly string TheLedger = TradeModule.LedgerId.ToString();

    /// <summary>The store the stand-in mod publishes, which is of the mod's own pack and not the engine's.</summary>
    private static readonly string TheModsStore = TestMod.StockroomModule.Stock.ToString();

    [Test]
    public void TheInspector_AfterAJumpBackwardWithAStoresRowsOpen_ShowsThoseRowsInTheWorldThePlaybackNowHolds()
    {
        using var tools = TheToolsOver(RecordedRuns.ReplayOf(Ticks));
        OpenedTheRecording(tools);
        TookTheScrubberTo(tools, TheLastTick);
        tools.Inspect(TheLedger);
        var showedTheLastTick = tools.Shown(ScrubberInTheTools.InspectorState);
        var rowsAtTheLastTick = tools.Shown(ScrubberInTheTools.InspectorRows);

        TookTheScrubberTo(tools, AnEarlyTick);
        tools.FramesUntilTheInspectorShowsAnotherWorld(showedTheLastTick);

        TestContext.Out.WriteLine($"at tick {TheLastTick}: {showedTheLastTick}\n{rowsAtTheLastTick}");
        TestContext.Out.WriteLine(
            $"after the jump back: {tools.Shown(ScrubberInTheTools.InspectorState)}"
            + $"\n{tools.Shown(ScrubberInTheTools.InspectorRows)}");
        Assert.Multiple(() =>
        {
            Assert.That(
                showedTheLastTick,
                Is.EqualTo($"{ScrubberInTheTools.ShowingTheWorld}{TheLastTick + 1}"),
                "the page read before the jump was of the tick the playback stood at");
            Assert.That(
                rowsAtTheLastTick,
                Does.Contain(ThePostingOf(TheLastTick)),
                "and held what the recording's commands had posted by then");
            Assert.That(
                tools.Shown(ScrubberInTheTools.InspectorState),
                Is.EqualTo($"{ScrubberInTheTools.ShowingTheWorld}{AnEarlyTick + 1}"),
                "after the jump the inspector shows the tick the playback now stands at");
            Assert.That(
                tools.Shown(ScrubberInTheTools.InspectorRows),
                Does.Contain(ThePostingOf(AnEarlyTick)).And.Not.Contain(ThePostingOf(TheLastTick)),
                "and the rows of that world, with nothing of the one it left");
        });
    }

    [Test]
    public void TheInspector_AfterAJumpInAModsOwnRecording_ShowsTheStoreTheModPublishesAtThatTick()
    {
        using var tools = TheToolsOverTheModsScenario();
        OpenedTheRecording(tools);
        TookTheScrubberTo(tools, TheModsLastTick);
        tools.Inspect(TheModsStore);
        var showedTheLastTick = tools.Shown(ScrubberInTheTools.InspectorState);
        var shelvesAtTheLastTick = tools.Shown(ScrubberInTheTools.InspectorRows);

        TookTheScrubberTo(tools, TheModsCheckpoint);
        tools.FramesUntilTheInspectorShowsAnotherWorld(showedTheLastTick);

        TestContext.Out.WriteLine($"at tick {TheModsLastTick}:\n{shelvesAtTheLastTick}");
        TestContext.Out.WriteLine(
            $"after the jump back to tick {TheModsCheckpoint}:"
            + $"\n{tools.Shown(ScrubberInTheTools.InspectorRows)}");
        Assert.Multiple(() =>
        {
            Assert.That(
                shelvesAtTheLastTick,
                Is.EqualTo(TheShelvesAfterFourDeliveries),
                "the mod's own store, as its scenario says the run leaves it");
            Assert.That(
                tools.Shown(ScrubberInTheTools.InspectorRows),
                Is.EqualTo(TheShelvesAfterTwoDeliveries),
                "and as the mod's own scenario says the run holds it at the tick jumped back to");
            Assert.That(
                tools.Shown(ScrubberInTheTools.InspectorState),
                Is.EqualTo($"{ScrubberInTheTools.ShowingTheWorld}{TheModsCheckpoint + 1}"),
                "at the tick the playback now stands at");
        });
    }

    [Test]
    public void ThePlots_AfterAJumpBackward_DrawTheSeriesOfTheWorldThePlaybackNowHoldsAndNothingOfTheOneBefore()
    {
        using var tools = TheToolsOverTheModsScenario();
        OpenedTheRecording(tools);
        TookTheScrubberTo(tools, TheModsLastTick);
        tools.Type(ScrubberInTheTools.PlotSeries, TestMod.StockroomModule.CratesDelivered);
        tools.Click(ScrubberInTheTools.AddThePlot);
        tools.FramesUntil(
            () => Array.Exists(tools.TicksOfPlot(1), tick => tick >= TheModsLastTick),
            "the plot drew the series up to the tick the playback stands at");

        TookTheScrubberTo(tools, TheModsFirstTick);
        tools.FramesUntil(
            () => tools.TicksOfPlot(1).Length > 0,
            "the plot drew the series of the world the playback now holds");

        var ticks = tools.TicksOfPlot(1);
        TestContext.Out.WriteLine($"after the jump back: {string.Join(", ", ticks)}");
        Assert.That(
            ticks,
            Has.All.LessThanOrEqualTo(TheModsFirstTick),
            "no point of the plot is at a tick the playback has not played in the world it now holds");
    }

    [Test]
    public void TheProfiler_AfterAJump_ShowsTheSystemsOfTheWorldThePlaybackNowHolds()
    {
        using var tools = TheToolsOverTheModsScenario();
        OpenedTheRecording(tools);
        TookTheScrubberTo(tools, TheModsLastTick);
        tools.Click(ScrubberInTheTools.ProfileTheSystems);
        tools.FramesUntilTheProfilerShowsAnotherWorld(NothingAskedYet);
        var showedTheLastTick = tools.Shown(ScrubberInTheTools.ProfilerState);

        TookTheScrubberTo(tools, TheModsCheckpoint);
        tools.FramesUntilTheProfilerShowsAnotherWorld(showedTheLastTick);

        TestContext.Out.WriteLine(
            $"{tools.Shown(ScrubberInTheTools.ProfilerState)}\n{tools.Shown(ScrubberInTheTools.ProfilerSystems)}");
        Assert.Multiple(() =>
        {
            Assert.That(
                showedTheLastTick,
                Does.StartWith($"{ScrubberInTheTools.SystemsOfTheWorld}{TheModsLastTick + 1},"),
                "the systems read before the jump were of the tick the playback stood at");
            Assert.That(
                tools.Shown(ScrubberInTheTools.ProfilerState),
                Does.StartWith($"{ScrubberInTheTools.SystemsOfTheWorld}{TheModsCheckpoint + 1},"),
                "and after it they are of the tick the playback now stands at");
            Assert.That(
                tools.Shown(ScrubberInTheTools.ProfilerSystems),
                Does.Contain(TestMod.StockroomModule.Named)
                    .And.Contain(TestMod.StockroomModule.System.ToString()),
                "with the system the mod's own module brought to that world");
        });
    }

    // The tools over a recording of the mod's own scenario, which its own module plays back.
    private static ScrubberInTheTools TheToolsOverTheModsScenario() =>
        ScrubberInTheTools.Open(
            StockroomRuns.TheMod,
            new Dictionary<string, Replay>(StringComparer.Ordinal)
            {
                [TheRecording] = StockroomRuns.ReplayOfTheScenario(),
            });

    // The row the recording's own commands post into, as the inspector writes a store's page: the row number,
    // then what the ledger holds there once the playback has played up to that tick. Each tick's command
    // posts one more than the tick's own number and the action adds it to what the row holds, so the row
    // holds every amount up to that tick added together.
    private static string ThePostingOf(long tick) =>
        $"\n{TradeModule.Column} {(tick + 1) * (tick + 2) / 2} ";

    // The tools over a host playing nothing yet, with that recording for the panel to open by name.
    private static ScrubberInTheTools TheToolsOver(Replay recording) =>
        ScrubberInTheTools.Open(
            RecordedRuns.TheTradeModule,
            new Dictionary<string, Replay>(StringComparer.Ordinal) { [TheRecording] = recording });

    // Holds the run, names the recording in the panel's field and opens it, then draws frames until the
    // playback has carried that order: a held playback plays no tick of its own while a test reads it.
    private static void OpenedTheRecording(ScrubberInTheTools tools)
    {
        tools.Hold();
        tools.Type(ScrubberInTheTools.Name, TheRecording);
        tools.Click(ScrubberInTheTools.OpenIt);
        tools.FramesUntilThePlaybackStands();
        tools.Frame();
    }

    // Takes the scrubber to a tick and draws frames until the playback stands there, which is the jump
    // landing rather than the click being answered: the click never waits for it.
    private static void TookTheScrubberTo(ScrubberInTheTools tools, long tick)
    {
        tools.Type(ScrubberInTheTools.TickField, tick.ToString(null as IFormatProvider));
        tools.Click(ScrubberInTheTools.GoToTheTick);
        tools.FramesUntilThePlaybackStands();
        tools.Frame();
    }
}
