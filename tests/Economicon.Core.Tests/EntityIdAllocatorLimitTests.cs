// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The two ceilings the chosen entity ID layout carries (work/m1-rng-ids/progress.md, T10): how many IDs one
/// world may hold alive at once, and how many times one slot may be handed out. Both of them throw when they
/// are reached, because the only other thing a counter can do at its end is wrap, and a wrapped counter hands
/// a razed entity's ID to a living one - one ID naming two things, which no store, snapshot or replay could
/// ever tell apart again.
/// </summary>
public class EntityIdAllocatorLimitTests
{
    // Two worlds: one smaller than the slots an allocator starts with, one larger, so the second reaches its
    // ceiling through the growth that doubles the slot arrays up to the bound it was given.
    private const int SmallWorld = 11;
    private const int GrownWorld = 20;

    private static readonly string AllocationsPerSlotAsText =
        EntityIdAllocator.AllocationsPerSlot.ToString(CultureInfo.InvariantCulture);

    [TestCase(SmallWorld)]
    [TestCase(GrownWorld)]
    public void Allocate_WhenEveryIdTheWorldMayHoldIsAlive_ThrowsNamingTheLimit(int maximumLiveIds)
    {
        var allocator = new EntityIdAllocator(maximumLiveIds);
        FillTheWorld(allocator, maximumLiveIds);

        var thrown = Assert.Throws<InvalidOperationException>(() => allocator.Allocate());

        Assert.Multiple(() =>
        {
            Assert.That(
                thrown.Message,
                Does.Contain(maximumLiveIds.ToString(CultureInfo.InvariantCulture)).And.Contain("live IDs"));
            Assert.That(allocator.LiveCount, Is.EqualTo(maximumLiveIds), "the refused call changed nothing");
        });
    }

    // The world is full, but one of its IDs is given back: the refusal is about how many are alive, not about
    // how many have ever been made, so the very next allocation has to succeed.
    [Test]
    public void Allocate_AfterARemovalFromAFullWorld_Succeeds()
    {
        var allocator = new EntityIdAllocator(SmallWorld);
        var live = FillTheWorld(allocator, SmallWorld);
        allocator.Remove(live[4]);

        var fresh = allocator.Allocate();

        Assert.Multiple(() =>
        {
            Assert.That(allocator.IsAlive(fresh), Is.True);
            Assert.That(allocator.LiveCount, Is.EqualTo(SmallWorld));
        });
    }

    /// <summary>
    /// A slot handed out as many times as its reuse counter has room for. The counter is bumped on every
    /// allocation and every removal alike, so reaching this takes every one of the slot's allocations - about
    /// two billion of them, which is why this case is slow and why T10 chose the reuse order that lets one
    /// slot come back every time and makes the ceiling reachable at all.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Allocate_WhenOneSlotHasBeenHandedOutItsLastTime_ThrowsNamingTheLimit()
    {
        var allocator = new EntityIdAllocator(1);

        var last = SpendTheOnlySlot(allocator);

        var thrown = Assert.Throws<InvalidOperationException>(() => allocator.Allocate());
        Assert.Multiple(() =>
        {
            Assert.That(thrown.Message, Does.Contain(AllocationsPerSlotAsText).And.Contain("slot 0"));

            // The highest counter a live ID can carry: two per allocation, less the one the last removal has
            // not yet taken. Reaching it is what says the ceiling was met at its end, not early.
            Assert.That(last.Reuse, Is.EqualTo(((uint)EntityIdAllocator.AllocationsPerSlot * 2) - 1));
            Assert.That(last.Slot, Is.Zero);
        });
    }

    private static EntityId[] FillTheWorld(EntityIdAllocator allocator, int maximumLiveIds)
    {
        var live = new EntityId[maximumLiveIds];
        for (var i = 0; i < live.Length; i++)
        {
            live[i] = allocator.Allocate();
        }

        return live;
    }

    // Every allocation the one slot has, each given back so the next one reuses it. The last ID is returned
    // so the test can see the counter really ran to its end.
    private static EntityId SpendTheOnlySlot(EntityIdAllocator allocator)
    {
        var last = default(EntityId);
        for (var allocation = 0; allocation < EntityIdAllocator.AllocationsPerSlot; allocation++)
        {
            last = allocator.Allocate();
            allocator.Remove(last);
        }

        return last;
    }
}
