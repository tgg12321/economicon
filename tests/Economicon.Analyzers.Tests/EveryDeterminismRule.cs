// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// The determinism rules this assembly ships (design section 5), for the tests that need all of them at
/// once: the warm-up, and the check that what the log generator writes breaks none of them. The list is
/// written out rather than found by reflection because walking an assembly's types is not safe under
/// trimming, which these settings hold every project to.
/// </summary>
internal static class EveryDeterminismRule
{
    /// <summary>A fresh instance of each rule. A new rule belongs here and in AnalyzerReleases.Unshipped.md.</summary>
    public static DiagnosticAnalyzer[] Instances =>
    [
        new FloatingPointInTierLAnalyzer(),
        new UnorderedEnumerationAnalyzer(),
        new AsyncInSimCodeAnalyzer(),
        new HashCodeInSimLogicAnalyzer(),
        new CultureDependentTextAnalyzer(),
        new MutableStaticStateAnalyzer(),
        new ReadonlyRandomSourceAnalyzer(),
    ];
}
