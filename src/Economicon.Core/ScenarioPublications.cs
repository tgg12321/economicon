// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What the publications of the world a benchmark scenario ran cost it, tick by tick: what the copy took in
/// nanoseconds, the rows and the bytes it handed over, how many publications it copied, and how many times
/// each side of the hand-over waited (<see cref="BenchmarkScenario.Publications"/>). A scenario that runs a
/// world with publications reads the three series off that world's own metrics
/// (<c>World.PublicationCopyNanosecondSeries</c> and the two beside it) and counts the reader's waits on its
/// own reader; <c>econ bench</c> takes the median, the 99th percentile and the maximum from the raw values
/// by the rule it takes a tick's by, so one rule gives every number any report of this engine carries.
/// </summary>
public sealed class ScenarioPublications
{
    private readonly long[] _copyNanoseconds;
    private readonly long[] _rows;
    private readonly long[] _bytes;

    /// <summary>What one pass's publications cost.</summary>
    /// <param name="copyNanoseconds">
    /// What the copy took on each tick held, oldest tick first. Held as it is rather than copied: a scenario
    /// makes it once after its pass and hands it over.
    /// </param>
    /// <param name="rows">The rows handed over on each of those ticks.</param>
    /// <param name="bytes">The bytes of the reader's rows filled on each of them.</param>
    /// <param name="copied">How many publications the pass's last tick copied.</param>
    /// <param name="simWaits">
    /// How many times the sim side blocked, spun or retried handing a publication over.
    /// </param>
    /// <param name="readerWaits">How many times the reader side did, counted by the scenario's reader.</param>
    public ScenarioPublications(
        long[] copyNanoseconds, long[] rows, long[] bytes, int copied, long simWaits, long readerWaits)
    {
        ArgumentNullException.ThrowIfNull(copyNanoseconds);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentOutOfRangeException.ThrowIfNegative(copied);
        ArgumentOutOfRangeException.ThrowIfNegative(simWaits);
        ArgumentOutOfRangeException.ThrowIfNegative(readerWaits);

        _copyNanoseconds = copyNanoseconds;
        _rows = rows;
        _bytes = bytes;
        Copied = copied;
        SimWaits = simWaits;
        ReaderWaits = readerWaits;
    }

    /// <summary>What the copy took on each tick held, oldest tick first, in nanoseconds.</summary>
    public ReadOnlySpan<long> CopyNanoseconds => _copyNanoseconds;

    /// <summary>The rows handed over on each of those ticks.</summary>
    public ReadOnlySpan<long> Rows => _rows;

    /// <summary>The bytes of the reader's rows filled on each of them.</summary>
    public ReadOnlySpan<long> Bytes => _bytes;

    /// <summary>How many publications the pass's last tick copied.</summary>
    public int Copied { get; }

    /// <summary>How many times the sim side waited to hand a publication over. The frame's promise is 0.</summary>
    public long SimWaits { get; }

    /// <summary>How many times the reader side waited to take one. The frame's promise is 0.</summary>
    public long ReaderWaits { get; }
}
