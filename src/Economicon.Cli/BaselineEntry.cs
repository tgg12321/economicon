// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One line of a baseline file or of the file of runs beside it: a machine, a scenario and three times
/// (work/m1-measurement/progress.md, T11). A baseline file holds one such line per machine and scenario; the
/// file of runs holds one per run, so a machine and scenario may have several until they make a baseline.
/// </summary>
internal sealed record BaselineEntry(Machine Machine, string Scenario, ScenarioBaseline Baseline)
{
    public bool Is(Machine machine, string scenario) =>
        Machine == machine && string.Equals(Scenario, scenario, StringComparison.Ordinal);

    public string Json()
    {
        var json = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(json);
        writer.WriteStartObject();
        writer.WriteString("scenario", Scenario);
        writer.WriteString("cpu", Machine.Cpu);
        writer.WriteString("architecture", Machine.Architecture);
        writer.WriteString("os", Machine.Os);
        writer.WriteNumber("logicalProcessors", Machine.LogicalProcessors);
        writer.WriteNumber("medianNanoseconds", Baseline.MedianNanoseconds);
        writer.WriteNumber("percentile99Nanoseconds", Baseline.Percentile99Nanoseconds);
        writer.WriteNumber("maximumNanoseconds", Baseline.MaximumNanoseconds);
        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(json.WrittenSpan);
    }

    /// <summary>The entry one line of <paramref name="path"/> holds.</summary>
    /// <exception cref="InvalidOperationException">The line is not an entry.</exception>
    // Every complaint about the contents is raised as a JsonException and caught here, so the one message
    // names the file and the line: a file that cannot be read is an error, never an empty set of baselines.
    public static BaselineEntry Read(string path, int lineNumber, string line)
    {
        try
        {
            using var entry = JsonDocument.Parse(line);
            var root = entry.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("a baseline is a JSON object");
            }

            var scenario = Text(root, "scenario");
            var machine = new Machine(
                Text(root, "cpu"),
                Text(root, "architecture"),
                Text(root, "os"),
                (int)Number(root, "logicalProcessors", least: 1, most: int.MaxValue));
            var baseline = new ScenarioBaseline(
                Number(root, "medianNanoseconds", least: 0, most: long.MaxValue),
                Number(root, "percentile99Nanoseconds", least: 0, most: long.MaxValue),
                Number(root, "maximumNanoseconds", least: 0, most: long.MaxValue));
            return new BaselineEntry(machine, scenario, baseline);
        }
        catch (JsonException wrong)
        {
            throw new InvalidOperationException(
                $"Cannot read '{path}' as baselines: line {lineNumber} is not a baseline ({wrong.Message}).", wrong);
        }
    }

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : throw new JsonException($"'{name}' is missing or is not text");

    private static long Number(JsonElement entry, string name, long least, long most) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number) && number >= least && number <= most
            ? number
            : throw new JsonException($"'{name}' is missing or is not a whole number from {least} to {most}");
}
