// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Net;

namespace Economicon.Session;

/// <summary>
/// A world hosted for control clients: a listener any number of them connect to, a thread apiece to read
/// what they send, and the one host thread that runs every request, one at a time in the order the requests
/// arrived (design section 9). What a request does is the host's business: the server is given a table of
/// methods and reaches nothing else, so <c>econ serve</c> and a game host serve the same control API.
/// </summary>
public sealed class ControlServer : IDisposable
{
    // The pipe is named after the run, and the listener makes an address of its own out of that name: a
    // game host is given its run folder on its command line, so two hosts can be serving out of folders of
    // the same name, and two listeners of one pipe name would share it rather than collide
    // (ControlListener.Start). The run id a client attaches by stays the run folder's name
    // (work/m4-control-screenshots/questions.md, A2); only the address is the serve's own.
    private const string PipeNamePrefix = "economicon-";

    /// <summary>
    /// How many requests a world takes at once where its host does not say: one for every client a tool or
    /// an agent is likely to have open on one run, and few enough that a client that stops reading its
    /// answers cannot make the host hold requests nobody is waiting for.
    /// </summary>
    public const int DefaultRequestCapacity = 16;

    // As the serve ends: how long a client with nothing left to be answered is given to go by itself before
    // its connection is closed under it, and how long its thread is given to finish writing an answer it is
    // on, and then to notice that the connection was closed.
    private static readonly TimeSpan AnswerPatience = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan EndPatience = TimeSpan.FromSeconds(2);

    // As the serve ends: how long the clients still being answered are given, together, to read their last
    // answers. A client reads late because its machine is short of memory or busy, and one cut off gets half
    // an answer; one that never reads holds the end up by this long and no longer.
    private static readonly TimeSpan LastAnswersPatience = TimeSpan.FromSeconds(10);

    private readonly string _runFolder;
    private readonly string _runId;
    private readonly TextWriter _error;
    private readonly ControlListener _listener;
    private readonly string _tokenText;
    private readonly byte[] _token;

    // An ordered list, not a dictionary: a hash table hands its items back in the process's own order, and
    // nothing a served world does may depend on that (.claude/rules/determinism.md).
    private readonly (string Name, ControlMethod Method)[] _methods;

    // The queue is the arrival order: a client's thread puts its request on it and waits there until the
    // host thread has run it, so requests neither overtake one another nor run together.
    private readonly BlockingCollection<HandedOverRequest> _arrived;
    private readonly CancellationTokenSource _accepting = new();
    private readonly Lock _clients = new();
    private readonly List<ConnectedClient> _connected = [];

    // The thread accepting clients while the serve is open, and null before it opens and once it has been
    // closed: taken out of this field under Interlocked, so that the serve is closed once however many
    // callers end it (a served method's stop, the host's own close, and Dispose after either).
    private Thread? _listening;
    private volatile bool _stopping;

    /// <summary>
    /// Opens the address the world will be served on, which <see cref="OpenTheServe"/> then writes into
    /// <paramref name="runFolder"/> for clients to find.
    /// </summary>
    /// <param name="runFolder">The folder the connection file is written into and withdrawn from.</param>
    /// <param name="runId">This run's own ID, which names the pipe and goes into the connection file.</param>
    /// <param name="error">Where the listener and the client threads write what went wrong.</param>
    /// <param name="methods">What a client may ask this world to do, each with the name it answers to.</param>
    /// <param name="requestCapacity">
    /// How many requests may wait for the host thread at once. The handover is bounded so that a host whose
    /// frames must keep their budget is never asked to hold more than it chose to: the request that finds it
    /// full is refused on its own client's thread, and the host thread is never held up by either.
    /// </param>
    /// <param name="listener">The listener to serve on, or null to open one named after the run.</param>
    /// <exception cref="IOException">The listener cannot be opened.</exception>
    public ControlServer(
        string runFolder,
        string runId,
        TextWriter error,
        IReadOnlyList<(string Name, ControlMethod Method)> methods,
        int requestCapacity,
        ControlListener? listener = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestCapacity);

        _runFolder = runFolder;
        _runId = runId;
        // Every client thread and the listener write their failures here, and a caller's writer (a
        // StringWriter in tests) need not be safe to share: two clients lost at once must not corrupt it.
        _error = TextWriter.Synchronized(error);
        _methods = [.. methods];
        _arrived = new BlockingCollection<HandedOverRequest>(requestCapacity);
        _tokenText = ConnectionFile.NewToken();
        _token = Encoding.UTF8.GetBytes(_tokenText);
        _listener = listener ?? ControlListener.Start(PipeNamePrefix + runId);
    }

    /// <summary>Where clients reach this world, as the connection file says it.</summary>
    public string Endpoint => _listener.Endpoint;

    /// <summary>How many requests are waiting for the host thread to run them right now.</summary>
    public int RequestsWaiting => _arrived.Count;

    /// <summary>How many clients are connected to this world right now.</summary>
    public int ClientCount
    {
        get
        {
            lock (_clients)
            {
                return _connected.Count;
            }
        }
    }

    /// <summary>
    /// What went wrong with the serve itself, or null where nothing did: a serve that stopped listening
    /// before a client asked it to ends as an engine error and not as a run that was asked to stop.
    /// </summary>
    public string? Failed { get; private set; }

    /// <summary>
    /// Serves the world until a client asks it to stop, running every request that arrives on this thread,
    /// and leaves the run folder as a finished run's: the connection file it wrote is gone with the serve.
    /// </summary>
    public void Serve()
    {
        OpenTheServe();

        while (!_stopping && _arrived.TryTake(out var request, Timeout.Infinite))
        {
            request.RunIt();
        }

        EndTheServe();
    }

    /// <summary>
    /// Runs every request that has arrived since this was last called, in the order the requests arrived,
    /// and returns. For a host that drives the world's ticks itself: it calls this between frames, where
    /// <see cref="Serve"/> would instead have the frame thread wait for the next request to arrive.
    /// </summary>
    public void RunWhatArrived()
    {
        while (_arrived.TryTake(out var request))
        {
            request.RunIt();
        }
    }

    /// <summary>
    /// Stops the serve: the request being answered is the last one run, and <see cref="Serve"/> returns once
    /// it has answered. A served method calls this to end the serve the client it is answering asked to end.
    /// </summary>
    public void Stop() => _stopping = true;

    /// <summary>
    /// Opens the serve: the connection file clients find this world by, and the thread that accepts them.
    /// For a host that drives the world's ticks itself instead of waiting to be asked; it closes the serve
    /// again with <see cref="EndTheServe"/>, or by disposing the server.
    /// </summary>
    /// <exception cref="IOException">The connection file cannot be written.</exception>
    public void OpenTheServe()
    {
        ConnectionFile.Write(_runFolder, _runId, _listener.Endpoint, _tokenText);
        _listening = new Thread(AcceptClients) { IsBackground = true, Name = "econ serve listener" };
        _listening.Start();
    }

    public void Dispose()
    {
        // Before the listener goes: a serve closed only by disposing it must still let its clients go and
        // withdraw its connection file, and the thread accepting clients must not outlive what it hands to.
        EndTheServe();
        _listener.Dispose();
        _accepting.Dispose();
        _arrived.Dispose();
    }

    /// <summary>
    /// Closes what <see cref="OpenTheServe"/> opened: no more requests are taken, the address goes back to
    /// the operating system, every client still connected is let go and the connection file is removed.
    /// </summary>
    public void EndTheServe()
    {
        if (Interlocked.Exchange(ref _listening, null) is not { } listening)
        {
            return;
        }

        StopTakingRequests();
        _accepting.Cancel();

        // The address goes back to the operating system here, before the run folder is finished, so that
        // nothing can connect to a world that has stopped ticking.
        _listener.Dispose();
        _ = listening.Join(EndPatience);

        // A request handed over after the host thread left its loop would wait for an answer nobody is
        // going to run: the client is told the world has stopped instead.
        while (_arrived.TryTake(out var late))
        {
            late.ItWillNotBeRun(TheWorldHasStopped());
        }

        EndTheConnections();
        ConnectionFile.Remove(_runFolder);
    }

    private void EndTheConnections()
    {
        ConnectedClient[] connections;
        lock (_clients)
        {
            connections = [.. _connected];
            _connected.Clear();
        }

        // A request the world ran is answered on the client's own thread, which a busy machine can leave
        // waiting its turn: closing the stream before the answer is written would cut it off.
        _ = SpinWait.SpinUntil(
            () => !Array.Exists(connections, client => client.IsBeingAnswered), LastAnswersPatience);

        foreach (var client in connections)
        {
            // A client that has had its answer and gone closes the connection itself; one that stayed is
            // waiting for a request it will never send, and closing the stream is what ends that wait.
            if (!client.Thread.Join(AnswerPatience))
            {
                client.Stream.Dispose();
                _ = client.Thread.Join(EndPatience);
            }
        }
    }

    private void StopTakingRequests()
    {
        _stopping = true;
        _arrived.CompleteAdding();
    }

    private void AcceptClients()
    {
        try
        {
            while (!_accepting.IsCancellationRequested)
            {
                StartServing(_listener.AcceptAsync(_accepting.Token).GetAwaiter().GetResult());
            }
        }
        catch (Exception stopped)
        {
            // This thread's own boundary: closing the listener is how the loop is meant to end, and a
            // listener that failed any other way is the serve's failure, which only this thread can see.
            if (!_stopping)
            {
                Failed = $"Stopped listening on {_listener.Endpoint}: {stopped.Message}";
                _error.WriteLine(Failed);
                StopTakingRequests();
            }
        }
    }

    private void StartServing(Stream stream)
    {
        var client = new ConnectedClient(stream, ServeOneClient);

        lock (_clients)
        {
            _connected.Add(client);
        }

        client.Thread.Start();
    }

    private void ServeOneClient(ConnectedClient client)
    {
        try
        {
            using (client.Stream)
            {
                using (var handOver = new HandedOverRequest())
                using (var connection =
                    new ControlConnection(client.Stream, _token, MethodsHandedOverBy(handOver)))
                {
                    client.Connection = connection;
                    connection.Serve();
                }

                // The host's last word to this client -- an answer, or a refusal of a request it would not
                // run -- is still on the connection here, and a connection closed with bytes nobody has read
                // loses them on the loopback transport. Sending it on its way is the difference between a
                // client reading why it was refused and a client told only that the connection broke.
                ControlListener.Drain(client.Stream);
            }
        }
        catch (Exception lost)
        {
            // This thread's own boundary: a connection that breaks (the client was killed, the pipe went
            // away) ends that client and not the serve, and while the serve is ending it is not news.
            if (!_stopping)
            {
                _error.WriteLine($"Lost a control client: {lost.Message}");
            }
        }
        finally
        {
            lock (_clients)
            {
                _ = _connected.Remove(client);
            }
        }
    }

    // Every method the world serves, wrapped so that it runs on the host thread: the client's thread puts
    // the request on the queue and waits there, which is what makes one request at a time true of all of
    // them together and not only of one connection.
    private Dictionary<string, ControlMethod> MethodsHandedOverBy(HandedOverRequest handOver)
    {
        var handed = new Dictionary<string, ControlMethod>(_methods.Length, StringComparer.Ordinal);
        foreach (var (name, method) in _methods)
        {
            handed.Add(name, (in ControlRequest request, Utf8JsonWriter result) =>
            {
                handOver.Carry(in request, method, result);
                if (_stopping)
                {
                    throw TheWorldHasStopped();
                }

                if (WhyItCannotBeHandedOver(handOver) is { } refused)
                {
                    throw refused;
                }

                handOver.WaitForTheAnswer();
            });
        }

        return handed;
    }

    // Why this request cannot be put on the queue, or null where it now is. TryAdd and not Add: a full
    // handover refuses the client here and now, where Add would have it wait for room without being told.
    private InvalidOperationException? WhyItCannotBeHandedOver(HandedOverRequest handOver)
    {
        try
        {
            return _arrived.TryAdd(handOver) ? null : TooManyRequestsAtOnce();
        }
        catch (InvalidOperationException)
        {
            // The host thread stopped taking requests between the check above and this line.
            return TheWorldHasStopped();
        }
    }

    private InvalidOperationException TooManyRequestsAtOnce() =>
        new(FormattableString.Invariant(
            $"this world is already answering as many requests as it takes at once ({_arrived.BoundedCapacity})"));

    private static InvalidOperationException TheWorldHasStopped() =>
        new("this world has stopped and takes no more requests");

    /// <summary>One connected client: its stream, and the thread that reads its requests and answers them.</summary>
    private sealed class ConnectedClient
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
}
