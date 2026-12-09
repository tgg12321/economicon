// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// FNV-1a over 64-bit words, the fold the fingerprint tests already take: an xor and a multiply by an odd
/// number are both reversible, so two runs differing in one word can never fold alike, however many words
/// follow. A row's fold line carries the fold of its whole input set, of which the trail writes only a
/// sample.
/// </summary>
internal static class TrailFingerprint
{
    /// <summary>FNV-1a's 64-bit offset basis: where a fold starts.</summary>
    public const ulong OffsetBasis = 14695981039346656037UL;

    private const ulong Prime = 1099511628211UL;

    /// <summary>The fold of <paramref name="fingerprint"/> and one more word.</summary>
    public static ulong Folded(ulong fingerprint, ulong word) => unchecked((fingerprint ^ word) * Prime);

    /// <summary>
    /// The fold of <paramref name="fingerprint"/> and every byte of <paramref name="bytes"/> in turn: the
    /// summary's number over a section covers the bytes that section wrote and nothing else.
    /// </summary>
    public static ulong FoldedOver(ulong fingerprint, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            fingerprint = Folded(fingerprint, value);
        }

        return fingerprint;
    }

    /// <summary>
    /// A text folded character by character with the same step: what the row wrote is what is folded, so a
    /// result that changed shape moves the fold exactly as a result that changed value does.
    /// </summary>
    public static ulong OfText(string text)
    {
        var folded = OffsetBasis;
        foreach (var character in text)
        {
            folded = Folded(folded, character);
        }

        return folded;
    }
}
