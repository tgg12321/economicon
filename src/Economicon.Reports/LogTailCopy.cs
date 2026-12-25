// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What became of the end of a log file in the report of a run that did not end: the bytes copied into the
/// report, or the reason none were, which the manifest says so that a reader never has to guess whether the
/// run kept a log at all.
/// </summary>
internal readonly record struct LogTailCopy(long Bytes, string? NotWritten);
