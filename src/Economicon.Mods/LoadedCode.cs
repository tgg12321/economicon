// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// The code a run's packs carry, loaded and listed before a module is made from any of it. A host asks for
/// this first, shows its player which packs brought code and which assemblies were taken, and only then asks
/// for the modules (<see cref="PackModules.Of(LoadedCode)"/>) - so a game can put the list in front of a
/// player, and leave a pack out, before a line of mod code runs.
/// </summary>
public sealed class LoadedCode
{
    // Why a presentation assembly is listed but never read: a headless host draws nothing, so its code would
    // add nothing to a run, and the file stays closed rather than being loaded and ignored (goal m6-mod-loader,
    // "headless hosts skip presentation code").
    private const string DrawsRatherThanSimulates =
        "this assembly runs in the presentation, and a run loads only the code the simulation runs";

    private readonly ImmutableArray<LoadedAssembly> _loaded;

    private LoadedCode(
        ImmutableArray<CodePack> packs,
        ImmutableArray<LoadedAssembly> loaded,
        ImmutableArray<ContentError> errors)
    {
        Packs = packs;
        _loaded = loaded;
        Errors = errors;
    }

    /// <summary>
    /// Every pack of the set that carries code, in the resolved load order, each with what became of the
    /// assemblies it names. A pack that carries no code is not here, and neither is one that was left out.
    /// Empty when <see cref="Errors"/> is not: a set with a fault is not half loaded.
    /// </summary>
    public ImmutableArray<CodePack> Packs { get; }

    /// <summary>Every fault from loading the assemblies, in the order the packs were loaded in.</summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether every assembly the load was to take could be loaded.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Every hashed assembly of every pack of this load, as a content fingerprint carries them: the code
    /// part of a run made with these packs (<see cref="ContentFingerprint.Of(ContentLoad, PackSet, DefTypeRegistry, IReadOnlyList{FingerprintedModule}, IReadOnlyList{FingerprintedCode})"/>).
    /// Empty where no pack carried code and where the load has faults, which is a run that cannot start.
    /// </summary>
    public ImmutableArray<FingerprintedCode> Fingerprinted
    {
        get
        {
            var listed = ImmutableArray.CreateBuilder<FingerprintedCode>();
            foreach (var pack in Packs)
            {
                foreach (var assembly in pack.Hashed)
                {
                    // A presentation assembly is left out, even where this host loaded one: it takes no part
                    // in a simulation, and hashing it would leave a game window and a headless run of the
                    // same packs with two fingerprints, so a save made in the window would refuse to load in
                    // econ and two players could not share a session because one of them drew it.
                    if (DrawsIn(pack, assembly.Path))
                    {
                        continue;
                    }

                    listed.Add(new FingerprintedCode(pack.Id, assembly.Path, assembly.Hash));
                }
            }

            return listed.DrainToImmutable();
        }
    }

    /// <summary>
    /// Loads the simulation assemblies of every pack in <paramref name="packs"/> that carries code and was not
    /// left out, and lists what it found. No module is made and no declared type is resolved here.
    /// </summary>
    /// <param name="packs">
    /// The packs of the run, read and ordered. A set that is not <see cref="PackSet.Ok"/> holds no pack open
    /// and so carries no code.
    /// </param>
    /// <param name="without">
    /// The IDs of packs to leave out, usually because a player turned them off. A pack named here is listed
    /// nowhere and none of its files is opened; naming a pack the set does not hold changes nothing.
    /// </param>
    /// <param name="draws">
    /// Whether this host draws. A host that does loads the presentation assemblies too, because the screens a
    /// pack brings are its own code; a headless run leaves every one of them closed.
    /// </param>
    public static LoadedCode Of(PackSet packs, ImmutableArray<string> without = default, bool draws = false)
    {
        ArgumentNullException.ThrowIfNull(packs);

        // One set of contexts for the whole run, built before any file is read: a pack may be built on a pack
        // it declared a dependency on, which only holds if every pack's code is in reach of every other's.
        var set = PackCodeSet.Of(packs, without);
        var listed = ImmutableArray.CreateBuilder<CodePack>();
        var loaded = ImmutableArray.CreateBuilder<LoadedAssembly>();
        for (var i = 0; i < packs.Opened.Length; i++)
        {
            var manifest = packs.Packs[i].Manifest;
            if (!set.Carries(manifest.Id))
            {
                continue;
            }

            if (Loaded(packs.Opened[i], manifest, set, loaded, draws) is { } assemblies)
            {
                listed.Add(new CodePack(manifest.Id, manifest.Version, assemblies, []));
                continue;
            }

            return new LoadedCode([], [], [loaded[^1].Assembly.Error!]);
        }

        return new LoadedCode(Hashed(listed.DrainToImmutable(), set), loaded.DrainToImmutable(), []);
    }

    // Whether the pack's manifest named the file at that path as one that runs in the presentation. A
    // private library a pack carries is in no manifest and is hashed whichever half reads it: it is part of
    // the simulation code wherever the simulation's own assembly is built on it.
    private static bool DrawsIn(CodePack pack, string path)
    {
        foreach (var assembly in pack.Assemblies)
        {
            if (string.Equals(assembly.Path, path, StringComparison.Ordinal))
            {
                return assembly.Runs is PackAssemblyRuns.Presentation;
            }
        }

        return false;
    }

    /// <summary>
    /// The modules of every assembly this load took, read from what each one declares. Only
    /// <see cref="PackModules"/> calls this, and that call is the first time a pack's own types are resolved.
    /// </summary>
    internal ImmutableArray<LoadedAssembly> Assemblies => _loaded;

    // The code part of every pack, filled in once every pack of the set has loaded: a pack that is built on
    // another pack's private library has that library read into the lending pack's context when it loads, so
    // asking a pack for its files while the packs after it are still loading would miss one.
    private static ImmutableArray<CodePack> Hashed(ImmutableArray<CodePack> packs, PackCodeSet set)
    {
        var hashed = ImmutableArray.CreateBuilder<CodePack>(packs.Length);
        foreach (var pack in packs)
        {
            hashed.Add(pack with { Hashed = set.HashedIn(pack.Id) });
        }

        return hashed.MoveToImmutable();
    }

    // Null when an assembly could not be loaded, which the caller reads off the last entry: an assembly that is
    // refused says nothing about the next one, so loading stops at the first fault rather than piling up
    // follow-on faults about a pack whose first assembly was already wrong.
    private static ImmutableArray<CodeAssembly>? Loaded(
        ContentPack pack,
        PackManifest manifest,
        PackCodeSet set,
        ImmutableArray<LoadedAssembly>.Builder loaded,
        bool draws)
    {
        PackCode? code = null;
        var listed = ImmutableArray.CreateBuilder<CodeAssembly>(manifest.Assemblies.Length);
        foreach (var assembly in manifest.Assemblies)
        {
            if (assembly.Runs is PackAssemblyRuns.Presentation && !draws)
            {
                listed.Add(new CodeAssembly(assembly.Path, assembly.Runs, null, DrawsRatherThanSimulates));
                continue;
            }

            code ??= new PackCode(pack, set);
            var result = code.Load(assembly.Path, assembly.Runs);
            loaded.Add(new LoadedAssembly(pack.Pack, assembly.Runs, code, result));
            if (!result.Ok)
            {
                return null;
            }

            listed.Add(new CodeAssembly(assembly.Path, assembly.Runs, result.Tier, null));
        }

        return listed.DrainToImmutable();
    }

    /// <summary>One assembly a load took, with the loader that took it, so its declaration can be read next.</summary>
    internal readonly record struct LoadedAssembly(
        string Pack, PackAssemblyRuns Runs, PackCode Code, PackAssemblyResult Assembly);
}
