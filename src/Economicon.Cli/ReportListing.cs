// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// A page of the crash reports a folder holds, newest first, with how many there are in all
/// (.claude/rules/visibility.md).
/// </summary>
internal sealed record ReportListing(
    string ReportsFolder, int Total, int Skipped, int Limit, ImmutableArray<ReportListed> Shown);
