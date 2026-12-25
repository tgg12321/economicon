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

    // The longest frame the goal allows, which is twice a 144 fps frame.
    private static readonly TimeSpan TheFrameBudget = TimeSpan.FromMilliseconds(13.9);

    [Test]
    public void HoldAndGoOn_ClickedOverAndOverWhileTicksRun_LeaveEveryFrameTheyLandInInsideTheBudget()
    {
        // Twenty, because a run whose ticks are longer than their own interval spends most but not all of its
        // time inside one: over forty clicks, a control that waited on the tick in flight cannot miss them all.
        const int Pairs = 20;
        using var game = TheToolsOverARunOfLongTicks();
        var longest = TimeSpan.Zero;

        for (var pair = 0; pair < Pairs; pair++)
        {
            game.ClickOn(Pause);
            longest = game.WhatTheLastFrameTook > longest ? game.WhatTheLastFrameTook : longest;
            FramesUntilTheRunHasAnswered(game);
            Assert.That(game.Time.Paused, Is.True, "the run was held");
            game.ClickOn(Resume);
            longest = game.WhatTheLastFrameTook > longest ? game.WhatTheLastFrameTook : longest;
            FramesUntilTheRunHasAnswered(game);
            Assert.That(game.Time.Paused, Is.False, "the run was let go again");
        }

        Assert.That(
            longest,
            Is.LessThan(TheFrameBudget),
            $"the longest frame of {Pairs} pairs of clicks over a run whose tick costs "
            + $"{WhatATickCosts.TotalMilliseconds} ms");
    }

    // The step and not the hold: a held run answers a step only once it has run the whole tick the step asks
    // for, so the answer is a tick away however the frames fall, where a hold can be answered at once by a run
    // that happened to be between ticks.
    [Test]
    public void Step_BeforeTheRunHasFinishedIt_SaysSoInTheTimeStripAndShowsTheBoundaryOnceItArrives()
    {
        using var game = TheToolsOverARunOfLongTicks();
        game.ClickOn(Pause);
        FramesUntilTheRunHasAnswered(game);
        var heldAt = game.Tick;

        game.ClickOn(Step);
        var whileWaiting = game.WhatIsShownIn(TimeState);
        var frameTheClickLandedIn = game.WhatTheLastFrameTook;
        FramesUntilTheRunHasAnswered(game);

        Assert.Multiple(() =>
        {
            Assert.That(
                whileWaiting,
                Is.EqualTo("Waiting for the run to finish the step."),
                "the strip said the run had not answered yet");
            Assert.That(
                frameTheClickLandedIn,
                Is.LessThan(TheFrameBudget),
                $"the frame the step was clicked in waited on a tick of {WhatATickCosts.TotalMilliseconds} ms");
            Assert.That(
                game.WhatIsShownIn(TimeState),
                Is.EqualTo($"Tick {heldAt + 1}, held at speed 5 (80 ticks a second)"));
        });
    }

    // The tools open over a run on real time at its fastest speed, where every tick costs far more than its
    // own interval: the simulation thread is inside a tick whenever it is not answering one, so a click on a
    // time control lands while a tick is in flight.
    private static GameUnderTheTools TheToolsOverARunOfLongTicks()
    {
        var game = new GameUnderTheTools(TimeProvider.System, WhatATickCosts);
        try
        {
            game.Press(game.TheOpenKey);

            // A frame with nothing pressed, so the press that opened them is not still standing in the input.
            game.AQuietFrame();
            Assert.That(game.ToolsAreOpen, Is.True, "the open key opened the tools");
            game.ClickOn(Fastest);
            FramesUntilTheRunHasAnswered(game);
            FramesUntilATickHasRun(game);
            return game;
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    // Frames drawn on until the time strip stops saying the run has not answered yet, which is what a game's
    // own loop does and what an agent reading the panel sees: the answer is read by the frame that refreshes
    // it. Read off the strip and not off the controls, so the test asks the tools what they show.
    private static void FramesUntilTheRunHasAnswered(GameUnderTheTools game) =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    game.AQuietFrame();
                    return !game.WhatIsShownIn(TimeState).Contains("Waiting", StringComparison.Ordinal);
                },
                5000),
            Is.True,
            "the run answered the control the tools queued");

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
                5000),
            Is.True,
            "the run reached a tick past the one it started at");
    }
}
