// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>One <c>econ diff</c> command line, once it has been read and found to be one.</summary>
internal sealed record DiffOptions
{
    /// <summary>The snapshot file whose state the differences are read as the first of the two.</summary>
    public required string First { get; init; }

    /// <summary>The snapshot file whose state the differences are read as the second of the two.</summary>
    public required string Second { get; init; }

    public required bool Json { get; init; }

    /// <summary>How many differences of the page to print.</summary>
    public required int Limit { get; init; }

    /// <summary>Which difference the page starts at.</summary>
    public required int From { get; init; }

    /// <summary>The most bytes of state to read out of either snapshot before refusing it.</summary>
    public required int MostBytes { get; init; }

    /// <summary>The most entity IDs either world the states are read into may hold at once.</summary>
    public required int Entities { get; init; }

    /// <summary>
    /// These options, or null with <paramref name="whyNot"/> saying what is wrong with the command line
    /// where it is not one this verb understands, and null for <paramref name="whyNot"/> too where only its
    /// usage says it.
    /// </summary>
    public static DiffOptions? Parse(string[] options, out string? whyNot)
    {
        ArgumentNullException.ThrowIfNull(options);
        whyNot = null;

        // An option where either file should be is a command line that named too few files, not a file.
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
                case ["--max-bytes", var count, ..] when IsACountBetween(count, 1, int.MaxValue, out var bytes):
                    chosen = chosen with { MostBytes = bytes };
                    rest = rest[2..];
                    break;
                case ["--entities", var count, ..] when IsACountBetween(count, 1, int.MaxValue, out var most):
                    chosen = chosen with { Entities = most };
                    rest = rest[2..];
                    break;
                default:
                    return null;
            }
        }

        return chosen;
    }

    private static DiffOptions Default(string first, string second) =>
        new()
        {
            First = first,
            Second = second,
            Json = false,
            Limit = SnapshotBounds.DefaultLimit,
            From = 0,
            MostBytes = SnapshotBounds.MostUncompressedBytes,
            Entities = SnapshotWorld.DefaultMostEntities,
        };

    private static bool IsAnOption(string argument) => argument.StartsWith("--", StringComparison.Ordinal);

    // Counts are whole numbers with no sign and no separators, between the two bounds the option allows.
    private static bool IsACountBetween(string text, int least, int most, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count)
        && count >= least
        && count <= most;
}
