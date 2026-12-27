// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// Releasing the tree-read scene while an ask a frame lodged is still in flight. The release has to end and
/// the scene has to go: SDL is process-wide and only one <c>App</c> may exist at a time, so a release that
/// waited out its patience for an answer nobody is going to write, and then threw, would leave the App behind
/// and every drawn scene after it in the process would fail to start.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class TreeReadLoadReleaseTests
{
    private const int Widgets = 100;
    private const int AreaWidth = 640;
    private const int AreaHeight = 240;

    // No input in this fixture's asks: the one ask each scene is released with is a read of the whole tree,
    // which is the ask the release used to wait out its patience for.
    private const int NoInputInThisManyAsks = 1_000;

    // Longer than the agent's thread takes to wake on the busiest machine, and only ever reached when it
    // never woke at all: a passing test never waits it out.
    private static readonly TimeSpan GiveUpOnTheAgentWaking = TimeSpan.FromSeconds(10);

    private string? _whatTheReleaseThrewWithADeadClock;
    private int _widgetsOfTheSceneAfterIt;
    private string? _whatTheReleaseThrewWithEveryCoreBusy;

    [OneTimeSetUp]
    public void ReleaseScenesWithAnAskLodged()
    {
        _whatTheReleaseThrewWithADeadClock = ReleaseASceneTheAgentCannotBeDrainedFrom();

        // Only one App may exist in a process at a time, so a scene starts here at all if the release above
        // let the first one's go even though it could not drain the agent.
        using (var afterIt = SceneOn(TimeProvider.System))
        {
            _widgetsOfTheSceneAfterIt = afterIt.WidgetCount;
        }

        _whatTheReleaseThrewWithEveryCoreBusy = ReleaseASceneWithNothingFreeToWakeTheAgentOn();
    }

    /// <summary>
    /// The release gives up on an agent it cannot drain - here because the scene's own clock has run past the
    /// 30 s it waits - and the scene still goes, which the scene started after it says.
    /// </summary>
    [Test]
    public void Dispose_WhenTheAgentCannotBeDrained_GivesUpOnItAndStillReleasesTheScene() =>
        Assert.That(
            _whatTheReleaseThrewWithADeadClock,
            Does.Contain("The agent was still reading the tree"),
            "what the release threw");

    [Test]
    public void AtSize_AfterASceneTheAgentCouldNotBeDrainedFrom_StartsASceneOfItsOwn() =>
        Assert.That(_widgetsOfTheSceneAfterIt, Is.EqualTo(Widgets), "the widgets the scene after it held");

    /// <summary>
    /// The review's probe: an ask lodged with nothing free to run the agent on, so the agent is still parked
    /// when the release stops it. The release has to end by itself; throwing here is the release waiting out
    /// its whole patience for an answer the stopped agent never writes.
    /// </summary>
    [Test]
    public void Dispose_WithAnAskLodgedAndEveryCoreBusy_ThrowsNothing() =>
        Assert.That(_whatTheReleaseThrewWithEveryCoreBusy, Is.Null, "what the release threw");

    private static string? ReleaseASceneTheAgentCannotBeDrainedFrom()
    {
        var clock = new AClockThatCanRunPastTheScenesPatience();
        var scene = SceneOn(clock);
        scene.BeforeTick();
        WaitUntilTheAgentIsWaitingForAFrame(scene);
        clock.RunPastTheScenesPatience();

        return WhatTheReleaseThrew(scene);
    }

    // The agent woken by the ask and holding it against the screen, waiting for a frame to serve it: from
    // there it cannot end on its own, so the release below really has an agent it cannot drain.
    private static void WaitUntilTheAgentIsWaitingForAFrame(TreeReadLoad scene)
    {
        var began = Stopwatch.GetTimestamp();
        while (!scene.AnAskIsWaitingForAFrame)
        {
            if (Stopwatch.GetElapsedTime(began) > GiveUpOnTheAgentWaking)
            {
                throw new TimeoutException("The agent never reached the screen with the ask a frame lodged.");
            }

            Thread.Yield();
        }
    }

    private static string? ReleaseASceneWithNothingFreeToWakeTheAgentOn()
    {
        var scene = SceneOn(TimeProvider.System);
        using var busy = new BusyCores();
        scene.BeforeTick();

        return WhatTheReleaseThrew(scene);
    }

    // The timeout the release throws when it gives up on the agent, which is the fixture's subject: it is
    // reported rather than left to escape, because a release that threw before it let SDL go would take every
    // drawn fixture after this one in the process down with it.
    private static string? WhatTheReleaseThrew(TreeReadLoad scene)
    {
        try
        {
            scene.Dispose();
            return null;
        }
        catch (TimeoutException problem)
        {
            return problem.Message;
        }
    }

    private static TreeReadLoad SceneOn(TimeProvider time) => TreeReadLoad.AtSize(
        time, Widgets, AreaWidth, AreaHeight, TreeReadLoad.ReadEveryFrame, NoInputInThisManyAsks);

    // The system clock until the test lets it go, after which every reading is a minute further on than the
    // one before. That is how the scene is given an agent it cannot drain inside the 30 s it waits for one,
    // without the test waiting half a minute to reach it.
    private sealed class AClockThatCanRunPastTheScenesPatience : TimeProvider
    {
        private static readonly long AMinute = Stopwatch.Frequency * 60;

        private long _ahead;
        private bool _running;

        public override long TimestampFrequency => Stopwatch.Frequency;

        public override long GetTimestamp() =>
            Stopwatch.GetTimestamp()
            + (Volatile.Read(ref _running) ? Interlocked.Add(ref _ahead, AMinute) : Interlocked.Read(ref _ahead));

        public void RunPastTheScenesPatience() => Volatile.Write(ref _running, true);
    }

    // Every core of this PC spinning for the length of a block. The release used to hang only when the agent
    // was not scheduled between the ask being lodged and the stop, which is a window that opens when there is
    // nothing free to run it on.
    private sealed class BusyCores : IDisposable
    {
        // Longer than a thread takes to be scheduled on the busiest machine, and only ever reached when the
        // runtime cannot start a thread at all: a passing test never waits it out.
        private static readonly TimeSpan GiveUpOnACore = TimeSpan.FromSeconds(10);

        private readonly Thread[] _cores = new Thread[Environment.ProcessorCount];
        private int _spinning;
        private bool _stop;

        public BusyCores()
        {
            for (var core = 0; core < _cores.Length; core++)
            {
                _cores[core] = new Thread(Spin) { IsBackground = true, Name = $"busy core {core}" };
                _cores[core].Start();
            }

            WaitUntilEveryCoreIsSpinning();
        }

        public void Dispose()
        {
            Volatile.Write(ref _stop, true);
            foreach (var core in _cores)
            {
                core.Join();
            }
        }

        private void Spin()
        {
            Interlocked.Increment(ref _spinning);
            while (!Volatile.Read(ref _stop))
            {
                // Spun and then given up, as a machine under real load does: cores held with nothing yielded
                // would starve the release itself for seconds, which is not what the probe is about.
                Thread.SpinWait(200);
                Thread.Yield();
            }
        }

        // Started is not running: a block that returned before its threads were on a core would leave the
        // cores free for exactly the window it is meant to close.
        private void WaitUntilEveryCoreIsSpinning()
        {
            var began = Stopwatch.GetTimestamp();
            while (Volatile.Read(ref _spinning) < _cores.Length)
            {
                if (Stopwatch.GetElapsedTime(began) > GiveUpOnACore)
                {
                    throw new TimeoutException(
                        FormattableString.Invariant(
                            $"Only {Volatile.Read(ref _spinning)} of the {_cores.Length} cores were spinning."));
                }

                Thread.Yield();
            }
        }
    }
}
