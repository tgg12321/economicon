// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools' plots of a running world's metric series: a plot is added and removed by widget ID with no
/// graphics, it gains a point for each answer it is given and never the same tick twice, thirty-two of them
/// run at once over one world, and a series whose older samples have merged is drawn whole, extremes
/// included (work/m5-inspector-profiler/goal.md, <i>Plots</i>).
/// </summary>
/// <remarks>One game host at a time in a process, as every other fixture that opens one here.</remarks>
[NonParallelizable]
public class PlotsTests
{
    private const string Add = "economicon.devtools:plot-add";
    private const string Remove = "economicon.devtools:plot-remove";
    private const string Plotted = "economicon.devtools:plots-plotted";
    private const string Answer = "economicon.devtools:plots-answer";

    // What the plots say before a series has been chosen for any of them, as their own code writes it.
    private const string NothingPlottedYet = "No plot yet. Type a metric series and add one.";

    // Ticks enough for the world's eight-sample ring to have overflowed and its oldest samples to have
    // merged into the level above, and frames enough for every plot to have been answered more than once.
    //
    // Every test that runs them is marked slow. A tick of this fixture costs the simulation thread reading
    // the held clock four times, which it does about 80 ms apart however little the tick itself does
    // (HeldClock.Settle), so these 25 ticks are about 2 s on a quiet PC and over the 3 s the fast tier
    // allows whenever the rest of the checkout is being checked beside them. None of them asserts anything
    // less for it, and every one still runs in the full check and on CI
    // (.claude/rules/tests.md; work/moment-report-frame/questions.md, A5).
    private const int TicksPastTheFinestLevel = 25;

    private const int FramesForEveryPlot = 8 * ToolsScreen.MostPlots;

    // The tick a world under the tools takes first, and how many of them the finest merged level covers.
    private const long FirstTick = 0;

    private const long TicksAMergedPointCovers = 10;

    [Test]
    public void Plots_BeforeASeriesIsChosen_SayHowToAddOneRatherThanStandingBlank()
    {
        using var game = WorldUnderTheTools.StartedPlotting();

        Assert.That(game.WhatItShows(Plotted), Is.EqualTo(NothingPlottedYet));
    }

    [Test]
    [Category("Slow")]
    public void Plots_AskedToPlotASeriesTheWorldHolds_GainPointsAsTheRunTicksOn()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);

        game.RunTicks(TicksPastTheFinestLevel);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Plotted), Does.Contain(CountingModule.Series(1)));
            Assert.That(game.PointsOfPlot(1), Is.GreaterThan(1), "the plot gained points as the run ticked");
        });
    }

    // A layout file saved while a plot is drawing puts another chart on view, which the plot has to draw into
    // from then on: one still filling the chart of the tree before it would stand still for good.
    //
    // Slow: every test of this fixture costs a thread handoff a tick, so the 25 ticks they all run take
    // 2.8 s on an idle PC, and this one runs four more and reads the layout again, which takes it to 3.5 s -
    // over the 3 s the fast tier allows (.claude/rules/tests.md). It asserts the same as before and still
    // runs in the full check and on CI (work/moment-report-frame/progress.md, T5).
    [Test]
    [Category("Slow")]
    public void Plots_AfterTheLayoutWasReadAgain_GoOnGainingPoints()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);
        game.RunTicks(4);

        game.TheLayoutIsReadAgain();
        game.RunTicks(TicksPastTheFinestLevel);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Plotted), Does.Contain(CountingModule.Series(1)));
            Assert.That(game.PointsOfPlot(1), Is.GreaterThan(1), "the chart on view gained points");
        });
    }

    // A frame redrawn over a run that has not ticked reads the same page again, and a tick the series
    // already holds appends nothing: a plot never holds one tick twice.
    [Test]
    public void Plots_ReadingTheSamePageOverARunThatHasNotTicked_HoldNoTickTwice()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);
        game.RunTicks(4);
        game.Frames(FramesForEveryPlot);

        var held = game.PointsOfPlot(1);
        game.Frames(FramesForEveryPlot);

        Assert.Multiple(() =>
        {
            Assert.That(game.PointsOfPlot(1), Is.EqualTo(held), "no tick arrived, so no point did");
            Assert.That(game.TicksOfPlot(1), Is.Unique, "a plot holds one point a tick");
        });
    }

    // goal.md, Plots: several at once. Every plot draws a series of its own and every one of them fills as
    // the run ticks on, which is what says the plots take turns over the one channel a host answers on.
    [Test]
    [Category("Slow")]
    public void Plots_WithEveryPlotTheScreenHoldsOnASeriesOfItsOwn_AllOfThemGainPoints()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        for (var plot = 1; plot <= ToolsScreen.MostPlots; plot++)
        {
            game.TypeTheSeries(CountingModule.Series(plot));
            game.Click(Add);
        }

        game.RunTicks(TicksPastTheFinestLevel);
        game.Frames(FramesForEveryPlot);

        var points = new int[ToolsScreen.MostPlots];
        for (var plot = 1; plot <= ToolsScreen.MostPlots; plot++)
        {
            points[plot - 1] = game.PointsOfPlot(plot);
        }

        Assert.That(points, Has.All.GreaterThan(1), "every plot of the screen gained points");
    }

    // goal.md, Plots: a series whose older samples have merged is drawn whole. A plot added after the run
    // has ticked past its finest level reads that merged point out of the history rather than following the
    // samples as they arrive, and draws it as the two its least and greatest came to, each at the tick of
    // the span it was sampled at. The series falls over its cycle, so the span closes on its least and its
    // greatest is a sample the merge had to keep: a merge that kept the latest value would be drawn here.
    [Test]
    [Category("Slow")]
    public void Plots_OfASeriesWhoseOlderSamplesHaveMerged_DrawItsLeastAndGreatestAtTheTicksOfTheirSpan()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.RunTicks(TicksPastTheFinestLevel);

        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);
        game.Frames(FramesForEveryPlot);

        var ticks = game.TicksOfPlot(1);
        var held = game.ValuesOfPlot(1);
        var drawn = game.TheRangeDrawnByPlot(1);
        Assert.Multiple(() =>
        {
            Assert.That(
                (ticks[0], held[0]),
                Is.EqualTo((FirstTick, (double)CountingModule.LeastOfTheCycle)),
                "the merged point of the run's first ten ticks is drawn as its least, at the tick it opened on");
            Assert.That(
                (ticks[1], held[1]),
                Is.EqualTo((FirstTick + TicksAMergedPointCovers - 1, (double)CountingModule.TicksOfTheCycle)),
                "and as the greatest of that whole span, at the tick it closed on");
            Assert.That(
                held,
                Has.All.InRange(drawn.Lowest, drawn.Highest),
                "no point the plot holds is outside the range its value axis is laid out over");
        });
    }

    [Test]
    public void Plots_AskedToStopPlottingASeries_LeaveItsChartEmptyAndFreeThePlotForAnother()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);
        game.RunTicks(4);
        Assert.That(game.PointsOfPlot(1), Is.GreaterThan(0));

        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Remove);
        game.TypeTheSeries(CountingModule.Series(2));
        game.Click(Add);
        game.RunTicks(4);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Plotted), Does.Not.Contain(CountingModule.Series(1)));
            Assert.That(
                game.WhatItShows(Plotted),
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"1 {CountingModule.Series(2)}")),
                "the plot the removed series had is the one the next series took");
        });
    }

    [TestCase("not-an-id", "pack:name", TestName = "Plots_AskedToPlotATextThatIsNoSeriesId_SayWhyWithoutAskingTheRun")]
    public void Plots_AskedToPlotSomethingThatIsNoSeries_SayWhy(string typed, string whatItMustSay)
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(typed);

        game.Click(Add);
        game.Frames(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Answer), Does.Contain(whatItMustSay));
            Assert.That(game.WhatItShows(Plotted), Is.EqualTo(NothingPlottedYet));
        });
    }

    [Test]
    public void Plots_AskedToPlotASeriesAlreadyPlotted_SayItIsPlottedAlready()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);

        game.Click(Add);
        game.Frames(1);

        Assert.That(game.WhatItShows(Answer), Does.Contain("plotted already"));
    }

    [Test]
    public void Plots_AskedToStopPlottingASeriesNoPlotDraws_SayNoPlotIsDrawingIt()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(CountingModule.Series(1));

        game.Click(Remove);
        game.Frames(1);

        Assert.That(game.WhatItShows(Answer), Does.Contain("No plot is drawing"));
    }

    // The mod's own series is plotted the way the engine's own are: the tools name neither.
    [Test]
    [Category("Slow")]
    public void Plots_AskedToPlotAModsOwnSeries_DrawItAsTheyDrawTheEnginesOwn()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries(TestMod.StockroomModule.CratesDelivered);
        game.Click(Add);

        game.RunTicks(TicksPastTheFinestLevel);
        game.Frames(FramesForEveryPlot);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Plotted), Does.Contain(TestMod.StockroomModule.CratesDelivered));
            Assert.That(game.PointsOfPlot(1), Is.GreaterThan(1));
        });
    }

    // A plot of a series the world does not hold is refused by the world, as every other query is, and the
    // plots go on asking rather than stopping: the refusal leaves the plot asking for its first page again.
    [Test]
    [Category("Slow")]
    public void Plots_OfASeriesTheWorldDoesNotHold_LeaveTheRunAnsweringAndTheOtherPlotsFilling()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        game.TypeTheSeries("testplot:nothing");
        game.Click(Add);
        game.TypeTheSeries(CountingModule.Series(1));
        game.Click(Add);

        game.RunTicks(TicksPastTheFinestLevel);
        game.Frames(FramesForEveryPlot);

        Assert.Multiple(() =>
        {
            Assert.That(game.PointsOfPlot(1), Is.Zero, "a series the world has not holds no point");
            Assert.That(game.PointsOfPlot(2), Is.GreaterThan(1), "and the plot beside it filled anyway");
        });
    }

    // .claude/rules/performance.md: a warmed frame with every plot open allocates nothing. The plots poll
    // the run on frame after frame, so this is the path that would allocate if an answer were parsed into a
    // document or a query built from its text.
    [Test]
    [Category("Slow")]
    public void Plots_WithEveryPlotOnShow_AllocatesNothingPerWarmedFrame()
    {
        using var game = WorldUnderTheTools.StartedPlotting();
        for (var plot = 1; plot <= ToolsScreen.MostPlots; plot++)
        {
            game.TypeTheSeries(CountingModule.Series(plot));
            game.Click(Add);
        }

        game.RunTicks(TicksPastTheFinestLevel);
        game.Frames(FramesForEveryPlot);

        var allocated = Allocation.Measure(40, 200, _ => game.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(game.PointsOfPlot(1), Is.GreaterThan(1), "and the plots stayed on show");
        });
    }
}
