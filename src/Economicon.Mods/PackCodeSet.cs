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
    /// Every file of <paramref name="pack"/> whose bytes became an assembly, hashed, sorted by path. Asked
    /// once the whole set is loaded, never pack by pack: a later pack of the run may be built on an earlier
    /// pack's private library, which is read into the earlier pack's context when the later one loads.
    /// </summary>
    internal ImmutableArray<HashedAssembly> HashedIn(string pack) =>
        At(pack)?.Context?.Hashed() ?? [];

    /// <summary>
    /// The assembly <paramref name="name"/> asks for, served out of the pack that carries the file: the
    /// asking pack's own copy first, because a private library belongs to the pack that ships it, and
    /// otherwise the first pack of the run that carries a file of that name. Null when no pack carries one,
    /// which leaves the load to fail the way a missing reference always does.
    /// </summary>
    internal Assembly? Lend(PackAssemblies asking, AssemblyName name) =>
        WhatWouldServe(asking, name) is { } whose ? whose.Context.Take(whose.Path) : null;

    /// <summary>
    /// Reads everything the assembly at <paramref name="path"/> is built on out of the packs that carry it,
    /// and gives back the first fault that stops <paramref name="pack"/> loading: a pack it is built on
    /// without having declared it, or a file it carries that the runtime will not load. Null when it is
    /// built on nothing but the host, the packs it declared and its own libraries, and by then all of those
    /// are loaded. This is the moment a pack's own libraries are read, because it is the last moment they can
    /// be: a host closes its packs as soon as its modules are made, and a closed pack's files are gone.
    /// </summary>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "Only an assembly this set loaded itself is asked, and those are never trimmed: they "
            + "come from a pack's bytes at run time, not from the build. The one trimmed build the engine "
            + "ships is the native one, which refuses a pack carrying code before any of this is reached. See "
            + "work/m6-mod-loader/progress.md, T1.")]
    internal ContentError? CannotBeBuiltOn(string pack, string path, Assembly assembly)
    {
        if (At(pack) is not { } asking || asking.Context is not { } context)
        {
            return null;
        }

        // A private library may be built on a library of its own, so the walk goes to the end of what the
        // pack carries. In reference order, each assembly once, so a run reports the same fault on every
        // machine.
        var walked = new HashSet<Assembly> { assembly };
        var ahead = new Queue<Assembly>();
        ahead.Enqueue(assembly);
        while (ahead.Count > 0)
        {
            foreach (var reference in ahead.Dequeue().GetReferencedAssemblies())
            {
                var (fault, own) = BuiltOn(asking, context, path, reference);
                if (fault is { } stops)
                {
                    return stops;
                }

                if (own is not null && walked.Add(own))
                {
                    // The pack's own library, read and loaded; what it is built on is read the same way.
                    ahead.Enqueue(own);
                }
            }
        }

        return null;
    }

    // Where one reference of a pack's assembly comes from, resolved and read while the pack is open: nothing
    // when no pack of the run serves it, the fault that stops the load, or the pack's own library, whose own
    // references are walked next.
    private (ContentError? Fault, Assembly? Own) BuiltOn(
        PackInASet asking,
        PackAssemblies context,
        string path,
        AssemblyName reference)
    {
        if (WhatWouldServe(context, reference) is not { } whose)
        {
            // The host's own assembly, or one nobody of the run carries: a reference no pack could serve is
            // not this pack's fault, and a missing one fails where it is used.
            return (null, null);
        }

        if (!ReferenceEquals(whose.Context, context) && whose.Context.Take(whose.Path) is null)
        {
            // The lending pack's file cannot be read. Its own load says so; saying it twice, about the wrong
            // pack, would only bury it.
            return (null, null);
        }

        var (resolved, refused) = Resolve(context, reference, whose);
        if (resolved is null || AssemblyLoadContext.GetLoadContext(resolved) is not PackAssemblies from)
        {
            return (refused, null);
        }

        if (ReferenceEquals(from, context))
        {
            return (null, resolved);
        }

        return Declares(asking, from.Pack)
            ? (null, null)
            : (Borrows(asking.Pack, path, from.Pack, whose.Path), null);
    }

    // Asking the context settles who would really serve the reference, and reads the bytes now, while the
    // pack is still open: the host still wins over a pack that happens to carry a file of that name, and only
    // a pack's own context is a borrow. A pack carries whatever the modder put in it, so the file behind the
    // reference may be anything; the runtime refusing it is the only thing that can say so, and that refusal
    // belongs in the fault list beside every other content fault rather than escaping the load.
    private static (Assembly? Loaded, ContentError? Refused) Resolve(
        PackAssemblies context,
        AssemblyName reference,
        (PackAssemblies Context, string Path) whose)
    {
        try
        {
            return (context.LoadFromAssemblyName(reference), null);
        }
        catch (BadImageFormatException refusedByTheRuntime)
        {
            return (null, Fault(
                whose.Context.Pack,
                whose.Path,
                ContentErrorKind.FileIsNotAnAssembly,
                "this pack's code is built on this file, which is not a .NET assembly the runtime can load: "
                    + (refusedByTheRuntime.InnerException ?? refusedByTheRuntime).Message));
        }
        catch (FileNotFoundException)
        {
            // Nothing served the reference after all. A file a pack of the run carries reaches here only when
            // that pack could not read it, and the pack says why (too large, unreadable, closed) far better
            // than this place could. Null means it reads after all, so the reference stays unresolved and
            // fails where the code uses it, as a reference to a file nobody carries does.
            return (null, whose.Context.WhyItCannotBeRead(whose.Path));
        }
    }

    // Both packs and the file, because fixing it means editing one pack's manifest to name the other: the
    // pack at fault is where the fault is reported, the pack it leans on is the second place.
    private static ContentError Borrows(string pack, string path, string lender, string file)
    {
        var fault = Fault(
            pack,
            path,
            ContentErrorKind.CodeFromAnUndeclaredPack,
            $"this assembly is built on {lender}'s {file}, which {pack} may only use by naming {lender} "
                + "among its dependencies");
        return fault with
        {
            Also = new ContentLocation(lender, file, 0, 0),
            Ids = [pack, lender],
        };
    }

    private static ContentError Fault(string pack, string path, ContentErrorKind kind, string message) =>
        new(kind, ContentStage.Reading, new ContentLocation(pack, path, 0, 0), message) { Ids = [pack] };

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

    /// <summary>
    /// The file that would serve <paramref name="reference"/> and the context it loads into: the asking
    /// pack's own copy first, because a private library belongs to the pack that ships it, and otherwise the
    /// first pack of the run that carries a file of that name. Null when no pack of the run carries one,
    /// which leaves the reference to the host and, failing that, to fail where it is used.
    /// </summary>
    private (PackAssemblies Context, string Path)? WhatWouldServe(PackAssemblies asking, AssemblyName reference)
    {
        if (reference.Name is not { } named)
        {
            return null;
        }

        var file = named + ".dll";
        return asking.FileNamed(file) is { } own ? (asking, own) : LenderOf(file, asking);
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
