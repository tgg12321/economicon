// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using Economicon.Net;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// One run's world, hosted for control clients: a listener any number of them connect to, a thread apiece
/// to read what they send, and the one host thread that runs every request, one at a time in the order the
/// requests arrived (design section 9, goal.md). The world ticks only inside a request, so a served world
/// stays where it is until a client asks it to move.
/// </summary>
internal sealed partial class ServedWorld : IDisposable
{
    // The pipe is named after the run: two serves on one machine would otherwise ask the operating system
    // for the same name, and a client could not tell which of the two worlds it had reached (progress.md, T1).
    private const string PipeNamePrefix = "economicon-";

    // As the serve ends: how long a client with nothing left to be answered is given to go by itself before
    // its connection is closed under it, and how long its thread is given to finish writing an answer it is
    // on, and then to notice that the connection was closed.
    private static readonly TimeSpan AnswerPatience = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan EndPatience = TimeSpan.FromSeconds(2);

    private readonly ScenarioRun _run;
    private readonly TextWriter _error;
    private readonly ControlListener _listener;
    private readonly string _tokenText;
    private readonly byte[] _token;
    private readonly (string Name, ControlMethod Method)[] _methods;

    // The queue is the arrival order: a client's thread puts its request on it and waits there until the
    // host thread has run it, so requests neither overtake one another nor run together.
    private readonly BlockingCollection<HandedOverRequest> _arrived = new();
    private readonly CancellationTokenSource _accepting = new();
    private readonly Lock _clients = new();
    private readonly List<ConnectedClient> _connected = [];
    private volatile bool _stopping;

    /// <summary>
    /// Takes the address the world will be served on, which <see cref="Serve"/> then writes into the run
    /// folder for clients to find.
    /// </summary>
    /// <exception cref="IOException">The listener cannot be opened.</exception>
    public ServedWorld(ScenarioRun run, TextWriter error, ControlListener? listener = null)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(error);

        _run = run;
        // Every client thread and the listener write their failures here, and a caller's writer (a
        // StringWriter in tests) need not be safe to share: two clients lost at once must not corrupt it.
        _error = TextWriter.Synchronized(error);
        _methods = TheMethodsOverTheRun();
        _tokenText = ConnectionFile.NewToken();
        _token = Encoding.UTF8.GetBytes(_tokenText);
        _listener = listener ?? ControlListener.Start(PipeNamePrefix + run.Folder.RunId);
    }

    /// <summary>Where clients reach this world, as the connection file says it.</summary>
    public string Endpoint => _listener.Endpoint;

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
        var listening = OpenTheServe();

        while (!_stopping && _arrived.TryTake(out var request, Timeout.Infinite))
        {
            request.RunIt();
        }

        EndTheServe(listening);
    }

    /// <summary>
    /// Opens the serve - the connection file clients find this world by, and the thread that accepts them -
    /// and answers that thread, which <see cref="EndTheServe"/> takes back. For a host that drives the
    /// world's ticks itself instead of waiting to be asked: what a tick of a served world costs while no
    /// client is connected is measured that way (<c>engine:core-load-served</c>, ServedAllocationTests).
    /// </summary>
    /// <exception cref="IOException">The connection file cannot be written.</exception>
    public Thread OpenTheServe()
    {
        ConnectionFile.Write(_run.Folder, _listener.Endpoint, _tokenText);
        var listening = new Thread(AcceptClients) { IsBackground = true, Name = "econ serve listener" };
        listening.Start();
        return listening;
    }

    public void Dispose()
    {
        _listener.Dispose();
        _accepting.Dispose();
        _arrived.Dispose();
    }

    /// <summary>
    /// Closes what <see cref="OpenTheServe"/> opened: no more requests are taken, the address goes back to
    /// the operating system, every client still connected is let go and the connection file is removed.
    /// </summary>
    public void EndTheServe(Thread listening)
    {
        ArgumentNullException.ThrowIfNull(listening);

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
        ConnectionFile.Remove(_run.Folder);
    }

    private void EndTheConnections()
    {
        ConnectedClient[] connections;
        lock (_clients)
        {
            connections = [.. _connected];
            _connected.Clear();
        }

        foreach (var client in connections)
        {
            // A request the world ran is answered on the client's own thread, which a busy machine can leave
            // waiting its turn: closing the stream before the answer is written would cut it off.
            _ = SpinWait.SpinUntil(() => !client.IsBeingAnswered, EndPatience);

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
                using (var connection = new ControlConnection(client.Stream, _token, MethodsHandedOverBy(handOver)))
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
                _connected.Remove(client);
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
                if (_stopping || !TryHandOver(handOver))
                {
                    throw TheWorldHasStopped();
                }

                handOver.WaitForTheAnswer();
            });
        }

        return handed;
    }

    private bool TryHandOver(HandedOverRequest handOver)
    {
        try
        {
            _arrived.Add(handOver);
            return true;
        }
        catch (InvalidOperationException)
        {
            // The host thread stopped taking requests between the check above and this line.
            return false;
        }
    }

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

    /// <summary>
    /// One request on its way to the host thread, and the answer on its way back. A connection has one
    /// request in flight at a time, so each one reuses this and the serve allocates nothing per request.
    /// Its connection's own thread owns it: by the time that thread lets it go it is waiting for no answer.
    /// </summary>
    private sealed class HandedOverRequest : IDisposable
    {
        private readonly ManualResetEventSlim _answered = new(initialState: false);
        private ControlRequest _request;
        private ControlMethod _method = null!;
        private Utf8JsonWriter _result = null!;
        private Exception? _failed;

        /// <summary>
        /// Takes the request on the connection's thread, which waits for the answer before it reads another:
        /// the request's own text and the writer it answers into stay that connection's throughout.
        /// </summary>
        public void Carry(in ControlRequest request, ControlMethod method, Utf8JsonWriter result)
        {
            _request = request;
            _method = method;
            _result = result;
            _failed = null;
            _answered.Reset();
        }

        public void RunIt()
        {
            try
            {
                _method(in _request, _result);
            }
            catch (Exception failed)
            {
                // The host thread's boundary: a method that throws answers its own request with an error
                // (ControlConnection writes it) and leaves every other client's request to be run.
                _failed = failed;
            }

            _answered.Set();
        }

        public void ItWillNotBeRun(Exception why)
        {
            _failed = why;
            _answered.Set();
        }

        public void Dispose() => _answered.Dispose();

        public void WaitForTheAnswer()
        {
            _answered.Wait();
            if (_failed is not null)
            {
                ExceptionDispatchInfo.Capture(_failed).Throw();
            }
        }
    }
}
