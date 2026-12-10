// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A rule may read the fields of the def that carries it as <c>self.&lt;field&gt;</c>: the field is checked
/// against that def type, and its value is folded into the compiled rule, so the evaluator asks the value
/// access for nothing a def has already decided (progress.md, T8).
/// </summary>
public class RuleOwnFieldTests
{
    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, 20);

    private static readonly Fixed64 Base = Fixed64.FromRaw((5L << 31) + 1);

    private static readonly RuleDefFields TheDefsFields = new(
        new NamespacedId("sample:ruled"),
        new NamespacedId("sample:ruled-001"),
        [
            new RuleDefField("base", RuleValueType.Fixed64, Base.Raw),
            new RuleDefField("minimum", RuleValueType.Whole, 4),
            new RuleDefField("closed", RuleValueType.Bool, 0),
            new RuleDefField("label", null, 0),
        ]);

    [Test]
    public void Evaluate_ARuleThatReadsAFieldOfItsDef_GivesThatFieldsValue()
    {
        var rule = Compile("self.base * 2.0", RuleValueType.Fixed64);

        Assert.That(Results(rule), Is.All.EqualTo((Base * Fixed64.FromRaw(2L << 32)).Raw));
    }

    [Test]
    public void Evaluate_AConditionOverAFieldOfItsDef_GivesThatFieldsValue()
    {
        var rule = Compile("not self.closed and self.minimum > 3", RuleValueType.Bool);

        Assert.That(Results(rule), Is.All.EqualTo(1));
    }

    // Folded in, not read: a compiled rule that names nothing but its def's own fields asks the value access
    // for no value at all.
    [Test]
    public void Compile_ARuleThatOnlyReadsItsDefsFields_NamesNoValueOfTheCatalogue()
    {
        var rule = Compile("self.minimum + 1", RuleValueType.Whole);

        Assert.That(rule.Values, Is.Empty);
    }

    [Test]
    public void TryCheckFormula_ASelfNameTheDefHasNoFieldFor_IsATypeErrorNamingTheFieldAndTheDef()
    {
        var error = OnlyErrorOf("self.nope + 1", RuleValueType.Whole);

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.UnknownName));
            Assert.That(error.Message, Does.Contain("'sample:ruled-001' has no field 'nope'"));
            Assert.That(error.Position, Is.EqualTo(Start));
        });
    }

    [Test]
    public void TryCheckFormula_ASelfFieldOfAKindNoRuleReads_IsATypeErrorNamingTheFieldAndTheDefType()
    {
        var error = OnlyErrorOf("self.label == 1", RuleValueType.Bool);

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.FieldNotAValue));
            Assert.That(error.Message, Does.Contain("the field 'label' of 'sample:ruled'"));
        });
    }

    // The ordinary type rules then apply to it: a Fixed64 field beside a whole number is a mix like any other.
    [Test]
    public void TryCheckFormula_ASelfFieldOfADifferentTypeFromTheRule_IsATypeErrorNamingBothTypes()
    {
        var error = OnlyErrorOf("self.base + 1", RuleValueType.Fixed64);

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.MixedOperands));
            Assert.That(error.Message, Does.Contain("a Fixed64 on its left and a long on its right"));
        });
    }

    [Test]
    public void TryCheckFormula_ASelfFieldOfTheWrongTypeForWhatIsExpected_IsAWrongResultType()
    {
        var error = OnlyErrorOf("self.minimum", RuleValueType.Fixed64);

        Assert.That(error.Kind, Is.EqualTo(RuleTypeErrorKind.WrongResultType));
    }

    // A rule reached through the rules API rather than through a def file has no def to read a field of.
    [Test]
    public void TryCheckFormula_ASelfNameInARuleThatIsInNoDef_IsATypeErrorSayingSo()
    {
        Assert.That(RuleParser.TryParse("self.base", Start, out var tree, out _), Is.True);

        var checked_ = RuleChecker.TryCheckFormula(
            tree!, RuleValueType.Fixed64, SampleValues.Catalogue, out _, out var errors);

        Assert.That(checked_, Is.False);
        Assert.Multiple(() =>
        {
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0].Kind, Is.EqualTo(RuleTypeErrorKind.FieldNotAValue));
            Assert.That(errors[0].Message, Does.Contain("this rule is in no def"));
        });
    }

    private static RuleValueCatalogue Catalogue => SampleRows.Catalogue.ForDef(TheDefsFields);

    private static CompiledRule Compile(string text, RuleValueType expected)
    {
        Assert.That(RuleParser.TryParse(text, Start, out var tree, out var fault), Is.True, fault?.Message);
        Assert.That(
            RuleChecker.TryCheckFormula(tree!, expected, Catalogue, out var rule, out var errors),
            Is.True,
            string.Join("; ", errors.Select(error => error.Message)));
        return RuleCompiler.Compile(rule!);
    }

    private static long[] Results(CompiledRule rule) =>
        Compiled.Evaluate(rule, SampleRows.OfTheCatalogue, SampleRows.Count);

    private static RuleTypeError OnlyErrorOf(string text, RuleValueType expected)
    {
        Assert.That(RuleParser.TryParse(text, Start, out var tree, out var fault), Is.True, fault?.Message);
        Assert.That(
            RuleChecker.TryCheckFormula(tree!, expected, Catalogue, out _, out var errors), Is.False);
        Assert.That(errors, Has.Length.EqualTo(1), () => string.Join("; ", errors.Select(error => error.Message)));
        return errors[0];
    }
}
