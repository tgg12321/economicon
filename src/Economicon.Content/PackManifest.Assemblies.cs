// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// Reading the list of assemblies a pack carries, and holding it to what the pack says about carrying code
/// at all. Apart from the rest of the manifest because this is the only field a host loads code from: what
/// it allows is what a pack can get to run.
/// </summary>
public sealed partial class PackManifest
{
    // What an entry of the assembly list has to be told in. Both parts are required: a pack that could leave
    // the mark out would have a default, and a typo in it would put presentation code in the simulation.
    private const string AssemblyExpected =
        "a list of the assemblies this pack carries, each an object with a path inside the pack and whether "
        + $"it '{RunsSimulation}' or '{RunsPresentation}'";

    // How a manifest writes each half of the engine, which the canonical writer writes back under.
    internal const string RunsSimulation = "simulation";
    internal const string RunsPresentation = "presentation";

    // The word a manifest writes for a half of the engine, so what the canonical form writes out is what a
    // manifest reads back in.
    internal static string NameOf(PackAssemblyRuns runs) =>
        runs is PackAssemblyRuns.Presentation ? RunsPresentation : RunsSimulation;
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

    // The fields of one entry of the assembly list, gathered as that entry is walked. The mark needs a flag
    // beside it: an entry that left it out would otherwise read as the first half of the engine.
    private struct Assembly
    {
        public string? Path;
        public ContentLocation Where;
        public PackAssemblyRuns Runs;
        public bool HasRuns;
    }

}
