// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools over a game whose world holds something to look at: a table store of a million rows, one live
/// entity in a component of its own, the defs of whatever packs were loaded, and the stand-in mod's own
/// module, which brings a store, a tunable and an inspector view of its own. The host answers the
/// inspector's queries through the world's own writer, bound the way a game's composition code binds it
/// (<see cref="SessionPort"/>), so what these tests drive is the one path a game or a mod has.
/// </summary>
/// <remarks>
/// The run's ticks are counted and not the world's (<see cref="HostOfCountedTicks"/>): the world is advanced
/// once here, before the host is started, and nothing advances it afterwards, so every answer is of that one
/// state. That a query is answered between two ticks of a running world, on the simulation thread alone, is
/// the host's own and is held to it there (<c>tests/Economicon.Host.Tests/GameHostTests.StateQueries.cs</c>).
/// </remarks>
internal sealed class WorldUnderTheTools : IDisposable
{
    // The button that adds a plot of whatever series is standing in the plots' field.
    private const string AddTheTypedPlot = "economicon.devtools:plot-add";

    /// <summary>The table store the inspector pages through, as many rows as the goal names.</summary>
    internal const int RowsOfTheLedger = 1_000_000;

    /// <summary>Ticks enough for every plot of the screen to hold points of its own.</summary>
    private const int TicksWithEveryPlotOpen = 24;

    /// <summary>Frames enough for every plot to have taken its turn over the one channel the run answers on.</summary>
    private const int FramesForEveryPlot = 4 * ToolsScreen.MostPlots;

    /// <summary>
    /// How long one click may wait for its turn over that channel, drawing frames meanwhile. Measured in
    /// time and not in frames: a frame of the tools costs microseconds while the thread that answers wakes
    /// in its own time, so a frame count says nothing about how long the run has had.
    /// </summary>
    private const int MillisecondsAClickMayWaitForItsTurn = 2_000;

    /// <summary>
    /// How long one tick the clock asked for may take to run. Far longer than one takes: the thread that runs it
    /// waits for a processor beside a full check of every project, and two seconds were too few there.
    /// </summary>
    private const int MillisecondsATickMayTakeToRun = 30_000;

    /// <summary>What the world's one entity holds in its component, which the inspector shows.</summary>
    internal const long WhatTheEntityHolds = 7;

    // The interval the host's own schedule paces the run at while it goes on at the speed it starts at.
    private static readonly TimeSpan TheIntervalOfATick = TimeSpan.FromMilliseconds(50);

    /// <summary>What the ledger's first row holds in its first column, so a page shows a value of its own.</summary>
    internal const long WhatTheFirstRowHolds = 11;

    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly Profiler _profiler;

    // The frame thread's own zones, which are not the world's: a host records the stages of a frame in a
    // profiler of the thread that owns it (GameHost.Profiler), and a hitch capture reads them back.
    private readonly Profiler _frameZones = new(TimeProvider.System, CapturedHitches.ZonesAHitch);
    private readonly JobScheduler _jobs;
    private readonly MemoryStream _written = new();
    private readonly HeldClock _clock = new();

    // Whether the run may write an answer now. A real simulation answers between two ticks and takes as long
    // as the answer costs, so a test that needs a query to be in flight while it clicks holds this shut
    // rather than racing the simulation thread.
    private readonly ManualResetEventSlim _answering = new(initialState: true);

    // Whether the run is sitting at that gate now, written by the simulation thread as it reaches it. A test
    // that wants the one state channel busy waits on this and not on the tools' own flag: the tools ask
    // again on the same frame they read an answer, so their flag is set whether or not a query is in flight.
    private int _holdingAnAnswer;
    private readonly bool _plotting;
    private readonly int _extraSystems;
    private readonly GameHost _host;
    private readonly World _world;

    // The six UI control methods over the tools, built on the first ask: a fixture nobody drives that way
    // serves no frame, so the frames the allocation tests here measure cost what a game's own frame costs.
    private ToolsDrivenByWidgetId? _driven;

    // What the simulation thread had allocated when it last answered a query, written by that thread itself
    // (GC.GetAllocatedBytesForCurrentThread counts the thread that calls it). The tools' frame asks the run
    // and the run answers here, so this is the second thread one frame of them runs on.
    private long _bytesWhenTheRunLastAnswered;
    private long _answersTheRunHasWritten;

    private readonly LoadedTools _loaded = null!;

    private WorldUnderTheTools(
        bool answersQueries = true,
        bool plotting = false,
        int extraSystems = 0,
        ScrubbingStandIn? scrubbing = null,
        params string[] mods)
    {
        this.Playback = scrubbing;
        _plotting = plotting;
        _extraSystems = extraSystems;
        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8);
        _profiler = new Profiler(TimeProvider.System, capacity: 8);
        _jobs = new JobScheduler(1);
        try
        {
            var loaded = LoadedTools.Read(mods);
            Assert.That(loaded.Load.Errors, Is.Empty, loaded.Faults());
            _loaded = loaded;
            _world = TheWorldOf(loaded);

            // One tick, so the entity the world's own system spawns is live and in the component: the
            // inspector reads what a world holds, never what a tick is in the middle of changing.
            _world.Advance();
            _host = TheHostOver(_world, answersQueries);
            this.Queries = new StateQueries(_host);
            this.Screen = new ToolsScreen(
                loaded.Screens,
                loaded.Themes,
                new TimeControls(_host),
                new ConsoleOfKnownLines().Run,
                new ListedTunables().Change,
                this.Queries,
                inTheBackground: work => work(),
                scrubbing: scrubbing?.Scrubbing);
            this.Screen.Open(LoadedTools.Face, LoadedTools.PixelSize);
            this.Screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Reads the tools' pack into the same libraries again and puts the screen built out of it on view, which
    /// is what a saved layout file does to open tools in mod-development mode. The build runs here rather than
    /// on a thread of the pool, so nothing is waited for.
    /// </summary>
    internal void TheLayoutIsReadAgain()
    {
        var before = this.Screen.Tree;
        Assert.That(_loaded.ReadAgain().Errors, Is.Empty, "the layout read again");
        Assert.That(this.Screen.BuildItAgain(LoadedTools.Face, LoadedTools.PixelSize), Is.True, "the build ran");
        Assert.That(this.Screen.PutOnViewWhatWasBuiltAgain(), Is.True, "and one frame put it on view");
        Assert.That(this.Screen.Tree, Is.Not.SameAs(before), "another tree is on view");
        this.Screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
    }

    /// <summary>The store the inspector pages through, by the ID its module registered it under.</summary>
    internal static string Ledger => "testinspect:ledger";

    /// <summary>The component the world's one entity is in.</summary>
    internal static string Coin => "testinspect:coin";

    /// <summary>The one entity the world holds, as a state query names it.</summary>
    internal static string TheEntity => "0#1";

    /// <summary>The tools' screen itself, open and laid out.</summary>
    internal ToolsScreen Screen { get; } = null!;

    /// <summary>The inspector's own way of asking the run, which a test reads the refusals off.</summary>
    internal StateQueries Queries { get; } = null!;

    /// <summary>
    /// The playback the tools' scrubber panel is open over, where a test gave them one: the test moves it
    /// wherever it needs it, as a game's own playback moves under them.
    /// </summary>
    internal ScrubbingStandIn? Playback { get; }

    /// <summary>How many systems the world's modules brought, which a tick runs and times every one of.</summary>
    internal int SystemCount => _world.SystemCount;

    /// <summary>
    /// What the simulation thread had allocated when it last answered one of the tools' queries. A frame of
    /// the tools runs on two threads - the one that draws and the one that answers - so an allocation test
    /// of a frame reads this as its other threads (<c>Allocation.MeasureEveryThread</c>).
    /// </summary>
    internal long BytesWhenTheRunLastAnswered => Volatile.Read(ref _bytesWhenTheRunLastAnswered);

    /// <summary>How many queries the run has answered, which is what the bytes above are divided by.</summary>
    internal long AnswersTheRunHasWritten => Volatile.Read(ref _answersTheRunHasWritten);

    /// <summary>
    /// Arms a hitch capture over the run, as a development build does when it composes the tools: frames
    /// over <paramref name="budget"/> keep the zones they were in and the profiler lists them.
    /// </summary>
    internal CapturedHitches CaptureHitchesOver(TimeSpan budget) => _host.CaptureHitchesOver(budget);

    /// <summary>
    /// How many systems a module of its own brings to the world the profiler is measured over, which with
    /// the engine's own and the stand-in mod's is the world of 200 systems the goal names
    /// (work/m5-inspector-profiler/goal.md, <i>Performance</i>).
    /// </summary>
    internal const int SystemsOfTheProfiledWorld = 200;

    /// <summary>The module that brings those systems, which a test reads the profiler's grouping by.</summary>
    internal static string TheProfiledModule => "testprofile:module";

    /// <summary>The tools with nothing loaded beside their own pack.</summary>
    internal static WorldUnderTheTools Started() => new();

    /// <summary>
    /// The same over a world of <see cref="SystemsOfTheProfiledWorld"/> systems, which is what the profiler
    /// is driven and measured over.
    /// </summary>
    internal static WorldUnderTheTools StartedProfiling() => new(extraSystems: SystemsOfTheProfiledWorld);

    /// <summary>
    /// The same over a world that holds a metric series for every plot the tools can open, the stand-in
    /// mod's own among them, and whose ticks a test runs on with <see cref="RunTicks"/>.
    /// </summary>
    internal static WorldUnderTheTools StartedPlotting() => new(plotting: true);

    /// <summary>
    /// The same over a world that holds both: a metric series for every plot the tools can open and the
    /// systems of the profiled world, which is every tool of the screen with something of its own to show.
    /// </summary>
    internal static WorldUnderTheTools StartedWithEveryToolToFill() =>
        new(plotting: true, extraSystems: SystemsOfTheProfiledWorld);

    /// <summary>
    /// The same over a world with a playback of a recording behind the scrubber panel, which a test moves
    /// to another tick to see the other three tools follow it. The world itself stands where it is: what a
    /// jump changes for the tools is that whatever they show of the world is of a tick it has left, and this
    /// says so without a recording to play (work/m5-replay-scrubber/plan.json, T5).
    /// </summary>
    internal static WorldUnderTheTools StartedScrubbing(bool plotting = false, int extraSystems = 0) =>
        new(plotting: plotting, extraSystems: extraSystems, scrubbing: new ScrubbingStandIn());

    /// <summary>
    /// The same with <paramref name="pages"/> pages of systems of its own, so a click that asks the profiler
    /// for the next page has one to go to every time.
    /// </summary>
    /// <param name="pages">How many whole pages of systems the world holds beside the engine's own.</param>
    internal static WorldUnderTheTools StartedWithPagesOfSystems(int pages) =>
        new(plotting: true, extraSystems: pages * StateQueries.RowsAPage);

    /// <summary>The same, with <paramref name="mods"/> loaded after the tools' own pack.</summary>
    internal static WorldUnderTheTools StartedWith(params string[] mods) => new(mods: mods);

    /// <summary>
    /// The same game with no state writer bound to its session, which is a game whose composition code gave
    /// the tools no way into its world: the inspector then shows nothing, having no other way in.
    /// </summary>
    internal static WorldUnderTheTools StartedAnsweringNoQuery() => new(answersQueries: false);

    /// <summary>
    /// Clicks one of the tools' widgets by its ID and draws frames until the run has answered whatever the
    /// click asked it for, which is what a game's own frames do while a developer waits.
    /// </summary>
    /// <param name="id">The <c>pack:name</c> of the widget to click.</param>
    internal void ClickAndWaitForTheAnswer(string id)
    {
        Assert.That(
            this.Screen.ClickAndGiveWhatIsBound(id, atMilliseconds: 0),
            Is.EqualTo(InputRefusal.None),
            id);
        this.FramesUntilTheRunHasAnswered();
    }

    /// <summary>
    /// Draws frames until the run has answered whatever the last click asked it for, which is what a game's
    /// own frames do while a developer waits. At least one frame, whether or not the run was asked anything:
    /// a click the tools refused on the spot has its reason written into their widgets by the same refresh
    /// an answer is.
    /// </summary>
    internal void FramesUntilTheRunHasAnswered()
    {
        for (var frame = 0; frame < 1_000; frame++)
        {
            var waiting = this.Queries.Waiting;
            this.Frame();

            // The frame whose refresh read the answer is the one that laid the moved listings out, and so
            // the one whose cost says what showing a page of a store took.
            if (waiting && !this.Queries.Waiting)
            {
                this.TheFrameTheAnswerArrivedOn = this.WhatTheFrameCost();
            }

            if (!this.Queries.Waiting)
            {
                break;
            }
        }

        Assert.That(this.Queries.Waiting, Is.False, "the run answered nothing in a thousand frames");
    }

    /// <summary>Clicks one of the tools' widgets by its ID, as a developer would, asking nothing of the run.</summary>
    /// <param name="id">The <c>pack:name</c> of the widget to click.</param>
    internal void Click(string id) => Assert.That(
        this.Screen.ClickAndGiveWhatIsBound(id, atMilliseconds: 0), Is.EqualTo(InputRefusal.None), id);

    /// <summary>
    /// Leaves the run where a game's simulation is busy answering: frames are drawn until the thread that
    /// writes an answer is caught holding one, so the one state channel stays busy for whatever the tools
    /// are asked next. Let go by <see cref="LetTheRunAnswer"/>, which the fixture also does as it goes down.
    /// </summary>
    internal void HoldTheRunWithAQueryInFlight()
    {
        _answering.Reset();
        Assert.That(
            this.FramesUntil(() => Volatile.Read(ref _holdingAnAnswer) != 0),
            Is.True,
            "the run was caught with a query of the tools' it has not answered");
    }

    /// <summary>Draws frames until one of the tools has asked the run and is waiting for the answer.</summary>
    internal void FramesUntilAQueryIsInFlight() => Assert.That(
        this.FramesUntil(() => this.Queries.Waiting),
        Is.True,
        "a tool asked the run and is waiting for the answer");

    /// <summary>
    /// Lets the run write the answer it is holding and waits until it has written it. Waited on and not left
    /// to the next frames: the simulation thread wakes in its own time, and a test that went on drawing
    /// frames meanwhile would read what it holds before the run had had any time at all.
    /// </summary>
    internal void LetTheRunAnswer()
    {
        var written = this.AnswersTheRunHasWritten;
        _answering.Set();
        Assert.That(
            SpinWait.SpinUntil(
                () => this.AnswersTheRunHasWritten > written, MillisecondsAClickMayWaitForItsTurn),
            Is.True,
            "the run wrote the answer it was holding");
    }

    /// <summary>
    /// Draws frames until the one state channel carries no refusal, and answers the refusal it carries then,
    /// which is null where an answer took the last one with it.
    /// </summary>
    internal string? FramesUntilTheChannelHasNoRefusal()
    {
        _ = this.FramesUntil(() => this.Queries.Refusal is null);
        return this.Queries.Refusal;
    }

    /// <summary>
    /// Adds a plot of every series the world holds, which leaves every one of them asking the run for its
    /// newest page again on every frame and so makes the one state channel busy for whatever a developer
    /// clicks next. The points themselves take ticks (<see cref="RunTicks"/>); a plot polls without them.
    /// </summary>
    internal void AddAPlotOfEverySeries()
    {
        for (var plot = 1; plot <= ToolsScreen.MostPlots; plot++)
        {
            this.TypeTheSeries(CountingModule.Series(plot));
            this.Click(AddTheTypedPlot);
        }

        this.Frames(2);
    }

    /// <summary>
    /// Runs the ticks and draws the frames that fill every open plot with points of its own, which is what a
    /// developer watching them has done before the frames anyone measures.
    /// </summary>
    internal void FillEveryPlot()
    {
        this.RunTicks(TicksWithEveryPlotOpen);
        this.Frames(FramesForEveryPlot);
    }

    /// <summary>
    /// Clicks <paramref name="id"/> <paramref name="clicks"/> times, answering what <paramref name="shows"/>
    /// showed after each of them. Each click is waited out by what it changed on the screen and not by the
    /// channel falling idle, because with a plot open the channel never does
    /// (<see cref="FramesUntilTheRunHasAnswered"/> would wait for ever).
    /// </summary>
    /// <param name="id">The <c>pack:name</c> of the widget to click.</param>
    /// <param name="shows">The <c>pack:name</c> of the text widget whose answer each click moves.</param>
    /// <param name="clicks">How many times to click it.</param>
    internal string[] ClickedOverAndOver(string id, string shows, int clicks)
    {
        var showed = new string[clicks];
        for (var click = 0; click < clicks; click++)
        {
            showed[click] = this.ClickAndWaitForWhatItShowsMoves(id, shows);
        }

        return showed;
    }

    /// <summary>
    /// Draws frames until what <paramref name="shows"/> shows is no longer <paramref name="before"/>, and
    /// answers what it shows then. A click the channel has no room for yet is what these tests are of, so
    /// the wait is generous: it is bounded only so a dropped click fails a test rather than hanging it.
    /// </summary>
    /// <param name="shows">The <c>pack:name</c> of the text widget to watch.</param>
    /// <param name="before">What it showed before, which it is waited on to move off.</param>
    internal string FramesUntilWhatItShowsMoves(string shows, string before)
    {
        _ = this.FramesUntil(
            () => !string.Equals(this.WhatItShows(shows), before, StringComparison.Ordinal));
        return this.WhatItShows(shows);
    }

    // Frames drawn until what the test is waiting for has happened, or until the run has had the time any of
    // these waits gives it. Answers whether it happened.
    private bool FramesUntil(Func<bool> happened)
    {
        this.Frame();
        return happened() || SpinWait.SpinUntil(
            () =>
            {
                this.Frame();
                return happened();
            },
            MillisecondsAClickMayWaitForItsTurn);
    }

    /// <summary>
    /// Clicks <paramref name="id"/> and draws frames until what <paramref name="shows"/> shows has moved,
    /// answering what it shows then. Unlike <see cref="ClickAndWaitForTheAnswer"/> this waits on the screen
    /// and not on the channel falling idle, which is what a click made with a plot open has to do.
    /// </summary>
    /// <param name="id">The <c>pack:name</c> of the widget to click.</param>
    /// <param name="shows">The <c>pack:name</c> of the text widget the click moves.</param>
    internal string ClickAndWaitForWhatItShowsMoves(string id, string shows)
    {
        var before = this.WhatItShows(shows);
        this.Click(id);
        var after = this.FramesUntilWhatItShowsMoves(shows, before);
        Assert.That(after, Is.Not.EqualTo(before), $"the click on '{id}' moved what '{shows}' shows");
        return after;
    }

    /// <summary>Draws <paramref name="frames"/> frames of the tools with the run standing where it is.</summary>
    /// <param name="frames">How many frames.</param>
    internal void Frames(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            this.Frame();
        }
    }

    /// <summary>Types <paramref name="series"/> into the plots' own field, as a developer would.</summary>
    /// <param name="series">The <c>pack:name</c> of a metric series.</param>
    internal void TypeTheSeries(string series)
    {
        var field = this.Screen.Tree.WidgetOf("economicon.devtools:plot-series");
        Assert.That(field, Is.Not.EqualTo(WidgetTree.NoWidget));
        _ = this.Screen.Tree.StateOf<TextFieldWidget>(field).Editable.Show(series);
    }

    /// <summary>How many points plot <paramref name="plot"/> holds, counted from 1.</summary>
    /// <param name="plot">Which plot, from 1 as the pack declares them.</param>
    internal int PointsOfPlot(int plot) => ThePlot(plot).PointsHeld;

    /// <summary>The ticks of the points plot <paramref name="plot"/> holds, oldest first.</summary>
    /// <param name="plot">Which plot, from 1.</param>
    internal long[] TicksOfPlot(int plot) => Array.ConvertAll(ThePointsOfPlot(plot), point => point.Tick);

    /// <summary>The values of the points plot <paramref name="plot"/> holds, oldest first.</summary>
    /// <param name="plot">Which plot, from 1.</param>
    internal double[] ValuesOfPlot(int plot) => Array.ConvertAll(ThePointsOfPlot(plot), point => point.Value);

    /// <summary>
    /// The lowest and highest value of the points plot <paramref name="plot"/> hands its chart to draw,
    /// which is the range the chart's value axis is laid out over, so a held point outside it would be drawn
    /// outside the plot.
    /// </summary>
    /// <param name="plot">Which plot, from 1.</param>
    internal (double Lowest, double Highest) TheRangeDrawnByPlot(int plot)
    {
        var series = ThePlot(plot);
        var reduced = new ChartPoint[2 * series.PlotColumns];
        var drawn = series.Reduce(reduced);
        var lowest = double.MaxValue;
        var highest = double.MinValue;
        for (var point = 0; point < drawn; point++)
        {
            lowest = double.Min(lowest, reduced[point].Value);
            highest = double.Max(highest, reduced[point].Value);
        }

        return (lowest, highest);
    }

    /// <summary>Types <paramref name="query"/> into the inspector's own field, as a developer would.</summary>
    internal void TypeTheQuery(string query)
    {
        var field = this.Screen.Tree.WidgetOf("economicon.devtools:inspector-query");
        Assert.That(field, Is.Not.EqualTo(WidgetTree.NoWidget));
        _ = this.Screen.Tree.StateOf<TextFieldWidget>(field).Editable.Show(query);
    }

    /// <summary>What one of the tools' text widgets is showing, by its ID.</summary>
    internal string WhatItShows(string id)
    {
        var widget = this.Screen.Tree.WidgetOf(id);
        Assert.That(widget, Is.Not.EqualTo(WidgetTree.NoWidget), id);
        return this.Screen.Tree.StateOf<TextWidget>(widget).Text;
    }

    /// <summary>What one of its text widgets laid out, which says how much of it was drawn.</summary>
    internal LaidOutText WhatItLaidOut(string id) =>
        this.Screen.Tree.StateOf<TextWidget>(this.Screen.Tree.WidgetOf(id)).LaidOut;

    /// <summary>
    /// What the frame the last answer arrived on cost the interface: the widgets its layout laid out again
    /// and the glyph runs it built again, which is what grows with the rows a page shows.
    /// </summary>
    internal (int WidgetsLaidOut, int GlyphRunsRebuilt) TheFrameTheAnswerArrivedOn { get; private set; }

    // The chart series one plot draws into, by the chart widget the tools' pack declared for it.
    private ChartSeries ThePlot(int plot)
    {
        var widget = this.Screen.Tree.WidgetOf(
            string.Create(CultureInfo.InvariantCulture, $"economicon.devtools:plot-{plot}"));
        Assert.That(
            widget,
            Is.Not.EqualTo(WidgetTree.NoWidget),
            string.Create(CultureInfo.InvariantCulture, $"plot {plot}"));
        return this.Screen.Tree.StateOf<LineChartWidget>(widget).SeriesAt(0);
    }

    private ChartPoint[] ThePointsOfPlot(int plot)
    {
        var series = ThePlot(plot);
        var points = new ChartPoint[series.PointsHeld];
        _ = series.CopyPointsTo(points);
        return points;
    }

    // What this frame cost, as a host's own frame report carries it (UiFrameReport). The focused widget and
    // the hit tests are of the click, not of the page, so the two counts that grow with rows are what a test
    // of the paging compares.
    private (int WidgetsLaidOut, int GlyphRunsRebuilt) WhatTheFrameCost()
    {
        var report = UiFrameReport.Of(
            this.Screen.Tree,
            new Render.PassReport(Render.RenderPass.Ui, DrawCalls: 0, Batches: 0, SpritesDrawn: 0));
        return (report.WidgetsLaidOut, report.GlyphRunsRebuilt);
    }

    /// <summary>
    /// Runs <paramref name="ticks"/> ticks of the world, drawing a frame of the tools between each pair of
    /// them, which is what a developer watching a plot fill is doing. The clock is the test's, so no tick
    /// runs unasked.
    /// </summary>
    /// <param name="ticks">How many ticks to run.</param>
    internal void RunTicks(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            var ran = _host.Tick;
            _clock.Add(TheIntervalOfATick);
            _clock.Settle();
            Assert.That(
                SpinWait.SpinUntil(() => _host.Tick > ran, MillisecondsATickMayTakeToRun),
                Is.True,
                "the run took a tick the clock asked for");
            this.Frame();
        }
    }

    /// <summary>One frame of the tools: the run's answers read and the screen laid out again.</summary>
    internal void Frame()
    {
        _ = this.Screen.Refresh(_host.Tick);
        this.Screen.Tree.LayOut(ToolsOverTheControlApi.PanelWidth, ToolsOverTheControlApi.PanelHeight);
        _driven?.ServeTheFrame();
        _host.NextFrame(default);
    }

    /// <summary>
    /// Asks one of the UI control methods about these tools and answers the JSON it wrote, which is how an
    /// agent reads and drives them with no window: the first ask wires the methods up over this fixture's
    /// own frames.
    /// </summary>
    /// <param name="method">The method's name, as <c>econ call</c> spells it.</param>
    /// <param name="arguments">The arguments object's JSON, or null where the method takes none.</param>
    internal string AskByWidgetId(string method, string? arguments = null)
    {
        _driven ??= new ToolsDrivenByWidgetId(this.Screen, this.Frame);
        return _driven.Ask(method, arguments);
    }

    public void Dispose()
    {
        // Before the host: a run held mid-answer would never see the stop it is asked for.
        _answering.Set();
        _driven?.Dispose();
        _host?.Dispose();
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
        _answering.Dispose();
    }

    // The host the tools open over, with the world bound to it the way a game's composition code binds it:
    // its own writer answers a query, and the tick it reports is the world's. A held clock, so no tick runs
    // unasked and every answer is of the boundary the world was left at.
    private GameHost TheHostOver(World world, bool answersQueries)
    {
        var host = new GameHost(
            _log,
            new Render.RendererSettings(2, 1, Render.RendererSettings.DefaultUploadBytesPerFrame),
            ToolsOverTheControlApi.PanelWidth,
            ToolsOverTheControlApi.PanelHeight)
        {
            Profiler = _frameZones,
        };
        try
        {
            host.StartSimulation(
                1,
                4,
                1,
                _ => new SessionPort(
                    () => { world.Advance(); return true; },
                    static (_, _, _) => 0,
                    () => world.Tick,
                    static () => 0ul,
                    writeState: answersQueries ? WriteWhatTheWorldHolds : null),
                _clock);
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }

        // The world's state as the host asks for it, on the simulation thread. The one call GC gives for a
        // thread's own count has to be made on that thread, so the reading is taken here, where the run
        // answers, and it allocates nothing itself.
        void WriteWhatTheWorldHolds(StateQuery query, StatePage page, Stream output)
        {
            // Read and not waited on where nothing is holding the answers: waiting on a set event allocates
            // nothing, but the allocation tests here count every byte this thread takes.
            if (!_answering.IsSet)
            {
                Volatile.Write(ref _holdingAnAnswer, 1);
                _answering.Wait();
                Volatile.Write(ref _holdingAnAnswer, 0);
            }

            WorldStateJson.Write(world, query, page, output);
            Volatile.Write(ref _answersTheRunHasWritten, _answersTheRunHasWritten + 1);
            Volatile.Write(ref _bytesWhenTheRunLastAnswered, GC.GetAllocatedBytesForCurrentThread());
        }
    }

    // A module bringing as many systems as the profiled world needs beyond the ones the engine, the test's
    // own module and the stand-in mod already bring. Each does nothing: what the profiler is measured over is
    // how many systems a tick times and the panel lists, not what they do.
    private static RegisteringModule TheModuleOfManySystems(int systems) =>
        new RegisteringModule(TheProfiledModule, builder =>
        {
            for (var step = 0; step < systems; step++)
            {
                builder.AddSystem(
                    new SystemDeclaration(
                        new NamespacedId(string.Create(CultureInfo.InvariantCulture, $"testprofile:step-{step}")),
                        SystemPhase.Update,
                        new ContextSystem(static (in SystemContext _) => { })));
            }
        });

    // The world the tools look at: the big table, the component its one entity is in, and a system that
    // fills both on the first tick, which is how anything reaches a store that checks its access.
    private World TheWorldOf(LoadedTools loaded)
    {
        TableStore ledger = null!;
        Component<long> coin = null!;
        var module = new RegisteringModule("testinspect:module", builder =>
        {
            ledger = builder.AddTableStore(new NamespacedId(Ledger), RowsOfTheLedger, typeof(long), typeof(long));
            coin = builder.AddComponent<long>(new NamespacedId(Coin));
            var shape = builder.AddArchetype(coin);
            builder.AddSystem(
                new SystemDeclaration(
                    new NamespacedId("testinspect:fill"),
                    SystemPhase.Update,
                    new ContextSystem((in SystemContext context) =>
                    {
                        if (context.Tick > 0)
                        {
                            return;
                        }

                        ledger.Write<long>(0)[0] = WhatTheFirstRowHolds;
                        context.Spawn(shape).Set(coin, WhatTheEntityHolds);
                    }))
                {
                    Writes = [new NamespacedId(Ledger), new NamespacedId(Coin)],
                });
        });

        List<IModule> modules = [module, new TestMod.CatalogueModule()];
        if (_plotting)
        {
            modules.Add(new TestMod.StockroomModule());
            modules.Add(new CountingModule());
        }

        if (_extraSystems > 0)
        {
            modules.Add(TheModuleOfManySystems(_extraSystems));
        }

        return new WorldBuilder([.. modules])
        {
            Seed = new WorldSeed(20_261_225),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = _profiler,
            Jobs = _jobs,
            Defs = loaded.Load.Database ?? Content.DefDatabase.None(),
            ChunkSize = 16,
            MaximumLiveEntityIds = 64,
            TimedTickCapacity = 8,
        }.Build();
    }
}
