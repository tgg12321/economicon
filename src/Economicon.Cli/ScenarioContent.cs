// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The content a scenario's world is built from: the packs its file names, read and checked through the same
/// two public calls a game's host and a mod's pack go through - <see cref="PackSet.Open"/> and
/// <see cref="ContentLoad.Of"/> - with the def types coming from the scenario's own modules
/// (.claude/rules/moddability.md: there is no path for the base game that a mod cannot take).
/// </summary>
internal static class ScenarioContent
{
    /// <summary>
    /// What the world of <paramref name="scenario"/> is built from, loaded from the packs it names: their
    /// defs and the rules compiled from them. A scenario that names no pack is a world with no content,
    /// which is every scenario of a format before the packs were in it.
    /// </summary>
    /// <param name="scenario">The scenario whose packs to read.</param>
    /// <param name="modules">The modules it named, whose def types say what its packs may hold.</param>
    /// <param name="code">
    /// The assemblies its packs brought, hashed, as <see cref="ScenarioCode"/> loaded them: what the run
    /// actually ran, which its own version numbers cannot say.
    /// </param>
    /// <param name="packs">The packs in load order, which the run says it was built from.</param>
    /// <param name="fingerprint">
    /// What the run was made with - those packs and these modules - which is what a peer claims at the start
    /// of a game and what a save or a replay of the run records.
    /// </param>
    /// <exception cref="ScenarioContentException">A pack it names is missing or holds a fault.</exception>
    public static ScenarioWorldContent LoadedFor(
        ScenarioFile scenario,
        IModule[] modules,
        ImmutableArray<FingerprintedCode> code,
        out ImmutableArray<OrderedPack> packs,
        out ContentFingerprint fingerprint)
    {
        var read = LoadedFrom(scenario.Packs, modules, code);
        packs = read.Packs;
        if (read.Defs is not { } defs || read.Fingerprint is not { } taken)
        {
            throw ScenarioContentException.Of(scenario.Path, read.Faults);
        }

        fingerprint = taken;
        return new ScenarioWorldContent(defs, read.Rules);
    }

    /// <summary>
    /// What these pack folders hold, read for a world that <paramref name="modules"/> will run: the same
    /// read as below, and the fingerprint of it, which only a caller that knows the modules can have.
    /// </summary>
    /// <param name="folders">Where each pack lies, in the order they were named.</param>
    /// <param name="modules">The modules of the run, whose def types say what its packs may hold.</param>
    /// <param name="code">The assemblies those packs brought, hashed, which the fingerprint carries.</param>
    public static ContentRead LoadedFrom(
        IReadOnlyList<string> folders, IReadOnlyList<IModule> modules, ImmutableArray<FingerprintedCode> code)
    {
        ArgumentNullException.ThrowIfNull(modules);
        return Read(folders, ModuleDefTypes.Of([.. modules]), ModuleRuleValues.Of([.. modules]), modules, code);
    }

    /// <summary>
    /// What these pack folders hold: their defs and their load order, or the faults that stopped them. A
    /// caller that names no folder reads a world with no content, which is what a world built before packs
    /// were in the scenario format holds.
    /// </summary>
    /// <param name="folders">Where each pack lies, in the order they were named.</param>
    /// <param name="defTypes">The def types the modules of the program register.</param>
    /// <param name="values">The values the modules of the program let a rule name.</param>
    /// <param name="code">
    /// The assemblies those packs brought, hashed, which the fingerprint carries. A caller with no world of
    /// its own names no module, because the module part of such a read is the file's own
    /// (<see cref="NamedPacks"/>).
    /// </param>
    public static ContentRead LoadedFrom(
        IReadOnlyList<string> folders,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ImmutableArray<FingerprintedCode> code) =>
        Read(folders, defTypes, values, [], code);

    // One read for both ways in: the fingerprint is taken while the pack set is still open, because it is
    // of the load and the packs together (ContentFingerprint.Of).
    private static ContentRead Read(
        IReadOnlyList<string> folders, DefTypeRegistry defTypes, RuleValueCatalogue values,
        IReadOnlyList<IModule> modules, ImmutableArray<FingerprintedCode> code)
    {
        ArgumentNullException.ThrowIfNull(folders);
        if (folders.Count == 0)
        {
            return new ContentRead(
                DefDatabase.None(), CompiledRules.None(values), [], [], ContentFingerprint.OfNoPacks(modules));
        }

        // No player order: the order the packs load in is the one their dependencies and their IDs give, so
        // the order they happen to be named in never silently decides what overrides what.
        using var packs = PackSet.Open([.. folders]);

        var load = ContentLoad.Of(packs, defTypes, values, WorldSettingsDef.Check);
        return load.Database is { } database && load.Ok
            ? new ContentRead(
                database, load.Rules, packs.Packs, [],
                ContentFingerprint.Of(load, packs, defTypes, Fingerprinted(modules), code))
            : new ContentRead(null, load.Rules, packs.Packs, load.Errors, null);
    }

    /// <summary>
    /// The modules as the fingerprint names them: ID and version, in the order handed in, which the
    /// fingerprint sorts by ID itself.
    /// </summary>
    internal static FingerprintedModule[] Fingerprinted(IReadOnlyList<IModule> modules)
    {
        var listed = new FingerprintedModule[modules.Count];
        for (var at = 0; at < modules.Count; at++)
        {
            listed[at] = new FingerprintedModule(modules[at].Id, modules[at].Version);
        }

        return listed;
    }
}
