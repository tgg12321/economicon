// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A value's effects are applied every tick, so applying them allocates nothing: the caller's scratch holds
/// all the working space, whether the effects are applied, gated away or abandon rows.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ValueEffectsAllocationTests
{
    // More than one batch, and the last one not full.
    private const int Rows = 600;

    private const string Stock = "sample.stock";

    private const long One = 1L << 32;

    [Test]
    public void Apply_SetsAndAddsAfterWarmUp_AllocateNothing()
    {
        // Sets and adds interleaved in the written order, each reading columns, so the whole path of a tick's
        // applying is measured, including a set landing on what an earlier add wrote.
        var effects = EffectsOn(
            Effect(RuleEffectKind.Set, "sample.debt + sample.minimum", 10),
            Effect(RuleEffectKind.Add, "sample.minimum", 11),
            Effect(RuleEffectKind.Add, "sample.debt * 2", 12),
            Effect(RuleEffectKind.Set, "sample.debt", 13));

        var allocated = Measure(effects, out var abandoned);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(abandoned, Is.Zero, "rows abandoned");
        });
    }

    // An effect may fail on every row of every tick, so a failure costs no exception and no allocation
    // either, and neither does reading what failed.
    [Test]
    public void Apply_AnEffectThatFailsOnTheRowsItReachesAfterWarmUp_AllocatesNothing()
    {
        // 'sample.level_bonus' is zero on every row, so the division fails wherever the second effect lands.
        var effects = EffectsOn(
            Effect(RuleEffectKind.Set, "sample.debt", 10),
            Effect(RuleEffectKind.Add, "sample.minimum // (sample.debt - sample.debt)", 11));

        var allocated = Measure(effects, out var abandoned);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(abandoned, Is.EqualTo(5 * Rows), "rows abandoned over the five runs, named as they came");
        });
    }

    // Gating runs a second rule per effect per batch, so it has to work out of the same scratch as the value
    // does: a condition true on some rows, one true on none, and an ungated effect beside them.
    [Test]
    public void Apply_GatedEffectsAfterWarmUp_AllocateNothing()
    {
        // 'sample.debt' climbs from 5 to 35 over each seven rows, so the first gate takes some rows of every
        // batch and rejects the rest, and the second gate takes none, which leaves its value unevaluated.
        var effects = EffectsOn(
            Effect(RuleEffectKind.Set, "sample.debt + sample.minimum", 10, when: "sample.debt > 10"),
            Effect(RuleEffectKind.Add, "sample.minimum", 11),
            Effect(RuleEffectKind.Add, "sample.debt", 12, when: "sample.debt > 1000"));

        var allocated = Measure(effects, out var abandoned);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(abandoned, Is.Zero, "rows abandoned");
        });
    }

    /// <summary>The bytes a tick of applying allocates after warm-up, and how many rows it abandoned.</summary>
    private static long Measure(ValueEffects effects, out int abandoned)
    {
        var values = Columns();
        var rows = Column(1);
        var scratch = new RuleScratch(effects);
        var failures = new EffectFailure[Rows];
        var named = 0;

        var allocated = Allocation.Measure(warmUpRuns: 2, measuredRuns: 3, _ =>
        {
            effects.Apply(ref values, 0, Rows, scratch, rows, failures);
            named += Named(effects, failures);
        });

        abandoned = named;
        return allocated;
    }

    private static int Named(ValueEffects effects, EffectFailure[] failures)
    {
        var named = 0;
        foreach (var failure in failures)
        {
            if (failure.Effect != 0 && effects.FailureOf(failure).Operation.Length > 0)
            {
                named++;
            }
        }

        return named;
    }

    private static ValueEffects EffectsOn(params DefEffect[] effects) =>
        new CompiledRules([], [], [.. effects], SampleValues.Catalogue).EffectsOn(Stock);

    private static DefEffect Effect(RuleEffectKind kind, string value, int line, string? when = null)
    {
        var where = new RulePosition("base", "defs/sample.json", line, 1);
        Assert.That(RuleParser.TryParse(value, where, out var tree, out var error), Is.True, error?.Message);
        var syntax = new RuleEffectSyntax(Stock, where, kind, where, tree!) { When = Gate(when, where) };
        Assert.That(
            RuleChecker.TryCheckEffect(syntax, SampleValues.Catalogue, out var @checked, out var errors),
            Is.True,
            string.Join("; ", errors.Select(fault => fault.Message)));
        return new DefEffect(new NamespacedId("sample:ruled-001"), "effects[0]", where, RuleCompiler.Compile(@checked!));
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

    // One column for each value of SampleValues.Catalogue, in its order: the whole values climb with the row,
    // so neither a sum nor a product is the same on two rows.
    private static SampleRows Columns() =>
        new(Column(One / 8), Column(One / 2), Column(0), Column(One), Column(One), Column(3), Column(5), Column(7), Column(1), Column(11), Column(13));

    private static long[] Column(long scale) => [.. Enumerable.Range(0, Rows).Select(row => ((row % 7) + 1) * scale)];
}
