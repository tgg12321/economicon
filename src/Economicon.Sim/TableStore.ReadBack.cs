// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// How a table store reads its own byte form back, so a world loaded from a snapshot holds the values the
/// saved world held (work/m2-snapshots/progress.md, T3). The form it reads is the one
/// <see cref="TableStore"/> documents and writes.
/// </summary>
public sealed partial class TableStore
{
    /// <summary>
    /// Reads <paramref name="bytes"/>, exactly what <see cref="WriteBytes"/> wrote for a table of this
    /// shape, back into the table's columns, replacing every value it held. The grid shape is registration
    /// data and in no byte of the form, so a shaped table reads an unshaped one's bytes and keeps its shape.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not the byte form of a table of this store's shape, naming the store and
    /// what differs.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The table is in a world that checks store access and a system is running: a store is restored
    /// between two ticks.
    /// </exception>
    public void ReadBytes(ReadOnlySpan<byte> bytes)
    {
        var reader = CheckedReaderOver(bytes);
        for (var column = 0; column < _columns.Length; column++)
        {
            var values = MutableBlock(column);
            reader.ReadRawBytes("TableStore.Column", values.Length).CopyTo(values);
        }

        _writtenSinceItsLastHash = true;
    }

    /// <summary>
    /// Reads <paramref name="count"/> rows from row <paramref name="from"/> of every column back into those
    /// same rows of the table, leaving the rest of its rows as they were. It asks
    /// <paramref name="bytes"/> for the header and then for each column's run of those rows alone, so a
    /// store kept where reading costs something gives up only the parts those rows sit in.
    /// <paramref name="storeByteCount"/> is how long the form is said to be, which has to be the one length
    /// a table of this shape writes.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The form is not that of a table of this store's shape, naming the store and what differs.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such rows.</exception>
    /// <exception cref="StoreAccessException">
    /// The table is in a world that checks store access and a system is running: a store is restored
    /// between two ticks.
    /// </exception>
    public void ReadRowsOfBytes(int from, int count, long storeByteCount, StoreByteRange bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((long)from + count, RowCount, nameof(count));
        _check?.Restoring(Id);
        RefuseAFormOfAnotherLength(storeByteCount);
        ReadTheHeaderThrough(bytes);
        for (var column = 0; column < _columns.Length; column++)
        {
            bytes(
                _header.Length + ((((long)column * RowCount) + from) * ValueBytes),
                MutableBlock(column).Slice(from * ValueBytes, count * ValueBytes));
        }

        _writtenSinceItsLastHash = true;
    }

    /// <inheritdoc/>
    void IWorldStore.CheckItCanBeRestoredFrom(ReadOnlySpan<byte> bytes) => _ = CheckedReaderOver(bytes);

    // Everything a read refuses, before a value of the table has moved: the length of the form a table of
    // this shape writes and the header the shape fixes. It gives back the reader positioned at the first
    // column, so the read itself is the columns alone.
    private ByteReader CheckedReaderOver(ReadOnlySpan<byte> bytes)
    {
        _check?.Restoring(Id);

        RefuseAFormOfAnotherLength(bytes.Length);
        var reader = new ByteReader(bytes);
        ReadHeader(ref reader, bytes.Length);
        return reader;
    }

    // The form of a table of this shape has one length, so bytes cut short and bytes left over at the end
    // are the same refusal, and the reads that follow cannot run short of input.
    private void RefuseAFormOfAnotherLength(long byteCount)
    {
        if (byteCount != FormBytes())
        {
            throw ByteForm.Refused(Id, 0, "TableStore", FormattableString.Invariant(
                $"store '{Id}' writes {FormBytes()} bytes for its {_columns.Length} columns of {RowCount} rows, and these bytes are {byteCount}"));
        }
    }

    // The header in front of the columns, held to everything the whole form's read holds it to, so a page
    // read of a table of another shape is refused where a whole read of it is.
    private void ReadTheHeaderThrough(StoreByteRange bytes)
    {
        var header = new byte[_header.Length];
        bytes(0, header);
        var reader = new ByteReader(header);
        ReadHeader(ref reader, header.Length);
    }

    // How many bytes a table of this shape writes: the header, then every column's values.
    private long FormBytes() => _header.Length + ((long)_columns.Length * RowCount * ValueBytes);

    private void ReadHeader(ref ByteReader reader, int length)
    {
        var version = reader.ReadUInt32("TableStore.Version");
        if (version != FormVersion)
        {
            throw Refused(length, reader.Remaining, "TableStore.Version", FormattableString.Invariant(
                $"a table store's byte form is version {FormVersion}, and these bytes are version {version}"));
        }

        var columns = reader.ReadUInt32("TableStore.ColumnCount");
        if (columns != (uint)_columns.Length)
        {
            throw Refused(length, reader.Remaining, "TableStore.ColumnCount", FormattableString.Invariant(
                $"store '{Id}' has {_columns.Length} columns, and these bytes are of {columns}"));
        }

        var rows = reader.ReadUInt64("TableStore.RowCount");
        if (rows != (ulong)RowCount)
        {
            throw Refused(length, reader.Remaining, "TableStore.RowCount", FormattableString.Invariant(
                $"store '{Id}' has {RowCount} rows, and these bytes are of {rows}"));
        }

        for (var column = 0; column < _columns.Length; column++)
        {
            var code = reader.ReadByte("TableStore.ColumnType");
            var ours = CodeOf(_columnTypes[column]);
            if (code != ours)
            {
                throw Refused(length, reader.Remaining, "TableStore.ColumnType", FormattableString.Invariant(
                    $"store '{Id}' holds {_columnTypes[column]} in column {column}, type code {ours}, and these bytes name type code {code}"));
            }
        }

        ByteForm.ReadTheZerosAfter(Id, ref reader, length, TypeCodesOffset + _columns.Length, "TableStore.HeaderPadding");
    }

    // The byte the refused value ends at, counted from the store's own start.
    private ByteFormatException Refused(int length, int left, string what, string reason) =>
        ByteForm.Refused(Id, length - left, what, reason);

    /// <summary>
    /// A new table of the shape <paramref name="bytes"/> name, holding the values they hold. The form says
    /// its own column count, row count and column types, so a store's saved values are read back without
    /// the shape that store had then being written down anywhere else: it is what a migration from an older
    /// version of a store is handed (work/m2-saves/progress.md, T3).
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not the byte form of any table, naming the store and what differs.
    /// </exception>
    internal static TableStore OfTheFormIn(NamespacedId id, ReadOnlySpan<byte> bytes)
    {
        var reader = new ByteReader(bytes);
        var version = reader.ReadUInt32("TableStore.Version");
        if (version != FormVersion)
        {
            throw ByteForm.Refused(id, 0, "TableStore.Version", FormattableString.Invariant(
                $"a table store's byte form is version {FormVersion}, and these bytes are version {version}"));
        }

        var columns = reader.ReadUInt32("TableStore.ColumnCount");

        // Bounded against the input before an array of that many columns is asked for: the count comes from
        // bytes written outside this program, and one out of nowhere would otherwise be allocated for before
        // the type codes it claims were found to be missing.
        if (columns > reader.Remaining)
        {
            throw ByteForm.Refused(id, ColumnCountOffset, "TableStore.ColumnCount", FormattableString.Invariant(
                $"these bytes name {columns} columns and hold {reader.Remaining} bytes after it, too few for a type code each"));
        }

        var rows = reader.ReadUInt64("TableStore.RowCount");
        if (rows > int.MaxValue)
        {
            throw ByteForm.Refused(id, RowCountOffset, "TableStore.RowCount", FormattableString.Invariant(
                $"these bytes name {rows} rows, and a table holds at most {int.MaxValue}"));
        }

        var types = ColumnTypesIn(id, ref reader, columns, bytes.Length);

        // The whole form's length before any column is allocated, for the reason the column count is
        // bounded: a row count is only as good as the values that follow it. The first comparison is what
        // keeps the second from overflowing on a row count these bytes could never hold.
        var header = HeaderBytes(types.Length);
        var values = (long)rows * types.Length;
        if (values > (bytes.Length - header) / ValueBytes
            || header + (values * ValueBytes) != bytes.Length)
        {
            throw ByteForm.Refused(id, RowCountOffset, "TableStore.RowCount", FormattableString.Invariant(
                $"these bytes name {types.Length} columns of {rows} rows, and a table of those writes more bytes than these {bytes.Length}"));
        }

        var table = new TableStore(id, (int)rows, types);
        table.ReadBytes(bytes);
        return table;
    }

    // The column types the header names, one code each, and the zeros that pad the header to the next block.
    private static Type[] ColumnTypesIn(NamespacedId id, ref ByteReader reader, uint columns, int length)
    {
        var types = new Type[columns];
        for (var column = 0; column < types.Length; column++)
        {
            var code = reader.ReadByte("TableStore.ColumnType");
            types[column] = TypeOf(code) ?? throw ByteForm.Refused(
                id, TypeCodesOffset + column, "TableStore.ColumnType", FormattableString.Invariant(
                    $"type code {code} is not one a column holds: {LongCode} is {typeof(long)}, {Fixed64Code} is {typeof(Fixed64)}, {ContentRefCode} is {typeof(ContentRef)}"));
        }

        ByteForm.ReadTheZerosAfter(
            id, ref reader, length, TypeCodesOffset + types.Length, "TableStore.HeaderPadding");
        return types;
    }

    // The inverse of CodeOf: null for a code that is no column type's.
    private static Type? TypeOf(byte code) => code switch
    {
        LongCode => typeof(long),
        Fixed64Code => typeof(Fixed64),
        ContentRefCode => typeof(ContentRef),
        _ => null,
    };
}
