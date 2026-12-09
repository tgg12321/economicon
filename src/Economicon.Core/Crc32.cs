// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Core;

/// <summary>
/// CRC-32/ISO-HDLC, the checksum every PNG chunk carries: the reflected polynomial 0xEDB88320, all ones in,
/// least significant bit first, inverted out (W3C PNG 3, section 5.5; RFC 1952's sample code). Written here
/// rather than taken from System.IO.Hashing, which this project does not reference.
/// </summary>
internal static class Crc32
{
    /// <summary>What a running checksum starts at, before the first byte is folded in.</summary>
    internal const uint Initial = 0xFFFFFFFFu;

    // One entry per byte value, each the polynomial division of that byte. An ImmutableArray because a static
    // array's elements can be changed through it, which ECON0102 reports: this table is a constant, and the
    // wrapper is what says so.
    private static readonly ImmutableArray<uint> Table = ImmutableArray.Create(BuildTable());

    /// <summary>The checksum of <paramref name="data"/> on its own.</summary>
    internal static uint Of(ReadOnlySpan<byte> data) => Finish(Fold(Initial, data));

    /// <summary>Folds more bytes into a running checksum, for data that arrives in pieces.</summary>
    internal static uint Fold(uint running, ReadOnlySpan<byte> data)
    {
        foreach (var value in data)
        {
            running = Table[(int)((running ^ value) & 0xFF)] ^ (running >> 8);
        }

        return running;
    }

    /// <summary>The checksum a running value stands for: the specification inverts every bit on output.</summary>
    internal static uint Finish(uint running) => running ^ Initial;

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (var value = 0u; value < 256u; value++)
        {
            var remainder = value;
            for (var bit = 0; bit < 8; bit++)
            {
                remainder = (remainder & 1) != 0 ? 0xEDB88320u ^ (remainder >> 1) : remainder >> 1;
            }

            table[value] = remainder;
        }

        return table;
    }
}
