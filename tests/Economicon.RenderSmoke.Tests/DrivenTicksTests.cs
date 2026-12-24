// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

// Each test runs a real host, and SDL's state is process-wide: one App may exist at a time, so this
// fixture never runs beside another.
[NonParallelizable]
public sealed class DrivenTicksTests
{
    private static readonly Rgba Grey = new(64, 64, 64, 255);

    [Test]
    public void Pause_WhileTheWorldRuns_HoldsTheTickItAnswersWhileFramesGoOn()
    {
        using var run = new HostedRun();

        var paused = run.Ticks.Pause();

        var frames = run.Ticks.FramesDrawn;
        for (var i = 0; i < 10; i++)
        {
            run.Ticks.Draw(Grey);
        }

        Assert.Multiple(() =>
        {
            // The boundary answered is the one the run is held at, and drawing on does not move it.
            Assert.That(run.Ticks.Tick, Is.EqualTo(paused));
            Assert.That(run.Ticks.FramesDrawn, Is.EqualTo(frames + 10));
        });
    }

    [Test]
    public void Step_FromAPause_AdvancesExactlyTenTicksAndStaysPaused()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        for (var i = 1; i <= 10; i++)
        {
            Assert.That(run.Ticks.Step(1), Is.EqualTo(paused + i));
        }

        for (var i = 0; i < 10; i++)
        {
            run.Ticks.Draw(Grey);
        }

        // No eleventh tick: the step left the run paused, not running at its old speed.
        Assert.That(run.Ticks.Tick, Is.EqualTo(paused + 10));
    }

    [Test]
    public void Step_WithoutAPauseFirst_IsRefused()
    {
        using var run = new HostedRun();

        Assert.That(
            Assert.Throws<InvalidOperationException>(() => run.Ticks.Step(1))!.Message,
            Does.Contain("not paused"));
    }

    [Test]
    public void RunTo_AFutureTick_ReachesItExactlyAndStaysPaused()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        var reached = run.Ticks.RunTo(paused + 7);

        for (var i = 0; i < 10; i++)
        {
            run.Ticks.Draw(Grey);
        }

        Assert.Multiple(() =>
        {
            Assert.That(reached, Is.EqualTo(paused + 7));
            Assert.That(run.Ticks.Tick, Is.EqualTo(paused + 7));
        });
    }

    [Test]
    public void RunTo_ATickTheRunIsPast_IsRefusedAndRunsNothing()
    {
        using var run = new HostedRun();
        run.Ticks.Pause();
        var reached = run.Ticks.Step(3);

        var refused = Assert.Throws<InvalidOperationException>(() => run.Ticks.RunTo(reached - 1))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("only runs forward"));
            Assert.That(run.Ticks.Tick, Is.EqualTo(reached));
        });
    }

    [Test]
    public void Resume_AfterAPause_LetsTheRunGoOnAgain()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        Assert.That(run.Ticks.Resume(), Is.EqualTo(paused));

        Assert.That(SpinWait.SpinUntil(() => run.Ticks.Tick > paused, 5000), Is.True);
    }

    [Test]
    public void StateHash_WhilePaused_AnswersTheBoundaryItWasTakenAtAndRunsNoTick()
    {
        using var run = new HostedRun();
        run.Ticks.Pause();
        var reached = run.Ticks.Step(4);

        var (tick, hash) = run.Ticks.StateHash();

        var again = run.Ticks.StateHash();
        Assert.Multiple(() =>
        {
            // The answer names the state it hashed, and asking for it is not a reason for the world to move:
            // a second ask at the same boundary reads the same stores and so answers the same.
            Assert.That(tick, Is.EqualTo(reached));
            Assert.That(run.Ticks.Tick, Is.EqualTo(reached));
            Assert.That(again, Is.EqualTo((reached, hash)));
        });
    }
}
