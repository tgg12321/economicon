// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>
/// What one scenario measured earlier in the same pass, handed to a child that measures a scenario whose
/// limit names it: a child measures one scenario and can measure no other, so the run that started it hands
/// over the three times it is to be read against (<c>MedianLimit</c>, <c>AddedCostLimit</c>). One word of a
/// command line, <c>&lt;pack:name&gt;=&lt;median&gt;,&lt;99th&gt;,&lt;maximum&gt;</c> in nanoseconds, written
/// by the parent and read by the child (progress.md, T5).
/// </summary>
internal sealed record MeasuredEarlier(
    string Scenario, long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds)
{
    /// <summary>The option the word follows, on a child's command line and in the verb's own usage.</summary>
    public const string Option = "--measured-earlier";

    /// <summary>
    /// What <paramref name="word"/> says a scenario measured, or none when it is not one of these words. A
    /// child's command line comes from this engine's own parent, so the only reader of a malformed one is a
    /// person writing the line by hand, who gets the verb's usage.
    /// </summary>
    public static MeasuredEarlier? Of(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        var equals = word.IndexOf('=', StringComparison.Ordinal);
        if (equals <= 0)
        {
            return null;
        }

        var times = word[(equals + 1)..].Split(',');
        return times is [var median, var percentile99, var maximum]
            && Nanoseconds(median) is { } theMedian
            && Nanoseconds(percentile99) is { } the99th
            && Nanoseconds(maximum) is { } theMaximum
            ? new MeasuredEarlier(word[..equals], theMedian, the99th, theMaximum)
            : null;
    }

    /// <summary>
    /// What <paramref name="scenario"/> measured, as the word that hands it to a child. The times are the
    /// three a limit reads; nothing else of a measurement is handed over, because no limit reads a hitch
    /// count or a byte count of the scenario it names (<see cref="AddedCost.Of"/>).
    /// </summary>
    public static MeasuredEarlier Of(string scenario, ScenarioMeasurement measured)
    {
        ArgumentNullException.ThrowIfNull(measured);

        return new MeasuredEarlier(
            scenario,
            measured.MedianNanoseconds,
            measured.Percentile99Nanoseconds,
            measured.MaximumNanoseconds);
    }

    /// <summary>
    /// The measurement a limit of the scenario that names this one is read against. Its hitch count and byte
    /// count are zero because they are not handed over and no limit reads them.
    /// </summary>
    public ScenarioMeasurement Measurement =>
        new(MedianNanoseconds, Percentile99Nanoseconds, MaximumNanoseconds, Hitches: 0, AllocatedBytes: 0);

    /// <summary>The word itself, as a child's command line carries it.</summary>
    public string Word => FormattableString.Invariant(
        $"{Scenario}={MedianNanoseconds},{Percentile99Nanoseconds},{MaximumNanoseconds}");

    // A time of a measurement is whole nanoseconds and never negative, so anything else is not one of these
    // words at all.
    private static long? Nanoseconds(string time) =>
        long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out var nanoseconds)
            ? nanoseconds
            : null;
}
