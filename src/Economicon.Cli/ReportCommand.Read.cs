// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>
/// The <c>read</c> half of <c>econ report</c>: one report whole - its manifest word for word, the records
/// of the run's own log and the paths of the other evidence beside it. It sits beside
/// <see cref="ReportCommand"/> to keep both files inside the length the guard allows.
/// </summary>
internal static partial class ReportCommand
{
    private static int ReadOne(ReportOptions asked, TextWriter output, TextWriter error)
    {
        if (TheReportAskedFor(asked) is not { } report)
        {
            error.WriteLine(
                $"No crash report '{asked.Target}': neither a report in {asked.Reports} nor a report folder.");
            return ExitCode.NothingOfThatName;
        }

        var found = ManifestFound.Of(report);
        if (found.Manifest is null && found.Code != ExitCode.Ok)
        {
            error.WriteLine(found.Problem);
            return found.Code;
        }

        var read = new ReportInFull(
            report.Id,
            report.Folder,
            report.Written,
            Finished: found.Manifest is not null,
            found.Problem,
            found.Manifest,
            FilesOf(report),
            found.Manifest is { } manifest ? TheLogOf(report, manifest, asked.LogRecords) : null);
        if (asked.Json)
        {
            JsonAnswer.Write(output, JsonSerializer.Serialize(read, EconJsonContext.Default.ReportInFull));
        }
        else
        {
            WriteTheReport(read, output);
        }

        return ExitCode.Ok;
    }

    /// <summary>
    /// The report of that id in the reports folder, or the report in the folder of that path: a report is
    /// written to be carried off, so a reader given the folder itself reads it wherever it now is.
    /// </summary>
    private static ReportOnDisk? TheReportAskedFor(ReportOptions asked) =>
        ReportOnDisk.Named(asked.Reports, asked.Target) ?? ReportOnDisk.At(asked.Target);

    /// <summary>
    /// Every file in the report folder but the manifest, by path and size. Whatever a later build leaves
    /// there is named too: a reader is told what evidence a report holds without this verb knowing it.
    /// </summary>
    private static ImmutableArray<ReportFile> FilesOf(ReportOnDisk report)
    {
        string[] files;
        try
        {
            files = Directory.GetFiles(report.Folder);
        }
        catch (IOException)
        {
            // The report was read from this folder a moment ago; one that has gone or stopped answering
            // since costs the list of its files and not the report.
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }

        Array.Sort(files, StringComparer.Ordinal);
        var evidence = ImmutableArray.CreateBuilder<ReportFile>(files.Length);
        foreach (var file in files)
        {
            if (!string.Equals(file, report.Manifest, StringComparison.Ordinal))
            {
                evidence.Add(new ReportFile(Path.GetFileName(file), file, LengthOf(file)));
            }
        }

        return evidence.DrainToImmutable();
    }

    private static long LengthOf(string file)
    {
        try
        {
            return new FileInfo(file).Length;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    /// <summary>
    /// The records of the run's own log, the last <paramref name="many"/> of them: the run logged up to the
    /// moment it crashed, so the end of the log is what the crash came out of. The whole file is read to
    /// take its end, which is what a report's log is bounded for (CrashReport); nothing here is on a tick or
    /// a frame path.
    /// </summary>
    private static ReportLog? TheLogOf(ReportOnDisk report, JsonElement manifest, int many)
    {
        if (WhatTheManifestSays.LogFile(manifest) is not { } named)
        {
            return null;
        }

        // A report may have been sent here by anyone, so the manifest is external data: the log is a file of
        // the report's own folder, and a name that reaches anywhere else is not read at all.
        if (!string.Equals(Path.GetFileName(named), named, StringComparison.Ordinal))
        {
            return new ReportLog(
                named, 0, 0, 0, [], "the manifest names a log that is not a file of the report folder");
        }

        string[] lines;
        try
        {
            lines = File.ReadAllLines(Path.Combine(report.Folder, named));
        }
        catch (Exception cannotBeRead) when (cannotBeRead is IOException or UnauthorizedAccessException)
        {
            return new ReportLog(named, 0, 0, 0, [], cannotBeRead.Message);
        }

        var records = ImmutableArray.CreateBuilder<JsonElement>();
        var notRecords = 0;
        var read = 0;
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (ARecordIn(line) is not { } record)
            {
                notRecords++;
                continue;
            }

            read++;
            records.Add(record);
            if (records.Count > many)
            {
                records.RemoveAt(0);
            }
        }

        return new ReportLog(
            named, read, read - records.Count, notRecords, records.DrainToImmutable(), Problem: null);
    }

    // A line of the log, or none where it is not one: the end of a log file copied out of a run that was
    // killed can be half a line, and a reader is told how many such lines there were rather than losing the
    // records around them.
    private static JsonElement? ARecordIn(string line)
    {
        try
        {
            using var record = JsonDocument.Parse(line);
            return record.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void WriteTheReport(ReportInFull read, TextWriter output)
    {
        output.WriteLine($"{read.Id}  {WhenItWasWritten(read.Written)}");
        if (read.Problem is { } why)
        {
            output.WriteLine($"  {why}");
        }

        // The manifest as the file reads, which is the whole answer and is already laid out for reading:
        // whoever asked for text asked to read it, and whoever parses it asks for --json.
        if (read.Manifest is { } manifest)
        {
            output.WriteLine(manifest.GetRawText());
        }

        foreach (var file in read.Artifacts)
        {
            output.WriteLine(FormattableString.Invariant($"  {file.Path} ({file.Bytes} bytes)"));
        }

        if (read.RecentLog is { } log)
        {
            output.WriteLine(
                "  " + Counted.Line(log.Records, "log record", log.NotShown, log.Shown.Length));
            foreach (var record in log.Shown)
            {
                output.WriteLine($"    {record.GetRawText()}");
            }
        }
    }
}
