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
    public const string AdoptedLibraryTypeName = @"\b(SDL|FontStashSharp|StbTrueType(Sharp|Next))\.";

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
    public static IReadOnlyList<string> StaticFields(string assembly)
    {
        using var file = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, assembly + ".dll")));
        var metadata = file.GetMetadataReader();

        return [.. metadata.FieldDefinitions
            .Select(metadata.GetFieldDefinition)
            .Where(field => field.Attributes.HasFlag(FieldAttributes.Static) && !field.Attributes.HasFlag(FieldAttributes.Literal))
            .Select(field => $"{metadata.GetString(metadata.GetTypeDefinition(field.GetDeclaringType()).Name)}.{metadata.GetString(field.Name)}")
            .Where(field => !field.StartsWith('<'))];
    }
}
