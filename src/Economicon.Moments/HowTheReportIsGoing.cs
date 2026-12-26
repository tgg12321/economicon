// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Reports;

namespace Economicon.Moments;

/// <summary>
/// What became of one moment report, as the run says it: pending while it is still being collected, then
/// published, cancelled or failed, with the stage a failure happened at, how long the request took and the
/// folder its bundle is in.
/// </summary>
/// <remarks>
/// The note the player typed is not here and never will be: it is the one piece of a report written for a
/// person to read and nothing a diagnostic needs (goal.md, <i>Visibility</i>). The time is the request's
/// own - from the press to the end - which includes the time spent typing, so a measurement of what the
/// engine costs reads the stages and not this.
/// </remarks>
/// <param name="Id">The report's id, which is also its folder's name.</param>
/// <param name="Folder">Where the bundle is, which is what the player is shown.</param>
/// <param name="Ended">How it ended, or null while it is still being collected.</param>
/// <param name="Stage">The stage a failure happened at, null unless it failed.</param>
/// <param name="Elapsed">How long the request has taken, from the press that began it.</param>
/// <param name="Why">What the system said about a failure, null unless it failed.</param>
public readonly record struct HowTheReportIsGoing(
    string Id, string Folder, HowAMomentEnded? Ended, string? Stage, TimeSpan Elapsed, string? Why);
