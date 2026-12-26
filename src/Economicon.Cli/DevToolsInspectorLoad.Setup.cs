// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// Everything the scene does before its first measured frame: the world the tools inspect built and playing,
/// the views opened, the tools opened on their own key, the inspector pointed at the million-row store, the
/// profiler asked for the world's systems, all thirty-two plots added, and the setup frames that wait for
/// every one of them to be answered and fill the glyph atlas.
/// </summary>
internal sealed partial class DevToolsInspectorLoad
{
    // The most quads and glyphs one frame of this scene puts on the GPU: the table's own, and the tools' on
    // top of them.
    private static int SpritesAFrame(TableLoadSize size) =>
        DrawnTableLoad.SpritesFor(size) + MostToolsQuads + MostToolsGlyphs;

    // No tunable is driven by this scene, and a game whose modules registered none answers exactly this way.
    private static int NoTunableIsChanged(ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer)
    {
        _ = tunable;
        _ = value;
        return Written("this scene registers no tunables.", answer);
    }

    // The console is not what this scene measures - the console row does that - so its one answer is a line
    // this type already holds and running one allocates nothing.
    private static ConsoleRun AnswerEveryLine => (_, answer) => Written("nothing is asked of this console.", answer);

    // One answer written where the tools asked for it, cut to the room they gave.
    private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
    {
        var written = shown[..Math.Min(shown.Length, answer.Length)];
        written.CopyTo(answer);
        return written.Length;
    }

    // Everything between a built host and the first frame a caller runs.
    private void StartTheFrames()
    {
        HostStart.CarryTheRectangleTexelToTheGpu(_host, _size.AreaWidth, _size.AreaHeight);
        _host.InputStep = TakeTheFramesInput;
        _host.OpenView(TableViewId, DrawTheTable);
        _host.OpenView(ToolsViewId, DrawTheTools);
        PlayTheInspectedWorld();
        ToolsOverAHost.OpenOnTheirOwnKey(_host, _screen, RunTick);
        AskTheInspectorForTheStore();
        AskTheProfilerForTheSystems();
        AddEveryPlot();
        FillTheAtlas();
        ReadWhatAMetricSeriesCosts();
    }

    // The world the tools inspect, playing at the host's fastest rate: the state writer is the engine's own
    // bound to this world, which is what lets the three panels ask anything of it at all
    // (SessionPort.WriteState).
    private void PlayTheInspectedWorld()
    {
        _host.StartSimulation(Workers, OrderCapacity, OrderPayloadBytes, jobs => TheWorldAndItsSession(jobs));
        HostStart.Until(() => _host.Tick > _firstPlayedTick);
        _host.QueueSpeed(SessionRate);
        HostStart.Until(() => _host.TryReadSpeed(out _, out _));
    }

    private SessionPort TheWorldAndItsSession(JobScheduler jobs)
    {
        _world = new WorldBuilder([_inspected, new ScheduleLoadModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8, jobs.ThreadCount),
            Jobs = jobs,

            // One row of the store is written a tick and no system splits its work, so the chunk size only
            // has to be a legal one.
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,

            // The profiler view reads the latest, middle and worst tick of every system, so the world keeps
            // the times of that many ticks (WorldStateJson.WriteTheSystems).
            TimedTickCapacity = TimedTicks,
        }.Build();
        _firstPlayedTick = _world.Tick;
        var session = OnePlayerSession.Over(_world, null);
        return new SessionPort(
            session.TryAdvance,
            session.Submit,
            () => session.Tick,
            _world.StateHashNow,
            writeState: (query, page, output) => WorldStateJson.Write(_world, query, page, output, null));
    }

    // The inspector pointed at the store the budget names, typed into its own field and opened with its own
    // button, which is what a developer and an agent both do.
    private void AskTheInspectorForTheStore()
    {
        PutInTheField(InspectorQuery, InspectedWorld.StoreId.ToString());
        Clicked(InspectorOpen);
        RunUntil(
            () => InspectorShowsAPage,
            () => $"the inspector was never answered a page of the store: it says '{InspectorPageLine}'");
    }

    private void AskTheProfilerForTheSystems()
    {
        Clicked(ProfilerSystemsButton);
        RunUntil(
            () => SystemsTheProfilerShows > 0,
            () => "the profiler was never answered the world's systems");
    }

    // Every plot the tools hold, each on a series of the inspected world: the name typed into the plots' own
    // field and the add button clicked, as a developer adds one.
    private void AddEveryPlot()
    {
        for (var series = 0; series < InspectedWorld.SeriesCount; series++)
        {
            PutInTheField(PlotSeries, InspectedWorld.SeriesName(series));
            Clicked(PlotAdd);
        }

        RunUntil(
            () => PlotsHoldingPoints == InspectedWorld.SeriesCount,
            () => FormattableString.Invariant(
                $"the run answered {PlotsHoldingPoints} of the {InspectedWorld.SeriesCount} plots, at tick {_host.Tick}; the plots say '{TextOf(PlotsPlotted)}' and '{TextOf(PlotsAnswer)}'"));
    }

    // The goal's second budget, read before the first measured frame: what one metric series costs in memory
    // over a thousand ticks and over a million (work/m5-inspector-profiler/goal.md, Performance). It belongs
    // to this scene's report because it is the other half of the budget the tools are held to, and it is
    // read here because a million ticks of a sampler is not a thing a measured frame may do.
    private void ReadWhatAMetricSeriesCosts()
    {
        _seriesBytesOverAShortRun = MetricSeriesMemory.BytesOverTicks(MetricSeriesMemory.ShortRunTicks);
        _seriesBytesOverALongRun = MetricSeriesMemory.BytesOverTicks(MetricSeriesMemory.LongRunTicks);
    }

    // One of the tools' entry fields set to a value, in place of whatever it held, which is the engine's own
    // way of putting a value in a field (EditableText.Show) and what a developer's select-all-and-retype
    // comes to. Typing the names in instead would leave each on the end of the one before, because a field
    // keeps what was typed into it until it is cleared.
    private void PutInTheField(string id, string value)
    {
        var widget = _screen.Tree.WidgetOf(id);
        if (widget == WidgetTree.NoWidget)
        {
            throw new InvalidOperationException($"The tools' pack declares no field '{id}' to put a value in.");
        }

        var refused = _screen.Tree.StateOf<TextFieldWidget>(widget).Editable.Show(value);
        if (refused > 0)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant($"'{value}' did not fit in the tools' '{id}': {refused} characters over."));
        }
    }

    private void Clicked(string widget)
    {
        var refusal = _screen.ClickAndGiveWhatIsBound(widget, _tools.AtMilliseconds);
        if (refusal != InputRefusal.None)
        {
            throw new InvalidOperationException($"The tools' '{widget}' could not be clicked: {refusal}.");
        }
    }

    // Frames until something the setup waited for has happened, or until the setup gives up and says what
    // never came. The frames here are the scene's own and are forgotten afterwards.
    private void RunUntil(Func<bool> until, Func<string> whatNeverHappened)
    {
        while (!until())
        {
            if (_setupFrames >= MostSetupFrames)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"After {_setupFrames} frames of the devtools-inspector scene's setup, {whatNeverHappened()}."));
            }

            RunASetupFrame();
        }
    }

    private void RunASetupFrame()
    {
        BeforeTick();
        RunTick();
        _work.WaitForThePassAskedFor();
        _setupFrames++;
    }

    // Every character the table and the tools draw reaches the atlas and the GPU before the first frame a
    // caller runs, so no measured frame rasterizes, uploads or allocates for something it has not seen. The
    // fill is judged done once that many frames in a row rasterized nothing new and nothing is still on its
    // way; the counts the measured window reports start again afterwards.
    private void FillTheAtlas()
    {
        var quiet = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (_setupFrames >= MostSetupFrames)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The devtools-inspector scene's glyphs were still arriving after {_setupFrames} frames of setup."));
            }

            var cached = _text?.Report.Atlas.GlyphsCached ?? 0;
            RunASetupFrame();
            var settled = _text is { Report: var text }
                && text.Atlas.GlyphsCached == cached
                && text.GlyphsPending == 0
                && text.PagesWaitingForTheGpu == 0;
            quiet = settled ? quiet + 1 : 0;
        }

        _table.Restart();
        _frame = 0;
        _framesRun = 0;
        _pagesAsked = 0;
        _pagesShown = 0;
        _pagesRefused = 0;
    }
}
