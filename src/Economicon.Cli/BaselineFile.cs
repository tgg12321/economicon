// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Cli;

/// <summary>
/// The baselines of one file: one entry per identity - a machine, a scenario and the shape the run was
/// measured under - one JSON object per line (work/m1-measurement/progress.md, T11;
/// work/m4-frame-bench/progress.md, T8). The file is committed, so it is written in the same order and
/// with the same bytes whatever order the entries were recorded in.
/// </summary>
public sealed class BaselineFile
{
    private readonly string _path;
    private readonly List<BaselineEntry> _entries = [];

    private BaselineFile(string path) => _path = path;

    /// <summary>The baselines stored in <paramref name="path"/>, none when there is no file yet.</summary>
    /// <exception cref="InvalidOperationException">
    /// The file is not a baseline file, or what is at <paramref name="path"/> cannot be read as one.
    /// </exception>
    public static BaselineFile ReadFrom(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var file = new BaselineFile(path);
        if (!BaselineFiles.Exists(path))
        {
            return file;
        }

        var lines = BaselineFiles.LinesOf(path);
        for (var line = 0; line < lines.Length; line++)
        {
            var entry = BaselineEntry.Read(path, line + 1, lines[line]);
            if (file.Find(entry.Machine, entry.Scenario, entry.MeasuredUnder) is not null)
            {
                throw new InvalidOperationException(
                    $"Cannot read '{path}' as baselines: line {line + 1} and an earlier line both hold a "
                    + $"baseline for '{entry.Scenario}' on {entry.Machine}{Under(entry.MeasuredUnder)}.");
            }

            file._entries.Add(entry);
        }

        return file;
    }

    /// <summary>
    /// The baseline stored for <paramref name="machine"/>, <paramref name="scenario"/> and
    /// <paramref name="measuredUnder"/>, or none. The shape is part of the identity, so a run of unlike work
    /// reads as no baseline here rather than being judged against one that measured something else;
    /// <see cref="StoredUnderOtherShapes"/> says what the file does hold for it.
    /// </summary>
    public ScenarioBaseline? Of(Machine machine, string scenario, string? measuredUnder = null) =>
        Find(machine, scenario, measuredUnder)?.Baseline;

    /// <summary>
    /// The shapes this machine's baselines hold <paramref name="scenario"/> under other than
    /// <paramref name="measuredUnder"/>, in the order the file holds them, and none when there are none or
    /// when the run's own shape is among them. History of other work, which this run is not comparable with
    /// and which is never written over (work/m4-frame-bench/goal.md, *Owner-PC baselines*).
    /// </summary>
    public IReadOnlyList<string> StoredUnderOtherShapes(
        Machine machine, string scenario, string? measuredUnder = null)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(scenario);

        if (Find(machine, scenario, measuredUnder) is not null)
        {
            return [];
        }

        var shapes = new List<string>();
        foreach (var entry in _entries)
        {
            if (entry.Machine == machine && string.Equals(entry.Scenario, scenario, StringComparison.Ordinal))
            {
                shapes.Add(entry.MeasuredUnder ?? NoShape);
            }
        }

        return shapes;
    }

    /// <summary>
    /// Stores a baseline for an identity that has none, and writes the file. A shape the file does not hold
    /// yet is a new entry beside the ones it does, never a replacement for them.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A baseline is already stored for that identity, or the file cannot be written.
    /// </exception>
    public void Record(
        Machine machine, string scenario, ScenarioBaseline baseline, string? measuredUnder = null)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(baseline);

        if (Find(machine, scenario, measuredUnder) is not null)
        {
            throw new InvalidOperationException(
                $"A baseline for '{scenario}' on {machine}{Under(measuredUnder)} is already stored in "
                + $"'{_path}'. A stored baseline is never written over: the owner removes the entry and "
                + "records it again.");
        }

        _entries.Add(new BaselineEntry(machine, scenario, baseline, measuredUnder));
        BaselineFiles.Write(_path, Lines());
    }

    /// <summary>
    /// What a report and a message call the identity of an entry recorded before shapes existed: its name and
    /// its machine are the whole of it (work/m4-frame-bench/progress.md, T8).
    /// </summary>
    public const string NoShape = "no shape";

    /// <summary>
    /// Checks that the file can be written, before a run is measured to record in it
    /// (<see cref="BaselineFiles.CheckCanBeWritten"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">It cannot be written.</exception>
    internal void CheckCanBeWritten() => BaselineFiles.CheckCanBeWritten(_path);

    // The clause every message about an identity ends with, and nothing at all for an entry with no shape:
    // the 65 entries recorded before shapes existed read as they always did.
    private static string Under(string? measuredUnder) =>
        measuredUnder is { } shape ? $" measured under {shape}" : string.Empty;

    private BaselineEntry? Find(Machine machine, string scenario, string? measuredUnder) =>
        _entries.Find(entry => entry.Is(machine, scenario, measuredUnder));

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
            .ThenBy(entry => entry.Scenario, StringComparer.Ordinal)
            .ThenBy(entry => entry.MeasuredUnder, StringComparer.Ordinal);
        foreach (var entry in inFileOrder)
        {
            lines.Append(entry.Json()).Append('\n');
        }

        return lines.ToString();
    }
}
