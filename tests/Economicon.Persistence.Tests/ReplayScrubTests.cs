// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Jumping a playback of a recording to a tick, forward and backward: the hash trail it leaves at the
/// recording's own checkpoints, the tick it has reached and the one it is going to while it runs, and what a
/// second jump does to the one in progress (work/m5-replay-scrubber/plan.json, T1).
/// </summary>
/// <remarks>
/// The recording is the <c>core-load</c> world at the size <see cref="CoreLoadRuns"/> records it at, which
/// plays in seconds, and it checkpoints every <see cref="CoreLoadRuns.CheckpointInterval"/> ticks. The scrub
/// plays on a thread of its own, so every test here asks it for a tick and then waits for it to stand there;
/// the tests about cancellation are the ones that read it while it runs.
/// </remarks>
[TestFixture]
internal sealed class ReplayScrubTests
{
    // Long enough that a jump over it is visible from another thread and holds several checkpoints, and
    // short enough for a test: 12 checkpoint intervals.
    private const int RecordedTicks = 1_200;

    // A tick deep inside a checkpoint interval, so the hash trail ends at the checkpoint before it.
    private const long BetweenTwoCheckpoints = 437;

    private const long TheCheckpointBefore = 400;

    // The jump the decision record states the cost of, from a tick near the start of the recording.
    private const long AThousandTicks = 1_000;

    // The end of that jump is slow, so a caller whose thread was put aside for most of it still sees it move.
    private const int TheLastTicksPlayedSlowly = 5;

    // Nothing here reads a sample; the samplers exist because a playback's world registers its series.
    private const int SamplesKept = 8;

    // Far enough past the tick the second jump asks for that a playback standing there was plainly playing
    // the first jump when the second arrived.
    private const long WellPastTheTickJumpedToSecond = 600;

    // How long a jump is given to get that far on a PC other agents are working on, before the test says it
    // never started. Generous: it is a deadline against a hang, not a budget.
    private const long SecondsToReachIt = 30;

    // A checkpoint far enough past the tick the first jump landed on that a playback publishing a trail
    // from another recording's checkpoints would be reading past the end of that list.
    private const long ACheckpointWellPastTheFirstJump = 900;

    // A second recording, for opening one while a jump of the first runs: another length, so that standing
    // before its first tick cannot be mistaken for standing in the one open before it.
    private const int ShorterRecordedTicks = 300;

    private readonly List<MetricSampler> _samplers = [];

    // Recorded once: a replay is read-only to every playback of it, as a bisect of two runs reads one twice
    // (RunDivergence), and recording it is the costliest part of a test here.
    private Replay _recorded = null!;
    private Replay _recordedShorter = null!;

    [OneTimeSetUp]
    public void RecordTheRuns()
    {
        _recorded = CoreLoadRuns.ReplayOf(RecordedTicks);
        _recordedShorter = CoreLoadRuns.ReplayOf(ShorterRecordedTicks);
    }

    [TearDown]
    public void DisposeTheSamplersThePlaybacksRegisteredInto()
    {
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        _samplers.Clear();
    }

    [Test]
    public void Open_ARecordingOfTheCoreLoad_StandsBeforeItsFirstTickWithNoHashTrailYet()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);

        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(-1), "nothing of the recording has been played yet");
            Assert.That(scrub.CheckpointTheTrailEndsAt, Is.EqualTo(-1), "and so no checkpoint was compared");
            Assert.That(scrub.Stop, Is.Null);
        });
    }

    [Test]
    public void LastTick_BeforeARecordingIsOpened_SaysThereIsNoneToJumpIn()
    {
        using var host = new SnapshotHost();
        using var scrub = new ReplayScrub(
            recording => ReplayedRun.Of(recording, CoreLoadRuns.TheLoadAndTheDemo, TheServicesOf(host)));

        Assert.That(scrub.LastTick, Is.EqualTo(ReplayScrub.BeforeTheFirstTick));
    }

    [Test]
    public void Open_ARecording_PublishesTheLastTickThatRecordingHolds()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);

        scrub.WaitUntilItStands();

        Assert.That(scrub.LastTick, Is.EqualTo(RecordedTicks - 1), "the furthest a jump may ask for");
    }

    [Test]
    public void Open_AShorterRecordingOverAnother_PublishesTheLastTickOfTheOneNowOpen()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.WaitUntilItStands();

        scrub.Open(_recordedShorter);
        scrub.WaitUntilItStands();

        Assert.That(scrub.LastTick, Is.EqualTo(ShorterRecordedTicks - 1));
    }

    [Test]
    public void JumpTo_TheLastTickOfTheRecording_MatchesTheRecordingsHashAtEveryCheckpointItPlayedThrough()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);

        scrub.JumpTo(RecordedTicks - 1);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Stop, Is.Null, "no checkpoint of the recording differed");
            Assert.That(scrub.Tick, Is.EqualTo(RecordedTicks - 1));
            Assert.That(
                scrub.CheckpointTheTrailEndsAt,
                Is.EqualTo(_recorded.Checkpoints[^1].Tick),
                "the trail ends at the recording's last checkpoint");
            Assert.That(scrub.HashThere, Is.EqualTo(_recorded.Checkpoints[^1].Hash));
        });
    }

    [Test]
    public void JumpTo_ATickAhead_PlaysOnAndMatchesTheRecordingAtTheCheckpointItPassed()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.JumpTo(CoreLoadRuns.CheckpointInterval);
        scrub.WaitUntilItStands();

        scrub.JumpTo(TheCheckpointBefore);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(TheCheckpointBefore));
            Assert.That(scrub.CheckpointTheTrailEndsAt, Is.EqualTo(TheCheckpointBefore));
            Assert.That(scrub.HashThere, Is.EqualTo(HashAt(TheCheckpointBefore)));
            Assert.That(scrub.Stop, Is.Null);
        });
    }

    [Test]
    public void JumpTo_ATickBehind_RebuildsFromTheRecordingAndMatchesItAtTheCheckpointItLandsOn()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.JumpTo(RecordedTicks - 1);
        scrub.WaitUntilItStands();

        scrub.JumpTo(TheCheckpointBefore);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(TheCheckpointBefore), "it went back to the earlier tick");
            Assert.That(scrub.CheckpointTheTrailEndsAt, Is.EqualTo(TheCheckpointBefore));
            Assert.That(
                scrub.HashThere,
                Is.EqualTo(HashAt(TheCheckpointBefore)),
                "the world was rebuilt from the recording and played up to that tick again");
            Assert.That(scrub.Stop, Is.Null);
        });
    }

    [Test]
    public void JumpTo_ATickBetweenTwoCheckpoints_SaysItsHashTrailEndsAtTheCheckpointBeforeIt()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);

        scrub.JumpTo(BetweenTwoCheckpoints);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(BetweenTwoCheckpoints), "it stands at the tick asked for");
            Assert.That(
                scrub.CheckpointTheTrailEndsAt,
                Is.EqualTo(TheCheckpointBefore),
                "and its hash trail ends at the last checkpoint it played through");
            Assert.That(scrub.HashThere, Is.EqualTo(HashAt(TheCheckpointBefore)));
        });
    }

    [Test]
    public void JumpTo_WhileAJumpRuns_LeavesTheCallerWaitingForNothingAndSaysWhereItIsGoing()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.JumpTo(RecordedTicks - 1);

        scrub.JumpTo(TheCheckpointBefore);

        Assert.That(scrub.GoingTo, Is.EqualTo(TheCheckpointBefore), "read without waiting for the jump");
    }

    [Test]
    public void JumpTo_WhileAJumpRuns_CancelsItAndStandsAtTheNewerTickWithTheRecordingsHashThere()
    {
        using var host = new SnapshotHost();
        using var pace = new TickPace();
        pace.SlowFrom(WellPastTheTickJumpedToSecond);
        using var scrub = TheScrubOf(host, _recorded, pace.TheLoadAndTheDemo);
        scrub.JumpTo(RecordedTicks - 1);
        WaitUntilItHasReached(scrub, WellPastTheTickJumpedToSecond);
        var underWay = scrub.Tick;

        scrub.JumpTo(TheCheckpointBefore);
        var furthest = TheFurthestTickSeenWhileItJumps(scrub, underWay);

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(TheCheckpointBefore), "it stands at the tick asked for second");
            Assert.That(scrub.HashThere, Is.EqualTo(HashAt(TheCheckpointBefore)));
            Assert.That(scrub.Stop, Is.Null);

            // Without this a scrub that played the first jump out and only then went back would pass: it
            // would stand at the same tick in the end, having re-simulated the whole recording on the way.
            Assert.That(
                furthest,
                Is.InRange(WellPastTheTickJumpedToSecond, RecordedTicks - 2),
                "the jump was under way and was abandoned rather than played out to its own tick first");
        });
    }

    [Test]
    public void Open_WhileAJumpRuns_CancelsItAndStandsBeforeTheNewRecordingsFirstTick()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.JumpTo(RecordedTicks - 1);

        scrub.Open(_recordedShorter);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(-1), "the jump it was running was abandoned");
            Assert.That(scrub.CheckpointTheTrailEndsAt, Is.EqualTo(-1));
        });
    }

    /// <summary>
    /// The tick a jump has reached is readable while it runs and moves on as it plays, which is what a panel
    /// draws progress from. The jump is this task's measured one, and what it cost on this machine goes
    /// beside the run so the decision record can be checked against it.
    /// </summary>
    [Test]
    public void JumpTo_AThousandTicks_MovesTheTickItHasReachedOnWhileTheCallerWatches()
    {
        using var host = new SnapshotHost();
        using var pace = new TickPace();
        pace.SlowFrom(AThousandTicks - TheLastTicksPlayedSlowly);
        using var scrub = TheScrubOf(host, _recorded, pace.TheLoadAndTheDemo);

        var watched = TheTicksSeenWhileJumpingTo(scrub, AThousandTicks);

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Tick, Is.EqualTo(AThousandTicks));
            Assert.That(
                watched.DistinctTicksSeen,
                Is.GreaterThan(1),
                "the tick it had reached was read more than once, without waiting, and had moved on");
            Assert.That(watched.Elapsed, Is.GreaterThan(TimeSpan.Zero));
        });
    }

    /// <summary>
    /// A tick the recording does not hold is answered rather than thrown on the scrub's own thread: the
    /// playback plays as far as the recording goes and says that is where it ends. A caller that asked for
    /// the jump between two frames is not there to catch anything, and a game drives the playback from its
    /// own interface and not only through the panel, which refuses such a tick itself
    /// (work/m5-replay-scrubber/plan.json, T9).
    /// </summary>
    [Test]
    public void JumpTo_ATickTheRecordingDoesNotHold_StandsAtItsLastTickAndSaysTheRecordingEndsThere()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.WaitUntilItStands();

        scrub.JumpTo(RecordedTicks);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Failure, Is.Null, "nothing faulted the scrub's own thread");
            Assert.That(scrub.Tick, Is.EqualTo(RecordedTicks - 1), "it played as far as the recording goes");
            Assert.That(scrub.Stop?.Tick, Is.EqualTo(RecordedTicks - 1), "and the stop is at that tick");
            Assert.That(
                scrub.Stop?.Reason,
                Does.Contain(RecordedTicks.ToString(CultureInfo.InvariantCulture))
                    .And.Contain((RecordedTicks - 1).ToString(CultureInfo.InvariantCulture)),
                "the stop names the tick asked for and the last one the recording holds");
        });
    }

    /// <summary>
    /// And a jump after one the recording could not answer lands, with the recording's own hash where it
    /// lands: nothing of the stop or of a failure before it stands over the playback afterwards.
    /// </summary>
    [Test]
    public void JumpTo_AfterATickTheRecordingDoesNotHold_LandsWithTheRecordingsHashThere()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, _recorded);
        scrub.JumpTo(RecordedTicks);
        scrub.WaitUntilItStands();

        scrub.JumpTo(BetweenTwoCheckpoints);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Failure, Is.Null, "no older failure stands over a jump that landed");
            Assert.That(scrub.Tick, Is.EqualTo(BetweenTwoCheckpoints));
            Assert.That(scrub.CheckpointTheTrailEndsAt, Is.EqualTo(TheCheckpointBefore));
            Assert.That(scrub.HashThere, Is.EqualTo(HashAt(TheCheckpointBefore)));
        });
    }

    /// <summary>
    /// A failure of the scrub's own thread does not latch: the order carried after it clears it, so a
    /// caller waiting for a playback that stands correctly somewhere else is not handed the failure of a
    /// jump that is long over (work/m5-replay-scrubber/plan.json, T9).
    /// </summary>
    [Test]
    public void WaitUntilItStands_AfterAnOrderCarriedOverAFailedOne_DoesNotRethrowTheOlderFailure()
    {
        using var host = new SnapshotHost();
        var builds = 0;
        using var scrub = new ReplayScrub(recording =>
            Interlocked.Increment(ref builds) == 1
                ? throw new InvalidOperationException("this world could not be built")
                : ReplayedRun.Of(recording, CoreLoadRuns.TheLoadAndTheDemo, TheServicesOf(host)));
        scrub.Open(_recorded);
        Assert.That(scrub.WaitUntilItStands, Throws.InvalidOperationException, "the build that failed");

        scrub.Open(_recorded);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Failure, Is.Null, "the order carried after it cleared the failure");
            Assert.That(scrub.WhyItFailed, Is.Null, "and the sentence a panel shows with it");
        });
    }

    /// <summary>
    /// What the scrub's thread failed with is published as a sentence as well as an exception, made once
    /// where it failed: a panel reading where the playback stands every frame shows it without building a
    /// string of its own on any frame (.claude/rules/performance.md).
    /// </summary>
    [Test]
    public void WhyItFailed_AfterABuildThatFailed_IsTheSentenceOfWhatItThrew()
    {
        using var scrub = new ReplayScrub(
            _ => throw new InvalidOperationException("this world could not be built"));

        scrub.Open(_recorded);
        Assert.That(scrub.WaitUntilItStands, Throws.InvalidOperationException);

        Assert.That(scrub.WhyItFailed, Is.EqualTo("this world could not be built"));
    }

    /// <summary>
    /// A recording whose world could not be built leaves the playback in the recording it had, whatever the
    /// build failed with and not only a recording this build cannot play at all: the hash trail a playback
    /// publishes is read off the recording open, so a trail of a recording whose world was never built
    /// would be of the wrong checkpoints (work/m5-replay-scrubber/plan.json, T9).
    /// </summary>
    [Test]
    public void JumpTo_AfterARecordingWhoseWorldCouldNotBeBuilt_GoesOnInTheRecordingItHad()
    {
        using var host = new SnapshotHost();
        using var scrub = new ReplayScrub(recording =>
            ReferenceEquals(recording, _recordedShorter)
                ? throw new InvalidOperationException("this world could not be built")
                : ReplayedRun.Of(recording, CoreLoadRuns.TheLoadAndTheDemo, TheServicesOf(host)));
        scrub.Open(_recorded);
        scrub.JumpTo(BetweenTwoCheckpoints);
        scrub.WaitUntilItStands();
        scrub.Open(_recordedShorter);
        Assert.That(scrub.WaitUntilItStands, Throws.InvalidOperationException, "the build that failed");

        scrub.JumpTo(ACheckpointWellPastTheFirstJump);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.LastTick, Is.EqualTo(RecordedTicks - 1), "the recording it had is still open");
            Assert.That(scrub.Tick, Is.EqualTo(ACheckpointWellPastTheFirstJump));
            Assert.That(scrub.CheckpointTheTrailEndsAt, Is.EqualTo(ACheckpointWellPastTheFirstJump));
            Assert.That(scrub.HashThere, Is.EqualTo(HashAt(ACheckpointWellPastTheFirstJump)));
        });
    }

    // The jump asked for, then the tick it has reached read over and over until it stands there: how many
    // different ticks that reading saw, and what the jump took.
    private static (int DistinctTicksSeen, TimeSpan Elapsed) TheTicksSeenWhileJumpingTo(
        ReplayScrub scrub, long tick)
    {
        var seen = new HashSet<long>();
        var started = Stopwatch.GetTimestamp();
        scrub.JumpTo(tick);
        while (scrub.Jumping)
        {
            _ = seen.Add(scrub.Tick);
        }

        var elapsed = Stopwatch.GetElapsedTime(started);
        scrub.WaitUntilItStands();
        _ = seen.Add(scrub.Tick);
        TestContext.Out.WriteLine(
            $"a jump of {tick} ticks of the core-load recording took {elapsed.TotalMilliseconds:F1} ms "
            + $"and was seen at {seen.Count} different ticks while it ran");
        return (seen.Count, elapsed);
    }

    // Waits for a jump to be well under way, so that the next order cancels a playback that is running and
    // not one still waiting to start: an order waiting replaces the one before it, which is the cheaper half
    // of cancelling and would hide a scrub that never looked at a newer order once it had begun playing.
    private static void WaitUntilItHasReached(ReplayScrub scrub, long tick)
    {
        var giveUpAt = Stopwatch.GetTimestamp() + (Stopwatch.Frequency * SecondsToReachIt);
        while (scrub.Tick < tick && Stopwatch.GetTimestamp() < giveUpAt)
        {
        }

        Assert.That(scrub.Tick, Is.GreaterThanOrEqualTo(tick), "the jump got under way within the time allowed");
    }

    // The furthest tick the playback was seen at while it carried the orders it has, read over and over from
    // this thread until it stands: how far the jump that was abandoned got before the newer one replaced it.
    // It starts at <paramref name="underWay"/>, the tick the abandoned jump was already standing at when the
    // newer order was given, because the newer order is now taken up within a tick or two of the jump
    // (ReplayScrub's gate handoff) and the playback can be standing at the tick asked for second before this
    // thread looks at all: the tick it had plainly reached is read where it is known and not guessed at here.
    private static long TheFurthestTickSeenWhileItJumps(ReplayScrub scrub, long underWay)
    {
        var furthest = underWay;
        while (scrub.Jumping)
        {
            furthest = Math.Max(furthest, scrub.Tick);
        }

        scrub.WaitUntilItStands();
        return Math.Max(furthest, scrub.Tick);
    }

    private ulong HashAt(long tick) =>
        _recorded.Checkpoints.Single(checkpoint => checkpoint.Tick == tick).Hash;

    private ReplayScrub TheScrubOf(
        SnapshotHost host, Replay replay, Func<NamespacedId, IModule?>? modules = null)
    {
        var scrub = new ReplayScrub(recording => ReplayedRun.Of(
            recording, modules ?? CoreLoadRuns.TheLoadAndTheDemo, TheServicesOf(host)));
        scrub.Open(replay);
        return scrub;
    }

    // Every playback the scrub builds gets a metric sampler of its own, because a world registers its series
    // into the sampler it is given and a sampler takes the series of one world alone. They are made on the
    // scrub's own thread and disposed here once it has been joined.
    private ReplayWorldHost TheServicesOf(SnapshotHost host)
    {
        var metrics = new MetricSampler(SamplesKept);
        _samplers.Add(metrics);
        return RecordedRuns.HostOf(host) with { Metrics = metrics };
    }
}
