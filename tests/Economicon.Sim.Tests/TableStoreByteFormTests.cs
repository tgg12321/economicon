// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.IO.Hashing;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The table store's fixed byte form and its hash: the same bytes and the same number on every machine for
/// the same layout and values (work/m1-table-stores-hashing/progress.md, T1, "The form, version 1").
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class TableStoreByteFormTests
{
    // The small table's form, laid out by hand from the form's table, every number little-endian. CI holds
    // Windows x64, Linux x64 and macOS ARM64 to these bytes.
    private const string BytesOfTheSmallTable =
        "01000000" // the form's version, 1
        + "02000000" // 2 columns
        + "0300000000000000" // 3 rows
        + "0102" // one type code per column: long, Fixed64
        + "000000000000" // zero bytes up to the next multiple of 8
        + "0100000000000000" + "FEFFFFFFFFFFFFFF" + "0807060504030201" // column 0: 1, -2, 0x0102030405060708
        + "0000000001000000" + "0100000000000000" + "0000000000000080"; // column 1: one, the smallest step, the lowest value

    // xxHash3 (64 bits, seed 0) of those bytes, computed by the package in a scratch program from bytes an
    // explicit little-endian encoder wrote, never through the table store (progress.md, T3).
    private const ulong HashOfTheSmallTable = 0x9B5BFBB9D00BCE89;

    private const int SmallRows = 3;

    // Enough runs that a byte allocated once a call shows.
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 100;

    private static readonly NamespacedId Prices = new("test:prices");

    [Test]
    public void WriteBytes_OfASmallTable_AreTheFormsBytesOnEveryMachine()
    {
        var table = SmallTable();

        Assert.That(Convert.ToHexString(BytesOfAnyStore(table)), Is.EqualTo(BytesOfTheSmallTable));
    }

    // The header alone (no rows): the version, the column count, the row count, a code per column, then zero
    // bytes up to a multiple of 8, so every column block starts where a reader can map it.
    [TestCase(0, "01000000" + "00000000" + "0000000000000000")]
    [TestCase(1, "01000000" + "01000000" + "0000000000000000" + "0100000000000000")]
    [TestCase(8, "01000000" + "08000000" + "0000000000000000" + "0101010101010101")]
    [TestCase(9, "01000000" + "09000000" + "0000000000000000" + "0101010101010101" + "0100000000000000")]
    public void WriteBytes_OfATableWithNoRows_IsTheHeaderPaddedWithZerosToAMultipleOfEight(int columns, string header)
    {
        var table = new TableStore(Prices, 0, Enumerable.Repeat(typeof(long), columns).ToArray());

        Assert.That(Convert.ToHexString(BytesOfAnyStore(table)), Is.EqualTo(header));
    }

    [Test]
    public void WriteBytes_OfATableThatReachedTheSameValuesByOtherWrites_AreTheSameBytes()
    {
        var table = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));
        table.Write<Fixed64>(1).Fill(Fixed64.MaxValue);
        table.Write<long>(0).Fill(long.MaxValue);
        _ = BytesOfAnyStore(table);
        _ = table.Hash();

        FillAsTheSmallTable(table);

        Assert.That(Convert.ToHexString(BytesOfAnyStore(table)), Is.EqualTo(BytesOfTheSmallTable));
    }

    [Test]
    public void WriteBytes_ToAWriterThatHoldsBytesAlready_AddsTheFormAfterThem()
    {
        var writer = new ArrayBufferWriter<byte>();
        writer.Write<byte>([0xAA, 0xBB]);

        SmallTable().WriteBytes(writer);

        Assert.That(Convert.ToHexString(writer.WrittenSpan), Is.EqualTo("AABB" + BytesOfTheSmallTable));
    }

    [Test]
    public void Hash_OfASmallTable_IsTheSameNumberOnEveryMachine()
    {
        var table = SmallTable();

        Assert.That(HashOfAnyStore(table), Is.EqualTo(HashOfTheSmallTable));
    }

    [Test]
    public void Hash_AskedForAgain_IsTheSameNumber()
    {
        var table = SmallTable();
        _ = table.Hash();

        Assert.That(table.Hash(), Is.EqualTo(HashOfTheSmallTable));
    }

    // 1,000 rows: column blocks of 8,000 bytes, past xxHash3's short-input paths and across its 1,024-byte
    // blocks, with the header and each column handed to the hash as separate pieces.
    [TestCase(0)]
    [TestCase(SmallRows)]
    [TestCase(1_000)]
    public void Hash_OfATable_IsXxHash3OfExactlyTheBytesItWrites(int rows)
    {
        var table = TableOfThreeColumns(rows);

        Assert.That(table.Hash(), Is.EqualTo(XxHash3.HashToUInt64(BytesOfAnyStore(table))));
    }

    [TestCase(0)]
    [TestCase(1)]
    public void Hash_OneValueChangedInALongColumn_IsAnotherHash(int column)
    {
        var table = TableOfThreeColumns(SmallRows);
        var before = table.Hash();

        table.Write<long>(column)[SmallRows - 1] ^= 1;

        Assert.That(table.Hash(), Is.Not.EqualTo(before));
    }

    [Test]
    public void Hash_OneValueChangedInAFixed64Column_IsAnotherHash()
    {
        var table = TableOfThreeColumns(SmallRows);
        var before = table.Hash();

        table.Write<Fixed64>(2)[0] = Fixed64.Epsilon;

        Assert.That(table.Hash(), Is.Not.EqualTo(before));
    }

    [Test]
    public void Hash_OfTheSameValuesInMoreRows_IsAnotherHash()
    {
        var three = new TableStore(Prices, 3, typeof(long));
        var four = new TableStore(Prices, 4, typeof(long));

        Assert.That(four.Hash(), Is.Not.EqualTo(three.Hash()));
    }

    // Six zero cells either way, and a header of the same length: only the counts in the header differ.
    [Test]
    public void Hash_OfTheSameCellsInMoreColumnsOfFewerRows_IsAnotherHash()
    {
        var twoColumns = new TableStore(Prices, 3, typeof(long), typeof(long));
        var threeColumns = new TableStore(Prices, 2, typeof(long), typeof(long), typeof(long));

        Assert.That(threeColumns.Hash(), Is.Not.EqualTo(twoColumns.Hash()));
    }

    // The same zero bytes in every cell: only the columns' type codes in the header differ.
    [Test]
    public void Hash_OfAFixed64ColumnWhereALongColumnWas_IsAnotherHash()
    {
        var longFirst = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));
        var fixedFirst = new TableStore(Prices, SmallRows, typeof(Fixed64), typeof(long));

        Assert.That(fixedFirst.Hash(), Is.Not.EqualTo(longFirst.Hash()));
    }

    // The store's ID is not in the form: the trail and a snapshot key the bytes by it (progress.md, T1).
    [Test]
    public void Hash_OfTheSameTableUnderAnotherId_IsTheSameNumber()
    {
        var table = new TableStore(new NamespacedId("test:wages"), SmallRows, typeof(long), typeof(Fixed64));
        FillAsTheSmallTable(table);

        Assert.That(table.Hash(), Is.EqualTo(HashOfTheSmallTable));
    }

    [Test]
    public void Hash_AfterWarmUp_AllocatesNothing()
    {
        var table = TableOfThreeColumns(1_000);
        ulong latest = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => latest = WriteThenHash(table, run));

        Assert.That(allocated, Is.Zero);

        // The hash left the measured call and is the hash of what the last run wrote: proof the calls really
        // ran and were not elided.
        Assert.That(latest, Is.EqualTo(XxHash3.HashToUInt64(BytesOfAnyStore(table))));
    }

    private static TableStore SmallTable()
    {
        var table = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));
        FillAsTheSmallTable(table);
        return table;
    }

    private static void FillAsTheSmallTable(TableStore table)
    {
        ReadOnlySpan<long> counts = [1, -2, 0x0102030405060708];
        ReadOnlySpan<Fixed64> rates = [Fixed64.One, Fixed64.Epsilon, Fixed64.MinValue];
        counts.CopyTo(table.Write<long>(0));
        rates.CopyTo(table.Write<Fixed64>(1));
    }

    // Two long columns and a Fixed64 column, every cell another value.
    private static TableStore TableOfThreeColumns(int rows)
    {
        var table = new TableStore(Prices, rows, typeof(long), typeof(long), typeof(Fixed64));
        var stock = table.Write<long>(0);
        var sold = table.Write<long>(1);
        var price = table.Write<Fixed64>(2);
        for (var row = 0; row < rows; row++)
        {
            stock[row] = row + 1;
            sold[row] = -row - 1;
            price[row] = Fixed64.FromRaw(long.MaxValue - row);
        }

        return table;
    }

    private static ulong WriteThenHash(TableStore table, int run)
    {
        table.Write<long>(0)[0] = run;
        return table.Hash();
    }

    // What the trail and a snapshot see of a store: only the store interface.
    private static byte[] BytesOfAnyStore<TStore>(TStore store)
        where TStore : IStateStore
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }

    private static ulong HashOfAnyStore<TStore>(TStore store)
        where TStore : IStateStore => store.Hash();
}
