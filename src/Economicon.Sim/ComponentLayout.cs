// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Which types an entity component may hold: those whose values are the same bytes on every machine, every
/// byte of them set by the value (work/m1-entities/progress.md, T2), and the IEEE 754 types, whose bytes
/// repeat on the same binary and CPU family and make the world single-machine
/// (work/m2-tier-a-stores/progress.md, T3). A column of such a type can be hashed and saved as it lies in
/// memory. The same walk gives the fields of a held type, so what a caller reads one field by is worked out
/// here once and never by reflection again (work/m2-run-reports/progress.md, T8).
/// </summary>
internal static class ComponentLayout
{
    /// <summary>
    /// What the check reads of a component type. Named on the type parameter of the call that registers a
    /// component, so the build games ship as keeps the fields of every type registered.
    /// </summary>
    internal const DynamicallyAccessedMemberTypes Fields =
        DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.NonPublicFields;

    /// <summary>
    /// Why storage cannot hold <paramref name="type"/>, which takes <paramref name="size"/> bytes; null when
    /// it can, and then <paramref name="fields"/> is where each of its fields is. A type is held when it is
    /// a whole number, an IEEE 754 binary64 or binary32 number, a <see cref="Fixed64"/>, an
    /// <see cref="EntityId"/> or a <see cref="ContentRef"/> - which is one field, the value itself - or a
    /// struct whose fields are those, in declared order with no gap between them.
    /// </summary>
    internal static string? WhyNotHeld(
        [DynamicallyAccessedMembers(Fields)] Type type, int size, out ComponentField[] fields)
    {
        fields = [];
        if (type.IsEnum)
        {
            return "it is an enum, and a component holds whole numbers";
        }

        if (BytesOf(type) != 0)
        {
            fields = [new ComponentField(type, Offset: 0, size, Signed(type))];
            return null;
        }

        // Only a declared order is the same on every runtime: with any other layout the runtime picks where
        // each field goes, or two fields may share bytes.
        if (!type.IsLayoutSequential)
        {
            return "its fields are not kept in the order they are declared in (give it LayoutKind.Sequential)";
        }

        var declared = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var found = new ComponentField[declared.Length];
        var fieldBytes = 0;
        for (var i = 0; i < declared.Length; i++)
        {
            var field = declared[i];
            var bytes = BytesOf(field.FieldType);
            if (bytes == 0)
            {
                return $"its field '{field.Name}' is a {field.FieldType}, and a component's fields are "
                    + TheTypesAFieldHolds();
            }

            found[i] = new ComponentField(field.FieldType, fieldBytes, bytes, Signed(field.FieldType));
            fieldBytes += bytes;
        }

        if (fieldBytes != size)
        {
            return FormattableString.Invariant($"it takes {size} bytes and its fields {fieldBytes}")
                + ": the rest is padding, bytes no value sets, so two equal values could differ (order the "
                + "fields largest first, or fill the gap with a field)";
        }

        fields = found;
        return null;
    }

    // 0 for a type that is not one a field may be. A fixed list, because the engine does not look into a
    // field's own type: the build games ship as keeps the fields of the registered type only. The IEEE 754
    // types are matched through their type code, because a tier L assembly may not name them (ECON0100,
    // design section 5); an enum is refused here, since Type.GetTypeCode gives an enum the code of the whole
    // number it is built on, and an enum's values are the enum's and not the component's.
    private static int BytesOf(Type type)
    {
        if (type.IsEnum)
        {
            return 0;
        }

        if (type == typeof(Fixed64) || type == typeof(EntityId) || type == typeof(ContentRef))
        {
            return sizeof(long);
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Double => sizeof(long),
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Single => sizeof(int),
            TypeCode.Int16 or TypeCode.UInt16 => sizeof(short),
            TypeCode.SByte or TypeCode.Byte => sizeof(byte),
            _ => 0,
        };
    }

    // Whether a field narrower than 64 bits widens by its sign. A binary32 number widens by zero: it is read
    // as the four bytes it is, and a sign bit of its own is one of them, not a sign to carry into the bytes
    // above (work/m2-tier-a-stores/goal.md, "Bits, not values"). The 64-bit types are read as their bits
    // whichever they are, so their answer here never decides anything.
    private static bool Signed(Type type) =>
        type == typeof(sbyte) || type == typeof(short) || type == typeof(int) || type == typeof(long);

    // What a refusal names: every type a field may hold, in the order the summary above describes them. The
    // IEEE 754 types come by metadata name, because a tier L assembly may not name them (ECON0100); both are
    // primitives of the core library, so no trimmer can take them away
    // (work/m2-tier-a-stores/progress.md, T1).
    private static string TheTypesAFieldHolds() =>
        $"whole numbers ({typeof(sbyte)} to {typeof(ulong)}), "
        + $"{Type.GetType("System.Double", throwOnError: true)}, "
        + $"{Type.GetType("System.Single", throwOnError: true)}, "
        + $"{typeof(Fixed64)}, {typeof(EntityId)} or {typeof(ContentRef)}";
}
