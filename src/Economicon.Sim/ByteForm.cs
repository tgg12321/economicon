// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the byte forms of the world's entity stores share with a table's: every block of values starts at a
/// multiple of eight bytes, so a reader can map a block straight into an array. It also words the refusals of
/// reading a form back, so every store refuses in the same terms (work/m2-snapshots/progress.md, T3).
/// </summary>
internal static class ByteForm
{
    private const int BlockAlignment = 8;

    private static ReadOnlySpan<byte> Zeros => [0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>The zero bytes that follow a block of <paramref name="length"/> bytes, up to the next multiple of eight.</summary>
    internal static ReadOnlySpan<byte> ZerosAfter(int length) =>
        Zeros[..((BlockAlignment - (length % BlockAlignment)) % BlockAlignment)];

    /// <summary>
    /// Reads the zero bytes that follow a block of <paramref name="blockBytes"/> bytes and refuses any that
    /// is not zero. Checked rather than skipped: a byte of the padding that is not zero is one no writer of
    /// a form produced, and reading it back would give one store two byte forms.
    /// </summary>
    /// <param name="store">The store the bytes are being read into.</param>
    /// <param name="reader">The bytes, positioned at the padding.</param>
    /// <param name="length">The store's whole byte form, for the byte a refusal names.</param>
    /// <param name="blockBytes">The block the padding follows.</param>
    /// <param name="what">What is being read, for the message of a refusal.</param>
    internal static void ReadTheZerosAfter(
        NamespacedId store, ref ByteReader reader, int length, int blockBytes, string what)
    {
        var padding = reader.ReadRawBytes(what, ZerosAfter(blockBytes).Length);
        if (padding.IndexOfAnyExcept((byte)0) >= 0)
        {
            throw Refused(store, length - reader.Remaining, what, FormattableString.Invariant(
                $"store '{store}' fills each block of its byte form up to a multiple of {BlockAlignment} bytes with zeros, and these bytes are not all zero"));
        }
    }

    /// <summary>
    /// Bytes that are not <paramref name="store"/>'s byte form. The byte counts from the store's own start,
    /// because a store's bytes are read out of the middle of a snapshot and the reader gives what is left of
    /// the input rather than where it is in it.
    /// </summary>
    /// <param name="store">The store the bytes were being read into.</param>
    /// <param name="offset">The byte of the store's form the refused value starts at.</param>
    /// <param name="what">What was being read, for the message and for <see cref="ByteFormatException.What"/>.</param>
    /// <param name="reason">Why the bytes are not the form, in the store's own terms.</param>
    internal static ByteFormatException Refused(NamespacedId store, int offset, string what, string reason) =>
        new(
            FormattableString.Invariant($"At byte {offset} of store '{store}', reading {what}: {reason}."),
            offset,
            what);
}
