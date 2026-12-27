// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What a run keeps of its late frames: the cause of the latest one and how many frames each cause took over
/// the budget, counted off the frames' own numbers with no clock in the test
/// (work/even-frames/goal.md, <i>A late frame says why</i>).
/// </summary>
[TestFixture]
public sealed class LateFramesTests
{
    // The budget every frame below is judged against, so each frame's numbers read as plain milliseconds
    // either side of it.
    private static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(10);

    [Test]
    public void FrameClosed_OverFramesOfSeveralCauses_CountsEachCauseAndNamesTheLatest()
    {
        var late = new LateFrames(Budget);

        late.FrameClosed(1, AFrameTheEngineWasSlowIn, slowest: null);
        late.FrameClosed(2, AFrameTheWindowHeldBack, slowest: null);
        late.FrameClosed(3, AFrameTheRuntimeCollectedIn, slowest: null);
        late.FrameClosed(4, AFrameTheWindowHeldBack, slowest: null);

        Assert.Multiple(() =>
        {
            Assert.That(late.Total, Is.EqualTo(4), "every frame over the budget");
            Assert.That(late.CountOf(LateFrameCause.WaitingForTheScreen), Is.EqualTo(2));
            Assert.That(late.CountOf(LateFrameCause.TheEnginesOwnWork), Is.EqualTo(1));
            Assert.That(late.CountOf(LateFrameCause.ACollectionByTheRuntime), Is.EqualTo(1));
            Assert.That(
                late.CountOf(LateFrameCause.NotExplained),
                Is.Zero,
                "and a cause no frame was put down to");
            Assert.That(late.LatestCause, Is.EqualTo(LateFrameCause.WaitingForTheScreen));
            Assert.That(late.LatestFrame, Is.EqualTo(4));
        });
    }

    [Test]
    public void FrameClosed_WithFramesInsideTheBudgetAfterALateOne_LeavesTheLatestLateFrameWhereItWas()
    {
        // The latest late frame is the reader's, not the latest frame's: a run that forgot it on the next
        // good frame would leave a tool reading a cause of NotLate between hitches, and the owner asks what
        // the late frames were, not what the newest frame was (goal.md, How the owner will check it).
        var late = new LateFrames(Budget);
        late.FrameClosed(7, AFrameTheRuntimeCollectedIn, slowest: null);

        late.FrameClosed(8, AFrameInsideTheBudget, slowest: null);
        late.FrameClosed(9, AFrameInsideTheBudget, slowest: null);

        Assert.Multiple(() =>
        {
            Assert.That(late.LatestCause, Is.EqualTo(LateFrameCause.ACollectionByTheRuntime));
            Assert.That(late.LatestFrame, Is.EqualTo(7));
            Assert.That(late.Total, Is.EqualTo(1), "and the frames inside the budget were not counted");
            Assert.That(late.CountOf(LateFrameCause.NotLate), Is.Zero, "a frame that met the budget is no cause");
        });
    }

    [Test]
    public void LateFrames_BeforeAnyFrameWentOverTheBudget_NamesNoCauseAndNoFrame()
    {
        var late = new LateFrames(Budget);

        Assert.Multiple(() =>
        {
            Assert.That(late.Budget, Is.EqualTo(Budget));
            Assert.That(late.Total, Is.Zero);
            Assert.That(late.LatestCause, Is.EqualTo(LateFrameCause.NotLate));
            Assert.That(late.LatestFrame, Is.Null, "so a reader tells no late frame from the first one");
        });
    }

    [TestCaseSource(nameof(EveryCauseTheEngineDeclares))]
    public void LateFrames_OfEveryCauseTheEngineDeclares_CountsItAndNamesIt(LateFrameCause cause)
    {
        // A cause added to the table without a place in the counting would be refused as if there were no
        // such cause, and the frame's JSON would leave its count out and write it as "unknown".
        var late = new LateFrames(Budget);

        Assert.That(late.CountOf(cause), Is.Zero, "the counting has a place for it");
        Assert.That(LateFrames.NameOf(cause), Is.Not.EqualTo("unknown"), "and a name a reader of the JSON knows");
    }

    [Test]
    public void CountOf_ACauseOutsideTheTable_IsRefused()
    {
        var late = new LateFrames(Budget);

        Assert.That(
            () => late.CountOf((LateFrameCause)99), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private static LateFrameCause[] EveryCauseTheEngineDeclares => Enum.GetValues<LateFrameCause>();

    private static FrameNumbers AFrameTheEngineWasSlowIn =>
        new(TimeSpan.FromMilliseconds(20),
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(19));

    private static FrameNumbers AFrameTheWindowHeldBack =>
        new(TimeSpan.FromMilliseconds(20),
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(12),
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(8));

    private static FrameNumbers AFrameTheRuntimeCollectedIn =>
        new(TimeSpan.FromMilliseconds(20),
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(12),
            TimeSpan.FromMilliseconds(8));

    private static FrameNumbers AFrameInsideTheBudget =>
        new(TimeSpan.FromMilliseconds(6),
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(6));
}
