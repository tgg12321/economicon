// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Economicon.Content;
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
    /// <summary>Which column a picture is of where the command line picked none.</summary>
    private const int FirstColumn = 0;

    /// <summary>
    /// How much of a picture is buffered on its way to the file: the size the PNG encoder cuts its pixel
    /// data into, so a buffer holds one chunk of it (<see cref="FieldImageLoad"/> writes pictures the same
    /// way).
    /// </summary>
    private const int PixelBufferBytes = 64 * 1024;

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
            saved = SavedWorld.ReadFrom(file, SnapshotBounds.LargestChunkBytes, asked.MostBytes);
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

        // The snapshot holds state and the dense IDs it was written with, never the defs those stand for, so
        // a query of a def or of the ID table is answered from the packs the command line names.
        var defs = ScenarioContent.LoadedFrom(asked.Packs, host.Catalog.DefTypes(), out var faults);
        if (defs is null)
        {
            return TheContentFaultsOf(faults, asked, host);
        }

        return (asked.Query, asked.Image) switch
        {
            ({ } query, { } file) => Draw(saved, query, file, defs, asked, host),
            ({ } query, _) => Answer(saved, query, defs, asked, host),
            _ => Summarize(saved, asked, host.Output),
        };
    }

    // The packs a command line names are read before anything is inspected, so a pack that does not load is
    // said to be the fault, naming the pack and the file, rather than an answer that quietly holds no defs.
    // The faults go where this verb's every other refusal goes, which is the error stream: what it prints is
    // the answer asked for or nothing at all, so a tool reading JSON from it never reads half an answer.
    private static int TheContentFaultsOf(
        ImmutableArray<ContentError> faults, InspectOptions asked, VerbHost host)
    {
        var listed = FaultListing.Of(faults, skipped: 0, asked.Limit);
        var counted = FormattableString.Invariant($"{faults.Length} fault{(faults.Length == 1 ? "" : "s")}");
        host.Error.WriteLine($"Cannot inspect '{asked.Path}': the packs named hold {counted}, so no content was read.");
        foreach (var fault in listed.Shown)
        {
            host.Error.WriteLine($"  {ContentError.NameOf(fault.Stage)} {fault}");
        }

        return ExitCode.ContentFaults;
    }

    /// <summary>
    /// Writes a picture of one column of one of the snapshot's grid stores, and prints what the picture is:
    /// the same description the engine gives whoever draws a column of a running world's store.
    /// </summary>
    private static int Draw(
        SavedWorld saved, StateQuery query, string file, DefDatabase defs, InspectOptions asked,
        VerbHost host)
    {
        using var reading = new SnapshotWorld(host.Catalog, host.Time) { Defs = defs };
        using var described = new MemoryStream();
        try
        {
            var into = reading.Restoring(saved, asked.Entities, out var whyNot);
            if (into is null)
            {
                host.Error.WriteLine(whyNot);
                return ExitCode.EngineError;
            }

            WriteThePicture(into, query.Id, asked.Column ?? FirstColumn, file, described);
        }
        catch (ByteFormatException refusal)
        {
            // The state is not this world's: the message says which store, and at which byte, said so.
            host.Error.WriteLine(refusal.Message);
            return ExitCode.EngineError;
        }
        catch (ArgumentException nothingToDraw)
        {
            // Every refusal of the picture is one of these, the one for a column the store has not among
            // them: no store of that name, a store that is no grid, or a column of a kind nothing can draw.
            host.Error.WriteLine(nothingToDraw.Message);
            return ExitCode.NothingInTheSnapshot;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            host.Error.WriteLine($"Cannot write the picture '{file}': {problem.Message}");
            return ExitCode.EngineError;
        }

        var json = Encoding.UTF8.GetString(described.GetBuffer(), 0, (int)described.Length);
        if (asked.Json)
        {
            JsonAnswer.Write(host.Output, json);
        }
        else
        {
            // Where the file went first: the rest of the lines describe the picture that is now in it.
            host.Output.WriteLine($"image {file}");
            AnswerText.Write(json, host.Output);
        }

        return ExitCode.Ok;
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

    private static int Answer(
        SavedWorld saved, StateQuery query, DefDatabase defs, InspectOptions asked, VerbHost host)
    {
        using var reading = new SnapshotWorld(host.Catalog, host.Time) { Defs = defs };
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
                saved,
                into,
                query,
                StatePage.Of(SnapshotBounds.TheLimits, asked.From, asked.Limit),
                answer,
                DecimalNumberPrinter.Text);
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

    /// <summary>
    /// Draws the column and writes it to <paramref name="file"/>, describing it into
    /// <paramref name="described"/>. Drawn before the file is opened, so a store or a column no picture can
    /// be drawn from leaves nothing behind where the command line asked for one. A column of decimal
    /// numbers is coloured by this assembly's own drawing, which no tier bars from the arithmetic a scale
    /// over them takes (<see cref="DecimalFieldImage"/>).
    /// </summary>
    private static void WriteThePicture(
        World into, NamespacedId store, int column, string file, Stream described)
    {
        var image = GridStoreImage.Of(new FieldRasterizer(), into, store, column, DecimalFieldImage.Of);
        FieldImageJson.Write(image.Description, described);
        using var png = new FileStream(
            file, FileMode.Create, FileAccess.Write, FileShare.Read, PixelBufferBytes);
        new PngEncoder().Write(png, image.Description.Width, image.Description.Height, image.Pixels);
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
        StateListing<T> listing, string thing, Func<T, string> lineOf, TextWriter output)
    {
        output.WriteLine(Counted.Line(listing.Total, thing, listing.Skipped, listing.Listed.Count));
        for (var at = 0; at < listing.Listed.Count; at++)
        {
            output.WriteLine(FormattableString.Invariant(
                $"  {listing.Skipped + at} {lineOf(listing.Listed[at])}"));
        }
    }
}
