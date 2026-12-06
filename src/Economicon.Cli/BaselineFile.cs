// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The baselines of one file: one entry per machine and scenario, one JSON object per line
/// (work/m1-measurement/progress.md, T11). The file is committed, so it is written in the same order and
/// with the same bytes whatever order the entries were recorded in.
/// </summary>
public sealed class BaselineFile
{
    private static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _path;
    private readonly List<Entry> _entries = [];

    private BaselineFile(string path) => _path = path;

    /// <summary>The baselines stored in <paramref name="path"/>, none when there is no file yet.</summary>
    /// <exception cref="InvalidOperationException">The file is not a baseline file.</exception>
    public static BaselineFile ReadFrom(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var file = new BaselineFile(path);
        if (!File.Exists(path))
        {
            return file;
        }

        var lines = File.ReadAllLines(path);
        for (var line = 0; line < lines.Length; line++)
        {
            var entry = Read(path, line + 1, lines[line]);
            if (file.Find(entry.Machine, entry.Scenario) is not null)
            {
                throw new InvalidOperationException(
                    $"Cannot read '{path}' as baselines: line {line + 1} and an earlier line both hold a "
                    + $"baseline for '{entry.Scenario}' on {entry.Machine}.");
            }

            file._entries.Add(entry);
        }

        return file;
    }

    /// <summary>The baseline stored for <paramref name="machine"/> and <paramref name="scenario"/>, or none.</summary>
    public ScenarioBaseline? Of(Machine machine, string scenario) => Find(machine, scenario)?.Baseline;

    /// <summary>Stores a baseline for a machine and scenario that has none, and writes the file.</summary>
    /// <exception cref="InvalidOperationException">A baseline is already stored for them.</exception>
    public void Record(Machine machine, string scenario, ScenarioBaseline baseline)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(baseline);

        if (Find(machine, scenario) is not null)
        {
            throw new InvalidOperationException(
                $"A baseline for '{scenario}' on {machine} is already stored in '{_path}'. A stored baseline "
                + "is never written over: the owner removes the entry and records it again.");
        }

        _entries.Add(new Entry(machine, scenario, baseline));
        File.WriteAllText(_path, Lines(), Utf8WithoutByteOrderMark);
    }

    // Every complaint about the contents is raised as a JsonException and caught here, so the one message
    // names the file and the line: a file that cannot be read is an error, never an empty set of baselines.
    private static Entry Read(string path, int lineNumber, string line)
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
            return new Entry(machine, scenario, baseline);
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

    private Entry? Find(Machine machine, string scenario) =>
        _entries.Find(entry =>
            entry.Machine == machine && string.Equals(entry.Scenario, scenario, StringComparison.Ordinal));

    // Sorted by machine and then scenario, with '\n' ends: a recorded baseline is one added line in the diff,
    // among the other lines of the same machine, whenever it was recorded.
    private string Lines()
    {
        var lines = new StringBuilder();
        var inFileOrder = _entries
            .OrderBy(entry => entry.Machine.Cpu, StringComparer.Ordinal)
            .ThenBy(entry => entry.Machine.Architecture, StringComparer.Ordinal)
            .ThenBy(entry => entry.Machine.Os, StringComparer.Ordinal)
            .ThenBy(entry => entry.Machine.LogicalProcessors)
            .ThenBy(entry => entry.Scenario, StringComparer.Ordinal);
        foreach (var entry in inFileOrder)
        {
            lines.Append(entry.Json()).Append('\n');
        }

        return lines.ToString();
    }

    private sealed record Entry(Machine Machine, string Scenario, ScenarioBaseline Baseline)
    {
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
    }
}
