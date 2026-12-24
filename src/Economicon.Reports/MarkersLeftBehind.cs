// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Reports;

/// <summary>
/// What a start makes of the markers in the reports folder: the report a crashed run already wrote, a report
/// written here for each run that did not end at all, and a line about each marker it left alone. Runs that are still going are neither - two games started together
/// each leave a marker, and neither is the other's to report.
/// </summary>
/// <param name="Reported">The runs that did not end, with the report written for each.</param>
/// <param name="Ignored">
/// What was left alone and why: a marker of another machine, of a shape this build cannot read, or of a run
/// this process may not ask about. Each is a line naming the file, so that an agent or the owner can see
/// that a marker was seen and not acted on rather than missed.
/// </param>
internal sealed record MarkersLeftBehind(
    ImmutableArray<RunThatDidNotEnd> Reported, ImmutableArray<string> Ignored)
{
    /// <summary>
    /// Reads every marker in <paramref name="reportsFolder"/> and reports the runs that are gone.
    /// <paramref name="thisMachine"/> is the fingerprint a marker of this machine carries;
    /// <paramref name="writeAReport"/> writes one report from a marker and answers its folder.
    /// </summary>
    internal static MarkersLeftBehind NoticedIn(
        string reportsFolder, string thisMachine, Func<RunMarker, string> writeAReport)
    {
        var reported = ImmutableArray.CreateBuilder<RunThatDidNotEnd>();
        var ignored = ImmutableArray.CreateBuilder<string>();
        foreach (var path in RunMarkerFile.In(reportsFolder))
        {
            var marker = Read(path);
            if (marker is null)
            {
                // A file that is no longer there belonged to a run that ended as this start looked; one that
                // is there and cannot be read was written by something else, and is not a crash to report.
                AddIfStillThere(ignored, path, "not a marker this build of the engine can read");
            }
            else if (!string.Equals(marker.MachineFingerprint, thisMachine, StringComparison.Ordinal))
            {
                ignored.Add($"{path}: left by a run on another machine");
            }
            else if (marker.IsStillRunning() is { } alive)
            {
                // A run that is still going is no crash and nothing to say about: its own exit removes its
                // marker. Two games started together each leave one, and neither is the other's to report.
                if (!alive && RunMarkerFile.Claim(path) is { } claimed)
                {
                    ReportOrSayWhyNot(marker, path, claimed, writeAReport, reported, ignored);
                }
            }
            else
            {
                ignored.Add($"{path}: the run it belongs to cannot be asked whether it is still going");
            }
        }

        return new MarkersLeftBehind(reported.ToImmutable(), ignored.ToImmutable());
    }

    private static void AddIfStillThere(ImmutableArray<string>.Builder ignored, string path, string why)
    {
        if (File.Exists(path))
        {
            ignored.Add($"{path}: {why}");
        }
    }

    private static void ReportOrSayWhyNot(
        RunMarker marker,
        string path,
        string claimed,
        Func<RunMarker, string> writeAReport,
        ImmutableArray<RunThatDidNotEnd>.Builder reported,
        ImmutableArray<string>.Builder ignored)
    {
        if (marker.Report is { } itsOwn)
        {
            // The run crashed and wrote its own report, which holds the error and the stack a report made
            // from a marker cannot: that folder is offered as it is, and nothing here writes a second one.
            if (Directory.Exists(itsOwn))
            {
                reported.Add(new RunThatDidNotEnd(itsOwn, marker.LastGoodSave));
            }
            else
            {
                ignored.Add($"{path}: the report it names is no longer in {itsOwn}");
            }

            RunMarkerFile.Delete(claimed);
            return;
        }

        try
        {
            reported.Add(new RunThatDidNotEnd(writeAReport(marker), marker.LastGoodSave));
        }
        catch (Exception failed)
        {
            // The top of one report written at a start: nowhere to write it, or a disk with nothing left on
            // it. A run must start all the same, and the next start must not report this run again - the
            // same folder would refuse the same way - so the marker stays claimed and the line says why.
            ignored.Add($"{path}: no report could be written for it: {failed.Message}");
            return;
        }

        RunMarkerFile.Delete(claimed);
    }

    /// <summary>
    /// The marker in one file, or none where it is no marker of this shape. Shared for replacing: the run it
    /// belongs to may still be running and about to write it again, and a file this read held would cost that
    /// run the marker it was writing (<see cref="RunMarkerFile"/>).
    /// </summary>
    private static RunMarker? Read(string path)
    {
        try
        {
            using var file = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            return RunMarker.Parse(bytes);
        }
        catch (Exception)
        {
            // The top of one marker's read: a file that has gone between being listed and being read - the
            // run it belonged to ended - or one this process may not read. Neither is a crash to report.
            return null;
        }
    }
}
