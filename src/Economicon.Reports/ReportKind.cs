// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What brought a report about, which its folder's own name says so that no listing has to open one to know
/// (<see cref="ReportOnDisk"/>). Both kinds sit in the same reports folder and are read the same way.
/// </summary>
public enum ReportKind
{
    /// <summary>
    /// A report a run left behind because an error reached the top of one of its threads, or because it did
    /// not end properly at all (docs/formats/crash-report-file.md).
    /// </summary>
    Crash,

    /// <summary>
    /// A report the player asked for at a moment of play: the picture the window was showing, the state
    /// behind it, the recent log and the note typed with them (docs/formats/moment-report-file.md).
    /// </summary>
    Moment,
}
