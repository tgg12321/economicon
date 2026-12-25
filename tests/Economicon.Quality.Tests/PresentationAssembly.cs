// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Economicon.Quality.Tests;

/// <summary>What a presentation assembly declares and holds, read from its files and never by running it.</summary>
internal static class PresentationAssembly
{
    // Every type of an adopted library is in a namespace of that library's own, and a declared public API
    // line writes each type with its namespace. Design section 11: a game never sees an adopted library's
    // types, so none of them may appear in a presentation assembly's API - the SDL bindings, and the font
    // rasterizers Economicon.UI can sit on (work/m4-text/questions.md, Q1).
    public const string AdoptedLibraryTypeName = @"\b(SDL|FontStashSharp|StbTrueType(Sharp|Next)|NVorbis)\.";

    /// <summary>
    /// The lines of the declared public API of the project at <paramref name="project"/>, a folder from the
    /// repo root. The build fails on a public member that is not declared there, so they name every type a
    /// public signature uses.
    /// </summary>
    public static IReadOnlyList<string> DeclaredPublicApi(string project) =>
        [.. Directory.EnumerateFiles(Path.Combine(Worktree.Root, project), "PublicAPI.*.txt").SelectMany(File.ReadLines)];

    /// <summary>
    /// The static fields the assembly's own code declares, as Type.Field. Constants are left out (they hold no
    /// state), and so is what the compiler generates for itself, whose type names start with an angle bracket.
    /// </summary>
    public static IReadOnlyList<string> StaticFields(string assembly) =>
        [.. StaticFieldsAndWhoDeclaresThem(assembly).Select(field => field.Name)];

    /// <summary>
    /// The static fields of <see cref="StaticFields"/> that a reader written by the JSON source generator
    /// declares: a generated reader keeps its options and the names of the fields it reads in statics of its
    /// own, and no code of the assembly's writes or reads them.
    /// </summary>
    public static IReadOnlyList<string> StaticFieldsOfAGeneratedJsonReader(string assembly) =>
        [.. StaticFieldsAndWhoDeclaresThem(assembly).Where(field => field.OfAGeneratedJsonReader).Select(field => field.Name)];

    // Read in one pass, because the fields and the types that declare them are read from the same open file.
    private static List<(string Name, bool OfAGeneratedJsonReader)> StaticFieldsAndWhoDeclaresThem(string assembly)
    {
        using var file = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, assembly + ".dll")));
        var metadata = file.GetMetadataReader();

        return [.. metadata.FieldDefinitions
            .Select(metadata.GetFieldDefinition)
            .Where(field => field.Attributes.HasFlag(FieldAttributes.Static) && !field.Attributes.HasFlag(FieldAttributes.Literal))
            .Select(field => metadata.GetTypeDefinition(field.GetDeclaringType()) is var declaring
                ? (Name: $"{metadata.GetString(declaring.Name)}.{metadata.GetString(field.Name)}", OfAGeneratedJsonReader: IsAJsonReader(metadata, declaring))
                : default)
            .Where(field => !field.Name.StartsWith('<'))];
    }

    // What the JSON source generator writes is a partial class of the assembly's own deriving from
    // JsonSerializerContext, which only a generated reader does: the type is abstract and the generator is the
    // only way to a reader that needs no reflection.
    private static bool IsAJsonReader(MetadataReader metadata, TypeDefinition type)
    {
        if (type.BaseType.Kind != HandleKind.TypeReference)
        {
            return false;
        }

        var inherited = metadata.GetTypeReference((TypeReferenceHandle)type.BaseType);

        return string.Equals(metadata.GetString(inherited.Name), "JsonSerializerContext", StringComparison.Ordinal)
            && string.Equals(metadata.GetString(inherited.Namespace), "System.Text.Json.Serialization", StringComparison.Ordinal);
    }
}
