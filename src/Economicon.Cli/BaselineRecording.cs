// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Cli;

/// <summary>
/// The runs of the baselines still being recorded, in a file beside the baselines. A baseline is the median
/// of five runs and each run is a new process (work/m1-measurement/progress.md, T1; questions.md, A8), so
/// <c>econ bench --record</c> stores the numbers of its own run here and the fifth run writes the baseline
/// and drops them. The file is transient: it is gone once nothing is being recorded.
/// </summary>
internal sealed class BaselineRecording
{
    /// <summary>How many runs make a baseline: the median of five, each number on its own (T1).</summary>
    public const int RunsOfABaseline = 5;

    private readonly BaselineFile _baselines;
    private readonly string _path;
    private readonly List<BaselineEntry> _runs = [];

    private BaselineRecording(BaselineFile baselines, string path)
    {
        _baselines = baselines;
        _path = path;
    }

    /// <summary>The file of runs that belongs beside <paramref name="baselineFilePath"/>.</summary>
    public static string FilePathBeside(string baselineFilePath) =>
        Path.ChangeExtension(baselineFilePath, ".recording.jsonl");

    /// <summary>
    /// The runs stored beside <paramref name="baselineFilePath"/>, none when there is no file yet, ready to
    /// record into <paramref name="baselines"/>. Both files it would write are checked here, before anything
    /// is measured: a run that cannot store what it measures does not spend the measurement first (T22).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The file of runs cannot be read, or it or the baseline file cannot be written.
    /// </exception>
    public static BaselineRecording ReadFrom(BaselineFile baselines, string baselineFilePath)
    {
        ArgumentNullException.ThrowIfNull(baselines);

        var path = FilePathBeside(baselineFilePath);
        var recording = new BaselineRecording(baselines, path);
        baselines.CheckCanBeWritten();
        BaselineFiles.CheckCanBeWritten(path);
        if (!BaselineFiles.Exists(path))
        {
            return recording;
        }

        var lines = BaselineFiles.LinesOf(path);
        for (var line = 0; line < lines.Length; line++)
        {
            recording._runs.Add(BaselineEntry.Read(path, line + 1, lines[line]));
        }

        return recording;
    }

    /// <summary>
    /// Stores the times of one run of <paramref name="scenario"/> on <paramref name="machine"/> under
    /// <paramref name="measuredUnder"/> and, when they are the last run the baseline needed, records the
    /// median of the runs as its baseline. Runs are gathered under the whole identity, shape and all: runs
    /// of unlike work never make one baseline between them.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A baseline is already stored for that identity, or a file cannot be written.
    /// </exception>
    public RecordedRun Store(
        Machine machine, string scenario, ScenarioMeasurement measurement, string? measuredUnder)
    {
        var run = new ScenarioBaseline(
            measurement.MedianNanoseconds, measurement.Percentile99Nanoseconds, measurement.MaximumNanoseconds);
        _runs.Add(new BaselineEntry(machine, scenario, run, measuredUnder));
        var stored = RunsOf(machine, scenario, measuredUnder);
        if (stored.Count < RunsOfABaseline)
        {
            Write();
            return new RecordedRun(stored.Count, RunsOfABaseline, Baseline: null);
        }

        // The baseline is written before the runs it was taken from are dropped: a run that stops in between
        // leaves the runs to be seen, never a baseline nothing stands behind.
        var baseline = ScenarioBaseline.MedianOf(stored);
        _baselines.Record(machine, scenario, baseline, measuredUnder);
        _runs.RemoveAll(entry => entry.Is(machine, scenario, measuredUnder));
        Write();
        return new RecordedRun(stored.Count, RunsOfABaseline, baseline);
    }

    private List<ScenarioBaseline> RunsOf(Machine machine, string scenario, string? measuredUnder)
    {
        var runs = new List<ScenarioBaseline>();
        foreach (var entry in _runs)
        {
            if (entry.Is(machine, scenario, measuredUnder))
            {
                runs.Add(entry.Baseline);
            }
        }

        return runs;
    }

    // In the order the runs were stored, so the file reads as what happened. It is deleted once it holds
    // nothing: a folder with no file in it is how "nothing is being recorded" looks.
    private void Write()
    {
        if (_runs.Count == 0)
        {
            BaselineFiles.Delete(_path);
            return;
        }

        var lines = new StringBuilder();
        foreach (var entry in _runs)
        {
            lines.Append(entry.Json()).Append('\n');
        }

        BaselineFiles.Write(_path, lines.ToString());
    }
}
