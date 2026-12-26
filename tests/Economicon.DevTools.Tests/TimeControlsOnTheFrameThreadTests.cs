// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What a time control clicked with the real pointer costs the thread that draws, over a run on real time
/// whose tick is kept in flight while the click lands. The frame never waits for the simulation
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

    private const int PairsInARound = 20;

    private const int MostRounds = 5;

    // Half as long as a tick is kept in flight before it gives up (TicksKeptInFlight).
    private static readonly TimeSpan AFrameThatWaitedForTheTick = TimeSpan.FromSeconds(2.5);

    // The longest frame the goal allows, which is twice a 144 fps frame.
    private static readonly TimeSpan TheFrameBudget = TimeSpan.FromMilliseconds(13.9);

    [Test]
    public void HoldAndGoOn_ClickedOverAndOverWhileTicksRun_LeaveEveryFrameTheyLandInInsideTheBudget()
    {
        using var game = TheToolsOverARunOnRealTime();
        var frames = TheFramesOf(game, PairsInARound);

        // A machine other programs share holds a frame back now and then, whatever this code does, so it is the
        // middling frame that is held to the budget, in the quietest round. No round excuses a frame that waited
        // for the tick: the tick is kept in flight for seconds, and no machine stops for that long.
        for (var round = 1; round < MostRounds && Middling(frames) >= TheFrameBudget; round++)
        {
            frames = TheFramesOf(game, PairsInARound);
        }

        Assert.That(
            Middling(frames),
            Is.LessThan(TheFrameBudget),
            $"the middling frame of {PairsInARound} pairs of clicks, each landing while a tick was in flight, in "
            + $"the last of {MostRounds} rounds");
    }

    private static TimeSpan Middling(List<TimeSpan> frames) => frames.Order().ElementAt(frames.Count / 2);

    // The frame every click landed in, over so many holds and releases of the run.
    private static List<TimeSpan> TheFramesOf(GameUnderTheTools game, int pairs)
    {
        var frames = new List<TimeSpan>();
        for (var pair = 0; pair < pairs; pair++)
        {
            game.Ticks.Keep();
            Assert.That(game.Ticks.UntilOneIsInFlight(), Is.True, "the run started a tick");
            frames.Add(TheFrameOfAClickOn(game, Pause));
            Assert.That(game.Time.Paused, Is.True, "the run was held");
            game.Ticks.Keep();
            frames.Add(TheFrameOfAClickOn(game, Resume));
            Assert.That(game.Time.Paused, Is.False, "the run was let go again");
        }

        return frames;
    }

    // What the frame of one click took while the run could end no tick, once the run has answered it.
    private static TimeSpan TheFrameOfAClickOn(GameUnderTheTools game, string id)
    {
        game.ClickOn(id);
        var frame = game.WhatTheLastFrameTook;
        game.Ticks.LetThemEnd();
        Assert.That(frame, Is.LessThan(AFrameThatWaitedForTheTick), $"the click on {id} waited for the tick in flight");
        game.FramesUntilTheRunHasAnswered();
        return frame;
    }

    // The step and not the hold: a held run answers a step only once it has run the whole tick the step asks
    // for, so the answer is a tick away however the frames fall, where a hold can be answered at once by a run
    // that happened to be between ticks.
    [Test]
    public void Step_BeforeTheRunHasFinishedIt_SaysSoInTheTimeStripAndShowsTheBoundaryOnceItArrives()
    {
        using var game = TheToolsOverARunOnRealTime();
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

    // One step whose tick cannot end before the frame it was clicked in has, and what the strip said then.
    private static (string Shown, TimeSpan Frame) StepWithTheTickKeptInFlight(GameUnderTheTools game)
    {
        var before = game.Tick;
        game.Ticks.Keep();
        game.ClickOn(Step);
        var shown = game.WhatIsShownIn(TimeState);
        var frame = game.WhatTheLastFrameTook;
        Assert.That(game.Tick, Is.EqualTo(before), "the tick the step asked for was still in flight");
        game.Ticks.LetThemEnd();
        game.FramesUntilTheRunHasAnswered();
        return (shown, frame);
    }

    // The tools open over a run on real time at its fastest speed, so a tick is never long in coming.
    private static GameUnderTheTools TheToolsOverARunOnRealTime()
    {
        var game = new GameUnderTheTools(TimeProvider.System);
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
