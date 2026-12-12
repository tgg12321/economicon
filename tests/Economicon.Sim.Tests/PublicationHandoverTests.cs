// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The hand-over of a finished publication from the sim thread to a reader on another thread (design section
/// 4.2), seen from one thread: what a reader gets before anything is published, what each take gives it, what
/// the sim may publish while a reader holds a publication, and that neither side waits or allocates.
/// <see cref="PublicationHandoverThreadTests"/> runs the two sides on two threads.
/// </summary>
public class PublicationHandoverTests
{
    private const int Buffers = PublicationHandover<TickedRow>.MinimumBufferCount;
    private const int Rows = 4;
    private const int HeldTicks = 1_000;

    [Test]
    public void Constructor_FewerBuffersThanTheSchemeNeeds_FailsNamingTheMinimum()
    {
        var failure = Assert.Throws<ArgumentOutOfRangeException>(
            () => new PublicationHandover<TickedRow>(bufferCount: Buffers - 1, rowCapacity: Rows));

        Assert.That(failure!.Message, Does.Contain("3").And.Contain("buffers"));
    }

    [Test]
    public void TryTake_BeforeAnythingIsPublished_ReportsNothingYet()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);

        Assert.That(handover.TryTake(out var publication), Is.False);
        Assert.That(publication.Rows.IsEmpty, Is.True, "nothing yet is not a publication of no rows on tick 0");
        Assert.That(publication.Tick, Is.EqualTo(PublicationHandover<TickedRow>.NothingPublished));
    }

    [Test]
    public void TryTake_AfterOnePublication_GivesItsTickAndEveryRowOfIt()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);
        TickedPublication.Fill(handover, tick: 7, rows: Rows);

        var taken = handover.TryTake(out var publication);

        Assert.That(taken, Is.True);
        Assert.That(publication.Tick, Is.EqualTo(7));
        Assert.That(publication.Rows.ToArray(), Is.EqualTo(TickedPublication.Rows(7, Rows)));
    }

    // With more buffers than the scheme needs, the sim fills them in turn, so the queue it takes them from
    // wraps here where three buffers never make it.
    [TestCase(Buffers)]
    [TestCase(Buffers + 2)]
    public void TryTake_AfterSeveralPublications_GivesTheNewestAndNoOlderOne(int buffers)
    {
        var handover = new PublicationHandover<TickedRow>(buffers, Rows);
        TickedPublication.Fill(handover, tick: 1, rows: Rows);
        TickedPublication.Fill(handover, tick: 2, rows: Rows);
        TickedPublication.Fill(handover, tick: 3, rows: Rows);

        handover.TryTake(out var publication);

        Assert.That(publication.Tick, Is.EqualTo(3));
        Assert.That(publication.Rows.ToArray(), Is.EqualTo(TickedPublication.Rows(3, Rows)));
    }

    [Test]
    public void TryTake_WithNothingPublishedSinceTheLastTake_ReportsNothingYet()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);
        TickedPublication.Fill(handover, tick: 1, rows: Rows);
        handover.TryTake(out _);
        handover.Release();

        Assert.That(handover.TryTake(out _), Is.False, "the tick a reader took once is not handed over twice");
    }

    [Test]
    public void TryTake_WhileStillHoldingThePublicationItTook_FailsSayingToReleaseItFirst()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);
        TickedPublication.Fill(handover, tick: 1, rows: Rows);
        handover.TryTake(out _);
        TickedPublication.Fill(handover, tick: 2, rows: Rows);

        var failure = Assert.Throws<InvalidOperationException>(() => handover.TryTake(out _));

        Assert.That(failure!.Message, Does.Contain("release"));
    }

    [TestCase(Buffers)]
    [TestCase(Buffers + 2)]
    public void Publish_WhileTheReaderHoldsAPublicationForAThousandTicks_PublishesEveryTickAndLeavesItsRows(
        int buffers)
    {
        var handover = new PublicationHandover<TickedRow>(buffers, Rows);
        TickedPublication.Fill(handover, tick: 1, rows: Rows);
        handover.TryTake(out var held);

        for (var tick = 2; tick <= HeldTicks + 1; tick++)
        {
            TickedPublication.Fill(handover, tick, rows: Rows);
        }

        Assert.That(
            held.Rows.ToArray(),
            Is.EqualTo(TickedPublication.Rows(1, Rows)),
            "the sim may not write the buffer a reader holds");
        Assert.That(handover.SimWaits, Is.Zero);
        handover.Release();
        handover.TryTake(out var publication);
        Assert.That(publication.Tick, Is.EqualTo(HeldTicks + 1), "the next take gives the newest publication");
        Assert.That(handover.ReaderWaits, Is.Zero);
    }

    [Test]
    public void Publish_WithATickTheHandoverHasAlreadyPublished_FailsNamingBothTicks()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);
        TickedPublication.Fill(handover, tick: 5, rows: Rows);

        var failure = Assert.Throws<ArgumentOutOfRangeException>(() => handover.Publish(tick: 5, rowCount: Rows));

        Assert.That(failure!.Message, Does.Contain("5"));
    }

    [Test]
    public void Publish_WithMoreRowsThanTheBuffersHold_FailsNamingTheCapacity()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);

        var failure = Assert.Throws<ArgumentOutOfRangeException>(() => handover.Publish(tick: 1, rowCount: Rows + 1));

        Assert.That(failure!.Message, Does.Contain("4"));
    }

    // The sim thread and the frame both run this every tick and every frame, so neither may allocate
    // (performance rule). Both sides run here on one thread, which is what Allocation.Measure can count.
    [Test]
    [NonParallelizable]
    public void PublishTakeAndRelease_AfterWarmUp_AllocateNothing()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);

        var bytes = Allocation.Measure(warmUpRuns: 8, measuredRuns: 64, run =>
        {
            TickedPublication.Fill(handover, run + 1, rows: Rows);
            handover.TryTake(out _);
            handover.Release();
        });

        Assert.That(bytes, Is.Zero);
    }
}
