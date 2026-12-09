// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// What the log generator makes of one C# source: what it wrote, what it reported, and the compilation it
/// leaves behind with its output added. The compiler drives it here as a real build does.
/// </summary>
internal static class GeneratedByLogMessages
{
    /// <summary>
    /// Runs the generator over <paramref name="source"/> compiled as a <paramref name="tier"/> assembly (null
    /// for a project that sets no tier). The source need not compile on its own: a declaration the generator
    /// refuses leaves a partial method with no implementation, which is a compile error in itself.
    /// </summary>
    public static Run Over(string source, string? tier = null)
    {
        var driver = CSharpGeneratorDriver
            .Create(new LogMessageGenerator().AsSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(
                StampedCompilation.EvenIfItDoesNotCompile(source, tier), out var grown, out _);

        return new Run(grown, driver.GetRunResult());
    }

    /// <summary>One run of the generator over one source.</summary>
    internal sealed class Run(Compilation grown, GeneratorDriverRunResult result)
    {
        /// <summary>The compilation the generator grew: the source it was given plus what it wrote.</summary>
        public Compilation Grown { get; } = grown;

        /// <summary>The IDs the generator reported, which is what a build prints.</summary>
        public ImmutableArray<string> Reported { get; } = [.. result.Diagnostics.Select(found => found.Id)];

        /// <summary>What the generator reported, in full, for a test that checks a message names something.</summary>
        public string Messages { get; } = string.Join(" ", result.Diagnostics);

        /// <summary>The sources the generator wrote, one string per file.</summary>
        public ImmutableArray<string> Written { get; } =
            [.. result.GeneratedTrees.Select(tree => tree.ToString())];

        /// <summary>
        /// The compile errors left in the grown compilation. Empty is the proof that what the generator wrote
        /// implements the declaration it was given: a wrong signature, a missing cast or a bad name is here.
        /// </summary>
        public ImmutableArray<string> Errors { get; } =
            [.. grown.GetDiagnostics()
                .Where(found => found.Severity == DiagnosticSeverity.Error)
                .Select(found => found.ToString())];
    }
}
