// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.IO.Hashing;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The state of a world's entity ID allocator is a store of that world (design section 6): which slots are
/// alive, how often each was handed out, and which slot the next spawns take, in a fixed byte form
/// (work/m1-entities/progress.md, T6, "The allocator state's byte form, version 1").
/// </summary>
public class EntityIdStoreTests
{
    private const int MaximumLive = 64;

    private const string BytesOfAnAllocatorThatHandedOutNothing =
        "01000000" // the form's version, 1
        + "00000000" // no free slot
        + "0000000000000000"; // no slot handed out

    // xxHash3 (64 bits, seed 0) of each form's bytes, computed by the package in a scratch program from the
    // text here, never through the store (progress.md, T6).
    private const ulong HashOfAnAllocatorThatHandedOutNothing = 0x26F2A1148CF52011;

    // Five IDs handed out, then the second and the fourth taken back, laid out by hand from the form's
    // table, every number little-endian. CI holds Windows x64, Linux x64 and macOS ARM64 to these bytes.
    private const string BytesOfTheSmallAllocator =
        "01000000" // the form's version, 1
        + "02000000" // 2 free slots
        + "0500000000000000" // 5 slots handed out so far
        + "01000000" + "02000000" + "01000000" + "02000000" + "01000000" // each slot's reuse counter: odd is alive
        + "00000000" // zero bytes up to the next multiple of 8
        + "03000000" + "01000000"; // the free slots, the one the next spawn takes first

    private const ulong HashOfTheSmallAllocator = 0xDB9ADAE7219540E6;

    [Test]
    public void WriteBytes_OfAnAllocatorThatHandedOutNothing_AreTheHeaderAlone()
    {
        var store = new EntityIdStore(new EntityIdAllocator(MaximumLive));

        Assert.That(Convert.ToHexString(BytesOf(store)), Is.EqualTo(BytesOfAnAllocatorThatHandedOutNothing));
        Assert.That(store.Hash(), Is.EqualTo(HashOfAnAllocatorThatHandedOutNothing));
    }

    [Test]
    public void WriteBytes_OfASmallAllocator_AreTheFormsBytesOnEveryMachine()
    {
        var store = SmallAllocator();

        Assert.That(Convert.ToHexString(BytesOf(store)), Is.EqualTo(BytesOfTheSmallAllocator));
    }

    [Test]
    public void Hash_OfASmallAllocator_IsTheSameNumberOnEveryMachine()
    {
        var store = SmallAllocator();

        Assert.That(store.Hash(), Is.EqualTo(HashOfTheSmallAllocator));
    }

    // Every third slot is free. Seven slots with three free: neither block fills its last eight bytes, so
    // the zeros after each are in the hash. 1,000 slots: blocks past xxHash3's short-input paths, handed to
    // the hash as separate pieces.
    [TestCase(0)]
    [TestCase(7)]
    [TestCase(1_000)]
    public void Hash_OfAnAllocator_IsXxHash3OfExactlyTheBytesItWrites(int slots)
    {
        var ids = new EntityIdAllocator(1_000);
        var store = new EntityIdStore(ids);
        var handedOut = new EntityId[slots];
        for (var slot = 0; slot < slots; slot++)
        {
            handedOut[slot] = ids.Allocate();
        }

        for (var slot = 0; slot < slots; slot += 3)
        {
            ids.Remove(handedOut[slot]);
        }

        Assert.That(store.Hash(), Is.EqualTo(XxHash3.HashToUInt64(BytesOf(store))));
    }

    // Both allocators end with slots 0 and 2 alive, slot 0 for the second time, and slot 1 free; one freed
    // slot 1 before it reused slot 0 and the other after, which leaves another link behind in its memory.
    [Test]
    public void WriteBytes_OfAnAllocatorThatReachedTheSameStateByOtherCalls_AreTheSameBytes()
    {
        var ids = new EntityIdAllocator(MaximumLive);
        var first = ids.Allocate();
        var second = ids.Allocate();
        ids.Allocate();
        ids.Remove(second);
        ids.Remove(first);
        ids.Allocate();

        var other = new EntityIdAllocator(MaximumLive);
        var otherFirst = other.Allocate();
        var otherSecond = other.Allocate();
        other.Allocate();
        other.Remove(otherFirst);
        other.Allocate();
        other.Remove(otherSecond);

        Assert.That(
            Convert.ToHexString(BytesOf(new EntityIdStore(other))),
            Is.EqualTo(Convert.ToHexString(BytesOf(new EntityIdStore(ids)))));
    }

    // The same slots alive with the same counters, and the same two slots free: only which of them the next
    // spawn takes differs, and two worlds that would hand out different IDs next are not the same world.
    [Test]
    public void Hash_OfTheSameSlotsFreedInAnotherOrder_IsAnotherHash()
    {
        var ids = new EntityIdAllocator(MaximumLive);
        var first = ids.Allocate();
        var second = ids.Allocate();
        ids.Remove(first);
        ids.Remove(second);

        var other = new EntityIdAllocator(MaximumLive);
        var otherFirst = other.Allocate();
        var otherSecond = other.Allocate();
        other.Remove(otherSecond);
        other.Remove(otherFirst);

        Assert.That(new EntityIdStore(other).Hash(), Is.Not.EqualTo(new EntityIdStore(ids).Hash()));
    }

    [Test]
    public void GetStore_OfTheEntityIdStoresId_GivesEveryWorldItsOwn()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([]);
        var other = otherHost.Build([]);

        Assert.That(world.GetStore(NoEntities.StoreId).Id, Is.EqualTo(new NamespacedId("engine:entity-ids")));
        Assert.That(other.GetStore(NoEntities.StoreId), Is.Not.SameAs(world.GetStore(NoEntities.StoreId)));
    }

    // The bug this catches: a mod's store silently taking the place of the world's own in the trail and in
    // every system's declared reads and writes.
    [TestCase(false)]
    [TestCase(true)]
    public void Build_WithAModulesStoreUnderTheEntityIdStoresId_FailsNamingThatIdAndTheModule(bool asAComponent)
    {
        using var host = new WorldHost();
        var builder = host.Builder([new RegisteringModule("b:mod", builder =>
        {
            if (asAComponent)
            {
                builder.AddComponent<long>(NoEntities.StoreId);
            }
            else
            {
                builder.AddTableStore(NoEntities.StoreId, rowCount: 1, typeof(long));
            }
        })]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'b:mod'").And.Contain("'engine:entity-ids'"));
    }

    private static EntityIdStore SmallAllocator()
    {
        var ids = new EntityIdAllocator(MaximumLive);
        var handedOut = new[] { ids.Allocate(), ids.Allocate(), ids.Allocate(), ids.Allocate(), ids.Allocate() };
        ids.Remove(handedOut[1]);
        ids.Remove(handedOut[3]);
        return new EntityIdStore(ids);
    }

    private static byte[] BytesOf(EntityIdStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
