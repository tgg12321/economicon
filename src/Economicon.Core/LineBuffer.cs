// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text.Unicode;

namespace Economicon.Core;

/// <summary>The UTF-8 bytes of log lines on their way to the stream: written out whenever the buffer is full.</summary>
internal sealed class LineBuffer(Stream output)
{
    // T3 measured this size: a write to the stream per line or per tick costs more than the lines themselves.
    private const int Capacity = 64 * 1024;

    // long.MinValue, the longest: a sign and 19 digits.
    private const int LongestNumber = 20;

    // What JSON does not allow bare inside a string: the quote, the backslash and the control characters.
    private static readonly SearchValues<char> MustEscape = SearchValues.Create(
        "\"\\\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000a\u000b\u000c\u000d\u000e\u000f"
        + "\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f");

    private readonly byte[] _bytes = new byte[Capacity];
    private int _length;

    private Span<byte> Free => _bytes.AsSpan(_length);

    public void WriteRaw(ReadOnlySpan<byte> utf8)
    {
        if (utf8.Length > Free.Length)
        {
            Flush();
        }

        utf8.CopyTo(Free);
        _length += utf8.Length;
    }

    public void WriteNumber(long number)
    {
        if (Free.Length < LongestNumber)
        {
            Flush();
        }

        _ = number.TryFormat(Free, out var written, default, CultureInfo.InvariantCulture);
        _length += written;
    }

    /// <summary>Writes <paramref name="text"/> as the inside of a JSON string.</summary>
    public void WriteText(ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            var escaped = text.IndexOfAny(MustEscape);
            if (escaped < 0)
            {
                WritePlain(text);
                return;
            }

            WritePlain(text[..escaped]);
            WriteEscape(text[escaped]);
            text = text[(escaped + 1)..];
        }
    }

    public void Flush()
    {
        output.Write(_bytes, 0, _length);
        _length = 0;
    }

    /// <summary>
    /// Writes <paramref name="text"/> as its UTF-8 bytes and nothing else: no escaping and no line ending. A
    /// hash trail's lines are not JSON, and which characters they may hold is checked where they are written.
    /// </summary>
    public void WritePlain(ReadOnlySpan<char> text)
    {
        // Whatever does not fit stays unread, so a text longer than the buffer goes out in pieces.
        int read;
        int written;
        while (Utf8.FromUtf16(text, Free, out read, out written) == OperationStatus.DestinationTooSmall)
        {
            _length += written;
            text = text[read..];
            Flush();
        }

        _length += written;
    }

    private void WriteEscape(char escaped)
    {
        switch (escaped)
        {
            case '"':
                WriteRaw("\\\""u8);
                break;
            case '\\':
                WriteRaw("\\\\"u8);
                break;
            case '\n':
                WriteRaw("\\n"u8);
                break;
            case '\r':
                WriteRaw("\\r"u8);
                break;
            case '\t':
                WriteRaw("\\t"u8);
                break;
            default:
                WriteRaw("\\u00"u8);
                WriteRaw([HexDigit(escaped >> 4), HexDigit(escaped & 0xF)]);
                break;
        }
    }

    private static byte HexDigit(int value) => (byte)(value < 10 ? '0' + value : 'a' + value - 10);
}
