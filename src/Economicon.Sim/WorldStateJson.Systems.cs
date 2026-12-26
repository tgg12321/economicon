// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim;

public static partial class WorldStateJson
{
    private const long NanosecondsPerSecond = 1_000_000_000;

    // Every system the world runs with what its ticks cost, gathered under the module that brought it: a
    // profiler screen shows the systems by module, so the grouping is the answer's and not something every
    // reader works out again (work/m5-inspector-profiler/goal.md, Profiler view). A world times every system
    // of every tick whatever the profiler is doing (World.GetSystemTime), so this reads what is already
    // there and switches nothing on.
    private static void WriteTheSystems(World world, StateQuery query, StatePage page, Stream output)
    {
        var pageEnd = ThePageEndAmong(world.SystemCount, page, "The world's systems", "system");
        var grouped = SystemsGroupedByModule(world);
        var times = new long[world.TimedTickCount];

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteNumber("total", world.SystemCount);
        writer.WriteNumber("from", page.From);

        // Said once, as the metric listing says its history length: a world times every system over the same
        // ticks, so the three numbers of every system below are of this many of them.
        writer.WriteNumber("ticksTimed", world.TimedTickCount);
        writer.WriteStartArray("modules");
        var module = default(NamespacedId);
        var opened = false;
        for (var at = page.From; at < pageEnd; at++)
        {
            var order = grouped[at];
            var brought = world.GetModule(order);
            if (!opened || brought != module)
            {
                CloseTheModule(writer, opened);
                writer.WriteStartObject();
                writer.WriteString("module", brought.ToString());
                writer.WriteStartArray("systems");
                module = brought;
                opened = true;
            }

            WriteTheSystem(writer, world, order, times);
        }

        CloseTheModule(writer, opened);
        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, world.SystemCount);
        writer.WriteEndObject();
    }

    private static void CloseTheModule(Utf8JsonWriter writer, bool opened)
    {
        if (!opened)
        {
            return;
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteTheSystem(Utf8JsonWriter writer, World world, int order, long[] times)
    {
        for (var tick = 0; tick < times.Length; tick++)
        {
            times[tick] = world.GetSystemTime(order, tick);
        }

        var latest = times.Length == 0 ? 0 : times[^1];
        Array.Sort(times);

        // The middle reading of the ticks held, and the upper of the two middles where the count is even:
        // every number answered is then a time a tick really took, and no two readings are averaged into one
        // the run never saw (work/m5-inspector-profiler/questions.md, the systems answer).
        var median = times.Length == 0 ? 0 : times[times.Length / 2];
        var worst = times.Length == 0 ? 0 : times[^1];

        writer.WriteStartObject();
        writer.WriteString("system", world.GetSystem(order).ToString());

        // The same spelling a run report writes a phase in (Economicon.Cli.RunReport), so one phase reads one
        // way wherever the engine writes it down.
        writer.WriteString("phase", world.GetPhase(order).ToString());
        writer.WriteNumber("order", order);
        writer.WriteNumber("latestNanoseconds", Nanoseconds(latest, world.TimestampFrequency));
        writer.WriteNumber("medianNanoseconds", Nanoseconds(median, world.TimestampFrequency));
        writer.WriteNumber("worstNanoseconds", Nanoseconds(worst, world.TimestampFrequency));
        writer.WriteEndObject();
    }

    // The systems in run order, gathered under the module that brought each: the modules in the order their
    // first system runs, and each module's systems in run order. Built by walking the run order and never by
    // grouping through a dictionary, whose order differs between processes (.claude/rules/determinism.md).
    private static int[] SystemsGroupedByModule(World world)
    {
        var grouped = new int[world.SystemCount];
        var gathered = 0;
        for (var order = 0; order < world.SystemCount; order++)
        {
            if (AlreadyGathered(world, grouped, gathered, order))
            {
                continue;
            }

            var module = world.GetModule(order);
            for (var same = order; same < world.SystemCount; same++)
            {
                if (world.GetModule(same) == module)
                {
                    grouped[gathered++] = same;
                }
            }
        }

        return grouped;
    }

    private static bool AlreadyGathered(World world, int[] grouped, int gathered, int order)
    {
        var module = world.GetModule(order);
        for (var at = 0; at < gathered; at++)
        {
            if (world.GetModule(grouped[at]) == module)
            {
                return true;
            }
        }

        return false;
    }

    // Timestamp units of the world's own clock as nanoseconds: the whole seconds first and the remainder
    // after them, because the remainder is under the frequency and so cannot overflow when it is scaled,
    // while scaling a long run's whole count of units would.
    private static long Nanoseconds(long timestamps, long frequency) =>
        ((timestamps / frequency) * NanosecondsPerSecond)
        + ((timestamps % frequency) * NanosecondsPerSecond / frequency);
}
