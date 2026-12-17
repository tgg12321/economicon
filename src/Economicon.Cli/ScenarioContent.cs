// SPDX-License-Identifier: AGPL-3.0-only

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
    /// The database the world of <paramref name="scenario"/> reads, loaded from the packs it names. A
    /// scenario that names none is a world with no content, which is every scenario of a format before the
    /// packs were in it.
    /// </summary>
    /// <exception cref="ScenarioContentException">A pack it names is missing or holds a fault.</exception>
    public static DefDatabase LoadedFor(ScenarioFile scenario, IModule[] modules)
    {
        if (scenario.Packs.Count == 0)
        {
            return DefDatabase.None();
        }

        // No player order: the order the packs load in is the one their dependencies and their IDs give, so
        // the order a scenario happens to list them in never silently decides what overrides what.
        using var packs = PackSet.Open([.. scenario.Packs]);

        // The values a rule may name are a game's modules' to register, and nothing registers one yet, so the
        // catalogue handed in is empty, as econ content hands it in empty.
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), new RuleValueCatalogue([]), WorldSettingsDef.Check);
        return load.Database is { } database && load.Ok
            ? database
            : throw ScenarioContentException.Of(scenario.Path, load.Errors);
    }
}
