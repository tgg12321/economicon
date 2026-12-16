// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Economicon.Cli;

/// <summary>
/// The client side of the control API: it connects to the address a connection file names, sends one
/// request carrying that run's token and reads the response the host framed back
/// (docs/design/2026-12-04-engine-design.md, section 9). <see cref="CallCommand"/> is how a shell reaches it.
/// </summary>
internal sealed class ControlClient : IDisposable
{
    /// <summary>
    /// How long to wait for the address to answer. The listener is already accepting when its connection
    /// file appears, so a wait here means the file outlived the serve that wrote it; a second is far longer
    /// than a connection to a listening endpoint takes, even on a loaded machine.
    /// </summary>
    public const int ConnectPatienceMilliseconds = 1_000;

    private const string PipeAddress = "pipe://";
    private const string LoopbackAddress = "tcp://127.0.0.1:";

    // The 32 random bytes ConnectionFile.NewToken writes as unpadded base64url.
    private const int TokenCharacters = 43;

    // The response header is the one Content-Length line, as the request's is (ControlRequestReader).
    private const int HeaderByteLimit = 256;

    // A bound on what the client will allocate for one answer, so a length a host never meant to send is
    // refused rather than reserved. Far above any answer the served methods give (tens of bytes) and above a
    // bounded listing of a store (.claude/rules/visibility.md), which is what grows this.
    private const int ContentByteLimit = 1 << 20;

    private const string LengthHeader = "Content-Length: ";

    private readonly Stream _stream;
    private readonly string _token;

    private ControlClient(Stream stream, string token)
    {
        _stream = stream;
        _token = token;
    }

    /// <summary>
    /// Connects to this address, which may be one no host serves any more: a connection file is left behind
    /// by a serve that died without clearing up.
    /// </summary>
    /// <exception cref="IOException">Nothing answered at the address, or the connection failed.</exception>
    public static ControlClient ConnectTo(
        string endpoint, string token, int millisecondsToWait = ConnectPatienceMilliseconds)
    {
        if (token is null || token.Length != TokenCharacters || token.Any(char.IsWhiteSpace) || !Base64Url.IsValid(token))
        {
            throw new IOException($"Invalid connection file field 'token': expected {TokenCharacters} base64url characters.");
        }

        ValidateEndpoint(endpoint);
        return new(Connect(endpoint, millisecondsToWait), token);
    }

    private static void ValidateEndpoint(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            throw new IOException("Invalid connection file field 'endpoint': expected a pipe or loopback address.");
        }

        if (endpoint.StartsWith(PipeAddress, StringComparison.Ordinal))
        {
            var name = endpoint[PipeAddress.Length..];
            if (string.IsNullOrWhiteSpace(name) || name.Equals("anonymous", StringComparison.OrdinalIgnoreCase)
                || name.Any(character => char.IsControl(character) || character is '/' or '\\' or ':'))
            {
                throw new IOException("Invalid connection file field 'endpoint' pipe name: expected a nonempty pipe name without separators.");
            }
        }
        else if (endpoint.StartsWith(LoopbackAddress, StringComparison.Ordinal))
        {
            _ = LoopbackPort(endpoint);
        }
        else
        {
            throw new IOException("Invalid connection file field 'endpoint': expected pipe:// or tcp://127.0.0.1:port.");
        }
    }

    private static int LoopbackPort(string endpoint)
    {
        if (!int.TryParse(endpoint.AsSpan(LoopbackAddress.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            || port < IPEndPoint.MinPort + 1 || port > IPEndPoint.MaxPort)
        {
            throw new IOException("Invalid connection file field 'endpoint' port: expected a whole number from 1 to 65535.");
        }

        return port;
    }

    /// <summary>Sends this request and reads the response to it, as the text of its JSON.</summary>
    /// <param name="method">The method name the request carries.</param>
    /// <param name="id">The id the response comes back under.</param>
    /// <param name="arguments">The JSON object the request's params holds, or null for a method that takes nothing.</param>
    /// <exception cref="IOException">The exchange failed, or the host framed something that is not a response.</exception>
    public string Call(string method, int id = 1, string? arguments = null)
    {
        Send(method, id, arguments);
        return Receive();
    }

    /// <summary>Sends a request without waiting for its response, so two clients can have one in flight at once.</summary>
    public void Send(string method, int id, string? arguments = null)
    {
        var parameters = arguments is null ? string.Empty : $",\"params\":{arguments}";
        var content = Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{method}}"{{parameters}}}"""));
        var header = Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"{LengthHeader}{content.Length}\r\nToken: {_token}\r\n\r\n"));
        _stream.Write(header);
        _stream.Write(content);
        _stream.Flush();
    }

    /// <summary>Reads one framed response, as the text of its JSON.</summary>
    public string Receive()
    {
        var content = new byte[TheContentLength(TheHeader())];
        _stream.ReadExactly(content);
        return Encoding.UTF8.GetString(content);
    }

    public void Dispose() => _stream.Dispose();

    private string TheHeader()
    {
        var header = new StringBuilder();
        while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            if (header.Length == HeaderByteLimit)
            {
                throw new IOException(
                    $"The host's answer had no header in its first {HeaderByteLimit} bytes: '{header}'.");
            }

            header.Append((char)OneByte());
        }

        return header.ToString();
    }

    private static int TheContentLength(string header)
    {
        var line = header.Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(line => line.StartsWith(LengthHeader, StringComparison.Ordinal))
            ?? throw new IOException($"The host's answer carried no length: '{header.ReplaceLineEndings(" ")}'.");

        if (!int.TryParse(line[LengthHeader.Length..], CultureInfo.InvariantCulture, out var length)
            || length < 0
            || length > ContentByteLimit)
        {
            throw new IOException(
                $"The host's answer claimed a length of '{line[LengthHeader.Length..]}', "
                + $"which is not a length up to {ContentByteLimit} bytes.");
        }

        return length;
    }

    private byte OneByte()
    {
        var read = _stream.ReadByte();
        if (read < 0)
        {
            throw new EndOfStreamException("The served world closed the connection before it answered.");
        }

        return (byte)read;
    }

    // The two addresses a listener binds: a named pipe on Windows, loopback on Linux and macOS (T1). Every
    // way the connection can fail is answered as one IOException, because the caller tells a shell the same
    // thing however it failed: nothing is being served there now.
    private static Stream Connect(string endpoint, int millisecondsToWait)
    {
        try
        {
            return endpoint.StartsWith(PipeAddress, StringComparison.Ordinal)
                ? ThePipeAt(endpoint, millisecondsToWait)
                : TheLoopbackPortAt(endpoint);
        }
        catch (TimeoutException nobodyAnswered)
        {
            throw new IOException(
                $"Nothing answered at '{endpoint}' within {millisecondsToWait} ms.", nobodyAnswered);
        }
        catch (SocketException refused)
        {
            throw new IOException($"Nothing answered at '{endpoint}': {refused.Message}", refused);
        }
    }

    private static NamedPipeClientStream ThePipeAt(string endpoint, int millisecondsToWait)
    {
        // Asynchronous, or Windows serializes a write against a read on the same handle and both sides
        // of an in-flight request block (work/m2-control-api/progress.md, T2).
        var client = new NamedPipeClientStream(
            ".",
            endpoint[PipeAddress.Length..],
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        return ConnectPipe(client, millisecondsToWait);
    }

    internal static NamedPipeClientStream ConnectPipe(NamedPipeClientStream client, int millisecondsToWait)
    {
        try
        {
            client.Connect(millisecondsToWait);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    // Internal, as ControlListener.StartOnLoopback is: on Windows the client takes the pipe, so this is the
    // only way a test here reaches the path Linux and macOS take.
    internal static NetworkStream TheLoopbackPortAt(string endpoint)
    {
        ValidateEndpoint(endpoint);
        var port = LoopbackPort(endpoint);
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        return ConnectLoopback(socket, port);
    }

    internal static NetworkStream ConnectLoopback(Socket socket, int port)
    {
        try
        {
            socket.Connect(new IPEndPoint(IPAddress.Loopback, port));

            // Send at once, as the host's end does (ControlListener.AcceptAsync, which says why): a request goes
            // out as a header and then its content, and Nagle's algorithm would hold the content back until the
            // header is acknowledged, which on Linux is up to 40 ms later.
            socket.NoDelay = true;
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
