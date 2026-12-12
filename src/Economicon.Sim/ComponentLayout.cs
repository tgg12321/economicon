// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Which types an entity component may hold: those whose values are the same bytes on every machine, every
/// byte of them set by the value (work/m1-entities/progress.md, T2). A column of such a type can be hashed
/// and saved as it lies in memory. The same walk gives the fields of a held type, so what a caller reads one
/// field by is worked out here once and never by reflection again
/// (work/m2-run-reports/progress.md, T8).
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
    /// a whole number, a <see cref="Fixed64"/>, an <see cref="EntityId"/> or a <see cref="ContentRef"/> -
    /// which is one field, the value itself - or a struct whose fields are those, in declared order with no
    /// gap between them.
    /// </summary>
    internal static string? WhyNotHeld(
        [DynamicallyAccessedMembers(Fields)] Type type, int size, out ComponentField[] fields)
    {
        fields = [];
        if (BytesOf(type) != 0)
        {
            fields = [new ComponentField(type, Offset: 0, size, Signed(type))];
            return null;
        }

        if (type.IsEnum)
        {
            return "it is an enum, and a component holds whole numbers";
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
                return $"its field '{field.Name}' is a {field.FieldType}, and a component's fields are whole "
                    + $"numbers ({typeof(sbyte)} to {typeof(ulong)}), {typeof(Fixed64)}, {typeof(EntityId)} "
                    + $"or {typeof(ContentRef)}";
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
    // field's own type: the build games ship as keeps the fields of the registered type only.
    private static int BytesOf(Type type)
    {
        if (type == typeof(long)
            || type == typeof(ulong)
            || type == typeof(Fixed64)
            || type == typeof(EntityId)
            || type == typeof(ContentRef))
        {
            return sizeof(long);
        }

        if (type == typeof(int) || type == typeof(uint))
        {
            return sizeof(int);
        }

        if (type == typeof(short) || type == typeof(ushort))
        {
            return sizeof(short);
        }

        return type == typeof(sbyte) || type == typeof(byte) ? sizeof(byte) : 0;
    }

    // Whether a field narrower than 64 bits widens by its sign. The 64-bit types are read as their bits
    // whichever they are, so their answer here never decides anything.
    private static bool Signed(Type type) =>
        type == typeof(sbyte) || type == typeof(short) || type == typeof(int) || type == typeof(long);
}
