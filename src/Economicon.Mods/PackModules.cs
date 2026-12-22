// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Mods;

/// <summary>
/// The modules a run's packs bring: the one call a host makes between resolving its packs and building a
/// world from them. Every pack that carries code is loaded in the resolved load order (see
/// <see cref="PackSet.Packs"/>), so the same packs give the same modules in the same order on every machine,
/// whatever order the host handed them in. A set with a fault brings no module at all, the way a pack set
/// with a fault has no load order: half a mod's code is never loaded into a world.
/// </summary>
public sealed class PackModules
{
    private PackModules(ImmutableArray<PackModule> modules, ImmutableArray<ContentError> errors)
    {
        Modules = modules;
        Errors = errors;
    }

    /// <summary>
    /// Every module the packs bring, by pack in load order and within a pack in the order its assemblies and
    /// their declarations list them. Empty when <see cref="Errors"/> is not.
    /// </summary>
    public ImmutableArray<PackModule> Modules { get; }

    /// <summary>
    /// Every fault: from loading the assemblies when loading found any, and from the module identities they
    /// report otherwise, so no fault is a follow-on of another.
    /// </summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether the packs' code could be loaded and the modules it brings told apart.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Loads the code of every pack in <paramref name="packs"/> that carries any, and gives back the modules
    /// it brings. Only the assemblies the manifest says run in the simulation are loaded; a presentation
    /// assembly brings no module to a world and is left to the host that draws one.
    /// </summary>
    /// <param name="packs">
    /// The packs of the run, read and ordered. A set that is not <see cref="PackSet.Ok"/> holds no pack open
    /// and so brings no module.
    /// </param>
    public static PackModules Of(PackSet packs)
    {
        ArgumentNullException.ThrowIfNull(packs);

        var modules = ImmutableArray.CreateBuilder<PackModule>();
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        for (var i = 0; i < packs.Opened.Length; i++)
        {
            Loaded(packs.Opened[i], packs.Packs[i].Manifest, modules, faults);
        }

        if (faults.Count > 0)
        {
            return new PackModules([], faults.DrainToImmutable());
        }

        var claimed = TwiceClaimedModules(modules);
        return claimed.IsEmpty
            ? new PackModules(modules.DrainToImmutable(), [])
            : new PackModules([], claimed);
    }

    /// <summary>
    /// One pack's simulation assemblies loaded, each adding the modules it declares, or the fault of the
    /// first one that could not be loaded: an assembly that is refused says nothing about the next.
    /// </summary>
    private static void Loaded(
        ContentPack pack,
        PackManifest manifest,
        ImmutableArray<PackModule>.Builder modules,
        ImmutableArray<ContentError>.Builder faults)
    {
        PackCode? code = null;
        foreach (var assembly in manifest.Assemblies)
        {
            if (assembly.Runs is not PackAssemblyRuns.Simulation)
            {
                continue;
            }

            var loaded = (code ??= new PackCode(pack)).Load(assembly.Path);
            if (loaded.Error is { } refused)
            {
                faults.Add(refused);
                return;
            }

            foreach (var make in loaded.Modules)
            {
                // Made once here for the identity it reports, which is the only place a module's ID can come
                // from: the manifest's word for it would be a claim the code could contradict.
                modules.Add(new PackModule(pack.Pack, make().Id, make));
            }
        }
    }

    /// <summary>
    /// A fault for every module ID more than one pack's code claims, naming the pack that claimed it first
    /// and the one that claimed it again. Looked up by ID and never enumerated, so the faults come back in
    /// the order the modules were loaded in and in no other.
    /// </summary>
    private static ImmutableArray<ContentError> TwiceClaimedModules(ImmutableArray<PackModule>.Builder modules)
    {
        var firstClaim = new Dictionary<NamespacedId, PackModule>(modules.Count);
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var module in modules)
        {
            if (firstClaim.TryGetValue(module.Id, out var first))
            {
                faults.Add(TwoPacksClaiming(first, module));
                continue;
            }

            firstClaim[module.Id] = module;
        }

        return faults.DrainToImmutable();
    }

    private static ContentError TwoPacksClaiming(PackModule first, PackModule again) =>
        new(
            ContentErrorKind.DuplicateModuleId,
            ContentStage.Reading,
            new ContentLocation(first.Pack, PackManifest.FileName, 0, 0),
            $"the code of '{first.Pack}' and the code of '{again.Pack}' both declare the module "
                + $"'{first.Id}', and no world can tell two modules of one ID apart")
        {
            Also = new ContentLocation(again.Pack, PackManifest.FileName, 0, 0),
            Ids = [first.Id.ToString()],
        };
}
