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
    /// <param name="packs">The packs in load order, which the run says it was built from.</param>
    /// <exception cref="ScenarioContentException">A pack it names is missing or holds a fault.</exception>
    public static ScenarioWorldContent LoadedFor(
        ScenarioFile scenario, IModule[] modules, out ImmutableArray<OrderedPack> packs)
    {
        var read = LoadedFrom(scenario.Packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        packs = read.Packs;
        return read.Defs is { } defs
            ? new ScenarioWorldContent(defs, read.Rules)
            : throw ScenarioContentException.Of(scenario.Path, read.Faults);
    }

    /// <summary>
    /// What these pack folders hold: their defs and their load order, or the faults that stopped them. A
    /// caller that names no folder reads a world with no content, which is what a world built before packs
    /// were in the scenario format holds.
    /// </summary>
    /// <param name="folders">Where each pack lies, in the order they were named.</param>
    /// <param name="defTypes">The def types the modules of the program register.</param>
    /// <param name="values">The values the modules of the program let a rule name.</param>
    public static ContentRead LoadedFrom(
        IReadOnlyList<string> folders, DefTypeRegistry defTypes, RuleValueCatalogue values)
    {
        ArgumentNullException.ThrowIfNull(folders);
        if (folders.Count == 0)
        {
            // Still against the modules' own catalogue: a scenario with no packs loads modules that bind
            // rule values, and binding against an empty catalogue would refuse every one of them.
            return new ContentRead(DefDatabase.None(), CompiledRules.None(values), [], []);
        }

        // No player order: the order the packs load in is the one their dependencies and their IDs give, so
        // the order they happen to be named in never silently decides what overrides what.
        using var packs = PackSet.Open([.. folders]);

        var load = ContentLoad.Of(packs, defTypes, values, WorldSettingsDef.Check);
        return load.Database is { } database && load.Ok
            ? new ContentRead(database, load.Rules, packs.Packs, [])
            : new ContentRead(null, load.Rules, packs.Packs, load.Errors);
    }
}
