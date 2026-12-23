// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The code a scenario's packs carry, read into the catalog its run is built from. A scenario whose packs
/// carry the module it names runs on the module the pack brought, with nothing of that mod compiled into the
/// binary (work/m6-mod-loader/goal.md, Done when, item 1). A verb working on a file rather than a scenario
/// loads the code of the packs its command line names the same way (<see cref="NamedPacks"/>).
/// </summary>
internal static class ScenarioCode
{
    /// <summary>
    /// A catalog of the host's modules and the ones the scenario's packs bring, in the packs' resolved load
    /// order, and what reading that code cost. The catalog handed in comes back where the scenario names no
    /// pack, where its packs carry no code, and where its packs hold a fault - that fault belongs to the
    /// content read, which tells it once.
    /// </summary>
    /// <exception cref="ScenarioContentException">
    /// A pack's code could not be loaded, two packs' code declares one module ID, or a pack's code declares a
    /// module the host already has.
    /// </exception>
    public static ScenarioModules AddedTo(ModuleCatalog catalog, ScenarioFile scenario, TimeProvider time)
    {
        if (scenario.Packs.Count == 0)
        {
            return new ScenarioModules(catalog, [], 0);
        }

        var started = time.GetTimestamp();
        var (withTheCode, hashed) = WithTheCodeOf(catalog, scenario);
        return new ScenarioModules(withTheCode, hashed, AddedCost.NanosecondsOf(time.GetElapsedTime(started)));
    }

    // The catalog with every module the scenario's packs declare, built from the code in those packs, and
    // that code hashed: the fingerprint of the run is taken from the same load the modules came out of, so
    // what it says ran is what ran.
    private static (ModuleCatalog Catalog, ImmutableArray<FingerprintedCode> Hashed) WithTheCodeOf(
        ModuleCatalog catalog, ScenarioFile scenario)
    {
        // Opened a second time, after the content read opens the same folders: the def types that read needs
        // come from the modules, and the modules come from the code in these packs. Load time only, and
        // nothing of a run exists yet (work/m6-mod-loader/progress.md, T4).
        using var packs = PackSet.Open([.. scenario.Packs]);
        var code = LoadedCode.Of(packs);
        var brought = PackModules.Of(code);
        if (!brought.Ok)
        {
            throw ScenarioContentException.Of(scenario.Path, brought.Errors);
        }

        var hashed = code.Fingerprinted;
        if (brought.Modules.IsEmpty)
        {
            return (catalog, hashed);
        }

        var alreadyHeld = AlreadyHeldBy(catalog, brought.Modules);
        return alreadyHeld.IsEmpty
            ? (catalog.With([.. brought.Modules.Select(module => module.New)]), hashed)
            : throw ScenarioContentException.Of(scenario.Path, alreadyHeld);
    }

    /// <summary>
    /// A fault for every module a pack declares that the host's catalog already has. The two would be modules
    /// of one ID in one run, which no world can tell apart, and the host's one is not the pack's to replace.
    /// </summary>
    internal static ImmutableArray<ContentError> AlreadyHeldBy(
        ModuleCatalog catalog, ImmutableArray<PackModule> brought)
    {
        var held = catalog.Ids;
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var module in brought)
        {
            for (var i = 0; i < held.Count; i++)
            {
                if (held[i] == module.Id)
                {
                    faults.Add(AlreadyHeld(module));
                    break;
                }
            }
        }

        return faults.DrainToImmutable();
    }

    private static ContentError AlreadyHeld(PackModule module) =>
        new(
            ContentErrorKind.DuplicateModuleId,
            ContentStage.Reading,
            new ContentLocation(module.Pack, PackManifest.FileName, 0, 0),
            $"the code of '{module.Pack}' declares the module '{module.Id}', which this program already has, "
                + "and no world can tell two modules of one ID apart");
}
