// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What a frame costs with every tool of the screen open at once and something of its own to show: the
/// inspector on a page of a million-row store, a plot on every series the screen holds, and the profiler
/// listing the systems of a world of two hundred. A game holds 144 frames a second while the simulation
/// works and a garbage collection is a hitch however small the garbage was, so such a frame must touch the
/// heap not at all - on the thread that draws it and on the thread that answers its queries alike
/// (work/m5-inspector-profiler/goal.md, <i>All tools are driven by widget ID</i>).
/// </summary>
/// <remarks>
/// Each tool has an allocation test of its own (<see cref="InspectorTests"/>, <see cref="PlotsTests"/>,
/// <see cref="ProfilerTests"/>); this one catches what only shows when they share a frame, such as a refresh
/// whose per-frame work grows with how many of them have something to say.
/// </remarks>
// Allocation.MeasureEveryThread counts single threads, so nothing else may run beside this fixture.
[NonParallelizable]
public class EveryToolOpenAllocationTests
{
    private const string InspectorOpen = "economicon.devtools:inspector-open";
    private const string InspectorForward = "economicon.devtools:inspector-forward";
    private const string InspectorRows = "economicon.devtools:inspector-rows";
    private const string PlotAdd = "economicon.devtools:plot-add";
    private const string ProfileSystems = "economicon.devtools:profiler-systems-button";
    private const string ProfilerSystems = "economicon.devtools:profiler-systems";

    private const int WarmUpFrames = 40;
    private const int MeasuredFrames = 200;

    /// <summary>Ticks enough for every plot to hold points of its own before the frames are counted.</summary>
    private const int TicksWithEveryPlotOpen = 24;

    /// <summary>Frames enough for the plots to have taken their turns over the one channel the run answers on.</summary>
    private const int FramesForEveryPlot = 4 * ToolsScreen.MostPlots;

    /// <summary>
    /// What one answer may cost the thread that writes it. Writing a page of a metric series as JSON costs
    /// that thread 4,560 bytes measured here over three runs (work/m5-inspector-profiler/progress.md, T9),
    /// against the 451 bytes a small query costs it (T3, where that cost was taken on). This is the ceiling
    /// that catches an answer growing costlier, not a budget anyone set: the frame itself, which is what a
    /// game's smoothness rides on, allocates nothing at all.
    /// </summary>
    private const long MostBytesAnAnswerMayCostTheRun = 8 * 1024;

    [Test]
    public void AFrameWithEveryToolOpen_AfterItIsWarm_AllocatesNothingOnEitherThreadOfTheFrame()
    {
        using var game = WorldUnderTheTools.StartedWithEveryToolToFill();

        // The inspector and the profiler first: a plot asks the run for its series on every frame, so once
        // one is open the run is never between questions and a click that waits for an answer never settles.
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(InspectorOpen);
        game.ClickAndWaitForTheAnswer(InspectorForward);
        game.ClickAndWaitForTheAnswer(ProfileSystems);
        for (var plot = 1; plot <= ToolsScreen.MostPlots; plot++)
        {
            game.TypeTheSeries(CountingModule.Series(plot));
            game.Click(PlotAdd);
        }

        game.RunTicks(TicksWithEveryPlotOpen);
        game.Frames(FramesForEveryPlot);

        var answeredFirst = game.AnswersTheRunHasWritten;
        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, _ => game.Frame(), () => game.BytesWhenTheRunLastAnswered);
        var answers = game.AnswersTheRunHasWritten - answeredFirst;
        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"{allocated.OnOtherThreads} bytes over {answers} answers on the thread that answers them"));

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the thread that draws the frame");
            Assert.That(answers, Is.GreaterThan(0), "the plots kept asking the run over those frames");
            Assert.That(
                allocated.OnOtherThreads / double.Max(answers, 1),
                Is.LessThan(MostBytesAnAnswerMayCostTheRun),
                "and what one of its answers cost the thread that wrote it");
            Assert.That(game.PointsOfPlot(1), Is.GreaterThan(1), "every plot stayed on show");
            Assert.That(
                game.PointsOfPlot(ToolsScreen.MostPlots), Is.GreaterThan(1), "the last of them too");
            Assert.That(
                game.WhatItShows(InspectorRows).Split('\n', StringSplitOptions.RemoveEmptyEntries),
                Has.Length.EqualTo(StateQueries.RowsAPage + 1),
                "the inspector stayed on its page of the store");
            Assert.That(
                game.WhatItShows(ProfilerSystems),
                Does.Contain(WorldUnderTheTools.TheProfiledModule),
                "and the profiler on its page of the systems");
        });
    }
}
