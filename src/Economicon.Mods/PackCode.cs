// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Economicon.Content;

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
            return new PackAssemblyResult(null, default, unread);
        }

        return new PackAssemblyResult(LoadFrom(_assemblies, file.Bytes), file.Bytes, null);
    }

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

    private PackAssemblyResult Refused(string path, ContentErrorKind kind, string message)
    {
        var where = new ContentLocation(_pack.Pack, path, 0, 0);
        var fault = new ContentError(kind, ContentStage.Reading, where, message) { Ids = [_pack.Pack] };
        return new PackAssemblyResult(null, default, fault);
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
