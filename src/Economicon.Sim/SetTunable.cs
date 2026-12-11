// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the engine's set-tunable action is told: which tunable to set, to what, and which type that value is
/// (design section 9). It is the payload of a <see cref="Tunables.CommandType"/> command, the one thing that
/// changes a tunable, so a host, a peer, a console or a mod builds one and submits it like any command.
/// </summary>
/// <param name="TunableKey">
/// The key of the tunable's ID (<see cref="NamespacedId.Key"/>), the same number in every process and on
/// every machine, so the tick path finds the tunable without reading any text and a command log written by
/// one build names the same tunable in the next.
/// </param>
/// <param name="Type">
/// Which type the value is. A set whose type is not the tunable's is refused
/// (<see cref="Tunables.WrongType"/>): the two types are eight bytes each, so without it a value meant as a
/// rate would be read as a count.
/// </param>
/// <param name="Value">
/// The value, as its type's <see cref="long"/> bits: a <see cref="TunableValueType.Fixed"/> value is a
/// <see cref="Fixed64.Raw"/>.
/// </param>
/// <remarks>
/// Its writer and reader are hand-written through the byte format's own calls rather than generated into it
/// (<see cref="ByteFormatAttribute"/>): the generator writes the kinds with a fixed size, and
/// <see cref="TunableValueType"/> is an enum, whose byte form needs the check below that the byte names one
/// of its values. Everything else about the bytes is the format's: the key, the value and the end of the
/// input.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SetTunable(ulong TunableKey, TunableValueType Type, long Value)
{
    /// <summary>How many bytes one set is as a command's payload.</summary>
    public const int ByteCount = sizeof(ulong) + sizeof(byte) + sizeof(long);

    // The type byte follows the key, and names what a refusal of it was reading, the way every read of the
    // format names what it reads.
    private const int TypeOffset = sizeof(ulong);
    private const string TypeRead = "SetTunable.Type (TunableValueType)";

    /// <summary>Sets the tunable <paramref name="tunable"/> names to the whole number <paramref name="value"/>.</summary>
    public static SetTunable Of(NamespacedId tunable, long value) =>
        new(tunable.Key, TunableValueType.Whole, value);

    /// <summary>Sets the tunable <paramref name="tunable"/> names to <paramref name="value"/>.</summary>
    public static SetTunable Of(NamespacedId tunable, Fixed64 value) =>
        new(tunable.Key, TunableValueType.Fixed, value.Raw);

    /// <summary>Writes every member of <paramref name="value"/>, in the order SetTunable declares them.</summary>
    public static void Write(ByteWriter writer, in SetTunable value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteUInt64(value.TunableKey);
        writer.WriteByte((byte)value.Type);
        writer.WriteInt64(value.Value);
    }

    /// <summary>Reads one set, member by member in the order <see cref="Write"/> wrote them.</summary>
    /// <exception cref="ByteFormatException">
    /// The input is cut short, or its type byte names no <see cref="TunableValueType"/>.
    /// </exception>
    public static SetTunable Read(ref ByteReader reader)
    {
        var key = reader.ReadUInt64("SetTunable.TunableKey");
        var type = reader.ReadByte("SetTunable.Type");

        // Refused here rather than rejected for Tunables.WrongType: a byte that names no type at all is not
        // a set of the wrong type, it is bytes that are not a set.
        if (type > (byte)TunableValueType.Fixed)
        {
            throw new ByteFormatException(
                FormattableString.Invariant(
                    $"At byte {TypeOffset}, reading {TypeRead}: a type byte must be 0 for a whole number or 1 for a rate, found {type}."),
                TypeOffset,
                TypeRead);
        }

        return new SetTunable(key, (TunableValueType)type, reader.ReadInt64("SetTunable.Value"));
    }
}
