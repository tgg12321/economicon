// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Modifiers and effects checked as a whole. Until def files carry rules, the tests build the four parts a
/// content file would hold, each on its own line as the syntax writes them.
/// </summary>
public class RuleCheckerEntryTests
{
    private static readonly RulePosition TargetAt = new("base", "defs/sample.json", 30, 19);

    private static readonly RulePosition KindAt = new("base", "defs/sample.json", 31, 17);

    private static readonly RulePosition ValueAt = new("base", "defs/sample.json", 32, 18);

    private static readonly RulePosition WhenAt = new("base", "defs/sample.json", 33, 17);

    [TestCase("sample.output_rate", RuleModifierKind.Add, "sample.base")]
    [TestCase("sample.output_rate", RuleModifierKind.Multiply, "1.25")]
    [TestCase("sample.stock", RuleModifierKind.Add, "sample.minimum * 2")]
    public void TryCheckModifier_AKindTheTargetAcceptsWithAValueOfItsType_IsAccepted(
        string target, RuleModifierKind kind, string value)
    {
        var accepted = RuleChecker.TryCheckModifier(
            Modifier(target, kind, value), SampleValues.Catalogue, out var modifier, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True, () => Describe(errors));
            Assert.That(errors, Is.Empty);
            Assert.That(modifier!.Target.Name, Is.EqualTo(target));
            Assert.That(modifier.Kind, Is.EqualTo(kind));
            Assert.That(modifier.Value.Type, Is.EqualTo(modifier.Target.Type));
            Assert.That(modifier.When, Is.Null);
        });
    }

    [Test]
    public void TryCheckModifier_WithABoolGate_IsAcceptedAndKeepsTheGate()
    {
        var syntax = Modifier("sample.output_rate", RuleModifierKind.Multiply, "1.25", when: "sample.stock > 0");

        var accepted = RuleChecker.TryCheckModifier(syntax, SampleValues.Catalogue, out var modifier, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True, () => Describe(errors));
            Assert.That(modifier!.When!.Syntax, Is.SameAs(syntax.When));
            Assert.That(modifier.When.Type, Is.EqualTo(RuleValueType.Bool));
        });
    }

    [TestCase("sample.stock", RuleModifierKind.Multiply, "2", "'multiply'")]
    [TestCase("sample.price", RuleModifierKind.Add, "2.0", "'add'")]
    [TestCase("sample.price", RuleModifierKind.Multiply, "2.0", "'multiply'")]
    public void TryCheckModifier_AKindTheTargetDoesNotAccept_IsAnErrorAtTheKindNamingBoth(
        string target, RuleModifierKind kind, string value, string kindName)
    {
        var error = OnlyErrorOf(Modifier(target, kind, value));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.KindNotAccepted));
            Assert.That(error.Position, Is.EqualTo(KindAt));
            Assert.That(error.Message, Does.Contain($"'{target}'").And.Contain(kindName));
        });
    }

    [Test]
    public void TryCheckModifier_ATargetNobodyRegistered_IsAnErrorAtTheTargetAndNothingThatFollowsFromIt()
    {
        var error = OnlyErrorOf(Modifier("sample.output_rat", RuleModifierKind.Add, "2"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.UnknownName));
            Assert.That(error.Position, Is.EqualTo(TargetAt));
            Assert.That(error.Message, Does.Contain("'sample.output_rat'"));
        });
    }

    [Test]
    public void TryCheckModifier_AValueThatIsNotTheTargetsType_IsAnErrorAtTheValueNamingBothTypes()
    {
        var error = OnlyErrorOf(Modifier("sample.output_rate", RuleModifierKind.Add, "sample.stock + 1"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.WrongResultType));
            Assert.That(error.Position, Is.EqualTo(ValueAt with { Column = ValueAt.Column + 13 }));
            Assert.That(
                error.Message, Does.Contain("a long").And.Contain("'sample.output_rate'").And.Contain("a Fixed64"));
        });
    }

    [Test]
    public void TryCheckModifier_AGateThatIsNotABool_IsAnErrorAtTheGate()
    {
        var error = OnlyErrorOf(Modifier("sample.output_rate", RuleModifierKind.Add, "2.0", when: "sample.stock"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.ConditionNotBool));
            Assert.That(error.Position, Is.EqualTo(WhenAt));
            Assert.That(error.Message, Does.Contain("a long"));
        });
    }

    [Test]
    public void TryCheckModifier_AFaultInEachPart_ReportsEachOnceInTheOrderTheyAreWritten()
    {
        var syntax = Modifier("sample.stock", RuleModifierKind.Multiply, "sqrt(4)", when: "sample.closd");

        var accepted = RuleChecker.TryCheckModifier(syntax, SampleValues.Catalogue, out var modifier, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.False);
            Assert.That(modifier, Is.Null);
            Assert.That(
                errors.Select(error => error.Kind),
                Is.EqualTo(new[]
                {
                    RuleTypeErrorKind.KindNotAccepted, RuleTypeErrorKind.WrongArgumentType, RuleTypeErrorKind.UnknownName,
                }));
            Assert.That(
                errors.Select(error => error.Position.Line),
                Is.EqualTo(new[] { KindAt.Line, ValueAt.Line, WhenAt.Line }));
        });
    }

    [TestCase("sample.closed", RuleEffectKind.Set, "true")]
    [TestCase("sample.stock", RuleEffectKind.Set, "0")]
    [TestCase("sample.price", RuleEffectKind.Set, "sample.base * 2.0")]
    [TestCase("sample.stock", RuleEffectKind.Add, "-sample.minimum")]
    [TestCase("sample.price", RuleEffectKind.Add, "0.5")]
    [TestCase("sample.secret", RuleEffectKind.Add, "1")]
    public void TryCheckEffect_OnAWritableValueWithAValueOfItsType_IsAccepted(
        string target, RuleEffectKind kind, string value)
    {
        var accepted = RuleChecker.TryCheckEffect(
            Effect(target, kind, value), SampleValues.Catalogue, out var effect, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True, () => Describe(errors));
            Assert.That(errors, Is.Empty);
            Assert.That(effect!.Target.Name, Is.EqualTo(target));
            Assert.That(effect.Kind, Is.EqualTo(kind));
            Assert.That(effect.Value.Type, Is.EqualTo(effect.Target.Type));
            Assert.That(effect.When, Is.Null);
        });
    }

    [Test]
    public void TryCheckEffect_WithABoolGate_IsAcceptedAndKeepsTheGate()
    {
        var syntax = Effect(
            "sample.closed", RuleEffectKind.Set, "true", when: "sample.stock == 0 or sample.debt // sample.stock > 3");

        var accepted = RuleChecker.TryCheckEffect(syntax, SampleValues.Catalogue, out var effect, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True, () => Describe(errors));
            Assert.That(effect!.When!.Syntax, Is.SameAs(syntax.When));
            Assert.That(effect.When.Type, Is.EqualTo(RuleValueType.Bool));
        });
    }

    [TestCase("sample.debt", RuleEffectKind.Set, "0")]
    [TestCase("sample.debt", RuleEffectKind.Add, "1")]
    [TestCase("sample.output_rate", RuleEffectKind.Add, "1.0")]
    public void TryCheckEffect_OnAValueThatIsNotWritable_IsAnErrorAtTheTargetNamingIt(
        string target, RuleEffectKind kind, string value)
    {
        var error = OnlyErrorOf(Effect(target, kind, value));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.NotWritable));
            Assert.That(error.Position, Is.EqualTo(TargetAt));
            Assert.That(error.Message, Does.Contain($"'{target}'"));
        });
    }

    [Test]
    public void TryCheckEffect_AddingToABool_IsAnErrorAtTheKindNamingTheTargetAndItsType()
    {
        var error = OnlyErrorOf(Effect("sample.closed", RuleEffectKind.Add, "true"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.KindNotAccepted));
            Assert.That(error.Position, Is.EqualTo(KindAt));
            Assert.That(error.Message, Does.Contain("'add'").And.Contain("'sample.closed'").And.Contain("a bool"));
        });
    }

    [Test]
    public void TryCheckEffect_ATargetNobodyRegistered_IsAnErrorAtTheTargetAndNothingThatFollowsFromIt()
    {
        var error = OnlyErrorOf(Effect("sample.stok", RuleEffectKind.Add, "2.0"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.UnknownName));
            Assert.That(error.Position, Is.EqualTo(TargetAt));
            Assert.That(error.Message, Does.Contain("'sample.stok'"));
        });
    }

    [Test]
    public void TryCheckEffect_AValueThatIsNotTheTargetsType_IsAnErrorAtTheValueNamingBothTypes()
    {
        var error = OnlyErrorOf(Effect("sample.stock", RuleEffectKind.Set, "sample.base"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.WrongResultType));
            Assert.That(error.Position, Is.EqualTo(ValueAt));
            Assert.That(error.Message, Does.Contain("a Fixed64").And.Contain("'sample.stock'").And.Contain("a long"));
        });
    }

    [Test]
    public void TryCheckEffect_AGateThatIsNotABool_IsAnErrorAtTheGate()
    {
        var error = OnlyErrorOf(Effect("sample.stock", RuleEffectKind.Add, "1", when: "sample.stock + 1"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.ConditionNotBool));
            Assert.That(error.Position, Is.EqualTo(WhenAt with { Column = WhenAt.Column + 13 }));
        });
    }

    [Test]
    public void TryCheckEffect_AValueThatReadsWhatRulesMayNotRead_IsAnError()
    {
        var error = OnlyErrorOf(Effect("sample.secret", RuleEffectKind.Add, "sample.secret"));

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.NotReadable));
            Assert.That(error.Position, Is.EqualTo(ValueAt));
        });
    }

    private static RuleModifierSyntax Modifier(string target, RuleModifierKind kind, string value, string? when = null) =>
        new(target, TargetAt, kind, KindAt, Parse(value, ValueAt)) { When = when is null ? null : Parse(when, WhenAt) };

    private static RuleEffectSyntax Effect(string target, RuleEffectKind kind, string value, string? when = null) =>
        new(target, TargetAt, kind, KindAt, Parse(value, ValueAt)) { When = when is null ? null : Parse(when, WhenAt) };

    private static RuleTypeError OnlyErrorOf(RuleModifierSyntax syntax)
    {
        var accepted = RuleChecker.TryCheckModifier(syntax, SampleValues.Catalogue, out var modifier, out var errors);

        return TheOneError(accepted, modifier, errors);
    }

    private static RuleTypeError OnlyErrorOf(RuleEffectSyntax syntax)
    {
        var accepted = RuleChecker.TryCheckEffect(syntax, SampleValues.Catalogue, out var effect, out var errors);

        return TheOneError(accepted, effect, errors);
    }

    private static RuleTypeError TheOneError(bool accepted, object? result, ImmutableArray<RuleTypeError> errors)
    {
        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.False);
            Assert.That(result, Is.Null);
            Assert.That(errors, Has.Length.EqualTo(1), () => Describe(errors));
        });
        return errors[0];
    }

    private static RuleSyntax Parse(string text, RulePosition start)
    {
        var parsed = RuleParser.TryParse(text, start, out var tree, out var error);

        Assert.That(parsed, Is.True, () => $"'{text}' did not parse: {error!.Message}");
        return tree!;
    }

    private static string Describe(IEnumerable<RuleTypeError> errors) =>
        string.Join("; ", errors.Select(error => $"{error.Kind} at line {error.Position.Line}: {error.Message}"));
}
