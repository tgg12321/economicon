// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Rules are evaluated every tick, so evaluating one allocates nothing: the caller's scratch buffer is all the
/// working space there is.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class CompiledRuleAllocationTests
{
    // More than one batch, and the last one not full.
    private const int Rows = 600;

    private static readonly RuleValueCatalogue Catalogue = new(
    [
        new RuleValue("a", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("b", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("limit", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("n", RuleValueType.Whole) { Readable = true },
        new RuleValue("closed", RuleValueType.Bool) { Readable = true },
    ]);

    [Test]
    public void Evaluate_AFormulaAndAConditionAfterWarmUp_AllocateNothing()
    {
        // The shapes of the rules-load scenario: operators, function calls, a literal and references; and a
        // condition whose right side can fail, so the bracket and its guard column are on the path.
        var formula = Compiled.Rule("clamp(a * (a + b) - b * b, b, limit) + max(a, b)", RuleValueType.Fixed64, Catalogue);
        var condition = Compiled.Rule("n > 0 and a < limit and (not closed or 1000 / n >= 3)", RuleValueType.Bool, Catalogue);
        var rows = new SampleRows(Column(3L << 30), Column(1L << 29), Column(1L << 40), Column(7), [.. Enumerable.Range(0, Rows).Select(row => (long)(row % 2))]);
        var scratch = new long[formula.ScratchLength > condition.ScratchLength ? formula.ScratchLength : condition.ScratchLength];
        var results = new long[Rows];
        var failures = new int[Rows];

        var allocated = Allocation.Measure(warmUpRuns: 2, measuredRuns: 3, _ =>
        {
            condition.Evaluate(ref rows, 0, Rows, scratch, results, failures);
            formula.Evaluate(ref rows, 0, Rows, scratch, results, failures);
        });

        Assert.That(allocated, Is.Zero);
    }

    // A column whose rows differ, and that holds zeros, so some rows of the condition stop early.
    private static long[] Column(long scale) => [.. Enumerable.Range(0, Rows).Select(row => row % 5 * scale)];
}
