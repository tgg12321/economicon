// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim;

public static partial class WorldStateJson
{
    // A series is live only: the running world's sampler keeps its last samples and nothing writes them down,
    // so an answer says which ticks it still has rather than pretending to reach back to tick 0.
    private static void WriteTheSamplesOf(World world, StateQuery query, StatePage page, Stream output)
    {
        var series = TheSeriesOf(world, query, page.Size);
        var total = world.Metrics.SampleCount;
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
            writer.WriteStartObject();
            writer.WriteNumber("tick", world.Metrics.GetTick(sample));
            writer.WriteNumber("value", world.Metrics.GetValue(series, sample));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, total);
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
