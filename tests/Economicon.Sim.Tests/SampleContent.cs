// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// The sample base pack loaded the way a game's host loads it: its module brings the def types, its files are
/// read from beside the binaries, and what comes out is the one database any number of worlds are handed.
/// </summary>
internal static class SampleContent
{
    /// <summary>The group whose members a stocking world stocks from, as the pack's file names it.</summary>
    internal static readonly NamespacedId Group = new("sample:group-001");

    /// <summary>A thing outside that group: what a test stocks instead, to move a reference in state.</summary>
    internal static readonly NamespacedId Spare = new("sample:thing-spare");

    /// <summary>
    /// How many defs the pack holds: seven things, the group that gathers two of them, the engine's own
    /// world settings, and the starting value it gives the engine's one tunable.
    /// </summary>
    internal const int Defs = 10;

    /// <summary>The pack on its own: the defs its own files write, with nothing changed about them.</summary>
    internal static DefDatabase Loaded() => Of(BasePack.Folder);

    /// <summary>
    /// The pack with whatever packs come after it, each named by the folder its files were copied to: a mod's
    /// pack reaches a test the way it reaches a game, as one source among the others.
    /// </summary>
    internal static DefDatabase Of(params string[] folders)
    {
        using var packs = PackSet.Open([.. folders]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule()), new RuleValueCatalogue([]));
        return load.Database
            ?? throw new InvalidOperationException(
                "The sample content did not load: " + string.Join("; ", load.Errors));
    }

    /// <summary>The slot of the def called <paramref name="id"/>, which the pack holds.</summary>
    internal static int SlotOf(DefDatabase defs, NamespacedId id) =>
        defs.TryGetSlot(id, out var slot)
            ? slot
            : throw new InvalidOperationException($"The sample base pack holds no def called '{id}'.");

    /// <summary>A reference to the def called <paramref name="id"/>, which the pack holds.</summary>
    internal static ContentRef ReferenceTo(DefDatabase defs, NamespacedId id) =>
        ContentRef.Of(SlotOf(defs, id));
}
