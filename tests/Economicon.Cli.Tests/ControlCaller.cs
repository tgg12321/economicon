// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Economicon.Cli.Tests;

/// <summary>
/// The client side these tests need: it reads a served world's connection file, connects to the address it
/// names, and sends requests carrying its token. <c>econ call</c> builds the real one (T4).
/// </summary>
internal sealed class ControlCaller : IDisposable
{
    private const string PipeAddress = "pipe://";

    // Long enough to outlast the publishing of a file, short enough to stay a fast test.
    private static readonly TimeSpan WhileAServeHoldsIt = TimeSpan.FromSeconds(5);

    private readonly Stream _stream;
    private readonly string _token;

    private ControlCaller(Stream stream, string token)
    {
        _stream = stream;
        _token = token;
    }

    /// <summary>Connects to the world served out of this run folder.</summary>
    public static ControlCaller ConnectTo(string runFolder)
    {
        using var file = JsonDocument.Parse(ConnectionFileIn(runFolder));
        return ConnectTo(
            file.RootElement.GetProperty("endpoint").GetString()!,
            file.RootElement.GetProperty("token").GetString()!);
    }

    /// <summary>
    /// The text of the connection file in this run folder, waiting out the moment in which a serve that is
    /// putting it there or taking it away holds it.
    /// </summary>
    public static string ConnectionFileIn(string runFolder)
    {
        var path = Path.Combine(runFolder, ConnectionFile.Name);
        string? text = null;
        if (!SpinWait.SpinUntil(() => (text = TheFileIfItOpens(path)) is not null, WhileAServeHoldsIt))
        {
            throw new TimeoutException($"'{path}' stayed unreadable: no world is being served out of it.");
        }

        return text!;
    }

    /// <summary>Connects to an address a connection file named, which may be one no host serves any more.</summary>
    public static ControlCaller ConnectTo(string endpoint, string token, int millisecondsToWait = 5_000) =>
        new(Connect(endpoint, millisecondsToWait), token);

    /// <summary>The address the connection file in this run folder names.</summary>
    public static string AddressOf(string runFolder)
    {
        using var file = JsonDocument.Parse(ConnectionFileIn(runFolder));
        return file.RootElement.GetProperty("endpoint").GetString()!;
    }

    /// <summary>Sends this request and reads the response to it.</summary>
    public string Call(string method, int id = 1)
    {
        Send(method, id);
        return Receive();
    }

    /// <summary>Sends a request without waiting for its response, so two clients can have one in flight at once.</summary>
    public void Send(string method, int id)
    {
        var content = Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{method}}"}"""));
        var header = Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"Content-Length: {content.Length}\r\nToken: {_token}\r\n\r\n"));
        _stream.Write(header);
        _stream.Write(content);
        _stream.Flush();
    }

    /// <summary>Reads one framed response, as the text of its JSON.</summary>
    public string Receive()
    {
        var header = new StringBuilder();
        while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            header.Append((char)OneByte());
        }

        var length = header.ToString()
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .Single(line => line.StartsWith("Content-Length: ", StringComparison.Ordinal))["Content-Length: ".Length..];
        var content = new byte[int.Parse(length, CultureInfo.InvariantCulture)];
        _stream.ReadExactly(content);
        return Encoding.UTF8.GetString(content);
    }

    public void Dispose() => _stream.Dispose();

    private byte OneByte()
    {
        var read = _stream.ReadByte();
        if (read < 0)
        {
            throw new EndOfStreamException("The served world closed the connection before it answered.");
        }

        return (byte)read;
    }

    // The two addresses a listener binds: a named pipe on Windows, loopback on Linux and macOS (T1).
    private static Stream Connect(string endpoint, int millisecondsToWait)
    {
        if (endpoint.StartsWith(PipeAddress, StringComparison.Ordinal))
        {
            // Asynchronous, or Windows serializes a write against a read on the same handle and both sides
            // of an in-flight request block (work/m2-control-api/progress.md, T2).
            var client = new NamedPipeClientStream(
                ".",
                endpoint[PipeAddress.Length..],
                PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            client.Connect(millisecondsToWait);
            return client;
        }

        var port = int.Parse(endpoint[(endpoint.LastIndexOf(':') + 1)..], CultureInfo.InvariantCulture);
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Connect(new IPEndPoint(IPAddress.Loopback, port));
        return new NetworkStream(socket, ownsSocket: true);
    }

    // Windows publishes a file by renaming it into place and withdraws it by unlinking it, and for the
    // moment either takes, the name is there and opening it says the file is in use by another process
    // (measured: 2,267 of 20,000 reads of a file renamed into place and deleted again, progress.md T3).
    // A client waits that moment out; so does one that arrives before the serve has written the file at all.
    private static string? TheFileIfItOpens(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
