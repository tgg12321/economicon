// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Unicode;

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
public sealed class ControlRequestReader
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
            if (blankLine > 0)
            {
                return blankLine;
            }

            // A blank line can straddle two fills, so rescan the last three bytes of what is already here.
            scanned = _filled < 3 ? 0 : _filled - 3;
            if (_filled > HeaderByteLimit)
            {
                Refuse(
                    ControlRefusal.InvalidRequest,
                    FormattableString.Invariant($"the header block is over its limit of {HeaderByteLimit} bytes."));
                return 0;
            }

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

    private bool TryParse(int headerLength, int contentLength, out ControlRequest request)
    {
        request = default;
        var content = _buffer.AsMemory(headerLength, contentLength);

        // Before the JSON reader, which validates the text of the strings it is asked for and not the bytes
        // it skips over: whatever a method later reads out of the arguments is UTF-8 by then.
        if (!Utf8.IsValid(content.Span))
        {
            Refuse(ControlRefusal.ParseError, "the request's content is not valid UTF-8.");
            return false;
        }

        try
        {
            return TryReadRequest(headerLength, content, out request);
        }
        catch (JsonException bad)
        {
            Refuse(ControlRefusal.ParseError, $"the request's content is not valid JSON: {bad.Message}");
            return false;
        }
    }

    // The members of a JSON-RPC 2.0 request (specification, section 4): jsonrpc, method and id are required,
    // params is optional, and a member the specification does not define is refused rather than ignored, so a
    // client learns at once that this host did not read what it sent.
    private bool TryReadRequest(int headerLength, ReadOnlyMemory<byte> content, out ControlRequest request)
    {
        request = default;
        var reader = new Utf8JsonReader(content.Span, ReaderOptions);
        var members = new Members { Id = (-1, 0), Arguments = (-1, 0) };
        if (!reader.Read() || reader.TokenType is not JsonTokenType.StartObject)
        {
            Refuse(
                ControlRefusal.InvalidRequest,
                "the content must be one JSON object: this host takes one request at a time, not a batch.");
            return false;
        }

        while (reader.Read() && reader.TokenType is JsonTokenType.PropertyName)
        {
            if (!TryMember(ref reader, ref members))
            {
                return false;
            }
        }

        // Anything after the request's object is a second value, which the reader refuses as invalid JSON.
        _ = reader.Read();
        return TryRequestOf(headerLength, members, out request);
    }

    private bool TryMember(ref Utf8JsonReader reader, ref Members members)
    {
        if (reader.ValueTextEquals("jsonrpc"u8))
        {
            return TryVersion(ref reader, ref members);
        }

        if (reader.ValueTextEquals("method"u8))
        {
            return TryMethod(ref reader, ref members);
        }

        if (reader.ValueTextEquals("id"u8))
        {
            return TryId(ref reader, ref members);
        }

        if (reader.ValueTextEquals("params"u8))
        {
            return TryArguments(ref reader, ref members);
        }

        Refuse(ControlRefusal.InvalidRequest, "the request has a member no JSON-RPC 2.0 request has.");
        return false;
    }

    private bool TryVersion(ref Utf8JsonReader reader, ref Members members)
    {
        if (members.Version)
        {
            return Repeated("jsonrpc");
        }

        if (!reader.Read() || reader.TokenType is not JsonTokenType.String || !reader.ValueTextEquals("2.0"u8))
        {
            Refuse(ControlRefusal.InvalidRequest, "the request's jsonrpc member must be the string 2.0.");
            return false;
        }

        members.Version = true;
        return true;
    }

    private bool TryMethod(ref Utf8JsonReader reader, ref Members members)
    {
        if (members.Method is not null)
        {
            return Repeated("method");
        }

        if (!reader.Read() || reader.TokenType is not JsonTokenType.String)
        {
            Refuse(ControlRefusal.InvalidRequest, "the request's method member must be a string.");
            return false;
        }

        var method = reader.GetString() ?? string.Empty;
        if (method.Length == 0 || method.StartsWith("rpc.", StringComparison.Ordinal))
        {
            Refuse(
                ControlRefusal.InvalidRequest,
                "the request's method member must name a method, and names beginning rpc. are reserved.");
            return false;
        }

        members.Method = method;
        return true;
    }

    private bool TryId(ref Utf8JsonReader reader, ref Members members)
    {
        if (members.Id.At >= 0)
        {
            return Repeated("id");
        }

        if (!reader.Read() || reader.TokenType is not (JsonTokenType.Number or JsonTokenType.String))
        {
            Refuse(ControlRefusal.InvalidRequest, "the request's id member must be a number or a string.");
            return false;
        }

        members.Id = TokenRange(ref reader);
        return true;
    }

    private bool TryArguments(ref Utf8JsonReader reader, ref Members members)
    {
        if (members.Arguments.At >= 0)
        {
            return Repeated("params");
        }

        if (!reader.Read() || reader.TokenType is not JsonTokenType.StartObject)
        {
            Refuse(ControlRefusal.InvalidRequest, "the request's params member must be an object of named arguments.");
            return false;
        }

        var at = reader.TokenStartIndex;
        reader.Skip();
        members.Arguments = ((int)at, (int)(reader.BytesConsumed - at));
        return true;
    }

    private bool TryRequestOf(int headerLength, Members members, out ControlRequest request)
    {
        request = default;
        if (!members.Version)
        {
            Refuse(ControlRefusal.InvalidRequest, "the request has no jsonrpc member saying 2.0.");
            return false;
        }

        if (members.Method is null)
        {
            Refuse(ControlRefusal.InvalidRequest, "the request has no method member naming what to run.");
            return false;
        }

        // A JSON-RPC request without an id is a notification, which must go unanswered. This host answers
        // every request it runs, so that whoever sent it knows what the host did; it serves no notifications.
        if (members.Id.At < 0)
        {
            Refuse(ControlRefusal.InvalidRequest, "the request has no id member for its response to carry back.");
            return false;
        }

        request = new ControlRequest(
            members.Method,
            _buffer.AsMemory(headerLength + members.Id.At, members.Id.Length),
            members.Arguments.At < 0
                ? default
                : _buffer.AsMemory(headerLength + members.Arguments.At, members.Arguments.Length));
        return true;
    }

    private bool Repeated(string member)
    {
        Refuse(ControlRefusal.InvalidRequest, $"the request names its {member} member more than once.");
        return false;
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

    // Where the token the reader is on lies in the content it was given.
    private static (int At, int Length) TokenRange(ref Utf8JsonReader reader) =>
        ((int)reader.TokenStartIndex, (int)(reader.BytesConsumed - reader.TokenStartIndex));

    // What the parse has found so far, so that reading the members and judging them are separate steps.
    private struct Members
    {
        public string? Method;
        public bool Version;
        public (int At, int Length) Id;
        public (int At, int Length) Arguments;
    }
}
