// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The engine's own names around reloading content: the command type that is the one way to put another
/// database in a running world's use, and the reason the engine refuses a reload for. A host prepares a
/// database off the tick, stages it with <see cref="World.StageReload"/> and submits the command that call
/// hands back; everything else about a reload is named here.
/// </summary>
public static class ContentReloads
{
    /// <summary>
    /// The module the engine registers the reload action and the reload command type under. It owns no
    /// store: the defs a world reads are not its state, so a reload moves no store's hash.
    /// </summary>
    public const string Module = "engine:content";

    /// <summary>
    /// The command type, and the action it runs, that swaps a world's database: the only thing that changes
    /// what <see cref="World.Defs"/> is. Its payload is a <see cref="ContentReload"/>.
    /// </summary>
    public const string CommandType = "engine:reload-content";

    /// <summary>
    /// Why a reload is refused: this world has nothing staged that the command names. A replay runs into it,
    /// because a command log holds the reload but no preparation ran; so does a command for a candidate
    /// another, newer one superseded, and a reload already applied.
    /// </summary>
    public const string NoCandidate = "engine:no-reload-candidate";

    /// <summary>
    /// Why a reload is refused: the candidate has def IDs the content in use has not. A def's dense ID is
    /// its slot, which a running world's state already holds, so a database with other slots is not a
    /// database this world can read.
    /// </summary>
    public const string DefsAdded = "engine:reload-adds-defs";

    /// <summary>
    /// Why a reload is refused: the content in use has def IDs the candidate has not, which the world's
    /// state may name. The same reason as <see cref="DefsAdded"/>, named apart because a modder who deleted
    /// a file has done the opposite of one who added one.
    /// </summary>
    public const string DefsRemoved = "engine:reload-removes-defs";

    /// <summary>Why a reload is refused: an existing def ID moves to another dense slot.</summary>
    public const string DefSlotsChanged = "engine:reload-changes-def-slots";

    /// <summary>Why a reload is refused: an existing def ID changes its runtime def type.</summary>
    public const string DefTypesChanged = "engine:reload-changes-def-types";

    /// <summary>
    /// Why a reload is refused: the candidate changes the world settings def, whose numbers size the
    /// world's chunks, queues and buffers when it is built and cannot be resized under a running world.
    /// </summary>
    public const string WorldSettingsChanged = "engine:reload-changes-world-settings";

    /// <summary>
    /// Why a reload is refused: the candidate changes a tunable's default def. A default is read when a
    /// world is built; the running world's tunable has been settable since, so reloading one would either
    /// overwrite what the session set or change nothing, and neither is what the edit asked for.
    /// </summary>
    public const string TunableDefaultChanged = "engine:reload-changes-a-tunable-default";

    /// <summary>
    /// Why a reload is refused: the candidate compiles a formula, a modifier or an effect to something other
    /// than the content in use did. A world's systems take the compiled rules they evaluate once, while they
    /// register, and size their scratch space from them, so a database swap leaves the old formula running:
    /// reporting such a reload as applied would say the edit took when it did not.
    /// </summary>
    public const string RulesChanged = "engine:reload-changes-a-rule";

    /// <summary>
    /// Why a reload is refused: the session has more than one peer. Every peer would have to load the same
    /// content and apply it at the same tick, and nothing in the engine ships a pack edit between peers.
    /// </summary>
    public const string SeveralPeers = "engine:reload-in-a-session-of-several-peers";
}
