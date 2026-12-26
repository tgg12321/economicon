// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// The code one pack carries, loaded into a context of its own: the engine assemblies a mod was built
/// against resolve to the host's own copies, while a private library the mod ships stays its own, so two
/// packs may carry different versions of the same library.
/// </summary>
public sealed class PackCode
{
    private readonly ContentPack _pack;

    private readonly PackCodeSet _set;

    /// <summary>Prepares to load the assemblies <paramref name="pack"/> carries.</summary>
    public PackCode(ContentPack pack)
        : this(pack, RuntimeFeature.IsDynamicCodeSupported)
    {
    }

    // The seam the native-build test drives: it makes the loader answer the way a build without dynamic code
    // answers, rather than naming a build, so the test holds whatever host it runs on.
    internal PackCode(ContentPack pack, bool dynamicCodeSupported)
    {
        ArgumentNullException.ThrowIfNull(pack);
        _pack = pack;
        _set = PackCodeSet.Of(pack, dynamicCodeSupported);
    }

    // One pack of a run, which can be built on the other packs of that run.
    internal PackCode(ContentPack pack, PackCodeSet set)
    {
        _pack = pack;
        _set = set;
    }

    /// <summary>
    /// Loads the assembly at <paramref name="path"/> inside the pack, from the bytes the pack reads.
    /// </summary>
    /// <param name="path">The assembly's path inside the pack, as its manifest names it.</param>
    /// <param name="runs">
    /// Which half of the engine the manifest says it runs in. Only a simulation assembly is held to the tier
    /// stamp: the sim never ticks a presentation assembly, so the mod kit stamps none on it (tier P).
    /// </param>
    public PackAssemblyResult Load(string path, PackAssemblyRuns runs = PackAssemblyRuns.Simulation)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_set.ContextOf(_pack.Pack) is not { } context)
        {
            return Refused(
                path,
                ContentErrorKind.HostLoadsNoCode,
                "this pack carries code, and a native build loads no mod code");
        }

        var file = _pack.Read(path);
        if (file.Error is { } unread)
        {
            return new PackAssemblyResult(path, null, default, null, unread);
        }

        // A pack carries whatever the modder put in it, so these bytes may be anything: a build cut short, a
        // source file under a built file's name, an archive. The runtime refusing them is the only thing that
        // can say so, and that refusal belongs in the fault list beside every other content fault.
        Assembly assembly;
        try
        {
            assembly = context.Take(path, file.Bytes);
        }
        catch (BadImageFormatException refusedByTheRuntime)
        {
            return Refused(
                path,
                ContentErrorKind.FileIsNotAnAssembly,
                "this file is not a .NET assembly the runtime can load: "
                    + refusedByTheRuntime.Message);
        }

        return WhatItWasBuiltUnder(path, assembly, file.Bytes, runs);
    }

    // What the loaded assembly's own metadata says about how it was built, read before a line of it runs.
    private PackAssemblyResult WhatItWasBuiltUnder(
        string path,
        Assembly assembly,
        ReadOnlyMemory<byte> bytes,
        PackAssemblyRuns runs)
    {
        // The tier comes from the stamp the build wrote and from nowhere else: a manifest saying "simulation"
        // is a claim, a stamp is what the assembly was compiled under (design section 5). An assembly with no
        // stamp is not a simulation assembly at all, so it is refused before its modules matter.
        if (runs is PackAssemblyRuns.Presentation)
        {
            return _set.CannotBeBuiltOn(_pack.Pack, path, assembly) is { } beyondItsPacks
                ? new PackAssemblyResult(path, null, default, null, beyondItsPacks)
                : new PackAssemblyResult(path, assembly, bytes, null, null);
        }

        if (assembly.GetCustomAttribute<SimAssemblyAttribute>() is not { } stamp)
        {
            return Refused(
                path,
                ContentErrorKind.AssemblyNotStampedWithTier,
                "this assembly carries no tier stamp, so nothing says which determinism rules it was built "
                    + "under; build it from a project that sets a simulation tier");
        }

        // A pack may be built on a pack it declared, on the libraries it carries itself, and on nothing else
        // of the run. Those libraries are read there and then, because a host closes its packs as soon as its
        // modules are made and a closed pack has no files left to read.
        return _set.CannotBeBuiltOn(_pack.Pack, path, assembly) is { } fault
            ? new PackAssemblyResult(path, null, default, null, fault)
            : new PackAssemblyResult(path, assembly, bytes, stamp.Tier, null);
    }

    /// <summary>
    /// Reads what <paramref name="loaded"/> declares it brings, and gives back a way to make each module.
    /// This is where the types a mod named are resolved: everything before it is file bytes and an assembly's
    /// own metadata, so a host can list what it loaded and ask its player before a line of mod code runs.
    /// </summary>
    /// <param name="loaded">An assembly this loader loaded, which must be one that loaded without a fault.</param>
    /// <exception cref="ArgumentException"><paramref name="loaded"/> carries no assembly.</exception>
    public PackModuleDeclaration Declared(PackAssemblyResult loaded)
    {
        if (loaded.Assembly is not { } assembly)
        {
            throw new ArgumentException(
                "an assembly that was refused declares nothing; read its Error instead",
                nameof(loaded));
        }

        var declared = assembly.GetCustomAttribute<DeclaredModulesAttribute>()?.Modules ?? [];
        if (declared.Count == 0)
        {
            return Declares(
                loaded.Path,
                ContentErrorKind.AssemblyDeclaresNoModule,
                "this assembly declares no module, so loading it would add nothing to a run; declare the "
                    + "modules it brings with [assembly: DeclaredModules(typeof(YourModule))]");
        }

        if (WhatCannotBeAModule(declared) is { } unusable)
        {
            return Declares(loaded.Path, ContentErrorKind.DeclaredModuleUnusable, unusable);
        }

        var modules = new DeclaredModule[declared.Count];
        for (var i = 0; i < declared.Count; i++)
        {
            modules[i] = new DeclaredModule(declared[i].FullName ?? declared[i].Name, MakerOf(declared[i]));
        }

        return new PackModuleDeclaration(modules, null);
    }

    /// <summary>
    /// Reads what <paramref name="loaded"/> declares its screens are, and gives back a way to make each.
    /// The presentation half of <see cref="Declared"/>: only a host that draws ever calls it, because a
    /// headless run loads no presentation assembly at all.
    /// </summary>
    /// <param name="loaded">An assembly this loader loaded, which must be one that loaded without a fault.</param>
    /// <exception cref="ArgumentException"><paramref name="loaded"/> was refused and declares nothing.</exception>
    public PackScreensDeclaration DeclaredScreens(PackAssemblyResult loaded)
    {
        if (loaded.Assembly is not { } assembly)
        {
            throw new ArgumentException(
                "an assembly that was refused declares nothing; read its Error instead",
                nameof(loaded));
        }

        var declared = assembly.GetCustomAttribute<DeclaredScreensAttribute>()?.Screens ?? [];
        if (declared.Count == 0)
        {
            return DeclaresScreens(
                loaded.Path,
                ContentErrorKind.AssemblyDeclaresNoScreens,
                "this assembly declares no screens, so loading it would draw nothing; declare the screens it "
                    + "brings with [assembly: DeclaredScreens(typeof(YourScreens))]");
        }

        if (WhatCannotBeScreens(declared) is { } unusable)
        {
            return DeclaresScreens(loaded.Path, ContentErrorKind.DeclaredScreensUnusable, unusable);
        }

        var screens = new DeclaredScreens[declared.Count];
        for (var i = 0; i < declared.Count; i++)
        {
            screens[i] = new DeclaredScreens(declared[i].FullName ?? declared[i].Name, ScreenMakerOf(declared[i]));
        }

        return new PackScreensDeclaration(screens, null);
    }

    // Every fault in one message rather than one load per fault: a modder who declared two wrong types sees
    // both at once. The declared types are the only ones ever looked at; nothing enumerates the assembly.
    private static string? WhatCannotBeAModule(IReadOnlyList<Type> declared)
    {
        List<string>? faults = null;
        for (var i = 0; i < declared.Count; i++)
        {
            // A declaration is metadata a mod wrote, so an entry can be a hole: [DeclaredModules(null)] and a
            // type the loaded assembly cannot resolve both arrive here as null, and an ordinal is all there is
            // to name the one at fault by.
            var fault = declared[i] is { } type
                ? FaultOf(type)
                : "the type at position " + (i + 1).ToString(CultureInfo.InvariantCulture)
                    + " of the declaration is missing";
            if (fault is not null)
            {
                (faults ??= []).Add(fault);
            }
        }

        return faults is null ? null : string.Join("; ", faults);
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2070:UnrecognizedReflectionPattern",
        Justification = "The type is declared by an assembly loaded at run time from a pack, so no trimmer "
            + "ever saw it and nothing could have been trimmed from it. See work/m6-mod-loader/progress.md, "
            + "T1, for why this project carries the suppressions for the whole loader.")]
    private static string? FaultOf(Type type)
    {
        if (!typeof(IModule).IsAssignableFrom(type) || type.IsAbstract)
        {
            return $"{type.FullName} is not a module";
        }

        return type.GetConstructor(Type.EmptyTypes) is null
            ? $"{type.FullName} cannot be made without arguments"
            : null;
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2067:UnrecognizedReflectionPattern",
        Justification = "Same: the declared type comes from a pack's assembly, outside any trimmer's view, "
            + "and the only trimmed build the engine ships refuses mod code outright (the check above).")]
    private static Func<IModule> MakerOf(Type type) =>
        () => (IModule)Activator.CreateInstance(type)!;

    // The same reading as WhatCannotBeAModule, against the interface a mod's presentation side implements.
    private static string? WhatCannotBeScreens(IReadOnlyList<Type> declared)
    {
        List<string>? faults = null;
        for (var i = 0; i < declared.Count; i++)
        {
            var fault = declared[i] is { } type
                ? ScreensFaultOf(type)
                : "the type at position " + (i + 1).ToString(CultureInfo.InvariantCulture)
                    + " of the declaration is missing";
            if (fault is not null)
            {
                (faults ??= []).Add(fault);
            }
        }

        return faults is null ? null : string.Join("; ", faults);
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2070:UnrecognizedReflectionPattern",
        Justification = "Same as FaultOf above: the type is declared by an assembly loaded at run time from a "
            + "pack, so no trimmer ever saw it.")]
    private static string? ScreensFaultOf(Type type)
    {
        if (!typeof(IPackScreens).IsAssignableFrom(type) || type.IsAbstract)
        {
            return $"{type.FullName} is not screens of a pack";
        }

        return type.GetConstructor(Type.EmptyTypes) is null
            ? $"{type.FullName} cannot be made without arguments"
            : null;
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2067:UnrecognizedReflectionPattern",
        Justification = "Same as MakerOf above: the declared type comes from a pack's assembly, outside any "
            + "trimmer's view.")]
    private static Func<IPackScreens> ScreenMakerOf(Type type) =>
        () => (IPackScreens)Activator.CreateInstance(type)!;

    private PackAssemblyResult Refused(string path, ContentErrorKind kind, string message) =>
        new(path, null, default, null, Fault(path, kind, message));

    private PackModuleDeclaration Declares(string path, ContentErrorKind kind, string message) =>
        new([], Fault(path, kind, message));

    private PackScreensDeclaration DeclaresScreens(string path, ContentErrorKind kind, string message) =>
        new([], Fault(path, kind, message));

    private ContentError Fault(string path, ContentErrorKind kind, string message)
    {
        var where = new ContentLocation(_pack.Pack, path, 0, 0);
        return new ContentError(kind, ContentStage.Reading, where, message) { Ids = [_pack.Pack] };
    }
}
