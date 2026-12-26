// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools open over a host whose clock stands still, with whatever replay scrubbing a game's own program
/// hands in, driven by widget ID as an agent drives them. The scrubber panel is read off the tree and never
/// off the view model, so what these tests prove is what a click and a read by ID do
/// (work/m5-replay-scrubber/plan.json, T4).
/// </summary>
internal sealed class ScrubberDriven : IDisposable
{
    /// <summary>The field a recording is named in.</summary>
    internal const string Name = "economicon.devtools:scrub-name";

    /// <summary>The button that opens the recording named.</summary>
    internal const string OpenIt = "economicon.devtools:scrub-open";

    /// <summary>The field a tick is typed into, which is the scrubber's own slider.</summary>
    internal const string TickField = "economicon.devtools:scrub-tick";

    /// <summary>The button that jumps the playback to that tick.</summary>
    internal const string GoToTheTick = "economicon.devtools:scrub-go";

    /// <summary>Where the playback stands: the recording, the tick, the last tick and a jump's progress.</summary>
    internal const string State = "economicon.devtools:scrub-state";

    /// <summary>What the last open or jump was answered with, which is the reason a refused one was refused for.</summary>
    internal const string Answer = "economicon.devtools:scrub-answer";

    /// <summary>Why the playback stopped short of the tick it was asked for, with its tick.</summary>
    internal const string Stop = "economicon.devtools:scrub-stop";

    /// <summary>What the playback's own thread failed a jump with.</summary>
    internal const string Failure = "economicon.devtools:scrub-failure";

    private readonly JsonLinesLog _log;
    private readonly Economicon.Host.GameHost _host;
    private readonly ToolsScreen _screen;
    private readonly TimeControls _time;

    private long _milliseconds;

    private ScrubberDriven(
        JsonLinesLog log,
        Economicon.Host.GameHost host,
        ToolsScreen screen,
        TimeControls time,
        ListedTunables tunables)
    {
        _log = log;
        _host = host;
        _screen = screen;
        _time = time;
        this.Tunables = tunables;
    }

    /// <summary>The tunables a game's program lets these tools list and change.</summary>
    internal ListedTunables Tunables { get; }

    /// <summary>
    /// The tools over a held host, scrubbing through <paramref name="scrubbing"/>, or through nothing at all
    /// where a program composed them without it.
    /// </summary>
    internal static ScrubberDriven Open(ReplayScrubbing? scrubbing = null)
    {
        var loaded = LoadedTools.Read();
        Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
        var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        try
        {
            var host = HostOfCountedTicks.Started(log, new HeldClock());
            try
            {
                var time = new TimeControls(host);
                var tunables = new ListedTunables();
                var screen = new ToolsScreen(
                    loaded.Screens,
                    loaded.Themes,
                    time,
                    new ConsoleOfKnownLines().Run,
                    tunables.Change,
                    new StateQueries(host),
                    scrubbing: scrubbing);
                screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
                screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
                return new ScrubberDriven(log, host, screen, time, tunables);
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

    /// <summary>Types into one of the scrubber's fields, which must take the keyboard.</summary>
    internal void Type(string id, string text) =>
        Assert.That(_screen.Tree.TypeInto(id, text), Is.EqualTo(InputRefusal.None), id);

    /// <summary>
    /// Clicks one of the scrubber's buttons, gives the command its layout file bound to it, and writes what
    /// moved into the widgets, which is the pair of steps a frame takes.
    /// </summary>
    internal void Click(string id)
    {
        Assert.That(
            _screen.ClickAndGiveWhatIsBound(id, ++_milliseconds), Is.EqualTo(InputRefusal.None), id);
        _screen.Refresh(-1);
    }

    /// <summary>
    /// Clicks one of the time controls and draws frames until the run has answered it, which is what a
    /// game's own loop does: a control is queued at the click and answered on a later frame (TimeControls).
    /// </summary>
    internal void ClickAControl(string id)
    {
        this.Click(id);
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    _screen.Refresh(-1);
                    return !_time.Waiting;
                },
                60_000),
            Is.True,
            $"the run answered what the click on {id} asked it");
        _screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
    }

    /// <summary>One more frame of the tools, which reads where the playback stands and shows it.</summary>
    internal void Frame() => _screen.Refresh(-1);

    /// <summary>What one of the scrubber's widgets says now, read off the tree.</summary>
    internal string Shown(string id) =>
        _screen.Tree.StateOf<TextWidget>(_screen.Tree.WidgetOf(id)).Text;

    public void Dispose()
    {
        _host.Dispose();
        _log.Dispose();
    }
}
