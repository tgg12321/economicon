// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Combining the modifiers of one registered value: the base with every add, then every multiply, each kind
/// in the order the packs, files and lines were loaded in, whatever the thread the combining runs on.
/// </summary>
public class ValueModifiersTests
{
    private const string Rate = "sample.output_rate";

    private const string Stock = "sample.stock";

    private const long One = 1L << 32;

    // Two rows of base values: one Fixed64 column and one whole-number column, as a store hands them over.
    private static readonly long[] RateBases = [2 * One, One / 2];

    private static readonly long[] StockBases = [10, -4];

    [Test]
    public void Combine_NoModifierAtAll_GivesEveryRowItsBase()
    {
        var modifiers = ModifiersOf(Rate);

        var (results, failures) = Combine(modifiers, RateBases);

        Assert.Multiple(() =>
        {
            Assert.That(results, Is.EqualTo(RateBases));
            Assert.That(failures, Is.All.EqualTo(default(ModifierFailure)));
        });
    }

    // (base + 0.25 + 1.5) × 2 × 0.5, which is the base plus 1.75 for these two rows.
    [Test]
    public void Combine_AddsAndMultiplies_GivesTheBaseWithTheAddsThenTheMultiplies()
    {
        var modifiers = ModifiersOf(
            Rate,
            Modifier(Rate, RuleModifierKind.Add, "0.25", 10),
            Modifier(Rate, RuleModifierKind.Multiply, "2.0", 11),
            Modifier(Rate, RuleModifierKind.Add, "1.5", 12),
            Modifier(Rate, RuleModifierKind.Multiply, "0.5", 13));

        var (results, _) = Combine(modifiers, RateBases);

        Assert.That(results, Is.EqualTo(new[] { (2 * One) + (7 * One / 4), (One / 2) + (7 * One / 4) }));
    }

    // Written multiply, add, the adds still come first: (base + 1) × 2, not base × 2 + 1.
    [Test]
    public void Combine_AMultiplyWrittenBeforeAnAdd_StillTakesTheAddFirst()
    {
        var modifiers = ModifiersOf(
            Rate,
            Modifier(Rate, RuleModifierKind.Multiply, "2.0", 10),
            Modifier(Rate, RuleModifierKind.Add, "1.0", 11));

        var (results, _) = Combine(modifiers, RateBases);

        Assert.That(results, Is.EqualTo(new[] { 6 * One, 3 * One }));
    }

    // A product of three steps halved rounds to two steps, and a step halved rounds to none: taking the
    // multiplies the other way round would give 0 and not 2. The order is the loaded one, so the result is
    // the same on every machine and at every thread count.
    [Test]
    public void Combine_MultipliesWhoseOrderChangesTheRounding_TakesThemInTheOrderTheyWereLoaded()
    {
        var threeThenAHalf = ModifiersOf(
            Rate,
            Modifier(Rate, RuleModifierKind.Multiply, "3.0", 10),
            Modifier(Rate, RuleModifierKind.Multiply, "0.5", 11));
        var aHalfThenThree = ModifiersOf(
            Rate,
            Modifier(Rate, RuleModifierKind.Multiply, "0.5", 10),
            Modifier(Rate, RuleModifierKind.Multiply, "3.0", 11));

        var (up, _) = Combine(threeThenAHalf, [1, 1]);
        var (down, _) = Combine(aHalfThenThree, [1, 1]);

        Assert.Multiple(() =>
        {
            Assert.That(up, Is.EqualTo(new long[] { 2, 2 }), "three steps halved, rounded to the even step");
            Assert.That(down, Is.EqualTo(new long[] { 0, 0 }), "a step halved is no step at all");
        });
    }

    [Test]
    public void Combine_MoreRowsThanOneBatch_CombinesEveryRow()
    {
        var modifiers = ModifiersOf(Stock, Modifier(Stock, RuleModifierKind.Add, "1", 10));
        var bases = Enumerable.Range(0, 1_000).Select(row => (long)row).ToArray();

        var (results, failures) = Combine(modifiers, bases);

        Assert.Multiple(() =>
        {
            Assert.That(results, Is.EqualTo(bases.Select(each => each + 1)));
            Assert.That(failures, Is.All.EqualTo(default(ModifierFailure)));
        });
    }

    // The whole-number column holds long.MaxValue on one row, so adding to it leaves the range.
    [Test]
    public void Combine_AnAddThatLeavesTheRange_AbandonsThatRowAndNoOther()
    {
        var modifiers = ModifiersOf(Stock, Modifier(Stock, RuleModifierKind.Add, "1", 10));

        var (results, failures) = Combine(modifiers, [long.MaxValue, 7]);

        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Modifier, Is.EqualTo(1), "the first modifier, counted from one");
            Assert.That(failures[1], Is.EqualTo(default(ModifierFailure)));
            Assert.That(results[1], Is.EqualTo(8));
        });
    }

    [Test]
    public void FailureOf_AnAddThatLeftTheRange_NamesTheKindAndWhereTheModifierWasWritten()
    {
        var modifiers = ModifiersOf(Stock, Modifier(Stock, RuleModifierKind.Add, "1", 10));

        var (_, failures) = Combine(modifiers, [long.MaxValue, 7]);

        var failure = modifiers.FailureOf(failures[0]);
        Assert.Multiple(() =>
        {
            Assert.That(failure.Kind, Is.EqualTo(RuleFailureKind.Overflow));
            Assert.That(failure.Operation, Is.EqualTo("Add"));
            Assert.That(failure.Position, Is.EqualTo(new RulePosition("base", "defs/sample.json", 10, 1)));
        });
    }

    // A modifier whose own value rule has no result on a row: the row is abandoned and the failure names
    // that modifier and the operation inside its rule.
    [Test]
    public void FailureOf_AModifierWhoseValueRuleFails_NamesTheModifierAndTheOperationInIt()
    {
        var modifiers = ModifiersOf(
            Stock,
            Modifier(Stock, RuleModifierKind.Add, "1", 10),
            Modifier(Stock, RuleModifierKind.Add, "1 // 0", 11));

        var (_, failures) = Combine(modifiers, StockBases);

        var failure = modifiers.FailureOf(failures[0]);
        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Modifier, Is.EqualTo(2), "the second modifier");
            Assert.That(failure.Kind, Is.EqualTo(RuleFailureKind.DivideByZero));
            Assert.That(failure.Position.Line, Is.EqualTo(11));
        });
    }

    // Once a row has been abandoned, no later modifier changes its result, so the failure a caller reads is
    // the first one.
    [Test]
    public void Combine_ARowAbandonedByOneModifier_IsNotTouchedByTheNext()
    {
        var modifiers = ModifiersOf(
            Stock,
            Modifier(Stock, RuleModifierKind.Add, "1 // 0", 10),
            Modifier(Stock, RuleModifierKind.Add, "5", 11));

        var (results, failures) = Combine(modifiers, StockBases);

        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Modifier, Is.EqualTo(1));
            Assert.That(results[0], Is.EqualTo(StockBases[0]), "the base, left where the first modifier stopped");
        });
    }

    [Test]
    public void ModifiersOf_AValueNothingModifies_HasNoModifierAndGivesTheBase()
    {
        var rules = Rules(Modifier(Stock, RuleModifierKind.Add, "1", 10));

        var modifiers = rules.ModifiersOf(Rate);

        Assert.That(modifiers.InOrder, Is.Empty);
    }

    [Test]
    public void ModifiersOf_ModifiersOfSeveralValues_KeepsEachValueItsOwn()
    {
        var rules = Rules(
            Modifier(Stock, RuleModifierKind.Add, "1", 10),
            Modifier(Rate, RuleModifierKind.Multiply, "2.0", 11),
            Modifier(Stock, RuleModifierKind.Add, "2", 12));

        Assert.Multiple(() =>
        {
            Assert.That(Lines(rules.ModifiersOf(Stock)), Is.EqualTo("10,12"));
            Assert.That(Lines(rules.ModifiersOf(Rate)), Is.EqualTo("11"));
            Assert.That(rules.ModifiersOf(Stock).Value.Name, Is.EqualTo(Stock));
        });
    }

    [Test]
    public void ModifiersOf_AValueTheLoadDidNotRegister_IsRefused()
    {
        var rules = Rules(Modifier(Stock, RuleModifierKind.Add, "1", 10));

        Assert.That(() => rules.ModifiersOf("sample.nothing"), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    private static (long[] Results, ModifierFailure[] Failures) Combine(ValueModifiers modifiers, long[] bases)
    {
        var rows = new SampleRows();
        var results = new long[bases.Length];
        var failures = new ModifierFailure[bases.Length];
        modifiers.Combine(ref rows, 0, bases.Length, bases, new ModifierScratch(modifiers), results, failures);
        return (results, failures);
    }

    /// <summary>The modifiers of one value, as a load that compiled <paramref name="modifiers"/> holds them.</summary>
    private static string Lines(ValueModifiers modifiers) =>
        string.Join(',', modifiers.InOrder.Select(each => each.Where.Line));

    private static ValueModifiers ModifiersOf(string value, params DefModifier[] modifiers) =>
        Rules(modifiers).ModifiersOf(value);

    private static CompiledRules Rules(params DefModifier[] modifiers) =>
        new([], [.. modifiers], [], SampleValues.Catalogue);

    private static DefModifier Modifier(string target, RuleModifierKind kind, string value, int line)
    {
        var where = new RulePosition("base", "defs/sample.json", line, 1);
        Assert.That(RuleParser.TryParse(value, where, out var tree, out var error), Is.True, error?.Message);
        var syntax = new RuleModifierSyntax(target, where, kind, where, tree!);
        Assert.That(
            RuleChecker.TryCheckModifier(syntax, SampleValues.Catalogue, out var @checked, out var errors),
            Is.True,
            string.Join("; ", errors.Select(fault => fault.Message)));
        return new DefModifier(new NamespacedId("sample:ruled-001"), "modifiers[0]", where, RuleCompiler.Compile(@checked!));
    }
}
