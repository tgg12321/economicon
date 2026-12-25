// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools wired up the way a game's program wires any screen it serves: their own tree behind a
/// <see cref="ScreenReads"/>, the six UI control methods built over it, and a frame loop that lays the tools
/// out and serves one frame per turn. Nothing here reaches into the tools: every step is a control request by
/// widget ID and every answer is read back out of the tree as JSON, which is how an agent drives them with no
/// graphics at all (work/m5-devtools-console/goal.md, <i>Driven by widget ID</i>).
/// </summary>
internal sealed class ToolsOverTheControlApi : IDisposable
{
    /// <summary>The size the tools' own panel asks for, so a click by ID lands on the widget it names.</summary>
    internal const int PanelWidth = 2140;

    /// <summary>The height of that panel.</summary>
    internal const int PanelHeight = 740;

    private readonly JsonLinesLog _log;
    private readonly Economicon.Host.GameHost _host;
    private readonly ScreenReads _reads = new();
    private readonly IReadOnlyList<(string Name, ControlMethod Method)> _methods;
    private readonly MemoryStream _written = new();
    private readonly TimeControls _time;

    private long _milliseconds;
    private long _frame;

    private ToolsOverTheControlApi(
        JsonLinesLog log,
        Economicon.Host.GameHost host,
        LoadedTools loaded,
        ConsoleOfKnownLines console,
        ListedTunables tunables)
    {
        _log = log;
        _host = host;
        this.Loaded = loaded;
        this.Console = console;
        this.Tunables = tunables;
        _time = new TimeControls(host);
        this.Screen = new ToolsScreen(
            loaded.Screens, loaded.Themes, _time, console.Run, tunables.Change, new StateQueries(host));
        this.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        this.Screen.Tree.LayOut(PanelWidth, PanelHeight);
        _methods = ScreenControl.MethodsFor(
            () => this.Screen.IsOpen ? _reads : null,
            () => ++_milliseconds,
            this.DrawAFrame,
            (_, id, at) => this.Screen.ClickAndGiveWhatIsBound(id, at));
    }

    /// <summary>
    /// The packs these tools were loaded from, so a test can read the theme they are drawn from as well as
    /// the tree they are driven by.
    /// </summary>
    internal LoadedTools Loaded { get; }

    /// <summary>The tools themselves, whose tree every answer here is read out of.</summary>
    internal ToolsScreen Screen { get; }

    /// <summary>The console a line typed into the tools is run by, which the game's program hands in.</summary>
    internal ConsoleOfKnownLines Console { get; }

    /// <summary>The tunables of the run the panel lists and submits changes to.</summary>
    internal ListedTunables Tunables { get; }

    /// <summary>
    /// The tools opened over a host whose clock stands still, laid out and ready to be driven.
    /// <paramref name="alsoThese"/> are further pack folders loaded beside the tools' own, in the order
    /// given, which is how a data mod that patches one of their defs reaches the same load.
    /// </summary>
    internal static ToolsOverTheControlApi Open(params string[] alsoThese)
    {
        var loaded = LoadedTools.Read(alsoThese);
        Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
        var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        try
        {
            var host = HostOfCountedTicks.Started(log, new HeldClock());
            try
            {
                return new ToolsOverTheControlApi(
                    log, host, loaded, new ConsoleOfKnownLines(), new ListedTunables());
            }
            catch
            {
                host.Dispose();
                throw;
            }
        }
        catch
        {
            log.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Asks one of the UI control methods for something and answers the JSON it wrote, exactly as a control
    /// client reads it off the wire.
    /// </summary>
    /// <param name="method">The method's name, as <c>econ call</c> spells it.</param>
    /// <param name="arguments">The arguments object's JSON, or null where the method takes none.</param>
    internal string Ask(string method, string? arguments = null)
    {
        var found = _methods.Single(entry => string.Equals(entry.Name, method, StringComparison.Ordinal));
        _written.SetLength(0);
        var writer = new Utf8JsonWriter(_written);
        found.Method(
            new ControlRequest(
                method, default, arguments is null ? default : Encoding.UTF8.GetBytes(arguments)),
            writer);
        writer.Flush();
        return Encoding.UTF8.GetString(_written.GetBuffer(), 0, (int)_written.Length);
    }

    /// <summary>
    /// Draws frames until the run has answered the time control the last click queued, which is what a client
    /// clicking one of those buttons draws before it reads the time strip: the control leaves the frame
    /// thread at once and its boundary arrives on a later frame (<see cref="TimeControls"/>).
    /// </summary>
    internal void DrawFramesUntilTheRunHasAnswered() =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.DrawAFrame();
                    return !_time.Waiting;
                },
                5000),
            Is.True,
            "the run answered the time control the click queued");

    /// <summary>
    /// Draws frames until the host has published a tick past <paramref name="tick"/>, which is what a change
    /// submitted as a command waits for before the panel can list its new value.
    /// </summary>
    internal void DrawFramesPastTick(long tick) =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.DrawAFrame();
                    return _host.Tick > tick;
                },
                2000),
            Is.True,
            "the host published a tick past the one the change was submitted at");

    public void Dispose()
    {
        _reads.Dispose();
        _written.Dispose();
        _host.Dispose();
        _log.Dispose();
    }

    /// <summary>
    /// One frame of the game's own loop: what the panel lists, what moved into the widgets, the layout, and
    /// the point of the frame where an agent's read is taken and its input applied.
    /// </summary>
    private void DrawAFrame()
    {
        this.Tunables.ApplyWhatThisTickTakes(_host.Tick);
        this.Screen.ListTheTunables(this.Tunables.Listing);
        _ = this.Screen.Refresh(_host.Tick);
        this.Screen.Tree.LayOut(PanelWidth, PanelHeight);
        _reads.ServeTheFrame(this.Screen.Tree, ++_frame);
    }
}
