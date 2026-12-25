// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Reports;

namespace Economicon.Host;

/// <summary>
/// What a game is told on start about the run before it, so that it can offer the player the way back
/// (goal.md, "The way back"). <see cref="Well"/> is the answer after a run that ended properly, and a game
/// that never asks starts exactly as it did before crash reports existed.
/// </summary>
/// <param name="Badly">
/// Whether the run before this one ended badly: it crashed and left a report of its own, or it was killed or
/// cut off and this start made its report from what it had left on disk.
/// </param>
/// <param name="Report">The folder that run's report is in, or none where no run before this one went wrong.</param>
/// <param name="LastGoodSave">
/// The save that run can be sent back to - the last one it wrote while its world was still well - or none
/// where it had saved nothing to go back to.
/// </param>
public sealed record HowTheLastRunEnded(bool Badly, string? Report, string? LastGoodSave)
{
    /// <summary>
    /// The answer where every run before this one ended properly: nothing to show and nothing to offer. Made
    /// each time it is asked for rather than kept, because a presentation assembly holds no static field of
    /// its own, and two of these are equal whenever they say the same thing.
    /// </summary>
    public static HowTheLastRunEnded Well => new(Badly: false, Report: null, LastGoodSave: null);

    /// <summary>
    /// The newest of the runs a start found had not ended properly
    /// (<see cref="CrashGuard.RunsThatDidNotEnd"/>). A start finds more than one only where more than one run
    /// went wrong unnoticed - a PC cut off with two games running - and the newest is the run the player was
    /// last in.
    /// </summary>
    public static HowTheLastRunEnded TheRunBefore(ImmutableArray<RunThatDidNotEnd> runs)
    {
        var newest = HowTheLastRunEnded.Well;
        var when = string.Empty;
        foreach (var run in runs)
        {
            // A report folder is named for the time it was written, so the name that sorts last is the
            // newest report (ReportFolderName). The markers the runs left sort by process id instead, which
            // says nothing about when they ran.
            var named = Path.GetFileName(run.Report);
            if (string.CompareOrdinal(named, when) >= 0)
            {
                when = named;
                newest = new HowTheLastRunEnded(Badly: true, run.Report, run.LastGoodSave);
            }
        }

        return newest;
    }
}
