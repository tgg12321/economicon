// SPDX-License-Identifier: AGPL-3.0-only
using System.Buffers.Binary;
using System.Runtime.InteropServices;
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

    // A store's column or a component's field holds one of a closed list of types and refuses any other, so
    // a whole number is what is left when no named type matches: that covers the narrower widths too, whose
    // values are whole numbers read out of fewer bytes.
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

        // Matched through its type code, because no assembly of the lockstep tier may name either of the two
        // decimal types (ECON0100, design section 5); an enum is not one of them whatever code it carries.
        if (DecimalNumber.Is(held))
        {
            return Type.GetTypeCode(held) == TypeCode.Double
                ? StoredValueKind.Binary64
                : StoredValueKind.Binary32;
        }

        if (held == typeof(ContentRef))
        {
            return StoredValueKind.ContentReference;
        }

        return held == typeof(EntityId) ? StoredValueKind.EntityReference : StoredValueKind.WholeNumber;
    }

    /// <summary>Which column or field is the first one holding decimal numbers, or -1 when none is.</summary>
    internal static int TheFirstDecimalIn(StoredValueKind[] kinds)
    {
        for (var at = 0; at < kinds.Length; at++)
        {
            if (kinds[at] is StoredValueKind.Binary64 or StoredValueKind.Binary32)
            {
                return at;
            }
        }

        return -1;
    }

    // How eight bytes come to mean a dense content ID is the content reference's own, so a column of them is
    // read back as what it is rather than as bits; every other column reads as its value's bits, whatever
    // width the column is.
    internal static StoredValue ValueAt(
        TableStore table,
        StoredValueKind[] kinds,
        int column,
        int row,
        DecimalNumberText? asText = null) =>
        kinds[column] == StoredValueKind.ContentReference
            ? StoredValue.OfAContentReference(ContentAt(table, column, row))
            : OfTheBits(kinds[column], table.BitsAt(column, row), asText);

    /// <summary>
    /// The dense content ID the column <paramref name="column"/> of <paramref name="row"/> holds, for a
    /// reader that names it itself instead of reading it out as the number it is.
    /// </summary>
    internal static int ContentAt(TableStore table, int column, int row) =>
        table.Read<ContentRef>(column)[row].DenseId;

    internal static StoredValue ValueOf(
        Component component,
        StoredValueKind[] kinds,
        int field,
        EntityId entity,
        DecimalNumberText? asText = null)
    {
        // The entity is held and the field is one of the component's, both checked before anything is written.
        _ = component.TryReadField(entity, field, out var raw);

        return kinds[field] == StoredValueKind.ContentReference
            ? StoredValue.OfAContentReference(TheContentIn(raw))
            : OfTheBits(kinds[field], raw, asText);
    }

    /// <summary>The same as <see cref="ContentAt"/>, for a component's field.</summary>
    internal static int ContentOf(Component component, int field, EntityId entity)
    {
        _ = component.TryReadField(entity, field, out var raw);

        return TheContentIn(raw);
    }

    // Read where the value is, in the machine's own byte order: these are live bytes of a column or of an
    // entity's row, not the byte form either writes, which is little-endian whatever the machine.
    internal static long Widened(ReadOnlySpan<byte> bytes, bool signed) => bytes.Length switch
    {
        sizeof(byte) => signed ? (sbyte)bytes[0] : bytes[0],
        sizeof(short) => signed ? MemoryMarshal.Read<short>(bytes) : MemoryMarshal.Read<ushort>(bytes),
        sizeof(int) => signed ? MemoryMarshal.Read<int>(bytes) : MemoryMarshal.Read<uint>(bytes),
        _ => MemoryMarshal.Read<long>(bytes),
    };

    private static StoredValue OfTheBits(StoredValueKind kind, long raw, DecimalNumberText? asText) => kind switch
    {
        StoredValueKind.UnsignedWholeNumber => StoredValue.OfAnUnsignedWholeNumber((ulong)raw),
        StoredValueKind.ExactFraction => StoredValue.OfAnExactFraction(Fixed64.FromRaw(raw)),
        StoredValueKind.EntityReference => StoredValue.OfAnEntity(EntityId.FromBits((ulong)raw)),
        StoredValueKind.Binary64 or StoredValueKind.Binary32 => TheDecimalOf(kind, raw, asText),
        _ => StoredValue.OfAWholeNumber(raw),
    };

    // The digits belong to whoever reads the answer: working them out is decimal arithmetic, which no
    // assembly of the lockstep tier may do (determinism rule, "Tier L"). Every caller refuses a store of
    // decimal numbers up front when it has no printer, so by here there is one.
    private static StoredValue TheDecimalOf(StoredValueKind kind, long raw, DecimalNumberText? asText)
    {
        var text = (asText ?? throw new InvalidOperationException(
            "A value of decimal numbers is read only with a way of printing one, which its reader checks for first."))
            (kind, raw);

        return kind == StoredValueKind.Binary64
            ? StoredValue.OfAWiderDecimalNumber(raw, text)
            : StoredValue.OfANarrowerDecimalNumber((int)raw, text);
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
