// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What a time control clicked with the real pointer costs the thread that draws, over a run on real time
/// whose every tick is far longer than a frame. The frame never waits for the simulation
/// (CLAUDE.md), so a click on one of these buttons has to leave the frame thread whatever the run is
/// doing: the control is queued and the boundary it reaches is read on a later frame
/// (work/m5-devtools-console/plan.json, T11).
/// </summary>
[NonParallelizable]
public class TimeControlsOnTheFrameThreadTests
{
    private const string Pause = "economicon.devtools:pause";
    private const string Resume = "economicon.devtools:resume";
    private const string Step = "economicon.devtools:step";
    private const string Fastest = "economicon.devtools:speed-5";
    private const string TimeState = "economicon.devtools:time-state";

    // How long one tick of the run holds the simulation thread. Twice the frame budget over, so a frame that
    // waited on the tick in flight cannot pass for one that did not (work/m5-devtools-console/goal.md,
    // Performance: no frame over 13.9 ms).
    private static readonly TimeSpan WhatATickCosts = TimeSpan.FromMilliseconds(30);

    // Twenty, because a run whose ticks are longer than their own interval spends most but not all of its time
    // inside one: over forty clicks, a control that waited on the tick in flight cannot miss them all.
    private const int PairsInARound = 20;

    private const int MostRounds = 5;

    // The longest frame the goal allows, which is twice a 144 fps frame.
    private static readonly TimeSpan TheFrameBudget = TimeSpan.FromMilliseconds(13.9);

    [Test]
    public void HoldAndGoOn_ClickedOverAndOverWhileTicksRun_LeaveEveryFrameTheyLandInInsideTheBudget()
    {
        using var game = TheToolsOverARunOfLongTicks();
        var longest = TheLongestFrameOf(game, PairsInARound);

        // A machine other programs share holds a frame back now and then, whatever this code does. A control that
        // waited on the tick in flight would be over the budget on about half of a round's clicks, so no round of
        // it is ever clean, and one clean round tells the two apart.
        for (var round = 1; round < MostRounds && longest >= TheFrameBudget; round++)
        {
            longest = TheLongestFrameOf(game, PairsInARound);
        }

        Assert.That(
            longest,
            Is.LessThan(TheFrameBudget),
            $"the longest frame of {PairsInARound} pairs of clicks over a run whose tick costs "
            + $"{WhatATickCosts.TotalMilliseconds} ms, in the last of {MostRounds} rounds");
    }

    // The longest frame a click landed in, over so many holds and releases of the run.
    private static TimeSpan TheLongestFrameOf(GameUnderTheTools game, int pairs)
    {
        var longest = TimeSpan.Zero;
        for (var pair = 0; pair < pairs; pair++)
        {
            game.ClickOn(Pause);
            longest = game.WhatTheLastFrameTook > longest ? game.WhatTheLastFrameTook : longest;
            game.FramesUntilTheRunHasAnswered();
            Assert.That(game.Time.Paused, Is.True, "the run was held");
            game.ClickOn(Resume);
            longest = game.WhatTheLastFrameTook > longest ? game.WhatTheLastFrameTook : longest;
            game.FramesUntilTheRunHasAnswered();
            Assert.That(game.Time.Paused, Is.False, "the run was let go again");
        }

        return longest;
    }

    // The step and not the hold: a held run answers a step only once it has run the whole tick the step asks
    // for, so the answer is a tick away however the frames fall, where a hold can be answered at once by a run
    // that happened to be between ticks.
    [Test]
    public void Step_BeforeTheRunHasFinishedIt_SaysSoInTheTimeStripAndShowsTheBoundaryOnceItArrives()
    {
        using var game = TheToolsOverARun(TimeSpan.Zero);
        game.ClickOn(Pause);
        game.FramesUntilTheRunHasAnswered();
        var heldAt = game.Tick;
        var (whileWaiting, frameTheClickLandedIn) = StepWithTheTickKeptInFlight(game);

        // A busy machine may hold one frame back. A step that waited for its tick would hold back every one,
        // since the tick starts with the click, so one click inside the budget tells the two apart.
        for (var round = 1; round < MostRounds && frameTheClickLandedIn >= TheFrameBudget; round++)
        {
            heldAt = game.Tick;
            (whileWaiting, frameTheClickLandedIn) = StepWithTheTickKeptInFlight(game);
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                whileWaiting,
                Is.EqualTo("Waiting for the run to finish the step."),
                "the strip said the run had not answered yet");
            Assert.That(
                frameTheClickLandedIn,
                Is.LessThan(TheFrameBudget),
                "the frame the step was clicked in waited on the tick the step asked for");
            Assert.That(
                game.WhatIsShownIn(TimeState),
                Is.EqualTo($"Tick {heldAt + 1}, held at speed 5 (80 ticks a second)"));
        });
    }

    // One step whose tick cannot end before the frame it was clicked in has, and what the strip said then. The
    // tick waits rather than spins: on a machine with no core to spare, a simulation thread the click woke into
    // a spin was given the frame's own core, and that pause read as the frame waiting (run 51786950449).
    private static (string Shown, TimeSpan Frame) StepWithTheTickKeptInFlight(GameUnderTheTools game)
    {
        var before = game.Tick;
        game.KeepTheTicksInFlight();
        game.ClickOn(Step);
        var shown = game.WhatIsShownIn(TimeState);
        var frame = game.WhatTheLastFrameTook;
        Assert.That(game.Tick, Is.EqualTo(before), "the tick the step asked for was still in flight");
        game.LetTheTicksEnd();
        game.FramesUntilTheRunHasAnswered();
        return (shown, frame);
    }

    // The tools open over a run on real time at its fastest speed, where every tick costs far more than its
    // own interval: the simulation thread is inside a tick whenever it is not answering one, so a click on a
    // time control lands while a tick is in flight.
    private static GameUnderTheTools TheToolsOverARunOfLongTicks() => TheToolsOverARun(WhatATickCosts);

    private static GameUnderTheTools TheToolsOverARun(TimeSpan whatATickCosts)
    {
        var game = new GameUnderTheTools(TimeProvider.System, whatATickCosts);
        try
        {
            game.Press(game.TheOpenKey);

            // A frame with nothing pressed, so the press that opened them is not still standing in the input.
            game.AQuietFrame();
            Assert.That(game.ToolsAreOpen, Is.True, "the open key opened the tools");
            game.ClickOn(Fastest);
            game.FramesUntilTheRunHasAnswered();
            FramesUntilATickHasRun(game);
            return game;
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    private static void FramesUntilATickHasRun(GameUnderTheTools game)
    {
        var tick = game.Tick;
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    game.AQuietFrame();
                    return game.Tick > tick;
                },
                60_000),
            Is.True,
            "the run reached a tick past the one it started at");
    }
}
