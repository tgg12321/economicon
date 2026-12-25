// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text.Unicode;

namespace Economicon.Core;

/// <summary>
/// The UTF-8 bytes of lines on their way to a stream. A log's are handed over to the stream's writer whenever
/// the buffer is full, so the thread that logs never waits for the stream; a hash trail's are written to
/// the stream there and then, by the one thread that writes the trail.
/// </summary>
internal sealed class LineBuffer
{
    // long.MinValue, the longest: a sign and 19 digits.
    private const int LongestNumber = 20;

    // What JSON does not allow bare inside a string: the quote, the backslash and the control characters.
    private static readonly SearchValues<char> MustEscape = SearchValues.Create(
        "\"\\\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000a\u000b\u000c\u000d\u000e\u000f"
        + "\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f");

    // One or the other: the writer whose thread writes a log's stream, or the stream itself.
    private readonly LogStreamWriter? _writer;
    private readonly Stream? _output;

    // The ring a crash report reads, where the log was given one: every byte that goes to the stream is
    // copied into it as it is written, because a line still in this buffer has not reached the file yet.
    private readonly RecentLines? _recent;

    private byte[] _bytes = new byte[LogStreamWriter.BufferBytes];
    private int _length;

    /// <summary>A buffer whose full buffers change hands with <paramref name="writer"/>, which writes them.</summary>
    public LineBuffer(LogStreamWriter writer) => _writer = writer;

    /// <summary>The same, also keeping the lines written in <paramref name="recent"/> for a crash report.</summary>
    public LineBuffer(LogStreamWriter writer, RecentLines recent)
    {
        _writer = writer;
        _recent = recent;
    }

    /// <summary>A buffer that writes <paramref name="output"/> itself, on the thread that fills it.</summary>
    public LineBuffer(Stream output) => _output = output;

    private Span<byte> Free => _bytes.AsSpan(_length);

    public void WriteRaw(ReadOnlySpan<byte> utf8)
    {
        if (utf8.Length > Free.Length)
        {
            HandOver();
        }

        utf8.CopyTo(Free);
        Written(utf8.Length);
    }

    public void WriteNumber(long number)
    {
        if (Free.Length < LongestNumber)
        {
            HandOver();
        }

        _ = number.TryFormat(Free, out var written, default, CultureInfo.InvariantCulture);
        Written(written);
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

    /// <summary>
    /// Hands the lines written so far over to the stream's writer, which may not have written them yet. A
    /// buffer with no writer puts them in the stream before this returns.
    /// </summary>
    public void HandOver()
    {
        if (_length == 0)
        {
            return;
        }

        if (_writer is null)
        {
            _output!.Write(_bytes, 0, _length);
        }
        else
        {
            _bytes = _writer.Exchange(_bytes, _length);
        }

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
            Written(written);
            text = text[read..];
            HandOver();
        }

        Written(written);
    }

    // The one place bytes become part of the buffer, so the ring sees every byte of every line exactly once.
    private void Written(int count)
    {
        _recent?.Append(_bytes.AsSpan(_length, count));
        _length += count;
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
