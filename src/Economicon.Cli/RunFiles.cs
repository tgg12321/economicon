// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a run folder holds, by name (design section 9): the report, the log, the command log, the replay,
/// the bundle a failed run leaves, and the trace a run writes only when it is asked for it. Named here once,
/// because the report says which files the run left and whoever reads a run folder looks for the same names.
/// </summary>
internal static class RunFiles
{
    public const string Report = "report.json";

    public const string Log = "log.jsonl";

    public const string Trace = "trace.json";

    /// <summary>
    /// The world the run ended with, written only when the run was asked to keep it: a later
    /// <c>econ inspect</c> answers queries on it without the run being played again (design section 9).
    /// The state kept is the one after the run's last tick and no earlier tick can be asked for
    /// (work/m2-queries-watches/questions.md, A5).
    /// </summary>
    public const string Snapshot = "world.snapshot";

    /// <summary>
    /// The run's command log: every command of every turn the session gathered, in the order the ticks
    /// applied them (docs/formats/command-log-file.md). Always written, because every world of a run is
    /// played inside a session, and a run of a world nobody gave an order to leaves its header alone.
    /// </summary>
    public const string Commands = "commands.ecmd";

    /// <summary>
    /// The run's replay: what its world was built from, the commands its ticks applied and the hash of
    /// every checkpoint tick (docs/formats/replay-file.md). Always written, and written as the run goes, so
    /// a run that failed leaves the replay of everything it played up to the failure.
    /// </summary>
    public const string Replay = "replay.erpl";

    /// <summary>
    /// The bundle of the run's first failure, written only by a run that failed (design section 9): the
    /// replay, the snapshot of the world as it stood before the failing tick, the last of the log and the
    /// hash trail, in one file a reader can hand back for a replay of the failure
    /// (docs/formats/failure-bundle-file.md).
    /// </summary>
    public const string Bundle = "failure.ebun";

    /// <summary>
    /// Where the hitches go while the run runs, spliced into the report when it ends and gone with it: the
    /// report keeps its hash trail open from the first tick, so a hitch cannot go straight into it
    /// (progress.md, T5). A run folder a reader sees never holds this file.
    /// </summary>
    public const string Hitches = "hitches.jsonl";
}
