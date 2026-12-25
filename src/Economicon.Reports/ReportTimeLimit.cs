// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
namespace Economicon.Reports;

/// <summary>
/// The time a crash report has, and how it is split between the two steps that run code the engine does not
/// own. A report is complete or given up within <see cref="Whole"/> (goal.md); within that, a step that holds
/// the report past its own share costs its piece of evidence and not the report.
/// </summary>
/// <param name="Whole">
/// What a report has from the error to the manifest. The thread that crashed waits this long for the report
/// and then ends the process whatever became of it.
/// </param>
/// <param name="RecentLog">
/// What the copy of the run's recent log has. The ring is held for one line's copy by a thread that is still
/// logging, so this is only ever reached when that thread can no longer run.
/// </param>
/// <param name="CommandLog">
/// What the run's own flush of its command log and the copy of it have together. Both run a recording run's
/// code and touch a file that may be large.
/// </param>
/// <param name="ModLines">
/// What the lines every mod of the run adds to the report have between them. All of it is a mod's own code,
/// written for a process that is still well and running in one that is not.
/// </param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct ReportTimeLimit(
    TimeSpan Whole, TimeSpan RecentLog, TimeSpan CommandLog, TimeSpan ModLines)
{
    /// <summary>
    /// The split a run uses. Five seconds for the whole report is goal.md's budget; one second each for the
    /// three steps above leaves at least two for the manifest, which is the report itself - the folder, the
    /// rendering and the file - and is the one part worth the rest of the time.
    /// </summary>
    internal static readonly ReportTimeLimit Default = new(
        Whole: TimeSpan.FromSeconds(5),
        RecentLog: TimeSpan.FromSeconds(1),
        CommandLog: TimeSpan.FromSeconds(1),
        ModLines: TimeSpan.FromSeconds(1));
}
