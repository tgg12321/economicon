// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// What the byte forms of the world's entity stores share with a table's: every block of values starts at a
/// multiple of eight bytes, so a reader can map a block straight into an array.
/// </summary>
internal static class ByteForm
{
    private const int BlockAlignment = 8;

    private static ReadOnlySpan<byte> Zeros => [0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>The zero bytes that follow a block of <paramref name="length"/> bytes, up to the next multiple of eight.</summary>
    internal static ReadOnlySpan<byte> ZerosAfter(int length) =>
        Zeros[..((BlockAlignment - (length % BlockAlignment)) % BlockAlignment)];
}
