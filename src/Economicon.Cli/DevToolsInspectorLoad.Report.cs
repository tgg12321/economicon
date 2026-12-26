// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.DevTools;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// What a pass of the scene leaves behind for a report, a test and the row's own verdict to read. Every
/// count of the three panels is read off the tools' own widget tree by widget ID, which is the path an agent
/// reads a screen by (.claude/rules/visibility.md): what the report says the panels showed is what they
/// showed.
/// </summary>
internal sealed partial class DevToolsInspectorLoad
{
    /// <summary>Whether the tools are open over the table right now.</summary>
    internal bool ToolsAreOpen => _screen.IsOpen;

    /// <summary>The frames the pass has run.</summary>
    internal long FramesRun => _framesRun;

    /// <summary>The frames the scene's setup took, which no pass measures.</summary>
    internal int SetupFrames => _setupFrames;

    /// <summary>The rows the table's source holds, which is what the scene is a table of.</summary>
    internal int TableRows => _size.Rows;

    /// <summary>The rows of the store the inspector pages (goal.md, <c>Performance</c>).</summary>
    internal static int StoreRows => InspectedWorld.StoreRows;

    /// <summary>How many of those rows one page of the inspector shows.</summary>
    internal static int RowsAPage => StateQueries.RowsAPage;

    /// <summary>The pages of the store the inspector has been asked for and the tools accepted.</summary>
    internal long PagesAsked => _pagesAsked;

    /// <summary>
    /// The pages of the store the run has answered and the inspector has shown, which is what proves the
    /// clicks reached a world and came back rather than being asked into the air.
    /// </summary>
    internal long PagesShown => _pagesShown;

    /// <summary>Pages the tools would not ask for, which a pass of this scene must have none of.</summary>
    internal long PagesRefused => _pagesRefused;

    /// <summary>Why the last refused click was refused, so a miss says what the click never reached.</summary>
    internal InputRefusal LastRefusal => _lastRefusal;

    /// <summary>
    /// The systems the world the tools profile runs: the two hundred the budget names, the inspected
    /// world's own recorder, and the engine's command step that every world runs.
    /// </summary>
    internal int SystemsInTheWorld => _world.SystemCount;

    /// <summary>
    /// The systems the profiler view is showing on the page it holds, counted off the lines of its own
    /// widget: a page of them, under the module that brought each.
    /// </summary>
    internal int SystemsTheProfilerShows => LinesUnderAModule(TextOf(ProfilerSystems));

    /// <summary>
    /// Whether the inspector is showing a page of the store rather than the line it stands at before
    /// anything is asked, read off its own page widget.
    /// </summary>
    internal bool InspectorShowsAPage =>
        TextOf(InspectorPage).StartsWith(InspectedWorld.StoreId.ToString(), StringComparison.Ordinal);

    /// <summary>What the inspector's page widget says: what it is of, where it starts and how far it goes.</summary>
    internal string InspectorPageLine => TextOf(InspectorPage);

    /// <summary>The rows of the store the inspector is showing, counted off the lines of its own widget.</summary>
    internal int InspectorRowsShown => NumberedLines(TextOf(InspectorRows));

    /// <summary>
    /// The plots whose chart holds points of the series it draws, which is how many of the tools' plots the
    /// run has really fed. The scene adds one for every series the inspected world registers.
    /// </summary>
    internal int PlotsHoldingPoints
    {
        get
        {
            var holding = 0;
            for (var plot = 1; plot <= ToolsScreen.MostPlots; plot++)
            {
                var widget = _screen.Tree.WidgetOf(
                    string.Create(CultureInfo.InvariantCulture, $"{Plot}{plot}"));
                if (widget == WidgetTree.NoWidget)
                {
                    continue;
                }

                var chart = _screen.Tree.StateOf<LineChartWidget>(widget);
                if (chart.SeriesCount > 0 && chart.SeriesAt(0).PointsHeld > 0)
                {
                    holding++;
                }
            }

            return holding;
        }
    }

    /// <summary>
    /// The plots the last frame really drew, one line each: a plot the run has fed but whose chart the
    /// layout left no room for would hold points and draw none, so this and
    /// <see cref="PlotsHoldingPoints"/> are both counted.
    /// </summary>
    internal int PlotsDrawn => _plotsDrawn;

    /// <summary>The points of those lines the last frame drew, after each chart's own reduction.</summary>
    internal int PlotPointsDrawn => _plotPointsDrawn;

    /// <summary>The characters of the tools the last frame drew, or none on a frame with them shut.</summary>
    internal int ToolsGlyphsDrawn => _toolsGlyphs;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    internal int UiDrawCalls => _render is { } frame ? frame.Passes[(int)RenderPass.Ui].DrawCalls : 0;

    /// <summary>
    /// The bytes the threads a frame hands work to have allocated: the host's own art and upload threads and
    /// the thread glyphs are rasterized and carried to the GPU on. The simulation thread is none of them -
    /// it is the run beside the frame and not work the frame handed off - and what it allocates writing an
    /// answer is the engine's own state writer's.
    /// </summary>
    internal long BytesTheOtherThreadsAllocated => _host.BytesTheLoadingThreadsAllocated + _work.BytesAllocated;

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder =>
        DrawnUnder.Line(_host.GpuBackend, _size.AreaWidth, _size.AreaHeight, _host.FramesInFlight);

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced =>
        $"{_table.Produced}, the tools open over it, "
        + FormattableString.Invariant(
            $"the inspector showing {InspectorRowsShown} of {StoreRows} rows ({_pagesAsked} pages turned), {_plotsDrawn} of {PlotsHoldingPoints} plots drawn in {_plotPointsDrawn} points, the profiler showing {SystemsTheProfilerShows} of {SystemsInTheWorld} systems, {_toolsQuads} boxes and {_toolsGlyphs} characters of the tools drawn in {UiDrawCalls} interface draw calls");

    /// <summary>
    /// What the last frame laid out, read and drew, as one JSON object, or the JSON <c>null</c> before the
    /// first frame (.claude/rules/visibility.md). Built here and nowhere else, so no measured frame pays for
    /// it.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            if (_framesRun == 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _table.LastFrame);
                writer.WriteBoolean("toolsAreOpen", _screen.IsOpen);
                writer.WriteNumber("framesRun", _framesRun);
                writer.WriteNumber("setupFrames", _setupFrames);
                writer.WriteNumber("tableRows", _size.Rows);
                writer.WriteNumber("rowsLaidOut", _table.RowsLaidOut);
                writer.WriteNumber("sortsRun", _table.SortsRun);
                writer.WriteNumber("storeRows", StoreRows);
                writer.WriteNumber("rowsAPage", RowsAPage);
                writer.WriteNumber("inspectorRowsShown", InspectorRowsShown);
                writer.WriteString("inspectorPage", InspectorPageLine);
                writer.WriteNumber("pagesAsked", _pagesAsked);
                writer.WriteNumber("pagesShown", _pagesShown);
                writer.WriteNumber("pagesRefused", _pagesRefused);
                writer.WriteString("lastRefusal", _lastRefusal.ToString());
                writer.WriteNumber("plotsHoldingPoints", PlotsHoldingPoints);
                writer.WriteNumber("plotsDrawn", _plotsDrawn);
                writer.WriteNumber("plotPointsDrawn", _plotPointsDrawn);
                writer.WriteNumber("systemsInTheWorld", SystemsInTheWorld);
                writer.WriteNumber("systemsTheProfilerShows", SystemsTheProfilerShows);
                writer.WriteNumber("metricSeriesBytesOverAThousandTicks", _seriesBytesOverAShortRun);
                writer.WriteNumber("metricSeriesBytesOverAMillionTicks", _seriesBytesOverALongRun);
                writer.WriteNumber("toolsQuads", _toolsQuads);
                writer.WriteNumber("toolsGlyphs", _toolsGlyphs);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// The whole numbers a pass leaves behind: the table's own, and beside them the counts that make this
    /// the scene the goal asks for - the store's rows, the rows a page shows, the plots drawing, the systems
    /// the profiler reads - and the two readings of what a metric series costs in memory
    /// (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts() =>
        new Dictionary<string, long>(_table.Counts(), StringComparer.Ordinal)
        {
            ["toolsAreOpen"] = _screen.IsOpen ? 1 : 0,
            ["tableRows"] = _size.Rows,
            ["setupFrames"] = _setupFrames,
            ["storeRows"] = StoreRows,
            ["rowsAPage"] = RowsAPage,
            ["inspectorRowsShown"] = InspectorRowsShown,
            ["pagesAsked"] = _pagesAsked,
            ["pagesShown"] = _pagesShown,
            ["pagesRefused"] = _pagesRefused,
            ["plotsHoldingPoints"] = PlotsHoldingPoints,
            ["plotsDrawn"] = _plotsDrawn,
            ["plotPointsDrawn"] = _plotPointsDrawn,
            ["systemsInTheWorld"] = SystemsInTheWorld,
            ["systemsTheProfilerShows"] = SystemsTheProfilerShows,
            ["metricSeriesBytesOverAThousandTicks"] = _seriesBytesOverAShortRun,
            ["metricSeriesBytesOverAMillionTicks"] = _seriesBytesOverALongRun,
            ["toolsQuads"] = _toolsQuads,
            ["toolsGlyphs"] = _toolsGlyphs,
            ["uiDrawCalls"] = UiDrawCalls,
        };

    /// <summary>
    /// What the scene itself failed at, or nothing: the row's own promises, so a miss fails the row rather
    /// than leaving a number for somebody to read off the report.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_work.Failure is { } failure)
        {
            faults.Add($"the scene could not carry its glyphs to the GPU: {failure.Message}");
        }

        if (!_screen.IsOpen)
        {
            faults.Add("the tools are not open over the table, so the scene measured the bare table.");
            return faults;
        }

        AddWhatTheInspectorFailedAt(faults);
        AddWhatThePlotsTheProfilerAndTheSeriesFailedAt(faults);
        return faults;
    }

    // The inspector's own promises: every page it was asked for turned, at least one of them answered, and a
    // page of the store on show rather than the line a panel stands at before anything is asked.
    private void AddWhatTheInspectorFailedAt(List<string> faults)
    {
        if (_pagesRefused > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the tools would not turn {_pagesRefused} of the inspector's pages: the last was refused as {_lastRefusal}"));
        }

        if (_pagesAsked > 0 && _pagesShown == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the inspector was asked for {_pagesAsked} pages of the store and the run answered none of them"));
        }

        if (!InspectorShowsAPage)
        {
            faults.Add(
                $"the inspector is not showing a page of '{InspectedWorld.StoreId}': it says '{InspectorPageLine}'");
        }
    }

    // What the plots, the profiler and the metric series promise: a chart drawing every series the scene
    // plots, a page of the world's systems on show, and the same memory for a series whatever the run.
    private void AddWhatThePlotsTheProfilerAndTheSeriesFailedAt(List<string> faults)
    {
        if (PlotsHoldingPoints != InspectedWorld.SeriesCount)
        {
            faults.Add(FormattableString.Invariant(
                $"{PlotsHoldingPoints} of the tools' plots hold points, where the scene plots {InspectedWorld.SeriesCount} series"));
        }

        if (_plotsDrawn != InspectedWorld.SeriesCount)
        {
            faults.Add(FormattableString.Invariant(
                $"the last frame drew {_plotsDrawn} of the tools' plots, where the scene plots {InspectedWorld.SeriesCount} series"));
        }

        if (SystemsTheProfilerShows == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the profiler view shows none of the world's {SystemsInTheWorld} systems"));
        }

        if (_seriesBytesOverAShortRun != _seriesBytesOverALongRun)
        {
            faults.Add(FormattableString.Invariant(
                $"a metric series allocated {_seriesBytesOverAShortRun} bytes over {MetricSeriesMemory.ShortRunTicks} ticks and {_seriesBytesOverALongRun} over {MetricSeriesMemory.LongRunTicks}, where it costs the same memory whatever the run"));
        }
    }

    // The entries of a listing that the panels indent under a heading, which is how the profiler writes one
    // system under the module that brought it (ProfilerPanel.WriteTheSystem).
    private static int LinesUnderAModule(string listing)
    {
        var under = 0;
        foreach (var line in listing.AsSpan().EnumerateLines())
        {
            if (line.StartsWith("  ", StringComparison.Ordinal))
            {
                under++;
            }
        }

        return under;
    }

    // The rows of a store's page, which the inspector writes behind their own row number: the page's first
    // line is the types of its columns and carries no number (Inspector.Answers.cs).
    private static int NumberedLines(string listing)
    {
        var numbered = 0;
        foreach (var line in listing.AsSpan().EnumerateLines())
        {
            if (line.Length > 0 && char.IsAsciiDigit(line[0]))
            {
                numbered++;
            }
        }

        return numbered;
    }

    // What one of the tools' own text widgets is saying, read by widget ID. A pack that renamed or removed
    // it leaves nothing, and the scene's faults then say which panel showed nothing.
    private string TextOf(string id)
    {
        var widget = _screen.Tree.WidgetOf(id);
        return widget == WidgetTree.NoWidget ? string.Empty : _screen.Tree.StateOf<TextWidget>(widget).Text;
    }
}
