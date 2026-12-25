// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The records of the run's own log that a report holds, as many of them as a reader asked to see. The last
/// ones are the ones shown: the run was logging up to the moment it crashed, so the end of the log is what
/// the crash came out of.
/// </summary>
/// <param name="File">The file in the report the records came from.</param>
/// <param name="Records">How many records it holds in all.</param>
/// <param name="NotShown">How many of them come before the ones shown.</param>
/// <param name="NotRecords">How many of its lines are no record at all, which is damage to the file.</param>
/// <param name="Shown">The records themselves, each as the run's log writer wrote it.</param>
/// <param name="Problem">Why there are none, and null where the file was read.</param>
internal sealed record ReportLog(
    string File,
    int Records,
    int NotShown,
    int NotRecords,
    ImmutableArray<JsonElement> Shown,
    string? Problem);
