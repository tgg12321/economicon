// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// What one determinism rule reports over a source compiled in memory, the way the compiler runs it in a
/// real build: the rule is given the whole compilation and asked for everything it found.
/// </summary>
internal static class ReportedByRule
{
    /// <summary>
    /// The diagnostics <paramref name="rule"/> reports over <paramref name="source"/> compiled as a
    /// <paramref name="tier"/> assembly (null for a project that sets no tier), in the order the compiler
    /// found them.
    /// </summary>
    public static ImmutableArray<Diagnostic> Over(DiagnosticAnalyzer rule, string source, string? tier) =>
        StampedCompilation.Of(source, tier)
            .WithAnalyzers([rule])
            .GetAnalyzerDiagnosticsAsync()
            .GetAwaiter()
            .GetResult();

    /// <summary>
    /// What <paramref name="rules"/> report over a compilation already built, for a test that has to analyse
    /// source something else produced rather than a string of its own.
    /// </summary>
    public static ImmutableArray<Diagnostic> Over(DiagnosticAnalyzer[] rules, Compilation compilation) =>
        compilation
            .WithAnalyzers([.. rules])
            .GetAnalyzerDiagnosticsAsync()
            .GetAwaiter()
            .GetResult();

    /// <summary>The IDs reported, which is what a build prints and what a test usually asserts on.</summary>
    public static string[] IdsOver(DiagnosticAnalyzer rule, string source, string? tier) =>
        [.. Over(rule, source, tier).Select(diagnostic => diagnostic.Id)];
}
