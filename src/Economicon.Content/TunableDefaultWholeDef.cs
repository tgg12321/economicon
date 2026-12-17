// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The value a whole-number tunable starts at, as a def of the game's base pack: the tunable's
/// <c>pack:name</c> and the number to give it. Read when a world is built, in the place of the default the
/// module named in its own code, so a game's balance numbers live in content a mod can patch
/// (design section 9).
/// </summary>
/// <remarks>
/// One def per tunable, rather than one def holding a list of them: a record that two content trees wrote is
/// merged field by field and a list is replaced whole (MergedFields.cs), so a mod that wanted to change one
/// default in a list would have to restate every other entry of it. The kind of value is the def type and
/// not a field, as Factorio types a mod setting by its prototype
/// (work/m3-world-content/progress.md, T5): a def file cannot hold an optional whole number beside an
/// optional Fixed64, and one Fixed64 field for both would cap a whole-number tunable at 2³¹.
/// The tunable is named as text and not as a <see cref="Core.NamespacedId"/> because an ID is not a type a
/// def field holds; what it names is checked when the world is built.
/// </remarks>
internal sealed record TunableDefaultWholeDef
{
    /// <summary>The <c>pack:name</c> of the tunable this def gives a starting value to.</summary>
    public required string Tunable { get; init; }

    /// <summary>The value it starts at, which must be inside the range its module registered.</summary>
    public required long Value { get; init; }
}
