// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0101, design section 5: simulation code does not enumerate a <c>Dictionary</c> or a <c>HashSet</c>.
/// The framework documents a dictionary's order as "undefined" and a set's elements as being "in no
/// particular order", and a string-keyed dictionary whose buckets become unbalanced switches to a hash seeded
/// from random bytes once per process - so a tick that sums, writes or spawns in that order can reach
/// different state in the next run, let alone on another PC. The rule applies to every assembly the tier
/// stamp marks, tier L and tier A alike.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnorderedEnumerationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0101";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "Simulation code does not enumerate a Dictionary or a HashSet",
        "{0}, which tier {1} simulation code must not do: the order a hash table hands its items back in is "
        + "unspecified and can differ between runs and machines. Iterate an array, sorted keys or stable IDs.");

    // Every place an unordered collection's order can reach the program: walked through here, walked through
    // by a call this one makes, spread into a collection, or handed on as a plain sequence by a return, an
    // assignment, a variable or a field.
    private static readonly ImmutableArray<OperationKind> CanEnumerate =
    [
        OperationKind.Loop,
        OperationKind.Spread,
        OperationKind.Invocation,
        OperationKind.ObjectCreation,
        OperationKind.Return,
        OperationKind.SimpleAssignment,
        OperationKind.VariableDeclarator,
        OperationKind.FieldInitializer,
        OperationKind.PropertyInitializer,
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

        // Source a tool wrote is held to the rule too: a generated loop over a dictionary walks it in the
        // same unspecified order a hand-written one does.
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
            var collections = UnorderedCollections.In(start.Compilation);

            start.RegisterOperationAction(found => Report(found, collections, tier), CanEnumerate);
        });
    }

    private static void Report(
        OperationAnalysisContext context, UnorderedCollections collections, string tier)
    {
        foreach (var (what, where) in UnorderedEnumeration.FindingsIn(context.Operation, collections))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, where, what, tier));
        }
    }
}
