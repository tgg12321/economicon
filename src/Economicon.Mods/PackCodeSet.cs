// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Economicon.Content;

namespace Economicon.Mods;

/// <summary>
/// The code contexts of one run's packs, side by side, which is what lets a pack be built on another pack.
/// An assembly loads into the context of the pack that carries it and nowhere else, so a private library a
/// pack ships stays that pack's own - two packs may carry different builds of one library - while a pack that
/// declared a dependency is handed that pack's own assembly, and a type both of them name is one type.
/// </summary>
internal sealed class PackCodeSet
{
    // In load order, so which pack lends an assembly is the same on every machine.
    private readonly ImmutableArray<PackInASet> _packs;

    private PackCodeSet(
        IReadOnlyList<(ContentPack Pack, ImmutableArray<string> Dependencies)> packs,
        bool dynamicCodeSupported)
    {
        var inASet = ImmutableArray.CreateBuilder<PackInASet>(packs.Count);
        foreach (var (pack, dependencies) in packs)
        {
            // No context at all on a host that cannot load code: a native build refuses every pack that
            // carries code, so a context would never be asked for anything.
            var context = dynamicCodeSupported ? new PackAssemblies(pack, this) : null;
            inASet.Add(new PackInASet(pack.Pack, context, dependencies));
        }

        _packs = inASet.DrainToImmutable();
    }

    /// <summary>One pack on its own, for a host loading a single pack's code outside a run.</summary>
    internal static PackCodeSet Of(ContentPack pack, bool dynamicCodeSupported) =>
        new([(pack, [])], dynamicCodeSupported);

    /// <summary>
    /// The packs of a run that carry code and were not left out, each with the packs its manifest declares a
    /// dependency on.
    /// </summary>
    internal static PackCodeSet Of(PackSet packs, ImmutableArray<string> without)
    {
        var carrying = new List<(ContentPack Pack, ImmutableArray<string> Dependencies)>();
        for (var i = 0; i < packs.Opened.Length; i++)
        {
            var manifest = packs.Packs[i].Manifest;
            if (manifest.CarriesCode && !LeftOut(without, manifest.Id))
            {
                carrying.Add((packs.Opened[i], [.. manifest.Dependencies.Select(on => on.Id)]));
            }
        }

        return new PackCodeSet(carrying, RuntimeFeature.IsDynamicCodeSupported);
    }

    /// <summary>Whether this pack is one whose code the run loads: it carries code and was not left out.</summary>
    internal bool Carries(string pack) => At(pack) is not null;

    /// <summary>
    /// The context a pack's assemblies load into, or null on a host that loads no mod code at all.
    /// </summary>
    internal PackAssemblies? ContextOf(string pack) => At(pack)?.Context;

    /// <summary>
    /// The assembly <paramref name="name"/> asks for, served out of the pack that carries the file: the
    /// asking pack's own copy first, because a private library belongs to the pack that ships it, and
    /// otherwise the first pack of the run that carries a file of that name. Null when no pack carries one,
    /// which leaves the load to fail the way a missing reference always does.
    /// </summary>
    internal Assembly? Lend(PackAssemblies asking, AssemblyName name)
    {
        if (name.Name is not { } named)
        {
            return null;
        }

        var file = named + ".dll";
        if (asking.FileNamed(file) is { } own)
        {
            return asking.Take(own);
        }

        return LenderOf(file, asking) is { } lender ? lender.Context.Take(lender.Path) : null;
    }

    /// <summary>
    /// The pack whose assembly <paramref name="assembly"/> is built on without <paramref name="pack"/> having
    /// declared a dependency on it, and the file it would be taken from, or null when every pack it is built
    /// on was declared. Read before any of the pack's code runs, so a run is refused rather than started and
    /// then broken by the pack a player turned off.
    /// </summary>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "Only an assembly this set loaded itself is asked, and those are never trimmed: they "
            + "come from a pack's bytes at run time, not from the build. The one trimmed build the engine "
            + "ships is the native one, which refuses a pack carrying code before any of this is reached. See "
            + "work/m6-mod-loader/progress.md, T1.")]
    internal (string Pack, string Path)? Undeclared(string pack, Assembly assembly)
    {
        if (At(pack) is not { } asking || asking.Context is not { } context)
        {
            return null;
        }

        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            if (reference.Name is not { } named)
            {
                continue;
            }

            var file = named + ".dll";
            if (context.FileNamed(file) is not null || LenderOf(file, context) is not { } lender)
            {
                // The pack's own library, the host's own assembly, or one nobody has: a reference no pack of
                // the run could lend is not this fault, and a missing one fails where it is used.
                continue;
            }

            if (lender.Context.Take(lender.Path) is null)
            {
                // The lending pack's file cannot be read. Its own load says so; saying it twice, about the
                // wrong pack, would only bury it.
                continue;
            }

            // Asking the context settles who would really serve the reference: the host still wins over a
            // pack that happens to carry a file of that name, and only a pack's own context is a borrow.
            var resolved = context.LoadFromAssemblyName(reference);
            if (AssemblyLoadContext.GetLoadContext(resolved) is PackAssemblies from
                && !ReferenceEquals(from, context)
                && !Declares(asking, from.Pack))
            {
                return (from.Pack, lender.Path);
            }
        }

        return null;
    }

    private static bool LeftOut(ImmutableArray<string> without, string id)
    {
        if (without.IsDefaultOrEmpty)
        {
            return false;
        }

        foreach (var left in without)
        {
            if (string.Equals(left, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Declares(PackInASet asking, string pack)
    {
        foreach (var on in asking.Dependencies)
        {
            if (string.Equals(on, pack, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private PackInASet? At(string pack)
    {
        foreach (var inASet in _packs)
        {
            if (string.Equals(inASet.Pack, pack, StringComparison.Ordinal))
            {
                return inASet;
            }
        }

        return null;
    }

    private (PackAssemblies Context, string Path)? LenderOf(string file, PackAssemblies asking)
    {
        foreach (var inASet in _packs)
        {
            if (inASet.Context is { } context
                && !ReferenceEquals(context, asking)
                && context.FileNamed(file) is { } path)
            {
                return (context, path);
            }
        }

        return null;
    }

    /// <summary>One pack of the set: its ID, the context its code loads into, and the packs it declared.</summary>
    private readonly record struct PackInASet(
        string Pack,
        PackAssemblies? Context,
        ImmutableArray<string> Dependencies);
}
