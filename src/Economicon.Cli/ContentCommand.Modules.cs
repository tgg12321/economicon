// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;

namespace Economicon.Cli;

// Where econ content's def types and rule values come from: the host's own modules and the ones the packs
// being read carry. Apart from ContentCommand.cs so neither file outgrows the length the guard scan allows.
internal static partial class ContentCommand
{
    /// <summary>What a load over a pack set is read against once the packs' own code is counted in.</summary>
    /// <param name="Modules">The host's modules, then the ones the packs' code brings.</param>
    /// <param name="Fingerprinted">The same modules with their versions, as a run's fingerprint has them.</param>
    /// <param name="Loaded">The assemblies of the set, loaded, or null where the verb read none.</param>
    private readonly record struct ReadWith(
        IReadOnlyList<IModule> Modules, IReadOnlyList<FingerprintedModule> Fingerprinted, LoadedCode? Loaded);

    /// <summary>
    /// The host's modules with every module the packs' own code declares added to them, in the packs'
    /// resolved load order. A pack that carries a mod brings that mod's def types and rule values with it,
    /// and they are what its own defs are checked against: a modder running this verb on the pack they just
    /// built has the mod in no catalog, and a run, a replay and <c>econ inspect</c> over the same packs read
    /// them against exactly this list (<see cref="NamedPacks"/>).
    /// </summary>
    /// <param name="hostModules">The modules of the host running the verb.</param>
    /// <param name="fingerprinted">That host's modules with their versions.</param>
    /// <param name="packs">The set being read, already opened.</param>
    /// <param name="verb">What was asked for: the layered answer for one path needs no pack's code.</param>
    private static ReadWith ModulesOf(
        IReadOnlyList<IModule> hostModules,
        IReadOnlyList<FingerprintedModule> fingerprinted,
        PackSet packs,
        ContentVerb verb)
    {
        if (verb is ContentVerb.File || !packs.Ok)
        {
            return new(hostModules, fingerprinted, null);
        }

        // Code that could not be read brings no module, and its faults are told with the rest of the set's
        // where the verb reports them (TheCodeOf).
        var loaded = LoadedCode.Of(packs);
        var brought = PackModules.Of(loaded);
        if (!brought.Ok || brought.Modules.IsEmpty)
        {
            return new(hostModules, fingerprinted, loaded);
        }

        var modules = new List<IModule>(hostModules);
        var versions = new List<FingerprintedModule>(fingerprinted);
        foreach (var module in brought.Modules)
        {
            // A pack declaring a module the host already has is a fault of that pack where a world is built
            // from it (ScenarioCode.AlreadyHeldBy). Here there is no world: the host's module stays, and the
            // pack's own is left out rather than registering one module's def types twice.
            if (modules.Exists(held => held.Id == module.Id))
            {
                continue;
            }

            var made = module.New();
            modules.Add(made);
            if (!versions.Exists(held => held.Id == made.Id))
            {
                versions.Add(new FingerprintedModule(made.Id, made.Version));
            }
        }

        return new(modules, versions, loaded);
    }
}
