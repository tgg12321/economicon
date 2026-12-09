// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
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
        var profiler = new Profiler(time, capacity: 4) { Capturing = true };
        using (profiler.OpenZone("pathfinding"))
        {
            time.Timestamp += 25;
        }

        var events = EventsOf(profiler);

        Assert.That(events, Is.EqualTo(new[] { new TraceEvent("pathfinding", "X", Start: 123_456.7m, Duration: 2.5m) }));
    }

    [Test]
    public void Write_ClosedZone_PutsTheEventOnOneThreadOfOneProcessUnderACategory()
    {
        var time = new FakeTime();
        var profiler = new Profiler(time, capacity: 4) { Capturing = true };
        profiler.OpenZone("pathfinding").Dispose();

        using var document = JsonDocument.Parse(TraceOf(profiler));
        var traceEvent = document.RootElement.GetProperty("traceEvents")[0];

        Assert.That(traceEvent.GetProperty("cat").GetString(), Is.EqualTo("zone"));
        Assert.That(traceEvent.GetProperty("pid").GetInt32(), Is.EqualTo(1));
        Assert.That(traceEvent.GetProperty("tid").GetInt32(), Is.EqualTo(1));
    }

    [Test]
    public void Write_NestedZones_WritesEachWithItsOwnStartAndDuration()
    {
        var time = new FakeTime { Timestamp = 10 };
        var profiler = new Profiler(time, capacity: 4) { Capturing = true };
        using (profiler.OpenZone("market"))
        {
            time.Timestamp = 12;
            using (profiler.OpenZone("bids"))
            {
                time.Timestamp = 15;
            }

            time.Timestamp = 30;
        }

        var events = EventsOf(profiler);

        Assert.That(events, Is.EqualTo(new[]
        {
            new TraceEvent("bids", "X", Start: 12, Duration: 3),
            new TraceEvent("market", "X", Start: 10, Duration: 20),
        }));
    }

    [Test]
    public void Write_MoreZonesClosedThanCapacity_WritesTheOnesStillHeld()
    {
        var time = new FakeTime();
        var profiler = new Profiler(time, capacity: 2) { Capturing = true };
        string[] names = ["a", "b", "c"];
        foreach (var name in names)
        {
            using (profiler.OpenZone(name))
            {
                time.Timestamp++;
            }
        }

        var events = EventsOf(profiler);

        Assert.That(events, Is.EqualTo(new[]
        {
            new TraceEvent("b", "X", Start: 1, Duration: 1),
            new TraceEvent("c", "X", Start: 2, Duration: 1),
        }));
    }

    // A nanosecond clock, as on Linux and macOS, long after boot: the start times a million no longer fits a long.
    [Test]
    public void Write_StartTooLargeToMultiplyInALong_IsStillExact()
    {
        var time = new FakeTime { Frequency = 1_000_000_000, Timestamp = 9_000_000_000_000_123 };
        var profiler = new Profiler(time, capacity: 4) { Capturing = true };
        using (profiler.OpenZone("pathfinding"))
        {
            time.Timestamp += 33;
        }

        var events = EventsOf(profiler);

        Assert.That(
            events,
            Is.EqualTo(new[] { new TraceEvent("pathfinding", "X", Start: 9_000_000_000_000.123m, Duration: 0.033m) }));
    }

    [Test]
    public void Write_NameWithCharactersJsonMustEscape_EscapesThem()
    {
        const string name = "say \"hi\" \\ tab\there\nnext\u0001 é";
        var profiler = new Profiler(new FakeTime(), capacity: 4) { Capturing = true };
        profiler.OpenZone(name).Dispose();

        var trace = Encoding.UTF8.GetString(TraceOf(profiler));

        // Which escape is used is the writer's choice; the parser reads the name back whichever it is.
        Assert.That(EventsOf(profiler)[0].Name, Is.EqualTo(name));
        Assert.That(
            trace,
            Does.Not.Contain("\"hi\"").And.Not.Contain("\t").And.Not.Contain("\n").And.Not.Contain("\u0001"));
    }

    [Test]
    public void Write_NoProfiler_ThrowsNamingProfiler()
    {
        Assert.That(
            () => ChromeTrace.Write(null!, new MemoryStream()),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("profiler"));
    }

    [Test]
    public void Write_NoOutput_ThrowsNamingOutput()
    {
        var profiler = new Profiler(new FakeTime(), capacity: 4) { Capturing = true };

        Assert.That(
            () => ChromeTrace.Write(profiler, null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("output"));
    }

    private static TraceEvent[] EventsOf(Profiler profiler)
    {
        using var document = JsonDocument.Parse(TraceOf(profiler));
        return [.. document.RootElement.GetProperty("traceEvents").EnumerateArray().Select(ToTraceEvent)];
    }

    private static byte[] TraceOf(Profiler profiler)
    {
        using var trace = new MemoryStream();
        ChromeTrace.Write(profiler, trace);
        return trace.ToArray();
    }

    private static TraceEvent ToTraceEvent(JsonElement element) => new(
        element.GetProperty("name").GetString()!,
        element.GetProperty("ph").GetString()!,
        element.GetProperty("ts").GetDecimal(),
        element.GetProperty("dur").GetDecimal());

    private sealed record TraceEvent(string Name, string Phase, decimal Start, decimal Duration);
}
