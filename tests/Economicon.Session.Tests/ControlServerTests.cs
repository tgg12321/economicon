// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The headless control server on its own: a folder, a run id and a table of methods, with no scenario, no
/// run and nothing of the command-line tool behind it. That is what lets a game host serve the same control
/// API (work/m4-control-screenshots/goal.md, outcomes 1 and 2).
/// </summary>
[TestFixture]
internal sealed class ControlServerTests
{
    private const string RunId = "20261222-000000-abc123";

    private string _folder = null!;
    private StringWriter _error = null!;

    [SetUp]
    public void MakeTheRunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-control-server-{Guid.NewGuid():N}");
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
    public void OpenTheServe_WritesWhereTheWorldIsReachedAndWithWhatToken()
    {
        using var server = NewServer(out _);
        var listening = server.OpenTheServe();

        var published = ConnectionFile.ReadFrom(_folder);

        Assert.That(published, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(published!.FormatVersion, Is.EqualTo(ConnectionFile.Format));
            Assert.That(published.RunId, Is.EqualTo(RunId));
            Assert.That(published.Endpoint, Is.EqualTo(server.Endpoint));
            Assert.That(published.Token, Has.Length.EqualTo(43));
        });

        server.EndTheServe(listening);
    }

    [Test]
    public void Serve_WithAClientCalling_RunsTheMethodItNamesAndAnswersWithWhatItWrote()
    {
        using var server = NewServer(out var asked);
        var host = ServingOn(server);
        var published = ConnectionFile.ReadFrom(_folder)!;

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            Assert.That(
                connection.Asks(published.Token, "play:counted"),
                Is.EqualTo("""{"jsonrpc":"2.0","id":1,"result":1}"""));
            Assert.That(
                connection.Asks(published.Token, "play:counted", id: 2),
                Is.EqualTo("""{"jsonrpc":"2.0","id":2,"result":2}"""));
            _ = connection.Asks(published.Token, "play:stop", id: 3);
        }

        Assert.That(host.Join(TimeSpan.FromSeconds(5)), Is.True, "the serve did not end");
        Assert.Multiple(() =>
        {
            Assert.That(asked(), Is.EqualTo(2));
            Assert.That(server.Failed, Is.Null);
            Assert.That(_error.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Serve_WhenAClientAsksItToStop_LeavesNoConnectionFileBehind()
    {
        using var server = NewServer(out _);
        var host = ServingOn(server);
        var published = ConnectionFile.ReadFrom(_folder)!;

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            _ = connection.Asks(published.Token, "play:stop");
        }

        Assert.That(host.Join(TimeSpan.FromSeconds(5)), Is.True, "the serve did not end");
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(_folder, ConnectionFile.Name)), Is.False);
            Assert.That(server.ClientCount, Is.Zero);
        });
    }

    // The server reaches the world through the method table alone, so the table a test gives it counts its
    // own calls and stops the serve, and no world is needed to prove either.
    private ControlServer NewServer(out Func<int> counted)
    {
        var calls = 0;
        counted = () => Volatile.Read(ref calls);
        ControlServer? server = null;
        (string Name, ControlMethod Method)[] methods =
        [
            ("play:counted", (in ControlRequest _, Utf8JsonWriter result) =>
                result.WriteNumberValue(Interlocked.Increment(ref calls))),
            ("play:stop", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                server!.Stop();
                result.WriteStringValue("stopped");
            }),
        ];

        server = new ControlServer(_folder, RunId, _error, methods);
        return server;
    }

    private Thread ServingOn(ControlServer server)
    {
        var host = new Thread(server.Serve) { IsBackground = true, Name = "control server test host" };
        host.Start();
        var published = Path.Combine(_folder, ConnectionFile.Name);
        Assert.That(
            SpinWait.SpinUntil(() => File.Exists(published), TimeSpan.FromSeconds(5)),
            Is.True,
            "the serve never published where it can be reached");
        return host;
    }
}
