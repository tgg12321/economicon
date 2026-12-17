// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A fault is something the world reports, not something it keeps: a world restored from a snapshot taken
/// before it broke runs on exactly as a world that never broke, tick for tick, and the bytes written of it
/// are the other world's bytes.
/// </summary>
public class FaultedWorldDeterminismTests
{
    // Late enough that the load has finished filling its entities (four fill ticks at this size) and its
    // churn has run for several ticks, so the tick that fails is one of the world's ordinary ones.
    private const int FailsAt = 6;

    // The ticks the restored world is run on for, which the goal asks to be at least ten.
    private const int TicksAfterTheRestore = 10;

    // A tick neither world reaches, for the counterpart that never fails.
    private const long NeverFails = -1;

    private const int Entities = 16;
    private const int ChurnPerTick = 4;

    // Sixteen chunks at the host's chunk size of sixteen: with eight threads the field pass and its ordered
    // fold really do split over the pool, so the thread count is something these runs could differ by.
    private const int FieldRows = 256;

    private const int ChunkBytes = 1024;
    private const int MostUncompressedBytes = 1 << 20;

    /// <summary>
    /// The bug this catches: a failed tick leaving a trace in state - a half-written store the rollback
    /// missed, a hash tick closed over the broken tick, an entity ID the attempt took - so a save made before
    /// a crash and reloaded gives a different world from the one that never crashed, and a multiplayer
    /// session that recovers on one machine desynchronises from the rest.
    /// </summary>
    [TestCase(1)]
    [TestCase(8)]
    public void Advance_AfterRestoringAWorldThatFaulted_HashesEveryTickLikeAWorldThatNeverFailed(int threads)
    {
        var onOneThread = Restored(threads: 1);

        var restored = Restored(threads);
        var neverFailed = NeverFailedRun(threads);

        Assert.Multiple(() =>
        {
            Assert.That(restored.Trail, Is.EqualTo(neverFailed.Trail));
            Assert.That(restored.StateHash, Is.EqualTo(neverFailed.StateHash));
            Assert.That(restored.Trail, Is.EqualTo(onOneThread.Trail));
            Assert.That(restored.StateHash, Is.EqualTo(onOneThread.StateHash));

            // The comparisons above would also hold of two runs that hashed nothing at all.
            Assert.That(restored.Trail, Has.Length.EqualTo(TicksAfterTheRestore * restored.Stores));
            Assert.That(restored.StateHash, Is.Not.Zero);
        });
    }

    /// <summary>
    /// The bug this catches: a snapshot of a world that has broken and been restored carrying something of
    /// the failure - the fault itself, a store the failed attempt wrote, a longer or shorter queue - so two
    /// saves of the same state are not the same bytes and a save made after a recovery cannot be compared
    /// with one made before the crash.
    /// </summary>
    [TestCase(1)]
    [TestCase(8)]
    public void BytesOf_AWorldRestoredAfterAFault_AreTheBytesOfAWorldThatNeverFailed(int threads)
    {
        using var faulting = new SnapshotHost(threads: threads);
        using var healthy = new SnapshotHost(threads: threads);
        var world = faulting.Build(Modules(FailsAt));
        var neverFailed = healthy.Build(Modules(NeverFails));
        AdvanceTo(world, FailsAt);
        AdvanceTo(neverFailed, FailsAt);
        var beforeTheFailure = WrittenSnapshot.BytesOf(world, ChunkBytes);
        Assert.Throws<InvalidOperationException>(world.Advance);
        Assert.That(world.Fault, Is.Not.Null, "the failed tick faults the world");

        WrittenSnapshot.ReadBack(beforeTheFailure, ChunkBytes, MostUncompressedBytes).RestoreInto(world);

        Assert.Multiple(() =>
        {
            Assert.That(beforeTheFailure, Is.EqualTo(WrittenSnapshot.BytesOf(neverFailed, ChunkBytes)));
            Assert.That(WrittenSnapshot.BytesOf(world, ChunkBytes), Is.EqualTo(beforeTheFailure));
            Assert.That(beforeTheFailure, Is.Not.Empty);
        });
    }

    // The load beside the system that breaks, built fresh for each world: the module holds whether it has
    // thrown yet, so two worlds never share one.
    private static IReadOnlyList<IModule> Modules(long failsOnTick) =>
        [new CoreLoadModule(Entities, ChurnPerTick, FieldRows), new FaultingModule(failsOnTick)];

    // A world broken at FailsAt and restored from a snapshot taken before it broke, then run on.
    private static Run Restored(int threads)
    {
        using var host = new SnapshotHost(threads: threads);
        var world = host.Build(Modules(FailsAt));
        AdvanceTo(world, FailsAt);
        var snapshot = WorldSnapshot.Of(world);
        Assert.Throws<InvalidOperationException>(world.Advance);
        Assert.That(world.Fault, Is.Not.Null, "the failed tick faults the world");

        snapshot.RestoreInto(world);
        return RunOn(world);
    }

    // The same world at the same tick, which was never broken.
    private static Run NeverFailedRun(int threads)
    {
        using var host = new SnapshotHost(threads: threads);
        var world = host.Build(Modules(NeverFails));
        AdvanceTo(world, FailsAt);
        return RunOn(world);
    }

    // What the ticks after the restore hashed, and where the world stands once they are done.
    private static Run RunOn(World world)
    {
        var before = world.HashTrail.Count;
        AdvanceTo(world, world.Tick + TicksAfterTheRestore);
        var trail = new HashTrailEntry[world.HashTrail.Count - before];
        for (var at = 0; at < trail.Length; at++)
        {
            trail[at] = world.HashTrail[before + at];
        }

        return new Run(trail, world.StateHashNow(), world.StoreCount);
    }

    private static void AdvanceTo(World world, long tick)
    {
        while (world.Tick < tick)
        {
            world.Advance();
        }
    }

    // What a run says of itself, as a value two runs' answers are compared as.
    private sealed record Run(HashTrailEntry[] Trail, ulong StateHash, int Stores);
}
