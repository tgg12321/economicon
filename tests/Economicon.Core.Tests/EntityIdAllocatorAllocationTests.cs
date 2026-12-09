// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class EntityIdAllocatorAllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;

    // The population engine:entity-ids holds, small enough that filling it costs nothing here and large
    // enough that the slot arrays have doubled their way up to it before a byte is counted.
    private const int LiveIds = 1_000;

    private int _stillAlive;

    /// <summary>
    /// The shape every tick of a world has: entities are razed and others take their place, over and over.
    /// The free list lives in the slot array and the arrays stopped growing during warm-up, so a byte on the
    /// heap here would be a byte per entity per tick - a collection, and a collection is the hitch the
    /// performance rule forbids.
    /// </summary>
    [Test]
    public void AllocateAndRemove_AfterWarmUpAllocateNothing()
    {
        var allocator = new EntityIdAllocator(LiveIds);
        var live = FillTheWorld(allocator);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => RazeOneAndReplaceIt(allocator, live, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Nothing was skipped, and what the runs did is what the measurement was meant to cover: one
            // fresh ID a run, every one of them alive when it was asked about.
            Assert.That(_stillAlive, Is.EqualTo(WarmUpRuns + MeasuredRuns));
            Assert.That(allocator.LiveCount, Is.EqualTo(LiveIds));
        });
    }

    private static EntityId[] FillTheWorld(EntityIdAllocator allocator)
    {
        var live = new EntityId[LiveIds];
        for (var slot = 0; slot < live.Length; slot++)
        {
            live[slot] = allocator.Allocate();
        }

        return live;
    }

    private void RazeOneAndReplaceIt(EntityIdAllocator allocator, EntityId[] live, int run)
    {
        var at = run % live.Length;
        allocator.Remove(live[at]);
        var fresh = allocator.Allocate();
        live[at] = fresh;
        _stillAlive += allocator.IsAlive(fresh) ? 1 : 0;
    }
}
