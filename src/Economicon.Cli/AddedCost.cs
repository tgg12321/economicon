// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a scenario's tick cost over the tick of the scenario its <see cref="Core.BenchmarkScenario.AddedCostOver"/>
/// names, measured earlier in the same pass: the difference in the median, the 99th percentile and the
/// maximum, in nanoseconds. Signed, because the slowest of a hundred ticks is the machine as often as it is
/// the work, so the pair can measure the second one faster. Nothing judges it: a pair is run to report the
/// difference, and the budget that may one day be read against it is the owner's to set
/// (work/m1-jobs/questions.md, Q1).
/// </summary>
/// <param name="OverScenario">The <c>pack:name</c> of the scenario the difference is from.</param>
/// <param name="MedianNanoseconds">What this scenario's median cost over that scenario's.</param>
/// <param name="Percentile99Nanoseconds">What its 99th percentile cost over that scenario's.</param>
/// <param name="MaximumNanoseconds">What its slowest tick cost over that scenario's.</param>
public sealed record AddedCost(
    string OverScenario, long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds)
{
    /// <summary>
    /// What <paramref name="measurement"/> cost over <paramref name="over"/>, the pass of the scenario named
    /// <paramref name="overScenario"/>.
    /// </summary>
    public static AddedCost Of(string overScenario, ScenarioMeasurement measurement, ScenarioMeasurement over)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        ArgumentNullException.ThrowIfNull(over);

        return new(
            overScenario,
            measurement.MedianNanoseconds - over.MedianNanoseconds,
            measurement.Percentile99Nanoseconds - over.Percentile99Nanoseconds,
            measurement.MaximumNanoseconds - over.MaximumNanoseconds);
    }

    /// <summary>The line the text report prints for it under the scenario whose cost it is.</summary>
    public string LineFor(string scenario) =>
        $"{scenario}: it adds median {MedianNanoseconds} ns, 99th percentile {Percentile99Nanoseconds} ns, "
        + $"maximum {MaximumNanoseconds} ns over {OverScenario}.";
}
