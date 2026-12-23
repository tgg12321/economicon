// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;
using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// One pack's assemblies, kept apart from every other pack's. Every byte comes through
/// <see cref="ContentPack.Read"/>, so the folder a pack sits in is never searched for a file and an assembly
/// lying beside a mod can never be loaded in place of the host's.
/// </summary>
internal sealed class PackAssemblies : AssemblyLoadContext
{
    // By path inside the pack, because this context caches an assembly only under the name it was built with,
    // and loading one file's bytes twice makes two of every type in it - the fault this whole goal is about.
    // The pack a file comes from is the pack that holds it here, so a pack that lends an assembly to another
    // lends the same one it loads for itself.
    private readonly Dictionary<string, Assembly> _taken = new(StringComparer.Ordinal);

    // The hash of the bytes each of those files was loaded from, taken once, where the bytes are: a file is
    // read for the fingerprint exactly when it is read to be run, so the two can never disagree, and a pack
    // closed after its modules were made leaves nothing to re-read.
    private readonly Dictionary<string, ulong> _hashed = new(StringComparer.Ordinal);

    // A pack's systems run on the job scheduler's worker threads, and a system may be the first thing to
    // touch one of the pack's private libraries, so two threads can ask for two of a pack's files in the same
    // instant. Loading code is not a per-tick path - it happens once per file, the first time it is asked for
    // - so holding one lock over the read and the load costs nothing a run can feel.
    private readonly Lock _oneTakerAtATime = new();

    private readonly ContentPack _pack;

    internal PackAssemblies(ContentPack pack, PackCodeSet set)
        : base($"pack {pack.Pack}", isCollectible: false)
    {
        _pack = pack;

        // Resolving fires only after the default context has been asked and had nothing (see Load below), so
        // the host's own engine assemblies always win and a pack can never shadow them with a copy it ships.
        Resolving += (_, name) => set.Lend(this, name);
    }

    /// <summary>The ID of the pack whose code this context holds.</summary>
    internal string Pack => _pack.Pack;

    /// <summary>
    /// The path inside this pack of the file called <paramref name="file"/>, wherever the pack keeps it, or
    /// null when the pack carries no such file. Case is ignored: a pack may not hold two paths that differ
    /// only in case, and an assembly's simple name does not say how the file was capitalised.
    /// </summary>
    internal string? FileNamed(string file)
    {
        foreach (var path in _pack.Files)
        {
            if (Path.GetFileName(path.AsSpan()).Equals(file, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>
    /// The assembly at <paramref name="path"/> inside the pack, loaded once however often it is asked for.
    /// Null when the file cannot be read, which the pack's own load reports when it reaches that file.
    /// </summary>
    internal Assembly? Take(string path)
    {
        lock (_oneTakerAtATime)
        {
            if (_taken.TryGetValue(path, out var already))
            {
                return already;
            }

            var file = _pack.Read(path);
            return file.Error is null ? Take(path, file.Bytes) : null;
        }
    }

    /// <summary>
    /// Why the pack refuses the file at <paramref name="path"/>, or null when it reads. Asked when a load
    /// that went through <see cref="Take(string)"/> came back empty, so the fault the run reports is the
    /// pack's own words about its own file.
    /// </summary>
    internal ContentError? WhyItCannotBeRead(string path) => _pack.Read(path).Error;

    /// <summary>The same, from bytes the caller has already read.</summary>
    internal Assembly Take(string path, ReadOnlyMemory<byte> bytes)
    {
        lock (_oneTakerAtATime)
        {
            if (!_taken.TryGetValue(path, out var already))
            {
                already = LoadFrom(bytes);
                _taken.Add(path, already);
                _hashed.Add(path, StateHash.Of(bytes.Span));
            }

            return already;
        }
    }

    /// <summary>
    /// Every file of this pack whose bytes became an assembly, with the hash of those bytes, sorted by path.
    /// Sorted rather than in the order the files were asked for, because a pack's own library may be asked
    /// for by a system on a worker thread, and two machines must list the same files the same way.
    /// </summary>
    internal ImmutableArray<HashedAssembly> Hashed()
    {
        lock (_oneTakerAtATime)
        {
            var hashed = new HashedAssembly[_hashed.Count];
            var paths = new string[_hashed.Count];
            var at = 0;
            foreach (var (path, hash) in _hashed)
            {
                paths[at] = path;
                hashed[at++] = new HashedAssembly(path, hash);
            }

            Array.Sort(paths, hashed, StringComparer.Ordinal);
            return [.. hashed];
        }
    }

    // Null sends the load on to the default context, where the host's own engine assemblies already are: the
    // types a mod names are the host's types, not copies. Anything the default context does not have is some
    // pack's own, which the Resolving handler above serves out of the pack that carries it.
    protected override Assembly? Load(AssemblyName assemblyName) => null;

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "The only trimmed build the engine ships is the native one, and that build refuses a "
            + "pack carrying code before this is reached (RuntimeFeature.IsDynamicCodeSupported, in "
            + "PackCodeSet). A trimmed build with a JIT would reach it; none exists. See "
            + "work/m6-mod-loader/progress.md, T1.")]
    private Assembly LoadFrom(ReadOnlyMemory<byte> bytes)
    {
        using var stream = new MemoryStream(bytes.ToArray(), writable: false);
        return LoadFromStream(stream);
    }
}
