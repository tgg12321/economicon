// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

// What a chart answers the pointer with: the reading under it, written into the note the screen gave the
// chart. The tooltip kind opens, places and draws that note; nothing here draws anything.
public sealed partial class LineChartWidget
{
    /// <summary>
    /// How many characters one line of the note takes at worst: a tick, a colon and a space, a value as
    /// short as it can be written and still read back the same (24 characters for the widest double there
    /// is), and the break before the next line.
    /// </summary>
    private const int LongestNoteLine = 19 + 2 + 24 + 1;

    // What a series holding no point at all notes, which no reading can be: a tick is never negative. A
    // property and not a static field, because a presentation assembly holds no static state of its own.
    private static ChartPoint NoReading => new(-1, 0);

    /// <summary>
    /// Whether the chart answers the pointer, which it does only to fill a note, and only once a frame has
    /// drawn a reading for the pointer to be over. A chart answering nothing leaves the pointer to whatever
    /// is behind it.
    /// </summary>
    internal bool AnswersThePointer => Note is not null && _report.PointsDrawn > 0;

    /// <summary>
    /// Fills the note with the reading of each series nearest the pointer: the tick the pointer is over on
    /// the axis along the bottom, and then, per series, the point of its own history nearest that tick, as
    /// the series published it. A pointer that has not left the reading it was on writes no note again, so
    /// resting on a chart allocates nothing.
    /// </summary>
    /// <param name="xInPixels">Where the pointer is across the window, in the pixels of the last layout.</param>
    /// <param name="scale">The scale that layout was for, which is what puts the plot at its pixels.</param>
    /// <param name="box">The box the layout gave the chart, which the plot is worked out from.</param>
    internal void NoteTheReadingUnder(int xInPixels, UiScale scale, LaidOutRect box)
    {
        if (Note is null)
        {
            return;
        }

        // The axis is the one the chart last drew, and the box is the one the layout last gave it: a frame
        // that laid the chart out wider than it has drawn yet still reads a column the axis knows.
        var plotInPixels = scale.PixelsOf(PlotIn(box));
        var columns = Math.Min(plotInPixels.Width, _plot.Across.PlotPixels);
        if (columns < ChartPlot.SmallestSide)
        {
            return;
        }

        // A pointer over a gutter reads the column of the plot nearest it, so the note of a chart the
        // pointer is anywhere on is a reading of that chart and never nothing.
        var column = Math.Clamp(xInPixels - plotInPixels.X, 0, columns - 1);
        var tick = (long)Math.Round(_plot.Across.ValueAt(column), MidpointRounding.AwayFromZero);
        var moved = false;
        for (var series = 0; series < _series.Length; series++)
        {
            var reading = _series[series].NearestTo(Math.Max(0, tick), out var nearest) ? nearest : NoReading;
            moved |= _noted[series] != reading;
            _noted[series] = reading;
        }

        if (moved)
        {
            Note.Text.Text = new string(_noteText, 0, WriteTheNote(_noteText));
        }
    }

    // One line a series, each the tick and the value of a point that series really published; a series
    // holding no point at all takes no line of its own.
    private int WriteTheNote(Span<char> into)
    {
        var written = 0;
        for (var series = 0; series < _series.Length; series++)
        {
            var reading = _noted[series];
            if (reading.Tick < 0)
            {
                continue;
            }

            if (written > 0)
            {
                into[written++] = '\n';
            }

            // The buffer holds the longest line every series could take, so neither value can run out of it.
            _ = reading.Tick.TryFormat(into[written..], out var ticks, default, CultureInfo.InvariantCulture);
            written += ticks;
            into[written++] = ':';
            into[written++] = ' ';
            _ = reading.Value.TryFormat(
                into[written..], out var values, default, CultureInfo.InvariantCulture);
            written += values;
        }

        return written;
    }
}
