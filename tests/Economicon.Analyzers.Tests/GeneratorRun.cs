// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// One run of a generator over one C# source: what it wrote, what it reported, and the compilation it leaves
/// behind with its output added. The compiler drives it here as a real build does.
/// </summary>
internal sealed class GeneratorRun
{
    private GeneratorRun(Compilation grown, GeneratorDriverRunResult result)
    {
        Grown = grown;
        Reported = [.. result.Diagnostics.Select(found => found.Id)];
        Messages = string.Join(" ", result.Diagnostics);
        Written = [.. result.GeneratedTrees.Select(tree => tree.ToString())];
        Errors =
            [.. grown.GetDiagnostics()
                .Where(found => found.Severity == DiagnosticSeverity.Error)
                .Select(found => found.ToString())];
    }

    /// <summary>The compilation the generator grew: the source it was given plus what it wrote.</summary>
    public Compilation Grown { get; }

    /// <summary>The IDs the generator reported, which is what a build prints.</summary>
    public ImmutableArray<string> Reported { get; }

    /// <summary>What the generator reported, in full, for a test that checks a message names something.</summary>
    public string Messages { get; }

    /// <summary>The sources the generator wrote, one string per file.</summary>
    public ImmutableArray<string> Written { get; }

    /// <summary>
    /// The compile errors left in the grown compilation. Empty is the proof that what the generator wrote
    /// fits the declaration it was given: a wrong signature, a missing cast or a bad name is here.
    /// </summary>
    public ImmutableArray<string> Errors { get; }

    /// <summary>
    /// Runs <paramref name="generator"/> over <paramref name="source"/> compiled as a <paramref name="tier"/>
    /// assembly (null for a project that sets no tier). The source need not compile on its own: what a
    /// generator is meant to write is missing from it, and what it refuses stays missing.
    /// </summary>
    public static GeneratorRun Of(IIncrementalGenerator generator, string source, string? tier)
    {
        var driver = CSharpGeneratorDriver
            .Create(generator.AsSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(
                StampedCompilation.EvenIfItDoesNotCompile(source, tier), out var grown, out _);

        return new GeneratorRun(grown, driver.GetRunResult());
    }
}
