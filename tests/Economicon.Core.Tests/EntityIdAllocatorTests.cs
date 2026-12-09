// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class EntityIdAllocatorTests
{
    private const int MaximumLive = 1_000;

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
}
