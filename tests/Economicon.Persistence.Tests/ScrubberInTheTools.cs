// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.DevTools.Tests;
using Economicon.Sim;
using Economicon.UI;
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

    /// <summary>And what its own thread failed a jump with.</summary>
    internal const string Failure = "economicon.devtools:scrub-failure";

    /// <summary>The time strip, which says where the run the playback is stands.</summary>
    internal const string TimeState = "economicon.devtools:time-state";

    /// <summary>The field the tunable to change is named in.</summary>
    internal const string TunableName = "economicon.devtools:tunable-name";

    /// <summary>The field its new value is typed into.</summary>
    internal const string TunableValue = "economicon.devtools:tunable-value";

    /// <summary>The button that submits that change, which a playback takes none of.</summary>
    internal const string SetTheTunable = "economicon.devtools:tunable-set";

    /// <summary>What the last change was answered with, the reason a refused one was refused for.</summary>
    internal const string TunablesAnswer = "economicon.devtools:tunables-answer";

    /// <summary>The field a state query is typed into.</summary>
    internal const string Query = "economicon.devtools:inspector-query";

    /// <summary>The button that asks the run for whatever the field names.</summary>
    internal const string OpenTheQuery = "economicon.devtools:inspector-open";

    /// <summary>The button that asks what the world holds, which is every store and def of it.</summary>
    internal const string WhatItHolds = "economicon.devtools:inspector-what-it-holds";

    /// <summary>Which tick boundary the state the inspector shows came from.</summary>
    internal const string InspectorState = "economicon.devtools:inspector-state";

    /// <summary>A page of the chosen store's rows.</summary>
    internal const string InspectorRows = "economicon.devtools:inspector-rows";

    /// <summary>Every store and def the world holds.</summary>
    internal const string InspectorStores = "economicon.devtools:inspector-stores";

    /// <summary>The field a metric series is typed into.</summary>
    internal const string PlotSeries = "economicon.devtools:plot-series";

    /// <summary>The button that adds a plot of that series.</summary>
    internal const string AddThePlot = "economicon.devtools:plot-add";

    /// <summary>The button that asks the run which systems it runs and what they cost.</summary>
    internal const string ProfileTheSystems = "economicon.devtools:profiler-systems-button";

    /// <summary>Which tick boundary the systems the profiler shows came from.</summary>
    internal const string ProfilerState = "economicon.devtools:profiler-state";

    /// <summary>The world's systems under the module that brought each.</summary>
    internal const string ProfilerSystems = "economicon.devtools:profiler-systems";

    /// <summary>What the inspector's own state line starts with once the run has answered it.</summary>
    internal const string ShowingTheWorld = "Showing the world at tick ";

    /// <summary>What the profiler's own state line starts with once the run has answered it.</summary>
    internal const string SystemsOfTheWorld = "Systems of the world at tick ";

    /// <summary>How long a step the tools asked for is given before the test says the run never answered.</summary>
    private const long SecondsAnAnswerIsGiven = 60;

    private readonly PlaybackUnderAHost _playback;
    private readonly ListedTunables _tunables = new();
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
            _tunables.Change,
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

    /// <summary>
    /// The tunables this program lets the tools change, which is what a game's own program hands in: a
    /// playback takes none of those changes, and this says whether one was ever submitted.
    /// </summary>
    internal ListedTunables Tunables => _tunables;

    /// <summary>Types <paramref name="text"/> into one of the panel's fields, by widget ID.</summary>
    internal void Type(string id, string text) =>
        this.Drove("ui:type", id, $$"""{"widget":"{{id}}","text":"{{text}}"}""");

    /// <summary>Clicks one of the tools' buttons by widget ID.</summary>
    internal void Click(string id) => this.Drove("ui:click", id, $$"""{"widget":"{{id}}"}""");

    /// <summary>Gives the keyboard to one of the panel's fields by widget ID.</summary>
    internal void Focus(string id) => this.Drove("ui:focus", id, $$"""{"widget":"{{id}}"}""");

    /// <summary>
    /// Fires one editing action at whatever holds the keyboard, which is what a key bound to it does, and
    /// answers the widget that answered it. This is how an agent with no keyboard corrects a field.
    /// </summary>
    internal string? Edit(string action)
    {
        using var answer = JsonDocument.Parse(_driven.Ask("ui:edit", $$"""{"action":"{{action}}"}"""));
        return answer.RootElement.GetProperty("widget").GetString();
    }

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

    /// <summary>
    /// Types <paramref name="query"/> into the inspector's field and asks the run for it, then draws frames
    /// until it has answered, which is what a developer who has clicked Open waits for.
    /// </summary>
    internal void Inspect(string query)
    {
        this.Type(Query, query);
        this.Click(OpenTheQuery);
        this.FramesUntil(
            () => this.Shown(InspectorState).StartsWith(ShowingTheWorld, StringComparison.Ordinal),
            $"the inspector showed what the run answered for '{query}'");
    }

    /// <summary>
    /// Draws frames until the inspector shows a world other than the one <paramref name="was"/> says, which
    /// is the tools following the playback somewhere else. A jump nothing followed leaves that line standing
    /// and fails here.
    /// </summary>
    internal void FramesUntilTheInspectorShowsAnotherWorld(string was) =>
        this.FramesUntil(
            () => this.Shown(InspectorState).StartsWith(ShowingTheWorld, StringComparison.Ordinal)
                && !string.Equals(this.Shown(InspectorState), was, StringComparison.Ordinal),
            "the inspector showed the world the playback now holds");

    /// <summary>The same for the profiler's systems, which are of a world and of a tick as the state is.</summary>
    internal void FramesUntilTheProfilerShowsAnotherWorld(string was) =>
        this.FramesUntil(
            () => this.Shown(ProfilerState).StartsWith(SystemsOfTheWorld, StringComparison.Ordinal)
                && !string.Equals(this.Shown(ProfilerState), was, StringComparison.Ordinal),
            "the profiler showed the systems of the world the playback now holds");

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

    /// <summary>
    /// The ticks the points of plot <paramref name="plot"/> are drawn at, read off the chart widget the
    /// tools' own pack declared for it: a chart's points are not text and so are not in the widget tree,
    /// which is how every other test of the plots reads them too (<c>WorldUnderTheTools.TicksOfPlot</c>).
    /// </summary>
    internal long[] TicksOfPlot(int plot)
    {
        var widget = _screen.Tree.WidgetOf($"economicon.devtools:plot-{plot}");
        var series = _screen.Tree.StateOf<LineChartWidget>(widget).SeriesAt(0);
        var points = new ChartPoint[series.PointsHeld];
        _ = series.CopyPointsTo(points);
        return Array.ConvertAll(points, point => point.Tick);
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
            OrdersCarried = scrub.OrdersCarried,
            Stopped = stop?.Reason,
            StoppedAt = stop?.Tick ?? ReplayScrub.BeforeTheFirstTick,
            Failure = scrub.WhyItFailed,
            TakesNoCommand = ReplayScrub.TakesNoCommand,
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
