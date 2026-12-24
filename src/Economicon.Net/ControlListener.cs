// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace Economicon.Net;

/// <summary>
/// The address the control API answers on, for this machine alone (design section 9): a named pipe whose
/// access rules name the current user and nobody else where the operating system keeps access rules on a
/// pipe, and a loopback socket on a port the operating system picks where it does not. Nothing listens until
/// a host calls <see cref="Start"/>, and disposing the listener gives the address back.
/// </summary>
/// <remarks>
/// Windows keeps a security descriptor on a named pipe, and .NET's <see cref="PipeOptions.CurrentUserOnly"/>
/// builds one whose sole access rule grants full control to the identity this process owns what it creates
/// as, and makes that identity the pipe's owner; <see cref="AccessRuleIdentities"/> reads the rule back. A
/// client asking for the same option refuses to speak to a pipe owned by anyone else, so the two sides agree
/// on one identity: the account on a standard login, and BUILTIN\Administrators where the login is elevated
/// and so already reaches everything on the machine. On Linux and macOS a named pipe is a Unix-domain socket
/// whose file mode comes from the process umask through .NET 10, so the pipe's own rules cannot be narrowed
/// to one user there; the listener binds loopback instead and says so through
/// <see cref="LimitedToCurrentUser"/>, where the per-run token is what refuses another user on the machine.
/// The sources are in work/m2-control-api/progress.md (T1).
/// </remarks>
public sealed class ControlListener : IDisposable
{
    private const string PipeScheme = "pipe://";

    // What makes a pipe name this listener's own: 48 bits, written as 8 base64url characters, so that no two
    // listeners on one machine ever ask for the same name.
    private const int AddressBytes = 6;

    // Room for a handful of requests or answers of the size a method's arguments and results take, so the
    // usual exchange never waits on the other side's reads. See NewPipeInstance.
    private const int BufferBytes = 4096;

    // How long a drain reads what a client is still sending before it gives up and lets the client go: long
    // enough for what is already in flight on a loopback connection, short enough that a client which holds
    // its connection open and reads nothing does not keep the host's thread for that client waiting.
    private const int WhileAClientIsStillSendingMs = 250;

    // One pipe instance is open at a time so the name exists from Start, with no cap on how many clients a
    // host serves over its life; a client that arrives in the moment between one connection and the next
    // instance is told the pipe is busy and retries, which is what NamedPipeClientStream.ConnectAsync does.
    private readonly string? _pipeName;
    private readonly TcpListener? _socket;
    private NamedPipeServerStream? _waitingPipe;
    private bool _closed;

    private ControlListener(string pipeName, NamedPipeServerStream waitingPipe, IReadOnlyList<string> identities)
    {
        _pipeName = pipeName;
        _waitingPipe = waitingPipe;
        Endpoint = PipeScheme + pipeName;
        LimitedToCurrentUser = true;
        AccessRuleIdentities = identities;
    }

    private ControlListener(TcpListener socket)
    {
        _socket = socket;
        var bound = (IPEndPoint)socket.LocalEndpoint;
        Endpoint = string.Create(CultureInfo.InvariantCulture, $"tcp://{bound.Address}:{bound.Port}");
        LimitedToCurrentUser = false;
        AccessRuleIdentities = [];
    }

    /// <summary>Where a client on this machine reaches the listener: <c>pipe://name</c> or <c>tcp://127.0.0.1:port</c>.</summary>
    public string Endpoint { get; }

    /// <summary>
    /// Whether the endpoint's own access rules admit the current user and nobody else. False where the
    /// operating system keeps no such rules on a pipe: the listener is then loopback only, every user on the
    /// machine can reach the address, and the per-run token is what refuses them.
    /// </summary>
    public bool LimitedToCurrentUser { get; }

    /// <summary>
    /// The security identifiers the endpoint's access rules name, for a host to report and a test to read
    /// back; empty when <see cref="LimitedToCurrentUser"/> is false.
    /// </summary>
    public IReadOnlyList<string> AccessRuleIdentities { get; }

    /// <summary>
    /// Starts listening on an address of its own named after <paramref name="name"/>, as a named pipe where
    /// the operating system limits one to the current user and as a loopback socket where it does not. The
    /// address is this listener's and no other's, whatever name it is given: two listeners of one pipe name
    /// would share that name rather than collide, and Windows hands a connecting client whichever instance
    /// of a shared name is waiting, so clients of two hosts named alike would reach each other's host
    /// (work/m4-control-screenshots/progress.md, T11). A client is told the address, in the control API's
    /// case by the connection file, and never builds it from the name.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or only whitespace.</exception>
    public static ControlListener Start(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return OperatingSystem.IsWindows() ? StartOnPipe(name + "-" + ThisListenersOwn()) : StartOnLoopback();
    }

    /// <summary>
    /// Sends what the host wrote to <paramref name="connection"/> on its way before the host closes it, so a
    /// client reads the last answer or refusal rather than a connection that broke: a named pipe waits for
    /// the client to read what is still in its buffer, and a socket closes its sending half and reads out
    /// what the client is still sending, because a socket closed with bytes left unread is reset and a reset
    /// throws away whatever the client had not read (work/m2-control-api/progress.md, T13). A client that
    /// neither reads nor lets go is waited for no longer than <see cref="WhileAClientIsStillSendingMs"/> milliseconds.
    /// </summary>
    public static void Drain(Stream connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        try
        {
            connection.Flush();
            switch (connection)
            {
                // A pipe is this listener's Windows side; where the operating system keeps no access rules
                // on one, the listener binds loopback and the socket case is the only one reached.
                case NamedPipeServerStream pipe when OperatingSystem.IsWindows():
                    pipe.WaitForPipeDrain();
                    break;
                case NetworkStream socket:
                    ReadOutWhatIsStillComing(socket);
                    break;
                default:
                    break;
            }
        }
        catch (IOException)
        {
            // A client that has had its answer and closed needs nothing drained, and a connection that broke
            // cannot be drained at all. Either way the host closes it next, which is what it was going to do.
        }
        catch (SocketException)
        {
            // The same, said by the socket itself: a broken one refuses to be shut down or set up.
        }
        catch (ObjectDisposedException)
        {
            // The same, where the serve closed the connection itself to let a client go as it ends.
        }
    }

    /// <summary>Starts listening on a loopback address, whatever the operating system does with pipes.</summary>
    internal static ControlListener StartOnLoopback()
    {
        var socket = new TcpListener(IPAddress.Loopback, port: 0);
        socket.Start();
        return new ControlListener(socket);
    }

    /// <summary>
    /// Waits for the next client on this machine and gives the stream that carries its bytes, which the
    /// caller owns and disposes. Connections stay open alongside each other, but one host waits for one client
    /// at a time: a second call before the first finishes would take the same pipe instance as the first.
    /// </summary>
    public async Task<Stream> AcceptAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        if (_socket is not null)
        {
            var accepted = await _socket.AcceptSocketAsync(cancellationToken).ConfigureAwait(false);

            // Nagle's algorithm holds a small write back until the one before it is acknowledged, so that
            // the bytes after it travel in the same segment. An answer framed as a header and then its
            // content gives it two writes and nothing to coalesce them with, and Linux acknowledges a
            // loopback segment up to 40 ms late: 88 ms a round trip, against 0.14 ms with this off
            // (work/m2-control-api/progress.md, T14). A control connection carries one short exchange at a
            // time, so there is never a second write for it to wait for. The client sets the same
            // (ControlClient): with only one end sending at once the round trip still pays one late
            // acknowledgement.
            accepted.NoDelay = true;
            return new NetworkStream(accepted, ownsSocket: true);
        }

        var connecting = _waitingPipe!;
        await connecting.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
        _waitingPipe = NewPipeInstance(_pipeName!);
        return connecting;
    }

    /// <summary>Stops listening and gives the address back, so another host may take the same one.</summary>
    public void Dispose()
    {
        _closed = true;
        _waitingPipe?.Dispose();
        _waitingPipe = null;
        _socket?.Dispose();
    }

    // The limit on a read is set while the sending half is still open: macOS refuses to set one on a socket
    // closed both ways, which this one is as soon as a client that has already gone is told there is no more.
    // The sending half goes next, which tells the client there is nothing more to read once it has read
    // what is there; then what the client is still sending is read out and dropped, so the close that
    // follows finds nothing unread and closes rather than resets.
    private static void ReadOutWhatIsStillComing(NetworkStream connection)
    {
        connection.ReadTimeout = WhileAClientIsStillSendingMs;
        connection.Socket.Shutdown(SocketShutdown.Send);
        Span<byte> dropped = stackalloc byte[BufferBytes];
        while (connection.Read(dropped) > 0)
        {
            // Everything the client sent after the request that ended the connection goes nowhere.
        }
    }

    // Random, not the host's own secret: a pipe name is there for any process on the machine to read.
    private static string ThisListenersOwn() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(AddressBytes));

    [SupportedOSPlatform("windows")]
    private static ControlListener StartOnPipe(string name)
    {
        var pipe = NewPipeInstance(name);
        return new ControlListener(name, pipe, IdentitiesAllowedBy(pipe));
    }

    // Security identifiers, not account names: the identifier is what Windows matches a caller against, and
    // the name it shows for one depends on the machine and on what the account is called there. An elevated
    // process owns what it creates as BUILTIN\Administrators rather than under its own account name, so the
    // name says little about whether the pipe is limited (work/m2-control-api/progress.md, T15).
    [SupportedOSPlatform("windows")]
    private static List<string> IdentitiesAllowedBy(NamedPipeServerStream pipe)
    {
        var rules = pipe.GetAccessControl()
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
        var identities = new List<string>(rules.Count);
        foreach (AuthorizationRule rule in rules)
        {
            identities.Add(rule.IdentityReference.Value);
        }

        return identities;
    }

    // Byte mode, not message mode: a Unix-domain socket carries no message boundaries, so the parser frames
    // its own requests (T2) and the two operating systems take the same path.
    //
    // The buffers are given a size because the default is none: with a pipe of no buffer every write waits
    // for the other side to read it, so a host answering one request cannot be read while the same client is
    // writing the next, and a client with two requests in flight deadlocks against its own answer
    // (work/m2-control-api/progress.md, T3). A loopback socket has the kernel's buffers already.
    private static NamedPipeServerStream NewPipeInstance(string name) =>
        new(
            name,
            PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
            BufferBytes,
            BufferBytes);
}
