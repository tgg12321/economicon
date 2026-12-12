// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// <c>econ inspect</c>: what a snapshot file holds. With no query it prints the snapshot's summary, which
/// hashes every store it names and so costs a hash of all its state.
/// </summary>
internal static class InspectCommand
{
    /// <summary>
    /// How much of each of the summary's lists one page holds where the command line asks for no other
    /// size: the page size a scenario's listings use, so a snapshot's lists are bounded the same way a
    /// run's are.
    /// </summary>
    public const int DefaultLimit = ScenarioSettings.DefaultPageSize;

    /// <summary>
    /// The largest chunk the verb will read: the largest the snapshot form itself allows, so this verb
    /// refuses no file the writer can write. What bounds a file that claims more than this PC can hold is
    /// the limit on its uncompressed bytes.
    /// </summary>
    private const int LargestChunkBytes = 1 << 28;

    /// <summary>
    /// The most bytes of state the verb will read out of a snapshot where the command line asks for no
    /// other limit: the engine's largest scenario world saves 32 MB of state, so this leaves a game's room
    /// to be several times larger and still refuses a file claiming more than a PC would hold.
    /// </summary>
    private const int MostUncompressedBytes = 256 << 20;

    public static int Run(string[] options, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        // An option where the file should be is a command line that named no file, not a file of that name.
        if (options is not [var path, ..] || path.StartsWith("--", StringComparison.Ordinal))
        {
            return Usage(error, options);
        }

        var json = false;
        var limit = DefaultLimit;
        var from = 0;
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
                default:
                    return Usage(error, options);
            }
        }

        using var file = File.OpenRead(path);
        var report = SnapshotReport.Of(
            SavedWorld.ReadFrom(file, LargestChunkBytes, MostUncompressedBytes).Summary(), from, limit);
        if (json)
        {
            JsonAnswer.Write(output, JsonSerializer.Serialize(report, EconJsonContext.Default.SnapshotReport));
        }
        else
        {
            WriteText(report, output);
        }

        return ExitCode.Ok;
    }

    private static void WriteText(SnapshotReport report, TextWriter output)
    {
        output.WriteLine(FormattableString.Invariant(
            $"snapshot of tick {report.Tick}, {report.UncompressedBytes} uncompressed bytes"));
        WriteLines(
            report.Stores,
            "store",
            store => FormattableString.Invariant($"{store.Store} {store.Bytes} bytes {store.Hash}"),
            output);
        WriteLines(
            report.Chunks, "chunk", bytes => FormattableString.Invariant($"{bytes} compressed bytes"), output);
        WriteLines(
            report.IdSections,
            "ID section",
            section => FormattableString.Invariant($"{section.Section} {section.Names} names"),
            output);
    }

    /// <summary>
    /// One of the summary's lists: the line saying what it holds in all, then its entries, each behind the
    /// number that would page to it.
    /// </summary>
    private static void WriteLines<T>(
        SnapshotListing<T> listing, string thing, Func<T, string> lineOf, TextWriter output)
    {
        output.WriteLine(Counted.Line(listing.Total, thing, listing.Skipped, listing.Listed.Count));
        for (var at = 0; at < listing.Listed.Count; at++)
        {
            output.WriteLine(FormattableString.Invariant(
                $"  {listing.Skipped + at} {lineOf(listing.Listed[at])}"));
        }
    }

    private static bool IsACount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    private static int Usage(TextWriter error, string[] options)
    {
        error.WriteLine($"Usage: {Verbs.Inspect.Usage}. Got: econ inspect {string.Join(' ', options)}");
        return ExitCode.UsageError;
    }
}
