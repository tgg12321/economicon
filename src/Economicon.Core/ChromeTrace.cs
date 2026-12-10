// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Core;

/// <summary>Writes a profiler's zones in the Chrome trace event format, which Perfetto opens.</summary>
public static class ChromeTrace
{
    // A complete event ("X") is one zone with its start and duration: one record, one event, in any order.
    private const string CompleteEvent = "X";
    private const string Category = "zone";

    // The format puts every event on a thread of a process. A profiler is one process; each thread that
    // closed zones is a track of its own, numbered from 1 for the thread the profiler belongs to.
    private const int OnlyProcess = 1;
    private const int FirstThread = 1;

    // The format's times are in microseconds and may have a fraction; a zone is often shorter than one.
    private const decimal MicrosecondsPerSecond = 1_000_000m;

    public static void Write(Profiler profiler, Stream output)
    {
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteStartArray("traceEvents");
        for (var i = 0; i < profiler.RecordCount; i++)
        {
            WriteCompleteEvent(writer, profiler.GetRecord(i), profiler.TimestampFrequency);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteCompleteEvent(Utf8JsonWriter writer, ZoneRecord zone, long frequency)
    {
        writer.WriteStartObject();
        writer.WriteString("name", zone.Name);
        writer.WriteString("cat", Category);
        writer.WriteString("ph", CompleteEvent);
        writer.WriteNumber("pid", OnlyProcess);
        writer.WriteNumber("tid", FirstThread + zone.ThreadNumber);
        writer.WriteNumber("ts", Microseconds(zone.Start, frequency));
        writer.WriteNumber("dur", Microseconds(zone.Duration, frequency));
        writer.WriteEndObject();
    }

    // In decimal, so the product cannot overflow as it would in a long (after 2.6 hours of a nanosecond
    // clock) and no float is involved.
    private static decimal Microseconds(long timestampUnits, long frequency) =>
        timestampUnits * MicrosecondsPerSecond / frequency;
}
