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
    internal static DefDatabase Of(params string[] folders) => DatabaseOf(Load(folders));

    /// <summary>
    /// A host whose worlds are handed both halves of one load: the defs the packs write and the rules their
    /// files carry, which a world of the same modules binds its stores to.
    /// </summary>
    internal static WorldHost HostOf(params string[] folders)
    {
        var load = Load(folders);
        return new WorldHost { Defs = DatabaseOf(load), Rules = load.Rules };
    }

    /// <summary>
    /// The whole load and not only its defs: the rules the pack's files carry are compiled against the values
    /// the same modules register, which is what a world of those modules binds its stores to.
    /// </summary>
    internal static ContentLoad Load(params string[] folders)
    {
        using var packs = PackSet.Open([.. folders]);
        return ContentLoad.Of(packs, DefTypes(), ModuleRuleValues.Of(Modules()));
    }

    /// <summary>
    /// The same load with the fingerprint of the packs it read, which is how a host names the content it
    /// hands a world: the two belong together, because a reload is applied by the fingerprint of the
    /// database that was prepared.
    /// </summary>
    internal static (DefDatabase Defs, CompiledRules Rules, ContentFingerprint Fingerprint) Fingerprinted(
        params string[] folders)
    {
        using var packs = PackSet.Open([.. folders]);
        var defTypes = DefTypes();
        var load = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of(Modules()));
        var named = Array.ConvertAll(
            Modules(), static module => new FingerprintedModule(module.Id, module.Version));
        return (DatabaseOf(load), load.Rules, ContentFingerprint.Of(load, packs, defTypes, named));
    }

    /// <summary>The slot of the def called <paramref name="id"/>, which the pack holds.</summary>
    internal static int SlotOf(DefDatabase defs, NamespacedId id) =>
        defs.TryGetSlot(id, out var slot)
            ? slot
            : throw new InvalidOperationException($"The sample base pack holds no def called '{id}'.");

    /// <summary>A reference to the def called <paramref name="id"/>, which the pack holds.</summary>
    internal static ContentRef ReferenceTo(DefDatabase defs, NamespacedId id) =>
        ContentRef.Of(SlotOf(defs, id));

    private static IModule[] Modules() => [new SampleModule(), new EngineDefsModule()];

    private static DefTypeRegistry DefTypes() => ModuleDefTypes.Of(Modules());

    private static DefDatabase DatabaseOf(ContentLoad load) =>
        load.Database
        ?? throw new InvalidOperationException(
            "The sample content did not load: " + string.Join("; ", load.Errors));
}
