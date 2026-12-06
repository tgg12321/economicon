// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Core;

/// <summary>Writes a sampler's series as JSON: the ticks held, once, and each series' value for every one.</summary>
public static class MetricJson
{
    public static void Write(MetricSampler sampler, Stream output)
    {
        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteStartArray("ticks");
        for (var sample = 0; sample < sampler.SampleCount; sample++)
        {
            writer.WriteNumberValue(sampler.GetTick(sample));
        }

        writer.WriteEndArray();
        writer.WriteStartArray("series");
        for (var series = 0; series < sampler.SeriesCount; series++)
        {
            WriteSeries(writer, sampler, series);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteSeries(Utf8JsonWriter writer, MetricSampler sampler, int series)
    {
        writer.WriteStartObject();
        writer.WriteString("name", sampler.GetSeriesName(series));
        writer.WriteStartArray("values");
        for (var sample = 0; sample < sampler.SampleCount; sample++)
        {
            writer.WriteNumberValue(sampler.GetValue(series, sample));
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
