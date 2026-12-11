// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The one file that makes a folder or an archive a pack: who the pack is, what version it is, which game
/// versions it works with, which packs must load before it, and whether it carries code (design section 7).
/// The base game's pack declares itself here exactly as a mod does. Read through the position-keeping
/// reader, so every field keeps the line it was written on and a fault can name it.
/// </summary>
public sealed class PackManifest
{
    /// <summary>The name of the file a pack declares itself in.</summary>
    public const string FileName = "pack.json";

    /// <summary>
    /// The one pack ID no content pack may claim. The engine names its own systems, metrics and benchmark
    /// scenarios <c>engine:...</c>, so a pack with this ID could declare a def whose whole ID is one of
    /// them, and a tool's output would show two different things under one name.
    /// </summary>
    public const string ReservedId = "engine";

    private const string IdField = "id";
    private const string VersionField = "version";
    private const string GameVersionsField = "gameVersions";
    private const string DependenciesField = "dependencies";
    private const string CarriesCodeField = "carriesCode";

    private PackManifest(
        string id,
        PackVersion version,
        PackVersionRange gameVersions,
        ImmutableArray<PackDependency> dependencies,
        bool carriesCode,
        ContentLocation where,
        ContentLocation idWhere,
        ContentLocation gameVersionsWhere)
    {
        Id = id;
        Version = version;
        GameVersions = gameVersions;
        Dependencies = dependencies;
        CarriesCode = carriesCode;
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
            dependencies.Add(dependency with { Where = dependency.Where with { Pack = Id } });
        }

        return new PackManifest(
            Id,
            Version,
            GameVersions,
            dependencies.MoveToImmutable(),
            CarriesCode,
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
            return Read(pack.Pack, bytes);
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

    private static PackManifestResult Interpret(ContentFile file)
    {
        var root = file.Root;
        if (root.Kind != ContentValueKind.Record)
        {
            return Fault(root, ContentErrorKind.WrongFieldType, $"a pack's '{FileName}' must be an object", []);
        }

        var fields = default(Fields);
        for (var i = 0; i < root.ChildCount; i++)
        {
            if (TakeField(root.Child(i), ref fields) is { } fault)
            {
                return new PackManifestResult(null, fault);
            }
        }

        return Finish(root, fields);
    }

    private static ContentError? TakeField(ContentValue member, ref Fields fields)
    {
        var value = member.Child(0);
        switch (member.Text)
        {
            case IdField:
                return TakeId(value, ref fields);
            case VersionField:
                return TakeVersion(value, ref fields);
            case GameVersionsField:
                return TakeGameVersions(value, ref fields);
            case DependenciesField:
                return TakeDependencies(value, ref fields);
            case CarriesCodeField:
                if (value.Kind is not (ContentValueKind.True or ContentValueKind.False))
                {
                    return WrongType(value, CarriesCodeField, "true or false");
                }

                fields.CarriesCode = value.Kind == ContentValueKind.True;
                return null;
            default:
                return Error(
                    member,
                    ContentErrorKind.UnknownField,
                    $"a pack's '{FileName}' has no field called '{member.Text}'",
                    [member.Text]);
        }
    }

    private static ContentError? TakeId(ContentValue value, ref Fields fields)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            return WrongType(value, IdField, "a pack ID in quotes");
        }

        var id = value.Text;
        if (NamespacedId.ReasonItIsNotAPackId(id) is { } reason)
        {
            return Error(value, ContentErrorKind.MalformedPackId, $"'{id}' is not a pack ID: {reason}", [id]);
        }

        if (string.Equals(id, ReservedId, StringComparison.Ordinal))
        {
            return Error(
                value,
                ContentErrorKind.ReservedPackId,
                $"'{ReservedId}' is the engine's own pack ID, so a content pack may not claim it",
                [id]);
        }

        fields.Id = id;
        fields.IdWhere = Place(value);
        return null;
    }

    private static ContentError? TakeVersion(ContentValue value, ref Fields fields)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            return WrongType(value, VersionField, "a version in quotes");
        }

        var text = value.Text;
        if (!PackVersion.TryRead(text, out var version))
        {
            return Error(
                value,
                ContentErrorKind.MalformedVersion,
                $"'{text}' is not a version: a version is written 'major.minor.patch', each part a number of "
                + "up to nine digits with no leading zero",
                [text]);
        }

        fields.Version = version;
        fields.HasVersion = true;
        return null;
    }

    private static ContentError? TakeGameVersions(ContentValue value, ref Fields fields)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            return WrongType(value, GameVersionsField, "a range of game versions in quotes");
        }

        var text = value.Text;
        if (!PackVersionRange.TryRead(text, out var range))
        {
            return Error(
                value,
                ContentErrorKind.MalformedGameVersions,
                $"'{text}' is not a range of game versions: write it as '[1.0.0,2.0.0)', where a square "
                + "bracket includes its version and a round one excludes it, '[1.0.0]' for one version "
                + "exactly, or '(,)' for every version",
                [text]);
        }

        fields.GameVersions = range;
        fields.GameVersionsWhere = Place(value);
        fields.HasGameVersions = true;
        return null;
    }

    private static ContentError? TakeDependencies(ContentValue value, ref Fields fields)
    {
        if (value.Kind != ContentValueKind.Array)
        {
            return WrongType(value, DependenciesField, "a list of pack IDs");
        }

        var dependencies = ImmutableArray.CreateBuilder<PackDependency>(value.ChildCount);
        for (var i = 0; i < value.ChildCount; i++)
        {
            var entry = value.Child(i);
            if (entry.Kind != ContentValueKind.Text)
            {
                return WrongType(entry, DependenciesField, "a pack ID in quotes");
            }

            var id = entry.Text;
            if (NamespacedId.ReasonItIsNotAPackId(id) is { } reason)
            {
                return Error(entry, ContentErrorKind.MalformedPackId, $"'{id}' is not a pack ID: {reason}", [id]);
            }

            dependencies.Add(new PackDependency(id, Place(entry)));
        }

        fields.Dependencies = dependencies.DrainToImmutable();
        return null;
    }

    private static PackManifestResult Finish(ContentValue root, Fields fields)
    {
        if (fields.Id is null)
        {
            return Missing(root, IdField);
        }

        if (!fields.HasVersion)
        {
            return Missing(root, VersionField);
        }

        // A pack that says nothing about the game it works with would be assumed to work with every version
        // of it, which is how a mod breaks silently after an update. It has to say.
        if (!fields.HasGameVersions)
        {
            return Missing(root, GameVersionsField);
        }

        return new PackManifestResult(
            new PackManifest(
                fields.Id,
                fields.Version,
                fields.GameVersions,
                fields.Dependencies.IsDefault ? [] : fields.Dependencies,
                fields.CarriesCode,
                Place(root),
                fields.IdWhere,
                fields.GameVersionsWhere),
            null);
    }

    private static PackManifestResult Missing(ContentValue root, string field) =>
        Fault(
            root,
            ContentErrorKind.MissingField,
            $"a pack's '{FileName}' must have a '{field}' field",
            [field]);

    private static ContentError WrongType(ContentValue value, string field, string expected) =>
        Error(value, ContentErrorKind.WrongFieldType, $"'{field}' must be {expected}", [field]);

    private static PackManifestResult Fault(
        ContentValue value, ContentErrorKind kind, string message, ImmutableArray<string> ids) =>
        new(null, Error(value, kind, message, ids));

    private static ContentError Error(
        ContentValue value, ContentErrorKind kind, string message, ImmutableArray<string> ids) =>
        new(kind, ContentStage.Reading, Place(value), message) { Ids = ids };

    private static ContentLocation Place(ContentValue value) =>
        new(value.Pack, value.Path, value.Line, value.Column);

    // The fields gathered as the manifest is walked, before it is known whether all the required ones are
    // there. A version and a range each need a flag of their own to say they were written: 0.0.0 and the
    // range that allows nothing are what their types start as, and both are values a pack may declare.
    private struct Fields
    {
        public string? Id;
        public ContentLocation IdWhere;
        public PackVersion Version;
        public bool HasVersion;
        public PackVersionRange GameVersions;
        public bool HasGameVersions;
        public ContentLocation GameVersionsWhere;
        public ImmutableArray<PackDependency> Dependencies;
        public bool CarriesCode;
    }
}
