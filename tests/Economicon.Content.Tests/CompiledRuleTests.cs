// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A compiled rule gives, for every row, the bits the same computation gives written directly with
/// <see cref="Fixed64"/>'s operators and <see cref="DMath"/>. A <c>Fixed64</c> comes out as its raw steps and
/// a <c>bool</c> as 0 or 1.
/// </summary>
public class CompiledRuleTests
{
    private const RuleValueType Fixed = RuleValueType.Fixed64;
    private const RuleValueType Whole = RuleValueType.Whole;
    private const RuleValueType Bool = RuleValueType.Bool;

    // Half the smallest stack a thread is given on the platforms the engine runs on (see RuleCheckerTests).
    private const int SmallStackBytes = 128 * 1024;

    private static readonly RuleValueCatalogue Stock = new([new RuleValue("w", Whole) { Readable = true }]);

    private static readonly RuleValueCatalogue StockBehindAGate = new(
    [
        new RuleValue("p", Bool) { Readable = true },
        new RuleValue("w", Whole) { Readable = true },
    ]);

    [TestCaseSource(nameof(OperatorsAndFunctions))]
    public void Evaluate_AnOperatorOrAFunction_GivesTheBitsOfTheSameComputationWrittenDirectly(
        string text, RuleValueType type, Func<int, long> direct)
    {
        var results = Compiled.OverTheSampleRows(text, type);

        Assert.That(results, Is.EqualTo(Enumerable.Range(0, SampleRows.Count).Select(direct)));
    }

    [TestCase("42", Whole, 42)]
    [TestCase("-7", Whole, -7)]
    [TestCase("-9223372036854775808", Whole, long.MinValue)]
    [TestCase("true", Bool, 1)]
    [TestCase("false", Bool, 0)]
    public void Evaluate_ARuleThatIsOneLiteral_GivesItForEveryRow(string text, RuleValueType type, long expected)
    {
        var results = Compiled.OverTheSampleRows(text, type);

        Assert.That(results, Is.All.EqualTo(expected));
    }

    [Test]
    public void Evaluate_ARuleThatIsOneReference_GivesTheValueOfEachRow()
    {
        var results = Compiled.OverTheSampleRows("wa", Whole);

        Assert.That(results, Is.EqualTo(new long[] { -7, 0, 13, 1_000_000, -123_456_789, 42 }));
    }

    // T1: 'and' and 'or' stop early, left to right, so a rule can guard an operation that would fail.
    [TestCase("w == 0 or 10 // w > 3", new long[] { 1, 1, 0, 1 })]
    [TestCase("w != 0 and 10 // w > 3", new long[] { 0, 1, 0, 0 })]
    [TestCase("not (w != 0 and 10 // w > 3)", new long[] { 1, 0, 1, 1 })]
    [TestCase("w == 0 or 10 / w > 3.0", new long[] { 1, 1, 0, 1 })]
    public void Evaluate_ASideThatStoppingEarlyNeverReaches_DoesNotFailTheRow(string text, long[] expected)
    {
        var rule = Compiled.Rule(text, Bool, Stock);

        var results = Compiled.Evaluate(rule, new SampleRows([0, 2, 5, 0]), 4);

        Assert.That(results, Is.EqualTo(expected));
    }

    [Test]
    public void Evaluate_AGuardInsideASideThatIsNotReached_DoesNotReachItsOwnSideEither()
    {
        // Row 0: 'p' is true, so nothing right of 'or' is reached, though the inner guard 'w >= 0' holds.
        var rule = Compiled.Rule("p or (w >= 0 and 10 // w > 3)", Bool, StockBehindAGate);

        var results = Compiled.Evaluate(rule, new SampleRows([1, 0, 0, 1], [0, 2, 5, 5]), 4);

        Assert.That(results, Is.EqualTo(new long[] { 1, 1, 0, 1 }));
    }


    [Test]
    public void Evaluate_MoreRowsThanABatchHolds_GivesEveryRowItsOwnResult()
    {
        const int Rows = 1000;
        var stock = Enumerable.Range(0, Rows).Select(row => (long)row - 500).ToArray();
        var rule = Compiled.Rule("w * w - 3 > 100 or w == 7", Bool, Stock);

        var results = Compiled.Evaluate(rule, new SampleRows(stock), Rows);

        Assert.That(results, Is.EqualTo(stock.Select(w => (w * w) - 3 > 100 || w == 7 ? 1L : 0L)));
    }

    [Test]
    public void Evaluate_OneRowAtATime_GivesWhatTheWholeRunGives()
    {
        const int Rows = 300;
        var stock = Enumerable.Range(0, Rows).Select(row => (long)(row % 7) - 3).ToArray();
        var rule = Compiled.Rule("w == 0 or 100 // w + w > 30", Bool, Stock);
        var rows = new SampleRows(stock);
        var scratch = new long[rule.ScratchLength];
        var oneAtATime = new long[Rows];

        for (var row = 0; row < Rows; row++)
        {
            rule.Evaluate(ref rows, row, 1, scratch, oneAtATime.AsSpan(row, 1), new int[1]);
        }

        Assert.That(oneAtATime, Is.EqualTo(Compiled.Evaluate(rule, rows, Rows)));
    }

    [Test]
    public void Evaluate_ARunThatStartsPastTheFirstRow_ReadsItsOwnRows()
    {
        var rule = Compiled.Rule("wa + wb", Whole, SampleRows.Catalogue);
        var rows = SampleRows.OfTheCatalogue;
        var results = new long[2];

        rule.Evaluate(ref rows, 2, 2, new long[rule.ScratchLength], results, new int[2]);

        Assert.That(results, Is.EqualTo(new long[] { 13 + 5, 1_000_000 + 1 }));
    }

    [Test]
    public void Evaluate_WhateverTheScratchAndTheFailuresHeldBefore_GivesTheSameResultsAndNoFailure()
    {
        var rule = Compiled.Rule("wb == 2 or 10 // (wb - 2) + wa * 3 > 0", Bool, SampleRows.Catalogue);
        var rows = SampleRows.OfTheCatalogue;
        var scratch = new long[rule.ScratchLength];
        Array.Fill(scratch, 0x5555_5555_5555_5555);
        var results = new long[SampleRows.Count];
        var failures = new int[SampleRows.Count];
        Array.Fill(failures, 7);

        rule.Evaluate(ref rows, 0, SampleRows.Count, scratch, results, failures);

        Assert.Multiple(() =>
        {
            Assert.That(results, Is.EqualTo(Compiled.Evaluate(rule, rows, SampleRows.Count)));
            Assert.That(failures, Is.All.Zero);
        });
    }

    [TestCase(-1, 0, 0, 0, "count")]
    [TestCase(6, -1, 0, 0, "scratch")]
    [TestCase(6, 0, -1, 0, "results")]
    [TestCase(6, 0, 0, -1, "failures")]
    public void Evaluate_ARunItsBuffersCannotHold_IsRefusedBeforeAnythingIsEvaluated(
        int count, int scratchShortBy, int resultsShortBy, int failuresShortBy, string parameter)
    {
        var rule = Compiled.Rule("wa + wb", Whole, SampleRows.Catalogue);
        var rows = SampleRows.OfTheCatalogue;
        var scratch = new long[rule.ScratchLength + scratchShortBy];
        var results = new long[SampleRows.Count + resultsShortBy];
        var failures = new int[SampleRows.Count + failuresShortBy];

        Assert.That(
            () => rule.Evaluate(ref rows, 0, count, scratch, results, failures),
            Throws.InstanceOf<ArgumentException>().With.Property("ParamName").EqualTo(parameter));
        Assert.That(rows.ColumnsRead, Is.Zero);
    }

    [Test]
    public void Evaluate_AValueAccessThatHandsBackTheWrongNumberOfRows_IsRefused()
    {
        var rule = Compiled.Rule("wa + wb", Whole, SampleRows.Catalogue);
        var rows = default(ShortColumns);

        Assert.That(
            () => rule.Evaluate(ref rows, 0, 4, new long[rule.ScratchLength], new long[4], new int[4]),
            Throws.InvalidOperationException.With.Message.Contains("'wa'").And.Message.Contains("3 rows"));
    }

    [TestCase(new int[] { 0 })]
    [TestCase(new int[] { 0, 0 })]
    [TestCase(new int[] { 0, 0, 0 })]
    public void Evaluate_AnUnknownOperation_IsRefused(int[] operands)
    {
        const RuleOperation UnknownOperation = (RuleOperation)int.MaxValue;
        var rule = new CompiledRule(
            Whole, [new RuleStep(UnknownOperation, 1, [.. operands], Compiled.Start)],
            [0], [], [], 1, 0);

        Assert.That(
            () => Compiled.Evaluate(rule, SampleRows.OfTheCatalogue, 1),
            Throws.InvalidOperationException.With.Message.Contains("2147483647"));
    }

    [TestCase(new int[] { })]
    [TestCase(new int[] { 0, 0, 0, 0 })]
    public void Evaluate_AnUnsupportedOperandCount_IsRefused(int[] operands)
    {
        var rule = new CompiledRule(
            Whole, [new RuleStep(RuleOperation.Clamp, 1, [.. operands], Compiled.Start)],
            [0], [], [], 1, 0);

        Assert.That(
            () => Compiled.Evaluate(rule, SampleRows.OfTheCatalogue, 1),
            Throws.InvalidOperationException.With.Message.Contains("Clamp"));
    }

    // A rule is untrusted text, and '1+1+...' is a tree as tall as the text is long: 512 operands in a
    // rule of the longest length. Compiling it must not depend on the stack (see RuleCheckerTests).
    [Test]
    public void Compile_TheTallestTreeTheParserAllows_FitsInTheSmallestStackAThreadGetsAndAddsUp()
    {
        var rule = Compiled.Check(string.Join("+", Enumerable.Repeat("1", 512)), Whole, Stock);
        var results = Array.Empty<long>();

        var thread = new Thread(() => results = Compiled.Evaluate(RuleCompiler.Compile(rule), new SampleRows([0, 0]), 2), SmallStackBytes);
        thread.Start();
        thread.Join();

        Assert.That(results, Is.EqualTo(new long[] { 512, 512 }));
    }

    [Test]
    public void Compile_TheDeepestRuleTheParserAllows_GuardsEverySideInsideTheOnesAroundIt()
    {
        // 31 levels, each a division guarded by the 'and' before it and holding the next level in its own
        // right side: a guard inside a guard, 31 deep. The row where 'w' is zero reaches none of them.
        const int Levels = RuleParser.MaxDepth - 1;
        var text = string.Concat(Enumerable.Repeat("w != 0 and 10 // w > 0 and (", Levels)) + "true" + new string(')', Levels);
        var rule = Compiled.Check(text, Bool, Stock);
        var results = Array.Empty<long>();

        var thread = new Thread(() => results = Compiled.Evaluate(RuleCompiler.Compile(rule), new SampleRows([0, 5]), 2), SmallStackBytes);
        thread.Start();
        thread.Join();

        Assert.That(results, Is.EqualTo(new long[] { 0, 1 }));
    }

    [Test]
    public void Compile_ARule_KeepsItsResultType()
    {
        var rule = Compiled.Rule("fa * fb", Fixed, SampleRows.Catalogue);

        Assert.That(rule.Type, Is.EqualTo(Fixed));
    }

    // T8: a number with a fraction is converted by the exact decimal parser a def field's number goes
    // through, so the same text in a rule and in a field is the same bits. A rule allows leading zeros and a
    // def field does not, so that case names the field text the same number is written with there.
    [TestCase("0.1", "0.1")]
    [TestCase("0.5", "0.5")]
    [TestCase("-0.1", "-0.1")]
    [TestCase("2147483647.9999999997671693563461303710937", "2147483647.9999999997671693563461303710937")]
    [TestCase("-2147483648.0", "-2147483648.0")]
    [TestCase("007.5", "7.5")]
    public void Evaluate_ANumberWithAFraction_GivesTheBitsTheExactDecimalParserGivesADefField(
        string written, string asAFieldWritesIt)
    {
        Assert.That(NumberText.TryParseFixed64(asAFieldWritesIt, out var field, out _), Is.True, "the field");

        var results = Compiled.OverTheSampleRows(written, Fixed);

        Assert.That(results, Is.All.EqualTo(field.Raw));
    }

    private static IEnumerable<TestCaseData> OperatorsAndFunctions()
    {
        // Fixed64's operators.
        yield return Case("fa + fb", Fixed, row => (SampleRows.Fa(row) + SampleRows.Fb(row)).Raw);
        yield return Case("fa - fb", Fixed, row => (SampleRows.Fa(row) - SampleRows.Fb(row)).Raw);
        yield return Case("fa * fb", Fixed, row => (SampleRows.Fa(row) * SampleRows.Fb(row)).Raw);
        yield return Case("fa / fb", Fixed, row => (SampleRows.Fa(row) / SampleRows.Fb(row)).Raw);
        yield return Case("fa // fb", Fixed, row => DMath.FloorDivide(SampleRows.Fa(row), SampleRows.Fb(row)).Raw);
        yield return Case("-fa", Fixed, row => (-SampleRows.Fa(row)).Raw);
        yield return Case("fa < fc", Bool, row => Bit(SampleRows.Fa(row) < SampleRows.Fc(row)));
        yield return Case("fa <= fc", Bool, row => Bit(SampleRows.Fa(row) <= SampleRows.Fc(row)));
        yield return Case("fa > fc", Bool, row => Bit(SampleRows.Fa(row) > SampleRows.Fc(row)));
        yield return Case("fa >= fc", Bool, row => Bit(SampleRows.Fa(row) >= SampleRows.Fc(row)));
        yield return Case("fa == fc", Bool, row => Bit(SampleRows.Fa(row) == SampleRows.Fc(row)));
        yield return Case("fa != fc", Bool, row => Bit(SampleRows.Fa(row) != SampleRows.Fc(row)));

        // long: DMath's checked forms. '/' gives the Fixed64 quotient, as the two converted to Fixed64 and
        // divided give it, and '//' rounds down (questions.md A5, reversed 2026-12-10).
        yield return Case("wa + wb", Whole, row => DMath.Add(SampleRows.Wa(row), SampleRows.Wb(row)));
        yield return Case("wa - wb", Whole, row => DMath.Subtract(SampleRows.Wa(row), SampleRows.Wb(row)));
        yield return Case("wa * wb", Whole, row => DMath.Multiply(SampleRows.Wa(row), SampleRows.Wb(row)));
        yield return Case("wa / wb", Fixed, row => ((Fixed64)SampleRows.Wa(row) / (Fixed64)SampleRows.Wb(row)).Raw);
        yield return Case("wa // wb", Whole, row => DMath.FloorDivide(SampleRows.Wa(row), SampleRows.Wb(row)));
        yield return Case("-wa", Whole, row => DMath.Subtract(0, SampleRows.Wa(row)));
        yield return Case("wa < wb", Bool, row => Bit(SampleRows.Wa(row) < SampleRows.Wb(row)));
        yield return Case("wa <= wb", Bool, row => Bit(SampleRows.Wa(row) <= SampleRows.Wb(row)));
        yield return Case("wa > wb", Bool, row => Bit(SampleRows.Wa(row) > SampleRows.Wb(row)));
        yield return Case("wa >= wb", Bool, row => Bit(SampleRows.Wa(row) >= SampleRows.Wb(row)));
        yield return Case("wa == wb + 8", Bool, row => Bit(SampleRows.Wa(row) == SampleRows.Wb(row) + 8));
        yield return Case("wa != wb + 8", Bool, row => Bit(SampleRows.Wa(row) != SampleRows.Wb(row) + 8));

        // bool.
        yield return Case("pa == pb", Bool, row => Bit(SampleRows.Pa(row) == SampleRows.Pb(row)));
        yield return Case("pa != pb", Bool, row => Bit(SampleRows.Pa(row) != SampleRows.Pb(row)));
        yield return Case("pa and pb", Bool, row => Bit(SampleRows.Pa(row) && SampleRows.Pb(row)));
        yield return Case("pa or pb", Bool, row => Bit(SampleRows.Pa(row) || SampleRows.Pb(row)));
        yield return Case("not pa", Bool, row => Bit(!SampleRows.Pa(row)));

        // The functions: every DMath overload the checker accepts.
        yield return Case("abs(wa)", Whole, row => DMath.Abs(SampleRows.Wa(row)));
        yield return Case("abs(fa)", Fixed, row => DMath.Abs(SampleRows.Fa(row)).Raw);
        yield return Case("sign(wa)", Whole, row => DMath.Sign(SampleRows.Wa(row)));
        yield return Case("sign(fa)", Whole, row => DMath.Sign(SampleRows.Fa(row)));
        yield return Case("min(wa, wb)", Whole, row => DMath.Min(SampleRows.Wa(row), SampleRows.Wb(row)));
        yield return Case("min(fa, fb)", Fixed, row => DMath.Min(SampleRows.Fa(row), SampleRows.Fb(row)).Raw);
        yield return Case("max(wa, wb)", Whole, row => DMath.Max(SampleRows.Wa(row), SampleRows.Wb(row)));
        yield return Case("max(fa, fb)", Fixed, row => DMath.Max(SampleRows.Fa(row), SampleRows.Fb(row)).Raw);
        yield return Case("clamp(wa, wb, 100)", Whole, row => DMath.Clamp(SampleRows.Wa(row), SampleRows.Wb(row), 100));
        yield return Case(
            "clamp(fa, fc, fb)", Fixed, row => DMath.Clamp(SampleRows.Fa(row), SampleRows.Fc(row), SampleRows.Fb(row)).Raw);
        yield return Case("floor(fa)", Whole, row => DMath.Floor(SampleRows.Fa(row)));
        yield return Case("ceiling(fa)", Whole, row => DMath.Ceiling(SampleRows.Fa(row)));
        yield return Case("round(fa)", Whole, row => DMath.Round(SampleRows.Fa(row)));
        yield return Case("truncate(fa)", Whole, row => DMath.Truncate(SampleRows.Fa(row)));
        yield return Case("sqrt(fb)", Fixed, row => DMath.Sqrt(SampleRows.Fb(row)).Raw);
        yield return Case("exp(fc)", Fixed, row => DMath.Exp(SampleRows.Fc(row)).Raw);
        yield return Case("log(fb)", Fixed, row => DMath.Log(SampleRows.Fb(row)).Raw);
        yield return Case("pow(fb, fc)", Fixed, row => DMath.Pow(SampleRows.Fb(row), SampleRows.Fc(row)).Raw);

        // Operations inside one another, each feeding the next.
        yield return Case(
            "clamp(fa * (fb + fc) - fc * fb, fc, fb) + max(fa, fb)",
            Fixed,
            row => (DMath.Clamp(
                (SampleRows.Fa(row) * (SampleRows.Fb(row) + SampleRows.Fc(row))) - (SampleRows.Fc(row) * SampleRows.Fb(row)),
                SampleRows.Fc(row),
                SampleRows.Fb(row)) + DMath.Max(SampleRows.Fa(row), SampleRows.Fb(row))).Raw);
        yield return Case(
            "wa > 0 and fa < fb and (not pa or wb >= wa)",
            Bool,
            row => Bit(
                SampleRows.Wa(row) > 0
                && SampleRows.Fa(row) < SampleRows.Fb(row)
                && (!SampleRows.Pa(row) || SampleRows.Wb(row) >= SampleRows.Wa(row))));
    }

    private static TestCaseData Case(string text, RuleValueType type, Func<int, long> direct) =>
        new TestCaseData(text, type, direct).SetArgDisplayNames(text);

    private static long Bit(bool value) => value ? 1 : 0;

    /// <summary>A value access that hands back one row fewer than it was asked for.</summary>
    private struct ShortColumns : IRuleValues
    {
        private static readonly long[] Rows = new long[8];

        public readonly ReadOnlySpan<long> Column(int value, int firstRow, int count) => Rows.AsSpan(firstRow, count - 1);
    }
}
