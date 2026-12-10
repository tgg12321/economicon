// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;

namespace Economicon.Core.Tests;

/// <summary>
/// What a network, a file or a peer with bad intent does to a message: a bit flipped, the end cut off, bytes
/// added, bytes lost, or none of these. The same four changes the byte format's own fuzz inputs are built from
/// (work/m2-binary-format/progress.md, T4), applied here to the messages a session reads and to the bytes of a command log.
/// </summary>
/// <remarks>A damage divides by the length it is given, so the bytes handed to one are never empty.</remarks>
internal static class MessageDamage
{
    /// <summary>The most bytes one damage adds or takes away.</summary>
    internal const int MostBytesAddedOrLost = 4;

    private const int BitsInAByte = 8;

    private static readonly Damage[] Damages = [FlipABit, CutShort, AddBytes, LoseBytes];

    internal delegate byte[] Damage(byte[] bytes, int where, byte[] with);

    /// <summary>One of the four changes, or none: as often left whole as changed in one way.</summary>
    internal static Gen<Damage> Any =>
        Gen.Frequency(
            (1, Gen.Const<Damage>(static (bytes, _, _) => bytes)), (Damages.Length, Gen.OneOf(Damages)));

    private static byte[] FlipABit(byte[] bytes, int where, byte[] with)
    {
        var at = where % bytes.Length;
        return [.. bytes[..at], (byte)(bytes[at] ^ (1 << (with[0] % BitsInAByte))), .. bytes[(at + 1)..]];
    }

    private static byte[] CutShort(byte[] bytes, int where, byte[] with) => bytes[..(where % bytes.Length)];

    private static byte[] AddBytes(byte[] bytes, int where, byte[] with)
    {
        var at = where % (bytes.Length + 1);
        return [.. bytes[..at], .. with, .. bytes[at..]];
    }

    private static byte[] LoseBytes(byte[] bytes, int where, byte[] with)
    {
        var at = where % bytes.Length;
        return [.. bytes[..at], .. bytes[int.Min(at + with.Length, bytes.Length)..]];
    }
}
