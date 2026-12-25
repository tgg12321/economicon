// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// How a plot reads the answer its series was given: the samples off the bytes the state channel holds, as
/// the points a chart draws them through. In a file of its own, as the answer that writes them is
/// (Economicon.Sim, WorldStateJson.Series.cs). Nothing here allocates.
/// </summary>
internal sealed partial class MetricPlots
{
    // The samples of one answer, read off the bytes the channel holds and appended to the plot's series. A
    // tick the series already holds appends nothing, so a page read again over a run that has not ticked
    // leaves the history as it was.
    private void TookTheSamples(ref Plot plot)
    {
        var reader = new Utf8JsonReader(_queries.Answer.Span);
        var total = 0;
        var next = NoPlot;
        var points = 0;
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                continue;
            }

            if (reader.ValueTextEquals("total"))
            {
                _ = reader.Read();
                total = reader.GetInt32();
            }
            else if (reader.ValueTextEquals("next"))
            {
                _ = reader.Read();
                next = reader.TokenType == JsonTokenType.Number ? reader.GetInt32() : NoPlot;
            }
            else if (reader.ValueTextEquals("samples"))
            {
                points = ThePointsIn(ref reader);
            }
        }

        var series = plot.Points!;
        for (var at = 0; at < points; at++)
        {
            _ = series.AppendIfNewer(_read[at].Tick, _read[at].Value);
        }

        // Still walking the history while the answer names a page after this one; once it has reached the
        // end, the plot follows the newest page, which is where a sample the run has just taken arrives.
        plot.From = next != NoPlot ? next : int.Max(total - StateQueries.SamplesAPlotReads, 0);
    }

    // Each sample of the answer as the points a chart draws it through, written into the plots' own buffer.
    // The reader is at the name of the samples array and is left at its end.
    private int ThePointsIn(ref Utf8JsonReader reader)
    {
        var points = 0;
        _ = reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
        {
            points += ThePointsOfTheSample(ref reader, _read.AsSpan(points));
        }

        return points;
    }

    // One sample: a sample of one tick is the one point it was sampled at, and a merged one the two its
    // least and greatest came to, at the first and the last tick it covers. The reader is at the start of
    // the sample's object and is left at its end.
    private static int ThePointsOfTheSample(ref Utf8JsonReader reader, Span<ChartPoint> into)
    {
        var firstTick = 0L;
        var lastTick = -1L;
        var least = 0L;
        var greatest = 0L;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("tick") || reader.ValueTextEquals("firstTick"))
            {
                firstTick = TheWholeAfter(ref reader);
            }
            else if (reader.ValueTextEquals("lastTick"))
            {
                lastTick = TheWholeAfter(ref reader);
            }
            else if (reader.ValueTextEquals("value") || reader.ValueTextEquals("least"))
            {
                least = TheWholeAfter(ref reader);
                greatest = least;
            }
            else if (reader.ValueTextEquals("greatest"))
            {
                greatest = TheWholeAfter(ref reader);
            }
            else
            {
                // The average of a merged sample, which the chart's own reduction would drop: a column keeps
                // its lowest and its highest point and nothing between them.
                _ = reader.Read();
            }
        }

        into[0] = new ChartPoint(firstTick, least);
        if (lastTick < 0)
        {
            return 1;
        }

        into[1] = new ChartPoint(lastTick, greatest);
        return 2;
    }

    private static long TheWholeAfter(ref Utf8JsonReader reader)
    {
        _ = reader.Read();
        return reader.GetInt64();
    }
}
