// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// <c>econ inspect</c>: what a snapshot file holds. With no query it prints the snapshot's summary, which
/// hashes every store it names and so costs a hash of all its state. With a query it reads the state back
/// into a world of the modules that registered its stores (<see cref="SnapshotWorld"/>) and prints what
/// that world answers, which is what a running world of the same state answers, byte for byte.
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

    /// <summary>
    /// The largest page of an answer or a list the verb will print: a thousand rows is what a query of the
    /// engine's largest scenario world is measured at (work/m2-queries-watches, T4), and it keeps the
    /// output of one command something a person and an agent can read.
    /// </summary>
    public const int LargestLimit = 1_000;

    /// <summary>
    /// How an answer on a snapshot is bounded: the same default page as a run's listings, and no page over
    /// what one command prints.
    /// </summary>
    public static StateLimits TheLimits => StateLimits.Of(DefaultLimit, LargestLimit);

    public static int Run(string[] options, VerbHost host)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(host);

        var asked = InspectOptions.Parse(options, out var whyNot);
        if (asked is null)
        {
            host.Error.WriteLine(
                $"{whyNot}{(whyNot is null ? string.Empty : " ")}Usage: {Verbs.Inspect.Usage}. "
                + $"Got: econ inspect {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        SavedWorld saved;
        try
        {
            using var file = File.OpenRead(asked.Path);
            saved = SavedWorld.ReadFrom(file, LargestChunkBytes, asked.MostBytes);
        }
        catch (ByteFormatException refusal)
        {
            // The reader's own message says at which byte of which part it stopped; nothing here says it better.
            host.Error.WriteLine(refusal.Message);
            return ExitCode.EngineError;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            host.Error.WriteLine($"Cannot read the snapshot '{asked.Path}': {problem.Message}");
            return ExitCode.EngineError;
        }

        return asked.Query is { } query
            ? Answer(saved, query, asked, host)
            : Summarize(saved, asked, host.Output);
    }

    private static int Summarize(SavedWorld saved, InspectOptions asked, TextWriter output)
    {
        var report = SnapshotReport.Of(saved.Summary(), asked.From, asked.Limit);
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

    private static int Answer(SavedWorld saved, StateQuery query, InspectOptions asked, VerbHost host)
    {
        using var reading = new SnapshotWorld(host.Catalog, host.Time);
        using var answer = new MemoryStream();
        World? into;
        try
        {
            into = reading.Restoring(saved, asked.Entities, out var whyNot);
            if (into is null)
            {
                host.Error.WriteLine(whyNot);
                return ExitCode.EngineError;
            }

            SavedWorldStateJson.Write(
                saved, into, query, StatePage.Of(TheLimits, asked.From, asked.Limit), answer);
        }
        catch (ByteFormatException refusal)
        {
            // The state is not this world's: the message says which store, and at which byte, said so.
            host.Error.WriteLine(refusal.Message);
            return ExitCode.EngineError;
        }
        catch (ArgumentException nothingOfThatName)
        {
            // Every refusal of the query itself is one of these: a name no store, row, field, entity or
            // series of the saved world has. Nothing was written before it, so no half answer is printed.
            host.Error.WriteLine(nothingOfThatName.Message);
            return ExitCode.NothingInTheSnapshot;
        }

        var json = Encoding.UTF8.GetString(answer.GetBuffer(), 0, (int)answer.Length);
        if (asked.Json)
        {
            JsonAnswer.Write(host.Output, json);
        }
        else
        {
            AnswerText.Write(json, host.Output);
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
