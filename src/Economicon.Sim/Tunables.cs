// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The engine's own names around tunables: the store their values live in, the command type that is the one
/// way to change one, and the reasons the engine refuses a set for (design section 9). A module registers a
/// tunable through <see cref="ModuleBuilder.AddTunable{T}"/> and reads it through the
/// <see cref="Tunable{T}"/> it gets back; everything else about a tunable is named here.
/// </summary>
public static class Tunables
{
    /// <summary>
    /// The store every world holds its tunables' values in: one row per tunable in ordinal ID order, one
    /// column of their values. It is hashed in the world's trail like any store, so a replay that sets the
    /// same tunables reaches the same state. A system names it among the stores it reads; a system or an
    /// action that names it among the stores it writes fails the world's load, because a value changes only
    /// through <see cref="CommandType"/>.
    /// </summary>
    public const string Store = "engine:tunables";

    /// <summary>
    /// The module the engine registers the tunables store, the set-tunable action and the set-tunable
    /// command type under.
    /// </summary>
    public const string Module = "engine:tunables";

    /// <summary>
    /// The command type, and the action it runs, that sets one tunable: the only thing that changes a
    /// tunable's value. Its payload is a <see cref="SetTunable"/>.
    /// </summary>
    public const string CommandType = "engine:set-tunable";

    /// <summary>Why a set is refused: no module of the world registered a tunable with that key.</summary>
    public const string NoSuchTunable = "engine:no-such-tunable";

    /// <summary>Why a set is refused: the value's type is not the one the tunable was registered with.</summary>
    public const string WrongType = "engine:tunable-wrong-type";

    /// <summary>Why a set is refused: the value is outside the range the tunable was registered with.</summary>
    public const string OutOfRange = "engine:tunable-out-of-range";
}
