// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;

namespace Economicon.Cli;

// The half of econ content that reads the modules a pack set's own code declares. A def type reaches a load
// through a module and nowhere else, so a pack set carrying its own code is read against the def types that
// code registers; without this the one pack a game ships of itself would be a pack full of defs of types
// nobody registered, and every def file of a created game a fault (work/m7-new-game-guide/progress.md, T2).
// econ run and econ inspect read a pack set in this same order already (ScenarioCode, NamedPacks).
internal static partial class ContentCommand
{
    /// <summary>No pack of the set brought a module, so what the host handed in stands unchanged.</summary>
    private static readonly PacksOwnCode NoModuleOfTheirOwn = new(null, null, null, null);

    /// <summary>
    /// What the packs' own code adds to the run: the assemblies loaded, and the def types, rule values and
    /// module list a load over these packs has with them. The three are null where no pack brought a module.
    /// </summary>
    /// <param name="Loaded">The assemblies of the set, loaded, or null where none were read.</param>
    /// <param name="DefTypes">The def types the host's and the packs' modules register together.</param>
    /// <param name="Values">The rule values those same modules register.</param>
    /// <param name="Modules">Every module a run over these packs would be made with, with its version.</param>
    private readonly record struct PacksOwnCode(
        LoadedCode? Loaded,
        DefTypeRegistry? DefTypes,
        RuleValueCatalogue? Values,
        IReadOnlyList<FingerprintedModule>? Modules);

    /// <summary>
    /// The code these packs carry, loaded, and the modules it declares added to <paramref name="catalog"/>.
    /// A set that would not open carries nothing to load, and neither does the verb that asks about a pack's
    /// files alone or a caller that named its own def types instead of a catalog.
    /// </summary>
    private static PacksOwnCode TheirOwnCode(ContentOptions asked, PackSet packs, ModuleCatalog? catalog)
    {
        if (catalog is null || !packs.Ok || asked.Verb == ContentVerb.File)
        {
            return NoModuleOfTheirOwn;
        }

        var loaded = LoadedCode.Of(packs);
        if (!loaded.Ok)
        {
            // The assemblies are the fault, told once by the verbs that report code; no module is made out
            // of a set that was not wholly loaded.
            return NoModuleOfTheirOwn with { Loaded = loaded };
        }

        // A module the loader refuses, and one this binary already has (no world could tell two modules of
        // one ID apart), bring no def type: the set is then read against the host's own def types exactly as
        // it was before this, and a def of a type nothing registered stays the fault it has always been.
        // Naming the refused module itself as a fault of its pack is an answer this verb does not give yet
        // (work/m7-new-game-guide/progress.md, T2, follow-ups).
        var brought = PackModules.Of(loaded);
        if (!brought.Ok
            || brought.Modules.IsEmpty
            || !ScenarioCode.AlreadyHeldBy(catalog, brought.Modules).IsEmpty)
        {
            return NoModuleOfTheirOwn with { Loaded = loaded };
        }

        var withTheirCode = catalog.With([.. brought.Modules.Select(module => module.New)]);
        return new PacksOwnCode(
            loaded, withTheirCode.DefTypes(), withTheirCode.RuleValues(), withTheirCode.IdsWithVersions);
    }
}
