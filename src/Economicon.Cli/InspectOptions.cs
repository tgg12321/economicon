// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>One <c>econ inspect</c> command line, once it has been read and found to be one.</summary>
internal sealed record InspectOptions
{
    /// <summary>The snapshot file to say what holds.</summary>
    public required string Path { get; init; }

    /// <summary>What to answer about the snapshot, or null where the command line named no query.</summary>
    public required StateQuery? Query { get; init; }

    public required bool Json { get; init; }

    /// <summary>How many entries of each list, or of the answer's page, to print.</summary>
    public required int Limit { get; init; }

    /// <summary>Which entry each of those lists, or the answer's page, starts at.</summary>
    public required int From { get; init; }

    /// <summary>The most bytes of state to read out of the snapshot before refusing it.</summary>
    public required int MostBytes { get; init; }

    /// <summary>The most entity IDs the world a query is answered on may hold at once.</summary>
    public required int Entities { get; init; }

    /// <summary>
    /// Where to write a picture of the store the query names, or null where the command line asked for no
    /// picture.
    /// </summary>
    public required string? Image { get; init; }

    /// <summary>
    /// Which column of that store the picture is of, numbered from 0, or null where the command line picked
    /// none and the picture is of the first.
    /// </summary>
    public required int? Column { get; init; }

    /// <summary>
    /// Where each content pack the snapshot's world was built from lies, in the order they were named. A
    /// snapshot holds state and not the defs its dense IDs stand for, so a query of a def or of the ID table
    /// is answered from these, and a command line that names none inspects a world with no content.
    /// </summary>
    public required ImmutableArray<string> Packs { get; init; }

    /// <summary>
    /// These options, or null with <paramref name="whyNot"/> saying what is wrong with the command line
    /// where it is not one this verb understands, and null for <paramref name="whyNot"/> too where only its
    /// usage says it.
    /// </summary>
    public static InspectOptions? Parse(string[] options, out string? whyNot)
    {
        ArgumentNullException.ThrowIfNull(options);
        whyNot = null;

        // An option where the file should be is a command line that named no file, not a file of that name.
        if (options is not [var path, ..] || IsAnOption(path))
        {
            return null;
        }

        StateQuery? query = null;
        string? named = null;
        var rest = options.AsSpan(1);
        if (rest is [var asked, ..] && !IsAnOption(asked))
        {
            if (StateQuery.ReasonItIsNotAQuery(asked, out var read) is { } reason)
            {
                whyNot = $"'{asked}' is no query: {reason}.";
                return null;
            }

            query = read;
            named = asked;
            rest = rest[1..];
        }

        var chosen = WithTheOptions(path, query, rest);
        if (chosen is null)
        {
            return null;
        }

        whyNot = WhyItIsNoPicture(named, chosen);
        return whyNot is null ? chosen : null;
    }

    private static InspectOptions? WithTheOptions(string path, StateQuery? query, ReadOnlySpan<string> rest)
    {
        var chosen = Default(path, query);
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
                case ["--image", var file, ..] when !IsAnOption(file):
                    chosen = chosen with { Image = file };
                    rest = rest[2..];
                    break;
                case ["--column", var index, ..] when IsACountBetween(index, 0, int.MaxValue, out var picked):
                    chosen = chosen with { Column = picked };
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

    private static InspectOptions Default(string path, StateQuery? query) =>
        new()
        {
            Path = path,
            Query = query,
            Json = false,
            Limit = SnapshotBounds.DefaultLimit,
            From = 0,
            MostBytes = SnapshotBounds.MostUncompressedBytes,
            Entities = SnapshotWorld.DefaultMostEntities,
            Image = null,
            Column = null,
            Packs = [],
        };

    /// <summary>
    /// Why these options ask for a picture of something no picture is of, or null where they do not. A
    /// picture is of one column of one grid store, and the query grammar has no shape for a column, so the
    /// store stands alone on the command line and <c>--column</c> picks the column out of it.
    /// </summary>
    private static string? WhyItIsNoPicture(string? named, InspectOptions chosen)
    {
        if (chosen.Image is not null && chosen.Query is not { Shape: StateQueryShape.Store })
        {
            return named is null
                ? "--image draws one column of one grid store, and this command line names no store."
                : $"--image draws one column of one grid store, and '{named}' names more than a store.";
        }

        return chosen.Column is not null && chosen.Image is null
            ? "--column picks which column --image draws, and this command line asks for no picture."
            : null;
    }

    private static bool IsAnOption(string argument) => argument.StartsWith("--", StringComparison.Ordinal);

    // Counts are whole numbers with no sign and no separators, between the two bounds the option allows.
    private static bool IsACountBetween(string text, int least, int most, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count)
        && count >= least
        && count <= most;
}
