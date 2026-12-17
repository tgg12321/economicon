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
    /// The database the world of <paramref name="scenario"/> reads, loaded from the packs it names. A
    /// scenario that names none is a world with no content, which is every scenario of a format before the
    /// packs were in it.
    /// </summary>
    /// <exception cref="ScenarioContentException">A pack it names is missing or holds a fault.</exception>
    public static DefDatabase LoadedFor(ScenarioFile scenario, IModule[] modules)
    {
        var database = LoadedFrom(scenario.Packs, ModuleDefTypes.Of(modules), out var faults);
        return database ?? throw ScenarioContentException.Of(scenario.Path, faults);
    }

    /// <summary>
    /// The database these pack folders hold, or null with <paramref name="faults"/> saying what is wrong with
    /// them. A caller that names no folder reads a world with no content, which is what a world built before
    /// packs were in the scenario format holds.
    /// </summary>
    /// <param name="folders">Where each pack lies, in the order they were named.</param>
    /// <param name="defTypes">The def types the modules of the program register.</param>
    /// <param name="faults">What is wrong with the packs, empty where the load is good.</param>
    public static DefDatabase? LoadedFrom(
        IReadOnlyList<string> folders, DefTypeRegistry defTypes, out ImmutableArray<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(folders);
        faults = [];
        if (folders.Count == 0)
        {
            return DefDatabase.None();
        }

        // No player order: the order the packs load in is the one their dependencies and their IDs give, so
        // the order they happen to be named in never silently decides what overrides what.
        using var packs = PackSet.Open([.. folders]);

        // The values a rule may name are a game's modules' to register, and nothing registers one yet, so the
        // catalogue handed in is empty, as econ content hands it in empty.
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]), WorldSettingsDef.Check);
        if (load.Database is { } database && load.Ok)
        {
            return database;
        }

        faults = load.Errors;
        return null;
    }
}
