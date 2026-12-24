// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Session;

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
    /// What <c>econ serve</c> writes while it serves a world and deletes as it stops: the address clients
    /// reach that world on and this run's token (docs/formats/connection-file.md). A run folder holding
    /// this file is a world being served now; one left by a serve that ended holds everything but this.
    /// </summary>
    public const string Control = ConnectionFile.Name;

    /// <summary>
    /// A snapshot of the world as it stood at one tick, written when a control client asks for one and read
    /// back the same way a replay's snapshots are (docs/formats/replay-file.md).
    /// </summary>
    /// <param name="tick">The tick the world was at.</param>
    /// <param name="ordinal">Which file of the serve this is, from <see cref="ControlArguments"/>' caller.</param>
    public static string SnapshotAt(long tick, int ordinal) =>
        FormattableString.Invariant($"snapshot-{ordinal}-tick{tick}.esnap");

    /// <summary>
    /// One of the two worlds <c>econ bisect</c> was asked to write where two runs first part ways, read back
    /// by <c>econ diff</c> the way any other snapshot is.
    /// </summary>
    /// <param name="which">Which of the two runs the world is of, as the report names it.</param>
    /// <param name="tick">The tick the two runs first part ways at.</param>
    public static string SnapshotOf(string which, long tick) =>
        FormattableString.Invariant($"snapshot-{which}-tick{tick}.esnap");

    /// <summary>
    /// A picture of one column of a grid store as it stood at one tick, written when a control client asks
    /// for one; the scale its colours stand for is in the answer, not in the file.
    /// </summary>
    /// <param name="store">The <c>pack:name</c> of the store drawn.</param>
    /// <param name="column">Which of its columns was drawn.</param>
    /// <param name="tick">The tick the world was at.</param>
    /// <param name="ordinal">Which file of the serve this is.</param>
    public static string FieldImageOf(NamespacedId store, int column, long tick, int ordinal) =>
        FormattableString.Invariant($"field-{ordinal}-{AsAFileName(store.ToString())}-{column}-tick{tick}.png");

    /// <summary>
    /// A picture of one presentation view, drawn on its own when a control client asks a served world for
    /// one; the size it was drawn at is in the answer, not in the file.
    /// </summary>
    /// <param name="view">The <c>pack:name</c> of the view drawn.</param>
    /// <param name="tick">The tick the world was at.</param>
    /// <param name="ordinal">Which file of the serve this is.</param>
    public static string ScreenshotOf(NamespacedId view, long tick, int ordinal) =>
        FormattableString.Invariant($"screenshot-{ordinal}-{AsAFileName(view.ToString())}-tick{tick}.png");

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

    // A pack:name is the one part of a written file's name that is not ours, and it holds characters a file
    // name may not (':' between the pack and the name, '/' inside the name): every character that is not a
    // letter, a digit or a dash becomes a dash, so any ID a module registers leaves a name Windows takes.
    private static string AsAFileName(string id) =>
        string.Create(id.Length, id, (name, from) =>
        {
            for (var at = 0; at < from.Length; at++)
            {
                name[at] = char.IsAsciiLetterOrDigit(from[at]) || from[at] == '-' ? from[at] : '-';
            }
        });
}
