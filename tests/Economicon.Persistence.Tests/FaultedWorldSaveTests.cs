// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A faulted world cannot be saved (work/m2-faulted-world/goal.md): its stores hold half of a tick that did
/// not happen, and a save of that is one a host would restore from and never know was broken. Every way to a
/// copy of one - the snapshot, a snapshot taken again, and the save writer - is refused with the fault and
/// leaves the world, the snapshot and the writer's counts as they were.
/// </summary>
public class FaultedWorldSaveTests
{
    /// <summary>The tick the world's system throws on, with ticks of its own finished before it.</summary>
    private const int FailsAt = 2;

    /// <summary>The smallest chunk a save may be written at, so a test world's save is several of them.</summary>
    private const int ChunkBytes = 64;

    /// <summary>
    /// The bug this catches: an autosave of a faulted world succeeding, so the one save a host has to go
    /// back to is a save of the broken state and no restore ever gets the world back.
    /// </summary>
    [Test]
    public void Of_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing()
    {
        using var host = new SnapshotHost();
        var world = Faulted(host);
        var fault = world.Fault;
        var before = TheStateOf(world);

        var refused = Assert.Throws<WorldFaultedException>(() => WorldSnapshot.Of(world));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo("WorldSnapshot.Of"));
            Assert.That(refused.Fault, Is.SameAs(fault));
            Assert.That(world.Fault, Is.SameAs(fault), "the first fault stays the world's");
            Assert.That(TheStateOf(world), Is.EqualTo(before));
        });
    }

    /// <summary>
    /// The bug this catches: an autosave taking its copy again over the copy of the last good tick, so the
    /// snapshot a host still held of a world that worked is overwritten by the broken one.
    /// </summary>
    [Test]
    public void TakeAgain_OfAFaultedWorld_IsRefusedAndTheSnapshotStillHoldsTheTickItTook()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host);
        var snapshot = WorldSnapshot.Of(world);
        var taken = TheStateOf(snapshot);
        Assert.Throws<InvalidOperationException>(world.Advance);

        var refused = Assert.Throws<WorldFaultedException>(snapshot.TakeAgain);

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo("WorldSnapshot.TakeAgain"));
            Assert.That(refused.Fault, Is.SameAs(world.Fault));
            Assert.That(TheStateOf(snapshot), Is.EqualTo(taken));
        });
    }

    /// <summary>
    /// The bug this catches: a writer handing a faulted world's copy to its thread, which writes a save of a
    /// state no world should be restored to, or counting the refusal as an autosave skipped, so a host
    /// watching those counts sees nothing wrong.
    /// </summary>
    [Test]
    public void TrySave_OfAFaultedWorld_IsRefusedWithTheFaultAndWritesNoSaveAndLeavesTheCounts()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host);
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        using var save = new SaveStream();
        Assert.Throws<InvalidOperationException>(world.Advance);

        var refused = Assert.Throws<WorldFaultedException>(() => writer.TrySave(save));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo("SnapshotWriter.TrySave"));
            Assert.That(refused.Fault, Is.SameAs(world.Fault));
            Assert.That(save.Bytes, Is.Empty, "nothing was written");
            Assert.That(writer.SavesWritten, Is.Zero);
            Assert.That(writer.SavesRefused, Is.Zero, "a faulted world is not an autosave skipped");
        });
    }

    /// <summary>
    /// The fault is looked at before the pool is: a host told its save was dropped because every copy was
    /// still being written would take that for the ordinary refusal and tick on. The bug this catches is
    /// that order the other way about, where what a faulted world's host is told depends on how busy the
    /// writer happens to be.
    /// </summary>
    [Test]
    public void TrySave_OfAFaultedWorldWithEveryPooledCopyUnwritten_IsRefusedWithTheFaultAndNotCounted()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host);
        using var writer = new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes);
        using var waiting = new SaveStream();
        using var save = new SaveStream();

        // Nothing writes the saves in this test, so the pool's one copy stays the writing thread's.
        Assert.That(writer.TrySave(waiting), Is.True, "the copy the pool had");
        Assert.Throws<InvalidOperationException>(world.Advance);

        var refused = Assert.Throws<WorldFaultedException>(() => writer.TrySave(save));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo("SnapshotWriter.TrySave"));
            Assert.That(writer.SavesRefused, Is.Zero);
        });
    }

    /// <summary>
    /// The bug this catches: a host building its autosave writer after a tick failed and getting a writer
    /// whose whole pool is copies of the broken state, which every later save of that run is written from.
    /// </summary>
    [Test]
    public void Constructor_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing()
    {
        using var host = new SnapshotHost();
        var world = Faulted(host);
        var fault = world.Fault;
        var before = TheStateOf(world);

        var refused = Assert.Throws<WorldFaultedException>(
            () => new SnapshotWriter(world, pooledCopyCount: 1, ChunkBytes).Dispose());

        Assert.Multiple(() =>
        {
            // The pool is filled by the same WorldSnapshot.Of a save takes, so that is the call refused.
            Assert.That(refused!.RefusedCall, Is.EqualTo("WorldSnapshot.Of"));
            Assert.That(refused.Fault, Is.SameAs(fault));
            Assert.That(world.Fault, Is.SameAs(fault), "the first fault stays the world's");
            Assert.That(TheStateOf(world), Is.EqualTo(before));
        });
    }

    /// <summary>
    /// The bug this catches: a world restored from the save of a tick that worked still refusing to be
    /// saved or submitted to, which leaves a host a world it can tick and never save again.
    /// </summary>
    [Test]
    public void Of_OfAWorldRestoredFromBeforeItFailed_IsTakenAndTheWorldTakesCommandsAgain()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new FaultingModule(FailsAt), new TradeModule());
        AdvanceTo(world, FailsAt);
        var snapshot = WorldSnapshot.Of(world);
        Assert.Throws<InvalidOperationException>(world.Advance);

        snapshot.RestoreInto(world);
        var again = WorldSnapshot.Of(world);
        world.Submit(TradeModule.PostId, playerSlot: 0, FailsAt, sequence: 0, new Posting(0, 5), Posting.Write);

        Assert.Multiple(() =>
        {
            Assert.That(again.Tick, Is.EqualTo((long)FailsAt));
            Assert.That(TheStateOf(again), Is.EqualTo(TheStateOf(snapshot)));
            Assert.That(world.QueuedCommandCount, Is.EqualTo(1));
        });
    }

    // A world whose tick has failed, on the tick its system threw on.
    private static World Faulted(SnapshotHost host)
    {
        var world = Advanced(host);
        Assert.Throws<InvalidOperationException>(world.Advance);
        return world;
    }

    // The same world one tick short of the failure, for a test that must save or write before it faults.
    private static World Advanced(SnapshotHost host)
    {
        var world = host.Build(new FaultingModule(FailsAt));
        AdvanceTo(world, FailsAt);
        return world;
    }

    private static void AdvanceTo(World world, long tick)
    {
        while (world.Tick < tick)
        {
            world.Advance();
        }
    }

    // Everything a refused save must leave as it was: the tick, every store's bytes and the mark saying it
    // has been written to since its last hash, the queue with its payloads, and the trail of hash ticks that
    // closed. The stores' hashes are left out because taking one clears that mark, which the marks catch.
    private static string TheStateOf(World world) => string.Create(
        CultureInfo.InvariantCulture,
        $"tick {world.Tick} stores [{string.Join(" | ", WorldLook.HexOfTheStores(world))}] "
        + $"marks [{string.Join(" | ", WorldLook.MarksOf(world))}] "
        + $"queued [{string.Join(" | ", WorldLook.Queued(world))}] trail {world.HashTrail.Count}");

    // The same of a snapshot's own buffers, so a snapshot taken before the failure is shown to still hold
    // that state after a refused TakeAgain.
    private static string TheStateOf(WorldSnapshot snapshot) => string.Create(
        CultureInfo.InvariantCulture,
        $"tick {snapshot.Tick} stores [{string.Join(" | ", WorldLook.HexOfTheStores(snapshot))}] "
        + $"marks [{string.Join(" | ", WorldLook.MarksOf(snapshot))}] "
        + $"queued [{string.Join(" | ", WorldLook.Queued(snapshot))}]");
}
