// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// Where two recorded runs first part ways, as JSON: the tick, the stores that differ at it, the checkpoint
/// interval the trails were compared at and the stretch of ticks they pointed at, how far each run was
/// re-simulated and how many re-simulations it took, what the whole search took in milliseconds, and the
/// page of differences at that tick in the shape <c>econ diff</c> prints.
/// </summary>
internal static class BisectReportJson
{
    public static void Write(
        RunDivergence divergence,
        int interval,
        (string First, string Second)? snapshots,
        long milliseconds,
        Stream output)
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
        writer.WriteNumber("reSimulations", divergence.ReSimulations);

        // Beside the counts and not among them: the counts are the same on every machine and the goal bounds
        // them, while this is wall time, which grows with the tick the runs part ways at and has no budget
        // (goal.md, Performance).
        writer.WriteNumber("milliseconds", milliseconds);
        WriteSnapshots(writer, snapshots);
        writer.WritePropertyName("differences");
        DiffReportJson.WriteTo(writer, divergence.Differences);
        writer.WriteEndObject();
    }

    // Where the two worlds at the differing tick were written, so a tool reads them back with econ diff
    // without being told the names: null where none were asked for, and where the runs never part ways.
    private static void WriteSnapshots(Utf8JsonWriter writer, (string First, string Second)? snapshots)
    {
        if (snapshots is not { } written)
        {
            writer.WriteNull("snapshots");
            return;
        }

        writer.WriteStartObject("snapshots");
        writer.WriteString("first", written.First);
        writer.WriteString("second", written.Second);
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
