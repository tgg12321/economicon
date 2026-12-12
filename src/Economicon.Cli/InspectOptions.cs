// SPDX-License-Identifier: AGPL-3.0-only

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
        var rest = options.AsSpan(1);
        if (rest is [var asked, ..] && !IsAnOption(asked))
        {
            if (StateQuery.ReasonItIsNotAQuery(asked, out var read) is { } reason)
            {
                whyNot = $"'{asked}' is no query: {reason}.";
                return null;
            }

            query = read;
            rest = rest[1..];
        }

        return WithTheOptions(path, query, rest);
    }

    private static InspectOptions? WithTheOptions(
        string path, StateQuery? query, ReadOnlySpan<string> rest)
    {
        var json = false;
        var limit = InspectCommand.DefaultLimit;
        var from = 0;
        var mostBytes = InspectCommand.MostUncompressedBytes;
        var entities = SnapshotWorld.DefaultMostEntities;
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                case ["--limit", var count, ..]
                    when IsACount(count, out limit)
                        && limit is >= 1 and <= InspectCommand.LargestLimit:
                    rest = rest[2..];
                    break;
                case ["--from", var index, ..] when IsACount(index, out from):
                    rest = rest[2..];
                    break;
                case ["--max-bytes", var count, ..] when IsACount(count, out mostBytes) && mostBytes >= 1:
                    rest = rest[2..];
                    break;
                case ["--entities", var count, ..] when IsACount(count, out entities) && entities >= 1:
                    rest = rest[2..];
                    break;
                default:
                    return null;
            }
        }

        return new()
        {
            Path = path,
            Query = query,
            Json = json,
            Limit = limit,
            From = from,
            MostBytes = mostBytes,
            Entities = entities,
        };
    }

    private static bool IsAnOption(string argument) => argument.StartsWith("--", StringComparison.Ordinal);

    private static bool IsACount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);
}
