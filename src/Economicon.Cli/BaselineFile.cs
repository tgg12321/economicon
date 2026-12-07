// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Cli;

/// <summary>
/// The baselines of one file: one entry per machine and scenario, one JSON object per line
/// (work/m1-measurement/progress.md, T11). The file is committed, so it is written in the same order and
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
    /// <exception cref="InvalidOperationException">
    /// A baseline is already stored for them, or the file cannot be written.
    /// </exception>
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

        _entries.Add(new BaselineEntry(machine, scenario, baseline));
        BaselineFiles.Write(_path, Lines());
    }

    /// <summary>
    /// Checks that the file can be written, before a run is measured to record in it
    /// (<see cref="BaselineFiles.CheckCanBeWritten"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">It cannot be written.</exception>
    internal void CheckCanBeWritten() => BaselineFiles.CheckCanBeWritten(_path);

    private BaselineEntry? Find(Machine machine, string scenario) =>
        _entries.Find(entry => entry.Is(machine, scenario));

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
}
