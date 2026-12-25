// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What the GPU-inclusive frames of a pass came to, beside the CPU times the pass was judged on: the median,
/// the 99th percentile and the longest of the intervals between its own frames' completions, in nanoseconds.
/// Reported and judged by nothing, because a hosted software driver's frame time is the driver's speed and
/// not the engine's, and the owner's frame budgets are about his own GPU
/// (work/m4-frame-bench/goal.md, "do not judge hosted software rendering against the owner's GPU budgets").
/// None for a pass timed on those intervals itself, whose own three times are these.
/// </summary>
internal sealed record GpuInclusiveFrames(
    long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds)
{
    /// <summary>
    /// How these times were taken, said in the report beside them: a reader of a nightly run has to know
    /// that the engine timed the GPU by the fences it waits on and not by a GPU timestamp query, which SDL's
    /// GPU API does not expose (<see cref="Render.FenceObservation"/>).
    /// </summary>
    public const string TheCompletionFences = "the renderer's completion fences";

    /// <summary>
    /// How these times were taken, as a field of the report rather than a constant only the engine knows:
    /// a reader of the JSON is told the method beside the numbers (<see cref="TheCompletionFences"/>).
    /// </summary>
    public string MeasuredBy { get; } = TheCompletionFences;

    /// <summary>The line the text report prints for them, in the nanoseconds every other time is in.</summary>
    public string TheLine() => FormattableString.Invariant(
        $"GPU-inclusive frames by {MeasuredBy}: median {MedianNanoseconds} ns, 99th percentile {Percentile99Nanoseconds} ns, maximum {MaximumNanoseconds} ns, judged by nothing");
}
