// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Session;

/// <summary>
/// Takes control requests off one client's stream (design section 9). A request is a header block of
/// <c>Content-Length</c> and <c>Token</c>, a blank line, and the JSON-RPC 2.0 request itself, which is the
/// framing the language server protocol and .NET's StreamJsonRpc use (work/m2-control-api/progress.md, T2):
/// the length comes before the content, so content over the limit is refused without reading it, and the
/// token comes before the content, so a caller without this run's token has no JSON read for it at all.
/// </summary>
/// <remarks>
/// Everything a client sends is untrusted input. Whatever the bytes are, <see cref="TryRead"/> either gives a
/// whole request or sets <see cref="Refusal"/>, and never throws. A refusal ends the connection: bytes the
/// reader could not read leave it unsure where the next request starts, so the host answers with the refusal
/// and closes.
/// </remarks>
public sealed partial class ControlRequestReader
{
    /// <summary>The most content bytes one request may carry, which its <c>Content-Length</c> must not exceed.</summary>
    public const int ContentByteLimit = 64 * 1024;

    /// <summary>The most bytes a request's header block may take, up to and including its blank line.</summary>
    public const int HeaderByteLimit = 256;

    // A request is an object of a handful of members, one of them an arguments object of its own; nesting
    // past this is nothing a method asks for and is the shape a stack-exhausting input takes.
    private const int MostNestedJson = 16;

    // Longer than any length within the content limit, so a length of leading zeroes is refused as a length
    // and never overflows the parse.
    private const int MostContentLengthDigits = 10;

    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        MaxDepth = MostNestedJson,
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
    };

    private readonly Stream _from;
    private readonly byte[] _token;

    // One buffer for the life of the connection: the header block, the content it describes, and whatever of
    // the next request arrived with them, which Compact moves to the front before the next read.
    private readonly byte[] _buffer = new byte[HeaderByteLimit + ContentByteLimit];
    private int _filled;
    private int _read;
    private bool _finished;

    /// <summary>Reads the requests <paramref name="from"/> carries, taking only those that carry <paramref name="token"/>.</summary>
    public ControlRequestReader(Stream from, ReadOnlySpan<byte> token)
    {
        ArgumentNullException.ThrowIfNull(from);
        _from = from;
        _token = token.ToArray();
    }

    /// <summary>
    /// Why the connection was refused, or null while the reader has refused nothing. Set at most once: the
    /// reader gives no further request after a refusal.
    /// </summary>
    public ControlRefusal? Refusal { get; private set; }

    /// <summary>
    /// Reads the next whole request. False means no request came: the client closed the connection when
    /// <see cref="Refusal"/> is null, and otherwise its bytes were refused and the connection is over.
    /// </summary>
    public bool TryRead(out ControlRequest request)
    {
        request = default;
        if (_finished)
        {
            return false;
        }

        Compact();
        var headerLength = HeaderBlockLength();
        if (headerLength == 0
            || !TryReadHeaders(headerLength, out var contentLength)
            || !TryFillContent(headerLength + contentLength)
            || !TryParse(headerLength, contentLength, out request))
        {
            _finished = true;
            return false;
        }

        _read = headerLength + contentLength;
        return true;
    }

    // The bytes of the header block, counting its blank line, or 0 when the client has gone or the block was
    // refused. Reads no further than one byte past the block's limit, so content over the limit is still
    // unread when its length is refused.
    private int HeaderBlockLength()
    {
        var scanned = 0;
        while (true)
        {
            var blankLine = BlankLineEnd(scanned);
            if (blankLine > HeaderByteLimit || (blankLine < 0 && _filled > HeaderByteLimit))
            {
                // Either the block ends past the limit or there is no end to it within the limit. A block the
                // buffer holds no room for would leave the content it describes no room either.
                Refuse(
                    ControlRefusal.InvalidRequest,
                    FormattableString.Invariant($"the header block is over its limit of {HeaderByteLimit} bytes."));
                return 0;
            }

            if (blankLine > 0)
            {
                return blankLine;
            }

            // A blank line can straddle two fills, so rescan the last three bytes of what is already here.
            scanned = _filled < 3 ? 0 : _filled - 3;

            if (!Fill(HeaderByteLimit + 1))
            {
                if (_filled > 0)
                {
                    Refuse(ControlRefusal.InvalidRequest, "the request ended before the blank line that ends its headers.");
                }

                return 0;
            }
        }
    }

    // Where the header block's blank line ends, searching from scanned, or -1 while no blank line is here.
    private int BlankLineEnd(int scanned)
    {
        var found = _buffer.AsSpan(scanned, _filled - scanned).IndexOf("\r\n\r\n"u8);
        return found < 0 ? -1 : scanned + found + 4;
    }

    private bool TryReadHeaders(int headerLength, out int contentLength)
    {
        contentLength = 0;
        if (!TryWalkHeaders(headerLength, out var length, out var token))
        {
            return false;
        }

        // Before the length, and so before anything is read or allocated for the content: a caller without
        // this run's token learns only that it was refused.
        if (token.At < 0 || !CryptographicOperations.FixedTimeEquals(_buffer.AsSpan(token.At, token.Length), _token))
        {
            Refuse(ControlRefusal.Unauthorized, "the request carried no token, or not this run's token.");
            return false;
        }

        return TryContentLength(length, out contentLength);
    }

    // Each header line of the block, as the byte range of its value. A range of (-1, 0) means the header was
    // not there.
    private bool TryWalkHeaders(int headerLength, out (int At, int Length) length, out (int At, int Length) token)
    {
        length = (-1, 0);
        token = (-1, 0);
        var at = 0;
        var lastLine = headerLength - 2;
        while (at < lastLine)
        {
            var lineEnd = _buffer.AsSpan(at, lastLine - at).IndexOf("\r\n"u8);
            var line = lineEnd < 0 ? _buffer.AsSpan(at, lastLine - at) : _buffer.AsSpan(at, lineEnd);
            if (!TryHeader(at, line, ref length, ref token))
            {
                return false;
            }

            at += line.Length + 2;
        }

        return true;
    }

    private bool TryHeader(int at, ReadOnlySpan<byte> line, ref (int At, int Length) length, ref (int At, int Length) token)
    {
        var colon = line.IndexOf((byte)':');
        if (colon < 0)
        {
            Refuse(ControlRefusal.InvalidRequest, "a header line has no colon between its name and its value.");
            return false;
        }

        var name = line[..colon];
        var value = ValueRangeOf(at, line, colon);
        if (name.SequenceEqual("Content-Length"u8))
        {
            return TakeHeader("Content-Length", value, ref length);
        }

        if (name.SequenceEqual("Token"u8))
        {
            return TakeHeader("Token", value, ref token);
        }

        Refuse(ControlRefusal.InvalidRequest, "a header line names a header this host does not serve.");
        return false;
    }

    private bool TakeHeader(string name, (int At, int Length) value, ref (int At, int Length) into)
    {
        if (into.At >= 0)
        {
            Refuse(ControlRefusal.InvalidRequest, $"the request names the {name} header more than once.");
            return false;
        }

        into = value;
        return true;
    }

    private bool TryContentLength((int At, int Length) length, out int contentLength)
    {
        contentLength = 0;
        if (length.At < 0)
        {
            Refuse(ControlRefusal.InvalidRequest, "the request has no Content-Length header.");
            return false;
        }

        var digits = _buffer.AsSpan(length.At, length.Length);
        if (digits.Length is 0 or > MostContentLengthDigits
            || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out contentLength))
        {
            Refuse(ControlRefusal.InvalidRequest, "the Content-Length header's value is not a count of bytes.");
            return false;
        }

        if (contentLength > ContentByteLimit)
        {
            Refuse(
                ControlRefusal.InvalidRequest,
                FormattableString.Invariant(
                    $"the request's content of {contentLength} bytes is over the limit of {ContentByteLimit} bytes."));
            return false;
        }

        return true;
    }

    private bool TryFillContent(int needed)
    {
        while (_filled < needed)
        {
            if (!Fill(needed))
            {
                Refuse(ControlRefusal.InvalidRequest, "the request ended before the content its Content-Length promised.");
                return false;
            }
        }

        return true;
    }

    private void Refuse(int code, string message) => Refusal = new ControlRefusal(code, message);

    // Where a header's value lies: after the colon and the spaces a client may put there, as a range into the
    // buffer rather than a copy, so the token is compared where it arrived.
    private static (int At, int Length) ValueRangeOf(int at, ReadOnlySpan<byte> line, int colon)
    {
        var value = line[(colon + 1)..];
        var spaces = value.Length - value.TrimStart((byte)' ').Length;
        return (at + colon + 1 + spaces, value.Length - spaces);
    }

    private void Compact()
    {
        if (_read > 0)
        {
            _buffer.AsSpan(_read, _filled - _read).CopyTo(_buffer);
            _filled -= _read;
            _read = 0;
        }
    }

    // Reads once into the buffer, no further than upTo bytes of this request. False at the end of the stream.
    private bool Fill(int upTo)
    {
        var read = _from.Read(_buffer, _filled, upTo - _filled);
        _filled += read;
        return read > 0;
    }
}
