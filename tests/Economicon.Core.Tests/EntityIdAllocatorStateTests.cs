// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What an allocator shows of its state, so a world can hash it and save it: every slot's reuse counter and
/// the free slots in the order the next allocations take them (work/m1-entities/progress.md, T1 and T6).
/// </summary>
public class EntityIdAllocatorStateTests
{
    private const int MaximumLive = 1_000;

    // Slot 0 alive for the second time, slot 1 freed once, slot 2 alive for the first time.
    private static readonly uint[] CountersAfterTheScript = [3, 2, 1];

    // Freed in the order 2, 0, 3, into a span with room for five.
    private static readonly int[] FreeSlotsLastFreedFirst = [3, 0, 2, 0, 0];
    private static readonly int[] SlotsHandedOutNext = [3, 0, 2];
    private static readonly int[] TheOneSlotStillFree = [0];

    [Test]
    public void ReuseCounters_OfAFreshAllocator_AreNone()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        Assert.That(allocator.ReuseCounters.ToArray(), Is.Empty);
    }

    [Test]
    public void ReuseCounters_AfterAllocationsAndRemovals_AreEverySlotsCounterBySlotOddWhileAlive()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var first = allocator.Allocate();
        var second = allocator.Allocate();
        allocator.Allocate();
        allocator.Remove(second);
        allocator.Remove(first);
        allocator.Allocate();

        Assert.That(allocator.ReuseCounters.ToArray(), Is.EqualTo(CountersAfterTheScript));
    }

    [Test]
    public void CopyFreeSlots_AfterRemovals_GivesTheFreeSlotsTheNextToBeHandedOutFirst()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var ids = new[] { allocator.Allocate(), allocator.Allocate(), allocator.Allocate(), allocator.Allocate() };
        allocator.Remove(ids[2]);
        allocator.Remove(ids[0]);
        allocator.Remove(ids[3]);
        var free = new int[5];

        var copied = allocator.CopyFreeSlots(free);

        Assert.That(copied, Is.EqualTo(3));
        Assert.That(free, Is.EqualTo(FreeSlotsLastFreedFirst));

        // The order given is the order the allocator keeps to.
        Assert.That(
            new[] { allocator.Allocate().Slot, allocator.Allocate().Slot, allocator.Allocate().Slot },
            Is.EqualTo(SlotsHandedOutNext));
    }

    // A slot that was freed and handed out again leaves its old link behind in the allocator's memory; what
    // is copied is the chain of free slots and nothing else.
    [Test]
    public void CopyFreeSlots_AfterAFreedSlotWasHandedOutAgain_GivesOnlyTheSlotsStillFree()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var first = allocator.Allocate();
        var second = allocator.Allocate();
        allocator.Remove(first);
        allocator.Remove(second);
        allocator.Allocate();
        var free = new int[1];

        var copied = allocator.CopyFreeSlots(free);

        Assert.That(copied, Is.EqualTo(1));
        Assert.That(free, Is.EqualTo(TheOneSlotStillFree));
    }

    [Test]
    public void CopyFreeSlots_OfAnAllocatorWithNoSlotFree_CopiesNothing()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        allocator.Allocate();

        Assert.That(allocator.CopyFreeSlots([]), Is.Zero);
    }

    [Test]
    public void CopyFreeSlots_IntoASpanTooShortForThem_FailsNamingBothLengths()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var first = allocator.Allocate();
        var second = allocator.Allocate();
        allocator.Remove(first);
        allocator.Remove(second);

        var failure = Assert.Throws<ArgumentException>(() => allocator.CopyFreeSlots(new int[1]));

        Assert.That(failure.Message, Does.Contain("2 free slots").And.Contain("room for 1"));
    }
}
