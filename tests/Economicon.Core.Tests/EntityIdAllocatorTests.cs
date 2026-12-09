// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class EntityIdAllocatorTests
{
    private const int MaximumLive = 1_000;
    private const int Slots = 8;
    private const int Reuses = 200;

    // What RunTheScript's calls must hand out: five fresh slots, then the two freed slots back with their
    // reuse counters two on, the one freed last reused first.
    private static readonly string[] ScriptedIds = ["0#1", "1#1", "2#1", "3#1", "4#1", "3#3", "1#3"];

    // A fresh allocator hands out slot 0 with its first generation. The default ID is slot 0 generation 0,
    // which the allocator never hands out: a field left at its default must not read as a live entity.
    [Test]
    public void Allocate_FromAFreshAllocator_DoesNotGiveTheDefaultId()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var allocated = allocator.Allocate();

        Assert.That(allocated, Is.Not.EqualTo(default(EntityId)));
    }

    [Test]
    public void IsAlive_OfTheDefaultId_IsFalse()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        allocator.Allocate();

        Assert.That(allocator.IsAlive(default), Is.False);
    }

    [Test]
    public void IsAlive_OfAnAllocatedId_IsTrue()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var allocated = allocator.Allocate();

        Assert.That(allocator.IsAlive(allocated), Is.True);
    }

    [Test]
    public void IsAlive_OfARemovedId_IsFalse()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var allocated = allocator.Allocate();

        allocator.Remove(allocated);

        Assert.That(allocator.IsAlive(allocated), Is.False);
    }

    // The slot comes back, but as a new entity: the ID the slot had is dead for good, so anything that kept
    // the old ID cannot reach the new entity's row.
    [Test]
    public void Allocate_AfterARemoval_GivesTheSlotBackUnderANewId()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var removed = allocator.Allocate();
        allocator.Remove(removed);

        var reused = allocator.Allocate();

        Assert.Multiple(() =>
        {
            Assert.That(reused.Slot, Is.EqualTo(removed.Slot));
            Assert.That(reused, Is.Not.EqualTo(removed));
            Assert.That(allocator.IsAlive(removed), Is.False);
            Assert.That(allocator.IsAlive(reused), Is.True);
        });
    }

    // The IDs a fixed script of calls hands out, written here as the text of each: a reader can check the
    // slots and their reuse counters by hand, and a second run of the engine - this test on another machine,
    // in another process - has to agree with them, which is what "the same IDs in two runs" means.
    [Test]
    public void Allocate_OverAFixedScriptOfCalls_GivesTheIdsWrittenHere()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        var handedOut = RunTheScript(allocator);

        Assert.That(handedOut.Select(id => id.ToString()), Is.EqualTo(ScriptedIds));
    }

    // Two worlds in one process: each owns its allocator and neither holds static state, so the same calls
    // come back with the same IDs however many worlds run beside each other.
    [Test]
    public void Allocate_OnTwoAllocatorsGivenTheSameCalls_GivesTheSameIds()
    {
        var handedOut = RunTheScript(new EntityIdAllocator(MaximumLive));

        var handedOutAgain = RunTheScript(new EntityIdAllocator(MaximumLive));

        Assert.That(handedOutAgain, Is.EqualTo(handedOut));
    }

    [Test]
    public void LiveCount_AfterAllocationsAndRemovals_IsHowManyAreStillAlive()
    {
        var allocator = new EntityIdAllocator(MaximumLive);

        RunTheScript(allocator);

        Assert.That(allocator.LiveCount, Is.EqualTo(5));
    }

    // A second removal of the same ID would free the slot twice, and the free list would then hand one slot
    // to two live entities. The guard is what keeps that out of a world rather than finding it in the IDs.
    [Test]
    public void Remove_OfAnIdRemovedAlready_Throws()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var removed = allocator.Allocate();
        allocator.Remove(removed);

        var thrown = Assert.Throws<ArgumentException>(() => allocator.Remove(removed));

        Assert.That(thrown.Message, Does.Contain(removed.ToString()).And.Contain("not alive"));
    }

    [Test]
    public void Remove_OfAnIdFromAnotherWorld_Throws()
    {
        var allocator = new EntityIdAllocator(MaximumLive);
        var elsewhere = new EntityIdAllocator(MaximumLive).Allocate();

        Assert.Throws<ArgumentException>(() => allocator.Remove(elsewhere));
    }

    // Churn through a handful of slots many times over: a field left at its default must never name an
    // entity, so the ID slot 0 counter 0 may not come out of any allocation however the slots are reused.
    [Test]
    public void Allocate_OverManyReusesOfAFewSlots_NeverGivesTheDefaultId()
    {
        var allocator = new EntityIdAllocator(Slots);

        var handedOut = ChurnThroughEverySlot(allocator);

        Assert.That(handedOut, Does.Not.Contain(default(EntityId)));
    }

    [Test]
    public void EntityIdAllocator_GivenNoLiveIdsAtAll_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new EntityIdAllocator(0));

    // Five allocations, the second and the fourth given back, then two more: the slots freed come back
    // most-recently-freed first, which is the reuse order T10 chose.
    private static EntityId[] RunTheScript(EntityIdAllocator allocator)
    {
        var first = new EntityId[5];
        for (var i = 0; i < first.Length; i++)
        {
            first[i] = allocator.Allocate();
        }

        allocator.Remove(first[1]);
        allocator.Remove(first[3]);
        return [.. first, allocator.Allocate(), allocator.Allocate()];
    }

    private static EntityId[] ChurnThroughEverySlot(EntityIdAllocator allocator)
    {
        var handedOut = new EntityId[Slots * Reuses];
        for (var cycle = 0; cycle < Reuses; cycle++)
        {
            for (var slot = 0; slot < Slots; slot++)
            {
                handedOut[(cycle * Slots) + slot] = allocator.Allocate();
            }

            for (var slot = 0; slot < Slots; slot++)
            {
                allocator.Remove(handedOut[(cycle * Slots) + slot]);
            }
        }

        return handedOut;
    }
}
