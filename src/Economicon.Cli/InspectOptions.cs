// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>One <c>econ inspect</c> command line, once it has been read and found to be one.</summary>
internal sealed record InspectOptions
{
    /// <summary>The snapshot file to say what holds.</summary>
    public required string Path { get; init; }

    public required bool Json { get; init; }

    /// <summary>How many entries of each of the summary's lists to print.</summary>
    public required int Limit { get; init; }

    /// <summary>Which entry each of those lists starts at.</summary>
    public required int From { get; init; }

    /// <summary>The most bytes of state to read out of the snapshot before refusing it.</summary>
    public required int MostBytes { get; init; }

    /// <summary>These options, or null where the command line is not one this verb understands.</summary>
    public static InspectOptions? Parse(string[] options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // An option where the file should be is a command line that named no file, not a file of that name.
        if (options is not [var path, ..] || path.StartsWith("--", StringComparison.Ordinal))
        {
            return null;
        }

        var json = false;
        var limit = InspectCommand.DefaultLimit;
        var from = 0;
        var mostBytes = InspectCommand.MostUncompressedBytes;
        var rest = options.AsSpan(1);
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                case ["--limit", var count, ..] when IsACount(count, out limit) && limit >= 1:
                    rest = rest[2..];
                    break;
                case ["--from", var index, ..] when IsACount(index, out from):
                    rest = rest[2..];
                    break;
                case ["--max-bytes", var count, ..] when IsACount(count, out mostBytes) && mostBytes >= 1:
                    rest = rest[2..];
                    break;
                default:
                    return null;
            }
        }

        return new() { Path = path, Json = json, Limit = limit, From = from, MostBytes = mostBytes };
    }

    private static bool IsACount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);
}
