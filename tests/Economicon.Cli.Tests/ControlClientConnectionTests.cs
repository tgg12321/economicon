// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Net;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// How the client sets up the connection it then frames requests over. Nagle's algorithm holds a small write
/// back until the other side acknowledges the one before it, and Linux acknowledges a loopback segment as
/// much as 40 ms late, so a client that writes a header and then its content waits that acknowledgement out
/// on every request (work/m2-control-api/progress.md, T14). Both ends have to send at once: with only one of
/// them doing so the round trip still costs one late acknowledgement, 44 ms of the 88 ms.
/// </summary>
public class ControlClientConnectionTests
{
    [Test]
    [Category("Slow")]
    public void Connect_ARefusedLoopbackConnection_DisposesTheSocket()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        Assert.That(() => ControlClient.ConnectLoopback(socket, port), Throws.TypeOf<SocketException>());

        Assert.That(socket.SafeHandle.IsClosed, Is.True);
    }

    [Test]
    public void Connect_AnUnansweredPipe_DisposesThePipe()
    {
        using var pipe = new NamedPipeClientStream(".", "economicon-" + Guid.NewGuid().ToString("N"),
            PipeDirection.InOut, PipeOptions.Asynchronous);

        Assert.That(() => ControlClient.ConnectPipe(pipe, millisecondsToWait: 1), Throws.TypeOf<TimeoutException>());

        Assert.That(() => pipe.Connect(1), Throws.TypeOf<ObjectDisposedException>());
    }

    [TestCase(null, "endpoint")]
    [TestCase("", "endpoint")]
    [TestCase("tcp://127.0.0.1:garbage", "port")]
    [TestCase("tcp://127.0.0.1:0", "port")]
    [TestCase("tcp://127.0.0.1:65536", "port")]
    [TestCase("pipe://", "pipe name")]
    [TestCase("pipe://bad/name", "pipe name")]
    [TestCase("https://example.com:80", "endpoint")]
    public void ConnectTo_AMalformedEndpoint_RefusesAndNamesTheField(string? endpoint, string field)
    {
        Assert.That(() => ControlClient.ConnectTo(endpoint!, ConnectionFile.NewToken()),
            Throws.TypeOf<IOException>().With.Message.Contains(field));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("YWJj")]
    [TestCase("YWJj\r\n")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\n")]
    [TestCase("bad\r\nToken: injected")]
    public void ConnectTo_AMalformedToken_RefusesBeforeConnectingAndNamesTheField(string? token)
    {
        Assert.That(() => ControlClient.ConnectTo("pipe://unused", token!),
            Throws.TypeOf<IOException>().With.Message.Contains("token"));
    }

    [Test]
    public void ConnectTo_ALoopbackAddress_GivesAConnectionThatSendsWithoutWaitingToBeAcknowledged()
    {
        var listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var connection = ControlClient.TheLoopbackPortAt(
            string.Create(CultureInfo.InvariantCulture, $"tcp://127.0.0.1:{port}"));

        try
        {
            Assert.That(connection.Socket.NoDelay, Is.True);
        }
        finally
        {
            listener.Dispose();
        }
    }
}
