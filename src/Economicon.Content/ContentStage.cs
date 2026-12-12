// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The step of loading that found a fault. A later step runs only when the earlier ones found nothing, so no
/// error is ever a follow-on of another (design section 7).
/// </summary>
public enum ContentStage
{
    /// <summary>No stage: the default value.</summary>
    None = 0,

    /// <summary>Reading what a pack holds: its archive, its files, its manifest and their text.</summary>
    Reading = 1,

    /// <summary>
    /// Putting the packs in load order: what each pack depends on, which game versions it works with and
    /// the player's own order. It runs only when reading found no fault, because a pack whose manifest
    /// could not be read has no known ID for another pack to depend on.
    /// </summary>
    Ordering = 2,

    /// <summary>
    /// Reading the packs' def files and binding each def to the record type its def type was registered
    /// with: the fields a def writes, their values and the numbers in them. It runs only when the packs
    /// could be read and ordered, because a pack with no known ID has no defs to name.
    /// </summary>
    Binding = 3,

    /// <summary>
    /// Resolving what each def inherits from its parent and what a later pack's operations changed, and
    /// binding every def that no single file holds whole. It runs only when every def's own fields bound,
    /// because a def whose own fields are wrong has nothing sound for another def to inherit. Listed in the
    /// order the stages run, but numbered after the stages that were there before it, so no stage already
    /// published changes its number.
    /// </summary>
    Resolving = 6,

    /// <summary>
    /// Reading the rules the bound defs carry: parsing each one, checking its types against the def that
    /// carries it and the values the caller registered, and compiling it. It runs only when every def of
    /// every pack bound, because a rule reads the fields of its own def and a def that did not bind has none.
    /// </summary>
    Rules = 4,

    /// <summary>
    /// Looking up what every def refers to among the defs the load has: a reference at the top level of a
    /// def, inside a list or inside a nested record. It runs only when every def of every pack bound and
    /// every rule compiled, because a def that did not bind is a reference nobody could resolve anyway.
    /// </summary>
    References = 5,

    /// <summary>
    /// The checks the caller attached to the load, which run after the references: the checks across defs,
    /// and what a feature of the engine's own makes of the defs it owns - the input bindings a pack declared,
    /// for one. Each runs only when every stage before it found nothing. Numbered after the stages that were
    /// there before it, so no stage already published changes its number.
    /// </summary>
    Checks = 7,
}
