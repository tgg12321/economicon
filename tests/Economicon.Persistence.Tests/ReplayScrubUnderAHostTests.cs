// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Core;
using Economicon.DevTools;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A game host whose simulation is a playback of a recording: the tools' own time controls over it, a command
/// submitted to it refused, a jump that leaves the frame going on, and the world a backward jump now holds
/// answering the host's state hash and its state queries (work/m5-replay-scrubber/plan.json, T3).
/// </summary>
[TestFixture]
internal sealed class ReplayScrubUnderAHostTests
{
    // The trade recording these tests play: long enough for several of its checkpoints, which fall every
    // RecordedRuns.CheckpointInterval ticks, and for a jump forward and back between them.
    private const int Ticks = 10;

    private const long TheLastTick = Ticks - 1;

    // Two checkpoint ticks of that recording, one well past the other, so a jump backward lands on a world
    // whose state is plainly not the one the jump forward left.
    private const long ACheckpointLate = 8;
    private const long ACheckpointEarly = 2;

    // The ledger row the recording posts to on every tick, and the field of it that holds what was posted.
    private const int TheRowPostedTo = 0;
    private const int TheFieldPostedTo = 0;

    // A command of the tools' own making, submitted to a playback that must refuse it.
    private const long AmountNoTickPosted = 777;

    // What the fastest speed the tools offer means in ticks a second (src/Economicon.DevTools/TimeControls.cs).
    private const int TicksPerSecondAtTheFastestSpeed = 80;

    // The recording whose checkpoint at tick 2 holds a hash the playback does not reach, for the stop that
    // must leave the host running (work/m5-replay-scrubber/plan.json, T2).
    private const long TheCheckpointThatDiffers = 2;

    // The core-load recording, which plays long enough for a jump over it to be watched from the frame.
    private const int CoreLoadTicks = 1_200;
    private const long AThousandTicks = 1_000;

    // What the frame has to show while that jump runs: a progress reading that moved this many times, and no
    // single frame anywhere near as long as the jump. A frame that waited on the jump would be most of the
    // jump's own length and would leave one or two readings, so a third is a true line between a wait and the
    // worst hitch a PC other agents are working on can hand a frame.
    private const int TicksTheFrameMustSee = 20;
    private const int TheJumpIsThisManyTimesTheLongestFrame = 3;

    // Frames before the jump, so that the longest frame measured is not the renderer's first.
    private const int WarmedFrames = 30;

    // A tick far enough into that jump that it is plainly running.
    private const long TicksIntoTheJump = 100;

    // How many state hashes are asked for while that jump runs: enough that the world is read over and over
    // while the scrub's own thread ticks it.
    private const int HashesTakenMidJump = 5;

    // How many of them must come back before the jump lands for the test to have seen what it is after. Not
    // all five: how many round trips of the host's one state channel fit inside a jump of a thousand
    // core-load ticks is the PC's business and not the engine's - on a PC other agents are working on a round
    // trip costs about 250 of those ticks, so the last of the five are asked once the jump has already landed
    // and say nothing at all about reading the world between two of its ticks. A host that waited for the
    // whole jump would bring back none of them (work/m5-replay-scrubber/questions.md, Q1).
    private const int HashesThatMustComeBackMidJump = 3;

    // What the host answers once the jump has landed, which is the tick it would run next: the hashes below
    // are each of a tick the jump was still passing through, so none of them is this.
    private const long TheTickTheJumpLandsOn = AThousandTicks + 1;

    // The action a view model submits its command under, which the tools map to the recording's own command
    // type: a playback must refuse it whatever it is called.
    private static readonly NamespacedId TheToolsOwnAction = new("a:post-from-the-tools");

    private Replay _coreLoad = null!;

    [OneTimeSetUp]
    public void RecordTheCoreLoad()
    {
        _coreLoad = CoreLoadRuns.ReplayOf(CoreLoadTicks);
    }

    [Test]
    public void StepOneTick_OverAPlaybackHeldAtATick_PlaysExactlyOneTickOfTheRecording()
    {
        using var driven = TheTradeRunUnderAHost(RecordedRuns.ReplayOf(Ticks));
        driven.Hold();
        Assert.That(driven.Controls.AnsweredAt, Is.Zero, "the host stands before the recording's first tick");

        driven.StepOneTick();

        Assert.Multiple(() =>
        {
            Assert.That(driven.Scrub.Tick, Is.Zero, "the playback played the recording's first tick");
            Assert.That(driven.Controls.AnsweredAt, Is.EqualTo(1), "the step answered at the recording's next tick");
        });
    }

    [Test]
    public void Resume_OverAPlayback_PlaysTheRecordingOnAndHoldsAtItsOwnTick()
    {
        using var driven = TheTradeRunUnderAHost(RecordedRuns.ReplayOf(Ticks));
        driven.Hold();

        driven.GoOn();
        driven.FramesUntilItHasPlayed(ACheckpointEarly);
        driven.Hold();

        Assert.That(
            driven.Controls.AnsweredAt,
            Is.EqualTo(driven.Scrub.NextTick),
            "the hold answered at the recording's own next tick");
    }

    [Test]
    public void AStepAtTheRecordingsLastTick_PlaysNoTickPastItAndLeavesTheHostRunning()
    {
        using var driven = TheTradeRunUnderAHost(RecordedRuns.ReplayOf(Ticks));
        driven.Hold();
        driven.GoOn();
        driven.FramesUntilItHasPlayed(TheLastTick);
        driven.Hold();

        driven.StepOneTick();

        Assert.Multiple(() =>
        {
            Assert.That(driven.Scrub.Tick, Is.EqualTo(TheLastTick), "the playback played no tick past the last");
            Assert.That(driven.Scrub.Failure, Is.Null, "nothing asked the recording for a tick it does not hold");
            Assert.That(driven.Controls.AnsweredAt, Is.EqualTo(Ticks), "the step answered at the recording's end");
        });
    }

    [Test]
    public void StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks()
    {
        using var driven = TheCoreLoadUnderAHost();
        driven.Hold();
        driven.Scrub.JumpTo(AThousandTicks);
        driven.FramesUntilItHasPlayed(TicksIntoTheJump);

        var answered = TheTicksTheHashesAnsweredWhileItRan(driven, HashesTakenMidJump);

        driven.Scrub.WaitUntilItStands();
        TestContext.Out.WriteLine($"answered mid-jump at: {string.Join(", ", answered)}");
        Assert.Multiple(() =>
        {
            Assert.That(
                answered,
                Has.Count.AtLeast(HashesThatMustComeBackMidJump),
                "the host answered the world over and over while the jump was still running");
            Assert.That(
                answered,
                Is.All.LessThan(TheTickTheJumpLandsOn),
                "each of them between two of the jump's ticks and not once it had landed");
        });
    }

    [Test]
    public void ChangeSpeedTo_OverAPlaybackThatIsRunning_IsAnsweredAtTheRecordingsOwnTick()
    {
        using var driven = TheTradeRunUnderAHost(RecordedRuns.ReplayOf(Ticks));
        driven.Hold();
        driven.GoOn();

        driven.ChangeSpeedTo(TimeControls.FastestSpeed);

        Assert.Multiple(() =>
        {
            Assert.That(driven.Controls.TicksPerSecond, Is.EqualTo(TicksPerSecondAtTheFastestSpeed), "the fastest speed the tools offer");
            Assert.That(
                driven.Controls.AnsweredAt,
                Is.InRange(0, driven.Scrub.NextTick),
                "the speed was answered at a tick of the recording and not of some other count");
        });
    }

    [Test]
    public void AHostOrderSubmittedToAPlayback_IsRefusedAndLeavesTheRecordingsOwnHashStanding()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks);
        using var driven = TheTradeRunUnderAHost(recorded);
        driven.Hold();
        driven.JumpTo(ACheckpointEarly);

        driven.Host.QueueOrder(slot: 0, TradeModule.PostId, ThePostingOf(AmountNoTickPosted));
        driven.FramesUntilACommandIsRefused();
        TestContext.Out.WriteLine(driven.Scrub.CommandRefusal);

        Assert.Multiple(() =>
        {
            Assert.That(driven.Scrub.CommandsRefused, Is.EqualTo(1));
            Assert.That(driven.Scrub.CommandRefusal, Does.Contain(TradeModule.PostId.ToString()));
            Assert.That(driven.Scrub.CommandRefusal, Does.Contain("recording"));
            Assert.That(driven.StateHash(), Is.EqualTo((ACheckpointEarly + 1, HashOf(recorded, ACheckpointEarly))));
        });
    }

    [Test]
    public void AViewModelsCommandSubmittedToAPlayback_IsRefusedAndTheRecordingsOwnCommandsPlayOn()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks);
        using var driven = TheTradeRunUnderAHost(recorded);
        driven.Hold();
        driven.JumpTo(ACheckpointEarly);
        driven.Host.Commands.Add(
            TheToolsOwnAction, TradeModule.PostId, payload => Posting.Write(payload, ThePosting));

        driven.Host.Commands.Submit(TheToolsOwnAction);
        driven.FramesUntilACommandIsRefused();
        driven.JumpTo(ACheckpointLate);

        Assert.Multiple(() =>
        {
            Assert.That(driven.Scrub.CommandsRefused, Is.EqualTo(1));
            Assert.That(driven.Scrub.CommandRefusal, Does.Contain(TradeModule.PostId.ToString()));
            Assert.That(
                driven.StateHash(),
                Is.EqualTo((ACheckpointLate + 1, HashOf(recorded, ACheckpointLate))),
                "the ticks after the refusal played the commands the recording logged");
        });
    }

    [Test]
    public void AJumpOfAThousandTicks_LeavesEveryFrameGoingOnWithTheProgressItHasMade()
    {
        using var driven = TheCoreLoadUnderAHost();
        driven.Hold();
        for (var frame = 0; frame < WarmedFrames; frame++)
        {
            driven.Frame();
        }

        var watched = TheFramesRunWhileItJumpsTo(driven, AThousandTicks);

        Assert.Multiple(() =>
        {
            Assert.That(watched.TicksSeen, Is.GreaterThanOrEqualTo(TicksTheFrameMustSee),
                "the frame read the progress of the jump over and over");
            Assert.That(
                watched.LongestFrame * TheJumpIsThisManyTimesTheLongestFrame,
                Is.LessThan(watched.Elapsed),
                "no frame waited on the jump");
            Assert.That(driven.Scrub.Tick, Is.EqualTo(AThousandTicks), "the jump arrived");
        });
    }

    [Test]
    public void AJumpBackward_AnswersTheHostsStateHashFromTheWorldThePlaybackNowHolds()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks);
        using var driven = TheTradeRunUnderAHost(recorded);
        driven.Hold();
        driven.JumpTo(ACheckpointLate);
        var late = driven.StateHash();

        driven.JumpTo(ACheckpointEarly);

        Assert.Multiple(() =>
        {
            Assert.That(late, Is.EqualTo((ACheckpointLate + 1, HashOf(recorded, ACheckpointLate))));
            Assert.That(driven.StateHash(), Is.EqualTo((ACheckpointEarly + 1, HashOf(recorded, ACheckpointEarly))));
        });
    }

    [Test]
    public void AJumpBackward_AnswersTheHostsStateQueryFromTheWorldThePlaybackNowHolds()
    {
        using var driven = TheTradeRunUnderAHost(RecordedRuns.ReplayOf(Ticks));
        driven.Hold();
        driven.JumpTo(ACheckpointLate);
        var late = driven.StateAnswer(ThePostedAmount);

        driven.JumpTo(ACheckpointEarly);
        var early = driven.StateAnswer(ThePostedAmount);
        TestContext.Out.WriteLine($"at tick {late.Tick}: {late.Answer}");
        TestContext.Out.WriteLine($"after a jump back, at tick {early.Tick}: {early.Answer}");

        Assert.Multiple(() =>
        {
            Assert.That(late.Tick, Is.EqualTo(ACheckpointLate + 1));
            Assert.That(late.Answer, Does.Contain(TheLedgerHolding(ACheckpointLate)));
            Assert.That(early.Tick, Is.EqualTo(ACheckpointEarly + 1));
            Assert.That(
                early.Answer,
                Does.Contain(TheLedgerHolding(ACheckpointEarly))
                    .And.Not.Contain(TheLedgerHolding(ACheckpointLate)),
                "the answer is of the world the playback now holds");
        });
    }

    [Test]
    public void APlaybackStoppedAtACheckpointThatDiffers_LeavesTheHostAnsweringItsControls()
    {
        using var driven = TheTradeRunUnderAHost(
            RecordedRuns.ReplayOf(Ticks, changedAt: TheCheckpointThatDiffers));
        driven.Hold();

        driven.JumpTo(TheLastTick);

        Assert.Multiple(() =>
        {
            Assert.That(driven.Scrub.Stop?.Tick, Is.EqualTo(TheCheckpointThatDiffers));
            Assert.That(driven.Scrub.Stop?.Reason, Does.Contain("stopped"));
        });

        driven.StepOneTick();
        driven.GoOn();
        driven.Hold();

        Assert.Multiple(() =>
        {
            Assert.That(
                driven.Controls.AnsweredAt,
                Is.EqualTo(TheCheckpointThatDiffers + 1),
                "the controls answer at the tick the playback stopped at and run no tick past it");
            Assert.That(driven.Scrub.Tick, Is.EqualTo(TheCheckpointThatDiffers));
            Assert.That(driven.StateHash().Tick, Is.EqualTo(TheCheckpointThatDiffers + 1));
        });
    }

    // The tick each frame saw the jump at while it ran, how long the jump took and the longest single frame
    // of it: a frame that waited on the re-simulation would be as long as the rest of the jump.
    private static (int TicksSeen, TimeSpan LongestFrame, TimeSpan Elapsed) TheFramesRunWhileItJumpsTo(
        PlaybackUnderAHost driven, long tick)
    {
        var seen = new HashSet<long>();
        var longest = TimeSpan.Zero;
        var started = Stopwatch.GetTimestamp();
        driven.Scrub.JumpTo(tick);
        while (driven.Scrub.Jumping)
        {
            var frame = Stopwatch.GetTimestamp();
            driven.Frame();
            longest = TimeSpan.FromTicks(Math.Max(longest.Ticks, Stopwatch.GetElapsedTime(frame).Ticks));
            _ = seen.Add(driven.Scrub.Tick);
        }

        var elapsed = Stopwatch.GetElapsedTime(started);
        driven.Scrub.WaitUntilItStands();
        TestContext.Out.WriteLine(
            $"a jump of {tick} ticks took {elapsed.TotalMilliseconds:F1} ms, over which the frame ran "
            + $"{seen.Count} different progress readings and its longest frame was "
            + $"{longest.TotalMilliseconds:F2} ms");
        return (seen.Count, longest, elapsed);
    }

    // The host asked for its state hash over and over while the jump runs, and the tick each answer was of:
    // the scrub's own thread is ticking the world throughout, so every one of these reads it between two of
    // its ticks.
    // The ticks of the hashes that came back while the jump was still running, which are the ones that say
    // the world was read between two of its ticks. One that came back after it had landed is a round trip the
    // jump outran, so it is left out rather than counted against the host: what it answers is the world the
    // jump left, read after it, which other tests of this file are about.
    private static List<long> TheTicksTheHashesAnsweredWhileItRan(PlaybackUnderAHost driven, int times)
    {
        var ticks = new List<long>(times);
        for (var taken = 0; taken < times; taken++)
        {
            var answered = driven.StateHash().Tick;
            if (driven.Scrub.Jumping)
            {
                ticks.Add(answered);
            }
        }

        return ticks;
    }

    private static ulong HashOf(Replay recorded, long tick) =>
        recorded.Checkpoints.Single(checkpoint => checkpoint.Tick == tick).Hash;

    // What the ledger holds once the recording has played up to that tick: every tick of it posts its own
    // number plus one and the posting action adds to the row (RecordedRuns.Recorded, PostingAction).
    private static string TheLedgerHolding(long tick) =>
        string.Create(CultureInfo.InvariantCulture, $"\"value\":{(tick + 1) * (tick + 2) / 2}");

    private static byte[] ThePostingOf(long amount)
    {
        var payload = new ByteWriter(limit: SnapshotHost.CommandPayloadByteLimit);
        Posting.Write(payload, new Posting(TheRowPostedTo, amount));
        return payload.Written.ToArray();
    }

    private static Posting ThePosting => new(TheRowPostedTo, AmountNoTickPosted);

    private static StateQuery ThePostedAmount =>
        StateQuery.OfAField(TradeModule.LedgerId, TheRowPostedTo, TheFieldPostedTo);

    private static PlaybackUnderAHost TheTradeRunUnderAHost(Replay recording) =>
        new(recording, RecordedRuns.TheTradeModule);

    private PlaybackUnderAHost TheCoreLoadUnderAHost() =>
        new(_coreLoad, CoreLoadRuns.TheLoadAndTheDemo);
}
