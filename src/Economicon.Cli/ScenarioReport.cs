// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <see cref="BenchReport"/> says about one scenario of the pass: the numbers the text report prints for
/// it, whether it passed, what failed, the baseline it was compared with, which is none when this machine
/// has none for it yet, and what <c>--record</c> stored for it, which is none when nothing was recorded.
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
    RecordedRun? Recorded)
{
    public static ScenarioReport Of(ScenarioJudgement judgement, RecordedRun? recorded) =>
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
            recorded);
}
