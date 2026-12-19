// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// How a component reads its byte form back, so a world loaded from a snapshot holds the entities the saved
/// world held, each in the archetype and the row it was in (design section 6). The read lives here, apart
/// from what a component is and how it is written and hashed, because it is the half that refuses: every
/// check happens before a row or a value has moved, so bytes that go wrong leave the component as it was.
/// </summary>
public abstract partial class Component
{
    // Where each table's rows and values are in the bytes being read back, one entry per table of the
    // component. Kept from read to read, so a restore sizes nothing of its own.
    private RestoredRows[] _restored = [];

    /// <summary>
    /// Reads <paramref name="bytes"/>, exactly what <see cref="WriteBytes"/> wrote, back into the
    /// component, replacing the rows and values it held. The entity IDs are in the form, so the read brings
    /// the rows of every archetype table the component is in with it: a world loaded from a snapshot holds
    /// the entities the saved world held, each in the archetype and the row it was in.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not this component's byte form, naming the component and what differs.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access and a system is running: a store is restored between two ticks.
    /// </exception>
    public void ReadBytes(ReadOnlySpan<byte> bytes)
    {
        CheckItCanBeRestoredFrom(bytes);
        for (var table = 0; table < _tables.Count; table++)
        {
            var rows = _restored[table];
            Tables.Restore(_tables[table], MemoryMarshal.Cast<byte, EntityId>(bytes.Slice(rows.IdsAt, rows.Count * EntityIdBytes)));
            RestoreColumn(_tables[table].Number, bytes.Slice(rows.ValuesAt, rows.Count * _valueBytes));
        }

        MarkWritten();
    }

    /// <summary>
    /// Rewrites every content reference in <paramref name="bytes"/> to the dense ID <paramref name="remap"/>
    /// gives the content it names, leaving the component itself as it was: a load puts the bytes it is about
    /// to read on this run's content numbering, so a remap it refuses restores nothing. The references of a
    /// component are one field of its value type, so they sit one value apart in each table's run of values.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not this component's byte form, or a reference names content this run has
    /// not, naming the component and the content.
    /// </exception>
    internal void RemapContentReferences(Span<byte> bytes, ContentRemap remap)
    {
        ArgumentNullException.ThrowIfNull(remap);
        CheckItCanBeRestoredFrom(bytes);
        for (var table = 0; table < _tables.Count; table++)
        {
            var rows = _restored[table];
            foreach (var field in _fields)
            {
                if (field.Type == typeof(ContentRef))
                {
                    remap.Rewrite(bytes, rows.ValuesAt + field.Offset, _valueBytes, rows.Count, Id);
                }
            }
        }
    }

    /// <summary>
    /// The entity IDs <paramref name="bytes"/> bring for <paramref name="table"/>, one of the component's own
    /// tables: the rows that table would hold were the component restored from them. Taken from where
    /// <see cref="CheckItCanBeRestoredFrom"/> left them, so it answers only for bytes already checked, and it
    /// is what says how the world those bytes were written by grouped its entities (design section 6).
    /// </summary>
    internal ReadOnlySpan<EntityId> RestoredIdsIn(ArchetypeTable table, ReadOnlySpan<byte> bytes)
    {
        var rows = _restored[_tables.IndexOf(table)];
        return MemoryMarshal.Cast<byte, EntityId>(bytes.Slice(rows.IdsAt, rows.Count * EntityIdBytes));
    }

    // Everything a read refuses, before a row or a value of the component has moved: the header the
    // registration fixes, then every table's rows, so bytes that go wrong at the last table leave the
    // component as it was. It leaves where each table's rows and values are in _restored, which the read
    // that follows it takes them from.
    private void CheckItCanBeRestoredFrom(ReadOnlySpan<byte> bytes)
    {
        _check?.Restoring(Id);

        var reader = new ByteReader(bytes);
        var length = bytes.Length;
        ReadTheHeader(ref reader, length);
        if (_restored.Length < _tables.Count)
        {
            _restored = new RestoredRows[_tables.Count];
        }

        for (var table = 0; table < _tables.Count; table++)
        {
            _restored[table] = ReadTheRowsOf(ref reader, length, table);
        }

        if (reader.Remaining != 0)
        {
            throw Refused(length, reader.Remaining, "Component", FormattableString.Invariant(
                $"store '{Id}' writes the rows of its {_tables.Count} archetype tables and nothing after them, and these bytes have {reader.Remaining} left over"));
        }
    }

    private void ReadTheHeader(ref ByteReader reader, int length)
    {
        var version = reader.ReadUInt32("Component.Version");
        if (version != FormVersion)
        {
            throw Refused(length, reader.Remaining, "Component.Version", FormattableString.Invariant(
                $"an entity component's byte form is version {FormVersion}, and these bytes are version {version}"));
        }

        var valueBytes = reader.ReadUInt32("Component.ValueBytes");
        if (valueBytes != (uint)_valueBytes)
        {
            throw Refused(length, reader.Remaining, "Component.ValueBytes", FormattableString.Invariant(
                $"one value of store '{Id}' takes {_valueBytes} bytes, and these bytes are of values of {valueBytes}"));
        }

        var tables = reader.ReadUInt64("Component.TableCount");
        if (tables != (ulong)_tables.Count)
        {
            throw Refused(length, reader.Remaining, "Component.TableCount", FormattableString.Invariant(
                $"store '{Id}' is in {_tables.Count} archetype tables of this world, and these bytes are of {tables}"));
        }
    }

    // Where one table's rows and values are in the bytes, with every number and every entity ID of it
    // checked: the row count against what the world may hold, the blocks against the bytes really left, and
    // each ID against the IDs this world can hand out and the order a table's rows are in.
    private RestoredRows ReadTheRowsOf(ref ByteReader reader, int length, int table)
    {
        var claimed = reader.ReadUInt64("Component.RowCount");
        if (claimed > (ulong)Tables.MaximumRows)
        {
            throw Refused(length, reader.Remaining, "Component.RowCount", FormattableString.Invariant(
                $"store '{Id}' is in a world that holds at most {Tables.MaximumRows} entities at once, and these bytes are of {claimed} rows in archetype table {table}"));
        }

        var rows = (int)claimed;
        var idsAt = length - reader.Remaining;
        var ids = MemoryMarshal.Cast<byte, EntityId>(
            ReadBlock(ref reader, length, (long)rows * EntityIdBytes, "Component.EntityIds", table));
        RefuseRowsNotUnderLiveAscendingIds(length, reader.Remaining, ids, table);

        var valuesAt = length - reader.Remaining;
        var valueBytes = ReadBlock(ref reader, length, (long)rows * _valueBytes, "Component.Values", table).Length;
        ByteForm.ReadTheZerosAfter(Id, ref reader, length, valueBytes, "Component.ValuePadding");
        return new RestoredRows(rows, idsAt, valuesAt);
    }

    // Checked against the bytes really left before the block is taken, so the message names the store and
    // the table rather than the reader's own count.
    private ReadOnlySpan<byte> ReadBlock(ref ByteReader reader, int length, long needed, string what, int table)
    {
        if (needed > reader.Remaining)
        {
            throw Refused(length, reader.Remaining, what, FormattableString.Invariant(
                $"store '{Id}' needs {needed} bytes here for archetype table {table}, and {reader.Remaining} are left"));
        }

        return reader.ReadRawBytes(what, (int)needed);
    }

    private void RefuseRowsNotUnderLiveAscendingIds(int length, int left, ReadOnlySpan<EntityId> ids, int table)
    {
        for (var row = 0; row < ids.Length; row++)
        {
            var id = ids[row];
            if ((uint)id.Slot >= (uint)Tables.MaximumRows)
            {
                throw Refused(length, left, "Component.EntityIds", FormattableString.Invariant(
                    $"row {row} of archetype table {table} of store '{Id}' is under entity ID {id}, whose slot is not one of the {Tables.MaximumRows} this world hands out"));
            }

            // A live ID's reuse counter is odd: an even one belongs to an entity that was removed, and no
            // row of a table is an entity that is gone.
            if ((id.Reuse & 1) == 0)
            {
                throw Refused(length, left, "Component.EntityIds", FormattableString.Invariant(
                    $"row {row} of archetype table {table} of store '{Id}' is under entity ID {id}, whose reuse counter is even and says it is not alive"));
            }

            if (row > 0 && id.Slot <= ids[row - 1].Slot)
            {
                throw Refused(length, left, "Component.EntityIds", FormattableString.Invariant(
                    $"the rows of archetype table {table} of store '{Id}' are in ascending entity ID order, and {id} in row {row} does not come after {ids[row - 1]}"));
            }
        }
    }

    // The byte the refused value ends at, counted from the store's own start.
    private ByteFormatException Refused(int length, int left, string what, string reason) =>
        ByteForm.Refused(Id, length - left, what, reason);
}
