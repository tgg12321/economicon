// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;

namespace Economicon.Cli;

// Where econ content's def types and rule values come from: the host's own modules and the ones the packs
// being read carry. Apart from ContentCommand.cs so neither file outgrows the length the guard scan allows.
internal static partial class ContentCommand
{
    /// <summary>
    /// The host's modules with every module the packs' own code declares added to them, in the packs'
    /// resolved load order. A pack that carries a mod brings that mod's def types and rule values with it,
    /// and they are what its own defs are checked against: a modder running this verb on the pack they just
    /// built has the mod in no catalog, and a run, a replay and <c>econ inspect</c> over the same packs read
    /// them against exactly this list (<see cref="NamedPacks"/>).
    /// </summary>
    /// <param name="hostModules">The modules of the host running the verb.</param>
    /// <param name="packs">The set being read, already opened.</param>
    /// <param name="verb">What was asked for: only a verb that reads defs needs the packs' def types.</param>
    private static IReadOnlyList<IModule> ModulesOf(
        IReadOnlyList<IModule> hostModules, PackSet packs, ContentVerb verb)
    {
        // The layered answer for one path reads no def, and the code listing is about what became of each
        // assembly before any module is made from it, so neither loads a module here.
        if (verb is ContentVerb.File or ContentVerb.Code || !packs.Ok)
        {
            return hostModules;
        }

        // Code that could not be read brings no module, and its faults are told with the rest of the set's
        // where the verb reports them (TheCodeOf).
        var brought = PackModules.Of(LoadedCode.Of(packs));
        if (!brought.Ok || brought.Modules.IsEmpty)
        {
            return hostModules;
        }

        var modules = new List<IModule>(hostModules);
        foreach (var module in brought.Modules)
        {
            // A pack declaring a module the host already has is a fault of that pack where a world is built
            // from it (ScenarioCode.AlreadyHeldBy). Here there is no world: the host's module stays, and the
            // pack's own is left out rather than registering one module's def types twice.
            if (!modules.Exists(held => held.Id == module.Id))
            {
                modules.Add(module.New());
            }
        }

        return modules;
    }
}
