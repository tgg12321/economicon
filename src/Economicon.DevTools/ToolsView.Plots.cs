// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// What the tools' plots show and what a click on one of their buttons does: a plot is added on the series
/// standing in the plots' field and removed the same way, and the points themselves go straight into the
/// chart widgets the tools' pack declared. The work behind this is <see cref="MetricPlots"/>.
/// </summary>
internal sealed partial class ToolsView
{
    // What is standing in the plots' own entry field, read off it before a command is given, as the
    // console's and the inspector's lines are.
    private readonly char[] _series = new char[ToolsScreen.MostCharactersALineHolds];

    private readonly MetricPlots _plots;

    private int _seriesLength;

    /// <summary>Which metric series each plot draws, one to a line.</summary>
    [Bound("plots")]
    public partial string Plots { get; set; }

    /// <summary>What the last plot added or removed was answered with.</summary>
    [Bound("plots-answer")]
    public partial string PlotsAnswer { get; set; }

    /// <summary>Adds a plot of whatever series is standing in the plots' field.</summary>
    [Bound("add-plot")]
    public void AddAPlot() => _ = _plots.Add(_series.AsSpan(0, _seriesLength));

    /// <summary>Stops plotting whatever series is standing in the plots' field.</summary>
    [Bound("remove-plot")]
    public void RemoveAPlot() => _ = _plots.Remove(_series.AsSpan(0, _seriesLength));

    /// <summary>What is standing in the plots' field, copied off it before a command is given.</summary>
    internal void TypedAsTheSeries(ReadOnlySpan<char> series) => _seriesLength = Copied(series, _series);

    /// <summary>
    /// Has plot <paramref name="plot"/> draw into <paramref name="points"/>, which the screen takes off the
    /// chart widget its pack declared for that plot.
    /// </summary>
    internal void PlotDrawsInto(int plot, ChartSeries points) => _plots.DrawInto(plot, points);

    /// <summary>Forgets the charts the plots draw into, which an open about to build them again does.</summary>
    internal void ForgetThePlotsCharts() => _plots.ForgetTheCharts();

    /// <summary>
    /// Takes whatever the run has answered over the one state channel the tools have and asks it for the
    /// next thing wanted: the inspector's own click first, and a plot's series where no click is waiting.
    /// One query is outstanding at a time, which is what a host allows, so this is where the two tools take
    /// turns and neither waits for the simulation.
    /// </summary>
    internal void ReadWhatTheStateChannelAnswered()
    {
        if (_plots.Waiting)
        {
            _plots.ReadWhatTheRunAnswered();
        }
        else if (_profiler.Waiting)
        {
            _ = _profiler.ReadWhatTheRunAnswered();
        }
        else
        {
            _ = _inspector.ReadWhatTheRunAnswered();
        }

        // Asked after the answer is read and before the values are written, so that a click refused on the
        // spot - a text that names no state, a game that answers none - says why on this frame and not the
        // next one. A developer's click goes before a plot's poll, and the inspector's before the
        // profiler's. Every one of these asks nothing while the channel still carries a query: a plot is
        // asked again on every frame, so a click would otherwise land on a busy channel and be lost rather
        // than waiting its turn. Each asker checks the channel itself and keeps what it was going to ask.
        if (_inspector.WantsAnAnswer)
        {
            _inspector.AskWhatWasClicked();
        }
        else if (_profiler.WantsAnAnswer)
        {
            _profiler.AskWhatWasClicked();
        }
        else
        {
            _plots.AskTheNextPlot();
        }

        this.ShowWhatTheInspectorMoved();
        this.ShowWhatTheProfilerMoved();
        if (!_plots.Moved)
        {
            return;
        }

        _plots.TakeWhatMoved();
        Plots = _plots.Plotted;
        PlotsAnswer = _plots.Answer;
    }

    // What the plots say before a series has been chosen, so a pack's layout shows why they are empty.
    private void ShowThePlotsBeforeAnyIsAdded()
    {
        Plots = _plots.Plotted;
        PlotsAnswer = _plots.Answer;
    }
}
