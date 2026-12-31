// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Mercator.Session;
using NUnit.Framework;
using SampleScene.Run;

namespace SampleScene.Control.Tests;

/// <summary>
/// One run of the sample started with <c>--control</c>, on a thread of its own because the run owns the
/// frames and answers requests between them. Disposing it stops a run a test left serving, so a failed
/// assertion never leaves a host drawing behind the suite.
/// </summary>
internal sealed class ControlledRun : IDisposable
{
    // How long a started run is given to publish its connection file, and a stopped one to leave. The run
    // loads packs and makes a device first, which a busy machine can take seconds over.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly string _runFolder;
    private readonly Thread _thread;
    private readonly StringWriter _printed = new();
    private readonly StringWriter _complained = new();
    private int _code = -1;

    private ControlledRun(string[] line, string runFolder, string? content)
    {
        _runFolder = runFolder;
        _thread = new Thread(() => RunToItsEnd(line, content))
        {
            IsBackground = true,
            Name = "sample control run",
        };
    }

    // The root of the run's thread. A failure the program does not answer with a message, such as one its
    // simulation thread handed over, ends a real run's process; here it would end the whole suite's and name
    // no case, so it is kept as what the run complained of and fails the case that started it.
    private void RunToItsEnd(string[] line, string? content)
    {
        try
        {
            _code = Program.Run(line, _printed, _complained, content);
        }
        catch (Exception failed)
        {
            _complained.WriteLine(failed);
        }
    }

    /// <summary>Starts the run and waits until a client could find it through its run folder.</summary>
    public static ControlledRun Start(string runFolder, int width, int height) =>
        Started(["--control", runFolder, "--seed", "1", "--size", $"{width}x{height}"], runFolder);

    /// <summary>
    /// Starts a run held at <paramref name="tick"/>, as a capture is taken at one, optionally of the modded
    /// variant with the key the packs bind to the scene's recolour already pressed.
    /// </summary>
    public static ControlledRun StartAt(
        string runFolder, int width, int height, long tick, bool modded = false, bool press = false)
    {
        string[] line =
        [
            "--control", runFolder, "--seed", "1", "--size", $"{width}x{height}",
            "--tick", tick.ToString(CultureInfo.InvariantCulture),
            "--variant", modded ? "modded" : "base",
        ];
        return Started(press ? [.. line, "--press"] : line, runFolder);
    }

    private static ControlledRun Started(string[] line, string runFolder, string? content = null)
    {
        var run = new ControlledRun(line, runFolder, content);
        run._thread.Start();
        if (!SpinWait.SpinUntil(
            () => ConnectionFile.ReadFrom(runFolder) is not null || run._thread.Join(0), Patience))
        {
            Assert.Fail($"The sample served nothing from '{runFolder}' within {Patience}.");
        }

        if (ConnectionFile.ReadFrom(runFolder) is null)
        {
            Assert.Fail($"The sample stopped before it served: {run._complained}{run._printed}");
        }

        return run;
    }

    /// <summary>
    /// Starts a run held at <paramref name="tick"/> with the development tools open over the scene, which is
    /// the window path a developer runs: the host owns a real window, hidden because no line asked to see
    /// one, and the tools are drawn into its frames.
    /// </summary>
    public static ControlledRun StartWithTheToolsOpen(
        string runFolder,
        int width,
        int height,
        long tick,
        bool modded = false,
        string? content = null) =>
        Started(
            [
                "--control", runFolder, "--seed", "1", "--size", $"{width}x{height}",
                "--tick", tick.ToString(CultureInfo.InvariantCulture),
                "--variant", modded ? "modded" : "base",
                Mercator.Platform.ModDevelopmentMode.LaunchOption, "--open-the-tools",
            ],
            runFolder,
            content);

    /// <summary>
    /// Starts a run held at <paramref name="tick"/> that records a run of its own into
    /// <paramref name="runFolder"/> and plays it back, with the development tools open over it: the window
    /// path a developer scrubs on, with the window hidden because no line asked to see one.
    /// </summary>
    public static ControlledRun StartScrubbing(string runFolder, int width, int height, long tick) =>
        Started(
            [
                "--control", runFolder, "--seed", "1", "--size", $"{width}x{height}",
                "--tick", tick.ToString(CultureInfo.InvariantCulture),
                Mercator.Platform.ModDevelopmentMode.LaunchOption, "--open-the-tools",
                "--scrub", runFolder,
            ],
            runFolder);

    /// <summary>The one line of JSON the run wrote about what it drew, which it writes as it leaves.</summary>
    public string Reported => _printed.ToString();

    /// <summary>Waits for a stopped run to leave and answers the code it exited with.</summary>
    public int FinishesWell()
    {
        if (!_thread.Join(Patience))
        {
            Assert.Fail($"The sample was stopped but had not left within {Patience}.");
        }

        Assert.That(_complained.ToString(), Is.Empty, "a run a client stopped complains about nothing");
        return _code;
    }

    public void Dispose()
    {
        // A test that failed before it stopped the run leaves it serving; nothing else can end it, and a
        // host still drawing would hold the device the next test needs.
        if (_thread.IsAlive && ConnectionFile.ReadFrom(_runFolder) is { } file)
        {
            using var client = Mercator.Cli.ControlClient.ConnectTo(file.Endpoint, file.Token);
            _ = client.Call("host:stop");
        }

        _ = _thread.Join(Patience);
        _printed.Dispose();
        _complained.Dispose();
    }
}
