// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// Design section 6: writes the byte format of every struct marked with Economicon.Core's
/// <c>[ByteFormat]</c>, as a static <c>Write</c> and a static <c>Read</c> generated into the struct. An author
/// declares the members; the build writes both directions from the one declaration, so a writer and its
/// reader cannot drift apart. It runs in every project these settings reach, a mod's included.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ByteFormatGenerator : IIncrementalGenerator
{
    private const string Attribute = "Economicon.Core.ByteFormatAttribute";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Driven by the attribute rather than by walking syntax: the compiler indexes attribute names, so a
        // project with no marked struct pays nothing (Roslyn, docs/features/incremental-generators.md).
        var files = context.SyntaxProvider.ForAttributeWithMetadataName(
            Attribute,
            static (node, _) => node is TypeDeclarationSyntax,
            static (found, _) => ByteFormatSource.Of(found));

        // One file a struct, each written on its own: a change to one marked struct leaves the files of the
        // others as the compiler already has them.
        context.RegisterSourceOutput(
            files,
            static (output, file) =>
            {
                if (file is var (name, text))
                {
                    output.AddSource(name, text);
                }
            });
    }
}
