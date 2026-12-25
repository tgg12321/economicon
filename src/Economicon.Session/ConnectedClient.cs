// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Session;

/// <summary>
/// One client connected to a <see cref="ControlServer"/>: its stream, and the thread that reads its requests
/// and answers them.
/// </summary>
internal sealed class ConnectedClient
{
    private volatile ControlConnection? _connection;

    public ConnectedClient(Stream stream, Action<ConnectedClient> serve)
    {
        Stream = stream;
        Thread = new Thread(() => serve(this)) { IsBackground = true, Name = "econ serve client" };
    }

    public Stream Stream { get; }

    public Thread Thread { get; }

    /// <summary>The connection the thread serves, once it has started.</summary>
    public ControlConnection Connection
    {
        set => _connection = value;
    }

    public bool IsBeingAnswered => _connection is { IsAnswering: true };
}
