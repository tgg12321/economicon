// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What one entry of a def file does to the defs the packs before it left (<see cref="DefOperations"/>). A
/// pack writes one of the last four as a field of the entry, holding the fields the operation is about
/// (questions.md, A1); an entry that writes none of them is a def.
/// </summary>
internal enum DefOperation
{
    /// <summary>
    /// The entry is a def: it brings in a def of its own ID, or replaces whole the def an earlier pack
    /// declared under that ID (goal.md, "Decisions already made").
    /// </summary>
    Declare = 0,

    /// <summary>The entry brings in a def that must be new: an ID that is already there is a fault.</summary>
    Add = 1,

    /// <summary>The entry replaces the def of its ID whole, dropping every field and patch it had.</summary>
    Replace = 2,

    /// <summary>The entry writes the fields it names over the def of its ID and leaves the rest alone.</summary>
    Patch = 3,

    /// <summary>The entry takes the def of its ID out of the set.</summary>
    Remove = 4,
}
