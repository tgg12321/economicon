// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Session;

/// <summary>
/// One control client's connection: reads the requests it sends, runs the method each one names, and writes
/// a response carrying that request's id back, in arrival order (design section 9).
/// </summary>
/// <remarks>
/// The connection is the control API's host boundary. Whatever a client sends, and whatever a method does
/// with it, becomes a response rather than an exception out of <see cref="Serve"/>: a refused request ends the
/// connection, and a method that throws ends only its own request.
/// </remarks>
public sealed class ControlConnection : IDisposable
{
    private readonly Stream _stream;
    private readonly ControlRequestReader _reader;
    private readonly IReadOnlyDictionary<string, ControlMethod> _methods;

    // Two buffers, reused for the life of the connection: a method writes its result into one, and only a
    // result written whole goes into the response, so a method that throws leaves no half-written response.
    private readonly ArrayBufferWriter<byte> _result = new(256);
    private readonly ArrayBufferWriter<byte> _response = new(512);
    private readonly Utf8JsonWriter _resultWriter;
    private readonly Utf8JsonWriter _responseWriter;
    private volatile bool _answering;

    /// <summary>
    /// Serves <paramref name="methods"/> to the client on <paramref name="stream"/>, taking only requests
    /// that carry <paramref name="token"/>. The connection does not own the stream.
    /// </summary>
    public ControlConnection(
        Stream stream,
        ReadOnlySpan<byte> token,
        IReadOnlyDictionary<string, ControlMethod> methods)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(methods);
        _stream = stream;
        _methods = methods;
        _reader = new ControlRequestReader(stream, token);
        _resultWriter = new Utf8JsonWriter(_result);
        _responseWriter = new Utf8JsonWriter(_response);
    }

    /// <summary>
    /// Whether a request has been read whose response is not yet written whole. Any thread may ask, so a
    /// host that is ending can tell a client it still owes an answer from one that is only connected.
    /// </summary>
    public bool IsAnswering => _answering;

    /// <summary>
    /// Answers every request the client sends, returning when it closes the connection or when a request was
    /// refused, after writing the refusal as the last response.
    /// </summary>
    public void Serve()
    {
        while (_reader.TryRead(out var request))
        {
            _answering = true;
            Answer(in request);
            _answering = false;
        }

        if (_reader.Refusal is { } refusal)
        {
            // No id: the bytes were not a request, so there is nothing to carry back (JSON-RPC 2.0, section 5).
            WriteError(default, refusal);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _resultWriter.Dispose();
        _responseWriter.Dispose();
    }

    private void Answer(in ControlRequest request)
    {
        if (!_methods.TryGetValue(request.Method, out var method))
        {
            WriteError(
                request.Id,
                new ControlRefusal(ControlRefusal.MethodNotFound, $"this host serves no method named {request.Method}."));
            return;
        }

        if (!TryRun(in request, method, out var result))
        {
            return;
        }

        _response.ResetWrittenCount();
        _responseWriter.Reset();
        _responseWriter.WriteStartObject();
        _responseWriter.WriteString("jsonrpc"u8, "2.0"u8);
        WriteId(request.Id);
        _responseWriter.WritePropertyName("result"u8);
        _responseWriter.WriteRawValue(result, skipInputValidation: true);
        _responseWriter.WriteEndObject();
        _responseWriter.Flush();
        Send();
    }

    // Runs a method over its own result buffer. A method is engine or mod code given a client's arguments: if
    // it throws, the client is told its request failed and the connection goes on to the next one.
    private bool TryRun(in ControlRequest request, ControlMethod method, out ReadOnlySpan<byte> result)
    {
        _result.ResetWrittenCount();
        _resultWriter.Reset();
        try
        {
            method(in request, _resultWriter);
            _resultWriter.Flush();
        }
        catch (Exception failed)
        {
            result = default;
            WriteError(request.Id, new ControlRefusal(ControlRefusal.InternalError, failed.Message));
            return false;
        }

        result = _result.WrittenSpan;
        return true;
    }

    private void WriteError(ReadOnlyMemory<byte> id, ControlRefusal refusal)
    {
        _response.ResetWrittenCount();
        _responseWriter.Reset();
        _responseWriter.WriteStartObject();
        _responseWriter.WriteString("jsonrpc"u8, "2.0"u8);
        WriteId(id);
        _responseWriter.WriteStartObject("error"u8);
        _responseWriter.WriteNumber("code"u8, refusal.Code);
        _responseWriter.WriteString("message"u8, refusal.Message);
        _responseWriter.WriteEndObject();
        _responseWriter.WriteEndObject();
        _responseWriter.Flush();
        Send();
    }

    private void WriteId(ReadOnlyMemory<byte> id)
    {
        _responseWriter.WritePropertyName("id"u8);
        if (id.IsEmpty)
        {
            _responseWriter.WriteNullValue();
        }
        else
        {
            _responseWriter.WriteRawValue(id.Span, skipInputValidation: true);
        }
    }

    private void Send()
    {
        Span<byte> header = stackalloc byte[32];
        "Content-Length: "u8.CopyTo(header);
        var at = "Content-Length: "u8.Length;
        _ = _response.WrittenCount.TryFormat(header[at..], out var digits, provider: CultureInfo.InvariantCulture);
        at += digits;
        "\r\n\r\n"u8.CopyTo(header[at..]);
        _stream.Write(header[..(at + 4)]);
        _stream.Write(_response.WrittenSpan);
        _stream.Flush();
    }
}
