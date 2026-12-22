// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Economicon.Analyzers;

/// <summary>
/// Writes the by-name lookup of every class marked with Economicon.UI's <c>[ViewModel]</c>: a bound member's
/// index from its name, and the kind and value of a bound property from that index. A screen names what it
/// binds to; the build turns that name into an index once, so a widget reads a value every frame without a
/// string, a dictionary or reflection. It runs in every project these settings reach, a mod's included.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ViewModelGenerator : IIncrementalGenerator
{
    private const string Attribute = "Economicon.UI.ViewModelAttribute";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Driven by the attribute rather than by walking syntax: the compiler indexes attribute names, so a
        // project with no view model pays nothing (Roslyn, docs/features/incremental-generators.md).
        var read = context.SyntaxProvider.ForAttributeWithMetadataName(
            Attribute,
            static (node, _) => node is TypeDeclarationSyntax,
            static (found, _) => ViewModelSource.Of(found));

        // One file a view model, so a change to one leaves the files of the others as the compiler already
        // has them. What reaches each output is compared by value (two strings, or a refusal of plain
        // values), which is what lets an edit elsewhere leave it alone.
        context.RegisterSourceOutput(
            read.Select(static (made, _) => made.Writes),
            static (output, file) =>
            {
                if (file is var (name, text))
                {
                    output.AddSource(name, text);
                }
            });

        context.RegisterSourceOutput(
            read.SelectMany(static (made, _) => made.Refuses),
            static (output, refusal) => output.ReportDiagnostic(refusal.AsDiagnostic()));
    }
}
