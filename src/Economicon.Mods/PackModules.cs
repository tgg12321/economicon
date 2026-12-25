// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Reflection;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Mods;

/// <summary>
/// The modules a run's packs bring: the step between loading the packs' code (<see cref="LoadedCode"/>) and
/// building a world from it. The modules come back in the resolved load order (see
/// <see cref="PackSet.Packs"/>), so the same packs give the same modules in the same order on every machine,
/// whatever order the host handed them in. A load with a fault brings no module at all, the way a pack set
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
    /// Every fault: the load's own when it had any, and otherwise what the declarations and the module
    /// identities they report turned out to be, so no fault is a follow-on of another.
    /// </summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether the packs' code could be read and the modules it brings told apart.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Reads what every assembly <paramref name="code"/> loaded declares, and gives back the modules it
    /// brings. This is the step that resolves a pack's own types, so a host that wants to show its player
    /// what the packs carry asks for that list first and calls this only once the player has agreed.
    /// </summary>
    /// <param name="code">
    /// The code the run's packs carry, already loaded. A load that is not <see cref="LoadedCode.Ok"/> took no
    /// assembly and so brings no module.
    /// </param>
    public static PackModules Of(LoadedCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (!code.Ok)
        {
            return new PackModules([], code.Errors);
        }

        var modules = ImmutableArray.CreateBuilder<PackModule>();
        var strangers = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var loaded in code.Assemblies)
        {
            // A presentation assembly declares screens and no module (PackScreens), so its declaration is not
            // read here: a host that draws loads both halves of a pack and only one of them brings modules.
            if (loaded.Runs is PackAssemblyRuns.Presentation)
            {
                continue;
            }

            // A declaration that cannot be used says nothing about the next assembly's, so the first one
            // refuses the whole set rather than gathering faults a modder would read as separate problems.
            var declared = loaded.Code.Declared(loaded.Assembly);
            if (declared.Error is { } refused)
            {
                return new PackModules([], [refused]);
            }

            if (ModulesOf(loaded, declared, modules, strangers) is { } unmade)
            {
                return new PackModules([], [unmade]);
            }
        }

        // An ID two packs claim is reported on its own and first: the rule below would report the same
        // collision once per pack without ever saying the two collide, which is the part a modder has to fix.
        var claimed = TwiceClaimedModules(modules);
        if (!claimed.IsEmpty)
        {
            return new PackModules([], claimed);
        }

        return strangers.Count == 0
            ? new PackModules(modules.DrainToImmutable(), [])
            : new PackModules([], strangers.DrainToImmutable());
    }

    // The modules one assembly declares, added to the list, with any whose ID is not under its own pack's ID
    // added to the second. Gives back the fault of the first module that could not be made at all: a run that
    // cannot make one module makes none, so nothing later is worth reporting beside it.
    private static ContentError? ModulesOf(
        LoadedCode.LoadedAssembly loaded,
        PackModuleDeclaration declared,
        ImmutableArray<PackModule>.Builder modules,
        ImmutableArray<ContentError>.Builder strangers)
    {
        foreach (var declaration in declared.Modules)
        {
            PackModule module;
            try
            {
                // Made once here for the identity it reports, which is the only place a module's ID can come
                // from: the manifest's word for it would be a claim the code could contradict. Making it and
                // asking its ID are the first lines of a pack's own code to run, and they may do anything -
                // including reaching a private library the runtime then refuses - so both are inside the
                // boundary the loader holds for a mod: whatever they throw is one pack's fault and names it.
                var made = declaration.New();
                module = new PackModule(loaded.Pack, made.Id, declaration.New);
            }
            catch (Exception threw)
            {
                return CouldNotBeMade(loaded, declaration, threw);
            }

            modules.Add(module);
            if (!string.Equals(module.Id.Pack, loaded.Pack, StringComparison.Ordinal))
            {
                strangers.Add(OutsideItsPack(loaded, module));
            }
        }

        return null;
    }

    private static ContentError CouldNotBeMade(
        LoadedCode.LoadedAssembly loaded,
        DeclaredModule declaration,
        Exception threw)
    {
        // Activator wraps whatever the constructor threw, and the wrapper says nothing a modder can use.
        var cause = threw is TargetInvocationException { InnerException: { } inner } ? inner : threw;
        var (kind, what) = NeedsSomethingMissing(cause)
            ? (ContentErrorKind.CodeNeedsAMissingMember, "needs something this run does not have")
            : (ContentErrorKind.ModuleThrewWhenMade, "threw");
        return new ContentError(
            kind,
            ContentStage.Reading,
            new ContentLocation(loaded.Pack, loaded.Assembly.Path, 0, 0),
            $"making the module '{declaration.Name}' of '{loaded.Pack}' {what}: "
                + $"{cause.GetType().Name}: {cause.Message}");
    }

    // A mod built against a member the assembly it is handed no longer has fails when the runtime goes to
    // resolve it, and that is a different fix from a mod whose own setup threw: one needs the build it was
    // compiled against, the other needs its code changed.
    private static bool NeedsSomethingMissing(Exception cause) =>
        cause is MissingMemberException or TypeLoadException or FileNotFoundException or FileLoadException
            or BadImageFormatException;

    private static ContentError OutsideItsPack(LoadedCode.LoadedAssembly loaded, PackModule module) =>
        new(
            ContentErrorKind.ModuleIdOutsideItsPack,
            ContentStage.Reading,
            new ContentLocation(loaded.Pack, loaded.Assembly.Path, 0, 0),
            $"the code of '{loaded.Pack}' declares the module '{module.Id}', which is under another pack's "
                + $"ID: a module of this pack has to be '{loaded.Pack}:{module.Id.Name}'")
        {
            Ids = [module.Id.ToString()],
        };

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
