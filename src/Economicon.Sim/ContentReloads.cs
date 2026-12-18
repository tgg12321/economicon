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
}
