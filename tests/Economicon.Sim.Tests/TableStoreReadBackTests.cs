// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Content;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A table store reads its own byte form back, so a world loaded from a snapshot holds the values the saved
/// world held: the bytes are refused unless they are a table of exactly the shape the store was registered
/// with (work/m2-snapshots/progress.md, T3).
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class TableStoreReadBackTests
{
    private const int SmallRows = 3;

    // The header of the small table: the version, 2 columns, 3 rows, a type code each, zeros up to 8.
    private const int VersionOffset = 0;
    private const int ColumnCountOffset = 4;
    private const int RowCountOffset = 8;
    private const int FirstTypeCodeOffset = 16;
    private const int HeaderPaddingOffset = 18;

    // 24 bytes of header and two columns of 3 rows of 8 bytes: the one length the small table's form has.
    private const int SmallTableBytes = 72;

    // Enough runs that a byte allocated once a call shows.
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 100;

    // A read that is refused allocates its exception and the text of its message, and nothing else: no
    // array of the count the bytes claimed. Measured at 1,256 B a refusal on the owner's PC; the bound
    // leaves room for a longer message, and the claimed billion rows would be 8 GB.
    private const long RefusalBytesBound = 2_048;

    // The large grid table of autosave-load's shape (progress.md, T1): 1,000,000 rows by 4 columns of 8
    // bytes, read as a 1,000 by 1,000 grid. Its 32,000,024 bytes go straight into the columns that are
    // already there, so the read allocates nothing at all.
    private const int LargeGridSide = 1_000;
    private const int LargeGridRows = LargeGridSide * LargeGridSide;
    private const int LargeGridColumns = 4;
    private const long LargeGridBytesBound = 0;
    private const int LargeGridWarmUpRuns = 1;
    private const int LargeGridMeasuredRuns = 3;

    private static readonly NamespacedId Prices = new("test:prices");

    [Test]
    public void ReadBytes_OfAnotherTablesBytes_LeavesTwoTablesThatHashTheSame()
    {
        var written = SmallTable();
        var read = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));

        read.ReadBytes(BytesOf(written));

        Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
        Assert.That(Convert.ToHexString(BytesOf(read)), Is.EqualTo(Convert.ToHexString(BytesOf(written))));
    }

    [Test]
    public void ReadBytes_OfAnotherTablesBytes_GivesBackEveryColumnsValues()
    {
        var written = SmallTable();
        var read = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));

        read.ReadBytes(BytesOf(written));

        Assert.That(read.Read<long>(0).ToArray(), Is.EqualTo(written.Read<long>(0).ToArray()));
        Assert.That(read.Read<Fixed64>(1).ToArray(), Is.EqualTo(written.Read<Fixed64>(1).ToArray()));
    }

    // A grid shape is registration data and in no byte of the form, so a grid-shaped store reads the same
    // bytes back and keeps the shape it was registered with.
    [Test]
    public void ReadBytes_OfAGridShapedTablesBytes_LeavesTwoTablesThatHashTheSameAndKeepsTheShape()
    {
        var shape = new GridShape(2, 3);
        var written = new TableStore(Prices, rowCount: 6, shape, typeof(long));
        written.Write<long>(0)[4] = 7;
        var read = new TableStore(Prices, rowCount: 6, shape, typeof(long));

        read.ReadBytes(BytesOf(written));

        Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
        Assert.That(read.Shape, Is.EqualTo(shape));
    }

    [Test]
    public void ReadBytes_OfATableOfContentReferences_GivesBackEveryReference()
    {
        var written = new TableStore(Prices, rowCount: 2, typeof(ContentRef));
        written.Write<ContentRef>(0)[1] = ContentRef.Of(41);
        var read = new TableStore(Prices, rowCount: 2, typeof(ContentRef));

        read.ReadBytes(BytesOf(written));

        Assert.That(read.Read<ContentRef>(0).ToArray(), Is.EqualTo(new[] { ContentRef.None, ContentRef.Of(41) }));
    }

    // The bug this catches: a read that leaves the table believing nothing wrote it, so its next hash is the
    // one it had before the read and a restored world reports the hash of the world it was built as.
    [Test]
    public void ReadBytes_IntoATableAlreadyHashed_MakesItsNextHashTheHashOfTheBytesRead()
    {
        var written = SmallTable();
        var read = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));
        var before = read.Hash();

        read.ReadBytes(BytesOf(written));

        Assert.That(read.Hash(), Is.Not.EqualTo(before));
        Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
    }

    [Test]
    public void ReadBytes_OfBytesCutShort_IsRefusedNamingTheStoreAndBothLengths()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes(bytes.AsSpan()[..^1]));

        Assert.That(
            failure.Message,
            Does.Contain("'test:prices'").And.Contain($"{SmallTableBytes} bytes").And.Contain($"{SmallTableBytes - 1}"));
    }

    [Test]
    public void ReadBytes_OfBytesWithNothingInThem_IsRefusedNamingTheStoreAndBothLengths()
    {
        var table = SmallTable();

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes([]));

        Assert.That(failure.Message, Does.Contain("'test:prices'").And.Contain($"{SmallTableBytes} bytes"));
    }

    [Test]
    public void ReadBytes_OfBytesWithAnotherFormVersion_IsRefusedNamingTheStoreAndBothVersions()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);
        bytes[VersionOffset] = 2;

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'test:prices'").And.Contain("version 1").And.Contain("version 2"));
    }

    [Test]
    public void ReadBytes_OfBytesWithAnotherColumnCount_IsRefusedNamingTheStoreAndBothCounts()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);
        bytes[ColumnCountOffset] = 3;

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'test:prices'").And.Contain("2 columns").And.Contain("of 3"));
    }

    [Test]
    public void ReadBytes_OfBytesWithAnotherRowCount_IsRefusedNamingTheStoreAndBothCounts()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);
        bytes[RowCountOffset] = 2;

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'test:prices'").And.Contain("3 rows").And.Contain("of 2"));
    }

    // The bug this catches: a column of rates read as whole numbers, which would restore every value as
    // something else and still hash to a number the world accepted.
    [Test]
    public void ReadBytes_OfBytesThatNameAnotherColumnType_IsRefusedNamingTheColumn()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);
        bytes[FirstTypeCodeOffset + 1] = 1;

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'test:prices'").And.Contain("column 1"));
    }

    // The bug this catches: two different inputs reading back as one table, which would make equal bytes and
    // equal values two different questions.
    [Test]
    public void ReadBytes_OfBytesWithSomethingInTheHeadersPadding_IsRefused()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);
        bytes[HeaderPaddingOffset] = 1;

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'test:prices'").And.Contain("zero"));
    }

    [Test]
    public void ReadBytes_OfBytesWithMoreAfterTheTable_IsRefusedNamingTheStoreAndBothLengths()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);

        var failure = Assert.Throws<ByteFormatException>(() => table.ReadBytes([.. bytes, 0]));

        Assert.That(
            failure.Message,
            Does.Contain("'test:prices'").And.Contain($"{SmallTableBytes} bytes").And.Contain($"{SmallTableBytes + 1}"));
    }

    // Nothing of a refused read is sized by a count the bytes claimed: the row count says a billion rows and
    // the read is over before any memory is taken for them.
    [Test]
    public void ReadBytes_OfBytesClaimingFarMoreRowsThanTheTableHas_AllocatesOnlyItsRefusal()
    {
        var table = SmallTable();
        var bytes = BytesOf(table);
        BitConverter.TryWriteBytes(bytes.AsSpan(RowCountOffset), 1_000_000_000L);

        var refusals = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => refusals += Refused(table, bytes) ? 1 : 0);

        Assert.That(refusals, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(allocated / MeasuredRuns, Is.LessThan(RefusalBytesBound));
    }

    // The 32 MB store of autosave-load's shape: its bytes go into the arrays the table already has.
    [Test]
    public void ReadBytes_OfTheLargeGridTablesBytes_AllocatesNothing()
    {
        var table = LargeGridTable();
        var bytes = BytesOf(table);

        var allocated = Allocation.Measure(
            LargeGridWarmUpRuns, LargeGridMeasuredRuns, _ => table.ReadBytes(bytes));

        Assert.That(allocated, Is.EqualTo(LargeGridBytesBound));
    }

    [Test]
    public void ReadBytes_OfTheLargeGridTablesBytes_LeavesTwoTablesThatHashTheSame()
    {
        var written = LargeGridTable();
        var read = NewLargeGridTable();

        read.ReadBytes(BytesOf(written));

        Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
    }

    private static TableStore SmallTable()
    {
        var table = new TableStore(Prices, SmallRows, typeof(long), typeof(Fixed64));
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

    private static TableStore LargeGridTable()
    {
        var table = NewLargeGridTable();

        // Values that differ by row and by column, so a read that put a column in the wrong place or lost
        // its last rows gives another hash.
        for (var column = 0; column < LargeGridColumns; column++)
        {
            var values = table.Write<long>(column);
            for (var row = 0; row < values.Length; row++)
            {
                values[row] = ((long)column << 32) | (uint)row;
            }
        }

        return table;
    }

    private static TableStore NewLargeGridTable() =>
        new(
            new NamespacedId("test:autosave-grid"),
            LargeGridRows,
            new GridShape(LargeGridSide, LargeGridSide),
            typeof(long),
            typeof(long),
            typeof(long),
            typeof(long));

    // The read's own allocation, with none of NUnit's assertion machinery on the count.
    private static bool Refused(TableStore table, byte[] bytes)
    {
        try
        {
            table.ReadBytes(bytes);
        }
        catch (ByteFormatException)
        {
            return true;
        }

        return false;
    }

    private static byte[] BytesOf(TableStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
