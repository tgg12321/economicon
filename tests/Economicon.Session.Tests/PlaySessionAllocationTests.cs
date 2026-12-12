// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Persistence.Tests;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// A tick inside a session allocates nothing, on the thread that runs it or on any worker its systems hand
/// chunks to: submitting a command, sending it over the loopback, gathering the tick's turn, delivering it and
/// applying it. Every tick of every run takes this path (principle 6), so a byte here is a byte a tick of a
/// game would allocate - a collection during play, which is the hitch the performance rule forbids.
/// </summary>
// Allocation.MeasureEveryThread and WorkerBytes each count single threads, so nothing else may run beside
// this fixture.
[NonParallelizable]
public class PlaySessionAllocationTests
{
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;
    private const int Slots = OrdersModule.Rows;

    // The worlds these tests build run their systems on one thread (WorldHost).
    private const int Threads = 1;

    [Test]
    public void TryAdvance_OfATickWithNoCommandsAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker()
    {
        using var host = new WorldHost();
        var workers = new WorkerBytes(host.Jobs, Threads);
        var session = Plays.Loopback(host.Build(new OrdersModule()), Slots);
        var ticksRun = 0;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks,
            MeasuredTicks,
            _ => ticksRun += session.TryAdvance() ? 1 : 0,
            workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Nothing was skipped: every run had its turn and ran its tick.
            Assert.That(ticksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
        });
    }

    [Test]
    public void TryAdvance_OfATickWithACommandFromEverySlotAfterWarmUp_AllocatesNothingOnAnyThread()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        var workers = new WorkerBytes(host.Jobs, Threads);
        var session = Plays.Loopback(host.Build(orders), Slots);

        // Written once: what a tick costs is what the session does with the bytes, not the making of them.
        var payloads = PayloadForEverySlot();
        var ticksRun = 0;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks,
            MeasuredTicks,
            _ =>
            {
                for (var slot = 0; slot < Slots; slot++)
                {
                    session.Submit(slot, Plays.PostType, payloads[slot]);
                }

                ticksRun += session.TryAdvance() ? 1 : 0;
            },
            workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // The commands were applied, not dropped: every slot's row holds the digits of its own commands,
            // and every slot sent one command a tick.
            Assert.That(ticksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(orders.Amount, Has.All.Not.Zero);
            Assert.That(session.NextSequenceFor(Slots - 1), Is.EqualTo(ticksRun));
        });
    }

    [Test]
    public void TryAdvance_OfATickWhoseCommandsTheLogRecordsAfterWarmUp_AllocatesNothingOnAnyThread()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        var workers = new WorkerBytes(host.Jobs, Threads);
        var into = new CountedBytes();
        using var log = Plays.LogWriter(into);
        var session = Plays.Loopback(host.Build(orders), Slots, commandLog: log);
        var payloads = PayloadForEverySlot();
        var ticksRun = 0;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks,
            MeasuredTicks,
            _ =>
            {
                for (var slot = 0; slot < Slots; slot++)
                {
                    session.Submit(slot, Plays.PostType, payloads[slot]);
                }

                ticksRun += session.TryAdvance() ? 1 : 0;
            },
            workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Every command of every tick was recorded, and the records reached the stream as the run went
            // on rather than piling up in the writer: the flushes are inside what was measured.
            Assert.That(ticksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(log.RecordedCommandCount, Is.EqualTo((long)ticksRun * Slots));
            Assert.That(into.WriteCount, Is.GreaterThan(1));
        });
    }

    // The first tick of a session is a tick too, and it is the first tick of every world of every run
    // (ScenarioRun): a buffer a session grows into on that tick is a collection in the opening second of a
    // game. Measured by hand, because Allocation.Measure warms up on the session it then measures and so
    // never sees a session's first tick; a session of its own is played first, so what is counted here is
    // the tick and not the compiling of this path.
    [Test]
    public void TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt()
    {
        using var host = new WorldHost();
        var world = host.Build(new OrdersModule());
        Plays.Run(Plays.Loopback(world, Slots), ticks: 1);
        var measured = Plays.Loopback(world, Slots);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var ran = measured.TryAdvance();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(ran, Is.True);
        });
    }

    // One order for each slot, each to that slot's own row of the ledger, with an amount the action accepts.
    private static byte[][] PayloadForEverySlot()
    {
        var payloads = new byte[Slots][];
        for (var slot = 0; slot < Slots; slot++)
        {
            payloads[slot] = Plays.PayloadOf(new Order(Row: slot, Amount: slot + 1));
        }

        return payloads;
    }
}
