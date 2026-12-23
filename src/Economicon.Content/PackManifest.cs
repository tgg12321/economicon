// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The one file that makes a folder or an archive a pack: who the pack is, what version it is, which game
/// versions it works with, which packs must load before it, and whether it carries code (design section 7).
/// The base game's pack declares itself here exactly as a mod does. Read through the position-keeping
/// reader, so every field keeps the line it was written on and a fault can name it.
/// </summary>
public sealed partial class PackManifest
{
    /// <summary>The name of the file a pack declares itself in.</summary>
    public const string FileName = "pack.json";

    /// <summary>
    /// The one pack ID no content pack may claim. The engine names its own systems, metrics and benchmark
    /// scenarios <c>engine:...</c>, so a pack with this ID could declare a def whose whole ID is one of
    /// them, and a tool's output would show two different things under one name.
    /// </summary>
    public const string ReservedId = "engine";

    // The names of a manifest's fields, which the canonical writer writes under as well, so the one file
    // that reads them is the one file that says what they are called (CanonicalContent).
    internal const string IdField = "id";
    internal const string VersionField = "version";
    internal const string GameVersionsField = "gameVersions";
    internal const string DependenciesField = "dependencies";
    internal const string VersionsField = "versions";
    internal const string CarriesCodeField = "carriesCode";
    internal const string AssembliesField = "assemblies";
    internal const string PathField = "path";
    internal const string RunsField = "runs";

    private PackManifest(
        string id,
        PackVersion version,
        PackVersionRange gameVersions,
        ImmutableArray<PackDependency> dependencies,
        bool carriesCode,
        ImmutableArray<PackAssembly> assemblies,
        ContentLocation where,
        ContentLocation idWhere,
        ContentLocation gameVersionsWhere)
    {
        Id = id;
        Version = version;
        GameVersions = gameVersions;
        Dependencies = dependencies;
        CarriesCode = carriesCode;
        Assemblies = assemblies;
        Where = where;
        IdWhere = idWhere;
        GameVersionsWhere = gameVersionsWhere;
    }

    /// <summary>The pack's ID, which every name it brings is under.</summary>
    public string Id { get; }

    /// <summary>The pack's own version.</summary>
    public PackVersion Version { get; }

    /// <summary>The game versions the pack says it works with.</summary>
    public PackVersionRange GameVersions { get; }

    /// <summary>The packs that must load before this one, in the order the manifest names them.</summary>
    public ImmutableArray<PackDependency> Dependencies { get; }

    /// <summary>Whether the pack carries code. Its code is not loaded; a game shows this to the player.</summary>
    public bool CarriesCode { get; }

    /// <summary>
    /// The assemblies the pack carries, in the order the manifest names them, which is the order they load
    /// in. Empty when the pack carries no code.
    /// </summary>
    public ImmutableArray<PackAssembly> Assemblies { get; }

    /// <summary>The pack and manifest file this came from, at the line the manifest opens on.</summary>
    public ContentLocation Where { get; }

    /// <summary>Where the pack's ID was written, which a fault about two packs sharing one ID points at.</summary>
    public ContentLocation IdWhere { get; }

    /// <summary>
    /// Where the game versions were written, which a fault about a game this pack excludes points at.
    /// </summary>
    public ContentLocation GameVersionsWhere { get; }

    /// <summary>
    /// The same manifest with every place it holds named by the ID the pack declares rather than the folder
    /// or archive it was found in. A pack is known by its ID from the moment its manifest has been read, so
    /// every later fault names it that way; the one fault that cannot is two packs claiming one ID, which is
    /// found before this and says which folders they were in.
    /// </summary>
    internal PackManifest UnderTheIdItDeclares()
    {
        var dependencies = ImmutableArray.CreateBuilder<PackDependency>(Dependencies.Length);
        foreach (var dependency in Dependencies)
        {
            dependencies.Add(dependency with
            {
                Where = dependency.Where with { Pack = Id },

                // An entry that carries no range names no place, and a place with a pack but no file would
                // be a worse answer than none.
                VersionsWhere = dependency.Versions is null
                    ? dependency.VersionsWhere
                    : dependency.VersionsWhere with { Pack = Id },
            });
        }

        var assemblies = ImmutableArray.CreateBuilder<PackAssembly>(Assemblies.Length);
        foreach (var assembly in Assemblies)
        {
            assemblies.Add(assembly with { Where = assembly.Where with { Pack = Id } });
        }

        return new PackManifest(
            Id,
            Version,
            GameVersions,
            dependencies.MoveToImmutable(),
            CarriesCode,
            assemblies.MoveToImmutable(),
            Where with { Pack = Id },
            IdWhere with { Pack = Id },
            GameVersionsWhere with { Pack = Id });
    }

    /// <summary>Reads the manifest a pack declares itself in.</summary>
    public static PackManifestResult ReadFrom(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);

        var (bytes, fault) = pack.Read(FileName);
        if (fault is null)
        {
            var read = Read(pack.Pack, bytes);
            return read.Manifest is { } manifest && AssemblyNotInThePackFault(pack, manifest) is { } missing
                ? new PackManifestResult(null, missing)
                : read;
        }

        // A folder with no manifest is not a pack at all, which is a plainer thing to be told than that one
        // of its files is missing.
        return fault.Kind == ContentErrorKind.FileNotInPack
            ? new PackManifestResult(
                null,
                new ContentError(
                    ContentErrorKind.ManifestMissing,
                    ContentStage.Reading,
                    new ContentLocation(pack.Pack, FileName, 0, 0),
                    $"a pack must hold a '{FileName}' declaring what it is")
                {
                    Ids = [pack.Pack],
                })
            : new PackManifestResult(null, fault);
    }

    /// <summary>
    /// The fault the manifest has when it names an assembly the pack does not hold, pointing at the line that
    /// named it, or <see langword="null"/> when the pack holds every one. Only reading a manifest from its
    /// pack can tell: reading bytes alone has no pack to look in.
    /// </summary>
    private static ContentError? AssemblyNotInThePackFault(ContentPack pack, PackManifest manifest)
    {
        foreach (var assembly in manifest.Assemblies)
        {
            if (ImmutableArray.BinarySearch(pack.Files, assembly.Path, StringComparer.Ordinal) < 0)
            {
                return new ContentError(
                    ContentErrorKind.FileNotInPack,
                    ContentStage.Reading,
                    assembly.Where,
                    $"this pack names '{assembly.Path}' as an assembly it carries but holds no file there")
                {
                    Ids = [assembly.Path],
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Reads a manifest from the bytes of one, as the pack those bytes came from. Every kind of pack reads
    /// its manifest through here, so a folder and an archive holding the same bytes give the same manifest.
    /// </summary>
    public static PackManifestResult Read(string pack, ReadOnlyMemory<byte> source)
    {
        ArgumentNullException.ThrowIfNull(pack);

        var read = ContentReader.Read(pack, FileName, source);
        return read.Error is { } broken ? new PackManifestResult(null, broken) : Interpret(read.File!);
    }

    /// <summary>
    /// The fault a set of packs has when two of them call themselves the same thing, naming both manifests,
    /// or <see langword="null"/> when every ID is its own. The pair reported is the first in the order the
    /// packs were given, so the same set gives the same fault on every machine.
    /// </summary>
    public static ContentError? DuplicateIdFault(ImmutableArray<PackManifest> manifests)
    {
        if (manifests.IsDefaultOrEmpty)
        {
            return null;
        }

        var byId = new Dictionary<string, PackManifest>(manifests.Length, StringComparer.Ordinal);
        foreach (var manifest in manifests)
        {
            if (byId.TryGetValue(manifest.Id, out var first))
            {
                return new ContentError(
                    ContentErrorKind.DuplicatePackId,
                    ContentStage.Reading,
                    first.IdWhere,
                    $"two packs both call themselves '{manifest.Id}', so which pack a name belongs to would "
                    + "not be knowable")
                {
                    Also = manifest.IdWhere,
                    Ids = [manifest.Id],
                };
            }

            byId.Add(manifest.Id, manifest);
        }

        return null;
    }
}
