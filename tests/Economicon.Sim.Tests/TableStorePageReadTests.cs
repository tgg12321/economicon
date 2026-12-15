// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A query over a saved game wants one page of one store, so a table store reads just those rows out of its
/// byte form, asking for the bytes it needs rather than being handed all of them
/// (work/m2-queries-watches/questions.md, Q26).
/// </summary>
public class TableStorePageReadTests
{
    private const int SmallRows = 3;
    private const int SmallColumns = 2;

    // 16 bytes of version, counts and a type code each, padded to a multiple of 8.
    private const int SmallHeaderBytes = 24;
    private const int ValueBytes = 8;
    private const int RowCountOffset = 8;
    private const int SecondRow = 1;
    private const int OneRow = 1;
    private const int SmallTableBytes = SmallHeaderBytes + (SmallColumns * SmallRows * ValueBytes);

    private static readonly NamespacedId Prices = new("test:prices");

    /// <summary>Catches a read that puts the row it asked for anywhere but the row it belongs to.</summary>
    [Test]
    public void ReadRowsOfBytes_OneRowOfATablesBytes_GivesThatRowAndLeavesTheOthersAlone()
    {
        var written = SmallTable();
        var bytes = BytesOf(written);
        var read = NewSmallTable();

        read.ReadRowsOfBytes(SecondRow, OneRow, SmallTableBytes, RangesOf(bytes, []));

        Assert.Multiple(() =>
        {
            Assert.That(read.Read<long>(0).ToArray(), Is.EqualTo(new long[] { 0, -2, 0 }));
            Assert.That(
                read.Read<Fixed64>(1).ToArray(),
                Is.EqualTo(new[] { default(Fixed64), Fixed64.Epsilon, default }));
        });
    }

    /// <summary>
    /// Catches a read that takes the whole store to answer for one row, which is what the whole snapshot's
    /// read already does and what costs the query budget.
    /// </summary>
    [Test]
    public void ReadRowsOfBytes_OneRowOfATablesBytes_AsksForTheHeaderAndThatRowOfEachColumnOnly()
    {
        var bytes = BytesOf(SmallTable());
        var asked = new List<(long At, int Length)>();

        NewSmallTable().ReadRowsOfBytes(SecondRow, OneRow, SmallTableBytes, RangesOf(bytes, asked));

        Assert.That(asked, Is.EqualTo(new (long, int)[]
        {
            (0, SmallHeaderBytes),
            (SmallHeaderBytes + (SecondRow * ValueBytes), ValueBytes),
            (SmallHeaderBytes + ((SmallRows + SecondRow) * ValueBytes), ValueBytes),
        }));
    }

    /// <summary>
    /// Catches a read that trusts the header, which would hand a query the bytes of whatever happens to sit
    /// where this table's rows would have been.
    /// </summary>
    [Test]
    public void ReadRowsOfBytes_OfATableOfAnotherShape_IsRefusedNamingTheRowCount()
    {
        var bytes = BytesOf(SmallTable());
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(RowCountOffset), SmallRows + 1);

        var refusal = Assert.Throws<ByteFormatException>(() =>
            NewSmallTable().ReadRowsOfBytes(SecondRow, OneRow, SmallTableBytes, RangesOf(bytes, [])));

        Assert.That(refusal.What, Is.EqualTo("TableStore.RowCount"));
    }

    /// <summary>
    /// Catches a read that believes a store's recorded length: too short a one would have it reading rows
    /// out of the bytes of whatever follows the store.
    /// </summary>
    [Test]
    public void ReadRowsOfBytes_OfAStoreShorterThanTheShapeWrites_IsRefusedBeforeItAsksForAnything()
    {
        var bytes = BytesOf(SmallTable());
        var asked = new List<(long At, int Length)>();

        var refusal = Assert.Throws<ByteFormatException>(() => NewSmallTable()
            .ReadRowsOfBytes(SecondRow, OneRow, SmallTableBytes - ValueBytes, RangesOf(bytes, asked)));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("TableStore"));
            Assert.That(asked, Is.Empty);
        });
    }

    [Test]
    public void ReadRowsOfBytes_OfRowsPastTheTablesLast_IsRefusedAsAnArgument()
    {
        var bytes = BytesOf(SmallTable());
        var read = NewSmallTable();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            read.ReadRowsOfBytes(SmallRows - 1, OneRow + 1, SmallTableBytes, RangesOf(bytes, [])));
    }

    // Hands out ranges of a store's byte form the way a snapshot on disk does, noting what was asked for.
    private static StoreByteRange RangesOf(byte[] bytes, List<(long At, int Length)> asked) => (at, into) =>
    {
        asked.Add((at, into.Length));
        bytes.AsSpan((int)at, into.Length).CopyTo(into);
    };

    private static TableStore NewSmallTable() =>
        new(Prices, SmallRows, typeof(long), typeof(Fixed64));

    private static TableStore SmallTable()
    {
        var table = NewSmallTable();
        var whole = table.Write<long>(0);
        whole[0] = 1;
        whole[1] = -2;
        whole[2] = 0x0102030405060708;
        var rates = table.Write<Fixed64>(1);
        rates[0] = Fixed64.One;
        rates[1] = Fixed64.Epsilon;
        rates[2] = Fixed64.MinValue;
        return table;
    }

    private static byte[] BytesOf(TableStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
