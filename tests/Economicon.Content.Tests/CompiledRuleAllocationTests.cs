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
        var condition = Compiled.Rule("n > 0 and a < limit and (not closed or 1000 // n >= 3)", RuleValueType.Bool, Catalogue);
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

    // A rule may fail on every row of every tick, so a failure costs no exception and no allocation either,
    // and neither does reading what failed.
    [Test]
    public void Evaluate_RulesThatFailOnTheRowsTheyReachAfterWarmUp_AllocateNothing()
    {
        // The formula fails on every row: 'exp' is past the range wherever 'limit' is not zero, and where it
        // is zero the division by zero is reached. The condition fails inside its bracket wherever 'n' is
        // above zero, four rows in five.
        var formula = Compiled.Rule("exp(limit) + a / (b - b)", RuleValueType.Fixed64, Catalogue);
        var condition = Compiled.Rule("n > 0 and 1000 // (n - n) >= 3", RuleValueType.Bool, Catalogue);
        var rows = new SampleRows(Column(3L << 30), Column(1L << 29), Column(1L << 40), Column(7), Column(1));
        var scratch = new long[formula.ScratchLength > condition.ScratchLength ? formula.ScratchLength : condition.ScratchLength];
        var results = new long[Rows];
        var failures = new int[Rows];
        var named = 0;

        var allocated = Allocation.Measure(warmUpRuns: 2, measuredRuns: 3, _ =>
        {
            condition.Evaluate(ref rows, 0, Rows, scratch, results, failures);
            named += FailuresNamed(condition, failures);
            formula.Evaluate(ref rows, 0, Rows, scratch, results, failures);
            named += FailuresNamed(formula, failures);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(named, Is.EqualTo(5 * (Rows + (Rows * 4 / 5))), "failures reported and read over the five runs");
        });
    }

    private static int FailuresNamed(CompiledRule rule, int[] failures)
    {
        var named = 0;
        foreach (var failure in failures)
        {
            if (failure != 0 && rule.FailureOf(failure).Operation.Length > 0)
            {
                named++;
            }
        }

        return named;
    }

    // A column whose rows differ, and that holds zeros, so some rows of the condition stop early.
    private static long[] Column(long scale) => [.. Enumerable.Range(0, Rows).Select(row => row % 5 * scale)];
}
