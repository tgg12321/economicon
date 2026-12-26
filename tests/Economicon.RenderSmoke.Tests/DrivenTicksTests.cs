// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;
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

        Assert.That(SpinWait.SpinUntil(() => run.Ticks.Tick > paused, 60_000), Is.True);
    }

    [Test]
    public void Step_WhenTheWorldCannotAdvance_IsRefusedForWhatTheSimulationDidAndNotForHowLongItTook()
    {
        using var run = new HostedRun(_ => AWorldThatNeverAdvances());
        run.Ticks.Pause();

        var refused = Assert.Throws<InvalidOperationException>(() => run.Ticks.Step(1))!;

        Assert.Multiple(() =>
        {
            // What refuses the step is the simulation having gone round its loop without answering, a
            // number this test drives; a busy PC makes the loop slower, never the refusal sooner.
            Assert.That(refused.Message, Does.Contain("never finished the step"));
            Assert.That(refused.Message, Does.Contain("went round its loop"));
        });
    }

    [Test]
    [Category("Slow")]
    public void Step_WhenTheSimulationThreadStopsRunningAtAll_IsRefusedAsAThreadThatIsNotRunning()
    {
        using var frozen = new ManualResetEventSlim(false);
        using var thawed = new ManualResetEventSlim(false);
        using var run = new HostedRun(_ => AWorldThatFreezesWhenTold(frozen, thawed));
        run.Ticks.Pause();
        frozen.Set();

        var refused = Assert.Throws<InvalidOperationException>(() => run.Ticks.Step(1))!;

        // Nothing the test drives can bound a simulation that never runs again, so this one wait is held by
        // the clock - a backstop against a hang, and it says that is what it caught.
        thawed.Set();
        Assert.That(refused.Message, Does.Contain("made no pass of its loop"));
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

    // A world the simulation thread can never carry forward: it answers controls, and reaches no tick for
    // any step asked of it.
    private static SessionPort AWorldThatNeverAdvances() =>
        new(() => false, (_, _, _) => 0, () => 0, () => 0);

    // A world whose tick never ends once the test has frozen it: the simulation thread goes into it and
    // makes no further pass of its loop until the test thaws it, which it must before the host is disposed.
    private static SessionPort AWorldThatFreezesWhenTold(ManualResetEventSlim frozen, ManualResetEventSlim thawed) =>
        new(() => Carried(frozen, thawed), (_, _, _) => 0, () => 0, () => 0);

    private static bool Carried(ManualResetEventSlim frozen, ManualResetEventSlim thawed)
    {
        if (frozen.IsSet)
        {
            thawed.Wait();
        }

        return false;
    }
}
