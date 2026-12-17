// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace Economicon.Cli;

/// <summary>One <c>econ bisect</c> command line, once it has been read and found to be one.</summary>
internal sealed record BisectOptions
{
    /// <summary>The run folder or replay file of the run the report calls the first.</summary>
    public required string First { get; init; }

    /// <summary>The run folder or replay file of the run the report calls the second.</summary>
    public required string Second { get; init; }

    public required bool Json { get; init; }

    /// <summary>How many of the differences at the differing tick to print.</summary>
    public required int Limit { get; init; }

    /// <summary>Which difference the page starts at.</summary>
    public required int From { get; init; }

    /// <summary>
    /// The folder both worlds at the first differing tick are written into as snapshots, or null where none
    /// was asked for.
    /// </summary>
    public string? Snapshots { get; init; }

    /// <summary>How many tick workers each of the two playbacks runs on, or null for the default.</summary>
    public int? Threads { get; init; }

    /// <summary>
    /// Where each pack of the content both runs' worlds read lies, in the order they were named. Both
    /// recordings are of the same scenario, so one list serves both re-simulations.
    /// </summary>
    public ImmutableArray<string> Packs { get; init; } = [];

    /// <summary>
    /// These options, or null with <paramref name="whyNot"/> saying what is wrong with the command line
    /// where it is not one this verb understands, and null for <paramref name="whyNot"/> too where only its
    /// usage says it.
    /// </summary>
    public static BisectOptions? Parse(string[] options, out string? whyNot)
    {
        ArgumentNullException.ThrowIfNull(options);
        whyNot = null;

        // An option where either run should be is a command line that named too few runs, not a run.
        if (options is not [var first, var second, ..] || IsAnOption(first) || IsAnOption(second))
        {
            return null;
        }

        var chosen = Default(first, second);
        var rest = options.AsSpan(2);
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    chosen = chosen with { Json = true };
                    rest = rest[1..];
                    break;
                case ["--limit", var count, ..]
                    when IsACountBetween(count, 1, SnapshotBounds.LargestLimit, out var limit):
                    chosen = chosen with { Limit = limit };
                    rest = rest[2..];
                    break;
                case ["--from", var index, ..] when IsACountBetween(index, 0, int.MaxValue, out var from):
                    chosen = chosen with { From = from };
                    rest = rest[2..];
                    break;
                case ["--snapshots", var folder, ..] when !IsAnOption(folder):
                    chosen = chosen with { Snapshots = folder };
                    rest = rest[2..];
                    break;
                case ["--threads", var count, ..] when Program.IsAThreadCount(count, out var threads):
                    chosen = chosen with { Threads = threads };
                    rest = rest[2..];
                    break;
                case ["--pack", var folder, ..] when !IsAnOption(folder):
                    chosen = chosen with { Packs = chosen.Packs.Add(folder) };
                    rest = rest[2..];
                    break;
                default:
                    return null;
            }
        }

        return chosen;
    }

    private static BisectOptions Default(string first, string second) =>
        new()
        {
            First = first,
            Second = second,
            Json = false,
            Limit = SnapshotBounds.DefaultLimit,
            From = 0,
        };

    private static bool IsAnOption(string argument) => argument.StartsWith("--", StringComparison.Ordinal);

    // Counts are whole numbers with no sign and no separators, between the two bounds the option allows.
    private static bool IsACountBetween(string text, int least, int most, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count)
        && count >= least
        && count <= most;
}
