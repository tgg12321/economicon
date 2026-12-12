// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a save costs the sim thread: nothing (work/m2-snapshots/goal.md, "Pooled buffers"). The copy goes
/// into the pooled snapshots the writer was built with, and neither taking one nor being refused one
/// allocates on the thread the world ticks on or on the pool's tick workers.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else NUnit starts may run beside this fixture.
[NonParallelizable]
public class BackgroundSaveAllocationTests
{
    private const int ChunkBytes = 64;
    private const int Threads = 8;
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 20;
    private const int FewTicks = 4;

    /// <summary>
    /// A pooled copy for every run, so no run is refused however busy the PC is and the host's thread gets
    /// to writing them: the thread the world ticks on and the eight tick workers may be running flat out
    /// while the host's thread waits for a core, and this measurement is of the sim thread's own bytes.
    /// </summary>
    private const int PooledCopies = WarmUpRuns + MeasuredRuns;

    [Test]
    public void TrySave_AfterWarmUp_AllocatesNothingOnTheSimThreadOrTheTickWorkers()
    {
        using var host = new SnapshotHost(Threads);
        var world = host.Build(new TradeModule());
        Advance(world, FewTicks);

        // After the ticks: the pooled copies take their buffers from the world as it stands, which is what
        // a host does before the ticks it autosaves through, and the measured copies then grow nothing.
        using var writer = new SnapshotWriter(world, PooledCopies, ChunkBytes);
        using var saving = new SavingThread(writer);

        var allocated = Allocation.MeasureEveryThread(
            WarmUpRuns, MeasuredRuns, _ => Taken(writer), host.Workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "bytes on the thread the world ticks on");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "bytes on the tick workers");
            Assert.That(writer.SavesRefused, Is.Zero, "saves refused");
            Assert.That(saving.WaitUntilItHasWritten(saves: PooledCopies), Is.True, $"saves ({saving.Failure})");
        });
    }

    // The refusal is the path a save takes when every pooled copy is still being written, and it is the one
    // that must not make the sim thread wait for a disk: the measurement would never return if it did.
    [Test]
    public void TrySave_WhileEveryPooledCopyIsStillBeingWritten_AllocatesNothingAndDoesNotWaitForTheSave()
    {
        using var host = new SnapshotHost(Threads);
        var world = host.Build(new TradeModule());
        world.Advance();
        using var held = new SaveStream();
        held.HoldTheWriterAfter(bytes: 0);
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        using var saving = new SavingThread(writer);
        writer.TrySave(held);
        Assert.That(held.WaitUntilItIsHeld(SavingThread.LongEnough), Is.True, "the save was held mid-write");

        var allocated = Allocation.MeasureEveryThread(
            WarmUpRuns, MeasuredRuns, _ => Refused(writer), host.Workers.Read);

        held.LetTheWriterGo();
        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "bytes on the thread the world ticks on");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "bytes on the tick workers");
            Assert.That(writer.SavesRefused, Is.EqualTo(WarmUpRuns + MeasuredRuns), "saves refused");
        });
    }

    private static void Taken(SnapshotWriter writer)
    {
        if (!writer.TrySave(Stream.Null))
        {
            Assert.Fail("A save was refused where there was a pooled copy for every run.");
        }
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    private static void Refused(SnapshotWriter writer)
    {
        if (writer.TrySave(Stream.Null))
        {
            Assert.Fail("A save was taken while the one pooled copy was still being written.");
        }
    }
}
