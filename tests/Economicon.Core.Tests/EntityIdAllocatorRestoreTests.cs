// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// An allocator takes back the state it can be read for, so a world loaded from a snapshot hands out the IDs
/// the saved world would have handed out next (work/m2-snapshots/progress.md, T3).
/// </summary>
public class EntityIdAllocatorRestoreTests
{
    private const int MaximumLive = 1_000;

    // Slot 0 alive for the second time, slot 1 free, slot 2 alive: the state the script below leaves.
    private static readonly uint[] CountersOfTheScript = [3, 2, 1];
    private static readonly int[] TheFreeSlot = [1];

    [Test]
    public void MaximumLiveIds_IsTheBoundTheAllocatorWasMadeWith()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        Assert.That(allocator.MaximumLiveIds, Is.EqualTo(MaximumLive));
    }

    // The bug this catches: a restored world handing out an ID the saved world had already given to a live
    // entity, or reusing a slot in another order than the saved world would have.
    [Test]
    public void Restore_FromAnotherAllocatorsState_HandsOutTheSameIdsAndReusesTheSameSlotsNext()
    {
        var saved = Script();
        var loaded = new EntityIdAllocator(MaximumLive);

        loaded.Restore(saved.ReuseCounters, FreeSlotsOf(saved));

        Assert.That(loaded.LiveCount, Is.EqualTo(saved.LiveCount));
        Assert.That(loaded.ReuseCounters.ToArray(), Is.EqualTo(saved.ReuseCounters.ToArray()));
        Assert.That(NextFive(loaded), Is.EqualTo(NextFive(saved)));
    }

    [Test]
    public void Restore_FromAnotherAllocatorsState_HoldsTheSameIdsAliveAndTheSameOnesDead()
    {
        var saved = new EntityIdAllocator(MaximumLive);
        var live = saved.Allocate();
        var removed = saved.Allocate();
        saved.Remove(removed);
        var loaded = new EntityIdAllocator(MaximumLive);

        loaded.Restore(saved.ReuseCounters, FreeSlotsOf(saved));

        Assert.That(loaded.IsAlive(live), Is.True);
        Assert.That(loaded.IsAlive(removed), Is.False);
    }

    [Test]
    public void Restore_OfAStateWithNoSlotHandedOut_LeavesAnAllocatorThatStartsFromTheFirstSlot()
    {
        var loaded = new EntityIdAllocator(MaximumLive);
        loaded.Allocate();

        loaded.Restore([], []);

        Assert.That(loaded.LiveCount, Is.Zero);
        Assert.That(loaded.ReuseCounters.ToArray(), Is.Empty);
        Assert.That(loaded.Allocate().Slot, Is.Zero);
    }

    // The bug this catches: a restore that added its state to what the allocator already held, so a world
    // restored twice, or restored after it ran, would hand out slots past the saved world's.
    [Test]
    public void Restore_OverAnAllocatorThatHandedOutIds_ReplacesWhatItHeld()
    {
        var loaded = new EntityIdAllocator(MaximumLive);
        for (var i = 0; i < 10; i++)
        {
            loaded.Allocate();
        }

        loaded.Restore(CountersOfTheScript, TheFreeSlot);

        Assert.That(loaded.ReuseCounters.ToArray(), Is.EqualTo(CountersOfTheScript));
        Assert.That(loaded.LiveCount, Is.EqualTo(2));
        Assert.That(loaded.Allocate().ToString(), Is.EqualTo("1#3"));

        // The slots past the state's three are slots nothing handed out: the next one comes up for the first
        // time, with the counter a never-used slot has.
        Assert.That(loaded.Allocate().ToString(), Is.EqualTo("3#1"));
    }

    [Test]
    public void Restore_OfMoreSlotsThanTheAllocatorMayHoldLive_FailsNamingTheMaximum()
    {
        var allocator = new EntityIdAllocator(maximumLiveIds: 2);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([1, 1, 1], []));

        Assert.That(failure.Message, Does.Contain("3 slots").And.Contain("at most 2 live IDs"));
    }

    [Test]
    public void Restore_OfASlotWhoseCounterIsZero_FailsNamingTheSlot()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([1, 0], []));

        Assert.That(failure.Message, Does.Contain("slot 1").And.Contain("counter"));
    }

    [Test]
    public void Restore_OfASlotWhoseCounterIsTheOneNoAllocationLeaves_FailsNamingTheSlot()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([uint.MaxValue], []));

        Assert.That(failure.Message, Does.Contain("slot 0").And.Contain("counter"));
    }

    [Test]
    public void Restore_WithAFreeSlotNoCounterWasGivenFor_FailsNamingTheSlot()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([2], [1]));

        Assert.That(failure.Message, Does.Contain("free slot 1"));
    }

    [Test]
    public void Restore_WithANegativeFreeSlot_FailsNamingTheSlot()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([2], [-1]));

        Assert.That(failure.Message, Does.Contain("free slot -1"));
    }

    [Test]
    public void Restore_WithAFreeSlotWhoseCounterSaysItIsAlive_FailsNamingTheSlot()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([1], [0]));

        Assert.That(failure.Message, Does.Contain("free slot 0").And.Contain("alive"));
    }

    [Test]
    public void Restore_WithOneFreeSlotNamedTwice_FailsNamingTheSlot()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([2, 2], [1, 1]));

        Assert.That(failure.Message, Does.Contain("free slot 1").And.Contain("twice"));
    }

    // The bug this catches: a state whose free list leaves out a slot its counter says is free, which would
    // make the allocator hand out a slot it believes is live, or never hand out one that is free.
    [Test]
    public void Restore_WithFewerFreeSlotsThanTheCountersSayAreFree_FailsNamingBothCounts()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var failure = Assert.Throws<ArgumentException>(() => allocator.Restore([2, 2], [1]));

        Assert.That(failure.Message, Does.Contain("1 free slot").And.Contain("2 of its 2 slots"));
    }

    // Five IDs handed out, the second and the fourth taken back, then the second slot handed out again: a
    // state with a free slot, a reused slot and slots alive on their first counter.
    private static EntityIdAllocator Script()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var first = allocator.Allocate();
        var second = allocator.Allocate();
        allocator.Allocate();
        allocator.Remove(second);
        allocator.Remove(first);
        allocator.Allocate();
        return allocator;
    }

    private static int[] FreeSlotsOf(EntityIdAllocator allocator)
    {
        var free = new int[allocator.ReuseCounters.Length];
        return free[..allocator.CopyFreeSlots(free)];
    }

    private static string[] NextFive(EntityIdAllocator allocator)
    {
        var handedOut = new string[5];
        for (var i = 0; i < handedOut.Length; i++)
        {
            handedOut[i] = allocator.Allocate().ToString();
        }

        return handedOut;
    }
}
