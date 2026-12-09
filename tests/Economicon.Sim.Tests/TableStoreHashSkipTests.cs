// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A store that was not written since its last hash is not hashed again (design section 6): it counts the
/// times it really was hashed, hands back the hash it has, and is hashed again after any of its own write
/// calls (work/m1-table-stores-hashing/progress.md, T1, "How a store knows it was written").
/// </summary>
public class TableStoreHashSkipTests
{
    private const int Rows = 3;
    private const int LongColumn = 0;
    private const int Fixed64Column = 1;

    private const int MoreRequests = 100;

    private static readonly NamespacedId Prices = new("test:prices");

    [Test]
    public void HashCount_OfAStoreNobodyAskedForAHashOf_IsZero()
    {
        var table = FilledTable();

        Assert.That(HashCountOfAnyStore(table), Is.Zero);
    }

    [Test]
    public void Hash_OfAStoreNotWrittenSinceItsLastHash_IsThatHashAHundredTimesMore_AndItIsNotHashedAgain()
    {
        var table = FilledTable();
        var first = table.Hash();

        var more = HashesOfAnyStore(table, MoreRequests);

        Assert.That(more, Has.Length.EqualTo(MoreRequests).And.All.EqualTo(first));
        Assert.That(HashCountOfAnyStore(table), Is.EqualTo(1));
    }

    [Test]
    public void Hash_AfterAWriteToALongColumn_IsHashedOnceMore_AndIsTheHashOfANewStoreOfTheSameValues()
    {
        var table = FilledTable();
        _ = table.Hash();

        table.Write<long>(LongColumn)[1] = 77;

        var sameValues = FilledTable();
        sameValues.Write<long>(LongColumn)[1] = 77;
        Assert.That(table.Hash(), Is.EqualTo(sameValues.Hash()));
        Assert.That(table.HashCount, Is.EqualTo(2));
    }

    [Test]
    public void Hash_AfterAWriteToAFixed64Column_IsHashedOnceMore_AndIsTheHashOfANewStoreOfTheSameValues()
    {
        var table = FilledTable();
        _ = table.Hash();

        table.Write<Fixed64>(Fixed64Column)[2] = Fixed64.Epsilon;

        var sameValues = FilledTable();
        sameValues.Write<Fixed64>(Fixed64Column)[2] = Fixed64.Epsilon;
        Assert.That(table.Hash(), Is.EqualTo(sameValues.Hash()));
        Assert.That(table.HashCount, Is.EqualTo(2));
    }

    // The mark is set by handing a column out to write, not by comparing values: a store cannot see what a
    // caller did with the span, so it is hashed again and the hash comes out the same.
    [Test]
    public void Hash_AfterAColumnWasHandedOutToWriteAndNoValueChanged_IsHashedOnceMore_AndIsTheSameHash()
    {
        var table = FilledTable();
        var before = table.Hash();

        _ = table.Write<long>(LongColumn);

        Assert.That(table.Hash(), Is.EqualTo(before));
        Assert.That(table.HashCount, Is.EqualTo(2));
    }

    [Test]
    public void Hash_AfterReadsAndAfterItsBytesWereWrittenOut_IsNotHashedAgain()
    {
        var table = FilledTable();
        var before = table.Hash();

        _ = table.Read<long>(LongColumn);
        _ = table.Read<Fixed64>(Fixed64Column);
        table.WriteBytes(new ArrayBufferWriter<byte>());

        Assert.That(table.Hash(), Is.EqualTo(before));
        Assert.That(table.HashCount, Is.EqualTo(1));
    }

    // Writing a store's bytes out is not a hash: the count is of hashes, and a snapshot does not move it.
    [Test]
    public void HashCount_AfterOnlyItsBytesWereWrittenOut_IsStillZero()
    {
        var table = FilledTable();

        table.WriteBytes(new ArrayBufferWriter<byte>());

        Assert.That(table.HashCount, Is.Zero);
    }

    private static TableStore FilledTable()
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(Fixed64));
        ReadOnlySpan<long> counts = [10, 20, 30];
        ReadOnlySpan<Fixed64> rates = [Fixed64.One, Fixed64.One + Fixed64.One, Fixed64.MaxValue];
        counts.CopyTo(table.Write<long>(LongColumn));
        rates.CopyTo(table.Write<Fixed64>(Fixed64Column));
        return table;
    }

    // What the trail sees of a store: only the store interface.
    private static ulong[] HashesOfAnyStore<TStore>(TStore store, int requests)
        where TStore : IStateStore
    {
        var hashes = new ulong[requests];
        for (var request = 0; request < requests; request++)
        {
            hashes[request] = store.Hash();
        }

        return hashes;
    }

    private static long HashCountOfAnyStore<TStore>(TStore store)
        where TStore : IStateStore => store.HashCount;
}
