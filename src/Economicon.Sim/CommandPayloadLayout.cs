// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Where the content references of a command's input lie in its payload bytes. A command is kept as the bytes
/// its type wrote, so a save that renumbers content has to find the references inside those bytes to put them
/// on this run's numbering (goal.md, "Command log remapped"). The walk reads the input's fields in the order
/// they are declared, which is the order the payload is written in, and adds up what each field is in the byte
/// format: the offsets come out once, when the command type is registered, and never from reflection again.
/// </summary>
internal static class CommandPayloadLayout
{
    /// <summary>
    /// What the walk reads of a command's input. Named on the type parameter of the call that registers a
    /// command type, so the build games ship as keeps the fields of every input registered.
    /// </summary>
    internal const DynamicallyAccessedMemberTypes Fields =
        DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.NonPublicFields;

    /// <summary>
    /// Why the content references of <paramref name="type"/> cannot be found in a payload of it; null when
    /// they can, and then <paramref name="referencesAt"/> is the first byte of each, in payload order and
    /// empty when the input holds none.
    /// </summary>
    internal static string? WhyItsContentReferencesCannotBeFound(
        [DynamicallyAccessedMembers(Fields)] Type type, out int[] referencesAt)
    {
        if (type == typeof(ContentRef))
        {
            referencesAt = [0];
            return null;
        }

        referencesAt = [];
        var declared = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var found = new int[declared.Length];
        var references = 0;
        var offset = 0;
        var offsetIsKnown = true;
        foreach (var field in declared)
        {
            var held = field.FieldType;
            if (WhereTheWalkStops(held))
            {
                // The walk reads the fields of the input itself and not of a type one of them holds, the
                // boundary a component's walk draws too: following a field's own type would ask the trimmer
                // for members of a type nothing names, which the build games ship as cannot promise
                // (questions.md, A7). Nothing in the engine nests one payload struct in another.
                return $"its field '{field.Name}' holds {held}, and a command's payload is read a field deep";
            }

            if (held == typeof(ContentRef))
            {
                if (!offsetIsKnown)
                {
                    return $"a field before '{field.Name}' is not a fixed number of bytes in the byte format";
                }

                found[references++] = offset;
            }

            var bytes = BytesOf(held);
            if (bytes == 0)
            {
                offsetIsKnown = false;
            }
            else
            {
                offset += bytes;
            }
        }

        referencesAt = found[..references];
        return null;
    }

    // What one field is in the byte format, or zero for a field the format has no kind for, whose own writer
    // decides how many bytes it takes (ByteWriter). A reference is the eight bytes of its number, and a bool
    // is one byte, which is where this differs from what a component's column holds.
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
            TypeCode.Int64 or TypeCode.UInt64 => sizeof(long),
            TypeCode.Int32 or TypeCode.UInt32 => sizeof(int),
            TypeCode.Int16 or TypeCode.UInt16 => sizeof(short),
            TypeCode.SByte or TypeCode.Byte or TypeCode.Boolean => sizeof(byte),
            _ => 0,
        };
    }

    // A field holding a struct of its own: neither one of the format's own kinds nor a number, a bool or an
    // enum the field's own writer spells out. A command's input is unmanaged, so nothing else can be there.
    private static bool WhereTheWalkStops(Type type) =>
        type.IsValueType && !type.IsPrimitive && !type.IsEnum && BytesOf(type) == 0;
}
