// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a run folder holds, by name (design section 9): the report, the log, the command log, the replay,
/// and the trace a run writes only when it is asked for it. Named here once, because the report says which
/// files the run left and whoever reads a run folder looks for the same names.
/// </summary>
internal static class RunFiles
{
    public const string Report = "report.json";

    public const string Log = "log.jsonl";

    public const string Trace = "trace.json";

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
    /// What <c>econ serve</c> writes while it serves a world and deletes as it stops: the address clients
    /// reach that world on and this run's token (docs/formats/connection-file.md). A run folder holding
    /// this file is a world being served now; one left by a serve that ended holds everything but this.
    /// </summary>
    public const string Control = ConnectionFile.Name;

    /// <summary>
    /// A snapshot of the world as it stood at one tick, written when a control client asks for one and read
    /// back the same way a replay's snapshots are (docs/formats/replay-file.md). Named after the tick it
    /// holds, so a reader can tell the worlds of one run apart without opening them; asking twice at one
    /// tick writes the same world to the same file again.
    /// </summary>
    public static string SnapshotAt(long tick) => FormattableString.Invariant($"snapshot-{tick}.esnap");

    /// <summary>
    /// Where the hitches go while the run runs, spliced into the report when it ends and gone with it: the
    /// report keeps its hash trail open from the first tick, so a hitch cannot go straight into it
    /// (progress.md, T5). A run folder a reader sees never holds this file.
    /// </summary>
    public const string Hitches = "hitches.jsonl";
}
