// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The two things the reader needs to know about UTF-8 bytes: whether they are text at all, and how many
/// columns a byte is worth. A pack is untrusted input (design section 8), and the platform's JSON reader
/// checks a string's bytes only when it transcodes the value - which a reader that keeps the text as bytes
/// never does - so the bytes are checked here instead.
/// </summary>
internal static class Utf8Text
{
    /// <summary>
    /// The offset of the first byte of the first sequence that is not valid UTF-8, or -1 when every byte is.
    /// Overlong encodings, surrogates, values above U+10FFFF and truncated sequences all count as invalid.
    /// </summary>
    internal static int FirstInvalidByte(ReadOnlySpan<byte> source)
    {
        var at = 0;
        while (at < source.Length)
        {
            var lead = source[at];
            if (lead < 0x80)
            {
                at++;
                continue;
            }

            var (length, least) = SequenceShape(lead);
            if (length == 0 || at + length > source.Length)
            {
                return at;
            }

            var scalar = lead & LeadBits(length);
            for (var i = 1; i < length; i++)
            {
                var next = source[at + i];
                if (next is < 0x80 or > 0xBF)
                {
                    return at;
                }

                scalar = (scalar << 6) | (next & 0x3F);
            }

            if (scalar < least || scalar > 0x10FFFF || scalar is >= 0xD800 and <= 0xDFFF)
            {
                return at;
            }

            at += length;
        }

        return -1;
    }

    /// <summary>
    /// How many UTF-16 code units a byte adds to a column: none for a continuation byte, two for the lead of
    /// a four-byte sequence, which an editor shows as a surrogate pair, one for everything else.
    /// </summary>
    internal static int Utf16Units(byte b) => b switch
    {
        >= 0x80 and <= 0xBF => 0,
        >= 0xF0 => 2,
        _ => 1,
    };

    /// <summary>
    /// The 1-based line and column of a byte offset, walked from the start. Only a fault asks for this, so
    /// walking is cheaper than the table every value would otherwise pay for.
    /// </summary>
    internal static ContentLocation PositionOf(ReadOnlySpan<byte> source, string pack, string path, int offset)
    {
        var line = 1;
        var column = 1;
        for (var at = 0; at < offset; at++)
        {
            var b = source[at];
            if (b == (byte)'\n')
            {
                line++;
                column = 1;
            }
            else if (b == (byte)'\r')
            {
                if (at + 1 < source.Length && source[at + 1] == (byte)'\n')
                {
                    at++;
                }

                line++;
                column = 1;
            }
            else
            {
                column += Utf16Units(b);
            }
        }

        return new ContentLocation(pack, path, line, column);
    }

    // 0xC0 and 0xC1 would only ever encode an ASCII byte the long way, and 0xF5 upwards is past U+10FFFF.
    private static (int Length, int Least) SequenceShape(byte lead) => lead switch
    {
        >= 0xC2 and <= 0xDF => (2, 0x80),
        >= 0xE0 and <= 0xEF => (3, 0x800),
        >= 0xF0 and <= 0xF4 => (4, 0x10000),
        _ => (0, 0),
    };

    private static int LeadBits(int length) => length switch
    {
        2 => 0x1F,
        3 => 0x0F,
        _ => 0x07,
    };
}
