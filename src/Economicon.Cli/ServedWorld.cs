// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Net;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// One run's world, hosted for control clients. The hosting itself - the listener, the client threads and
/// the arrival-ordered dispatch - is <see cref="ControlServer"/>; this is the half that reaches the run, and
/// the table of methods it hands the server is the whole boundary between the two
/// (work/m4-control-screenshots/progress.md, T1). The world ticks only inside a request, so a served world
/// stays where it is until a client asks it to move.
/// </summary>
internal sealed partial class ServedWorld : IDisposable
{
    private readonly ScenarioRun _run;
    private readonly ControlServer _server;

    /// <summary>
    /// Takes the address the world will be served on, which <see cref="Serve"/> then writes into the run
    /// folder for clients to find. The presentation views handed in, if any, are what a client can ask this
    /// world for a picture of; handed none, the world answers no picture and loads no graphics. The screen
    /// handed in, if any, is the one a client reads as a widget tree and drives by widget ID; handed none,
    /// the world answers none of the UI methods.
    /// </summary>
    /// <exception cref="IOException">The listener cannot be opened.</exception>
    public ServedWorld(
        ScenarioRun run, TextWriter error, OpenViews[]? views = null, ControlListener? listener = null,
        OpenScreen? screen = null)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(error);

        _run = run;
        _views = views ?? [];

        // Opened before the methods are gathered, because whether a screen was handed in is what decides
        // which of them this world answers, and over the run itself, which is what a click submits through.
        _screen = screen?.Invoke(TheCommandsAClickGives(), run.World);

        // The one list of what may be run against this run: the host's own methods together with the console
        // commands the world's modules registered (work/m5-devtools-console/goal.md, One registry). The
        // server answers out of it, so a client reaches a mod's console command by name as it reaches a
        // method of the engine's, and an in-game console offers exactly what a client can ask.
        Registry = new ConsoleRegistry(TheMethodsOverTheRun(), run.World);
        _server = new ControlServer(
            run.Folder.Path,
            run.Folder.RunId,
            error,
            TheTableOf(Registry),
            ControlServer.DefaultRequestCapacity,
            listener);
    }

    /// <summary>
    /// Everything that may be run against this run, in one list. The serve answers out of it, and an in-game
    /// console runs typed lines through it (<see cref="DeveloperConsole"/>), so the two front ends can never
    /// offer different entries.
    /// </summary>
    public ConsoleRegistry Registry { get; }

    /// <summary>Where clients reach this world, as the connection file says it.</summary>
    public string Endpoint => _server.Endpoint;

    /// <summary>The token this serve's clients carry (<see cref="ControlServer.Token"/>).</summary>
    public string Token => _server.Token;

    /// <summary>How many clients are connected to this world right now.</summary>
    public int ClientCount => _server.ClientCount;

    /// <summary>
    /// What went wrong with the serve itself, or null where nothing did: a serve that stopped listening
    /// before a client asked it to ends as an engine error and not as a run that was asked to stop. A serve
    /// that found it cannot render is one of those: it answered the client that asked for a picture, and then
    /// had nothing left to answer the next one with.
    /// </summary>
    public string? Failed => _cannotRender ?? _server.Failed;

    /// <summary>
    /// Serves the world until a client asks it to stop, running every request that arrives on this thread,
    /// and leaves the run folder as a finished run's: the connection file it wrote is gone with the serve.
    /// </summary>
    public void Serve() => _server.Serve();

    /// <summary>
    /// Opens the serve: the connection file clients find this world by, and the thread that accepts them.
    /// For a host that drives the world's ticks itself instead of waiting to be asked: what a tick of a
    /// served world costs while no client is connected is measured that way (<c>engine:core-load-served</c>,
    /// ServedAllocationTests). Disposing the world closes the serve again.
    /// </summary>
    /// <exception cref="IOException">The connection file cannot be written.</exception>
    public void OpenTheServe() => _server.OpenTheServe();

    // What the server dispatches by: the registry's entries, each with the code running it reaches.
    private static (string Name, ControlMethod Method)[] TheTableOf(ConsoleRegistry registry)
    {
        var table = new (string Name, ControlMethod Method)[registry.Entries.Count];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = (registry.Entries[i].Name, registry.Runs(i));
        }

        return table;
    }

    public void Dispose()
    {
        _server.Dispose();
        _host?.Dispose();
    }
}
