// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Economicon.Session.Tests;

/// <summary>
/// A control client of the smallest kind: it reaches the address a <see cref="ControlServer"/> published and
/// exchanges whole requests with it, so a test here drives a real server over a real connection. <c>econ
/// call</c> is the client the engine ships, and it lives in the command-line tool, which is above this test
/// project; this is the connecting and framing of a client and nothing else.
/// </summary>
internal static class ControlClients
{
    private const string PipeAddress = "pipe://";
    private const string LoopbackAddress = "tcp://127.0.0.1:";
    private const string LengthHeader = "Content-Length: ";
    private const int ConnectPatienceMilliseconds = 2_000;

    /// <summary>Connects to the address a served world publishes, as the connection file says it.</summary>
    public static Stream ConnectTo(string endpoint)
    {
        if (endpoint.StartsWith(PipeAddress, StringComparison.Ordinal))
        {
            // Asynchronous for the same reason econ call is: Windows otherwise serializes a write against a
            // read on one pipe handle, and both sides of a request in flight block.
            var pipe = new NamedPipeClientStream(
                ".",
                endpoint[PipeAddress.Length..],
                PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            pipe.Connect(ConnectPatienceMilliseconds);
            return pipe;
        }

        var port = int.Parse(endpoint.AsSpan(LoopbackAddress.Length), NumberStyles.None, CultureInfo.InvariantCulture);
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Connect(IPAddress.Loopback, port);
        return new NetworkStream(socket, ownsSocket: true);
    }

    /// <summary>
    /// Sends this method call under this run's token and reads the one response to it, as JSON text.
    /// <paramref name="arguments"/> is the JSON object of the call's own arguments, or null for a call that
    /// takes none.
    /// </summary>
    public static string Asks(
        this Stream connection, string token, string method, string? arguments = null, int id = 1)
    {
        var call = arguments is null
            ? FormattableString.Invariant($$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{method}}"}""")
            : FormattableString.Invariant(
                $$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{method}}","params":{{arguments}}}""");
        connection.Write(Framed(call, token));
        connection.Flush();
        return TheResponseOn(connection);
    }

    // The framing a client puts on the wire, written here rather than taken from the request helper beside
    // it: this file is linked into the test projects of the programs that serve a game host, and nothing
    // those reach may be internal to the serve itself.
    private static byte[] Framed(string json, string token) =>
        Encoding.UTF8.GetBytes(
            FormattableString.Invariant(
                $"Content-Length: {Encoding.UTF8.GetByteCount(json)}\r\nToken: {token}\r\n\r\n{json}"));

    private static string TheResponseOn(Stream connection)
    {
        var headers = new StringBuilder();
        var one = new byte[1];
        while (!headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            if (connection.Read(one, 0, 1) != 1)
            {
                throw new IOException($"The host closed the connection after '{headers}'.");
            }

            _ = headers.Append((char)one[0]);
        }

        var header = headers.ToString();
        var length = int.Parse(
            header.AsSpan(LengthHeader.Length, header.IndexOf('\r', StringComparison.Ordinal) - LengthHeader.Length),
            NumberStyles.None,
            CultureInfo.InvariantCulture);
        var content = new byte[length];
        connection.ReadExactly(content);
        return Encoding.UTF8.GetString(content);
    }
}
