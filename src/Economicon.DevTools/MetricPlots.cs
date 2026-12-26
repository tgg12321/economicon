// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// The tools' plots of a running world's metric series: each plot draws one series the world's modules
/// registered, the engine's and a mod's alike, and gains points as the run ticks on. Every point comes out
/// of a metric series state query answered at a tick boundary (<see cref="StateQueries"/>), so a plot shows
/// exactly what <c>econ inspect</c> answers for the same series and the two can never disagree
/// (work/m5-inspector-profiler/goal.md, <i>Plots</i>, <i>Never from live state</i>).
/// </summary>
/// <remarks>
/// <para>
/// One query is outstanding at a time, which is what a host allows, so the plots poll in turn: each frame
/// the plots own the channel on asks one plot for its series, and the plot after it is asked next, so every
/// plot is read again every <see cref="MostPlots"/> answers however many are open. Nothing here waits for
/// the simulation.
/// </para>
/// <para>
/// A plot walks the whole history its series holds, a page at a time, and then follows the newest page of
/// it. A sample of one tick is one point; a merged sample is two, its least at the first tick it covers and
/// its greatest at the last, because the chart's own reduction keeps a pixel column's lowest and highest
/// point and drops everything between them, so the extremes are exactly what the chart would have kept of the
/// samples that were merged (progress.md, T6, the decision record).
/// </para>
/// <para>
/// Nothing here allocates on a frame: each plot holds the query it asks, already read from its text, and an
/// answer is read with a <see cref="Utf8JsonReader"/> over the bytes the channel holds rather than parsed
/// into a document. Adding and removing a plot allocate the one string each costs, which is as often as a
/// developer clicks.
/// </para>
/// </remarks>
internal sealed partial class MetricPlots
{
    /// <summary>
    /// How many plots the tools hold at once. The goal's budget is written for thirty-two plots over the
    /// heaviest tick, and a developer watching more series than that reads the numbers instead; a pack that
    /// declares fewer plot widgets than this has fewer, and adding past what it declared is refused
    /// (progress.md, T6, the decision record).
    /// </summary>
    internal const int MostPlots = 32;

    /// <summary>What the plots say before a series has been chosen for any of them.</summary>
    internal const string NothingPlottedYet = "No plot yet. Type a metric series and add one.";

    // The word one series is named after, which a typed name is turned into a query by.
    private const string SeriesKind = "metric/";

    private const int NoPlot = -1;

    private readonly StateQueries _queries;
    private readonly Plot[] _plots = new Plot[MostPlots];
    private readonly StringBuilder _lines = new();

    // The points one answer comes to, written before any of them reaches a series: a merged sample is two
    // points, so the most an answer of a full page holds is twice its samples.
    private readonly ChartPoint[] _read = new ChartPoint[2 * StateQueries.SamplesAPlotReads];

    private int _waitingOn = NoPlot;
    private int _next;

    // Whether the answer now outstanding is of a plot whose series has changed under it, which a plot added
    // or removed while the run was answering it leaves behind. It is read and dropped rather than appended:
    // its samples are of a series that plot no longer draws.
    private bool _wasted;

    internal MetricPlots(StateQueries queries) => _queries = queries;

    /// <summary>Which series each plot draws, one to a line, or that none has been chosen yet.</summary>
    internal string Plotted { get; private set; } = NothingPlottedYet;

    /// <summary>What the last add or remove was answered with, which is why a refused one was refused.</summary>
    internal string Answer { get; private set; } = string.Empty;

    /// <summary>
    /// Whether what the plots say has moved since the tools last wrote it into their widgets. The points
    /// themselves are not said: they go straight into each chart's own series.
    /// </summary>
    internal bool Moved { get; private set; }

    /// <summary>Whether the plots are waiting on an answer of their own.</summary>
    internal bool Waiting => _waitingOn != NoPlot;

    /// <summary>Takes what moved, so the next frame writes nothing until something moves again.</summary>
    internal void TakeWhatMoved() => Moved = false;

    /// <summary>
    /// Has plot <paramref name="plot"/> draw into <paramref name="points"/>, which is the series of the
    /// chart widget the tools' pack declared for it. Told at every open, because an opened screen builds its
    /// widgets again, and a plot whose chart the pack declares none of draws nowhere.
    /// </summary>
    /// <param name="plot">Which plot, from 0.</param>
    /// <param name="points">The chart series it draws into.</param>
    internal void DrawInto(int plot, ChartSeries points) => _plots[plot].Points = points;

    /// <summary>Forgets every chart the plots were drawing into, which an open about to build them again does.</summary>
    internal void ForgetTheCharts()
    {
        for (var plot = 0; plot < MostPlots; plot++)
        {
            _plots[plot].Points = null;
        }
    }

    /// <summary>
    /// Adds a plot of the metric series <paramref name="series"/> names, in the first plot the pack declared
    /// a chart for that is free, and answers whether one was added. A name that is no series ID, a series
    /// already plotted and a screen whose plots are all taken each leave the reason in <see cref="Answer"/>.
    /// </summary>
    /// <param name="series">The <c>pack:name</c> of the series, as the metric listing names it.</param>
    internal bool Add(ReadOnlySpan<char> series)
    {
        if (series.IsEmpty)
        {
            return Refused("Type the metric series to plot.");
        }

        var name = new string(series);
        if (StateQuery.ReasonItIsNotAQuery(SeriesKind + name, out var query) is { } wrong)
        {
            return Refused(wrong);
        }

        if (TheOneDrawing(name) != NoPlot)
        {
            return Refused(string.Create(CultureInfo.InvariantCulture, $"'{name}' is plotted already."));
        }

        for (var plot = 0; plot < MostPlots; plot++)
        {
            if (_plots[plot].Points is null || _plots[plot].Series is not null)
            {
                continue;
            }

            _plots[plot].Series = name;
            _plots[plot].Query = query;
            _plots[plot].Text = SeriesKind + name;
            _plots[plot].From = 0;
            _wasted |= _waitingOn == plot;
            return Added(string.Create(CultureInfo.InvariantCulture, $"Plotting '{name}'."));
        }

        return Refused("Every plot this screen holds is taken.");
    }

    /// <summary>
    /// Removes the plot drawing the series <paramref name="series"/> names, leaving its chart empty, and
    /// answers whether one was removed. A series no plot is drawing leaves the reason in
    /// <see cref="Answer"/>.
    /// </summary>
    /// <param name="series">The <c>pack:name</c> of the series to stop plotting.</param>
    internal bool Remove(ReadOnlySpan<char> series)
    {
        if (series.IsEmpty)
        {
            return Refused("Type the metric series to stop plotting.");
        }

        var name = new string(series);
        var plot = TheOneDrawing(name);
        if (plot == NoPlot)
        {
            return Refused(string.Create(CultureInfo.InvariantCulture, $"No plot is drawing '{name}'."));
        }

        _plots[plot].Series = null;
        _plots[plot].Text = string.Empty;
        _plots[plot].From = 0;
        _plots[plot].Points?.Fill([]);
        _wasted |= _waitingOn == plot;

        return Added(string.Create(CultureInfo.InvariantCulture, $"Stopped plotting '{name}'."));
    }

    /// <summary>
    /// Takes whatever the run has answered the plot they are waiting on and appends it to that plot's
    /// series. A frame the run answered nothing in reads nothing. A refusal leaves the plot asking for its
    /// first page again, which is what a history that shrank under it needs.
    /// </summary>
    internal void ReadWhatTheRunAnswered()
    {
        if (_waitingOn == NoPlot)
        {
            return;
        }

        var plot = _waitingOn;
        if (!_queries.ReadWhatTheRunAnswered())
        {
            // A refusal with the query still outstanding is not of this plot: the ask that was refused was
            // somebody else's, and dropping the plot's query here would leave the channel carrying an answer
            // no tool is waiting for.
            if (_queries.Refusal is null || _queries.Waiting)
            {
                return;
            }

            _waitingOn = NoPlot;
            _wasted = false;
            _plots[plot].From = 0;
            return;
        }

        _waitingOn = NoPlot;

        // An answer of a plot whose series was taken off it, or whose chart a reopened screen built again
        // under it, goes nowhere: its samples are of a series that plot no longer draws.
        if (_wasted || _plots[plot].Series is null || _plots[plot].Points is null)
        {
            _wasted = false;
            return;
        }

        TookTheSamples(ref _plots[plot]);
    }

    /// <summary>
    /// Empties every plot's chart and walks its series from the first page again, for a world a playback has
    /// replayed to another tick (<see cref="ReplayScrubber"/>). A chart takes only a sample newer than the
    /// ones it holds (<see cref="TookTheSamples"/>), so a history taken of the world before the jump would
    /// stand over the one that followed for ever, and every sample of it is at a tick the new world may never
    /// reach. The answer outstanding is dropped with them: it is of that same world.
    /// </summary>
    internal void DrawTheHistoriesAgain()
    {
        for (var plot = 0; plot < MostPlots; plot++)
        {
            if (_plots[plot].Series is null)
            {
                continue;
            }

            _plots[plot].From = 0;
            _plots[plot].Points?.Fill([]);
        }

        _wasted |= _waitingOn != NoPlot;
    }

    /// <summary>
    /// Asks the run for the next plot's series, where a plot has a series and the channel is free. Nothing
    /// is asked where no plot has one.
    /// </summary>
    internal void AskTheNextPlot()
    {
        if (_waitingOn != NoPlot || _queries.Waiting)
        {
            return;
        }

        for (var tried = 0; tried < MostPlots; tried++)
        {
            var plot = _next;
            _next = _next + 1 < MostPlots ? _next + 1 : 0;
            if (_plots[plot].Series is null || _plots[plot].Points is null)
            {
                continue;
            }

            if (_queries.Ask(
                _plots[plot].Query, _plots[plot].Text, _plots[plot].From, StateQueries.SamplesAPlotReads))
            {
                _waitingOn = plot;
            }

            return;
        }
    }

    private int TheOneDrawing(string series)
    {
        for (var plot = 0; plot < MostPlots; plot++)
        {
            if (string.Equals(_plots[plot].Series, series, StringComparison.Ordinal))
            {
                return plot;
            }
        }

        return NoPlot;
    }

    private bool Refused(string why)
    {
        Answer = why;
        Moved = true;
        return false;
    }

    private bool Added(string what)
    {
        Answer = what;
        Plotted = TheListing();
        Moved = true;
        return true;
    }

    // Which series each plot draws, behind the number its own chart is declared under, rebuilt when a plot
    // is added or removed and never on a frame.
    private string TheListing()
    {
        _lines.Clear();
        for (var plot = 0; plot < MostPlots; plot++)
        {
            if (_plots[plot].Series is { } series)
            {
                _lines.Append(CultureInfo.InvariantCulture, $"{plot + 1} {series}\n");
            }
        }

        if (_lines.Length == 0)
        {
            return NothingPlottedYet;
        }

        _lines.Length--;
        return _lines.ToString();
    }

    // One plot: the series it draws, the query that reads it, the chart series it draws into, and where its
    // next page of that history starts.
    private struct Plot
    {
        internal string? Series;
        internal string Text;
        internal StateQuery Query;
        internal ChartSeries? Points;
        internal int From;
    }
}
