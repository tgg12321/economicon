// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What became of one moment request, taken by the frame that asked for it so that the player is shown where
/// his report is or told plainly why there is none
/// (<see cref="MomentRequests.TryTakeWhatEnded"/>, goal.md, <i>Visibility</i>).
/// </summary>
/// <param name="Id">The report's own id, which is what a reader names it by.</param>
/// <param name="Folder">
/// The folder it was collected into. It holds the bundle for a published report and is gone for the rest,
/// which is what keeps a cancelled or failed request out of every listing.
/// </param>
/// <param name="How">Whether it was published, cancelled or failed.</param>
/// <param name="Stage">
/// The stage that could not be finished, and null where none failed. A reason to show a player and to log:
/// the evidence, or the manifest the report itself is.
/// </param>
/// <param name="Why">What that stage said, as the system said it, and null where nothing failed.</param>
public sealed record MomentThatEnded(
    string Id, string Folder, HowAMomentEnded How, string? Stage, string? Why);
