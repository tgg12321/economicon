// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0106: readonly storage copies the mutable RNG on each draw, so its state never advances.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReadonlyRandomSourceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0106";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "RandomSource must not be readonly",
        "'{0}' holds RandomSource readonly: the struct would be copied and repeat its draws. "
        + "Hold it in a non-readonly field or pass it by ref.");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        // No mutable state is shared between callbacks, and generated code can repeat draws too.
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // Copies repeat draws in presentation and tools too, so this rule needs no simulation-tier stamp.
        context.RegisterCompilationStartAction(start =>
        {
            var randomSource = start.Compilation.GetTypeByMetadataName("Economicon.Core.RandomSource");
            if (randomSource is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(node => ReportFields(node, randomSource), SyntaxKind.FieldDeclaration);
            start.RegisterSyntaxNodeAction(node => ReportParameter(node, randomSource), SyntaxKind.Parameter);
        });
    }

    private static void ReportFields(SyntaxNodeAnalysisContext context, INamedTypeSymbol randomSource)
    {
        var declaration = (FieldDeclarationSyntax)context.Node;
        foreach (var variable in declaration.Declaration.Variables)
        {
            if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is IFieldSymbol field
                && (field.IsReadOnly || (!field.IsStatic && field.ContainingType.IsReadOnly))
                && SymbolEqualityComparer.Default.Equals(field.Type, randomSource))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, variable.Identifier.GetLocation(), field.Name));
            }
        }
    }

    private static void ReportParameter(SyntaxNodeAnalysisContext context, INamedTypeSymbol randomSource)
    {
        var declaration = (ParameterSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken)
            is IParameterSymbol parameter
            && parameter.RefKind is RefKind.In or RefKind.RefReadOnlyParameter
            && SymbolEqualityComparer.Default.Equals(parameter.Type, randomSource))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, declaration.Identifier.GetLocation(), parameter.Name));
        }
    }
}
