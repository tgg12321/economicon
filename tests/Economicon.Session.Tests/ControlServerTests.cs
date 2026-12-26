// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The headless control server on its own: a folder, a run id and a table of methods, with no scenario, no
/// run and nothing of the command-line tool behind it. That is what lets a game host serve the same control
/// API (work/m4-control-screenshots/goal.md, outcomes 1 and 2).
/// </summary>
[TestFixture]
// The allocation test below measures exactly, which the runtime cannot do while other fixtures run beside it.
[NonParallelizable]
internal sealed class ControlServerTests
{
    private const string RunId = "20261222-000000-abc123";

    // The name two run folders of different parents share. A game host is given its run folder on its
    // command line, so this is what two hosts serving out of a folder named the same have: the run id is the
    // folder's own name (questions.md, A2), and it says which run it is, not which address it answers on.
    private const string SharedLeafName = "20261224-000000-aaa111";

    // Enough asks that a client landing on the wrong run of two would have done so: a pipe shared by two
    // listeners hands a connection to whichever instance is waiting, so one ask in two finds the wrong world.
    private const int AsksThatWouldFindTheWrongRun = 20;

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
        server.OpenTheServe();

        var published = ConnectionFile.ReadFrom(_folder);

        Assert.That(published, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(published!.FormatVersion, Is.EqualTo(ConnectionFile.Format));
            Assert.That(published.RunId, Is.EqualTo(RunId));
            Assert.That(published.Endpoint, Is.EqualTo(server.Endpoint));
            Assert.That(published.Token, Has.Length.EqualTo(43));
        });

        server.EndTheServe();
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

        Assert.That(host.Join(TimeSpan.FromSeconds(60)), Is.True, "the serve did not end");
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

        Assert.That(host.Join(TimeSpan.FromSeconds(60)), Is.True, "the serve did not end");
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(_folder, ConnectionFile.Name)), Is.False);
            Assert.That(server.ClientCount, Is.Zero);
        });
    }

    [Test]
    public void RunWhatArrived_RunsTheRequestsThatArrivedOnTheThreadThatCallsIt()
    {
        using var server = NewServer(out _);
        server.OpenTheServe();
        var published = ConnectionFile.ReadFrom(_folder)!;

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            var answer = AskedInTheBackground(connection, published.Token, "play:ran-on");
            Assert.That(
                SpinWait.SpinUntil(() => server.RequestsWaiting == 1, TimeSpan.FromSeconds(60)),
                Is.True,
                "the request never reached the handover");

            server.RunWhatArrived();

            Assert.That(answer.Join(TimeSpan.FromSeconds(60)), Is.True, "the request was never answered");
            Assert.That(
                answer.Answer,
                Is.EqualTo(
                    $$"""{"jsonrpc":"2.0","id":1,"result":{{Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture)}}}"""));
        }

        server.EndTheServe();
    }

    [Test]
    public void RunWhatArrived_WithNothingWaiting_AllocatesNothing()
    {
        using var server = NewServer(out _);

        Assert.That(Allocation.Measure(10, 64, _ => server.RunWhatArrived()), Is.Zero);
    }

    [Test]
    public void RunWhatArrived_WhenAsManyRequestsWaitAsItTakes_RefusesTheNextAndStillRunsTheOnesWaiting()
    {
        using var server = NewServer(out var asked, requestCapacity: 1);
        server.OpenTheServe();
        var published = ConnectionFile.ReadFrom(_folder)!;

        using var connection = ControlClients.ConnectTo(published.Endpoint);
        var answer = AskedInTheBackground(connection, published.Token, "play:counted");
        Assert.That(
            SpinWait.SpinUntil(() => server.RequestsWaiting == 1, TimeSpan.FromSeconds(60)),
            Is.True,
            "the request never reached the handover");

        string refused;
        using (var tooMany = ControlClients.ConnectTo(published.Endpoint))
        {
            refused = tooMany.Asks(published.Token, "play:counted", id: 7);
        }

        server.RunWhatArrived();

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("as many requests as it takes at once (1)"));
            Assert.That(answer.Join(TimeSpan.FromSeconds(60)), Is.True, "the request waiting was never answered");
            Assert.That(answer.Answer, Is.EqualTo("""{"jsonrpc":"2.0","id":1,"result":1}"""));
            Assert.That(asked(), Is.EqualTo(1), "the refused request was run anyway");
        });

        server.EndTheServe();
    }

    [Test]
    public void EndTheServe_WithARequestStillWaiting_TellsTheClientTheWorldHasStopped()
    {
        using var server = NewServer(out var asked);
        server.OpenTheServe();
        var published = ConnectionFile.ReadFrom(_folder)!;

        using var connection = ControlClients.ConnectTo(published.Endpoint);
        var answer = AskedInTheBackground(connection, published.Token, "play:counted");
        Assert.That(
            SpinWait.SpinUntil(() => server.RequestsWaiting == 1, TimeSpan.FromSeconds(60)),
            Is.True,
            "the request never reached the handover");

        server.EndTheServe();

        Assert.Multiple(() =>
        {
            Assert.That(answer.Join(TimeSpan.FromSeconds(60)), Is.True, "the client was left waiting");
            Assert.That(answer.Answer, Does.Contain("this world has stopped and takes no more requests"));
            Assert.That(asked(), Is.Zero, "a request handed over after the stop was run anyway");
        });
    }

    [Test]
    public void Serve_WhenAClientCarriesAnotherRunsToken_RunsNothingItAsksFor()
    {
        using var server = NewServer(out var asked);
        var host = ServingOn(server);
        var published = ConnectionFile.ReadFrom(_folder)!;

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            Assert.That(
                connection.Asks(ConnectionFile.NewToken(), "play:counted"),
                Does.Contain("the request carried no token, or not this run"));
        }

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            _ = connection.Asks(published.Token, "play:stop");
        }

        Assert.That(host.Join(TimeSpan.FromSeconds(60)), Is.True, "the serve did not end");
        Assert.That(asked(), Is.Zero, "a request without this run's token was run");
    }

    [Test]
    public void OpenTheServe_ForTwoWorldsInOneProcess_GivesEachItsOwnAddressAndToken()
    {
        var otherFolder = Path.Combine(_folder, "other-run");
        _ = Directory.CreateDirectory(otherFolder);
        using var server = NewServer(out _);
        using var other = new ControlServer(
            otherFolder,
            "20261222-000000-def456",
            _error,
            [("play:counted", (in ControlRequest _, Utf8JsonWriter result) => result.WriteNumberValue(0))],
            ControlServer.DefaultRequestCapacity);
        server.OpenTheServe();
        other.OpenTheServe();

        var published = ConnectionFile.ReadFrom(_folder)!;
        var otherPublished = ConnectionFile.ReadFrom(otherFolder)!;

        using (var connection = ControlClients.ConnectTo(otherPublished.Endpoint))
        {
            Assert.Multiple(() =>
            {
                Assert.That(otherPublished.Endpoint, Is.Not.EqualTo(published.Endpoint));
                Assert.That(otherPublished.Token, Is.Not.EqualTo(published.Token));
                Assert.That(
                    connection.Asks(published.Token, "play:counted"),
                    Does.Contain("the request carried no token, or not this run"));
            });
        }

        other.EndTheServe();
        server.EndTheServe();
    }

    [Test]
    public void Serve_ForTwoRunsWhoseFoldersShareALeafName_AnswersTheRunWhoseConnectionFileTheClientRead()
    {
        var first = Path.Combine(_folder, "a", SharedLeafName);
        var second = Path.Combine(_folder, "b", SharedLeafName);
        using var firstServer = NewServerSaying(first, "first");
        using var secondServer = NewServerSaying(second, "second");
        var firstHost = ServingOutOf(firstServer, first);
        var secondHost = ServingOutOf(secondServer, second);
        var firstPublished = ConnectionFile.ReadFrom(first)!;
        var secondPublished = ConnectionFile.ReadFrom(second)!;

        var answers = WhatRepeatedAsksAnswer(firstPublished);

        Assert.Multiple(() =>
        {
            Assert.That(firstPublished.Endpoint, Is.Not.EqualTo(secondPublished.Endpoint));
            Assert.That(firstPublished.RunId, Is.EqualTo(secondPublished.RunId), "the run id is the folder's own name");
            Assert.That(answers, Is.All.Contain("\"result\":\"first\""));
        });

        firstServer.EndTheServe();
        secondServer.EndTheServe();
        Assert.Multiple(() =>
        {
            Assert.That(firstHost.Join(TimeSpan.FromSeconds(60)), Is.True, "the first serve did not end");
            Assert.That(secondHost.Join(TimeSpan.FromSeconds(60)), Is.True, "the second serve did not end");
        });
    }

    [Test]
    public void Serve_WhenItHasEnded_LeftTheTokenInNothingButTheConnectionFile()
    {
        using var server = NewServer(out _);
        var host = ServingOn(server);
        var published = ConnectionFile.ReadFrom(_folder)!;

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            _ = connection.Asks(ConnectionFile.NewToken(), "play:counted");
        }

        using (var connection = ControlClients.ConnectTo(published.Endpoint))
        {
            _ = connection.Asks(published.Token, "play:stop");
        }

        Assert.That(host.Join(TimeSpan.FromSeconds(60)), Is.True, "the serve did not end");
        Assert.Multiple(() =>
        {
            Assert.That(_error.ToString(), Does.Not.Contain(published.Token));
            Assert.That(
                Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories),
                Is.Empty,
                "the run folder kept a file the token could be read out of");
        });
    }

    // The server reaches the world through the method table alone, so the table a test gives it counts its
    // own calls and stops the serve, and no world is needed to prove either.
    private ControlServer NewServer(out Func<int> counted, int requestCapacity = ControlServer.DefaultRequestCapacity)
    {
        var calls = 0;
        counted = () => Volatile.Read(ref calls);
        ControlServer? server = null;
        (string Name, ControlMethod Method)[] methods =
        [
            ("play:counted", (in ControlRequest _, Utf8JsonWriter result) =>
                result.WriteNumberValue(Interlocked.Increment(ref calls))),
            ("play:ran-on", (in ControlRequest _, Utf8JsonWriter result) =>
                result.WriteNumberValue(Environment.CurrentManagedThreadId)),
            ("play:stop", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                server!.Stop();
                result.WriteStringValue("stopped");
            }),
        ];

        server = new ControlServer(_folder, RunId, _error, methods, requestCapacity);
        return server;
    }

    // A request the host thread has not run yet: the client's own thread is waiting in the handover, which
    // is where a test looks at what the handover does when it is full or when the world stops.
    private static BackgroundAsk AskedInTheBackground(Stream connection, string token, string method) =>
        new(connection, token, method);

    private Thread ServingOn(ControlServer server) => ServingOutOf(server, _folder);

    private static Thread ServingOutOf(ControlServer server, string runFolder)
    {
        var host = new Thread(server.Serve) { IsBackground = true, Name = "control server test host" };
        host.Start();
        var published = Path.Combine(runFolder, ConnectionFile.Name);
        Assert.That(
            SpinWait.SpinUntil(() => File.Exists(published), TimeSpan.FromSeconds(60)),
            Is.True,
            "the serve never published where it can be reached");
        return host;
    }

    // A server of this run and no other: the one method it answers says which run it is, so an answer names
    // the world the client reached.
    private ControlServer NewServerSaying(string runFolder, string whichRun)
    {
        _ = Directory.CreateDirectory(runFolder);
        return new ControlServer(
            runFolder,
            SharedLeafName,
            _error,
            [("play:which-run", (in ControlRequest _, Utf8JsonWriter result) => result.WriteStringValue(whichRun))],
            ControlServer.DefaultRequestCapacity);
    }

    private static List<string> WhatRepeatedAsksAnswer(ConnectionFile published)
    {
        var answers = new List<string>(AsksThatWouldFindTheWrongRun);
        for (var ask = 0; ask < AsksThatWouldFindTheWrongRun; ask++)
        {
            using var connection = ControlClients.ConnectTo(published.Endpoint);
            answers.Add(connection.Asks(published.Token, "play:which-run"));
        }

        return answers;
    }

    private sealed class BackgroundAsk
    {
        private readonly Thread _thread;

        public BackgroundAsk(Stream connection, string token, string method)
        {
            _thread = new Thread(() => Answer = connection.Asks(token, method))
            {
                IsBackground = true,
                Name = "control server test client",
            };
            _thread.Start();
        }

        public string? Answer { get; private set; }

        public bool Join(TimeSpan patience) => _thread.Join(patience);
    }
}
