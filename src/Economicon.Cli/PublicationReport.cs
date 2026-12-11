// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a report says about the publications of a scenario that ran a world with them: the median, 99th
/// percentile and maximum of what the copy took, the rows and bytes it handed over on a tick, how many
/// publications it copied, and how many times each side of the hand-over waited
/// (work/m4-publication/goal.md, *Done when*, item 7). The three times are taken by the rule a tick's are
/// taken by (<see cref="ScenarioMeasurement.AtPercent"/>), so the copy's numbers and its scenario's mean the
/// same thing.
/// </summary>
internal sealed record PublicationReport(
    long MedianNanoseconds,
    long Percentile99Nanoseconds,
    long MaximumNanoseconds,
    long RowsPerTick,
    long BytesPerTick,
    int Copied,
    long SimWaits,
    long ReaderWaits)
{
    /// <summary>
    /// What the publications of one pass cost, from the raw per-tick values the scenario kept. The rows and
    /// the bytes are each the median of their ticks: a world that spawns and removes hands over a different
    /// number on some ticks, and the median is the one a reader came for.
    /// </summary>
    public static PublicationReport Of(ScenarioPublications publications)
    {
        ArgumentNullException.ThrowIfNull(publications);

        var times = publications.CopyNanoseconds.ToArray();
        Array.Sort(times);
        return new PublicationReport(
            times.Length == 0 ? 0 : ScenarioMeasurement.AtPercent(times, 50),
            times.Length == 0 ? 0 : ScenarioMeasurement.AtPercent(times, 99),
            times.Length == 0 ? 0 : times[^1],
            MedianOf(publications.Rows),
            MedianOf(publications.Bytes),
            publications.Copied,
            publications.SimWaits,
            publications.ReaderWaits);
    }

    /// <summary>
    /// The one line the text report gives a scenario's publications: what the copy took, what it handed over
    /// and what the two sides waited. Bounded for a world of any size, as the systems' line is; the JSON
    /// carries the same numbers.
    /// </summary>
    public string TheLine() =>
        FormattableString.Invariant(
            $"publications {Copied}, copy median {MedianNanoseconds} ns, 99th percentile ")
        + FormattableString.Invariant($"{Percentile99Nanoseconds} ns, maximum {MaximumNanoseconds} ns, ")
        + FormattableString.Invariant($"rows {RowsPerTick}, bytes {BytesPerTick}, sim waits {SimWaits}, ")
        + FormattableString.Invariant($"reader waits {ReaderWaits}");

    private static long MedianOf(ReadOnlySpan<long> values)
    {
        if (values.Length == 0)
        {
            return 0;
        }

        var sorted = values.ToArray();
        Array.Sort(sorted);
        return ScenarioMeasurement.AtPercent(sorted, 50);
    }
}
