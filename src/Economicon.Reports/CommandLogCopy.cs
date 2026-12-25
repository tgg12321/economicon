// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What became of the command log of a recording run: the bytes copied into the report, or the reason it
/// could not be copied, which the manifest says so that a reader never has to guess why a replay is missing.
/// </summary>
internal readonly record struct CommandLogCopy(long Bytes, string? NotCopied);
