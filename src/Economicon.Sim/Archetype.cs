// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// A set of entity components: every entity that has exactly these lives in one table of the world, one
/// dense column per component (design section 4.3). What a module gets back when it registers the set, and
/// what a spawn names to say which components the new entity has.
/// </summary>
public sealed class Archetype
{
    internal Archetype(EntityTables tables, Component[] components)
    {
        Tables = tables;
        Components = components;
    }

    /// <summary>The tables of the one world the archetype was registered for.</summary>
    internal EntityTables Tables { get; }

    /// <summary>The components, in ordinal ID order whatever order the module named them in.</summary>
    internal Component[] Components { get; }

    /// <summary>
    /// The number of the archetype's table among the world's tables, which are numbered in the one order
    /// they are visited in. Known once every module has registered.
    /// </summary>
    internal int Table { get; set; }
}
