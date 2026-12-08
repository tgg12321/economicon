// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// What one pair of runs of the same scenario measured: the median tick of the build `--against` names and
/// the median tick of the build being judged, in whole nanoseconds. A pair keeps its two times and never
/// their quotient, so that ordering pairs by ratio and holding one to the tolerance are exact
/// (work/bench-ab/progress.md, T2).
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct MeasuredPair(long BaseNanoseconds, long HeadNanoseconds)
{
    /// <summary>The ratio new/old as a number, for a report to print. Never what a judgement reads.</summary>
    public double Ratio => (double)HeadNanoseconds / BaseNanoseconds;

    /// <summary>
    /// Whether the judged build's time is more than <paramref name="percent"/> over the base build's: whole
    /// nanoseconds against a whole percent, as <see cref="ScenarioJudgement"/> holds a time to its baseline,
    /// so a ratio exactly at the tolerance is exactly at it and not a rounded double.
    /// </summary>
    // Through 128 bits, because a measured time times 105 passes 64 at a tick of 88 million seconds.
    public bool IsSlowerByMoreThan(int percent) =>
        (Int128)HeadNanoseconds * 100 > (Int128)BaseNanoseconds * (100 + percent);

    /// <summary>
    /// Orders two pairs by their ratio without dividing: a/b against c/d is a*d against c*b, which is exact
    /// where the quotients are not.
    /// </summary>
    // Through 128 bits again: the product of two measured times passes 64 at a tick of four seconds.
    public static int ByRatio(MeasuredPair left, MeasuredPair right) =>
        ((Int128)left.HeadNanoseconds * right.BaseNanoseconds)
            .CompareTo((Int128)right.HeadNanoseconds * left.BaseNanoseconds);
}
