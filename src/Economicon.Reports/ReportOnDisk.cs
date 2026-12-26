// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Reports;

/// <summary>
/// One crash report as whoever reads it finds it: the folder a crash left behind, its id, and the time its
/// name says it was written. The run that wrote it is long gone, so the folder is all there is to go by
/// (goal.md, "Agents can read them").
/// </summary>
/// <param name="Id">
/// The folder's own name, which is the id every reader names a report by. It is this engine's name for the
/// report where the report is still in the reports folder, and whatever the folder was renamed to where it
/// has been carried off somewhere else.
/// </param>
/// <param name="Folder">Where the report is, as a full path.</param>
/// <param name="Written">
/// When the report was written, from the stamp in its name, or none where the name is not one this engine
/// gave: nothing else in a report says when it was written.
/// </param>
/// <param name="Kind">
/// What brought the report about, from the word its name starts with, or - for a folder renamed by hand -
/// from whichever manifest the folder holds. None where the name is not one this engine gave and the folder
/// holds no manifest either, which is a report whose run died before it could finish one.
/// </param>
public sealed record ReportOnDisk(string Id, string Folder, DateTimeOffset? Written, ReportKind? Kind)
{
    /// <summary>
    /// The manifest this report's kind puts at the top of its folder, which is there once the report was
    /// finished (<see cref="FormatVersionOf"/>), or none where nothing says which kind of report this is.
    /// </summary>
    public string? Manifest => Kind is { } kind ? Path.Combine(Folder, FileNameOf(kind)) : null;

    /// <summary>
    /// The one word this engine calls a report of <paramref name="kind"/> by: what its folder's name starts
    /// with, and what a manifest that names its own kind says. A reader outside the engine says which kind
    /// of report it has in this word and no other.
    /// </summary>
    public static string WordFor(ReportKind kind) => ReportFolderName.WordFor(kind);

    /// <summary>
    /// The shape of manifest this build writes and reads for <paramref name="kind"/>. A reader checks a
    /// report's own against it and leaves alone what another build wrote, as a start leaves alone a marker
    /// it cannot read.
    /// </summary>
    public static int FormatVersionOf(ReportKind kind) =>
        kind is ReportKind.Moment ? MomentManifest.Format : CrashManifest.Format;

    /// <summary>
    /// Every report in <paramref name="reportsFolder"/>, the newest first, or none at all where the folder
    /// is not there or cannot be read - a game that has never crashed has no reports folder. The order is
    /// the stamp in each folder's name, newest first whichever kind of report it is, with the name itself
    /// as the tie-break, so it is the same on every machine and in every culture.
    /// </summary>
    public static ImmutableArray<ReportOnDisk> In(string reportsFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsFolder);

        var folders = Folders(reportsFolder);
        Array.Sort(
            folders,
            static (left, right) => ReportFolderName.OldestFirst(
                Path.GetFileName(right), Path.GetFileName(left)));
        var reports = ImmutableArray.CreateBuilder<ReportOnDisk>(folders.Length);
        foreach (var folder in folders)
        {
            reports.Add(Read(folder));
        }

        return reports.DrainToImmutable();
    }

    /// <summary>
    /// The report of <paramref name="id"/> in <paramref name="reportsFolder"/>, or none where that folder
    /// holds no such report. An id is a report folder's own name and nothing else, so no path out of the
    /// reports folder is one; the separator a shell leaves on the end of a folder name is not part of it.
    /// </summary>
    public static ReportOnDisk? Named(string reportsFolder, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        var name = WithoutTheSeparatorOnTheEnd(id);
        return ReportFolderName.IsOne(name) ? At(Path.Combine(reportsFolder, name)) : null;
    }

    /// <summary>
    /// The report in <paramref name="folder"/>, wherever that folder is and whatever it is called, or none
    /// where there is no folder there: a report is written to be carried off, and one that has been is still
    /// a report.
    /// </summary>
    public static ReportOnDisk? At(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        return Directory.Exists(folder) ? Read(folder) : null;
    }

    private static ReportOnDisk Read(string folder)
    {
        var full = WithoutTheSeparatorOnTheEnd(Path.GetFullPath(folder));
        var id = Path.GetFileName(full);
        return new ReportOnDisk(
            id, full, ReportFolderName.WhenItWasWritten(id), ReportFolderName.KindIn(id) ?? TheKindInside(full));
    }

    /// <summary>
    /// Which kind of report a folder named by hand holds, from the manifest in it: a report is written to be
    /// carried off, and whoever carried it off may have called the folder anything at all. A folder holding
    /// no manifest of either kind was never a finished report and says nothing about itself.
    /// </summary>
    private static ReportKind? TheKindInside(string folder)
    {
        if (File.Exists(Path.Combine(folder, CrashReport.FileName)))
        {
            return ReportKind.Crash;
        }

        return File.Exists(Path.Combine(folder, MomentReport.FileName)) ? ReportKind.Moment : null;
    }

    private static string FileNameOf(ReportKind kind) =>
        kind is ReportKind.Moment ? MomentReport.FileName : CrashReport.FileName;

    // A folder name a shell completed ends in a separator, and the name of such a path is nothing at all.
    // Either separator: both are separators on Windows, and whoever names a report hands over the one they
    // were given (PrivateText does the same with the folders it replaces).
    private static string WithoutTheSeparatorOnTheEnd(string path) =>
        Path.TrimEndingDirectorySeparator(path);

    // A folder that is not there yet is the usual case, and one this process may not read is a reports
    // folder a game named badly: neither is a failure of the reading, as a start's own look at the folder
    // treats neither (ReportsInTheFolder).
    private static string[] Folders(string reportsFolder)
    {
        try
        {
            return [.. Directory.GetDirectories(reportsFolder)
                .Where(static folder => ReportFolderName.IsOne(Path.GetFileName(folder)))];
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }
}
