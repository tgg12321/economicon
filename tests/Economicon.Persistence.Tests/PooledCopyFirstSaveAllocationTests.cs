// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the first save of each pooled copy costs the thread it is written on: the same as any later save of
/// that copy. A copy's chunk and compressed buffers belong to the pool, not to a save, so a host that pools a
/// copy for every save it takes still reports one number a save
/// (work/m2-snapshots/goal.md, <c>autosave-load</c>, "Background cost").
/// </summary>
// GC.GetAllocatedBytesForCurrentThread counts one thread, so nothing else NUnit starts may run beside this.
[NonParallelizable]
public class PooledCopyFirstSaveAllocationTests
{
    private const int ChunkBytes = 64;
    private const int PooledCopies = 3;
    private const int Saves = 2 * PooledCopies;
    private const int FewTicks = 4;

    // The bug this catches is each pooled copy taking its chunk and part buffers on its own first save: the
    // saves of a pass that pools a copy for every save are then all first saves, and every one of them
    // reports those buffers instead of what a save costs (progress.md, T8 and T11). The pass's own first
    // save is run before the measurement and not measured, as every allocation measurement here does
    // (Economicon.Testing.Allocation): what that one pays for is the thread's, not the copy's.
    [Test]
    public void WriteOneSave_TheFirstThroughEachPooledCopy_AllocatesWhatALaterSaveOfThatCopyDoes()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        using var writer = new SnapshotWriter(world, PooledCopies, ChunkBytes);
        Saved(writer);
        var allocated = new long[Saves];

        for (var save = 0; save < Saves; save++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            Saved(writer);
            allocated[save] = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.That(
            allocated,
            Is.All.EqualTo(allocated[^1]),
            FormattableString.Invariant(
                $"{Saves} saves over {PooledCopies} pooled copies allocated {string.Join(", ", allocated)} bytes"));
    }

    private static void Saved(SnapshotWriter writer)
    {
        writer.TrySave(Stream.Null);
        writer.WriteOneSave();
    }

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }
}
