// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Tests.Jobs;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The condition that gates a modifier (docs/formats/modifiers.md): it is read before the amount, and a row
/// it rejects contributes nothing at all to combining, not even a failure its amount would have had there.
/// </summary>
public class ModifierConditionTests
{
    private const string Rate = "sample.output_rate";

    private const string Stock = "sample.stock";

    private const long One = 1L << 32;

    private const int EightThreads = 8;

    // 'sample.closed' is true on the first and third row, so a modifier gated by it reaches those two.
    private static readonly long[] Closed = [1, 0, 1, 0];

    private static readonly long[] Debt = [0, 2, 0, 2];

    private static readonly long[] StockBases = [10, 20, 30, 40];

    [Test]
    public void Combine_AModifierGatedByACondition_ChangesTheRowsTheConditionAcceptsAndNoOther()
    {
        var gated = ModifiersOf(Stock, Modifier(Stock, RuleModifierKind.Add, "5", 10, when: "sample.closed"));
        var ungated = ModifiersOf(Stock, Modifier(Stock, RuleModifierKind.Add, "5", 10));

        var (withGate, failures) = Combine(gated, StockBases);
        var (without, _) = Combine(ungated, StockBases);

        Assert.Multiple(() =>
        {
            Assert.That(withGate, Is.EqualTo(new long[] { 15, 20, 35, 40 }), "only the rows 'sample.closed' holds");
            Assert.That(without, Is.EqualTo(new long[] { 15, 25, 35, 45 }), "every row, with no condition");
            Assert.That(failures, Is.All.EqualTo(default(ModifierFailure)), "a rejected row is no failure");
        });
    }

    // A multiply by a half takes one raw step to none, so a base left alone to the bit is the only way the
    // row can still hold its step.
    [Test]
    public void Combine_AConditionFalseOnEveryRow_LeavesEveryBaseUnchangedToTheBit()
    {
        var modifiers = ModifiersOf(Rate, Modifier(Rate, RuleModifierKind.Multiply, "0.5", 10, when: "sample.debt > 9"));

        var (results, failures) = Combine(modifiers, [1, One + 1, 3, One - 1]);

        Assert.Multiple(() =>
        {
            Assert.That(results, Is.EqualTo(new[] { 1L, One + 1, 3L, One - 1 }));
            Assert.That(failures, Is.All.EqualTo(default(ModifierFailure)));
        });
    }

    // The point of reading the condition first: a row the gate rejects is never asked what the amount would
    // have been there, so an amount with no result on that row abandons nothing.
    [Test]
    public void Combine_AConditionRejectingTheRowsItsAmountCannotBeEvaluatedOn_AbandonsNoRow()
    {
        var modifiers = ModifiersOf(
            Stock, Modifier(Stock, RuleModifierKind.Add, "100 // sample.debt", 10, when: "sample.debt > 0"));

        var (results, failures) = Combine(modifiers, StockBases);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.All.EqualTo(default(ModifierFailure)), "the division by zero was never reached");
            Assert.That(results, Is.EqualTo(new long[] { 10, 70, 30, 90 }), "the two rows with a debt took the add");
        });
    }

    // Nothing in the batch passes the gate, so the amount is never evaluated: the condition read its one
    // column and the amount read none.
    [Test]
    public void Combine_AConditionNoRowOfTheBatchPasses_DoesNotEvaluateTheAmountAtAll()
    {
        var modifiers = ModifiersOf(
            Stock, Modifier(Stock, RuleModifierKind.Add, "sample.minimum", 10, when: "sample.debt > 9"));
        var rows = Columns();
        var results = new long[StockBases.Length];
        var failures = new ModifierFailure[StockBases.Length];

        modifiers.Combine(ref rows, 0, StockBases.Length, StockBases, new ModifierScratch(modifiers), results, failures);

        Assert.Multiple(() =>
        {
            Assert.That(rows.ColumnsRead, Is.EqualTo(1), "the condition's column alone");
            Assert.That(results, Is.EqualTo(StockBases));
        });
    }

    // A condition that cannot be evaluated is a broken rule, not a rejection: the row is abandoned and the
    // failure names the operation inside the condition and the line the condition was written on.
    [Test]
    public void FailureOf_AModifierWhoseConditionCannotBeEvaluated_NamesTheOperationInTheCondition()
    {
        var modifiers = ModifiersOf(
            Stock, Modifier(Stock, RuleModifierKind.Add, "5", 10, when: "100 // sample.debt > 0", whenLine: 20));

        var (results, failures) = Combine(modifiers, StockBases);

        var failure = modifiers.FailureOf(failures[0]);
        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Modifier, Is.EqualTo(1), "the first modifier, counted from one");
            Assert.That(failures[0].InCondition, Is.True);
            Assert.That(failure.Kind, Is.EqualTo(RuleFailureKind.DivideByZero));
            Assert.That(failure.Position.Line, Is.EqualTo(20), "the line the condition was written on");
            Assert.That(failures[1], Is.EqualTo(default(ModifierFailure)), "the row with a debt is unaffected");
            Assert.That(results[1], Is.EqualTo(25));
        });
    }

    // Once a condition has abandoned a row, every modifier after it leaves that row alone, as an amount that
    // fails already does.
    [Test]
    public void Combine_ARowAConditionAbandoned_IsNotTouchedByTheNextModifier()
    {
        var modifiers = ModifiersOf(
            Stock,
            Modifier(Stock, RuleModifierKind.Add, "5", 10, when: "100 // sample.debt > 0"),
            Modifier(Stock, RuleModifierKind.Add, "7", 11));

        var (results, failures) = Combine(modifiers, StockBases);

        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Modifier, Is.EqualTo(1), "the condition that failed, not the add after it");
            Assert.That(results[0], Is.EqualTo(StockBases[0]), "the base, left where the first modifier stopped");
            Assert.That(results[1], Is.EqualTo(32), "the other row took both adds");
        });
    }

    // Combining is a pure function of the rows and the modifier list, so eight threads each combining the
    // same rows with a working space of their own give what one thread gives, to the bit.
    [Test]
    public void Combine_EightThreadsCombiningGatedModifiers_GiveWhatOneThreadGives()
    {
        var modifiers = ModifiersOf(
            Stock,
            Modifier(Stock, RuleModifierKind.Add, "sample.minimum", 10, when: "sample.closed"),
            Modifier(Stock, RuleModifierKind.Add, "100 // sample.debt", 11, when: "sample.debt > 0"));
        var alone = Fold(Combine(modifiers, StockBases));
        var folded = new long[EightThreads];

        CallerThreads.RunEachOnItsOwn(EightThreads, thread => folded[thread] = Fold(Combine(modifiers, StockBases)));

        Assert.That(folded, Is.All.EqualTo(alone));
    }

    // The gate survives the load a mod goes through: a condition written in a def file gates the modifier the
    // same def file wrote, and a row the condition rejects keeps its base.
    [Test]
    public void ModifiersOf_AModifierADefFileGated_GatesItOverTheRowsTheConditionAccepts()
    {
        using var folder = TestFolder.Create();
        folder.Write($"base/{PackManifest.FileName}", BaseManifest);
        folder.Write("base/defs/a.json", $"[{GatedDef}]");
        using var packs = PackSet.Open([folder.PathOf("base")]);

        var load = ContentLoad.Of(packs, Rules.Registered(), SampleValues.Catalogue);

        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        var modifiers = load.Rules.ModifiersOf(Stock);
        var (results, failures) = Combine(modifiers, StockBases);
        Assert.Multiple(() =>
        {
            Assert.That(modifiers.InOrder, Has.Length.EqualTo(1));
            Assert.That(results, Is.EqualTo(new long[] { 15, 20, 35, 40 }), "only the rows 'sample.closed' holds");
            Assert.That(failures, Is.All.EqualTo(default(ModifierFailure)));
        });
    }

    private static (long[] Results, ModifierFailure[] Failures) Combine(ValueModifiers modifiers, long[] bases)
    {
        var rows = Columns();
        var results = new long[bases.Length];
        var failures = new ModifierFailure[bases.Length];
        modifiers.Combine(ref rows, 0, bases.Length, bases, new ModifierScratch(modifiers), results, failures);
        return (results, failures);
    }

    /// <summary>The results and the failures of one run as one number, so two runs can be compared at once.</summary>
    private static long Fold((long[] Results, ModifierFailure[] Failures) run)
    {
        var folded = 0L;
        for (var row = 0; row < run.Results.Length; row++)
        {
            folded = (folded * 31) + run.Results[row] + run.Failures[row].Modifier;
        }

        return folded;
    }

    // One column for each value of SampleValues.Catalogue, in its order. Only 'sample.closed', 'sample.debt'
    // and 'sample.minimum' are read here; the rest are a row of zeroes.
    private static SampleRows Columns() =>
        new(Zeroes(), Zeroes(), Zeroes(), Zeroes(), Zeroes(), StockBases, Debt, [4, 5, 5, 4], Closed, Zeroes(), Zeroes());

    private static long[] Zeroes() => new long[Closed.Length];

    private static ValueModifiers ModifiersOf(string value, params DefModifier[] modifiers) =>
        new CompiledRules([], [.. modifiers], [], SampleValues.Catalogue).ModifiersOf(value);

    private static DefModifier Modifier(
        string target, RuleModifierKind kind, string value, int line, string? when = null, int whenLine = 0)
    {
        var where = new RulePosition("base", "defs/sample.json", line, 1);
        Assert.That(RuleParser.TryParse(value, where, out var tree, out var error), Is.True, error?.Message);
        var syntax = new RuleModifierSyntax(target, where, kind, where, tree!) { When = Gate(when, whenLine == 0 ? line : whenLine) };
        Assert.That(
            RuleChecker.TryCheckModifier(syntax, SampleValues.Catalogue, out var @checked, out var errors),
            Is.True,
            string.Join("; ", errors.Select(fault => fault.Message)));
        return new DefModifier(new NamespacedId("sample:ruled-001"), "modifiers[0]", where, RuleCompiler.Compile(@checked!));
    }

    private static RuleSyntax? Gate(string? when, int line)
    {
        if (when is null)
        {
            return null;
        }

        var where = new RulePosition("base", "defs/sample.json", line, 1);
        Assert.That(RuleParser.TryParse(when, where, out var tree, out var error), Is.True, error?.Message);
        return tree;
    }

    private const string BaseManifest = """
        {
          "id": "base",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        """;

    private static string GatedDef => $$"""
        {
          "type": "sample:ruled",
          "id": "sample:ruled-001",
          "base": 2.5,
          "minimum": 4,
          "closed": false,
          "label": "a thing",
          "modifiers": [{ "target": "{{Stock}}", "kind": "add", "value": "5", "when": "sample.closed" }]
        }
        """;
}
