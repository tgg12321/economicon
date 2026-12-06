// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Benchmarks;

/// <summary>
/// What the measured ticks of one <c>diag-load</c> run cost: the time of a tick, and the bytes allocated over
/// all of them, on the thread that ran them and in the whole process.
/// </summary>
public sealed record DiagLoadCost(
    TimeSpan Median, TimeSpan Percentile99, TimeSpan Maximum, long ThreadBytes, long ProcessBytes)
{
    // The budget of goal m0-diagnostics (Performance), on the owner's PC: the median is 3% of a 6.9 ms frame.
    private static readonly TimeSpan MedianBudget = TimeSpan.FromMicroseconds(200);
    private static readonly TimeSpan Percentile99Budget = TimeSpan.FromMicroseconds(400);
    private static readonly TimeSpan MaximumBudget = TimeSpan.FromMicroseconds(2_000);

    /// <summary>
    /// Whether the ticks kept to the budget. The process's bytes are not judged: the tick runs on one thread,
    /// and the runtime's own threads allocate a few KB now and then (progress.md of m0-diagnostics, T7).
    /// </summary>
    public bool IsWithinBudget =>
        Median <= MedianBudget && Percentile99 <= Percentile99Budget && Maximum <= MaximumBudget && ThreadBytes == 0;

    public static DiagLoadCost Of(IEnumerable<TimeSpan> tickTimes, long threadBytes, long processBytes)
    {
        var sorted = tickTimes.Order().ToArray();
        return new DiagLoadCost(AtPercent(sorted, 50), AtPercent(sorted, 99), sorted[^1], threadBytes, processBytes);
    }

    /// <summary>The numbers and the budget as text, and whether the budget is met.</summary>
    public string Describe() => string.Create(
        CultureInfo.InvariantCulture,
        $"""
        median {Microseconds(Median):F1} us, 99th percentile {Microseconds(Percentile99):F1} us, maximum {Microseconds(Maximum):F1} us; allocated {ThreadBytes} B on the tick's thread, {ProcessBytes} B in the whole process
        budget: median {Microseconds(MedianBudget):F0} us, 99th percentile {Microseconds(Percentile99Budget):F0} us, maximum {Microseconds(MaximumBudget):F0} us, 0 B on the tick's thread: {(IsWithinBudget ? "met" : "NOT MET")}
        """).ReplaceLineEndings("\n");

    // Nearest rank: the shortest time that at least that share of the ticks kept to.
    private static TimeSpan AtPercent(TimeSpan[] sorted, int percent) => sorted[(((sorted.Length * percent) + 99) / 100) - 1];

    private static double Microseconds(TimeSpan time) => time.TotalMicroseconds;
}
