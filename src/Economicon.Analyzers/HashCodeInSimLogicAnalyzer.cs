// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0104, design section 5: simulation logic does not ask for a hash code. The framework documents the
/// hash of a string as differing between two runs of the same program, the default hash of an object as
/// differing between processes and platforms, and <c>System.HashCode</c> as deterministic "only within the
/// scope of an operating system process" - so a tick that branches on one can reach different state on the
/// next run, let alone on another PC. The rule applies to every assembly the tier stamp marks.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HashCodeInSimLogicAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0104";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "Simulation logic does not hash strings or objects",
        "{0}, which tier {1} simulation logic must not do: a hash code is the same only inside one process. "
        + "Compare the values themselves, or key by a stable ID.");

    // A call and a method handed on as a delegate both let the same hash reach the simulation; nothing else
    // can reach a GetHashCode at all.
    private static readonly ImmutableArray<OperationKind> CanReachAHash =
    [
        OperationKind.Invocation,
        OperationKind.MethodReference,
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

        // Source a tool wrote is held to the rule too: a generated hash of a string differs between runs
        // just as a hand-written one does.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // The tier is read once per compilation, and a project that sets none is left alone without its
        // executable code being visited at all.
        context.RegisterCompilationStartAction(start =>
        {
            var tier = SimTierOfAssembly.Of(start.Compilation);
            if (tier is null)
            {
                return;
            }

            start.RegisterOperationAction(operation => Report(operation, tier), CanReachAHash);
        });
    }

    private static void Report(OperationAnalysisContext context, string tier)
    {
        var finding = context.Operation switch
        {
            IInvocationOperation call => HashCodeCall.FindingIn(call),
            IMethodReferenceOperation reference => HashCodeCall.FindingIn(reference),
            _ => null,
        };

        if (finding is not null)
        {
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), finding, tier));
        }
    }
}
