// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A value's modifiers are combined every tick, so combining them allocates nothing: the caller's scratch
/// holds all the working space, whether the modifiers succeed or abandon rows.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ValueModifiersAllocationTests
{
    // More than one batch, and the last one not full.
    private const int Rows = 600;

    private const string Rate = "sample.output_rate";

    private const long One = 1L << 32;

    [Test]
    public void Combine_AddsAndMultipliesAfterWarmUp_AllocateNothing()
    {
        // The shape of the modifier-load scenario: adds and multiplies interleaved in the written order, each
        // reading columns, so the whole path of a tick's combining is measured.
        var modifiers = ModifiersOf(
            Modifier(RuleModifierKind.Add, "sample.base + sample.area", 10),
            Modifier(RuleModifierKind.Multiply, "sample.level_bonus", 11),
            Modifier(RuleModifierKind.Add, "sample.area * 2.0", 12),
            Modifier(RuleModifierKind.Multiply, "sample.base", 13));

        var allocated = Measure(modifiers, out var abandoned);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(abandoned, Is.Zero, "rows abandoned");
        });
    }

    // A modifier may fail on every row of every tick, so a failure costs no exception and no allocation
    // either, and neither does reading what failed.
    [Test]
    public void Combine_AModifierThatFailsOnTheRowsItReachesAfterWarmUp_AllocatesNothing()
    {
        // 'sample.level_bonus' is zero on every row, so the division fails wherever the multiply is reached.
        var modifiers = ModifiersOf(
            Modifier(RuleModifierKind.Add, "sample.base", 10),
            Modifier(RuleModifierKind.Multiply, "sample.area / sample.level_bonus", 11));

        var allocated = Measure(modifiers, out var abandoned);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(abandoned, Is.EqualTo(5 * Rows), "rows abandoned over the five runs, named as they came");
        });
    }

    // Gating runs a second rule per modifier per batch, so it has to work out of the same scratch as the
    // amount does: a condition true on some rows, one true on none, and an ungated modifier beside them.
    [Test]
    public void Combine_GatedModifiersAfterWarmUp_AllocateNothing()
    {
        // 'sample.debt' climbs from 5 to 35 over each seven rows, so the first gate takes some rows of every
        // batch and rejects the rest, and the second gate takes none, which leaves its amount unevaluated.
        var modifiers = ModifiersOf(
            Modifier(RuleModifierKind.Add, "sample.base + sample.area", 10, when: "sample.debt > 10"),
            Modifier(RuleModifierKind.Add, "sample.area", 11),
            Modifier(RuleModifierKind.Multiply, "sample.base", 12, when: "sample.debt > 1000"));

        var allocated = Measure(modifiers, out var abandoned);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(abandoned, Is.Zero, "rows abandoned");
        });
    }

    /// <summary>The bytes a tick of combining allocates after warm-up, and how many rows it abandoned.</summary>
    private static long Measure(ValueModifiers modifiers, out int abandoned)
    {
        var rows = Columns();
        var bases = Column(One / 4);
        var scratch = new ModifierScratch(modifiers);
        var results = new long[Rows];
        var failures = new ModifierFailure[Rows];
        var named = 0;

        var allocated = Allocation.Measure(warmUpRuns: 2, measuredRuns: 3, _ =>
        {
            modifiers.Combine(ref rows, 0, Rows, bases, scratch, results, failures);
            named += Named(modifiers, failures);
        });

        abandoned = named;
        return allocated;
    }

    private static int Named(ValueModifiers modifiers, ModifierFailure[] failures)
    {
        var named = 0;
        foreach (var failure in failures)
        {
            if (failure.Modifier != 0 && modifiers.FailureOf(failure).Operation.Length > 0)
            {
                named++;
            }
        }

        return named;
    }

    private static ValueModifiers ModifiersOf(params DefModifier[] modifiers) =>
        new CompiledRules([], [.. modifiers], [], SampleValues.Catalogue).ModifiersOf(Rate);

    private static DefModifier Modifier(RuleModifierKind kind, string value, int line, string? when = null)
    {
        var where = new RulePosition("base", "defs/sample.json", line, 1);
        Assert.That(RuleParser.TryParse(value, where, out var tree, out var error), Is.True, error?.Message);
        var syntax = new RuleModifierSyntax(Rate, where, kind, where, tree!) { When = Gate(when, where) };
        Assert.That(
            RuleChecker.TryCheckModifier(syntax, SampleValues.Catalogue, out var @checked, out var errors),
            Is.True,
            string.Join("; ", errors.Select(fault => fault.Message)));
        return new DefModifier(new NamespacedId("sample:ruled-001"), "modifiers[0]", where, RuleCompiler.Compile(@checked!));
    }

    private static RuleSyntax? Gate(string? when, RulePosition where)
    {
        if (when is null)
        {
            return null;
        }

        Assert.That(RuleParser.TryParse(when, where, out var tree, out var error), Is.True, error?.Message);
        return tree;
    }

    // One column for each value of SampleValues.Catalogue, in its order: 'sample.level_bonus' is zero on every
    // row, the rest climb with the row, so neither a sum nor a product is the same on two rows.
    private static SampleRows Columns() =>
        new(Column(One / 8), Column(One / 2), Column(0), Column(One), Column(One), Column(3), Column(5), Column(7), Column(1), Column(11), Column(13));

    private static long[] Column(long scale) => [.. Enumerable.Range(0, Rows).Select(row => ((row % 7) + 1) * scale)];
}
