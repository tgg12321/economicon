// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.DevTools.Tests;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The tools open over a host whose simulation is a playback of a recording, with their scrubber panel wired
/// to that playback the way a game's own program wires it: the panel opens a recording by name, jumps in it
/// and reads where it stands, and every step a test takes is a request by widget ID with no window and no
/// graphics card (work/m5-replay-scrubber/plan.json, T4).
/// </summary>
/// <remarks>
/// One frame here is the tools' own refresh and layout followed by the host's frame, which is the order a
/// game's loop runs them in. The recordings the panel can open are the ones a test puts in by name: finding
/// one is a game's own job, exactly as running a console line is (<see cref="RecordingToScrub"/>).
/// </remarks>
internal sealed class ScrubberInTheTools : IDisposable
{
    /// <summary>The field a recording is named in.</summary>
    internal const string Name = "economicon.devtools:scrub-name";

    /// <summary>The button that opens the recording named.</summary>
    internal const string OpenIt = "economicon.devtools:scrub-open";

    /// <summary>The field a tick is typed into, which is the scrubber's own slider.</summary>
    internal const string TickField = "economicon.devtools:scrub-tick";

    /// <summary>The button that jumps the playback to that tick.</summary>
    internal const string GoToTheTick = "economicon.devtools:scrub-go";

    /// <summary>Where the playback stands: the recording, its ticks and a jump's progress.</summary>
    internal const string State = "economicon.devtools:scrub-state";

    /// <summary>What the last opening or jump was answered with.</summary>
    internal const string Answer = "economicon.devtools:scrub-answer";

    /// <summary>Why the playback stopped short of the tick it was asked for, with its tick.</summary>
    internal const string Stop = "economicon.devtools:scrub-stop";

    /// <summary>The time strip, which says where the run the playback is stands.</summary>
    internal const string TimeState = "economicon.devtools:time-state";

    /// <summary>How long a step the tools asked for is given before the test says the run never answered.</summary>
    private const long SecondsAnAnswerIsGiven = 60;

    private readonly PlaybackUnderAHost _playback;
    private readonly ToolsScreen _screen;
    private readonly ToolsDrivenByWidgetId _driven;
    private readonly Dictionary<string, Replay> _recordings;

    private ScrubberInTheTools(
        PlaybackUnderAHost playback, LoadedTools loaded, Dictionary<string, Replay> recordings)
    {
        _playback = playback;
        _recordings = recordings;
        _screen = new ToolsScreen(
            loaded.Screens,
            loaded.Themes,
            playback.Controls,
            (_, _) => 0,
            (_, _, _) => 0,
            new StateQueries(playback.Host),
            scrubbing: new ReplayScrubbing
            {
                Open = this.OpenTheRecordingNamed,
                JumpTo = playback.Scrub.JumpTo,
                WhereItStands = this.WhereThePlaybackStands,
            });
        _screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
        _screen.Tree.LayOut(PanelWidth, PanelHeight);
        _driven = new ToolsDrivenByWidgetId(_screen, this.Frame);
        playback.WhatAFrameReads = this.WhatTheToolsRead;
    }

    /// <summary>The size the tools' own panel asks for, so a click by ID lands on the widget it names.</summary>
    private static int PanelWidth => 2560;

    private static int PanelHeight => 928;

    /// <summary>
    /// The tools over a host with no recording open yet, whose panel can open each of
    /// <paramref name="recordings"/> by its name. <paramref name="modules"/> are the modules every playback
    /// of them is played by.
    /// </summary>
    internal static ScrubberInTheTools Open(
        Func<NamespacedId, IModule?> modules, Dictionary<string, Replay> recordings)
    {
        var loaded = LoadedTools.Read();
        Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
        var playback = new PlaybackUnderAHost(recording: null, modules);
        try
        {
            return new ScrubberInTheTools(playback, loaded, recordings);
        }
        catch
        {
            playback.Dispose();
            throw;
        }
    }

    /// <summary>The playback the panel drives, for a test that reads the world it holds.</summary>
    internal ReplayScrub Scrub => _playback.Scrub;

    /// <summary>Types <paramref name="text"/> into one of the panel's fields, by widget ID.</summary>
    internal void Type(string id, string text) =>
        this.Drove("ui:type", id, $$"""{"widget":"{{id}}","text":"{{text}}"}""");

    /// <summary>Clicks one of the tools' buttons by widget ID.</summary>
    internal void Click(string id) => this.Drove("ui:click", id, $$"""{"widget":"{{id}}"}""");

    /// <summary>One frame: the tools' own, then the host's.</summary>
    internal void Frame() => _playback.Frame();

    /// <summary>Draws frames until <paramref name="answered"/>, or fails naming what never happened.</summary>
    internal void FramesUntil(Func<bool> answered, string what)
    {
        var giveUpAt = Stopwatch.GetTimestamp() + (Stopwatch.Frequency * SecondsAnAnswerIsGiven);
        while (Stopwatch.GetTimestamp() < giveUpAt)
        {
            this.Frame();
            if (answered())
            {
                return;
            }
        }

        Assert.Fail($"{what} within the time allowed");
    }

    /// <summary>
    /// Holds the run at the tick it has finished, by the tools' own button: a developer scrubbing a
    /// recording holds it, and a held playback plays no tick of its own while a test reads where it stands.
    /// </summary>
    internal void Hold()
    {
        this.Click("economicon.devtools:pause");
        this.FramesUntilTheRunHasAnswered();
    }

    /// <summary>Lets the run go on at the speed it is set to, by the tools' own button.</summary>
    internal void GoOn()
    {
        this.Click("economicon.devtools:resume");
        this.FramesUntilTheRunHasAnswered();
    }

    /// <summary>Draws frames until the run has answered the control the last click queued.</summary>
    internal void FramesUntilTheRunHasAnswered() =>
        this.FramesUntil(() => !_playback.Controls.Waiting, "the run answered the control the click queued");

    /// <summary>Draws frames until the playback stands where its last order sent it.</summary>
    internal void FramesUntilThePlaybackStands() =>
        this.FramesUntil(() => !this.Scrub.Jumping, "the playback carried the order it was given");

    /// <summary>What one of the tools' widgets says now, read off the tree an agent reads.</summary>
    internal string Shown(string id)
    {
        using var tree = JsonDocument.Parse(_driven.Ask("ui:tree"));
        return tree.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            .GetProperty("text")
            .GetString() ?? string.Empty;
    }

    public void Dispose()
    {
        _driven.Dispose();
        _playback.Dispose();
    }

    // One input by widget ID, which must reach the widget: a refusal shows as the step that was refused
    // rather than as an answer that did not move.
    private void Drove(string method, string widget, string arguments)
    {
        using var answer = JsonDocument.Parse(_driven.Ask(method, arguments));
        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("widget").GetString(), Is.EqualTo(widget), method);
            Assert.That(
                answer.RootElement.GetProperty("refusal").GetString(),
                Is.EqualTo("none"),
                method + ' ' + widget);
        });
    }

    // What a game's own program does when the panel asks for a recording by name: find it where it keeps its
    // recordings and open it on the playback its host is running.
    private int OpenTheRecordingNamed(ReadOnlySpan<char> named, Span<char> answer)
    {
        var name = new string(named);
        if (!_recordings.TryGetValue(name, out var recording))
        {
            var why = $"No recording named '{name}' is kept by this program.";
            why.CopyTo(answer);
            return why.Length;
        }

        _playback.Scrub.Open(recording);
        return 0;
    }

    // And what it reads off that playback for the panel, which is what it publishes for exactly this.
    private ScrubbedPlayback WhereThePlaybackStands()
    {
        var scrub = _playback.Scrub;
        var stop = scrub.Stop;
        return new ScrubbedPlayback
        {
            Tick = scrub.Tick,
            LastTick = scrub.LastTick,
            GoingTo = scrub.GoingTo,
            Jumping = scrub.Jumping,
            Stopped = stop?.Reason,
            StoppedAt = stop?.Tick ?? ReplayScrub.BeforeTheFirstTick,
        };
    }

    // The tools' own frame, which is what this host's frame reads: their refresh takes whatever the run
    // answered a control and whatever the playback has played, and the tree is laid out and served where a
    // read by widget ID finds it.
    private void WhatTheToolsRead()
    {
        _ = _screen.Refresh(_playback.Host.Tick);
        _screen.Tree.LayOut(PanelWidth, PanelHeight);
        _driven.ServeTheFrame();
    }
}
