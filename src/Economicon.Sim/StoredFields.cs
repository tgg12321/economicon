// SPDX-License-Identifier: AGPL-3.0-only
using System.Buffers.Binary;
using Economicon.Content;
using Economicon.Core;
namespace Economicon.Sim;
/// <summary>
/// What kind of value a store's column or a component's field holds, and that value read out as a
/// <see cref="StoredValue"/>. A component keeps every field as a raw <c>long</c>, so the kind is what says
/// how those bits are meant; a table store keeps each column in its own type.
/// </summary>
internal static class StoredFields
{
    internal static StoredValueKind[] TheKindsIn(TableStore table)
    {
        var kinds = new StoredValueKind[table.ColumnCount];
        for (var column = 0; column < kinds.Length; column++)
        {
            kinds[column] = KindOf(table.ColumnTypeAt(column));
        }

        return kinds;
    }

    internal static StoredValueKind[] TheKindsIn(Component component)
    {
        var kinds = new StoredValueKind[component.FieldCount];
        for (var field = 0; field < kinds.Length; field++)
        {
            kinds[field] = KindOf(component.FieldTypeAt(field));
        }

        return kinds;
    }

    // A table store's column holds one of three types and a component's field one of those three or an
    // entity ID, and both refuse any other, so a whole number is what is left when no named type matches.
    internal static StoredValueKind KindOf(Type held)
    {
        if (held == typeof(ulong))
        {
            return StoredValueKind.UnsignedWholeNumber;
        }

        if (held == typeof(Fixed64))
        {
            return StoredValueKind.ExactFraction;
        }

        if (held == typeof(ContentRef))
        {
            return StoredValueKind.ContentReference;
        }

        return held == typeof(EntityId) ? StoredValueKind.EntityReference : StoredValueKind.WholeNumber;
    }

    internal static StoredValue ValueAt(TableStore table, StoredValueKind[] kinds, int column, int row) =>
        kinds[column] switch
        {
            StoredValueKind.WholeNumber => StoredValue.OfAWholeNumber(table.Read<long>(column)[row]),
            StoredValueKind.ExactFraction => StoredValue.OfAnExactFraction(table.Read<Fixed64>(column)[row]),
            _ => StoredValue.OfAContentReference(table.Read<ContentRef>(column)[row].DenseId),
        };

    internal static StoredValue ValueOf(Component component, StoredValueKind[] kinds, int field, EntityId entity)
    {
        // The entity is held and the field is one of the component's, both checked before anything is written.
        _ = component.TryReadField(entity, field, out var raw);

        return kinds[field] switch
        {
            StoredValueKind.WholeNumber => StoredValue.OfAWholeNumber(raw),
            StoredValueKind.UnsignedWholeNumber => StoredValue.OfAnUnsignedWholeNumber((ulong)raw),
            StoredValueKind.ExactFraction => StoredValue.OfAnExactFraction(Fixed64.FromRaw(raw)),
            StoredValueKind.EntityReference => StoredValue.OfAnEntity(EntityId.FromBits((ulong)raw)),
            _ => StoredValue.OfAContentReference(TheContentIn(raw)),
        };
    }

    // How eight bytes come to mean a dense content ID is the content reference's own (it is the ID plus one,
    // so zero bytes mean no content), so the field's bytes are read back through the reader a content pack
    // writes with instead of being decoded a second way here.
    private static int TheContentIn(long raw)
    {
        Span<byte> eight = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(eight, raw);
        var reader = new ByteReader(eight);

        return ContentRef.Read(ref reader).DenseId;
    }
}
