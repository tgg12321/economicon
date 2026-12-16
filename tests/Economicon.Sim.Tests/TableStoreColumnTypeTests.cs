// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The types a table store's columns hold: the eight-byte ones a world's lockstep state is made of, the two
/// IEEE 754 ones a tier A store needs, and the narrow whole numbers, each taking as many bytes in the
/// table's memory and in its byte form as its values are wide (work/m2-tier-a-stores/goal.md).
/// </summary>
public class TableStoreColumnTypeTests
{
    private const int Rows = 2;

    // The columns of a table of one column of every type, in the order of their codes in the byte form.
    private const int WholeColumn = 0;
    private const int ExactColumn = 1;
    private const int ContentColumn = 2;
    private const int Binary64Column = 3;
    private const int Binary32Column = 4;
    private const int IntColumn = 5;
    private const int UnsignedIntColumn = 6;
    private const int ShortColumn = 7;
    private const int UnsignedShortColumn = 8;
    private const int SignedByteColumn = 9;
    private const int ByteColumn = 10;

    // 16 bytes of version and counts, a type code for each of the eleven columns, padded to a multiple of 8.
    private const int HeaderBytesOfEveryType = 32;
    private const int RowCountOffset = 8;
    private const int TypeCodesOffset = 16;
    private const byte CodeNoColumnHolds = 12;

    // What a table of one column of every type writes for one row: 8 + 8 + 8 + 8 + 4 + 4 + 4 + 2 + 2 + 1 + 1.
    private const int RowBytesOfEveryType = 50;

    // More rows of eight-byte values than one array holds bytes, so the column cannot be made.
    private const int RowsPastOneArray = 300_000_000;

    private const int SecondRow = 1;
    private const int OneRow = 1;

    // What crafted bytes name as their row count instead of the rows they hold: one row fewer, and more
    // rows than any column's bytes fit in. Neither can be the count the value block that follows holds.
    private const ulong RowsNamedBelowWhatTheBytesHold = 1;
    private const ulong RowsNamedPastEveryColumn = 2_000_000_000;

    // 24 bytes of header and two rows of one eight-byte value: the form of the smallest table whose value
    // block divides evenly by its row width while naming a row count the block can disagree with.
    private const int WholeColumnTableBytes = 40;

    private static readonly NamespacedId Prices = new("test:prices");

    // Two values for every column: the widest value of its type and a small one, so a read at the wrong
    // width or from the wrong place cannot give the value that belongs there.
    private static readonly long[] WholeValues = [long.MinValue, 1];
    private static readonly Fixed64[] ExactValues = [Fixed64.One, Fixed64.MinValue];
    private static readonly ContentRef[] ContentValues = [ContentRef.Of(7), ContentRef.None];
    private static readonly double[] Binary64Values = [-1.5, double.MaxValue];
    private static readonly float[] Binary32Values = [0.5f, float.MinValue];
    private static readonly int[] IntValues = [int.MinValue, 7];
    private static readonly uint[] UnsignedIntValues = [uint.MaxValue, 9];
    private static readonly short[] ShortValues = [short.MinValue, 11];
    private static readonly ushort[] UnsignedShortValues = [ushort.MaxValue, 13];
    private static readonly sbyte[] SignedByteValues = [sbyte.MinValue, 15];
    private static readonly byte[] ByteValues = [byte.MaxValue, 17];

    /// <summary>
    /// Catches a column read at the wrong width, which would give the wrong value for every row but the
    /// first, and a column whose bytes were never made as wide as its values.
    /// </summary>
    [Test]
    public void ReadAndWrite_AColumnOfEveryTypeAColumnHolds_KeepEveryValueWritten()
    {
        var table = Filled(NewTableOfEveryType());

        Assert.Multiple(() =>
        {
            Assert.That(table.Read<long>(WholeColumn).ToArray(), Is.EqualTo(WholeValues));
            Assert.That(table.Read<Fixed64>(ExactColumn).ToArray(), Is.EqualTo(ExactValues));
            Assert.That(table.Read<ContentRef>(ContentColumn).ToArray(), Is.EqualTo(ContentValues));
            Assert.That(table.Read<double>(Binary64Column).ToArray(), Is.EqualTo(Binary64Values));
            Assert.That(table.Read<float>(Binary32Column).ToArray(), Is.EqualTo(Binary32Values));
            Assert.That(table.Read<int>(IntColumn).ToArray(), Is.EqualTo(IntValues));
            Assert.That(table.Read<uint>(UnsignedIntColumn).ToArray(), Is.EqualTo(UnsignedIntValues));
            Assert.That(table.Read<short>(ShortColumn).ToArray(), Is.EqualTo(ShortValues));
            Assert.That(table.Read<ushort>(UnsignedShortColumn).ToArray(), Is.EqualTo(UnsignedShortValues));
            Assert.That(table.Read<sbyte>(SignedByteColumn).ToArray(), Is.EqualTo(SignedByteValues));
            Assert.That(table.Read<byte>(ByteColumn).ToArray(), Is.EqualTo(ByteValues));
        });
    }

    /// <summary>
    /// Catches a narrow column handed out over the bytes of a wide one: as many values as the table has
    /// rows, however wide one of them is.
    /// </summary>
    [Test]
    public void Read_AColumnOfEveryWidth_GivesOneValuePerRowOfTheTable()
    {
        var table = NewTableOfEveryType();

        Assert.Multiple(() =>
        {
            Assert.That(table.Read<long>(WholeColumn).Length, Is.EqualTo(Rows));
            Assert.That(table.Read<int>(IntColumn).Length, Is.EqualTo(Rows));
            Assert.That(table.Read<short>(ShortColumn).Length, Is.EqualTo(Rows));
            Assert.That(table.Read<byte>(ByteColumn).Length, Is.EqualTo(Rows));
        });
    }

    /// <summary>
    /// Catches a read that only sees how wide a value is: the bytes of a column of any type reinterpret as
    /// any other type of that width, so a fractional column would read as whole numbers and a signed one as
    /// unsigned without a word of complaint.
    /// </summary>
    [Test]
    public void Read_AColumnAsAnotherTypeOfTheSameWidth_IsRefusedNamingBothTypes()
    {
        var table = NewTableOfEveryType();

        Assert.Multiple(() =>
        {
            Assert.That(
                () => table.Read<long>(Binary64Column).Length,
                Throws.ArgumentException.With.Message.Contains(typeof(long).FullName));
            Assert.That(() => table.Read<uint>(IntColumn).Length, Throws.ArgumentException);
            Assert.That(() => table.Read<short>(UnsignedShortColumn).Length, Throws.ArgumentException);
            Assert.That(() => table.Read<byte>(SignedByteColumn).Length, Throws.ArgumentException);
            Assert.That(() => table.Read<int>(WholeColumn).Length, Throws.ArgumentException);
        });
    }

    /// <summary>
    /// Catches a refusal that names only some of the types, which leaves whoever registered the store
    /// guessing which one to use.
    /// </summary>
    [TestCase(typeof(long))]
    [TestCase(typeof(Fixed64))]
    [TestCase(typeof(ContentRef))]
    [TestCase(typeof(double))]
    [TestCase(typeof(float))]
    [TestCase(typeof(int))]
    [TestCase(typeof(uint))]
    [TestCase(typeof(short))]
    [TestCase(typeof(ushort))]
    [TestCase(typeof(sbyte))]
    [TestCase(typeof(byte))]
    public void Construct_WithATypeNoColumnHolds_IsRefusedNamingEveryTypeAColumnHolds(Type held) =>
        Assert.That(
            () => new TableStore(Prices, Rows, typeof(decimal)),
            Throws.ArgumentException.With.Message.Contains(held.FullName));

    /// <summary>
    /// Catches a column type matched by the whole number an enum is built on: an enum's values are the
    /// enum's, not the table's, and nothing that reads the table back would know which enum it was.
    /// </summary>
    [Test]
    public void Construct_WithAnEnumOfATypeAColumnHolds_IsRefused() =>
        Assert.That(
            () => new TableStore(Prices, Rows, typeof(StoredValueKind)),
            Throws.ArgumentException.With.Message.Contains(typeof(StoredValueKind).FullName));

    /// <summary>
    /// Catches a column made short of the table's rows: a column is its bytes, and more rows than one array
    /// holds bytes is the boundary of the table store, not a column that silently stops.
    /// </summary>
    [Test]
    public void Construct_WithMoreRowsThanOneColumnsBytesFitIn_IsRefusedNamingTheRows() =>
        Assert.That(
            () => new TableStore(Prices, RowsPastOneArray, typeof(long)),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("300000000"));

    /// <summary>
    /// Catches a form that spends eight bytes on every value whatever its type, which is what makes a table
    /// of narrow columns worth having.
    /// </summary>
    [Test]
    public void WriteBytes_OfATableOfANarrowColumnAndAWideOne_PutsEachColumnsValuesAtTheirOwnWidth()
    {
        var table = new TableStore(Prices, Rows, typeof(byte), typeof(long));
        var counts = table.Write<byte>(0);
        counts[0] = 0xAB;
        counts[1] = 0xCD;
        var whole = table.Write<long>(1);
        whole[0] = 1;
        whole[1] = 2;

        Assert.That(Described(BytesOf(table)), Is.EqualTo(
            "0000: 01 00 00 00 02 00 00 00\n"
            + "0008: 02 00 00 00 00 00 00 00\n"
            + "0010: 0b 01 00 00 00 00 00 00\n"
            + "0018: ab cd 01 00 00 00 00 00\n"
            + "0020: 00 00 02 00 00 00 00 00\n"
            + "0028: 00 00\n"));
    }

    // The form of a table of one column of every type, frozen in a committed file: a saved game, a replay or
    // another machine's snapshot is read against it, so a byte of it moving is a break
    // (work/m2-tier-a-stores/progress.md, T2).
    [Test]
    public void WriteBytes_OfATableOfEveryColumnType_IsTheBytesOfTheGoldenFile() =>
        Golden.Verify(Described(BytesOf(Filled(NewTableOfEveryType()))), "TableStore.EveryColumnType.Bytes");

    /// <summary>Catches a read back that puts a column's bytes anywhere but where that column was written.</summary>
    [Test]
    public void ReadBytes_OfTheBytesOfATableOfEveryColumnType_IsTheSameValuesAndHash()
    {
        var written = Filled(NewTableOfEveryType());
        var read = NewTableOfEveryType();

        read.ReadBytes(BytesOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(read.Read<double>(Binary64Column).ToArray(), Is.EqualTo(Binary64Values));
            Assert.That(read.Read<byte>(ByteColumn).ToArray(), Is.EqualTo(ByteValues));
            Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
        });
    }

    /// <summary>
    /// Catches a table rebuilt from bytes whose columns are not the types the bytes name, which is how a
    /// saved tier A store comes back.
    /// </summary>
    [Test]
    public void OfTheFormIn_TheBytesOfATableOfEveryColumnType_IsATableOfTheSameColumnsAndValues()
    {
        var written = Filled(NewTableOfEveryType());

        var read = TableStore.OfTheFormIn(Prices, BytesOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(read.ColumnCount, Is.EqualTo(written.ColumnCount));
            Assert.That(read.ColumnTypeAt(Binary32Column), Is.EqualTo(typeof(float)));
            Assert.That(read.ColumnTypeAt(UnsignedShortColumn), Is.EqualTo(typeof(ushort)));
            Assert.That(read.Read<float>(Binary32Column).ToArray(), Is.EqualTo(Binary32Values));
            Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
        });
    }

    /// <summary>
    /// Catches a read that takes any byte as a type code, which would hand out a column of whatever type
    /// happened to be first on the list.
    /// </summary>
    [Test]
    public void OfTheFormIn_BytesNamingATypeCodeNoColumnHolds_IsRefusedNamingEveryTypeAColumnHolds()
    {
        var bytes = BytesOf(Filled(NewTableOfEveryType()));
        bytes[TypeCodesOffset] = CodeNoColumnHolds;

        var refusal = Assert.Throws<ByteFormatException>(() => TableStore.OfTheFormIn(Prices, bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("TableStore.ColumnType"));
            Assert.That(refusal.Message, Does.Contain(typeof(byte).FullName).And.Contain(typeof(Fixed64).FullName));
        });
    }

    /// <summary>
    /// Catches a read that takes the header's row count on trust whenever the value block happens to divide
    /// evenly by the row width: these bytes hold two rows and say one, and a table of the count they say
    /// would be made and then filled from a block of another length.
    /// </summary>
    [Test]
    public void OfTheFormIn_BytesNamingFewerRowsThanTheyHold_IsRefusedNamingTheRowCount()
    {
        var bytes = BytesOfAWholeColumnTable();
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(RowCountOffset), RowsNamedBelowWhatTheBytesHold);

        var refusal = Assert.Throws<ByteFormatException>(() => TableStore.OfTheFormIn(Prices, bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("TableStore.RowCount"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"{RowsNamedBelowWhatTheBytesHold} rows"))
                    .And.Contain(string.Create(CultureInfo.InvariantCulture, $"{WholeColumnTableBytes} bytes")));
        });
    }

    /// <summary>
    /// Catches the same read from the other side: a header naming two billion rows over a value block of
    /// two rows, which is 16 GB of columns asked for on the strength of eight bytes out of a save file. The
    /// refusal has to be this one, named for the row count, and not whatever a column that size does.
    /// </summary>
    [Test]
    public void OfTheFormIn_BytesNamingFarMoreRowsThanTheyHold_IsRefusedNamingTheRowCount()
    {
        var bytes = BytesOfAWholeColumnTable();
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(RowCountOffset), RowsNamedPastEveryColumn);

        var refusal = Assert.Throws<ByteFormatException>(() => TableStore.OfTheFormIn(Prices, bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("TableStore.RowCount"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"{RowsNamedPastEveryColumn} rows")));
        });
    }

    /// <summary>
    /// Catches a page read whose offsets are a column count times a fixed width: with columns of different
    /// widths that lands in the middle of another column's value.
    /// </summary>
    [Test]
    public void ReadRowsOfBytes_OneRowOfATableOfEveryColumnType_GivesThatRowOfEveryColumn()
    {
        var bytes = BytesOf(Filled(NewTableOfEveryType()));
        var read = NewTableOfEveryType();

        read.ReadRowsOfBytes(SecondRow, OneRow, bytes.Length, RangeOf(bytes, []));

        Assert.Multiple(() =>
        {
            Assert.That(read.Read<long>(WholeColumn).ToArray(), Is.EqualTo(new[] { 0, WholeValues[SecondRow] }));
            Assert.That(read.Read<double>(Binary64Column).ToArray(), Is.EqualTo(new[] { 0, Binary64Values[SecondRow] }));
            Assert.That(read.Read<float>(Binary32Column).ToArray(), Is.EqualTo(new[] { 0, Binary32Values[SecondRow] }));
            Assert.That(read.Read<ushort>(UnsignedShortColumn).ToArray(), Is.EqualTo(new[] { (ushort)0, UnsignedShortValues[SecondRow] }));
            Assert.That(read.Read<byte>(ByteColumn).ToArray(), Is.EqualTo(new[] { (byte)0, ByteValues[SecondRow] }));
        });
    }

    /// <summary>
    /// Catches a page read that asks a saved store for more than the row it wants, which is what the query
    /// budget is spent on.
    /// </summary>
    [Test]
    public void ReadRowsOfBytes_OneRowOfATableOfEveryColumnType_AsksForEachColumnsRowAtItsOwnWidth()
    {
        var bytes = BytesOf(Filled(NewTableOfEveryType()));
        var asked = new List<(long At, int Length)>();

        NewTableOfEveryType().ReadRowsOfBytes(SecondRow, OneRow, bytes.Length, RangeOf(bytes, asked));

        Assert.That(asked, Is.EqualTo(new (long, int)[]
        {
            (0, HeaderBytesOfEveryType),
            (40, 8),
            (56, 8),
            (72, 8),
            (88, 8),
            (100, 4),
            (108, 4),
            (116, 4),
            (122, 2),
            (126, 2),
            (129, 1),
            (131, 1),
        }));
    }

    /// <summary>Catches a form whose length is a column count times a fixed width.</summary>
    [Test]
    public void WriteBytes_OfATableOfEveryColumnType_IsTheHeaderAndOneBlockPerColumnAtItsOwnWidth() =>
        Assert.That(
            BytesOf(NewTableOfEveryType()),
            Has.Length.EqualTo(HeaderBytesOfEveryType + (Rows * RowBytesOfEveryType)));

    // The one-column table the row-count refusals are crafted from. Its length is asserted here so a change
    // to the header or the form would fail in these tests and not quietly stop reaching the guard.
    private static byte[] BytesOfAWholeColumnTable()
    {
        var table = new TableStore(Prices, Rows, typeof(long));
        WholeValues.CopyTo(table.Write<long>(WholeColumn));
        var bytes = BytesOf(table);
        Assert.That(bytes, Has.Length.EqualTo(WholeColumnTableBytes));
        return bytes;
    }

    private static TableStore NewTableOfEveryType() => new(
        Prices,
        Rows,
        typeof(long),
        typeof(Fixed64),
        typeof(ContentRef),
        typeof(double),
        typeof(float),
        typeof(int),
        typeof(uint),
        typeof(short),
        typeof(ushort),
        typeof(sbyte),
        typeof(byte));

    private static TableStore Filled(TableStore table)
    {
        WholeValues.CopyTo(table.Write<long>(WholeColumn));
        ExactValues.CopyTo(table.Write<Fixed64>(ExactColumn));
        ContentValues.CopyTo(table.Write<ContentRef>(ContentColumn));
        Binary64Values.CopyTo(table.Write<double>(Binary64Column));
        Binary32Values.CopyTo(table.Write<float>(Binary32Column));
        IntValues.CopyTo(table.Write<int>(IntColumn));
        UnsignedIntValues.CopyTo(table.Write<uint>(UnsignedIntColumn));
        ShortValues.CopyTo(table.Write<short>(ShortColumn));
        UnsignedShortValues.CopyTo(table.Write<ushort>(UnsignedShortColumn));
        SignedByteValues.CopyTo(table.Write<sbyte>(SignedByteColumn));
        ByteValues.CopyTo(table.Write<byte>(ByteColumn));
        return table;
    }

    private static StoreByteRange RangeOf(byte[] bytes, List<(long At, int Length)> asked) => (at, into) =>
    {
        asked.Add((at, into.Length));
        bytes.AsSpan((int)at, into.Length).CopyTo(into);
    };

    private static byte[] BytesOf(TableStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }

    private static string Described(byte[] bytes)
    {
        var lines = new StringBuilder();
        for (var at = 0; at < bytes.Length; at += 8)
        {
            var row = bytes.AsSpan(at, int.Min(8, bytes.Length - at));
            lines.Append(string.Create(CultureInfo.InvariantCulture, $"{at:x4}: "))
                .Append(string.Join(' ', row.ToArray().Select(static one => one.ToString("x2", CultureInfo.InvariantCulture))))
                .Append('\n');
        }

        return lines.ToString();
    }
}
