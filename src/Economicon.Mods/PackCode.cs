// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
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

    // Null on a host that cannot load code at all: a native build, where the refusal below is the answer to
    // every load and no context is worth making.
    private readonly PackAssemblies? _assemblies;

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
        _assemblies = dynamicCodeSupported ? new PackAssemblies(pack.Pack) : null;
    }

    /// <summary>
    /// Loads the assembly at <paramref name="path"/> inside the pack, from the bytes the pack reads.
    /// </summary>
    public PackAssemblyResult Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_assemblies is null)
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

        var assembly = LoadFrom(_assemblies, file.Bytes);

        // The tier comes from the stamp the build wrote and from nowhere else: a manifest saying "simulation"
        // is a claim, a stamp is what the assembly was compiled under (design section 5). An assembly with no
        // stamp is not a simulation assembly at all, so it is refused before its modules matter.
        return assembly.GetCustomAttribute<SimAssemblyAttribute>() is { } stamp
            ? new PackAssemblyResult(path, assembly, file.Bytes, stamp.Tier, null)
            : Refused(
                path,
                ContentErrorKind.AssemblyNotStampedWithTier,
                "this assembly carries no tier stamp, so nothing says which determinism rules it was built "
                    + "under; build it from a project that sets a simulation tier");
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

        var modules = new Func<IModule>[declared.Count];
        for (var i = 0; i < declared.Count; i++)
        {
            modules[i] = MakerOf(declared[i]);
        }

        return new PackModuleDeclaration(modules, null);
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

    // The bytes are the pack's own, read through ContentPack.Read: the pack's folder is never searched for a
    // file, so an assembly sitting beside the mod can never be loaded in place of the host's.
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "The only trimmed build the engine ships is the native one, and that build refuses a "
            + "pack carrying code before this is reached (RuntimeFeature.IsDynamicCodeSupported, above). A "
            + "trimmed build with a JIT would reach it; none exists. See work/m6-mod-loader/progress.md, T1.")]
    private static Assembly LoadFrom(PackAssemblies assemblies, ReadOnlyMemory<byte> bytes)
    {
        using var stream = new MemoryStream(bytes.ToArray(), writable: false);
        return assemblies.LoadFromStream(stream);
    }

    private PackAssemblyResult Refused(string path, ContentErrorKind kind, string message) =>
        new(path, null, default, null, Fault(path, kind, message));

    private PackModuleDeclaration Declares(string path, ContentErrorKind kind, string message) =>
        new([], Fault(path, kind, message));

    private ContentError Fault(string path, ContentErrorKind kind, string message)
    {
        var where = new ContentLocation(_pack.Pack, path, 0, 0);
        return new ContentError(kind, ContentStage.Reading, where, message) { Ids = [_pack.Pack] };
    }

    /// <summary>One pack's assemblies, kept apart from every other pack's.</summary>
    private sealed class PackAssemblies(string pack) : AssemblyLoadContext($"pack {pack}", isCollectible: false)
    {
        // Null sends the load on to the default context, where the host's own engine assemblies already are:
        // the types a mod names are the host's types, not copies. Anything the default context does not have
        // is the pack's own, and a later goal resolves it from the pack (goal m6-mod-loader, T6).
        protected override Assembly? Load(AssemblyName assemblyName) => null;
    }
}
