// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Unicode;
using Economicon.Core;

namespace Economicon.Session;

// The JSON-RPC 2.0 half of the reader: the content of a request whose header block was read and whose token
// was this run's. Splitting the file this way keeps framing (how much to read, from whom) apart from what the
// content has to say, which are the two things a malformed request can be wrong about.
public sealed partial class ControlRequestReader
{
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
