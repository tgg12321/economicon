// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Tests.Jobs;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Applying the effects the loaded content carries for one registered writable value: each effect sets or
/// adds to the rows the evaluating system hands over, in the order its pack, file and line were loaded in,
/// gated by its condition as a modifier is. A row an effect cannot be applied to keeps what it held and is
/// left alone by every effect after it.
/// </summary>
public class ValueEffectsTests
{
    private const string Price = "sample.price";

    private const string Stock = "sample.stock";

    private const long One = 1L << 32;

    private const int EightThreads = 8;

    private static readonly long[] StockRows = [10, 20, 30, 40];

    // 'sample.closed' holds on the first and third row, 'sample.debt' is 2 on the second and fourth.
    private static readonly long[] Closed = [1, 0, 1, 0];

    private static readonly long[] Debt = [0, 2, 0, 2];

    private static readonly long[] Minimum = [4, 5, 5, 4];

    private static readonly string[] BaseThenMod = ["base", "mod"];

    [Test]
    public void Apply_NoEffectAtAll_LeavesEveryRowAsItWas()
    {
        var effects = EffectsOn(Stock);

        var (rows, failures) = Apply(effects, StockRows);

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(StockRows));
            Assert.That(failures, Is.All.EqualTo(default(EffectFailure)));
        });
    }

    [Test]
    public void Apply_ASetEffect_PutsTheRulesResultOnEveryRow()
    {
        var effects = EffectsOn(Price, Effect(Price, RuleEffectKind.Set, "2.5", 10));

        var (rows, _) = Apply(effects, [1, One, -3, 0]);

        Assert.That(rows, Is.EqualTo(new[] { 5 * One / 2, 5 * One / 2, 5 * One / 2, 5 * One / 2 }));
    }

    [Test]
    public void Apply_AnAddEffect_AddsItsAmountToWhatTheRowHeld()
    {
        var effects = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Add, "5", 10));

        var (rows, _) = Apply(effects, StockRows);

        Assert.That(rows, Is.EqualTo(new long[] { 15, 25, 35, 45 }));
    }

    // A set written after an add wipes what the add put there; written before it, the add builds on it. The
    // order is the loaded one, so the row is the same on every machine and at every thread count.
    [Test]
    public void Apply_ASetAndAnAdd_TakesThemInTheOrderTheyWereLoaded()
    {
        var addThenSet = EffectsOn(
            Stock, Effect(Stock, RuleEffectKind.Add, "5", 10), Effect(Stock, RuleEffectKind.Set, "100", 11));
        var setThenAdd = EffectsOn(
            Stock, Effect(Stock, RuleEffectKind.Set, "100", 10), Effect(Stock, RuleEffectKind.Add, "5", 11));

        var (wiped, _) = Apply(addThenSet, StockRows);
        var (built, _) = Apply(setThenAdd, StockRows);

        Assert.Multiple(() =>
        {
            Assert.That(wiped, Is.All.EqualTo(100), "the set came last and wiped the add");
            Assert.That(built, Is.All.EqualTo(105), "the add came last and built on the set");
        });
    }

    [Test]
    public void Apply_MoreRowsThanOneBatch_ChangesEveryRow()
    {
        var effects = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Add, "1", 10));
        var held = Enumerable.Range(0, 1_000).Select(row => (long)row).ToArray();

        var (rows, failures) = Apply(effects, held);

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(held.Select(each => each + 1)));
            Assert.That(failures, Is.All.EqualTo(default(EffectFailure)));
        });
    }

    [Test]
    public void Apply_AnAddThatLeavesTheRange_AbandonsThatRowAndNoOther()
    {
        var effects = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Add, "1", 10));

        var (rows, failures) = Apply(effects, [long.MaxValue, 7]);

        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Effect, Is.EqualTo(1), "the first effect, counted from one");
            Assert.That(rows[0], Is.EqualTo(long.MaxValue), "the row keeps what it held");
            Assert.That(failures[1], Is.EqualTo(default(EffectFailure)));
            Assert.That(rows[1], Is.EqualTo(8));
        });
    }

    [Test]
    public void FailureOf_AnAddThatLeftTheRange_NamesTheKindAndWhereTheEffectWasWritten()
    {
        var effects = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Add, "1", 10));

        var (_, failures) = Apply(effects, [long.MaxValue, 7]);

        var failure = effects.FailureOf(failures[0]);
        Assert.Multiple(() =>
        {
            Assert.That(failure.Kind, Is.EqualTo(RuleFailureKind.Overflow));
            Assert.That(failure.Operation, Is.EqualTo("Add"));
            Assert.That(failure.Position, Is.EqualTo(new RulePosition("base", "defs/sample.json", 10, 1)));
        });
    }

    [Test]
    public void FailureOf_AnEffectWhoseValueRuleFails_NamesTheEffectAndTheOperationInIt()
    {
        var effects = EffectsOn(
            Stock,
            Effect(Stock, RuleEffectKind.Add, "1", 10),
            Effect(Stock, RuleEffectKind.Set, "1 // 0", 11));

        var (_, failures) = Apply(effects, StockRows);

        var failure = effects.FailureOf(failures[0]);
        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Effect, Is.EqualTo(2), "the second effect");
            Assert.That(failure.Kind, Is.EqualTo(RuleFailureKind.DivideByZero));
            Assert.That(failure.Position.Line, Is.EqualTo(11));
        });
    }

    // Once a row has been abandoned, no later effect writes it, so what a caller reads back is the row as the
    // first failure left it and the failure that stopped there.
    [Test]
    public void Apply_ARowAbandonedByOneEffect_IsNotTouchedByTheNext()
    {
        var effects = EffectsOn(
            Stock,
            Effect(Stock, RuleEffectKind.Set, "1 // 0", 10),
            Effect(Stock, RuleEffectKind.Set, "5", 11));

        var (rows, failures) = Apply(effects, StockRows);

        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Effect, Is.EqualTo(1));
            Assert.That(rows[0], Is.EqualTo(StockRows[0]), "what the row held, left where the first effect stopped");
        });
    }

    [Test]
    public void Apply_AnEffectGatedByACondition_ChangesTheRowsTheConditionAcceptsAndNoOther()
    {
        var gated = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Set, "99", 10, when: "sample.closed"));
        var ungated = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Set, "99", 10));

        var (withGate, failures) = Apply(gated, StockRows);
        var (without, _) = Apply(ungated, StockRows);

        Assert.Multiple(() =>
        {
            Assert.That(withGate, Is.EqualTo(new long[] { 99, 20, 99, 40 }), "only the rows 'sample.closed' holds");
            Assert.That(without, Is.EqualTo(new long[] { 99, 99, 99, 99 }), "every row, with no condition");
            Assert.That(failures, Is.All.EqualTo(default(EffectFailure)), "a rejected row is no failure");
        });
    }

    // The condition is read before the value, so a row the gate rejects is never asked what the value would
    // have been there: here no row passes and the value's column is never read at all.
    [Test]
    public void Apply_AConditionNoRowOfTheBatchPasses_DoesNotEvaluateTheValueAtAll()
    {
        var effects = EffectsOn(
            Stock, Effect(Stock, RuleEffectKind.Set, "sample.minimum", 10, when: "sample.debt > 9"));
        var values = Columns(StockRows.Length);
        var rows = StockRows.ToArray();
        var failures = new EffectFailure[rows.Length];

        effects.Apply(ref values, 0, rows.Length, new RuleScratch(effects), rows, failures);

        Assert.Multiple(() =>
        {
            Assert.That(values.ColumnsRead, Is.EqualTo(1), "the condition's column alone");
            Assert.That(rows, Is.EqualTo(StockRows));
        });
    }

    // A condition that cannot be evaluated is a broken rule, not a rejection: the row is abandoned and the
    // failure names the operation inside the condition and the line the condition was written on.
    [Test]
    public void FailureOf_AnEffectWhoseConditionCannotBeEvaluated_NamesTheOperationInTheCondition()
    {
        var effects = EffectsOn(
            Stock, Effect(Stock, RuleEffectKind.Set, "5", 10, when: "100 // sample.debt > 0", whenLine: 20));

        var (rows, failures) = Apply(effects, StockRows);

        var failure = effects.FailureOf(failures[0]);
        Assert.Multiple(() =>
        {
            Assert.That(failures[0].Effect, Is.EqualTo(1), "the first effect, counted from one");
            Assert.That(failures[0].InCondition, Is.True);
            Assert.That(failure.Kind, Is.EqualTo(RuleFailureKind.DivideByZero));
            Assert.That(failure.Position.Line, Is.EqualTo(20), "the line the condition was written on");
            Assert.That(rows[1], Is.EqualTo(5), "the row with a debt took the effect");
        });
    }

    [Test]
    public void Apply_WorkingSpaceMadeForAnotherValuesEffects_IsRefused()
    {
        var effects = EffectsOn(Stock, Effect(Stock, RuleEffectKind.Add, "5", 10));
        var others = EffectsOn(Price, Effect(Price, RuleEffectKind.Set, "2.5", 11));

        Assert.That(() => AppliedWith(effects, new RuleScratch(others)), Throws.ArgumentException);
    }

    /// <summary>Applies to rows of its own, so the call can be made from inside an assertion.</summary>
    private static void AppliedWith(ValueEffects effects, RuleScratch scratch)
    {
        var values = Columns(StockRows.Length);
        var rows = StockRows.ToArray();
        effects.Apply(ref values, 0, rows.Length, scratch, rows, new EffectFailure[rows.Length]);
    }

    // Applying is a pure function of the rows, what they held and the effect list, so eight threads each
    // applying to their own rows with a working space of their own give what one thread gives, to the bit.
    [Test]
    public void Apply_EightThreadsApplyingGatedEffects_GiveWhatOneThreadGives()
    {
        var effects = EffectsOn(
            Stock,
            Effect(Stock, RuleEffectKind.Add, "sample.minimum", 10, when: "sample.closed"),
            Effect(Stock, RuleEffectKind.Add, "100 // sample.debt", 11, when: "sample.debt > 0"));
        var alone = Fold(Apply(effects, StockRows));
        var folded = new long[EightThreads];

        CallerThreads.RunEachOnItsOwn(EightThreads, thread => folded[thread] = Fold(Apply(effects, StockRows)));

        Assert.That(folded, Is.All.EqualTo(alone));
    }

    [Test]
    public void EffectsOn_EffectsOnSeveralValues_KeepsEachTargetItsOwn()
    {
        var rules = LoadOf(
            Effect(Stock, RuleEffectKind.Add, "1", 10),
            Effect(Price, RuleEffectKind.Set, "2.5", 11),
            Effect(Stock, RuleEffectKind.Set, "2", 12));

        Assert.Multiple(() =>
        {
            Assert.That(Lines(rules.EffectsOn(Stock)), Is.EqualTo("10,12"));
            Assert.That(Lines(rules.EffectsOn(Price)), Is.EqualTo("11"));
            Assert.That(rules.EffectsOn(Stock).Target.Name, Is.EqualTo(Stock));
        });
    }

    [Test]
    public void EffectsOn_AValueNothingChanges_HasNoEffectAndNamesTheValue()
    {
        var rules = LoadOf(Effect(Stock, RuleEffectKind.Add, "1", 10));

        var effects = rules.EffectsOn(Price);

        Assert.Multiple(() =>
        {
            Assert.That(effects.InOrder, Is.Empty);
            Assert.That(effects.Target.Name, Is.EqualTo(Price));
        });
    }

    [Test]
    public void EffectsOn_AValueTheLoadDidNotRegister_IsRefused()
    {
        var rules = LoadOf(Effect(Stock, RuleEffectKind.Add, "1", 10));

        Assert.That(() => rules.EffectsOn("sample.nothing"), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    // The order survives the load a mod goes through: the base pack's set comes before the mod's add, so the
    // add builds on what the base pack set. Taken the other way round the set would wipe the mod's add.
    [Test]
    public void EffectsOn_AModAddingToWhatTheBasePackSets_TakesTheBasePacksEffectFirst()
    {
        using var folder = TestFolder.Create();
        folder.Write($"base/{PackManifest.FileName}", BaseManifest);
        folder.Write("base/defs/a.json", $"[{ADef("sample:ruled-001", Setting("100"))}]");
        folder.Write($"mod/{PackManifest.FileName}", ModManifest);
        folder.Write(
            "mod/defs/changes.json",
            $$"""
            [
              {
                "type": "sample:ruled",
                "id": "sample:ruled-002",
                "base": 2.5,
                "minimum": 4,
                "closed": false,
                "label": "another thing",
                {{Adding("5")}}
              }
            ]
            """);
        using var packs = PackSet.Open([folder.PathOf("base"), folder.PathOf("mod")]);

        var load = ContentLoad.Of(packs, Rules.Registered(), SampleValues.Catalogue);

        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        var effects = load.Rules.EffectsOn(Stock);
        var (rows, failures) = Apply(effects, StockRows);
        Assert.Multiple(() =>
        {
            Assert.That(effects.InOrder.Select(each => each.Where.Pack), Is.EqualTo(BaseThenMod));
            Assert.That(rows, Is.All.EqualTo(105), "the base pack's set, then the mod's add");
            Assert.That(failures, Is.All.EqualTo(default(EffectFailure)));
        });
    }

    private static (long[] Rows, EffectFailure[] Failures) Apply(ValueEffects effects, long[] held)
    {
        var values = Columns(held.Length);
        var rows = held.ToArray();
        var failures = new EffectFailure[rows.Length];
        effects.Apply(ref values, 0, rows.Length, new RuleScratch(effects), rows, failures);
        return (rows, failures);
    }

    /// <summary>The rows and the failures of one run as one number, so two runs can be compared at once.</summary>
    private static long Fold((long[] Rows, EffectFailure[] Failures) run)
    {
        var folded = 0L;
        for (var row = 0; row < run.Rows.Length; row++)
        {
            folded = (folded * 31) + run.Rows[row] + run.Failures[row].Effect;
        }

        return folded;
    }

    /// <summary>The effects of one value, as a load that compiled <paramref name="effects"/> holds them.</summary>
    private static string Lines(ValueEffects effects) =>
        string.Join(',', effects.InOrder.Select(each => each.Where.Line));

    // One column for each value of SampleValues.Catalogue, in its order, over as many rows as are applied to.
    // Only 'sample.debt', 'sample.minimum' and 'sample.closed' are read here; the rest are a row of zeroes.
    private static SampleRows Columns(int rows) =>
        new(
            new long[rows],
            new long[rows],
            new long[rows],
            new long[rows],
            new long[rows],
            new long[rows],
            Cycled(Debt, rows),
            Cycled(Minimum, rows),
            Cycled(Closed, rows),
            new long[rows],
            new long[rows]);

    private static long[] Cycled(long[] pattern, int rows)
    {
        var column = new long[rows];
        for (var row = 0; row < rows; row++)
        {
            column[row] = pattern[row % pattern.Length];
        }

        return column;
    }

    private static ValueEffects EffectsOn(string value, params DefEffect[] effects) =>
        LoadOf(effects).EffectsOn(value);

    private static CompiledRules LoadOf(params DefEffect[] effects) =>
        new([], [], [.. effects], SampleValues.Catalogue);

    private static DefEffect Effect(
        string target, RuleEffectKind kind, string value, int line, string? when = null, int whenLine = 0)
    {
        var where = new RulePosition("base", "defs/sample.json", line, 1);
        Assert.That(RuleParser.TryParse(value, where, out var tree, out var error), Is.True, error?.Message);
        var syntax = new RuleEffectSyntax(target, where, kind, where, tree!) { When = Gate(when, whenLine == 0 ? line : whenLine) };
        Assert.That(
            RuleChecker.TryCheckEffect(syntax, SampleValues.Catalogue, out var @checked, out var errors),
            Is.True,
            string.Join("; ", errors.Select(fault => fault.Message)));
        return new DefEffect(new NamespacedId("sample:ruled-001"), "effects[0]", where, RuleCompiler.Compile(@checked!));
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

    private const string ModManifest = """
        {
          "id": "mod",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": ["base"]
        }
        """;

    private static string Setting(string value) =>
        $$"""
        "effects": [{ "target": "{{Stock}}", "kind": "set", "value": "{{value}}" }]
        """;

    private static string Adding(string value) =>
        $$"""
        "effects": [{ "target": "{{Stock}}", "kind": "add", "value": "{{value}}" }]
        """;

    private static string ADef(string id, string effect) => $$"""
        {
          "type": "sample:ruled",
          "id": "{{id}}",
          "base": 2.5,
          "minimum": 4,
          "closed": false,
          "label": "a thing",
          {{effect}}
        }
        """;
}
