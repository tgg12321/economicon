// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Economicon.Net.Tests;

public class ControlListenerTests
{
    private static readonly byte[] Hello = [1, 2, 3, 4];

    // Long enough that a host which closed without draining has closed by the time the client reads, short
    // enough to stay a fast test: a drain takes microseconds when the client is reading.
    private static readonly TimeSpan WhileTheClientReadsNothing = TimeSpan.FromMilliseconds(100);

    // How long an accept waits for a client that has already connected: long enough for a busy PC to get
    // round to it, short enough that a listener the client never reaches fails rather than hangs.
    private static readonly TimeSpan WhileAListenerTakesAClient = TimeSpan.FromSeconds(5);

    private string _name = string.Empty;

    [SetUp]
    public void NameThisListenerAfterTheTest() =>
        _name = $"economicon-test-{Guid.NewGuid():N}";

    [Test]
    public void Start_BindsAnEndpointNoOtherMachineCanReach()
    {
        using var listener = ControlListener.Start(_name);

        Assert.That(listener.Endpoint, EndpointThisMachineAloneReaches(_name));
    }

    [Test]
    public async Task AcceptAsync_WhenAClientOnThisMachineConnects_GivesAStreamCarryingItsBytes()
    {
        using var listener = ControlListener.Start(_name);
        var accepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);

        await using var client = await ConnectTo(listener.Endpoint);
        await using var connection = await accepted;
        // A pipe is created with no buffer of its own, so a write waits for the read: start it, then read.
        var sent = client.WriteAsync(Hello, TestContext.CurrentContext.CancellationToken);
        var read = new byte[Hello.Length];
        await connection.ReadExactlyAsync(read, TestContext.CurrentContext.CancellationToken);
        await sent;

        Assert.That(read, Is.EqualTo(Hello));
    }

    [Test]
    public void Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly()
    {
        using var listener = ControlListener.Start(_name);

        Assert.Multiple(() =>
        {
            Assert.That(listener.LimitedToCurrentUser, Is.EqualTo(OperatingSystem.IsWindows()));
            Assert.That(
                listener.AccessRuleIdentities,
                Is.EqualTo(TheOnlyIdentityAPipeOfThisOperatingSystemAdmits()),
                WhoWindowsSaysThisProcessIs());
        });
    }

    [Test]
    public void StartOnLoopback_BindsALoopbackAddressAndReportsItIsNotLimitedToTheCurrentUser()
    {
        using var listener = ControlListener.StartOnLoopback();

        Assert.Multiple(() =>
        {
            Assert.That(listener.Endpoint, Does.StartWith("tcp://127.0.0.1:"));
            Assert.That(listener.LimitedToCurrentUser, Is.False);
            Assert.That(listener.AccessRuleIdentities, Is.Empty);
        });
    }

    [Test]
    public async Task StartOnLoopback_AcceptsAConnectionFromThisMachine()
    {
        using var listener = ControlListener.StartOnLoopback();
        var accepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);

        await using var client = await ConnectTo(listener.Endpoint);
        await using var connection = await accepted;
        // A pipe is created with no buffer of its own, so a write waits for the read: start it, then read.
        var sent = client.WriteAsync(Hello, TestContext.CurrentContext.CancellationToken);
        var read = new byte[Hello.Length];
        await connection.ReadExactlyAsync(read, TestContext.CurrentContext.CancellationToken);
        await sent;

        Assert.That(read, Is.EqualTo(Hello));
    }

    // A host that closes a connection with bytes the client has not read yet loses them: a named pipe
    // discards what is left in its buffer, and a socket closed with bytes the host never read is reset
    // rather than closed, which throws away what the client had not read. A refusal written as the host
    // lets a client go reaches nobody unless the connection is drained first (progress.md, T13).
    [Test]
    public Task Drain_OfAConnectionClosedBeforeTheClientRead_StillDeliversWhatTheHostWrote() =>
        AssertWhatTheHostWroteArrivesThoughItClosedFirst(ControlListener.Start(_name));

    [Test]
    public Task Drain_OfALoopbackConnectionClosedBeforeTheClientRead_StillDeliversWhatTheHostWrote() =>
        AssertWhatTheHostWroteArrivesThoughItClosedFirst(ControlListener.StartOnLoopback());

    // How every `econ call` ends: the client has its answer and is gone before the host drains. macOS alone
    // refused the drain there, and the host reported each answered client as lost.
    [Test]
    public async Task Drain_OfALoopbackClientThatHasAlreadyGone_ReportsNothing()
    {
        using var listener = ControlListener.StartOnLoopback();
        var accepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);
        await (await ConnectTo(listener.Endpoint)).DisposeAsync();
        await using var connection = await accepted;

        // Reading the end of the stream is what proves the client's close has arrived.
        var atTheEnd = await connection.ReadAsync(new byte[1], TestContext.CurrentContext.CancellationToken);

        Assert.Multiple(() =>
        {
            Assert.That(atTheEnd, Is.Zero);
            Assert.That(() => ControlListener.Drain(connection), Throws.Nothing);
        });
    }

    // The connection a killed client leaves: its socket may refuse everything a drain asks of it.
    [Test]
    public async Task Drain_OfALoopbackConnectionThatHasBroken_ReportsNothing()
    {
        using var listener = ControlListener.StartOnLoopback();
        var accepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);
        await using var client = (NetworkStream)await ConnectTo(listener.Endpoint);
        await using var connection = await accepted;

        // Closing at once, with nothing sent on its way, resets the connection: what a killed client does.
        client.Socket.LingerState = new LingerOption(enable: true, seconds: 0);
        client.Socket.Dispose();
        Assert.That(() => connection.ReadByte(), Throws.InstanceOf<IOException>(), "the reset has arrived");

        Assert.That(() => ControlListener.Drain(connection), Throws.Nothing);
    }

    // Nagle's algorithm holds a small write back until the other side acknowledges the one before it, and
    // Linux acknowledges a loopback segment as much as 40 ms late. A request written as a header and then
    // its content, answered the same way, waits a late acknowledgement in each direction: 88 ms a round trip
    // against 0.14 ms with Nagle off, measured on Linux in work/m2-control-api/progress.md (T14). A control
    // connection carries one short exchange at a time and never fills a segment, so it has nothing to gain
    // from holding a write back and sends at once.
    [Test]
    public async Task AcceptAsync_OfALoopbackConnection_GivesOneThatSendsWithoutWaitingToBeAcknowledged()
    {
        using var listener = ControlListener.StartOnLoopback();
        var accepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);

        await using var client = await ConnectTo(listener.Endpoint);
        await using var connection = await accepted;

        Assert.That(((NetworkStream)connection).Socket.NoDelay, Is.True);
    }

    [Test]
    public void Connect_BeforeAHostStartsAListener_Fails() =>
        Assert.That(async () => await ConnectTo($"pipe://{_name}", millisecondsToWait: 250), Throws.Exception);

    [Test]
    public async Task Start_AfterAListenerOfTheSameNameWasClosed_ServesAgainOnAnAddressOfItsOwn()
    {
        string first;
        using (var closed = ControlListener.Start(_name))
        {
            first = closed.Endpoint;
        }

        using var second = ControlListener.Start(_name);
        var accepted = second.AcceptAsync(TestContext.CurrentContext.CancellationToken);
        await using var client = await ConnectTo(second.Endpoint);
        await using var connection = await accepted;

        Assert.Multiple(() =>
        {
            Assert.That(connection, Is.Not.Null);
            Assert.That(second.Endpoint, EndpointThisMachineAloneReaches(_name));
            Assert.That(second.Endpoint, Is.Not.EqualTo(first));
        });
    }

    [Test]
    public async Task Start_TwiceUnderOneName_LetsAClientOfOneListenerReachThatListenerAndNoOther()
    {
        using var first = ControlListener.Start(_name);
        using var second = ControlListener.Start(_name);

        // The first listener is the one already waiting, so a name the two shared would hand it the client
        // that addressed the second: what the connection file of two hosts named alike would lead to. Each
        // accept is given up on rather than waited for forever, so a listener the client never reaches
        // fails this test instead of hanging it.
        using var noClientForTheFirst = new CancellationTokenSource();
        using var theSecondsClient = new CancellationTokenSource(WhileAListenerTakesAClient);
        var acceptedByFirst = first.AcceptAsync(noClientForTheFirst.Token);
        var acceptedBySecond = second.AcceptAsync(theSecondsClient.Token);

        await using var client = await ConnectTo(second.Endpoint);
        Assert.That(
            async () => await acceptedBySecond,
            Throws.Nothing,
            "the listener the client addressed never took it");
        await using var connection = await acceptedBySecond;
        await noClientForTheFirst.CancelAsync();

        Assert.Multiple(() =>
        {
            Assert.That(second.Endpoint, Is.Not.EqualTo(first.Endpoint));
            Assert.That(connection, Is.Not.Null);
            Assert.That(
                async () => await acceptedByFirst,
                Throws.InstanceOf<OperationCanceledException>(),
                "the client reached the listener it did not address");
        });
    }

    [Test]
    public async Task AcceptAsync_WithTwoClientsConnectedAtOnce_GivesEachItsOwnStream()
    {
        using var listener = ControlListener.Start(_name);

        var firstAccepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);
        await using var firstClient = await ConnectTo(listener.Endpoint);
        await using var first = await firstAccepted;

        var secondAccepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);
        await using var secondClient = await ConnectTo(listener.Endpoint);
        await using var second = await secondAccepted;

        Assert.That(first, Is.Not.SameAs(second));
    }

    [Test]
    public void Start_WithNoName_Throws() =>
        Assert.That(() => ControlListener.Start(" "), Throws.InstanceOf<ArgumentException>());

    // Windows keeps a security descriptor on a named pipe and .NET's CurrentUserOnly fills it with one rule
    // granting full control to this process token's owner, which is the account on a standard login and
    // BUILTIN\Administrators on an elevated one; that owner is also the identity a CurrentUserOnly client
    // demands of the pipe before it will speak to it, so it is what the rules must name and nothing else.
    // Linux and macOS keep no rules a pipe could carry, and the listener binds loopback there instead
    // (work/m2-control-api/progress.md, T1 and T15).
    private static string[] TheOnlyIdentityAPipeOfThisOperatingSystemAdmits()
    {
        if (OperatingSystem.IsWindows())
        {
            return [WindowsIdentity.GetCurrent().Owner!.Value];
        }

        return [];
    }

    // A failure here is about who Windows thinks this process is, which differs between a standard account,
    // an elevated one and a build runner, so the failure says it rather than leaving the next reader to
    // guess from a bare pair of identifiers.
    private static string WhoWindowsSaysThisProcessIs()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "This operating system keeps no access rules on a pipe.";
        }

        var identity = WindowsIdentity.GetCurrent();
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Windows runs this process as {identity.Name} ({identity.User}), owning what it creates as {identity.Owner}.");
    }

    // A pipe is named after what the host asked for and then after the listener itself, and a loopback
    // listener is given a fresh port each time it binds: either way the address is one listener's own.
    private static StartsWithConstraint EndpointThisMachineAloneReaches(string namedAfter) =>
        OperatingSystem.IsWindows()
            ? Does.StartWith($"pipe://{namedAfter}-")
            : Does.StartWith("tcp://127.0.0.1:");

    // The host writes its last word and closes while the client is reading nothing, and the client comes to
    // read only once the close is long past. A client that waited for the close instead would wait for a
    // drain that is waiting for it.
    private static async Task AssertWhatTheHostWroteArrivesThoughItClosedFirst(ControlListener listener)
    {
        using (listener)
        {
            var accepted = listener.AcceptAsync(TestContext.CurrentContext.CancellationToken);
            var read = new byte[Hello.Length];
            Task closing;
            await using (var client = await ConnectTo(listener.Endpoint))
            {
                var connection = await accepted;

                // Bytes the host never reads, which is what a refusal of a request leaves behind: the rest
                // of what the client sent is still on its way in as the host gives up on it.
                await client.WriteAsync(Hello, TestContext.CurrentContext.CancellationToken);
                await connection.WriteAsync(Hello, TestContext.CurrentContext.CancellationToken);
                closing = Task.Run(
                    () =>
                    {
                        ControlListener.Drain(connection);
                        connection.Dispose();
                    },
                    TestContext.CurrentContext.CancellationToken);

                await Task.Delay(WhileTheClientReadsNothing, TestContext.CurrentContext.CancellationToken);
                await client.ReadExactlyAsync(read, TestContext.CurrentContext.CancellationToken);
            }

            // The client has let go here, which is what a drain reading out a loopback connection waits for.
            await closing;

            Assert.That(read, Is.EqualTo(Hello));
        }
    }

    // The client side the tests need; econ call builds the real one (T4).
    private static async Task<Stream> ConnectTo(string endpoint, int millisecondsToWait = 2_000)
    {
        if (endpoint.StartsWith("pipe://", StringComparison.Ordinal))
        {
            var client = new NamedPipeClientStream(
                ".",
                endpoint["pipe://".Length..],
                PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(millisecondsToWait, TestContext.CurrentContext.CancellationToken);
            return client;
        }

        var port = int.Parse(endpoint[(endpoint.LastIndexOf(':') + 1)..], CultureInfo.InvariantCulture);
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(
            new IPEndPoint(IPAddress.Loopback, port),
            TestContext.CurrentContext.CancellationToken);
        return new NetworkStream(socket, ownsSocket: true);
    }
}
