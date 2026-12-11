// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A compiled rule can be read: its steps as text and as JSON, each beside the pack, file, line and column of
/// the operator, function, literal or reference it was compiled from.
/// </summary>
public class RulePrinterTests
{
    private static readonly RulePosition GateStart = new("base", "defs/sample.json", 13, 18);

    private static readonly RuleValueCatalogue Stock = new([new RuleValue("w", RuleValueType.Whole) { Readable = true }]);

    // The rule starts at column 20 of line 12: 'w' 20, '==' 22, '0' 25, 'or' 27, '10' 30, '//' 33, 'w' 36,
    // '>' 38, '3' 40. Its right side can fail, so it sits in a bracket.
    private static CompiledRule GuardedDivision => Compiled.Rule("w == 0 or 10 // w > 3", RuleValueType.Bool, Stock);

    [Test]
    public void ToText_ARule_PrintsItsSlotsAndEachStepBesideItsPlace()
    {
        var text = RulePrinter.ToText(GuardedDivision);

        Assert.That(text, Is.EqualTo(
            """
            bool rule
            constants: c0 = 0, c1 = 10, c2 = 3
            values: v0 = w
            0: Equal r0 <- v0, c0 at base defs/sample.json:12:22
            1: OnlyWhereFalse r0 at base defs/sample.json:12:27
            2: FloorDivideLong r1 <- c1, v0 at base defs/sample.json:12:33
            3: Greater r1 <- r1, c2 at base defs/sample.json:12:38
            4: EndOnly at base defs/sample.json:12:27
            5: Or r0 <- r0, r1 at base defs/sample.json:12:27
            6: Return r0 at base defs/sample.json:12:27

            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void ToJson_ARule_PrintsItsSlotsAndEachStepBesideItsPlace()
    {
        var json = RulePrinter.ToJson(GuardedDivision);

        Assert.That(json, Is.EqualTo(
            """{"type":"bool","constants":[0,10,3],"values":["w"],"steps":["""
            + """{"operation":"Equal","target":"r0","operands":["v0","c0"],"pack":"base","file":"defs/sample.json","line":12,"column":22},"""
            + """{"operation":"OnlyWhereFalse","operands":["r0"],"pack":"base","file":"defs/sample.json","line":12,"column":27},"""
            + """{"operation":"FloorDivideLong","target":"r1","operands":["c1","v0"],"pack":"base","file":"defs/sample.json","line":12,"column":33},"""
            + """{"operation":"Greater","target":"r1","operands":["r1","c2"],"pack":"base","file":"defs/sample.json","line":12,"column":38},"""
            + """{"operation":"EndOnly","operands":[],"pack":"base","file":"defs/sample.json","line":12,"column":27},"""
            + """{"operation":"Or","target":"r0","operands":["r0","r1"],"pack":"base","file":"defs/sample.json","line":12,"column":27},"""
            + """{"operation":"Return","operands":["r0"],"pack":"base","file":"defs/sample.json","line":12,"column":27}]}"""));
    }

    [Test]
    public void ToText_ARuleThatIsOneValue_HasNoConstantsAndOneStep()
    {
        var text = RulePrinter.ToText(Compiled.Rule("w", RuleValueType.Whole, Stock));

        Assert.That(text, Is.EqualTo("long rule\nconstants: none\nvalues: v0 = w\n0: Return v0 at base defs/sample.json:12:20\n"));
    }

    [Test]
    public void ToText_ARightSideThatCannotFail_HasNoBracket()
    {
        var text = RulePrinter.ToText(Compiled.Rule("w == 0 or w > 3", RuleValueType.Bool, Stock));

        Assert.That(text, Does.Not.Contain("OnlyWhere").And.Not.Contain("EndOnly"));
    }

    [Test]
    public void Compile_AModifier_KeepsItsTargetAndKindAndCompilesItsValueAndItsGate()
    {
        var modifier = RuleCompiler.Compile(GatedModifier());

        Assert.Multiple(() =>
        {
            Assert.That(modifier.Target.Name, Is.EqualTo("sample.output_rate"));
            Assert.That(modifier.Kind, Is.EqualTo(RuleModifierKind.Multiply));
            Assert.That(RulePrinter.ToText(modifier.Value), Does.Contain("values: v0 = sample.level_bonus"));
            Assert.That(RulePrinter.ToText(modifier.When!), Does.Contain("0: Greater r0 <- v0, c0 at base defs/sample.json:13:31"));
        });
    }

    [Test]
    public void ToText_AModifier_PrintsItsTargetItsKindItsGateAndItsValue()
    {
        var modifier = RuleCompiler.Compile(GatedModifier());

        Assert.That(RulePrinter.ToText(modifier), Is.EqualTo(
            "multiply modifier on sample.output_rate\nwhen: " + RulePrinter.ToText(modifier.When!)
            + "value: " + RulePrinter.ToText(modifier.Value)));
    }

    [Test]
    public void ToJson_AModifier_PrintsItsTargetItsKindItsGateAndItsValue()
    {
        var modifier = RuleCompiler.Compile(GatedModifier());

        Assert.That(RulePrinter.ToJson(modifier), Is.EqualTo(
            """{"modifier":"multiply","target":"sample.output_rate","when":""" + RulePrinter.ToJson(modifier.When!)
            + ""","value":""" + RulePrinter.ToJson(modifier.Value) + "}"));
    }

    [Test]
    public void Compile_AnEffectWithNoGate_KeepsItsTargetAndKindAndHasNoGate()
    {
        var effect = RuleCompiler.Compile(UngatedEffect());

        Assert.Multiple(() =>
        {
            Assert.That(effect.Target.Name, Is.EqualTo("sample.stock"));
            Assert.That(effect.Kind, Is.EqualTo(RuleEffectKind.Add));
            Assert.That(effect.When, Is.Null);
            Assert.That(RulePrinter.ToText(effect.Value), Does.Contain("0: Negate r0 <- v0 at base defs/sample.json:12:20"));
        });
    }

    [Test]
    public void ToText_AnEffectWithNoGate_SaysItAlwaysApplies()
    {
        var effect = RuleCompiler.Compile(UngatedEffect());

        Assert.That(RulePrinter.ToText(effect), Is.EqualTo(
            "add effect on sample.stock\nwhen: always\nvalue: " + RulePrinter.ToText(effect.Value)));
    }

    [Test]
    public void ToJson_AnEffectWithNoGate_HasANullGate()
    {
        var effect = RuleCompiler.Compile(UngatedEffect());

        Assert.That(RulePrinter.ToJson(effect), Is.EqualTo(
            """{"effect":"add","target":"sample.stock","when":null,"value":""" + RulePrinter.ToJson(effect.Value) + "}"));
    }

    // { "target": "sample.output_rate", "kind": "multiply", "value": "sample.level_bonus", "when": "sample.stock > 0" }
    private static CheckedModifier GatedModifier()
    {
        var modifier = new RuleModifierSyntax(
            "sample.output_rate", Compiled.Start, RuleModifierKind.Multiply, Compiled.Start, Parsed("sample.level_bonus", Compiled.Start))
        {
            When = Parsed("sample.stock > 0", GateStart),
        };
        Assert.That(RuleChecker.TryCheckModifier(modifier, SampleValues.Catalogue, out var accepted, out _), Is.True);
        return accepted!;
    }

    // { "target": "sample.stock", "kind": "add", "value": "-sample.minimum" }
    private static CheckedEffect UngatedEffect()
    {
        var effect = new RuleEffectSyntax(
            "sample.stock", Compiled.Start, RuleEffectKind.Add, Compiled.Start, Parsed("-sample.minimum", Compiled.Start));
        Assert.That(RuleChecker.TryCheckEffect(effect, SampleValues.Catalogue, out var accepted, out _), Is.True);
        return accepted!;
    }

    private static RuleSyntax Parsed(string text, RulePosition start)
    {
        Assert.That(RuleParser.TryParse(text, start, out var tree, out var error), Is.True, error?.Message);
        return tree!;
    }
}
