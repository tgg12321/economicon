// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One report in a listing: enough to say which report it was and whether it is the one worth reading whole,
/// and no more. Both kinds of report are listed in one shape, each with the fields its own kind fills and
/// null in the other's (<see cref="Kind"/>).
/// </summary>
/// <param name="Id">The report's id, which is what <c>econ report read</c> is given.</param>
/// <param name="Kind">
/// Which kind of report this is, in the one word this engine calls it by - <c>crash</c> or <c>moment</c>.
/// Null where nothing says: a folder renamed by hand that holds no manifest of either kind.
/// </param>
/// <param name="Folder">Where the report is.</param>
/// <param name="Written">When it was written, or null where its folder no longer carries the stamp.</param>
/// <param name="Game">The game that was running, as it published its own name and version.</param>
/// <param name="ContentFingerprint">
/// The one number that says two runs had loaded the same content, which is what matches a report to its own
/// save or to a replay, and null where the run had loaded none.
/// </param>
/// <param name="UncleanExit">
/// How a crashed run ended: false where an error was caught and reported, true where the run did not end
/// properly at all and a later start reported it from what was on disk. Null for a moment report and where
/// the manifest could not be read.
/// </param>
/// <param name="Error">The error in short, or null for a run that left nobody to say what it was.</param>
/// <param name="Mod">The mod the error was raised in, or null where no mod's code was in its stack.</param>
/// <param name="Note">
/// The first line of the note the player typed, bounded, with the whole of it in the report itself. Null for
/// a crash report, because nobody typed one.
/// </param>
/// <param name="PictureTick">
/// The publication tick the report's picture drew, or null where it drew none and for a crash report.
/// </param>
/// <param name="SaveTick">
/// The tick the world had reached when the report's save was copied, which stands past
/// <paramref name="PictureTick"/>, and null where the report holds no save.
/// </param>
/// <param name="Problem">Why nothing could be made of this report, and null where it reads.</param>
internal sealed record ReportListed(
    string Id,
    string? Kind,
    string Folder,
    DateTimeOffset? Written,
    string? Game,
    string? ContentFingerprint,
    bool? UncleanExit,
    string? Error,
    ReportMod? Mod,
    string? Note,
    long? PictureTick,
    long? SaveTick,
    string? Problem);
