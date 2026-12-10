// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// What one dispatch from the stand-in mod's desk is told: the lane and how many crates go down it. Marked
/// the way a mod marks its own data, so the build writes its writer and reader
/// (<see cref="ByteFormatAttribute"/>) and the same bytes stand for it on every machine. As a command's
/// payload it is those bytes: the lane (4) then the crates (8).
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct Dispatch(int Lane, long Crates)
{
    /// <summary>How many bytes one dispatch is as a command's payload.</summary>
    public const int ByteCount = sizeof(int) + sizeof(long);

    /// <summary>
    /// The dispatch <paramref name="payload"/> holds, or false when those bytes are not one. A payload
    /// reaches a world from a player, a peer or a save, so bytes that are not a dispatch are refused here
    /// and the command is rejected rather than failing the tick.
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> payload, out Dispatch dispatch)
    {
        if (payload.Length != ByteCount)
        {
            dispatch = default;
            return false;
        }

        // Every member of a dispatch is a fixed size, so bytes of this length always read back as one.
        var reader = new ByteReader(payload);
        dispatch = Read(ref reader);
        return true;
    }

    /// <summary>The dispatch as a command's payload bytes, as a player's client or a peer sends them.</summary>
    public byte[] ToBytes()
    {
        var writer = new ByteWriter(ByteCount);
        Write(writer, this);
        return writer.Written.ToArray();
    }
}
