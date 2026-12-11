// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The blocks that read the same in every report a run leaves: which engine wrote it, which scenario it
/// ran, a world hash, and a set of times as its median, 99th percentile and maximum. <see cref="RunReport"/>
/// writes them for one world and <see cref="SweepReport"/> for a sweep of many, so the two reports say these
/// things in one shape and a reader of either reads them the same way (docs/formats/report-file.md).
/// </summary>
internal static class ReportJson
{
    /// <summary>
    /// A world hash is 64 bits, which is sixteen hexadecimal digits, as <c>econ hash-trail</c> writes it and
    /// as a scenario file's own claims are written in.
    /// </summary>
    public const int HexDigitsOfAHash = 16;

    /// <summary>Which engine wrote the report, and which contract version it speaks.</summary>
    public static void Engine(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteStartObject("engine");
        writer.WriteString("name", EngineInfo.Name);
        writer.WriteNumber("contractVersion", EngineInfo.ContractVersion);
        writer.WriteEndObject();
    }

    /// <summary>
    /// The scenario as the report's run read it, with the settings that were in force and the thread count
    /// the run really ran on.
    /// </summary>
    /// <remarks>
    /// <paramref name="seed"/> is the world's own, or null for a sweep, whose worlds each have a seed of
    /// their own and whose report carries the range they came from instead.
    /// </remarks>
    public static void Scenario(
        Utf8JsonWriter writer, ScenarioFile scenario, WorldSeed? seed, int workerThreads)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(scenario);

        writer.WriteStartObject("scenario");
        writer.WriteString("name", scenario.Name.ToString());
        writer.WriteString("path", scenario.Path);
        if (seed is { } only)
        {
            writer.WriteNumber("seed", only.Value);
        }

        writer.WriteNumber("ticks", scenario.Ticks);
        writer.WriteStartArray("modules");
        foreach (var module in scenario.Modules)
        {
            writer.WriteStartObject();
            writer.WriteString("id", module.Id.ToString());
            writer.WriteString("version", module.Version.ToString());
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        Settings(writer, scenario.Settings, workerThreads);
        writer.WriteEndObject();
    }

    /// <summary>A set of times as the three numbers every report gives them by.</summary>
    public static void ThreeTimes(Utf8JsonWriter writer, TickTimes times)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(times);

        writer.WriteNumber("medianNanoseconds", times.AtPercent(50));
        writer.WriteNumber("percentile99Nanoseconds", times.AtPercent(99));
        writer.WriteNumber("maximumNanoseconds", times.MaximumNanoseconds);
    }

    /// <summary>
    /// A world hash, as the sixteen hexadecimal digits every file of the engine writes one in. Into a buffer
    /// on the stack: a checkpoint of a run whose interval is 1 happens every tick and may not allocate.
    /// </summary>
    public static void Hash(Utf8JsonWriter writer, string field, ulong hash)
    {
        ArgumentNullException.ThrowIfNull(writer);

        Span<char> hex = stackalloc char[HexDigitsOfAHash];
        if (!hash.TryFormat(hex, out _, "x16", CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException($"A 64-bit hash does not fit {HexDigitsOfAHash} hex digits.");
        }

        writer.WriteString(field, hex);
    }

    private static void Settings(Utf8JsonWriter writer, ScenarioSettings settings, int workerThreads)
    {
        writer.WriteStartObject("settings");
        writer.WriteNumber("checkpointInterval", settings.CheckpointInterval);

        // What the file said, which may be nothing: the interval the world really checked at is in the
        // report's own invariants section, where the count of the checks that ran is.
        if (settings.CheckInterval is { } interval)
        {
            writer.WriteNumber("checkInterval", interval);
        }
        else
        {
            writer.WriteNull("checkInterval");
        }

        writer.WriteNumber("bundleLogLines", settings.BundleLogLines);
        writer.WriteNumber("hitchBudgetMicroseconds", settings.HitchBudgetMicroseconds);
        writer.WriteNumber("hitchLimit", settings.HitchLimit);
        writer.WriteNumber("pageSize", settings.PageSize);
        writer.WriteNumber("maximumEntities", settings.MaximumEntities);

        // The count the run really ran on, which is the setting unless the command line said otherwise: the
        // times beside it were measured on these threads, so a reader of the report is told which.
        writer.WriteNumber("workerThreads", workerThreads);
        writer.WriteEndObject();
    }
}
