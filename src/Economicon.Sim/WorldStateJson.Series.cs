// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim;

public static partial class WorldStateJson
{
    // A series is live only: the running world's sampler keeps its latest samples and the merged points its
    // older ones went into, and nothing writes either down, so an answer says which ticks it still has
    // rather than pretending to reach back to tick 0.
    private static void WriteTheSamplesOf(World world, StateQuery query, StatePage page, Stream output)
    {
        var sampler = world.Metrics;
        var series = TheSeriesOf(world, query, page.Size);
        var total = sampler.HistoryLength;
        var pageEnd = ThePageEndAmong(
            total, page, FormattableString.Invariant($"Metric series '{query.Id}'"), "sample");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteString("series", query.Id.ToString());
        writer.WriteNumber("total", total);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("samples");
        for (var sample = page.From; sample < pageEnd; sample++)
        {
            WriteTheSample(writer, sampler.GetHistoryAt(series, sample));
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, total);
        writer.WriteEndObject();
    }

    // Every series the world's modules registered, by the name the instrument was created under, in the
    // order they were created. How long a history there is to read is said once, not per series: the
    // sampler holds the same ticks for every series, so every one of them has that many samples.
    private static void WriteTheMetricSeriesOf(World world, StateQuery query, StatePage page, Stream output)
    {
        var sampler = world.Metrics;
        var total = sampler.SeriesCount;
        var pageEnd = ThePageEndAmong(total, page, "The world's metric series", "series");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteNumber("total", total);
        writer.WriteNumber("from", page.From);
        writer.WriteNumber("samples", sampler.HistoryLength);
        writer.WriteStartArray("metrics");
        for (var series = page.From; series < pageEnd; series++)
        {
            writer.WriteStartObject();
            writer.WriteString("series", sampler.GetSeriesName(series));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, total);
        writer.WriteEndObject();
    }

    // A sample of one tick carries that tick and the value it was sampled at. A merged one is the samples
    // over a span of ticks and has no one value of its own, so it carries the span and what those samples
    // came to instead: a reader tells the two apart by which names the object holds.
    private static void WriteTheSample(Utf8JsonWriter writer, MergedSample sample)
    {
        writer.WriteStartObject();
        if (sample.IsOfOneTick)
        {
            writer.WriteNumber("tick", sample.FirstTick);
            writer.WriteNumber("value", sample.Average);
        }
        else
        {
            writer.WriteNumber("firstTick", sample.FirstTick);
            writer.WriteNumber("lastTick", sample.LastTick);
            writer.WriteNumber("least", sample.Least);
            writer.WriteNumber("greatest", sample.Greatest);
            writer.WriteNumber("average", sample.Average);
        }

        writer.WriteEndObject();
    }

    private static int TheSeriesOf(World world, StateQuery query, int pageSize)
    {
        var sampler = world.Metrics;
        var wanted = query.Id.ToString();
        for (var series = 0; series < sampler.SeriesCount; series++)
        {
            if (string.Equals(sampler.GetSeriesName(series), wanted, StringComparison.Ordinal))
            {
                return series;
            }
        }

        var held = WorldState.NamesOnAPage(sampler.SeriesCount, pageSize, sampler.GetSeriesName);

        throw Refused(
            query,
            FormattableString.Invariant($"the world has no metric series '{query.Id}'. It has: {held}"));
    }
}
