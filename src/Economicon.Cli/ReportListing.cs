// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// A page of the reports a folder holds, the ones a crash left and the ones a player asked for alike,
/// newest first whichever kind each is, with how many there are in all (.claude/rules/visibility.md).
/// </summary>
internal sealed record ReportListing(
    string ReportsFolder, int Total, int Skipped, int Limit, ImmutableArray<ReportListed> Shown);
