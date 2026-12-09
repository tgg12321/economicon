// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What a world that churns for a long time asks of the allocator: a million entities razed and replaced
/// through the same handful of slots, and not one of the razed IDs ever naming a living entity again. Reuse
/// is the whole point of the chosen layout (work/m1-rng-ids/progress.md, T10) and the one thing that can go
/// wrong with it - a reuse counter that comes back round to a number a razed ID already carried, or a slot
/// handed to two living entities at once, would let whatever kept a razed entity's ID reach the entity that
/// took its place.
/// </summary>
/// <remarks>
/// The allocator is made with exactly the slots the living population needs, so a million allocations out of
/// it are a million reuses of those slots: storage reuse is forced, not hoped for. Every input is fixed here,
/// so a red run means the allocator changed, and what these cases have teeth against is in
/// work/m1-rng-ids/progress.md under T12.
/// </remarks>
[Category("Slow")]
public class EntityIdAllocatorSoakTests
{
    private const int Cycles = 1_000_000;
    private const int LiveIds = 64;
    private const int OffendersReported = 5;

    /// <summary>
    /// One entity razed and one put in its place, a million times over, in two shapes: one at a time, which
    /// hands the slot just freed straight back, and the whole population at once, which drives the free list
    /// to its full depth before any of it is reused.
    /// </summary>
    [TestCase(1)]
    [TestCase(LiveIds)]
    public void Allocate_OverAMillionCyclesThroughOneWorldsSlots_NeverGivesARazedIdAgain(int perBatch)
    {
        var allocator = new EntityIdAllocator(LiveIds);
        var handedOutTwice = new List<EntityId>();

        var razed = Churn(allocator, perBatch, handedOutTwice);

        Assert.Multiple(() =>
        {
            Assert.That(handedOutTwice, Is.Empty, "IDs the allocator handed out a second time");
            Assert.That(
                razed.Where(allocator.IsAlive).Take(OffendersReported),
                Is.Empty,
                "razed IDs that read as alive once the million cycles were done");
            Assert.That(razed.Max(id => id.Slot), Is.LessThan(LiveIds), "the slots were reused, not added to");
            Assert.That(allocator.LiveCount, Is.EqualTo(LiveIds));
        });
    }

    // Fills the world, then razes and replaces perBatch of its entities at a time until Cycles of them have
    // been through it, round-robin so every slot takes its turn.
    private static EntityId[] Churn(
        EntityIdAllocator allocator, int perBatch, List<EntityId> handedOutTwice)
    {
        var everHandedOut = new HashSet<EntityId>(Cycles + LiveIds);
        var live = new EntityId[LiveIds];
        for (var slot = 0; slot < live.Length; slot++)
        {
            live[slot] = TakeOne(allocator, everHandedOut, handedOutTwice);
        }

        var razed = new EntityId[Cycles];
        for (var done = 0; done < Cycles; done += perBatch)
        {
            for (var inBatch = 0; inBatch < perBatch; inBatch++)
            {
                var at = (done + inBatch) % LiveIds;
                razed[done + inBatch] = live[at];
                allocator.Remove(live[at]);
            }

            for (var inBatch = 0; inBatch < perBatch; inBatch++)
            {
                live[(done + inBatch) % LiveIds] = TakeOne(allocator, everHandedOut, handedOutTwice);
            }
        }

        return razed;
    }

    // Every ID the allocator hands out, against every ID it has handed out before. An ID that comes round a
    // second time is caught the moment it does, which asking the allocator at the end cannot do: by then the
    // slot's counter has moved on again and both IDs read as dead.
    private static EntityId TakeOne(
        EntityIdAllocator allocator, HashSet<EntityId> everHandedOut, List<EntityId> handedOutTwice)
    {
        var fresh = allocator.Allocate();
        if (!everHandedOut.Add(fresh) && handedOutTwice.Count < OffendersReported)
        {
            handedOutTwice.Add(fresh);
        }

        return fresh;
    }
}
