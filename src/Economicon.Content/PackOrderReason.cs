// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Why a pack sits where it does in the load order, so a game can tell a player what put a mod there
/// (design section 7). The reason is the constraint that binds at that place: the pack loaded just before
/// it, when that is a pack it depends on, and otherwise its own ID.
/// </summary>
public enum PackOrderReason
{
    /// <summary>No reason: the default value.</summary>
    None = 0,

    /// <summary>
    /// It loads after a pack it depends on, named by <see cref="OrderedPack.Follows"/>: that pack is the
    /// reason it is not earlier.
    /// </summary>
    FollowsDependency = 1,

    /// <summary>
    /// Nothing it depends on held it back, so its ordinal pack ID decided its place: every pack before it
    /// either sorts before it or is a pack something there depends on.
    /// </summary>
    IdTieBreak = 2,

    /// <summary>The player's own order put it there, in place of the ID tie-break.</summary>
    PlayerOrder = 3,
}
