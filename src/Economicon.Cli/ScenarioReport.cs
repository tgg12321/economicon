// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <see cref="BenchReport"/> says about one scenario of the pass: the numbers the text report prints for
/// it, whether it passed, what failed, the baseline it was read against and what it said about this pass,
/// which are none and nothing when this machine has no baseline for it yet, what <c>--record</c> stored
/// for it, which is none when nothing was recorded, and what the pass produced, which is none when the
/// scenario says nothing beyond its times.
/// </summary>
internal sealed record ScenarioReport(
    string Scenario,
    bool Passes,
    long MedianNanoseconds,
    long Percentile99Nanoseconds,
    long MaximumNanoseconds,
    int Hitches,
    long AllocatedBytes,
    ScenarioBaseline? Baseline,
    IReadOnlyList<string> Failures,
    IReadOnlyList<string> AgainstTheBaseline,
    RecordedRun? Recorded,
    string? Produced)
{
    /// <summary>
    /// The parallel work the scenario says its tick does: the thread count, the chunk size and the chunk
    /// count. None when it says nothing about it.
    /// </summary>
    public ParallelWork? ParallelWork { get; init; }

    /// <summary>
    /// What the scenario's limit on its median was read against: the other scenario, its median, the ratio
    /// of the two and the most it may be. None when the scenario declares no such limit.
    /// </summary>
    public MedianLimitReading? MedianLimit { get; init; }

    /// <summary>
    /// As wide as the verdict a scenario's line starts with, so the reasons it failed sit under its name.
    /// <see cref="ScenarioComparison"/>'s lines start with the same verdict and are indented the same.
    /// </summary>
    internal const string ReasonIndent = "        ";

    public static ScenarioReport Of(
        ScenarioJudgement judgement, RecordedRun? recorded, string? produced = null) =>
        new(
            judgement.Scenario,
            judgement.Passes,
            judgement.Measurement.MedianNanoseconds,
            judgement.Measurement.Percentile99Nanoseconds,
            judgement.Measurement.MaximumNanoseconds,
            judgement.Measurement.Hitches,
            judgement.Measurement.AllocatedBytes,
            judgement.Baseline,
            judgement.Failures,
            judgement.AgainstTheBaseline,
            recorded,
            produced)
        {
            MedianLimit = judgement.MedianLimit,
        };

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, each reason it failed and what
    /// <c>--record</c> stored for it. <paramref name="recording"/> says whether the run was recording at all:
    /// a run that was not says nothing about recording.
    /// </summary>
    public void WriteTo(TextWriter output, bool recording)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: median {MedianNanoseconds} ns, "
            + $"99th percentile {Percentile99Nanoseconds} ns, maximum {MaximumNanoseconds} ns, "
            + $"hitches {Hitches}, bytes {AllocatedBytes}");
        // A run that was recorded has one complaint, that this machine had no baseline for the scenario, and
        // the line below answers it: the advice to record it would be stale, and a run is never judged
        // against the baseline it recorded itself.
        if (Recorded is null)
        {
            foreach (var reason in Failures)
            {
                output.WriteLine(ReasonIndent + reason);
            }
        }

        // Under the reasons, because the baseline is information and the reasons are the verdict. A run with
        // no baseline here has nothing to say against one.
        foreach (var difference in AgainstTheBaseline)
        {
            output.WriteLine(ReasonIndent + difference);
        }

        // The median as a share of the scenario its limit names, whether or not it is within the limit: the
        // ratio is what a reader of a parallel scenario came for.
        if (MedianLimit is { } limit)
        {
            output.WriteLine(ReasonIndent + limit.LineFor(Scenario, MedianNanoseconds));
        }

        // What the pass made, where the scenario says: it is about this run rather than about a baseline, and
        // a reader of the text report sees exactly what the JSON carries.
        if (Produced is { } made)
        {
            output.WriteLine($"{ReasonIndent}produced {made}");
        }

        WriteWhatRecordingDid(output, recording);
    }

    // The last line of a scenario's report: what --record stored for it, how far it got, or why a run of it
    // could not become a baseline. A run that was not recording says nothing here.
    private void WriteWhatRecordingDid(TextWriter output, bool recording)
    {
        if (Recorded is { Baseline: { } written })
        {
            output.WriteLine(
                $"{ReasonIndent}recorded the baseline of {Scenario} from {Recorded.Run} runs: "
                + $"median {written.MedianNanoseconds} ns, 99th percentile {written.Percentile99Nanoseconds} ns, "
                + $"maximum {written.MaximumNanoseconds} ns. This run was not judged against it.");
        }
        else if (Recorded is { } run)
        {
            output.WriteLine(
                $"{ReasonIndent}recorded run {run.Run} of {run.OfRuns} of the baseline of {Scenario}; "
                + "this run was not judged against a baseline. Run --record again on a quiet machine.");
        }
        else if (recording && Baseline is null)
        {
            output.WriteLine(
                $"{ReasonIndent}not recorded: {Scenario} must be within its own budget and allocate "
                + "nothing before a run of it may become its baseline.");
        }
    }
}
