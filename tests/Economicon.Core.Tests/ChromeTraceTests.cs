// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class ChromeTraceTests
{
    [Test]
    public void Write_ClosedZone_WritesACompleteEventWithStartAndDurationInMicroseconds()
    {
        // Ten timestamp units to the microsecond, as on Windows.
        var time = new FakeTime { Frequency = 10_000_000, Timestamp = 1_234_567 };
        var profiler = new Profiler(time, capacity: 4);
        using (profiler.OpenZone("pathfinding"))
        {
            time.Timestamp += 25;
        }

        var events = EventsOf(profiler);

        Assert.That(events, Is.EqualTo(new[] { new TraceEvent("pathfinding", "X", Start: 123_456.7m, Duration: 2.5m) }));
    }

    private static TraceEvent[] EventsOf(Profiler profiler)
    {
        using var trace = new MemoryStream();
        ChromeTrace.Write(profiler, trace);

        using var document = JsonDocument.Parse(trace.ToArray());
        return [.. document.RootElement.GetProperty("traceEvents").EnumerateArray().Select(ToTraceEvent)];
    }

    private static TraceEvent ToTraceEvent(JsonElement element) => new(
        element.GetProperty("name").GetString()!,
        element.GetProperty("ph").GetString()!,
        element.GetProperty("ts").GetDecimal(),
        element.GetProperty("dur").GetDecimal());

    private sealed record TraceEvent(string Name, string Phase, decimal Start, decimal Duration);
}
