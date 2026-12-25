// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One line of a baseline file or of the file of runs beside it: a machine, a scenario, the shape the run was
/// measured under and three times (work/m1-measurement/progress.md, T11;
/// work/m4-frame-bench/progress.md, T8). A baseline file holds one such line per identity; the file of runs
/// holds one per run, so an identity may have several until they make a baseline.
/// </summary>
/// <param name="Machine">The machine the run was measured on.</param>
/// <param name="Scenario">The scenario that was measured, <c>pack:name</c>.</param>
/// <param name="Baseline">The three times the entry holds.</param>
/// <param name="MeasuredUnder">
/// What the run was measured under beyond the machine - the GPU backend, the frame's size, the frames left in
/// flight, the clock the times were taken on - or none for a scenario that declares no shape, whose identity
/// is its name and the machine alone. Two runs whose shapes differ did not measure the same work, so neither
/// is read against the other's baseline (work/m4-frame-bench/goal.md, *Owner-PC baselines*).
/// </param>
internal sealed record BaselineEntry(
    Machine Machine, string Scenario, ScenarioBaseline Baseline, string? MeasuredUnder = null)
{
    public bool Is(Machine machine, string scenario, string? measuredUnder) =>
        Machine == machine
        && string.Equals(Scenario, scenario, StringComparison.Ordinal)
        && string.Equals(MeasuredUnder, measuredUnder, StringComparison.Ordinal);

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

        // Left out of a line with no shape, so every entry recorded before shapes existed is the bytes it
        // always was and the committed file keeps its diff (T8).
        if (MeasuredUnder is { } shape)
        {
            writer.WriteString("measuredUnder", shape);
        }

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
            return new BaselineEntry(machine, scenario, baseline, Shape(root));
        }
        catch (JsonException wrong)
        {
            throw new InvalidOperationException(
                $"Cannot read '{path}' as baselines: line {lineNumber} is not a baseline ({wrong.Message}).", wrong);
        }
    }

    // A shape is absent or it is text that says something: an empty one would match a scenario that declares
    // no shape at all and let unlike work share one identity.
    private static string? Shape(JsonElement entry) =>
        entry.TryGetProperty("measuredUnder", out var value)
            ? value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } shape
                ? shape
                : throw new JsonException("'measuredUnder' is there and is not text saying anything")
            : null;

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
