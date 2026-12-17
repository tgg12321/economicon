// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A restore through the saved forms is the way off a fault: a world whose tick failed runs on once a
/// snapshot has put its state back, whether the snapshot was still in memory or read back from bytes.
/// </summary>
public class RestoredFaultTests
{
    // The world is saved at the tick its system throws on, so the snapshot is of the state that tick began
    // from: exactly what a host holds when a tick fails.
    private const int FailsAt = 2;
    private const int SavedAt = FailsAt;

    /// <summary>
    /// The bug this catches: the fault cleared on the world's own restore but not through a saved snapshot,
    /// so the one thing a host can do with a save of its own leaves the world refusing every tick.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void RestoreInto_AWorldWhoseTickFailed_ClearsTheFaultAndTheWorldRunsOn(bool fromBytes)
    {
        using var host = new SnapshotHost();
        var world = host.Build(new FaultingModule(FailsAt));
        AdvanceTo(world, SavedAt);
        var restore = TheRestoreOf(world, fromBytes);
        Assert.Throws<InvalidOperationException>(world.Advance);
        Assert.That(world.Fault, Is.Not.Null, "the failed tick faults the world");

        restore(world);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault, Is.Null);
            Assert.That(world.Tick, Is.EqualTo(FailsAt + 1));
        });
    }

    /// <summary>
    /// The bug this catches: a refused restore clearing the fault anyway, which would let a host run a world
    /// whose state is still what the failed tick left.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void RestoreInto_AStateOfAnotherWorldsStores_IsRefusedAndLeavesTheSameFault(bool fromBytes)
    {
        using var saving = new SnapshotHost();
        using var loading = new SnapshotHost();
        var source = saving.Build(new TradeModule());
        AdvanceTo(source, SavedAt);
        var restore = TheRestoreOf(source, fromBytes);
        var world = loading.Build(new FaultingModule(FailsAt));
        AdvanceTo(world, FailsAt);
        Assert.Throws<InvalidOperationException>(world.Advance);
        var fault = world.Fault;

        Assert.Throws<ByteFormatException>(() => restore(world));

        Assert.That(world.Fault, Is.SameAs(fault));
    }

    // The restore of what the world holds now, taken through the form the test asks for: the snapshot as it
    // stands in memory, or the whole save read back from the bytes it was written as.
    private static Action<World> TheRestoreOf(World world, bool fromBytes) =>
        fromBytes
            ? WrittenSnapshot.ReadBack(WrittenSnapshot.BytesOf(world, 1024), 1024, 1 << 20).RestoreInto
            : WorldSnapshot.Of(world).RestoreInto;

    private static void AdvanceTo(World world, int tick)
    {
        while (world.Tick < tick)
        {
            world.Advance();
        }
    }
}
