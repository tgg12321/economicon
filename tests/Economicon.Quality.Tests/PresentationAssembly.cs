// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Economicon.Quality.Tests;

/// <summary>What a presentation assembly declares and holds, read from its files and never by running it.</summary>
internal static class PresentationAssembly
{
    // Every type of the SDL bindings is in the namespace SDL, and a declared public API line writes each
    // type with its namespace.
    public const string SdlTypeName = @"\bSDL\.";

    /// <summary>
    /// The lines of the declared public API beside the project in <paramref name="projectFolder"/>, a path
    /// from the repo's root. The build fails on a public member that is not declared there, so they name
    /// every type a public signature uses.
    /// </summary>
    public static IReadOnlyList<string> DeclaredPublicApi(string projectFolder) =>
        [.. Directory.EnumerateFiles(Path.Combine(Worktree.Root, projectFolder), "PublicAPI.*.txt").SelectMany(File.ReadLines)];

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
