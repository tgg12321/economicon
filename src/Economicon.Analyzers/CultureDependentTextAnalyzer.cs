// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0105, design section 5: simulation code parses, writes and compares text the same way on every
/// machine. A number written or read by the machine's language carries that language's digits and signs, and
/// text ordered by a language's rules is ordered by the Unicode library the OS ships, so the same save, log
/// or command log read on two PCs can mean two different things. The rule applies to every assembly the tier
/// stamp marks, tier L and tier A alike.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CultureDependentTextAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0105";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "Parsing, formatting and comparing text are culture-invariant",
        "{0}, which tier {1} simulation code must not do: the machine's language would decide the result. "
        + "Pass CultureInfo.InvariantCulture to format or parse, StringComparison.Ordinal to compare, and "
        + "wrap an interpolated string in FormattableString.Invariant.");

    // Every way a culture reaches a call: the call itself, a culture made for it, and a culture or comparison
    // named by reading a static member of CultureInfo, StringComparison or StringComparer.
    private static readonly ImmutableArray<OperationKind> CanName =
    [
        OperationKind.Invocation,
        OperationKind.ObjectCreation,
        OperationKind.FieldReference,
        OperationKind.PropertyReference,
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

        // Source a tool wrote is held to the rule too: a generated ToString without a culture takes the
        // machine's language just as a hand-written one does. The one exception is a whole type a generator
        // outside the engine declared, which nobody can reach: see ToolsOwnType.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        context.RegisterCompilationStartAction(start =>
        {
            var tier = SimTierOfAssembly.Of(start.Compilation);
            if (tier is null)
            {
                return;
            }

            // Once per compilation as well: finding a type by name reads the framework's metadata.
            var types = CultureTypes.In(start.Compilation);
            var tools = ToolsOwnType.In(start.Compilation);

            start.RegisterOperationAction(found => ReportNamedCulture(found, types, tools, tier), CanName);
            start.RegisterOperationAction(
                found => ReportHoles(found, types, tools, tier), OperationKind.InterpolatedString);
        });
    }

    private static void ReportNamedCulture(
        OperationAnalysisContext context, CultureTypes types, ToolsOwnType tools, string tier)
    {
        if (tools.Declares(context.ContainingSymbol))
        {
            return;
        }

        var finding = context.Operation switch
        {
            IInvocationOperation call => CultureDependentCall.FindingIn(call, types),
            IObjectCreationOperation made => CultureDependentCall.FindingIn(made, types),
            IFieldReferenceOperation field => CultureDependentCall.FindingInANamedCulture(field.Field, types),
            IPropertyReferenceOperation read =>
                CultureDependentCall.FindingInANamedCulture(read.Property, types),
            _ => null,
        };

        if (finding is not null)
        {
            Report(context, finding, context.Operation.Syntax, tier);
        }
    }

    // An interpolated string writes each hole with the current culture unless the whole string is handed a
    // culture, which is what FormattableString.Invariant and string.Create(IFormatProvider, ...) do.
    private static void ReportHoles(
        OperationAnalysisContext context, CultureTypes types, ToolsOwnType tools, string tier)
    {
        if (context.Operation is not IInterpolatedStringOperation text
            || tools.Declares(context.ContainingSymbol)
            || IsHandedACulture(context.Operation, types))
        {
            return;
        }

        foreach (var part in text.Parts)
        {
            if (part is IInterpolationOperation hole && types.IsFormattedByACulture(hole.Expression.Type))
            {
                Report(
                    context,
                    $"The hole '{hole.Expression.Syntax}' of an interpolated string formats "
                    + $"{Named(hole.Expression.Type!)} without a culture",
                    hole.Syntax,
                    tier);
            }
        }
    }

    // The call the interpolated string is written into, if it was given a culture: FormattableString.Invariant
    // names the invariant one in its own name, and string.Create and its like are passed one.
    private static bool IsHandedACulture(IOperation text, CultureTypes types)
    {
        for (var parent = text.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IInvocationOperation call)
            {
                return IsTheInvariantFormatter(call.TargetMethod, types)
                    || call.Arguments.Any(argument => IsTheInvariantCulture(argument.Value, types));
            }
        }

        return false;
    }

    private static bool IsTheInvariantFormatter(IMethodSymbol method, CultureTypes types) =>
        types.IsTheInvariantCulture(method)
        || (string.Equals(method.Name, "Invariant", StringComparison.Ordinal)
            && string.Equals(
                method.ContainingType?.ToDisplayString(),
                "System.FormattableString",
                StringComparison.Ordinal));

    private static bool IsTheInvariantCulture(IOperation argument, CultureTypes types) =>
        argument switch
        {
            IConversionOperation converted => IsTheInvariantCulture(converted.Operand, types),
            IPropertyReferenceOperation read => types.IsTheInvariantCulture(read.Property),
            IFieldReferenceOperation field => types.IsTheInvariantCulture(field.Field),
            _ => false,
        };

    // The type as a message names it, with the article the word takes: "a long", "an int".
    private static string Named(ITypeSymbol type)
    {
        var name = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

        return $"{("aeiou".IndexOf(name[0]) >= 0 ? "an" : "a")} {name}";
    }

    private static void Report(
        OperationAnalysisContext context, string finding, SyntaxNode where, string tier) =>
        context.ReportDiagnostic(Diagnostic.Create(Rule, where.GetLocation(), finding, tier));
}
