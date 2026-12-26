// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// One <c>econ serve</c> running on a thread of its own, as it runs in a shell: a test drives it as a
/// client and reads its exit code once a stop request has ended it.
/// </summary>
internal sealed class Serving : IDisposable
{
    /// <summary>
    /// Long enough that a busy machine is not called a failure, short enough to stay a fast test: nothing
    /// waits for it unless the serve is broken.
    /// </summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    // A deadline against a serve that hangs, not a budget: a hosted Windows machine running the whole set took
    // over 30 s to get this thread as far as its connection file (run 51961034370).
    private static readonly TimeSpan StartupPatience = TimeSpan.FromMinutes(2);

    private readonly IServeThread _serve;
    private readonly StringWriter _written = new();
    private readonly StringWriter _problems = new();
    private int _exitCode = -1;

    private Serving(
        string[] options, TimeProvider time, ModuleCatalog catalog, OpenScreen? screen, OpenViews[] views) =>
        _serve = ServeThread.For(() =>
            _exitCode = screen is null
                ? Program.Run(options, _written, _problems, time, catalog, views)
                : Program.Run(options, _written, _problems, time, catalog, screen, views));

    /// <summary>The run folder this serve wrote its connection file into.</summary>
    public string Folder { get; private set; } = string.Empty;

    public string Problems => _problems.ToString();

    /// <summary>
    /// Starts a serve and waits for the connection file clients find it by. Presentation views handed in
    /// here are the ones a client can then ask the served world for a picture of; handed none, the serve
    /// answers no picture and loads no graphics.
    /// </summary>
    public static Serving Start(
        string[] options, RunsFolder runs, TimeProvider time, ModuleCatalog catalog, params OpenViews[] views) =>
        Start(options, runs, time, catalog, screen: null, views);

    /// <summary>
    /// Starts a serve showing <paramref name="screen"/>, which is what a client then reads as a widget tree
    /// and drives by widget ID. Handed none, the serve answers none of the UI methods.
    /// </summary>
    public static Serving Start(
        string[] options, RunsFolder runs, TimeProvider time, ModuleCatalog catalog, OpenScreen? screen,
        params OpenViews[] views)
    {
        // The run folders that were there already: a second serve in the same runs folder has to find
        // the run it started itself, not the one a serve before it left behind.
        var before = runs.Runs().ToHashSet(StringComparer.Ordinal);
        var serving = new Serving(options, time, catalog, screen, views);
        serving._serve.Start();
        serving.Folder = serving.WaitForTheConnectionFile(runs, before);
        return serving;
    }

    /// <summary>Whether the serve ends in this time, for a test that lets it wait on a client.</summary>
    public bool EndsWithin(TimeSpan time) => _serve.Join(time);

    /// <summary>The exit code the serve left, once the stop request it was sent has ended it.</summary>
    public int WaitForItToEnd()
    {
        if (!_serve.Join(Patience))
        {
            throw new TimeoutException($"econ serve did not end. It said: {_problems}");
        }

        return _exitCode;
    }

    public void Dispose()
    {
        if (_serve.IsAlive)
        {
            StopIt();
        }

        _written.Dispose();
        _problems.Dispose();
    }

    // So a test that failed before it stopped the serve does not leave a world holding its run folder. A
    // test that stopped it itself leaves a thread still winding down, and the connection file is already
    // gone: nothing to reach there is a serve ending, not a failure of this clean-up.
    private void StopIt()
    {
        try
        {
            using var client = ControlCaller.ConnectTo(Folder);
            _ = client.Call("host:stop", id: int.MaxValue);
        }
        catch (Exception alreadyEnding) when (alreadyEnding is TimeoutException or IOException)
        {
            TestContext.Out.WriteLine($"Nothing left to stop in '{Folder}': {alreadyEnding.Message}");
        }

        _ = _serve.Join(Patience);
    }

    private string WaitForTheConnectionFile(RunsFolder runs, HashSet<string> before)
    {
        // Startup gets longer than shutdown: a slow CI runner took over 5 s to publish. A server that
        // dies before publishing still fails at once.
        string? folder = null;
        _ = SpinWait.SpinUntil(
            () => (folder = TheServedFolderIn(runs, before)) is not null || !_serve.IsAlive,
            StartupPatience);
        if (folder is null)
        {
            throw new TimeoutException($"econ serve wrote no connection file. It said: {_problems}");
        }

        return folder;
    }

    private static string? TheServedFolderIn(RunsFolder runs, HashSet<string> before) =>
        runs.Runs().FirstOrDefault(run => !before.Contains(run) && TheConnectionFileOpensIn(run));

    // A serve publishes its connection file by renaming it into place, and for the moment the rename takes,
    // the name is there and opening it says the file is in use by another process (progress.md T3). A client
    // waits that moment out (ConnectionFile.ReadFrom), so a test must too: taking File.Exists for "a client
    // can read it" let a test read the file mid-rename and fail under the loaded gate.
    private static bool TheConnectionFileOpensIn(string run)
    {
        try
        {
            using var file = File.OpenRead(Path.Combine(run, ConnectionFile.Name));
            return true;
        }
        catch (Exception notYet) when (notYet is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
