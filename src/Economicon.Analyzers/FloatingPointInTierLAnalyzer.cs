// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0100, design section 5: tier L state and arithmetic hold no <c>float</c> or <c>double</c>. Floating
/// point does not round the same way on every machine, so a tick that multiplies two doubles can reach
/// different state on two PCs running the same commands. Tier A is float-heavy by design, so this is the one
/// of the six rules scoped to tier L alone; a <c>float</c> or a <c>double</c> is allowed there only in an
/// explicit conversion out for display.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FloatingPointInTierLAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0100";

    private const string Lockstep = "L";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "Tier L state and arithmetic are not floating-point",
        "{0}: a floating-point result is not the same on every machine. Use long for counts and money, "
        + "Fixed64 for prices, rates and ratios, and DMath for the rest; a float or a double is allowed only "
        + "in an explicit conversion operator to one, for display.");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        // The rule holds no state between callbacks, so it may run on as many threads as the compiler has.
        // Both calls are written here in every rule rather than in one shared place: the analyzer rules
        // RS1026 and RS1025 look for them in Initialize itself.
        context.EnableConcurrentExecution();

        // Source a tool wrote is held to the rule too: a generated double in a tier L assembly differs
        // between machines just as a hand-written one does.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // The tier is read once per compilation, and tier A and an assembly with no tier are left alone
        // without their syntax being visited at all.
        context.RegisterCompilationStartAction(start =>
        {
            if (!string.Equals(SimTierOfAssembly.Of(start.Compilation), Lockstep, StringComparison.Ordinal))
            {
                return;
            }

            // Once per compilation as well: finding a type by name reads the engine's metadata.
            var floating = FloatingPointType.In(start.Compilation);

            // One pass per source document, which is where both halves of the rule live: a declaration's type
            // comes from the symbol it declares, and what an expression holds comes from the semantic model.
            start.RegisterSemanticModelAction(
                document => FloatingPointInSource.Report(document, floating, Rule));
        });
    }
}
