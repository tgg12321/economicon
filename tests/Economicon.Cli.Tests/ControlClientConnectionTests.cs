// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Sockets;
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
