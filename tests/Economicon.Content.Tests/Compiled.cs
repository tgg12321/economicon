// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>Rule text taken through the parser, the type checker and the compiler, and evaluated over rows.</summary>
internal static class Compiled
{
    public static readonly RulePosition Start = new("base", "defs/sample.json", 12, 20);

    public static CheckedRule Check(string text, RuleValueType type, RuleValueCatalogue catalogue)
    {
        Assert.That(RuleParser.TryParse(text, Start, out var tree, out var error), Is.True, error?.Message);
        Assert.That(
            RuleChecker.TryCheckFormula(tree!, type, catalogue, out var rule, out var errors),
            Is.True,
            string.Join("; ", errors.Select(fault => fault.Message)));
        return rule!;
    }

    public static CompiledRule Rule(string text, RuleValueType type, RuleValueCatalogue catalogue) =>
        RuleCompiler.Compile(Check(text, type, catalogue));

    /// <summary>The rule's result for each of the first <paramref name="count"/> rows.</summary>
    public static long[] Evaluate(CompiledRule rule, SampleRows rows, int count) => Run(rule, rows, count).Results;

    /// <summary>The rule's result and its failure, 0 for none, for each of the first <paramref name="count"/> rows.</summary>
    public static (long[] Results, int[] Failures) Run(CompiledRule rule, SampleRows rows, int count)
    {
        var results = new long[count];
        var failures = new int[count];
        rule.Evaluate(ref rows, 0, count, new long[rule.ScratchLength], results, failures);
        return (results, failures);
    }

    /// <summary>The rule's result for each row of <see cref="SampleRows.Catalogue"/>.</summary>
    public static long[] OverTheSampleRows(string text, RuleValueType type) =>
        Evaluate(Rule(text, type, SampleRows.Catalogue), SampleRows.OfTheCatalogue, SampleRows.Count);
}
