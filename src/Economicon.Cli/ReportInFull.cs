// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One crash report as a reader gets it: the manifest word for word, the log records it holds and the paths
/// of everything else in its folder (goal.md, "Agents can read them").
/// </summary>
/// <param name="Id">The report's id, which is the name of the folder it is in.</param>
/// <param name="Folder">Where the report is.</param>
/// <param name="Written">When it was written, or null where its folder no longer carries the stamp.</param>
/// <param name="Finished">
/// Whether the run finished writing the report. The manifest is written last and whole, so a report without
/// one is one its run died in the middle of; whatever evidence reached the folder is named all the same.
/// </param>
/// <param name="Problem">Why there is no manifest, and null where there is one.</param>
/// <param name="Manifest">
/// The manifest as the run wrote it, passed on rather than taken apart: every field a later build adds
/// reaches a reader without this verb being taught it (progress.md, T8).
/// </param>
/// <param name="Artifacts">The other files in the report folder, by path and size.</param>
/// <param name="RecentLog">The run's log records, or null where the manifest names no log file.</param>
internal sealed record ReportInFull(
    string Id,
    string Folder,
    DateTimeOffset? Written,
    bool Finished,
    string? Problem,
    JsonElement? Manifest,
    ImmutableArray<ReportFile> Artifacts,
    ReportLog? RecentLog);
