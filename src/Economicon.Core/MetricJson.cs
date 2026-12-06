// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Core;

/// <summary>Writes a sampler's series as JSON: the ticks held, once, and each series' value for every one.</summary>
public static class MetricJson
{
    public static void Write(MetricSampler sampler, Stream output)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteStartArray("ticks");
        for (var sample = 0; sample < sampler.SampleCount; sample++)
        {
            writer.WriteNumberValue(sampler.GetTick(sample));
        }

        writer.WriteEndArray();
        writer.WriteStartArray("series");
        foreach (var series in SeriesInNameOrder(sampler))
        {
            WriteSeries(writer, sampler, series);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    // The sampler holds series in the order their instruments were created, which depends on the order code
    // happened to run in. Ordinal order of the names is the same for every run, machine and culture.
    private static int[] SeriesInNameOrder(MetricSampler sampler)
    {
        var names = new string[sampler.SeriesCount];
        var series = new int[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = sampler.GetSeriesName(i);
            series[i] = i;
        }

        Array.Sort(names, series, StringComparer.Ordinal);
        return series;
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
