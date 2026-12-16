// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// Where two recorded runs first part ways, as JSON: the tick, the stores that differ at it, the checkpoint
/// interval the trails were compared at and the stretch of ticks they pointed at, how far each run was
/// re-simulated, and the page of differences at that tick in the shape <c>econ diff</c> prints.
/// </summary>
internal static class BisectReportJson
{
    public static void Write(RunDivergence divergence, int interval, Stream output)
    {
        ArgumentNullException.ThrowIfNull(divergence);
        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();

        // A tool reads the same first field whichever answer it got, as a replay's summary and its refusal
        // both open with one (work/m2-replays).
        writer.WriteBoolean("pass", divergence.Tick is null);
        WriteTick(writer, "tick", divergence.Tick);
        writer.WriteStartArray("stores");
        foreach (var store in divergence.Stores)
        {
            writer.WriteStringValue(store.ToString());
        }

        writer.WriteEndArray();
        writer.WriteNumber("checkpointInterval", interval);
        writer.WriteNumber("checkpointsCompared", divergence.CheckpointsCompared);
        WriteTick(writer, "intervalFrom", divergence.IntervalFrom);
        WriteTick(writer, "intervalTo", divergence.IntervalTo);
        writer.WriteNumber("firstTicks", divergence.FirstTicks);
        writer.WriteNumber("secondTicks", divergence.SecondTicks);
        writer.WritePropertyName("differences");
        DiffReportJson.WriteTo(writer, divergence.Differences);
        writer.WriteEndObject();
    }

    private static void WriteTick(Utf8JsonWriter writer, string name, long? tick)
    {
        if (tick is { } at)
        {
            writer.WriteNumber(name, at);
        }
        else
        {
            writer.WriteNull(name);
        }
    }
}
