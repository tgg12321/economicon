// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Turning the JSON of a manifest into the manifest, field by field. Kept apart from what a manifest is
/// because this is the one place that reads an untrusted pack's own declaration: every rule a field has and
/// every fault it can report is here, each naming the line the field was written on.
/// </summary>
public sealed partial class PackManifest
{
    // Both forms of a dependency entry, which is what a list of them has to be told in: the pack ID alone
    // for any version of that pack, or the ID with the versions of it this pack works with.
    private const string EntryExpected =
        "a list of the packs this pack needs, each a pack ID in quotes or an object with a pack ID and the "
        + "versions of that pack this one works with";

    // What an entry of the assembly list has to be told in. Both parts are required: a pack that could leave
    // the mark out would have a default, and a typo in it would put presentation code in the simulation.
    private const string AssemblyExpected =
        "a list of the assemblies this pack carries, each an object with a path inside the pack and whether "
        + $"it '{RunsSimulation}' or '{RunsPresentation}'";

    // How a manifest writes each half of the engine, which the canonical writer writes back under.
    internal const string RunsSimulation = "simulation";
    internal const string RunsPresentation = "presentation";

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
            case AssembliesField:
                return TakeAssemblies(value, ref fields);
            case CarriesCodeField:
                if (value.Kind is not (ContentValueKind.True or ContentValueKind.False))
                {
                    return WrongType(value, CarriesCodeField, "true or false");
                }

                fields.CarriesCode = value.Kind == ContentValueKind.True;
                fields.CarriesCodeWhere = Place(member);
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
        if (MalformedPackIdFault(value, id) is { } malformed)
        {
            return malformed;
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
            return WrongType(value, DependenciesField, EntryExpected);
        }

        var dependencies = ImmutableArray.CreateBuilder<PackDependency>(value.ChildCount);
        for (var i = 0; i < value.ChildCount; i++)
        {
            var entry = value.Child(i);
            var fault = entry.Kind switch
            {
                ContentValueKind.Text => TakeDependencyNamedById(entry, dependencies),
                ContentValueKind.Record => TakeDependencyWithItsVersions(entry, dependencies),
                _ => WrongType(entry, DependenciesField, EntryExpected),
            };

            if (fault is not null)
            {
                return fault;
            }
        }

        fields.Dependencies = dependencies.DrainToImmutable();
        return null;
    }

    // The form every pack written before dependency ranges existed uses, and still the form to use when any
    // version of the other pack will do: the entry is the pack's ID and nothing else.
    private static ContentError? TakeDependencyNamedById(
        ContentValue entry, ImmutableArray<PackDependency>.Builder dependencies)
    {
        if (MalformedPackIdFault(entry, entry.Text) is { } fault)
        {
            return fault;
        }

        dependencies.Add(new PackDependency(entry.Text, Place(entry), null, default));
        return null;
    }

    private static ContentError? TakeDependencyWithItsVersions(
        ContentValue entry, ImmutableArray<PackDependency>.Builder dependencies)
    {
        var taken = default(Dependency);
        for (var i = 0; i < entry.ChildCount; i++)
        {
            if (TakeDependencyField(entry.Child(i), ref taken) is { } fault)
            {
                return fault;
            }
        }

        if (taken.Id is null)
        {
            return Error(
                entry,
                ContentErrorKind.MissingField,
                $"a pack this pack needs must be named by an '{IdField}' field",
                [IdField]);
        }

        dependencies.Add(new PackDependency(taken.Id, taken.Where, taken.Versions, taken.VersionsWhere));
        return null;
    }

    private static ContentError? TakeDependencyField(ContentValue member, ref Dependency taken)
    {
        var value = member.Child(0);
        switch (member.Text)
        {
            case IdField:
                if (value.Kind != ContentValueKind.Text)
                {
                    return WrongType(value, IdField, "a pack ID in quotes");
                }

                if (MalformedPackIdFault(value, value.Text) is { } malformed)
                {
                    return malformed;
                }

                taken.Id = value.Text;
                taken.Where = Place(value);
                return null;
            case VersionsField:
                return TakeDependencyVersions(value, ref taken);
            default:
                return Error(
                    member,
                    ContentErrorKind.UnknownField,
                    $"a pack this pack needs has no field called '{member.Text}'",
                    [member.Text]);
        }
    }

    private static ContentError? TakeDependencyVersions(ContentValue value, ref Dependency taken)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            return WrongType(value, VersionsField, "a range of that pack's versions in quotes");
        }

        var text = value.Text;
        if (!PackVersionRange.TryRead(text, out var range))
        {
            return Error(
                value,
                ContentErrorKind.MalformedDependencyVersions,
                $"'{text}' is not a range of versions: write it as '[1.0.0,2.0.0)', where a square bracket "
                + "includes its version and a round one excludes it, '[1.0.0]' for one version exactly, or "
                + $"'(,)' for every version - the same way as '{GameVersionsField}'",
                [text]);
        }

        taken.Versions = range;
        taken.VersionsWhere = Place(value);
        return null;
    }

    private static ContentError? TakeAssemblies(ContentValue value, ref Fields fields)
    {
        if (value.Kind != ContentValueKind.Array)
        {
            return WrongType(value, AssembliesField, AssemblyExpected);
        }

        var assemblies = ImmutableArray.CreateBuilder<PackAssembly>(value.ChildCount);
        for (var i = 0; i < value.ChildCount; i++)
        {
            var entry = value.Child(i);
            if (entry.Kind != ContentValueKind.Record)
            {
                return WrongType(entry, AssembliesField, AssemblyExpected);
            }

            if (TakeAssembly(entry, assemblies) is { } fault)
            {
                return fault;
            }
        }

        fields.Assemblies = assemblies.DrainToImmutable();
        return null;
    }

    private static ContentError? TakeAssembly(
        ContentValue entry, ImmutableArray<PackAssembly>.Builder assemblies)
    {
        var taken = default(Assembly);
        for (var i = 0; i < entry.ChildCount; i++)
        {
            if (TakeAssemblyField(entry.Child(i), ref taken) is { } fault)
            {
                return fault;
            }
        }

        if (taken.Path is null)
        {
            return Error(
                entry,
                ContentErrorKind.MissingField,
                $"an assembly this pack carries must be found by a '{PathField}' field",
                [PathField]);
        }

        // Nothing reads the mark's own place later, so an entry that left it out is reported at the entry.
        if (!taken.HasRuns)
        {
            return Error(
                entry,
                ContentErrorKind.MissingField,
                $"an assembly this pack carries must say whether it '{RunsSimulation}' or "
                + $"'{RunsPresentation}' in a '{RunsField}' field",
                [RunsField]);
        }

        assemblies.Add(new PackAssembly(taken.Path, taken.Runs, taken.Where));
        return null;
    }

    private static ContentError? TakeAssemblyField(ContentValue member, ref Assembly taken)
    {
        var value = member.Child(0);
        switch (member.Text)
        {
            case PathField:
                return TakeAssemblyPath(value, ref taken);
            case RunsField:
                return TakeAssemblyRuns(value, ref taken);
            default:
                return Error(
                    member,
                    ContentErrorKind.UnknownField,
                    $"an assembly this pack carries has no field called '{member.Text}'",
                    [member.Text]);
        }
    }

    private static ContentError? TakeAssemblyPath(ContentValue value, ref Assembly taken)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            return WrongType(value, PathField, "a path inside the pack in quotes");
        }

        var path = value.Text;
        if (PackPath.Fault(path) is { } fault)
        {
            return Error(
                value,
                ContentErrorKind.PathNotInsidePack,
                $"'{path}' is not a path inside a pack: {fault}",
                [path]);
        }

        taken.Path = path;
        taken.Where = Place(value);
        return null;
    }

    private static ContentError? TakeAssemblyRuns(ContentValue value, ref Assembly taken)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            return WrongType(value, RunsField, $"'{RunsSimulation}' or '{RunsPresentation}' in quotes");
        }

        var text = value.Text;
        var runs = text switch
        {
            RunsSimulation => PackAssemblyRuns.Simulation,
            RunsPresentation => PackAssemblyRuns.Presentation,
            _ => (PackAssemblyRuns?)null,
        };

        if (runs is not { } half)
        {
            return Error(
                value,
                ContentErrorKind.WrongFieldType,
                $"'{text}' is not a half of the engine an assembly can run in: write '{RunsSimulation}' for "
                + $"code that is part of the simulation or '{RunsPresentation}' for code that draws",
                [text]);
        }

        taken.Runs = half;
        taken.HasRuns = true;
        return null;
    }

    private static ContentError? MalformedPackIdFault(ContentValue value, string id) =>
        NamespacedId.ReasonItIsNotAPackId(id) is { } reason
            ? Error(value, ContentErrorKind.MalformedPackId, $"'{id}' is not a pack ID: {reason}", [id])
            : null;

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

        var assemblies = fields.Assemblies.IsDefault ? [] : fields.Assemblies;
        if (CodeDisagreesWithAssembliesFault(fields, assemblies) is { } disagreement)
        {
            return new PackManifestResult(null, disagreement);
        }

        return new PackManifestResult(
            new PackManifest(
                fields.Id,
                fields.Version,
                fields.GameVersions,
                fields.Dependencies.IsDefault ? [] : fields.Dependencies,
                fields.CarriesCode,
                assemblies,
                Place(root),
                fields.IdWhere,
                fields.GameVersionsWhere),
            null);
    }

    // Whether the pack carries code and which assemblies it carries have to agree, because a host decides
    // whether to load code at all from the one and what to load from the other: either field alone would be
    // a pack that silently does not do what it says.
    private static ContentError? CodeDisagreesWithAssembliesFault(
        Fields fields, ImmutableArray<PackAssembly> assemblies)
    {
        if (fields.CarriesCode && assemblies.Length == 0)
        {
            return new ContentError(
                ContentErrorKind.CodeWithNoAssemblyNamed,
                ContentStage.Reading,
                fields.CarriesCodeWhere,
                $"a pack that says it carries code must name the assemblies it carries in an "
                + $"'{AssembliesField}' field")
            {
                Ids = [CarriesCodeField],
            };
        }

        if (!fields.CarriesCode && assemblies.Length > 0)
        {
            var first = assemblies[0];
            return new ContentError(
                ContentErrorKind.AssemblyNamedWithoutCode,
                ContentStage.Reading,
                first.Where,
                $"a pack that names an assembly carries code, so it must say so with '{CarriesCodeField}': "
                + "true")
            {
                Ids = [first.Path],
            };
        }

        return null;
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
        public ContentLocation CarriesCodeWhere;
        public ImmutableArray<PackAssembly> Assemblies;
    }

    // The fields of one entry of the assembly list, gathered as that entry is walked. The mark needs a flag
    // beside it: an entry that left it out would otherwise read as the first half of the engine.
    private struct Assembly
    {
        public string? Path;
        public ContentLocation Where;
        public PackAssemblyRuns Runs;
        public bool HasRuns;
    }

    // The fields of one dependency entry of the object form, gathered as that entry is walked. The range
    // needs no flag beside it: a pack that wrote no range is the one that wrote nothing here.
    private struct Dependency
    {
        public string? Id;
        public ContentLocation Where;
        public PackVersionRange? Versions;
        public ContentLocation VersionsWhere;
    }
}
