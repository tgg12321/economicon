// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a run folder holds, by name (design section 9): the report, the log, and the trace a run writes only
/// when it is asked for it. Named here once, because the report says which files the run left and whoever
/// reads a run folder looks for the same names.
/// </summary>
internal static class RunFiles
{
    public const string Report = "report.json";

    public const string Log = "log.jsonl";

    public const string Trace = "trace.json";
}
