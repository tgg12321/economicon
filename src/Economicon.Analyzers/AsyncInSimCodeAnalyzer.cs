// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0103, design section 5: simulation code is never <c>async</c>. Which thread resumes a continuation,
/// and when, is decided by the scheduler, so two PCs running the same tick can interleave it differently and
/// reach different state. The rule applies to every assembly the tier stamp marks, tier L and tier A alike.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncInSimCodeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0103";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "Simulation code is not async",
        "{0} is declared async, which a tier {1} simulation assembly must not be: which thread resumes a "
        + "continuation, and when, is not the same on every machine. Do the work in the tick, or hand it to a "
        + "background job and apply its result at a tick boundary.");

    // Every place the async modifier can be written. Nothing can be awaited outside one of them, so this list
    // is the whole rule.
    private static readonly ImmutableArray<SyntaxKind> CanBeAsync =
    [
        SyntaxKind.MethodDeclaration,
        SyntaxKind.LocalFunctionStatement,
        SyntaxKind.SimpleLambdaExpression,
        SyntaxKind.ParenthesizedLambdaExpression,
        SyntaxKind.AnonymousMethodExpression,
    ];

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        // The rule holds no state between callbacks, so it may run on as many threads as the compiler has.
        // Both calls are written here in every rule rather than in one shared place: the analyzer rules
        // RS1026 and RS1025 look for them in Initialize itself.
        context.EnableConcurrentExecution();

        // Source a tool wrote is held to the rule too: a generated await in a simulation assembly differs
        // between machines just as a hand-written one does.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // The tier is read once per compilation rather than once per declaration, and a project that sets no
        // tier is left alone without visiting its syntax at all.
        context.RegisterCompilationStartAction(start =>
        {
            var tier = SimTierOfAssembly.Of(start.Compilation);
            if (tier is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(node => Report(node, tier), CanBeAsync);
        });
    }

    private static void Report(SyntaxNodeAnalysisContext context, string tier)
    {
        var async = Modifiers(context.Node).FirstOrDefault(IsAsync);
        if (async.IsKind(SyntaxKind.None))
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(Rule, async.GetLocation(), NameOf(context.Node), tier));
    }

    private static bool IsAsync(SyntaxToken modifier) => modifier.IsKind(SyntaxKind.AsyncKeyword);

    private static SyntaxTokenList Modifiers(SyntaxNode node) => node switch
    {
        MethodDeclarationSyntax method => method.Modifiers,
        LocalFunctionStatementSyntax local => local.Modifiers,
        AnonymousFunctionExpressionSyntax function => function.Modifiers,
        _ => default,
    };

    // What the message calls the declaration. A lambda and an anonymous method have no name to give, and the
    // location points at the async keyword, so saying what kind of thing it is is enough to find it.
    private static string NameOf(SyntaxNode node) => node switch
    {
        MethodDeclarationSyntax method => $"'{method.Identifier.ValueText}'",
        LocalFunctionStatementSyntax local => $"'{local.Identifier.ValueText}'",
        AnonymousMethodExpressionSyntax => "an anonymous method",
        _ => "a lambda",
    };
}
