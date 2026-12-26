// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What a start made of the reports that were already in the reports folder. A report is never written over,
/// so the folder would grow for as long as a game is played: every start removes the oldest beyond
/// <see cref="HowManyAreKept"/> (goal.md, "Private by default").
/// </summary>
/// <param name="Kept">
/// The reports still in the folder, this start's own aside. A report that would not go is one of these: it
/// is still there, and the next start tries again.
/// </param>
/// <param name="Removed">How many reports went, the oldest first.</param>
/// <param name="NotTheEngines">
/// How many files and folders in the reports folder this engine did not write - a game may point its reports
/// at a folder it keeps other things in, and a report folder of a shape a later build writes must outlive a
/// start by an earlier one. Each is counted and left exactly where it is. The markers of runs are the
/// engine's own working files and are none of these.
/// </param>
public sealed record ReportsInTheFolder(int Kept, int Removed, int NotTheEngines)
{
    /// <summary>
    /// How many reports a folder keeps. A report is the manifest and up to a quarter of a megabyte of the
    /// run's log, so twenty of them hold a few megabytes and the crashes of many sittings - far more than
    /// anyone reads at once, and little enough that nobody has to go and find them.
    /// </summary>
    public const int HowManyAreKept = 20;

    /// <summary>
    /// Removes the oldest reports in <paramref name="reportsFolder"/> beyond the number kept and answers what
    /// it found. Oldest first by the stamp in the folder's name, whichever kind of report it is, so the ones
    /// kept are the ones written most recently (<see cref="ReportFolderName.OldestFirst"/>).
    /// </summary>
    internal static ReportsInTheFolder TheMostRecentIn(string reportsFolder)
    {
        var reports = new List<string>();
        var notTheEngines = 0;
        foreach (var entry in Everything(reportsFolder))
        {
            var name = Path.GetFileName(entry);
            if (Directory.Exists(entry) && ReportFolderName.IsOne(name))
            {
                reports.Add(name);
            }
            else if (!RunMarkerFile.IsOne(name))
            {
                notTheEngines++;
            }
        }

        reports.Sort(ReportFolderName.OldestFirst);
        var removed = 0;
        for (var which = 0; which < reports.Count - HowManyAreKept; which++)
        {
            removed += Remove(Path.Combine(reportsFolder, reports[which])) ? 1 : 0;
        }

        return new ReportsInTheFolder(reports.Count - removed, removed, notTheEngines);
    }

    // A folder that is not there yet is the usual case at a first start, and one this process may not read
    // is a reports folder a game named badly: neither is worth a word, since the start that follows writes
    // its own marker there and says so if it cannot.
    private static string[] Everything(string reportsFolder)
    {
        try
        {
            return Directory.GetFileSystemEntries(reportsFolder);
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

    private static bool Remove(string report)
    {
        try
        {
            Directory.Delete(report, recursive: true);
            return true;
        }
        catch (IOException)
        {
            // A report somebody is reading, on a disk that has stopped answering, or one this process may
            // not remove. It stays where it is and the next start tries again; a start must not fail over
            // the tidying it does on the way past.
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
