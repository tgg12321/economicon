// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The hand-over with the sim on one thread and the reader on another, which is the case the design needs
/// (section 4.2) and the one ARM64's weaker memory ordering can break: no reader ever sees a half-written
/// publication, the ticks it takes never go backwards, the sim keeps publishing while the reader holds one,
/// and neither side waits. The run is small enough for the gate, so it runs on Windows x64, Linux x64 and
/// macOS ARM64 in CI on every push. <see cref="PublicationHandoverScaleTests"/> runs a longer one.
/// </summary>
public class PublicationHandoverThreadTests
{
    private const int Buffers = PublicationHandover<TickedRow>.MinimumBufferCount;
    private const int Rows = 8;
    private const int Publications = 100_000;
    private const int HeldTicks = 1_000;

    // Only to fail a hung test instead of blocking the gate: the hand-over itself never makes a side wait.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [Test]
    public void Handover_OverAHundredThousandPublications_HandsEveryReaderAWholePublicationInTickOrder()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);

        // The sim waits for the reader's first take before the run, so the two threads are certainly both
        // running over the rest of it however the machine schedules them. Nothing in the hand-over waits.
        using var firstTaken = new ManualResetEventSlim(initialState: false);
        var sim = new Thread(() =>
        {
            TickedPublication.Fill(handover, tick: 1, rows: Rows);
            firstTaken.Wait(Patience);
            for (var tick = 2L; tick <= Publications; tick++)
            {
                TickedPublication.Fill(handover, tick, rows: Rows);
            }
        })
        { IsBackground = true, Name = "sim" };

        sim.Start();
        var took = TakeOne(handover, out var first);
        var firstWasWhole = TickedPublication.IsWhole(first);
        handover.Release();
        firstTaken.Set();
        var trail = TakenTrail.Take(handover, until: Publications);
        var stopped = sim.Join(Patience);

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{Publications} publications, {trail.Takes + 1} takes"));
        Assert.Multiple(() =>
        {
            Assert.That(took, Is.True);
            Assert.That(firstWasWhole, Is.True);
            Assert.That(stopped, Is.True, "the sim thread finished publishing");
            Assert.That(trail.Torn, Is.Zero, "no take saw rows from more than one publication");
            Assert.That(trail.Backwards, Is.Zero, "the ticks a reader takes never go backwards");
            Assert.That(
                trail.Last,
                Is.EqualTo(Publications),
                "the take after the sim stopped gave its last publication");
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    [Test]
    public void Handover_WhileTheReaderHoldsOnePublicationForAThousandTicks_PublishesEveryTickAndKeepsItsRows()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, Rows);
        using var held = new ManualResetEventSlim(initialState: false);
        using var published = new ManualResetEventSlim(initialState: false);
        var sim = new Thread(() =>
        {
            TickedPublication.Fill(handover, tick: 1, rows: Rows);
            held.Wait(Patience);
            for (var tick = 2L; tick <= HeldTicks + 1; tick++)
            {
                TickedPublication.Fill(handover, tick, rows: Rows);
            }

            published.Set();
        })
        { IsBackground = true, Name = "sim" };

        sim.Start();
        var took = TakeOne(handover, out var publication);
        var heldTick = publication.Tick;
        held.Set();
        var keptWhileTheSimPublished = published.Wait(Patience) && TickedPublication.IsWhole(publication);
        handover.Release();
        var next = TakeOne(handover, out var newest);
        var newestTick = newest.Tick;

        Assert.Multiple(() =>
        {
            Assert.That(took, Is.True);
            Assert.That(heldTick, Is.EqualTo(1));
            Assert.That(keptWhileTheSimPublished, Is.True, "the sim may not write the buffer a reader holds");
            Assert.That(next, Is.True);
            Assert.That(newestTick, Is.EqualTo(HeldTicks + 1), "the next take gives the newest publication");
            Assert.That(handover.SimWaits, Is.Zero, "the sim published every tick without waiting for the reader");
            Assert.That(handover.ReaderWaits, Is.Zero);
        });

        Assert.That(sim.Join(Patience), Is.True);
    }

    // For a test that wants exactly one publication: a reader of its own would not loop, but the test has to
    // let the sim thread get there first.
    private static bool TakeOne(PublicationHandover<TickedRow> handover, out PublishedRows<TickedRow> publication)
    {
        var until = DateTime.UtcNow + Patience;
        while (!handover.TryTake(out publication))
        {
            if (DateTime.UtcNow > until)
            {
                return false;
            }
        }

        return true;
    }

}
