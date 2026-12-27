// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.UI;
using SampleScreenPack;

namespace Economicon.Cli;

/// <summary>
/// What a pass of the <c>ui-frame-load</c> scene leaves behind: the counts a bench row judges, the faults
/// that say a pass measured something other than the screen it was meant to, and the one JSON object a run
/// can be read from without a window (goal.md, <c>Visibility</c>). All of it is built after a pass and never
/// by a frame.
/// </summary>
internal sealed partial class UiFrameLoad
{
    /// <summary>
    /// The most rows any frame of the pass may lay out: the rows the table's box shows whole plus the
    /// part-row at each of its edges. A frame over it laid out rows nobody can see.
    /// </summary>
    internal int MostRowsAFrameMayLayOut => this.VisibleRows + RowsBeyondTheBox;

    /// <summary>What a pass did, in one line, for whoever reads a report of it.</summary>
    internal string Produced => FormattableString.Invariant(
        $"{_frame} frames of {SampleScreenModule.DefaultEntries} rows over {_publicationsShown} publications, {_rowsLaidOut} rows and {_widgetsLaidOutAgain} widgets laid out a frame, {_sortsRun} sorts, {_changes} row values taken");

    /// <summary>
    /// The whole numbers a pass leaves behind: the frames and sorts it ran, the frames of it that moved the
    /// view, the rows its table's box shows against the most any frame laid out, and the widgets, glyph runs
    /// and view-model changes the busiest frame of it did (goal.md, <c>Visibility</c>).
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts() =>
        new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["framesRun"] = _frame,
            ["sortsRun"] = _sortsRun,
            ["publicationsShown"] = _publicationsShown,
            ["framesWithNewRows"] = _framesWithNewRows,
            ["tableRows"] = SampleScreenModule.DefaultEntries,
            ["visibleRows"] = this.VisibleRows,
            ["framesThatScrolled"] = _framesThatScrolled,
            ["rowsLaidOut"] = _rowsLaidOut,
            ["widgetsLaidOutAgain"] = _widgetsLaidOutAgain,
            ["glyphRunsRebuilt"] = _glyphRunsRebuilt,
            ["viewModelChangesApplied"] = _changesOfAFrame,
        };

    /// <summary>What the pass got wrong, each in one line, or nothing when it drew the screen it was meant to.</summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_view.Handover.ReaderWaits + _view.Handover.SimWaits != 0
            || _view.EntryHandover.ReaderWaits + _view.EntryHandover.SimWaits != 0
            || _view.RangeHandover.ReaderWaits + _view.RangeHandover.SimWaits != 0)
        {
            faults.Add("A frame or a tick waited for the other over one of the screen's publications.");
        }

        if (_framesWithNewRows == 0 || _changes == 0 || _rebuilt == 0)
        {
            faults.Add("No frame of the pass bound rows the simulation had published.");
        }

        if (_rowsLaidOut > this.MostRowsAFrameMayLayOut)
        {
            faults.Add(FormattableString.Invariant(
                $"A frame laid out {_rowsLaidOut} rows where the table's box shows {this.VisibleRows}."));
        }

        if (_sortsRun == 0)
        {
            faults.Add("No frame of the pass sorted the table again.");
        }

        if (_frame > 1 && _framesThatScrolled < _frame - 1)
        {
            faults.Add(FormattableString.Invariant(
                $"The view scrolled on {_framesThatScrolled} of the pass's {_frame - 1} frames past its first."));
        }

        if (!this.TheNoteIsOpen())
        {
            faults.Add("The note about the chart was not open, so no frame of the pass laid a tooltip out.");
        }

        if (this.ChartPoints() == 0)
        {
            faults.Add("The chart held no point, so no frame of the pass drew a series.");
        }

        return faults;
    }

    /// <summary>
    /// What the scene is showing, as one JSON object: the publication each of its three views took, the
    /// table's rows and the ones its box shows, what the busiest frame laid out, the points the chart holds,
    /// the tabs and the note on screen, that no developer tool is open, and the host's own report of the
    /// last frame (goal.md, <c>Visibility</c>).
    /// </summary>
    internal string Report()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            this.WriteWhatIsOnTheScreen(json);
            this.WriteWhatTheFramesDid(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    /// <summary>What a measured pass was drawn under, which its baseline is stored under.</summary>
    internal string MeasuredUnder => DrawnUnder.Line(_host.GpuBackend, _width, _height, FramesInFlight);

    // The screen itself: what it is, what each of its three views took, and what it is showing.
    private void WriteWhatIsOnTheScreen(Utf8JsonWriter json)
    {
        json.WriteString("backend", _host.GpuBackend);
        json.WriteString("screen", _view.Screen?.ToString());
        json.WriteNumber("widgets", _view.Widgets);
        json.WriteNumber("widthInPixels", _width);
        json.WriteNumber("heightInPixels", _height);
        json.WriteNumber("requestedRate", _rate);
        WriteTick(json, "publicationTick", _view.ShownEntryTick);
        WriteTick(json, "linesTick", _view.ShownTick);
        WriteTick(json, "chartTick", _view.ShownRangeTick);
        json.WriteNumber("tableRows", SampleScreenModule.DefaultEntries);
        json.WriteNumber("visibleRows", this.VisibleRows);
        json.WriteNumber("sortedColumn", TheTable().SortedColumn);
        json.WriteString("sortedDirection", TheTable().SortedDirection.ToString());
        json.WriteNumber("scrollOffset", TheTable().ScrollOffset);
        json.WriteNumber("chartSeries", this.TheChart().SeriesCount);
        json.WriteNumber("chartPoints", this.ChartPoints());
        json.WriteNumber("tabs", this.TheTabs().TabCount);
        json.WriteNumber("tabChosen", this.TheTabs().Chosen);
        json.WriteBoolean("noteOpen", this.TheNoteIsOpen());
        json.WriteNumber("chartPointsDrawn", this.TheChart().Report.PointsDrawn);

        // Nothing of the developer tools is composed here and econ holds no reference to them at all, so a
        // frame of this scene cannot be drawing one: the epic measures this screen with them closed.
        json.WriteBoolean("developerToolsOpen", false);
    }

    // What the frames of the pass did, and the host's own report of the last of them.
    private void WriteWhatTheFramesDid(Utf8JsonWriter json)
    {
        json.WriteNumber("frames", _frame);
        json.WriteNumber("framesWithNewRows", _framesWithNewRows);
        json.WriteNumber("publicationsShown", _publicationsShown);
        json.WriteNumber("framesThatScrolled", _framesThatScrolled);
        json.WriteNumber("rowsLaidOut", _rowsLaidOut);
        json.WriteNumber("widgetsLaidOutAgain", _widgetsLaidOutAgain);
        json.WriteNumber("glyphRunsRebuilt", _glyphRunsRebuilt);
        json.WriteNumber("viewModelChangesApplied", _changesOfAFrame);
        json.WriteNumber("bindingChanges", _changes);
        json.WriteNumber("rowsCompared", _compared);
        json.WriteNumber("rowsRebuilt", _rebuilt);
        json.WriteNumber("sortsRun", _sortsRun);
        json.WriteNumber("glyphsDrawn", _text?.Report.GlyphsDrawn ?? 0);
        json.WriteNumber("lastFrame", _render?.CompletedFrame ?? -1);
        json.WritePropertyName("frame");
        json.WriteRawValue(_host.Report.ToJson());
    }

    private static void WriteTick(Utf8JsonWriter json, string name, long? tick)
    {
        if (tick is { } at)
        {
            json.WriteNumber(name, at);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private LineChartWidget TheChart() => _view.Tree.StateOf<LineChartWidget>(_chart);

    private TabsWidget TheTabs() => _view.Tree.StateOf<TabsWidget>(this.TheTabsWidget());

    private int TheTabsWidget() => TheOnlyWidgetOfKind(_view.Tree, WidgetTree.Tabs);

    private long ChartPoints() => this.TheChart().Report.PointsHeld;

    // The note's own rule for being on the screen, against the delay its style asks for, which is what the
    // engine itself reads a shown tooltip by (TooltipType.ShownNow). The pointer has rested on the chart
    // since the setup frames, so a note that reports itself closed means the pointer never landed.
    private bool TheNoteIsOpen() =>
        _view.Tree.StateOf<TooltipWidget>(_note)
            .IsOpen(_view.Tree, _view.Tree.StyleOf(_note).Delay ?? NeutralLook.TooltipDelay);
}
