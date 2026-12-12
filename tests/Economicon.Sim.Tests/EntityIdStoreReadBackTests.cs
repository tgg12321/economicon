// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The entity ID store reads its own byte form back into its allocator, so a world loaded from a snapshot
/// hands out the IDs the saved world would have handed out next, and reuses the same slots in the same order
/// (work/m2-snapshots/progress.md, T3).
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class EntityIdStoreReadBackTests
{
    private const int MaximumLive = 64;

    // The small allocator's form: the version, 2 free slots, 5 slots, 5 counters, zeros up to 8, 2 free
    // slots (EntityIdStoreTests). 16 + 20 + 4 + 8 bytes.
    private const int VersionOffset = 0;
    private const int FreeCountOffset = 4;
    private const int SlotCountOffset = 8;
    private const int CounterPaddingOffset = 36;
    private const int SmallStoreBytes = 48;

    // Enough runs that a byte allocated once a call shows.
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 100;

    // A refused read allocates its exception and the text of its message and nothing else: no array of the
    // slots the bytes claimed. Measured at 1,440 B a refusal on the owner's PC; a claimed billion slots
    // would be 4 GB.
    private const long RefusalBytesBound = 2_048;

    [Test]
    public void ReadBytes_OfAnotherStoresBytes_LeavesTwoStoresThatHashTheSame()
    {
        var saved = SmallAllocator();
        var loaded = new EntityIdStore(new EntityIdAllocator(MaximumLive));

        loaded.ReadBytes(BytesOf(saved));

        Assert.That(loaded.Hash(), Is.EqualTo(saved.Hash()));
        Assert.That(Convert.ToHexString(BytesOf(loaded)), Is.EqualTo(Convert.ToHexString(BytesOf(saved))));
    }

    [Test]
    public void ReadBytes_OfAnotherStoresBytes_HandsOutTheIdsTheSavedWorldWouldHaveHandedOutNext()
    {
        var saved = SmallAllocator();
        var loaded = new EntityIdStore(new EntityIdAllocator(MaximumLive));

        loaded.ReadBytes(BytesOf(saved));

        Assert.That(NextThree(loaded.Ids), Is.EqualTo(NextThree(saved.Ids)));
    }

    [Test]
    public void ReadBytes_OfTheBytesOfAnAllocatorThatHandedOutNothing_LeavesAStoreThatStartsFromTheFirstSlot()
    {
        var saved = new EntityIdStore(new EntityIdAllocator(MaximumLive));
        var loaded = SmallAllocator();

        loaded.ReadBytes(BytesOf(saved));

        Assert.That(loaded.Hash(), Is.EqualTo(saved.Hash()));
        Assert.That(loaded.Ids.Allocate().ToString(), Is.EqualTo("0#1"));
    }

    // The bug this catches: a read that leaves the store believing nothing wrote it, so a loaded world
    // reports the hash of the world it was built as.
    [Test]
    public void ReadBytes_IntoAStoreAlreadyHashed_MakesItsNextHashTheHashOfTheBytesRead()
    {
        var saved = SmallAllocator();
        var loaded = new EntityIdStore(new EntityIdAllocator(MaximumLive));
        var before = loaded.Hash();

        loaded.ReadBytes(BytesOf(saved));

        Assert.That(loaded.Hash(), Is.Not.EqualTo(before));
        Assert.That(loaded.Hash(), Is.EqualTo(saved.Hash()));
    }

    [Test]
    public void ReadBytes_OfBytesWithAnotherFormVersion_IsRefusedNamingTheStoreAndBothVersions()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);
        bytes[VersionOffset] = 2;

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes(bytes));

        Assert.That(
            failure.Message,
            Does.Contain("'engine:entity-ids'").And.Contain("version 1").And.Contain("version 2"));
    }

    // The bug this catches: a world taking the slot count the bytes claim and sizing its storage by it, so
    // a corrupt save asks for gigabytes before anything looks at the number.
    [Test]
    public void ReadBytes_OfBytesClaimingMoreSlotsThanTheWorldMayHoldLive_IsRefusedNamingTheMaximum()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);
        BitConverter.TryWriteBytes(bytes.AsSpan(SlotCountOffset), 1_000_000_000L);

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes(bytes));

        Assert.That(
            failure.Message,
            Does.Contain("'engine:entity-ids'").And.Contain($"{MaximumLive}").And.Contain("1000000000"));
    }

    [Test]
    public void ReadBytes_OfBytesClaimingMoreFreeSlotsThanSlots_IsRefusedNamingBothCounts()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);
        bytes[FreeCountOffset] = 6;

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'engine:entity-ids'").And.Contain("6").And.Contain("5"));
    }

    [Test]
    public void ReadBytes_OfBytesCutShort_IsRefusedNamingTheStoreAndBothLengths()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes(bytes.AsSpan()[..^1]));

        Assert.That(
            failure.Message,
            Does.Contain("'engine:entity-ids'").And.Contain($"{SmallStoreBytes} bytes")
                .And.Contain($"{SmallStoreBytes - 1}"));
    }

    [Test]
    public void ReadBytes_OfBytesWithMoreAfterTheStore_IsRefusedNamingTheStoreAndBothLengths()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes([.. bytes, 0]));

        Assert.That(
            failure.Message,
            Does.Contain("'engine:entity-ids'").And.Contain($"{SmallStoreBytes} bytes")
                .And.Contain($"{SmallStoreBytes + 1}"));
    }

    // The bug this catches: a free list that is not the slots the counters say are free, which would make a
    // loaded world hand out a slot it believes a live entity has.
    [Test]
    public void ReadBytes_OfBytesWhoseFreeListIsNotTheSlotsTheCountersSayAreFree_IsRefusedSayingSo()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);

        // The free slots are 3 and 1; slot 0 is alive on counter 1.
        bytes[SmallStoreBytes - 8] = 0;

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'engine:entity-ids'").And.Contain("free slot 0"));
    }

    // The bug this catches: two different inputs reading back as one store, which would make equal bytes and
    // equal values two different questions.
    [Test]
    public void ReadBytes_OfBytesWithSomethingInTheCountersPadding_IsRefused()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);
        bytes[CounterPaddingOffset] = 1;

        var failure = Assert.Throws<ByteFormatException>(() => store.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'engine:entity-ids'").And.Contain("zero"));
    }

    [Test]
    public void ReadBytes_OfBytesClaimingFarMoreSlotsThanTheWorldMayHold_AllocatesOnlyItsRefusal()
    {
        var store = SmallAllocator();
        var bytes = BytesOf(store);
        BitConverter.TryWriteBytes(bytes.AsSpan(SlotCountOffset), 1_000_000_000L);
        var refusals = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => refusals += Refused(store, bytes) ? 1 : 0);

        Assert.That(refusals, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(allocated / MeasuredRuns, Is.LessThan(RefusalBytesBound));
    }

    // Five IDs handed out, then the second and the fourth taken back: a state with free slots, in the order
    // the next allocations take them (EntityIdStoreTests).
    private static EntityIdStore SmallAllocator()
    {
        var ids = new EntityIdAllocator(MaximumLive);
        var handedOut = new[] { ids.Allocate(), ids.Allocate(), ids.Allocate(), ids.Allocate(), ids.Allocate() };
        ids.Remove(handedOut[1]);
        ids.Remove(handedOut[3]);
        return new EntityIdStore(ids);
    }

    private static string[] NextThree(EntityIdAllocator ids)
    {
        var handedOut = new string[3];
        for (var i = 0; i < handedOut.Length; i++)
        {
            handedOut[i] = ids.Allocate().ToString();
        }

        return handedOut;
    }

    // The read's own allocation, with none of NUnit's assertion machinery on the count.
    private static bool Refused(EntityIdStore store, byte[] bytes)
    {
        try
        {
            store.ReadBytes(bytes);
        }
        catch (ByteFormatException)
        {
            return true;
        }

        return false;
    }

    private static byte[] BytesOf(EntityIdStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
