// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One crash report in a listing: enough to say which crash it was and whether it is the one worth reading
/// whole, and no more.
/// </summary>
/// <param name="Id">The report's id, which is what <c>econ report read</c> is given.</param>
/// <param name="Folder">Where the report is.</param>
/// <param name="Written">When it was written, or null where its folder no longer carries the stamp.</param>
/// <param name="UncleanExit">
/// How the run ended: false where an error was caught and reported, true where the run did not end properly
/// at all and a later start reported it from what was on disk. Null where the manifest could not be read.
/// </param>
/// <param name="Error">The error in short, or null for a run that left nobody to say what it was.</param>
/// <param name="Mod">The mod the error was raised in, or null where no mod's code was in its stack.</param>
/// <param name="Problem">Why nothing could be made of this report, and null where it reads.</param>
internal sealed record ReportListed(
    string Id,
    string Folder,
    DateTimeOffset? Written,
    bool? UncleanExit,
    string? Error,
    ReportMod? Mod,
    string? Problem);
