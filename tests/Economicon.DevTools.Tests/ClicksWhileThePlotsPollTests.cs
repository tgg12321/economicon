// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What a click on the inspector or the profiler does while the plots are polling the run: the tools have
/// one state channel and a plot asks it again on every frame, so a click lands with another tool's query in
/// flight far more often than not. Every one of those clicks must still be answered - a developer clicking
/// on through a page of a store or a list of systems with plots open is the use the goal describes - so a
/// click waits its turn rather than being turned away and forgotten
/// (work/m5-inspector-profiler/goal.md, <i>World inspector</i>, <i>Profiler view</i>).
/// </summary>
/// <remarks>One game host at a time in a process, as every other fixture that opens one here.</remarks>
[NonParallelizable]
public class ClicksWhileThePlotsPollTests
{
    private const string OpenTheStore = "economicon.devtools:inspector-open";
    private const string InspectorForward = "economicon.devtools:inspector-forward";
    private const string InspectorPage = "economicon.devtools:inspector-page";
    private const string ProfileTheSystems = "economicon.devtools:profiler-systems-button";
    private const string ProfilerForward = "economicon.devtools:profiler-forward";
    private const string ProfilerPage = "economicon.devtools:profiler-page";
    private const string InspectorState = "economicon.devtools:inspector-state";

    /// <summary>What the one channel says when it is asked with another tool's query still in flight.</summary>
    private const string TheChannelIsBusy = "The run has not answered the last query yet.";

    /// <summary>What a panel says before the run has answered it anything.</summary>
    private const string NothingAskedYet = "Nothing asked yet.";

    /// <summary>
    /// How many clicks the two tests over the polling plots make, which is what the reviewer of this goal
    /// measured its dropped clicks over: 12, 7 and 5 of 40 on the inspector and 1 of 40 on the profiler
    /// (work/m5-inspector-profiler/progress.md, the adversary's first round).
    /// </summary>
    private const int Clicks = 40;

    [Test]
    public void AClickOnTheInspector_WithAQueryStillInFlight_WaitsForTheChannelRatherThanBeingTurnedAway()
    {
        using var game = WorldUnderTheTools.StartedWithEveryToolToFill();
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(OpenTheStore);
        var first = game.WhatItShows(InspectorPage);
        game.AddAPlotOfEverySeries();
        game.HoldTheRunWithAQueryInFlight();

        game.Click(InspectorForward);
        game.Frames(2);
        var whileBusy = game.WhatItShows(InspectorPage);
        game.LetTheRunAnswer();
        var afterwards = game.FramesUntilWhatItShowsMoves(InspectorPage, whileBusy);

        Assert.Multiple(() =>
        {
            Assert.That(whileBusy, Is.EqualTo(first), "the busy channel said nothing to the inspector");
            Assert.That(
                afterwards,
                Does.Contain($"{StateQueries.RowsAPage} to"),
                "and the click it kept was asked and answered once the channel was free");
        });
    }

    [Test]
    public void AClickOnTheProfiler_WithAQueryStillInFlight_WaitsForTheChannelRatherThanBeingTurnedAway()
    {
        using var game = WorldUnderTheTools.StartedWithEveryToolToFill();
        game.ClickAndWaitForTheAnswer(ProfileTheSystems);
        var first = game.WhatItShows(ProfilerPage);
        game.AddAPlotOfEverySeries();
        game.HoldTheRunWithAQueryInFlight();

        game.Click(ProfilerForward);
        game.Frames(2);
        var whileBusy = game.WhatItShows(ProfilerPage);
        game.LetTheRunAnswer();
        var afterwards = game.FramesUntilWhatItShowsMoves(ProfilerPage, whileBusy);

        Assert.Multiple(() =>
        {
            Assert.That(whileBusy, Is.EqualTo(first), "the busy channel said nothing to the profiler");
            Assert.That(
                afterwards,
                Does.Contain($"{StateQueries.RowsAPage} to"),
                "and the click it kept was asked and answered once the channel was free");
        });
    }

    /// <summary>
    /// The frame a waiting click finally reaches the run on costs the heap nothing. A developer's click is
    /// paid for on the frame it was made, which is a frame a game may hitch on; the frame the one channel
    /// happens to come free on is any frame at all, and on a busy machine it is many frames later than the
    /// click (<c>DevToolsInspectorLoadTests</c> measures exactly that). Reading a query off its text splits
    /// the text and so allocates (<see cref="StateQueries.Ask(string, int)"/>), so the inspector reads what a
    /// click wants when the click is taken and carries the query it read, the way a plot carries its own
    /// (<c>MetricPlots.Add</c>).
    /// </summary>
    [Test]
    public void AClickTheBusyChannelMadeWait_OnTheFrameItReachesTheRun_AllocatesNothing()
    {
        using var game = WorldUnderTheTools.StartedWithEveryToolToFill();
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(OpenTheStore);
        game.AddAPlotOfEverySeries();
        TurnAPageWhileTheChannelIsBusy(game);

        // A second turn, measured: nothing of the path is being reached for the first time by now.
        game.HoldTheRunWithAQueryInFlight();
        game.Click(InspectorForward);
        game.Frames(2);
        game.LetTheRunAnswer();
        var before = GC.GetAllocatedBytesForCurrentThread();
        game.Frame();
        var cost = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(cost, Is.Zero, "the frame the waiting click went to the run on");
    }

    // One page turned with the channel busy, run out to the answer: the warm-up of the test above.
    private static void TurnAPageWhileTheChannelIsBusy(WorldUnderTheTools game)
    {
        game.HoldTheRunWithAQueryInFlight();
        game.Click(InspectorForward);
        game.Frames(2);
        game.LetTheRunAnswer();
        game.Frames(8);
    }

    // The bug this catches: a refusal stays on the channel until some later ask clears it, so a tool that
    // reads its own answer leaves another tool's reason standing where the next reader takes it for its own.
    [Test]
    public void AnAnswerTheRunWrote_AfterAnAskTheBusyChannelTurnedAway_TakesThatRefusalWithIt()
    {
        using var game = WorldUnderTheTools.Started();
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.Click(OpenTheStore);
        game.FramesUntilAQueryIsInFlight();

        var turnedAway = game.Queries.Ask(WorldUnderTheTools.Ledger, from: 0);
        var refused = game.Queries.Refusal;
        var afterwards = game.FramesUntilTheChannelHasNoRefusal();

        Assert.Multiple(() =>
        {
            Assert.That(turnedAway, Is.False, "the channel had the inspector's query in flight");
            Assert.That(refused, Is.EqualTo(TheChannelIsBusy), "and said so");
            Assert.That(afterwards, Is.Null, "and the answer that came took that reason with it");
        });
    }

    // The bug this catches: a plot reading on a frame where the run has not answered yet sees a refusal left
    // by somebody else's ask, calls it the answer to its own, and gives up a query that is still in flight -
    // leaving an answer on the channel for whichever tool reads next to take for its own.
    [Test]
    public void APlotsQueryStillInFlight_WithARefusalLeftOnTheChannel_IsKeptRatherThanGivenUp()
    {
        using var game = WorldUnderTheTools.StartedWithEveryToolToFill();
        game.AddAPlotOfEverySeries();
        game.HoldTheRunWithAQueryInFlight();

        _ = game.Queries.Ask(WorldUnderTheTools.Ledger, from: 0);
        game.Frames(2);
        game.LetTheRunAnswer();
        _ = game.FramesUntilTheChannelHasNoRefusal();

        Assert.That(
            game.WhatItShows(InspectorState),
            Is.EqualTo(NothingAskedYet),
            "the plot kept its query, so no answer of a plot's was read as the inspector's");
    }

    // The same bug in the profiler's own reading, where giving the query up also drops what it shows back to
    // somebody else's reason.
    [Test]
    public void TheProfilersQueryStillInFlight_WithARefusalLeftOnTheChannel_IsKeptRatherThanGivenUp()
    {
        using var game = WorldUnderTheTools.StartedProfiling();
        game.Click(ProfileTheSystems);
        game.HoldTheRunWithAQueryInFlight();

        _ = game.Queries.Ask(WorldUnderTheTools.Ledger, from: 0);
        game.Frames(2);
        var whileBusy = game.WhatItShows(ProfilerPage);
        game.LetTheRunAnswer();
        var afterwards = game.FramesUntilWhatItShowsMoves(ProfilerPage, whileBusy);

        Assert.Multiple(() =>
        {
            Assert.That(
                whileBusy,
                Is.EqualTo(NothingAskedYet),
                "somebody else's refusal was not shown as the profiler's own page");
            Assert.That(
                afterwards,
                Does.Contain($"of {game.SystemCount}"),
                "and the profiler kept its query and read the answer to it");
        });
    }

    [Test]
    public void ClickingOnThroughTheInspector_WithEveryPlotPollingTheRun_AnswersEveryClick()
    {
        using var game = WorldUnderTheTools.StartedWithEveryToolToFill();
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(OpenTheStore);
        game.AddAPlotOfEverySeries();

        var showed = game.ClickedOverAndOver(InspectorForward, InspectorPage, Clicks);

        Assert.Multiple(() =>
        {
            Assert.That(showed, Has.None.Contains(TheChannelIsBusy), "no click was turned away");
            Assert.That(showed, Is.Unique, "every click moved the page on, so none was dropped");
            Assert.That(
                showed[^1],
                Does.Contain($"{Clicks * StateQueries.RowsAPage} to"),
                "and the pages walked through end at the row the last click asked for");
        });
    }

    [Test]
    public void ClickingOnThroughTheProfiler_WithEveryPlotPollingTheRun_AnswersEveryClick()
    {
        using var game = WorldUnderTheTools.StartedWithPagesOfSystems(Clicks + 1);
        game.ClickAndWaitForTheAnswer(ProfileTheSystems);
        game.AddAPlotOfEverySeries();

        var showed = game.ClickedOverAndOver(ProfilerForward, ProfilerPage, Clicks);

        Assert.Multiple(() =>
        {
            Assert.That(showed, Has.None.Contains(TheChannelIsBusy), "no click was turned away");
            Assert.That(showed, Is.Unique, "every click moved the page on, so none was dropped");
            Assert.That(
                showed[^1],
                Does.Contain($"of {game.SystemCount}"),
                "and the last page walked to is still one of the systems the world runs");
        });
    }
}
