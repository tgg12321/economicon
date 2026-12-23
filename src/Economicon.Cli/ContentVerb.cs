// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What <c>econ content</c> was asked for.</summary>
internal enum ContentVerb
{
    /// <summary>List a pack set in load order and report its faults.</summary>
    Validate,

    /// <summary>Answer for one path over that load order: the pack it comes from and the ones it overrides.</summary>
    File,

    /// <summary>
    /// List the code packs of the set and what became of each assembly they name, before a module is made
    /// from any of that code.
    /// </summary>
    Code,

    /// <summary>List the rules the set's defs carry, compiled, each beside where it was written.</summary>
    Rules,

    /// <summary>Print one def by its ID: its slot and every field beside where its value was written.</summary>
    Def,

    /// <summary>Print the table mapping each loaded def's dense ID back to its <c>pack:name</c>.</summary>
    Ids,

    /// <summary>
    /// Write the JSON Schema of every registered def type into a folder, for a modder's editor. Reads no
    /// pack: what a def file may hold comes from the def types alone.
    /// </summary>
    Schema,

    /// <summary>Write the loaded content back out as packs in the canonical form.</summary>
    Write,
}
