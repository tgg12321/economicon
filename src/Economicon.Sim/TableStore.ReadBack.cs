// SPDX-License-Identifier: AGPL-3.0-only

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
        _check?.Restoring(Id);

        // The form of a table of this shape has one length, so bytes cut short and bytes left over at the
        // end are the same refusal, and the reads below cannot run short of input.
        if (bytes.Length != FormBytes())
        {
            throw ByteForm.Refused(Id, 0, "TableStore", FormattableString.Invariant(
                $"store '{Id}' writes {FormBytes()} bytes for its {_columns.Length} columns of {RowCount} rows, and these bytes are {bytes.Length}"));
        }

        var reader = new ByteReader(bytes);
        ReadHeader(ref reader, bytes.Length);
        for (var column = 0; column < _columns.Length; column++)
        {
            var values = MutableBlock(column);
            reader.ReadRawBytes("TableStore.Column", values.Length).CopyTo(values);
        }

        _writtenSinceItsLastHash = true;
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

        // Checked rather than skipped: a byte of the padding that is not zero is a byte no writer of the
        // form produced, and reading it back as a table would give one table two byte forms.
        var padding = reader.ReadRawBytes("TableStore.HeaderPadding", _header.Length - TypeCodesOffset - _columns.Length);
        if (padding.IndexOfAnyExcept((byte)0) >= 0)
        {
            throw Refused(length, reader.Remaining, "TableStore.HeaderPadding", FormattableString.Invariant(
                $"store '{Id}' fills its header up to a multiple of {BlockAlignment} bytes with zeros, and these bytes are not all zero"));
        }
    }

    // The byte the refused value ends at, counted from the store's own start.
    private ByteFormatException Refused(int length, int left, string what, string reason) =>
        ByteForm.Refused(Id, length - left, what, reason);

}
