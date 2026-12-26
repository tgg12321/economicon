// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the inspector, the plots and the profiler do on the frame the playback they are open over is
/// replayed to another tick: each drops what it shows of the world before it and asks the run for that page
/// again, so no frame shows a page, a history or a systems listing of the world the playback left as though
/// it were of the one that followed (work/m5-replay-scrubber/plan.json, T5).
/// </summary>
/// <remarks>
/// The playback is the stand-in a test moves itself (<see cref="ScrubbingStandIn"/>), and the world behind
/// the tools is a real one answering real state queries: what a jump changes for the tools is that whatever
/// they hold is of a tick the playback has left, and the stand-in says that without a recording to play.
/// That the engine's own playback moves this way under them is proved over real recordings
/// (<c>tests/Economicon.Persistence.Tests/ToolsFollowingAScrubbedWorldTests.cs</c>).
/// </remarks>
[NonParallelizable]
public class ToolsFollowingAPlaybackTests
{
    private const string InspectorState = "economicon.devtools:inspector-state";
    private const string InspectorStores = "economicon.devtools:inspector-stores";
    private const string InspectorRows = "economicon.devtools:inspector-rows";
    private const string InspectorEntity = "economicon.devtools:inspector-entity";
    private const string WhatItHolds = "economicon.devtools:inspector-what-it-holds";
    private const string ProfilerState = "economicon.devtools:profiler-state";
    private const string ProfilerSystems = "economicon.devtools:profiler-systems";
    private const string ProfileTheSystems = "economicon.devtools:profiler-systems-button";
    private const string TheQueryTyped = "economicon.devtools:inspector-open";
    private const string AddThePlot = "economicon.devtools:plot-add";

    /// <summary>Ticks enough that the plot has points of its own to lose.</summary>
    private const int TicksEnoughForPoints = 4;

    private const string NothingShown = "Nothing shown yet.";
    private const string NothingAskedYet = "Nothing asked yet.";

    // What each panel says between the playback moving and the run answering its page again, as the tools
    // write it: a listing of a world the playback has left is not claimed to be of the one that followed.
    private const string TheInspectorFollows = "The playback moved; asking that page of the world it now holds.";

    private const string TheProfilerFollows =
        "The playback moved; asking the systems of the world it now holds.";

    [Test]
    public void TheInspector_OnTheFrameThePlaybackMoved_DropsEveryListingOfTheWorldItLeftAndSaysSo()
    {
        using var game = WorldUnderTheTools.StartedScrubbing();
        game.ClickAndWaitForTheAnswer(WhatItHolds);
        var storesShown = game.WhatItShows(InspectorStores);
        game.TypeTheQuery(WorldUnderTheTools.TheEntity);
        game.ClickAndWaitForTheAnswer(TheQueryTyped);

        ThePlaybackJumped(game, to: 40);

        Assert.Multiple(() =>
        {
            Assert.That(storesShown, Does.Contain(WorldUnderTheTools.Ledger), "the world's stores were on show");
            Assert.That(
                game.WhatItShows(InspectorState),
                Is.EqualTo(TheInspectorFollows),
                "the tick line of what it held is gone the frame the playback moved");
            Assert.That(game.WhatItShows(InspectorStores), Is.EqualTo(NothingShown), "the stores listing with it");
            Assert.That(
                game.WhatItShows(InspectorEntity),
                Is.EqualTo(NothingShown),
                "and the entity read before the jump, which was of that same world");
        });
    }

    [Test]
    public void TheInspector_AfterThePlaybackMoved_AsksTheRunForThePageItWasShowingAgain()
    {
        using var game = WorldUnderTheTools.StartedScrubbing();
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(TheQueryTyped);
        var showedBefore = game.WhatItShows(InspectorState);
        var answeredBefore = game.AnswersTheRunHasWritten;

        ThePlaybackJumped(game, to: 40);
        game.FramesUntilTheRunHasAnswered();
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(showedBefore, Does.StartWith("Showing the world at tick "), "a page was on show");
            Assert.That(
                game.AnswersTheRunHasWritten,
                Is.GreaterThan(answeredBefore),
                "the run was asked for that page again, with nobody clicking anything");
            Assert.That(
                game.WhatItShows(InspectorRows),
                Is.Not.EqualTo(NothingShown),
                "the page the inspector was showing is asked for again and shown of the world it now holds");
            Assert.That(
                game.WhatItShows(InspectorState),
                Does.StartWith("Showing the world at tick "),
                "with the tick that answer came from");
        });
    }

    [Test]
    public void TheInspector_WithAClickWaitingItsTurnWhenThePlaybackMoved_AsksWhatWasClickedAndNotThePageItHeld()
    {
        using var game = WorldUnderTheTools.StartedScrubbing(plotting: true);
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(AddThePlot);
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        _ = game.ClickAndWaitForWhatItShowsMoves(TheQueryTyped, InspectorRows);
        game.HoldTheRunWithAQueryInFlight();
        game.TypeTheQuery(WorldUnderTheTools.TheEntity);
        game.Click(TheQueryTyped);

        ThePlaybackJumped(game, to: 40);
        game.LetTheRunAnswer();
        _ = game.FramesUntilWhatItShowsMoves(InspectorEntity, NothingShown);

        Assert.That(
            game.WhatItShows(InspectorEntity),
            Does.Contain(WorldUnderTheTools.WhatTheEntityHolds.ToString(null as IFormatProvider)),
            "the click waiting its turn is the one asked, and not the page the jump dropped");
    }

    [Test]
    public void TheInspector_WithNothingAskedOfTheRunWhenThePlaybackMoved_SaysWhatItSaidBefore()
    {
        using var game = WorldUnderTheTools.StartedScrubbing();

        ThePlaybackJumped(game, to: 40);

        Assert.That(
            game.WhatItShows(InspectorState),
            Is.EqualTo(NothingAskedYet),
            "an inspector with no page on show has none of the world the playback left");
    }

    [Test]
    public void ThePlots_AfterThePlaybackMoved_DrawTheirSeriesFromTheWorldItNowHoldsAndHoldNoPointOfTheOneBefore()
    {
        using var game = WorldUnderTheTools.StartedScrubbing(plotting: true);
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(AddThePlot);
        game.RunTicks(TicksEnoughForPoints);
        var ticksBefore = game.TicksOfPlot(1);

        ThePlaybackJumped(game, to: 40);

        Assert.Multiple(() =>
        {
            Assert.That(ticksBefore, Is.Not.Empty, "the plot was drawing its series");
            Assert.That(
                game.PointsOfPlot(1),
                Is.Zero,
                "and holds no point of the world the playback left, which it would never draw over");
        });
    }

    [Test]
    public void TheProfiler_OnTheFrameThePlaybackMoved_DropsTheSystemsOfTheWorldItLeftAndAsksForThemAgain()
    {
        using var game = WorldUnderTheTools.StartedScrubbing();
        game.ClickAndWaitForTheAnswer(ProfileTheSystems);
        var systemsBefore = game.WhatItShows(ProfilerSystems);

        ThePlaybackJumped(game, to: 40);
        var saidWhileFollowing = game.WhatItShows(ProfilerState);
        var droppedWhileFollowing = game.WhatItShows(ProfilerSystems);
        game.FramesUntilTheRunHasAnswered();
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(systemsBefore, Is.Not.EqualTo(NothingShown), "the systems were on show");
            Assert.That(saidWhileFollowing, Is.EqualTo(TheProfilerFollows), "and are not claimed of the new world");
            Assert.That(droppedWhileFollowing, Is.EqualTo(NothingShown), "nor left standing under it");
            Assert.That(
                game.WhatItShows(ProfilerSystems),
                Is.Not.EqualTo(NothingShown),
                "the page is asked for again and shown of the world the playback now holds");
            Assert.That(
                game.WhatItShows(ProfilerState),
                Does.StartWith("Systems of the world at tick "),
                "with the tick that answer came from");
        });
    }

    [Test]
    public void TheProfiler_WithNothingAskedOfTheRunWhenThePlaybackMoved_SaysWhatItSaidBefore()
    {
        using var game = WorldUnderTheTools.StartedScrubbing();

        ThePlaybackJumped(game, to: 40);

        Assert.That(
            game.WhatItShows(ProfilerState),
            Is.EqualTo(NothingAskedYet),
            "a profiler with no systems on show has none of the world the playback left");
    }

    // The playback the panel is open over, carried to another tick: a game's own program publishes the orders
    // its playback has carried and the panel reads them on the frame that follows.
    private static void ThePlaybackJumped(WorldUnderTheTools game, long to)
    {
        var playback = game.Playback!;
        playback.Where = playback.Where with
        {
            Tick = to,
            GoingTo = to,
            LastTick = ScrubbingStandIn.TheRecordingsLastTick,
            OrdersCarried = playback.Where.OrdersCarried + 1,
        };
        game.Frame();
    }
}
