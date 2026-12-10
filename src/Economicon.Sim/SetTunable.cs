// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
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
[StructLayout(LayoutKind.Auto)]
public readonly record struct SetTunable(ulong TunableKey, TunableValueType Type, long Value)
{
    /// <summary>How many bytes one set is as a command's payload.</summary>
    public const int ByteCount = sizeof(ulong) + sizeof(long) + 1;

    private const int ValueOffset = sizeof(ulong);
    private const int TypeOffset = ValueOffset + sizeof(long);

    /// <summary>Sets the tunable <paramref name="tunable"/> names to the whole number <paramref name="value"/>.</summary>
    public static SetTunable Of(NamespacedId tunable, long value) =>
        new(tunable.Key, TunableValueType.Whole, value);

    /// <summary>Sets the tunable <paramref name="tunable"/> names to <paramref name="value"/>.</summary>
    public static SetTunable Of(NamespacedId tunable, Fixed64 value) =>
        new(tunable.Key, TunableValueType.Fixed, value.Raw);

    /// <summary>
    /// The set <paramref name="payload"/> holds, or false when those bytes are not one. A payload reaches a
    /// world from a player, a peer or a save, so bytes that are not a set are refused here and the command
    /// is rejected rather than failing the tick.
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> payload, out SetTunable set)
    {
        if (payload.Length != ByteCount || payload[TypeOffset] > (byte)TunableValueType.Fixed)
        {
            set = default;
            return false;
        }

        set = new SetTunable(
            BinaryPrimitives.ReadUInt64LittleEndian(payload),
            (TunableValueType)payload[TypeOffset],
            BinaryPrimitives.ReadInt64LittleEndian(payload[ValueOffset..]));
        return true;
    }

    /// <summary>The set as a command's payload bytes, as a host, a console or a peer sends them.</summary>
    public byte[] ToBytes()
    {
        var bytes = new byte[ByteCount];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, TunableKey);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(ValueOffset), Value);
        bytes[TypeOffset] = (byte)Type;
        return bytes;
    }
}
