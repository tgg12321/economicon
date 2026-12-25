// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a client that is slow to read still gets of its last answer when the serve ends under it. A client
/// is slow because its machine is: a PC running short of memory held one still for longer than the serve
/// waited, and its answer ended in the middle.
/// </summary>
[NonParallelizable]
internal sealed class ControlServerLastAnswerTests
{
    // Longer than a pipe holds, so the serve is still writing the answer, which names the method back, until
    // the client has read all of it but the last few thousand bytes.
    private static readonly string AnUnknownMethod = new('m', 32 * 1024);

    // Less than a pipe holds, so with this much left the serve has written the whole answer.
    private const int LeftInThePipe = 1024;

    private string _folder = null!;
    private StringWriter _error = null!;

    [SetUp]
    public void MakeTheRunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-last-answer-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(_folder);
        _error = new StringWriter();
    }

    [TearDown]
    public void RemoveTheRunFolder()
    {
        _error.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public void EndTheServe_WithTheEndOfAnAnswerUnread_LeavesItForTheClientToRead()
    {
        using var server = new ControlServer(_folder, "20261224-000000-abc123", _error, [], 1);
        server.OpenTheServe();
        using var client = AskingForAnUnknownMethod();
        var answer = new byte[client.TheLengthOfItsAnswer()];
        client.Connection.ReadExactly(answer, 0, answer.Length - LeftInThePipe);

        server.EndTheServe();
        client.Connection.ReadExactly(answer, answer.Length - LeftInThePipe, LeftInThePipe);

        Assert.That(Encoding.UTF8.GetString(answer), Does.Contain(AnUnknownMethod).And.EndsWith("}}"));
    }

    [Test]
    [Category("Slow")]
    public void EndTheServe_WithAClientThatReadsNothingForSeconds_StillGivesItItsAnswerWhole()
    {
        using var server = new ControlServer(_folder, "20261224-000000-abc123", _error, [], 1);
        server.OpenTheServe();
        using var client = AskingForAnUnknownMethod();
        var answer = new byte[client.TheLengthOfItsAnswer()];

        var ending = new Thread(server.EndTheServe) { IsBackground = true, Name = "ending the serve" };
        ending.Start();
        _ = ending.Join(TimeSpan.FromSeconds(4));
        client.Connection.ReadExactly(answer);

        Assert.That(Encoding.UTF8.GetString(answer), Does.Contain(AnUnknownMethod).And.EndsWith("}}"));
        Assert.That(ending.Join(TimeSpan.FromSeconds(30)), Is.True, "the serve ended once the answer was read");
    }

    private AskingClient AskingForAnUnknownMethod()
    {
        var published = ConnectionFile.ReadFrom(_folder)!;
        var connection = ControlClients.ConnectTo(published.Endpoint);
        var call = $$"""{"jsonrpc":"2.0","id":1,"method":"{{AnUnknownMethod}}"}""";
        connection.Write(Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"Content-Length: {call.Length}\r\nToken: {published.Token}\r\n\r\n{call}")));
        return new AskingClient(connection);
    }

    private sealed class AskingClient(Stream connection) : IDisposable
    {
        public Stream Connection => connection;

        // Reads the header of the answer and no more, so what is left on the connection is the answer itself.
        public int TheLengthOfItsAnswer()
        {
            var header = new StringBuilder();
            while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                var next = connection.ReadByte();
                Assert.That(next, Is.Not.EqualTo(-1), $"the connection closed after '{header}'");
                _ = header.Append((char)next);
            }

            return int.Parse(header.ToString().Split(':', '\r')[1], CultureInfo.InvariantCulture);
        }

        public void Dispose() => connection.Dispose();
    }
}
