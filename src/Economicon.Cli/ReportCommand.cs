// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>
/// <c>econ report</c>: the reports on this machine, listed and read as JSON - the ones a crash left behind
/// and the ones a player asked for at a moment of play, in one folder and read the same way
/// (<see cref="ReportKind"/>). A crash takes the game with it and a moment report is read long after the
/// game has gone, so this is how an agent or the owner reads either afterwards without a window and without
/// the game (goal.md, "Agents can read them", "Agents find, list and read reports"). It draws nothing, loads
/// no content and opens no connection to a running game: every answer comes from the files in a report
/// folder.
/// </summary>
internal static partial class ReportCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        if (ReportOptions.Parse(options) is not { } asked)
        {
            error.WriteLine($"Usage: {Verbs.Report.Usage}. Got: econ report {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        return asked.Verb == ReportVerb.List ? List(asked, output) : ReadOne(asked, output, error);
    }

    private static int List(ReportOptions asked, TextWriter output)
    {
        var found = ReportOnDisk.In(asked.Reports);
        var shown = ImmutableArray.CreateBuilder<ReportListed>();
        for (var at = asked.Skipped; at < found.Length && shown.Count < asked.Limit; at++)
        {
            shown.Add(Listed(found[at]));
        }

        var listing = new ReportListing(
            asked.Reports, found.Length, asked.Skipped, asked.Limit, shown.DrainToImmutable());
        if (asked.Json)
        {
            JsonAnswer.Write(
                output, JsonSerializer.Serialize(listing, EconJsonContext.Default.ReportListing));
        }
        else
        {
            WriteTheListing(listing, output);
        }

        return ExitCode.Ok;
    }

    /// <summary>
    /// What a listing says about one report. A report nothing can be made of is listed with the reason
    /// instead: whoever reads a folder of reports is looking for the one that matters, and must not lose
    /// the rest over the worst of them (goal.md, "a damaged one included").
    /// </summary>
    private static ReportListed Listed(ReportOnDisk report)
    {
        var kind = report.Kind is { } which ? ReportOnDisk.WordFor(which) : null;
        var found = ManifestFound.Of(report);
        if (found.Manifest is not { } manifest)
        {
            return new ReportListed(
                report.Id, kind, report.Folder, report.Written,
                null, null, null, null, null, null, null, null, found.Problem);
        }

        // Every field of both kinds, read off whichever manifest this is: a crash manifest holds no note and
        // no ticks, and a moment's holds no error and no ending, so each answers null for the other's without
        // this having to ask which kind it is reading.
        return new ReportListed(
            report.Id,
            kind,
            report.Folder,
            report.Written,
            WhatTheManifestSays.Game(manifest),
            WhatTheManifestSays.ContentFingerprint(manifest),
            WhatTheManifestSays.UncleanExit(manifest),
            WhatTheManifestSays.Error(manifest),
            WhatTheManifestSays.ModThatRaisedIt(manifest),
            WhatTheManifestSays.Note(manifest),
            WhatTheManifestSays.PictureTick(manifest),
            WhatTheManifestSays.SaveTick(manifest),
            Problem: null);
    }

    private static void WriteTheListing(ReportListing listing, TextWriter output)
    {
        output.WriteLine(
            Counted.Line(listing.Total, "report", listing.Skipped, listing.Shown.Length)
            + $" in {listing.ReportsFolder}");
        foreach (var report in listing.Shown)
        {
            output.WriteLine(
                $"  {report.Id}  {WhenItWasWritten(report.Written)}  {WhatItIsAbout(report)}");
        }
    }

    /// <summary>
    /// The one line a listing gives a report: of a moment, the note the player typed, which is what he asked
    /// the report for; of a crash, what the run came to and the mod the error was raised in.
    /// </summary>
    private static string WhatItIsAbout(ReportListed report)
    {
        if (report.Problem is { } why)
        {
            return why;
        }

        if (report.Note is { } note)
        {
            return note.Length == 0 ? "a moment, with no note typed" : note;
        }

        var mod = report.Mod?.Id is { } blamed ? $" (in {blamed})" : string.Empty;
        return report.UncleanExit == true
            ? "the run did not end properly"
            : (report.Error ?? "an error the report does not name") + mod;
    }

    private static string WhenItWasWritten(DateTimeOffset? written) =>
        written?.ToString("u", CultureInfo.InvariantCulture) ?? "at no time its name says";
}
