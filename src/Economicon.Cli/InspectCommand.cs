// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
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
    public const int MostUncompressedBytes = 256 << 20;

    public static int Run(string[] options, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        var asked = InspectOptions.Parse(options);
        if (asked is null)
        {
            error.WriteLine(
                $"Usage: {Verbs.Inspect.Usage}. Got: econ inspect {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        SnapshotReport report;
        try
        {
            using var file = File.OpenRead(asked.Path);
            report = SnapshotReport.Of(
                SavedWorld.ReadFrom(file, LargestChunkBytes, asked.MostBytes).Summary(),
                asked.From,
                asked.Limit);
        }
        catch (ByteFormatException refusal)
        {
            // The reader's own message says at which byte of which part it stopped; nothing here says it better.
            error.WriteLine(refusal.Message);
            return ExitCode.EngineError;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Cannot read the snapshot '{asked.Path}': {problem.Message}");
            return ExitCode.EngineError;
        }

        if (asked.Json)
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
}
