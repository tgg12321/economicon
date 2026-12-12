// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// An operation that cannot give a result abandons its row and nothing else: no exception leaves the
/// evaluator, the row's failure names the operation, what went wrong and the place in the content file, and
/// the rows around it keep their results.
/// </summary>
public class CompiledRuleFailureTests
{
    private const RuleValueType Fixed = RuleValueType.Fixed64;
    private const RuleValueType Whole = RuleValueType.Whole;
    private const RuleValueType Bool = RuleValueType.Bool;

    private const RuleFailureKind Overflow = RuleFailureKind.Overflow;
    private const RuleFailureKind DivideByZero = RuleFailureKind.DivideByZero;
    private const RuleFailureKind OutOfDomain = RuleFailureKind.OutOfDomain;

    // 1.0 as a Fixed64's raw steps.
    private const long One = 1L << 32;

    private static readonly RuleValueCatalogue Operands = new(
    [
        new RuleValue("fa", Fixed) { Readable = true },
        new RuleValue("fb", Fixed) { Readable = true },
        new RuleValue("fc", Fixed) { Readable = true },
        new RuleValue("wa", Whole) { Readable = true },
        new RuleValue("wb", Whole) { Readable = true },
        new RuleValue("wc", Whole) { Readable = true },
    ]);

    // Every value one: operands every operation accepts.
    private static readonly long[] RowOfOnes = [One, One, One, 1, 1, 1];

    private static readonly RuleValueCatalogue Stock = new([new RuleValue("w", Whole) { Readable = true }]);

    private static readonly RuleValueCatalogue StockBehindAGate = new(
    [
        new RuleValue("p", Bool) { Readable = true },
        new RuleValue("w", Whole) { Readable = true },
    ]);

    private static readonly RuleValueCatalogue StockBehindTwoGates = new(
    [
        new RuleValue("pa", Bool) { Readable = true },
        new RuleValue("pb", Bool) { Readable = true },
        new RuleValue("wa", Whole) { Readable = true },
        new RuleValue("wb", Whole) { Readable = true },
    ]);

    [TestCaseSource(nameof(OperationsThatCanFail))]
    public void Evaluate_AnOperationThatFails_AbandonsTheRowNamingTheOperationAndItsPlace(
        string text, RuleValueType type, long[] failing, RuleFailureKind kind, string operation, int column)
    {
        var rule = Compiled.Rule(text, type, Operands);
        var rows = new SampleRows([.. failing.Select((value, number) => new[] { value, RowOfOnes[number] })]);

        var (_, failures) = Compiled.Run(rule, rows, 2);

        Assert.Multiple(() =>
        {
            Assert.That(failures[1], Is.Zero, "the row of ones");
            Assert.That(
                rule.FailureOf(failures[0]),
                Is.EqualTo(new RuleFailure(kind, operation, Compiled.Start with { Column = column })));
        });
    }

    [Test]
    public void Evaluate_ARowThatFails_LeavesTheRowsAroundItTheirResults()
    {
        var rule = Compiled.Rule("100 // w", Whole, Stock);

        var (results, failures) = Compiled.Run(rule, new SampleRows([5, 0, 4]), 3);

        Assert.Multiple(() =>
        {
            Assert.That(new[] { results[0], results[2] }, Is.EqualTo(new long[] { 20, 25 }));
            Assert.That(new[] { failures[0], failures[2] }, Is.All.Zero);
            Assert.That(rule.FailureOf(failures[1]).Kind, Is.EqualTo(DivideByZero));
        });
    }

    // Steps run in the order the rule is read, left to right, so the first failure is the one a reader meets.
    [TestCase("wa // wb + wa * wc", "FloorDivideLong", DivideByZero)]
    [TestCase("wa * wc + wa // wb", "MultiplyLong", Overflow)]
    public void Evaluate_ARowOnWhichTwoOperationsFail_ReportsTheOneTheRuleReachesFirst(
        string text, string operation, RuleFailureKind kind)
    {
        var rule = Compiled.Rule(text, Whole, Operands);
        var rows = new SampleRows([One], [One], [One], [long.MaxValue], [0], [2]);

        var (_, failures) = Compiled.Run(rule, rows, 1);

        Assert.Multiple(() =>
        {
            Assert.That(rule.FailureOf(failures[0]).Operation, Is.EqualTo(operation));
            Assert.That(rule.FailureOf(failures[0]).Kind, Is.EqualTo(kind));
        });
    }

    // T1: 'and' and 'or' stop early, left to right, so a rule can guard an operation that would fail.
    [TestCase("w == 0 or 10 // w > 3")]
    [TestCase("w != 0 and 10 // w > 3")]
    [TestCase("not (w != 0 and 10 // w > 3)")]
    public void Evaluate_AFailureOnASideThatStoppingEarlyNeverReaches_IsNotAFailureOfTheRow(string text)
    {
        var rule = Compiled.Rule(text, Bool, Stock);

        var (_, failures) = Compiled.Run(rule, new SampleRows([0, 2, 5, 0]), 4);

        Assert.That(failures, Is.All.Zero);
    }

    [Test]
    public void Evaluate_AFailureTheRuleReachesBeforeItsGuard_IsNotGuarded()
    {
        var rule = Compiled.Rule("10 // w > 3 and w != 0", Bool, Stock);

        var (results, failures) = Compiled.Run(rule, new SampleRows([2, 0]), 2);

        Assert.Multiple(() =>
        {
            Assert.That(results[0], Is.EqualTo(1));
            Assert.That(failures[0], Is.Zero);
            Assert.That(
                rule.FailureOf(failures[1]),
                Is.EqualTo(new RuleFailure(DivideByZero, "FloorDivideLong", Compiled.Start with { Column = 23 })));
        });
    }

    [Test]
    public void Evaluate_ASideThatIsReachedAndFails_FailsOnlyTheRowsThatReachIt()
    {
        // Rows: 'p' true (the division is not reached), 'p' false with a zero divisor (reached, fails),
        // 'p' false with a divisor that divides (reached, answers).
        var rule = Compiled.Rule("p or 10 // w > 3", Bool, StockBehindAGate);

        var (results, failures) = Compiled.Run(rule, new SampleRows([1, 0, 0], [0, 0, 2]), 3);

        Assert.Multiple(() =>
        {
            Assert.That(new[] { results[0], results[2] }, Is.EqualTo(new long[] { 1, 1 }));
            Assert.That(new[] { failures[0], failures[2] }, Is.All.Zero);
            Assert.That(rule.FailureOf(failures[1]).Kind, Is.EqualTo(DivideByZero));
        });
    }

    [Test]
    public void Evaluate_AGuardInsideASideThatIsNotReached_FailsOnlyWhereItsOwnSideIsReached()
    {
        // Row 0: 'p' is true, so nothing right of 'or' is reached, though the inner guard 'w >= 0' holds and
        // its division would fail. Row 1: 'p' is false and the inner guard holds, so the division is reached.
        var rule = Compiled.Rule("p or (w >= 0 and 10 // w > 3)", Bool, StockBehindAGate);

        var (_, failures) = Compiled.Run(rule, new SampleRows([1, 0], [0, 0]), 2);

        Assert.Multiple(() =>
        {
            Assert.That(failures[0], Is.Zero);
            Assert.That(rule.FailureOf(failures[1]).Kind, Is.EqualTo(DivideByZero));
        });
    }

    [Test]
    public void Evaluate_ADivideAfterABracketThatClosedInsideAnother_FailsEveryRowThatReachesIt()
    {
        // The inner bracket closes inside the outer one, so the rows the last divide is reached by are the
        // outer bracket's (every row where 'pa' is false), not the inner bracket's.
        var rule = Compiled.Rule("pa or ((pb and 10 // wb > 0) or 10 // wa > 0)", Bool, StockBehindTwoGates);
        //                        pa            pb            wa            wb
        var rows = new SampleRows([0, 0, 0, 1], [0, 1, 0, 0], [0, 0, 5, 0], [1, 1, 1, 1]);

        var (results, failures) = Compiled.Run(rule, rows, 4);

        // Row 0: 'pa' is false and 'pb' is false, so the inner 'and' is false and the last divide is reached
        // with 'wa' zero. The row is abandoned instead of holding a wrong 'false'.
        Assert.That(failures[0], Is.Not.Zero, "row 0 reaches 10 // wa with 'wa' zero");
        Assert.Multiple(() =>
        {
            Assert.That(rule.FailureOf(failures[0]).Kind, Is.EqualTo(DivideByZero), "row 0's failure");

            // Row 1: 'pb' is true, so the inner 'and' holds and the last divide is never reached. Row 2: the
            // last divide is reached and gives 2. Row 3: 'pa' is true, so the outer bracket is not reached.
            Assert.That(new[] { failures[1], failures[2], failures[3] }, Is.All.Zero);
            Assert.That(new[] { results[1], results[2], results[3] }, Is.EqualTo(new long[] { 1, 1, 1 }));
        });
    }

    [Test]
    public void Evaluate_OneRowAtATime_GivesTheFailuresTheWholeRunGives()
    {
        // More rows than a batch holds, a zero divisor on one row in seven.
        const int Rows = 300;
        var stock = Enumerable.Range(0, Rows).Select(row => (long)(row % 7) - 3).ToArray();
        var rule = Compiled.Rule("100 // w + w", Whole, Stock);
        var rows = new SampleRows(stock);
        var scratch = new long[rule.ScratchLength];
        var oneAtATime = new int[Rows];

        for (var row = 0; row < Rows; row++)
        {
            rule.Evaluate(ref rows, row, 1, scratch, new long[1], oneAtATime.AsSpan(row, 1));
        }

        var (_, failures) = Compiled.Run(rule, rows, Rows);
        Assert.Multiple(() =>
        {
            Assert.That(oneAtATime, Is.EqualTo(failures));
            Assert.That(failures.Count(failure => failure != 0), Is.EqualTo(43));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(4)]
    [TestCase(int.MaxValue)]
    public void FailureOf_ANumberThatIsNoFailureOfTheRule_IsRefused(int failure)
    {
        var rule = Compiled.Rule("100 // w", Whole, Stock);

        Assert.That(() => rule.FailureOf(failure), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private static IEnumerable<TestCaseData> OperationsThatCanFail()
    {
        // long: a result one step past the range, and the two ways a division has no result.
        yield return Case("wa + wb", Whole, Overflow, "Add", 23, WholeRow(long.MaxValue, 1));
        yield return Case("wa - wb", Whole, Overflow, "Subtract", 23, WholeRow(long.MinValue, 1));
        yield return Case("-wa", Whole, Overflow, "Negate", 20, WholeRow(long.MinValue));
        yield return Case("wa * wb", Whole, Overflow, "MultiplyLong", 23, WholeRow(long.MaxValue, 2));
        yield return Case("wa // wb", Whole, DivideByZero, "FloorDivideLong", 23, WholeRow(5, 0)).SetArgDisplayNames("wa // 0");
        yield return Case("wa // wb", Whole, Overflow, "FloorDivideLong", 23, WholeRow(long.MinValue, -1)).SetArgDisplayNames("lowest // -1");
        yield return Case("wa / wb", Fixed, DivideByZero, "Divide", 23, WholeRow(5, 0)).SetArgDisplayNames("wa / 0");
        yield return Case("wa / wb", Fixed, Overflow, "Divide", 23, WholeRow(long.MaxValue, 1)).SetArgDisplayNames("highest / 1");
        yield return Case("abs(wa)", Whole, Overflow, "Abs", 20, WholeRow(long.MinValue));
        yield return Case("clamp(wa, wb, wc)", Whole, OutOfDomain, "Clamp", 20, WholeRow(0, 2, 1));

        // Fixed64.
        yield return Case("fa + fb", Fixed, Overflow, "Add", 23, FixedRow(long.MaxValue, 1));
        yield return Case("fa - fb", Fixed, Overflow, "Subtract", 23, FixedRow(long.MinValue, 1));
        yield return Case("-fa", Fixed, Overflow, "Negate", 20, FixedRow(long.MinValue));
        yield return Case("fa * fb", Fixed, Overflow, "MultiplyFixed", 23, FixedRow(long.MaxValue, 2 * One));
        yield return Case("fa / fb", Fixed, DivideByZero, "Divide", 23, FixedRow(One, 0)).SetArgDisplayNames("fa / 0");
        yield return Case("fa / fb", Fixed, Overflow, "Divide", 23, FixedRow(long.MaxValue, 1)).SetArgDisplayNames("highest / one step");
        yield return Case("fa // fb", Fixed, DivideByZero, "FloorDivideFixed", 23, FixedRow(One, 0)).SetArgDisplayNames("fa // 0");
        yield return Case("fa // fb", Fixed, Overflow, "FloorDivideFixed", 23, FixedRow(long.MaxValue, 1)).SetArgDisplayNames("highest // one step");
        yield return Case("abs(fa)", Fixed, Overflow, "Abs", 20, FixedRow(long.MinValue));
        yield return Case("clamp(fa, fb, fc)", Fixed, OutOfDomain, "Clamp", 20, FixedRow(0, 2 * One, One));
        yield return Case("sqrt(fa)", Fixed, OutOfDomain, "Sqrt", 20, FixedRow(-1));
        yield return Case("exp(fa)", Fixed, Overflow, "Exp", 20, FixedRow(22 * One));
        yield return Case("log(fa)", Fixed, OutOfDomain, "Log", 20, FixedRow(0)).SetArgDisplayNames("log(0)");
        yield return Case("log(fa)", Fixed, OutOfDomain, "Log", 20, FixedRow(-One)).SetArgDisplayNames("log(-1)");
        yield return Case("pow(fa, fb)", Fixed, OutOfDomain, "Pow", 20, FixedRow(-One, One)).SetArgDisplayNames("pow(-1, 1)");
        yield return Case("pow(fa, fb)", Fixed, DivideByZero, "Pow", 20, FixedRow(0, -One)).SetArgDisplayNames("pow(0, -1)");
        yield return Case("pow(fa, fb)", Fixed, Overflow, "Pow", 20, FixedRow(2 * One, 31 * One)).SetArgDisplayNames("pow(2, 31)");
    }

    private static TestCaseData Case(
        string text, RuleValueType type, RuleFailureKind kind, string operation, int column, long[] failing) =>
        new TestCaseData(text, type, failing, kind, operation, column).SetArgDisplayNames($"{type} {text}");

    private static long[] WholeRow(long wa, long wb = 1, long wc = 1) => [One, One, One, wa, wb, wc];

    private static long[] FixedRow(long fa, long fb = One, long fc = One) => [fa, fb, fc, 1, 1, 1];
}
